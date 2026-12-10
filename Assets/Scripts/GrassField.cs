using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Horizontal path of a cutting disc. A zero-length path gives the usual point cut.
public readonly struct GroundSegment
{
    public readonly Vector2 start, end;
    readonly Vector2 direction;
    readonly float inverseLengthSquared;

    public GroundSegment(Vector3 from, Vector3 to)
    {
        start = new Vector2(from.x, from.z);
        end = new Vector2(to.x, to.z);
        direction = end - start;
        float lengthSquared = direction.sqrMagnitude;
        inverseLengthSquared = lengthSquared > 0f ? 1f / lengthSquared : 0f;
    }

    public float DistanceSquared(float x, float z)
    {
        var offset = new Vector2(x - start.x, z - start.y);
        float t = Mathf.Clamp01(Vector2.Dot(offset, direction) * inverseLengthSquared);
        return (offset - t * direction).sqrMagnitude;
    }
}

// Every blade is a real instance: stored per grid cell, drawn with GPU instancing,
// removed one by one when mowed. The field is a rounded rectangle covering both hills.
public class GrassField : MonoBehaviour
{
    public const float CellSize = 4f;
    // Field shape: ((x-Cx)/Rx)^4 + ((z-Cz)/Rz)^4 <= 1
    public const float Cx = -12f, Cz = 14f, Rx = 84f, Rz = 74f;
    public float density = 40f; // blades per square metre
    // web quality 0 low, 1 medium, 2 high: the far grass is drawn thinner and nearer (every blade still counts)
    public static int Quality = 2;
    public Camera cullCam;

    public int Total { get; private set; }
    public int Remaining { get; private set; }

    class Cell
    {
        public Matrix4x4[] mats;
        public int count;
        public Bounds bounds;
        public Matrix4x4[] stubs;   // what a cut blade leaves behind
        public int stubCount;
        public int id, offset;       // slot in the GPU buffers
        public bool dirty, stubDirty;  // the blades / stubs changed since they were last uploaded
    }

    // GPU-resident blades: every field cell's matrices live in one buffer (stubs in a second) and are
    // drawn with DrawMeshInstancedIndirect. Only cells that were mowed get re-uploaded, instead of
    // copying a couple of hundred thousand matrices to the GPU every frame.
    bool indirect;
    ComputeBuffer matBuf, stubBuf, argsBuf;
    uint[] args;
    MaterialPropertyBlock drawBlock;
    const int Slots = 5;   // per cell: three blade LODs, stubs near, stubs far
    static readonly int MatsId = Shader.PropertyToID("_Mats"), MatBaseId = Shader.PropertyToID("_MatBase"),
        WidthId = Shader.PropertyToID("_WidthMul"), StubId = Shader.PropertyToID("_Stub");

    void InitGpu()
    {
        indirect = SystemInfo.supportsComputeShaders && SystemInfo.supportsInstancing && SystemInfo.graphicsShaderLevel >= 45;
        if (!indirect) return;
        int id = 0, total = 0;
        foreach (var c in cells)
        {
            if (c == null) continue;
            c.id = id++; c.offset = total; total += c.mats.Length;
            c.dirty = c.stubDirty = true;
        }
        matBuf = new ComputeBuffer(Mathf.Max(1, total), 64);
        stubBuf = new ComputeBuffer(Mathf.Max(1, total), 64);
        args = new uint[Mathf.Max(1, id) * Slots * 5];
        uint ic = blade.GetIndexCount(0);
        for (int i = 0; i < args.Length; i += 5) args[i] = ic;
        argsBuf = new ComputeBuffer(args.Length, 4, ComputeBufferType.IndirectArguments);
        argsBuf.SetData(args);
        drawBlock = new MaterialPropertyBlock();
    }

    // pushes a mowed cell's live blades and instance counts to the GPU
    void Upload(Cell c)
    {
        if (c.dirty && c.count > 0) matBuf.SetData(c.mats, 0, c.offset, c.count);
        if (c.stubDirty && c.stubCount > 0) stubBuf.SetData(c.stubs, 0, c.offset, c.stubCount);
        int a = c.id * Slots * 5;
        for (int lod = 0; lod < 3; lod++) args[a + lod * 5 + 1] = c.count == 0 ? 0u : (uint)Mathf.Max(1, c.count / LodDiv[lod]);
        args[a + 3 * 5 + 1] = (uint)c.stubCount;
        args[a + 4 * 5 + 1] = c.stubCount == 0 ? 0u : (uint)Mathf.Max(1, c.stubCount / 2);
        argsBuf.SetData(args, a, a, Slots * 5);
        c.dirty = c.stubDirty = false;
    }

    void Draw(Cell c, int slot, ComputeBuffer buf, float width, float stub)
    {
        drawBlock.SetBuffer(MatsId, buf);
        drawBlock.SetFloat(MatBaseId, c.offset);
        drawBlock.SetFloat(WidthId, width);
        drawBlock.SetFloat(StubId, stub);
        Graphics.DrawMeshInstancedIndirect(blade, 0, mat, c.bounds, argsBuf, (c.id * Slots + slot) * 5 * 4, drawBlock, ShadowCastingMode.Off, false);
    }

    void OnDestroy()
    {
        matBuf?.Release(); stubBuf?.Release(); argsBuf?.Release();
        matBuf = stubBuf = argsBuf = null;
    }

    MaterialPropertyBlock stubBlock;
    static readonly float[] StubDist = { 14f, 34f };
    const float StubWidth = 0.24f;

    // Where the hill has been mown, at 25 cm per texel: the ground shader paints mowing stripes there
    // and dark, dense lawn everywhere else.
    const float MowRes = 0.25f;
    Texture2D mowTex;
    byte[] mowPx;
    int mw, mh;
    bool mowDirty;

    void InitMowMask()
    {
        mw = Mathf.CeilToInt(Rx * 2f / MowRes) + 2;
        mh = Mathf.CeilToInt(Rz * 2f / MowRes) + 2;
        mowPx = new byte[mw * mh];
        if (mowTex == null) mowTex = new Texture2D(mw, mh, TextureFormat.R8, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        mowTex.LoadRawTextureData(mowPx); mowTex.Apply(false);
        Shader.SetGlobalTexture("_TGMow", mowTex);
        Shader.SetGlobalVector("_TGMowRect", new Vector4(MinX, MinZ, 1f / (mw * MowRes), 1f / (mh * MowRes)));
    }

    void MarkMown(float x, float z)
    {
        int px = (int)((x - MinX) / MowRes), pz = (int)((z - MinZ) / MowRes);
        if (px < 0 || pz < 0 || px >= mw - 1 || pz >= mh - 1) return;
        // accumulate: a texel only reads as mown once most of the blades around it are gone,
        // so a single plucked blade does not light up a patch of bare lawn
        int i = pz * mw + px;
        Add(i, 90);
        if (px > 0) Add(i - 1, 30);
        Add(i + 1, 30);
        if (pz > 0) Add(i - mw, 30);
        Add(i + mw, 30);
        mowDirty = true;
    }

    void Add(int i, int v) { mowPx[i] = (byte)Mathf.Min(255, mowPx[i] + v); }

    // A mown blade keeps a short stalk with a pale cut end, so a mown strip still reads as lawn.
    void Cut(Cell c, int i)
    {
        MarkMown(c.mats[i].m03, c.mats[i].m23);
        if (c.stubs == null) c.stubs = new Matrix4x4[c.mats.Length];
        if (c.stubCount >= c.stubs.Length) return;
        var m = c.mats[i];
        // the grass shader keeps only the blade's lower 38% for stubble, so stretch that segment
        // to a 14-22% stalk of the original height
        float f = (0.16f + 0.10f * Mathf.Abs(Mathf.Sin(m.m03 * 12.9898f + m.m23 * 78.233f))) / 0.38f;
        m.m01 *= f; m.m11 *= f; m.m21 *= f;
        // take most of the forward curl out so the stalk stands up instead of lying flat like a chip
        m.m02 *= 0.3f; m.m12 *= 0.3f; m.m22 *= 0.3f;
        c.stubs[c.stubCount++] = m;
        c.stubDirty = true;
    }

    Cell[,] cells;
    int nx, nz;
    const float MinX = Cx - Rx, MinZ = Cz - Rz;
    Mesh blade;
    Material mat;
    readonly Plane[] planes = new Plane[6];
    MaterialPropertyBlock[] lodBlocks;
    static readonly float[] LodDist = { 32f, 75f };
    static readonly int[] LodDiv = { 1, 2, 4 };
    static readonly float[] LodWidth = { 0.6f, 1.1f, 2.0f };

    // 0 at the centre, 1 on the rim.
    public static float Edge(float x, float z)
    {
        float a = (x - Cx) / Rx, b = (z - Cz) / Rz;
        a *= a; b *= b;
        return a * a + b * b;
    }

    public void Build(Func<float, float, float> height, Material material, Vector2 keepClear, float clearRadius, int seed = 1)
    {
        mat = material;
        mat.enableInstancing = true;
        blade = MakeBlade();
        lodBlocks = new MaterialPropertyBlock[LodDiv.Length];
        for (int i = 0; i < lodBlocks.Length; i++)
        {
            lodBlocks[i] = new MaterialPropertyBlock();
            lodBlocks[i].SetFloat("_WidthMul", LodWidth[i]);
            lodBlocks[i].SetFloat("_Stub", 0f);
        }
        stubBlock = new MaterialPropertyBlock();
        stubBlock.SetFloat("_WidthMul", StubWidth);   // thin stalks, not little cards
        stubBlock.SetFloat("_Stub", 1f);
        InitMowMask();
        nx = Mathf.CeilToInt(Rx * 2f / CellSize);
        nz = Mathf.CeilToInt(Rz * 2f / CellSize);
        cells = new Cell[nx, nz];
        var rng = new System.Random(seed);
        int perCell = Mathf.RoundToInt(density * CellSize * CellSize);
        var tmp = new List<Matrix4x4>(perCell);

        for (int cx = 0; cx < nx; cx++)
        for (int cz = 0; cz < nz; cz++)
        {
            tmp.Clear();
            float x0 = MinX + cx * CellSize, z0 = MinZ + cz * CellSize;
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < perCell; i++)
            {
                float x = x0 + (float)rng.NextDouble() * CellSize;
                float z = z0 + (float)rng.NextDouble() * CellSize;
                float h = Mathf.Lerp(0.32f, 0.66f, (float)rng.NextDouble());
                float w = Mathf.Lerp(1.1f, 1.8f, (float)rng.NextDouble());
                float tiltX = Mathf.Lerp(-14f, 14f, (float)rng.NextDouble());
                float yaw = (float)rng.NextDouble() * 360f;
                float tiltZ = Mathf.Lerp(-14f, 14f, (float)rng.NextDouble());
                float e = Edge(x, z);
                if (e > 1f) continue;
                float kx = x - keepClear.x, kz = z - keepClear.y;
                if (kx * kx + kz * kz < clearRadius * clearRadius) continue;
                // blades shrink towards the rim so the field melts into the lawn instead of ending in a wall
                h *= Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(1f, 0.85f, e));
                float y = height(x, z);
                tmp.Add(Matrix4x4.TRS(new Vector3(x, y, z), Quaternion.Euler(tiltX, yaw, tiltZ), new Vector3(w, h, w)));
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
            if (tmp.Count == 0) continue;
            var c = new Cell { mats = tmp.ToArray(), count = tmp.Count };
            var b = new Bounds();
            b.SetMinMax(new Vector3(x0, minY, z0), new Vector3(x0 + CellSize, maxY + 0.7f, z0 + CellSize));
            c.bounds = b;
            cells[cx, cz] = c;
            Total += c.count;
        }
        Remaining = Total;
        InitGpu();
        // the trodden patch in front of the stall reads as mown lawn
        for (float x = -clearRadius; x <= clearRadius; x += MowRes * 0.5f)
        for (float z = -clearRadius; z <= clearRadius; z += MowRes * 0.5f)
            if (x * x + z * z <= clearRadius * clearRadius) MarkMown(keepClear.x + x, keepClear.y + z);
        BuildFringe(height, new System.Random(seed + 101));
    }

    // Decorative lawn in a band around the field: short, never counted, never mowed. It carries the
    // field's rim down into real grass, so the long grass no longer stops dead at a painted plane.
    readonly List<Cell> fringe = new List<Cell>();
    public static Func<float, float, bool> FringeSkip;   // set by the game: keeps the lawn off the road
    const float FringeCell = 6f, FringeWidth = 30f, FringeDensity = 25f;

    void BuildFringe(Func<float, float, float> height, System.Random rng)
    {
        float x0 = MinX - FringeWidth, z0 = MinZ - FringeWidth;
        int fx = Mathf.CeilToInt((Rx + FringeWidth) * 2f / FringeCell), fz = Mathf.CeilToInt((Rz + FringeWidth) * 2f / FringeCell);
        int tries = Mathf.RoundToInt(FringeDensity * FringeCell * FringeCell);
        var tmp = new List<Matrix4x4>(tries);
        for (int ix = 0; ix < fx; ix++)
        for (int iz = 0; iz < fz; iz++)
        {
            float cx0 = x0 + ix * FringeCell, cz0 = z0 + iz * FringeCell;
            tmp.Clear();
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < tries; i++)
            {
                float x = cx0 + (float)rng.NextDouble() * FringeCell;
                float z = cz0 + (float)rng.NextDouble() * FringeCell;
                float r0 = (float)rng.NextDouble(), r1 = (float)rng.NextDouble(), r2 = (float)rng.NextDouble();
                float r3 = (float)rng.NextDouble(), r4 = (float)rng.NextDouble(), r5 = (float)rng.NextDouble();
                float e = Edge(x, z);
                if (e <= 1f) continue;
                if (FringeSkip != null && FringeSkip(x, z)) continue;   // the road
                float beyond = (Mathf.Sqrt(Mathf.Sqrt(e)) - 1f) * 80f;   // metres past the rim, roughly
                float k = 1f - beyond / FringeWidth;
                if (k <= 0f || r0 > 0.25f + 0.75f * k * k) continue;
                float h = Mathf.Lerp(0.11f, 0.22f, r1) * Mathf.Lerp(0.6f, 1f, k);
                float w = Mathf.Lerp(1.0f, 1.5f, r2);
                var rot = Quaternion.Euler(Mathf.Lerp(-16f, 16f, r3), r4 * 360f, Mathf.Lerp(-16f, 16f, r5));
                float y = height(x, z);
                // the curl follows the height, so short blades stay upright
                tmp.Add(Matrix4x4.TRS(new Vector3(x, y, z), rot, new Vector3(w, h, w * h / 0.45f)));
                if (y < minY) minY = y;
                if (y > maxY) maxY = y;
            }
            if (tmp.Count == 0) continue;
            var c = new Cell { mats = tmp.ToArray(), count = tmp.Count };
            var b = new Bounds();
            b.SetMinMax(new Vector3(cx0, minY, cz0), new Vector3(cx0 + FringeCell, maxY + 0.3f, cz0 + FringeCell));
            c.bounds = b;
            fringe.Add(c);
        }
    }

    // One curved, tapering blade: two quads and a tip, bent forward as it rises.
    public static Mesh MakeBlade()
    {
        const float w = 0.055f;
        float[] ys = { 0f, 0.38f, 0.72f };
        float[] ws = { 1f, 0.82f, 0.5f };
        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tr = new List<int>();
        for (int i = 0; i < ys.Length; i++)
        {
            float z = 0.28f * ys[i] * ys[i];
            v.Add(new Vector3(-w * ws[i], ys[i], z)); uv.Add(new Vector2(0, ys[i]));
            v.Add(new Vector3(w * ws[i], ys[i], z)); uv.Add(new Vector2(1, ys[i]));
        }
        v.Add(new Vector3(0, 1f, 0.28f)); uv.Add(new Vector2(0.5f, 1f));
        for (int i = 0; i < ys.Length - 1; i++)
        {
            int a = i * 2;
            tr.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
        }
        tr.AddRange(new[] { 4, 6, 5 });
        var m = new Mesh { name = "Blade" };
        m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tr, 0);
        var nrm = new Vector3[v.Count];
        for (int i = 0; i < nrm.Length; i++) nrm[i] = Vector3.up;
        m.normals = nrm;
        m.RecalculateBounds();
        return m;
    }

    void Update()
    {
        if (cells == null) return;
        if (mowDirty) { mowDirty = false; mowTex.LoadRawTextureData(mowPx); mowTex.Apply(false); }
        var cam = cullCam != null ? cullCam : Camera.main;
        if (cam == null) return;
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        var cp = cam.transform.position;
        for (int cx = 0; cx < nx; cx++)
        for (int cz = 0; cz < nz; cz++)
        {
            var c = cells[cx, cz];
            if (c == null || (c.count == 0 && c.stubCount == 0)) continue;
            if (!GeometryUtility.TestPlanesAABB(planes, c.bounds)) continue;
            // Far cells draw a random subset of wider blades: same look, a fraction of the cost.
            float d = Vector3.Distance(cp, c.bounds.center);
            float qd = Quality == 2 ? 1f : Quality == 1 ? 0.7f : 0.45f;
            int lod = d < LodDist[0] * qd ? 0 : d < LodDist[1] * qd ? 1 : 2;
            int qdiv = lod == 2 ? (Quality == 2 ? 1 : Quality == 1 ? 2 : 4) : 1;
            if (indirect)
            {
                if (c.dirty || c.stubDirty) Upload(c);
                if (c.count > 0) Draw(c, lod, matBuf, LodWidth[lod], 0f);
                if (c.stubCount > 0 && d < StubDist[1]) Draw(c, d < StubDist[0] ? 3 : 4, stubBuf, StubWidth, 1f);
                continue;
            }
            if (c.count > 0)
            {
                int count = Mathf.Max(1, c.count / (LodDiv[lod] * qdiv));
                Graphics.DrawMeshInstanced(blade, 0, mat, c.mats, count, lodBlocks[lod], ShadowCastingMode.Off, false);
            }
            if (c.stubCount > 0 && d < StubDist[1] * qd)
            {
                int sc = d < StubDist[0] ? c.stubCount : Mathf.Max(1, c.stubCount / 2);
                Graphics.DrawMeshInstanced(blade, 0, mat, c.stubs, sc, stubBlock, ShadowCastingMode.Off, false);
            }
        }
        foreach (var c in fringe)
        {
            if (!GeometryUtility.TestPlanesAABB(planes, c.bounds)) continue;
            // short grass vanishes into the ground texture quickly: thin it hard with distance
            float d = Vector3.Distance(cp, c.bounds.center);
            if (d > (Quality == 0 ? 60f : 110f)) continue;
            int lod = d < 25f ? 0 : d < 55f ? 1 : 2;
            int div = lod == 0 ? 1 : lod == 1 ? 3 : 8;
            Graphics.DrawMeshInstanced(blade, 0, mat, c.mats, Mathf.Max(1, c.count / div), lodBlocks[lod], ShadowCastingMode.Off, false);
        }
    }

    void Range(float lo, float hi, float min, int n, out int a, out int b)
    {
        a = Mathf.Clamp(Mathf.FloorToInt((lo - min) / CellSize), 0, n - 1);
        b = Mathf.Clamp(Mathf.FloorToInt((hi - min) / CellSize), 0, n - 1);
    }

    // Removes up to max blades within r of p (XZ distance). max == 1 picks the nearest blade.
    public int Remove(Vector3 p, float r, int max) => Remove(new GroundSegment(p, p), r, max);

    public int Remove(GroundSegment pass, float r, int max, Vector3? spare = null, float spareRadius = 0f)
    {
        if (cells == null || max <= 0) return 0;
        float r2 = r * r;
        Range(Mathf.Min(pass.start.x, pass.end.x) - r, Mathf.Max(pass.start.x, pass.end.x) + r, MinX, nx, out int cx0, out int cx1);
        Range(Mathf.Min(pass.start.y, pass.end.y) - r, Mathf.Max(pass.start.y, pass.end.y) + r, MinZ, nz, out int cz0, out int cz1);
        int removed = 0;

        bool Preserved(Matrix4x4 m)
        {
            if (!spare.HasValue) return false;
            float dx = m.m03 - spare.Value.x, dz = m.m23 - spare.Value.z;
            return dx*dx + dz*dz <= spareRadius*spareRadius;
        }

        if (max == 1)
        {
            Cell best = null;
            int bestI = -1;
            float bestD = r2;
            for (int cx = cx0; cx <= cx1; cx++)
            for (int cz = cz0; cz <= cz1; cz++)
            {
                var c = cells[cx, cz];
                if (c == null) continue;
                for (int i = 0; i < c.count; i++)
                {
                    float d = pass.DistanceSquared(c.mats[i].m03, c.mats[i].m23);
                    if (d <= bestD && !Preserved(c.mats[i])) { bestD = d; best = c; bestI = i; }
                }
            }
            if (best != null)
            {
                Cut(best, bestI);
                best.mats[bestI] = best.mats[--best.count];
                best.dirty = true;
                removed = 1;
            }
        }
        else
        {
            for (int cx = cx0; cx <= cx1 && removed < max; cx++)
            for (int cz = cz0; cz <= cz1 && removed < max; cz++)
            {
                var c = cells[cx, cz];
                if (c == null) continue;
                for (int i = c.count - 1; i >= 0 && removed < max; i--)
                {
                    if (pass.DistanceSquared(c.mats[i].m03, c.mats[i].m23) > r2 || Preserved(c.mats[i])) continue;
                    Cut(c, i);
                    c.mats[i] = c.mats[--c.count];
                    c.dirty = true;
                    removed++;
                }
            }
        }
        Remaining -= removed;
        return removed;
    }

    // ---------------------------------------------------------------- dev queries (PlaytestBot)

    // Nearest blade to p among cells that still hold at least minLeft blades and whose centre lies at
    // least minDist away (XZ). Cheap enough to call several times a second.
    public bool NearestBlade(Vector3 p, int minLeft, float minDist, out Vector3 found)
    {
        found = p;
        if (cells == null) return false;
        Cell best = null; float bd = float.MaxValue, md = minDist * minDist;
        foreach (var c in cells)
        {
            if (c == null || c.count < Mathf.Max(1, minLeft)) continue;
            float dx = c.bounds.center.x - p.x, dz = c.bounds.center.z - p.z, d = dx * dx + dz * dz;
            if (d < md || d >= bd) continue;
            bd = d; best = c;
        }
        if (best == null) return false;
        float bb = float.MaxValue;
        for (int i = 0; i < best.count; i++)
        {
            var m = best.mats[i];
            float dx = m.m03 - p.x, dz = m.m23 - p.z, d = dx * dx + dz * dz;
            if (d < bb) { bb = d; found = new Vector3(m.m03, m.m13, m.m23); }
        }
        return true;
    }

    // Used to find the next visible island after only scattered grass remains.
    internal bool NearestOutside(Vector3 from,Vector3? protectedTuft,float protectedRadius,out Vector3 found)
    {
        float best=float.PositiveInfinity;found=from;
        foreach(var cell in cells)
        {
            if(cell==null || cell.count==0)continue;
            for(int i=0;i<cell.count;i++)
            {
                var m=cell.mats[i];float x=m.m03,z=m.m23;
                if(protectedTuft.HasValue)
                {
                    var t=protectedTuft.Value;
                    if((x-t.x)*(x-t.x)+(z-t.z)*(z-t.z)<=protectedRadius*protectedRadius)continue;
                }
                float dx=x-from.x,dz=z-from.z,dist=dx*dx+dz*dz;
                if(dist>=best)continue;
                best=dist;found=new Vector3(x,m.m13,z);
            }
        }
        return best<float.PositiveInfinity;
    }

    // Blades left within r of p (XZ), counting no further than cap.
    public int CountWithin(Vector3 p, float r, int cap = int.MaxValue)
    {
        if (cells == null) return 0;
        float r2 = r * r; int n = 0;
        Range(p.x - r, p.x + r, MinX, nx, out int cx0, out int cx1);
        Range(p.z - r, p.z + r, MinZ, nz, out int cz0, out int cz1);
        for (int cx = cx0; cx <= cx1; cx++)
        for (int cz = cz0; cz <= cz1; cz++)
        {
            var c = cells[cx, cz];
            if (c == null) continue;
            for (int i = 0; i < c.count; i++)
            {
                float dx = c.mats[i].m03 - p.x, dz = c.mats[i].m23 - p.z;
                if (dx * dx + dz * dz <= r2 && ++n >= cap) return n;
            }
        }
        return n;
    }

    // Centre of the (2k+1)^2 block of cells holding the most blades, between minDist and maxDist of p.
    public bool DensestBlock(Vector3 p, float minDist, float maxDist, int k, out Vector3 centre)
    {
        centre = p;
        if (cells == null) return false;
        int best = 0;
        for (int cx = 0; cx < nx; cx++)
        for (int cz = 0; cz < nz; cz++)
        {
            float x = MinX + (cx + 0.5f) * CellSize, z = MinZ + (cz + 0.5f) * CellSize;
            float d = Mathf.Sqrt((x - p.x) * (x - p.x) + (z - p.z) * (z - p.z));
            if (d < minDist || d > maxDist) continue;
            int sum = 0;
            for (int i = Mathf.Max(0, cx - k); i <= Mathf.Min(nx - 1, cx + k); i++)
            for (int j = Mathf.Max(0, cz - k); j <= Mathf.Min(nz - 1, cz + k); j++) { var c = cells[i, j]; if (c != null) sum += c.count; }
            if (sum > best) { best = sum; centre = new Vector3(x, 0f, z); }
        }
        return best > 0;
    }

    // Removes every blade except those within r of p. Used by the test cheat and the demo.
    public int RemoveAllExcept(Vector3 p, float r)
    {
        if (cells == null) return 0;
        float r2 = r * r;
        int removed = 0;
        foreach (var c in cells)
        {
            if (c == null) continue;
            for (int i = c.count - 1; i >= 0; i--)
            {
                float dx = c.mats[i].m03 - p.x, dz = c.mats[i].m23 - p.z;
                if (r > 0f && dx * dx + dz * dz <= r2) continue;
                Cut(c, i);
                c.mats[i] = c.mats[--c.count];
                c.dirty = true;
                removed++;
            }
        }
        Remaining -= removed;
        return removed;
    }
}
