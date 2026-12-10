using System.Collections.Generic;
using UnityEngine;

// Makes a single-shell generated hand tool move without tearing it apart.
//  Pinch      - tweezers: the prongs bend like a cantilever spring until the tips meet (smooth vertex deformation).
//  Snip       - open scissors / shears: two X-crossing halves turn about the screw; the rotation fades out
//               around the screw so the welded shell twists there instead of ripping.
//  SnipClosed - scissors modelled shut: blades are merged into one, so the tool is rebuilt from two whole
//               copies (each keeping the blade and one handle) that fan open about the screw.
// Frame, screw and the arms are found from the geometry: PCA for the plane, the thickest spot (screw head)
// for the pivot, and an angular histogram around the pivot for the arms.
public class ToolRig : MonoBehaviour
{
    public enum Kind { Pinch, Snip, SnipClosed }

    public float amount;      // 0 = as modelled, 1 = the other pose (closed for open tools, open for shut ones)
    public float closeAngle;  // Snip*: degrees each half turns at amount 1. Pinch: tip travel, 1 = tips meet.

    Kind kind;
    Mesh dyn; Vector3[] baseV, baseN, outV, outN; float[] wgt;
    Vector3 pivot, axis, slide;
    float last = float.NaN;
    Transform ha, hb;
    Transform meshT;
    readonly List<(Transform t, float w)> followers = new List<(Transform, float)>();
    public Vector3 PivotWorld => meshT != null ? meshT.TransformPoint(pivot) : transform.position;

    // Snip tools: returns a transform sitting on the screw that turns with whichever half owns the
    // point (a hand on a handle). Things parented to it open and close with that handle.
    public Transform Follow(Vector3 worldPoint)
    {
        if (kind != Kind.Snip || meshT == null || baseV == null) return null;
        var local = meshT.InverseTransformPoint(worldPoint);
        int best = 0; float bd = float.MaxValue;
        for (int i = 0; i < baseV.Length; i++) { float d = (baseV[i] - local).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
        var f = new GameObject("Half").transform;
        f.SetParent(meshT, false);
        f.localPosition = pivot;
        followers.Add((f, wgt[best]));
        return f;
    }

    void LateUpdate()
    {
        float k = Mathf.Clamp(amount, -0.6f, 1.25f);
        foreach (var (t, w) in followers) if (t != null) t.localRotation = Quaternion.AngleAxis(closeAngle * k * w, axis);
        if (kind == Kind.SnipClosed)
        {
            if (ha == null) return;
            ha.localRotation = Quaternion.AngleAxis(closeAngle * k, axis);
            hb.localRotation = Quaternion.AngleAxis(-closeAngle * k, axis);
            return;
        }
        if (dyn == null || Mathf.Abs(k - last) < 1e-4f) return;
        last = k;
        int n = baseV.Length;
        if (kind == Kind.Pinch)
        {
            var d = slide * (k * closeAngle);
            for (int i = 0; i < n; i++) outV[i] = baseV[i] + d * wgt[i];
            dyn.vertices = outV;
        }
        else
        {
            for (int i = 0; i < n; i++)
            {
                float w = wgt[i];
                if (w == 0f) { outV[i] = baseV[i]; outN[i] = baseN[i]; continue; }
                var q = Quaternion.AngleAxis(closeAngle * k * w, axis);
                outV[i] = pivot + q * (baseV[i] - pivot);
                outN[i] = q * baseN[i];
            }
            dyn.vertices = outV; dyn.normals = outN;
        }
        dyn.RecalculateBounds();
    }

    void OnDestroy() { if (dyn != null) Destroy(dyn); }

    public static ToolRig Build(GameObject root, Kind kind)
    {
        var mf = root.GetComponentInChildren<MeshFilter>();
        var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
        if (mf == null || mr == null || mf.sharedMesh == null || !mf.sharedMesh.isReadable) return null;
        var mesh = mf.sharedMesh;
        var V = mesh.vertices;
        int n = V.Length;
        var c = Vector3.zero;
        foreach (var p in V) c += p;
        c /= n;
        Axes(V, c, out var e1, out var e2, out var e3);

        var rig = root.AddComponent<ToolRig>();
        rig.kind = kind;
        bool ok = kind == Kind.Pinch ? rig.SetupPinch(mf, V, c, e1, e2) : rig.SetupSnip(mf, mr, V, c, e1, e3);
        if (!ok) { Destroy(rig); return null; }
        return rig;
    }

    // ---------- tweezers ----------
    bool SetupPinch(MeshFilter mf, Vector3[] V, Vector3 c, Vector3 e1, Vector3 e2)
    {
        int n = V.Length;
        var U = new float[n]; var W = new float[n];
        float umin = float.MaxValue, umax = float.MinValue;
        for (int i = 0; i < n; i++)
        {
            var p = V[i] - c; U[i] = Vector3.Dot(p, e1); W[i] = Vector3.Dot(p, e2);
            umin = Mathf.Min(umin, U[i]); umax = Mathf.Max(umax, U[i]);
        }
        const int B = 64;
        var lo = new float[B]; var hi = new float[B]; var cnt = new int[B];
        for (int k = 0; k < B; k++) { lo[k] = float.MaxValue; hi[k] = float.MinValue; }
        int Bin(float u) => Mathf.Clamp((int)((u - umin) / (umax - umin) * B), 0, B - 1);
        for (int i = 0; i < n; i++) { int k = Bin(U[i]); lo[k] = Mathf.Min(lo[k], W[i]); hi[k] = Mathf.Max(hi[k], W[i]); cnt[k]++; }
        var mid = new float[B];
        for (int k = 0; k < B; k++) mid[k] = cnt[k] > 0 ? (lo[k] + hi[k]) * 0.5f : 0f;
        for (int k = 1; k < B; k++) if (cnt[k] == 0) mid[k] = mid[k - 1];
        // inner gap between the prongs per slice (0 where the shell is solid)
        var inHi = new float[B]; var inLo = new float[B];
        for (int k = 0; k < B; k++) { inHi[k] = float.MaxValue; inLo[k] = float.MinValue; }
        for (int i = 0; i < n; i++)
        {
            int k = Bin(U[i]);
            if (W[i] >= mid[k]) inHi[k] = Mathf.Min(inHi[k], W[i]); else inLo[k] = Mathf.Max(inLo[k], W[i]);
        }
        var gap = new float[B];
        for (int k = 0; k < B; k++) gap[k] = (inHi[k] < float.MaxValue && inLo[k] > float.MinValue) ? Mathf.Max(0f, inHi[k] - inLo[k]) : 0f;
        float G(int from, int to) { float s = 0; int m = 0; for (int k = from; k < to; k++) { s += gap[k]; m++; } return m > 0 ? s / m : 0; }
        bool hingeLow = G(0, B / 6) < G(B - B / 6, B);
        // the very tips are ragged slices where the centre line drifts; carry it over from just below them
        {
            int from = (int)(B * 0.9f);
            int src = hingeLow ? from : B - 1 - from;
            for (int s = from + 1; s < B; s++) { int k = hingeLow ? s : B - 1 - s; mid[k] = mid[src]; }
        }
        float maxGap = 0f; for (int k = 0; k < B; k++) maxGap = Mathf.Max(maxGap, gap[k]);
        if (maxGap <= 0f) return false;

        // walk from the hinge to where the prongs part (the crotch), and measure the opening near the tips
        float t0 = 0f;
        for (int s = 0; s < B; s++) { int k = hingeLow ? s : B - 1 - s; if (gap[k] > maxGap * 0.2f) { t0 = (float)s / B; break; } }
        var tipGaps = new List<float>();
        for (int s = (int)(B * 0.78f); s < (int)(B * 0.95f); s++) { int k = hingeLow ? s : B - 1 - s; if (gap[k] > 0f) tipGaps.Add(gap[k]); }
        tipGaps.Sort();
        float tipGap = tipGaps.Count > 0 ? tipGaps[tipGaps.Count / 2] : maxGap;

        wgt = new float[n];
        for (int i = 0; i < n; i++)
        {
            int k = Bin(U[i]);
            float t = hingeLow ? (U[i] - umin) / (umax - umin) : (umax - U[i]) / (umax - umin);
            float tau = Mathf.Clamp01((t - t0) / Mathf.Max(0.05f, 1f - t0));
            float beam = tau * tau * (3f - tau) * 0.5f;           // cantilever deflection shape, 1 at the tip
            float soft = Mathf.Max(1e-5f, Mathf.Max(gap[k], tipGap * 0.3f) * 0.35f);
            float side = Mathf.Clamp((W[i] - mid[k]) / soft, -1f, 1f);
            wgt[i] = -side * beam;
        }
        slide = e2 * (tipGap * 0.5f);
        closeAngle = 1f;
        MakeDynamic(mf, V);
        return true;
    }

    // ---------- scissors / shears ----------
    bool SetupSnip(MeshFilter mf, MeshRenderer mr, Vector3[] V, Vector3 c, Vector3 a, Vector3 nrm)
    {
        int n = V.Length;
        meshT = mf.transform;
        var bdir = Vector3.Cross(nrm, a).normalized;
        var N = new float[n];
        float nmin = float.MaxValue, nmax = float.MinValue;
        for (int i = 0; i < n; i++) { N[i] = Vector3.Dot(V[i] - c, nrm); nmin = Mathf.Min(nmin, N[i]); nmax = Mathf.Max(nmax, N[i]); }

        // the screw head sticks out on both faces: its outermost vertices mark the pivot
        float band = (nmax - nmin) * 0.08f;
        Vector2 ps = Vector2.zero; int pc = 0;
        var head = new List<Vector2>();
        for (int i = 0; i < n; i++)
            if (N[i] > nmax - band || N[i] < nmin + band)
            {
                var p = V[i] - c; var q = new Vector2(Vector3.Dot(p, a), Vector3.Dot(p, bdir));
                head.Add(q); ps += q; pc++;
            }
        if (pc == 0) return false;
        var pv = ps / pc;
        float rr = 0f; foreach (var q in head) rr += (q - pv).sqrMagnitude; rr = Mathf.Sqrt(rr / pc);
        float ext = 0f;
        var P = new Vector2[n];
        for (int i = 0; i < n; i++) { var p = V[i] - c; P[i] = new Vector2(Vector3.Dot(p, a), Vector3.Dot(p, bdir)) - pv; ext = Mathf.Max(ext, P[i].magnitude); }
        float R = Mathf.Clamp(rr * 1.4f, ext * 0.03f, ext * 0.12f);
        pivot = c + a * pv.x + bdir * pv.y;

        if (kind == Kind.Snip)
        {
            // an X is two straight pieces through the screw: find their two line directions (angle mod 180),
            // weighting far vertices more so curved grips do not pull the estimate around
            const int OB = 90;
            var oh = new float[OB];
            for (int i = 0; i < n; i++)
            {
                float r = P[i].magnitude; if (r < R * 2.5f) continue;
                float th = Mathf.Repeat(Mathf.Atan2(P[i].y, P[i].x) * Mathf.Rad2Deg, 180f);
                oh[Mathf.Clamp((int)(th / 2f), 0, OB - 1)] += r;
            }
            var os = new float[OB];
            for (int k = 0; k < OB; k++) for (int d = -3; d <= 3; d++) os[k] += oh[(k + d + OB) % OB] * (4 - Mathf.Abs(d));
            int p1 = 0; for (int k = 1; k < OB; k++) if (os[k] > os[p1]) p1 = k;
            int p2 = -1;
            for (int k = 0; k < OB; k++)
            {
                float dd = Mathf.Abs(Mathf.DeltaAngle(k * 4f, p1 * 4f) ) ; // in doubled space: 180 periodic -> 360
                if (dd < 30f) continue;
                if (p2 < 0 || os[k] > os[p2]) p2 = k;
            }
            if (p2 < 0) return false;
            float phA = p1 * 2f + 1f, phB = p2 * 2f + 1f;
            float LineDist(Vector2 q, float ph) { float th = Mathf.Atan2(q.y, q.x) * Mathf.Rad2Deg; return Mathf.Abs(Mathf.DeltaAngle(th * 2f, ph * 2f)) * 0.5f; }
            float dAB = Mathf.DeltaAngle(phA * 2f, phB * 2f) * 0.5f;   // in (-90, 90]: the narrow angle between the lines
            axis = nrm * (dAB > 0 ? 1f : -1f);                        // piece A turns towards B, B towards A
            closeAngle = Mathf.Abs(dAB) * 0.5f * 0.95f;
            wgt = new float[n];
            for (int i = 0; i < n; i++)
            {
                float r = P[i].magnitude;
                float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(R * 0.8f, R * 2.2f, r));
                float da = LineDist(P[i], phA), db = LineDist(P[i], phB);
                // soften the hand-over only where the two pieces are equally likely
                float side = Mathf.Clamp((db - da) / 6f, -1f, 1f);
                wgt[i] = side * fade;
            }
            MakeDynamic(mf, V);
            return true;
        }

        // shut scissors: the screw sits towards the blade end of the long axis, so the blade points that way;
        // the line from the screw along the blade splits the two handles (finger loops included)
        var bladeDir = new Vector2(pv.x >= 0f ? 1f : -1f, 0f);
        int Side(Vector2 q) => (bladeDir.x * q.y - bladeDir.y * q.x) >= 0f ? 1 : 2;   // 1 = left of the blade line
        axis = nrm * -1f;   // copy 1 keeps the left handle and turns it further left, copy 2 mirrors it
        closeAngle = 13f;
        int h1 = 1, h2 = 2;

        var mesh = mf.sharedMesh;
        // vertices sharing a position count as one, so UV seams do not break connectivity
        var weld = new int[n];
        {
            var map = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < n; i++)
            {
                var key = Vector3Int.RoundToInt(V[i] * 20000f);
                if (!map.TryGetValue(key, out int id)) { id = map.Count; map[key] = id; }
                weld[i] = id;
            }
        }
        var shifted = new Vector3[n];
        for (int i = 0; i < n; i++) shifted[i] = V[i] - pivot;
        Mesh Copy(int dropArm, string suffix)
        {
            var m = Instantiate(mesh); m.name = mesh.name + suffix;
            m.vertices = shifted;
            for (int s = 0; s < mesh.subMeshCount; s++)
            {
                var tris = mesh.GetTriangles(s); var keep = new List<int>(tris.Length);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    var q = (P[tris[t]] + P[tris[t + 1]] + P[tris[t + 2]]) / 3f;
                    if (q.magnitude > R * 1.3f && Vector2.Dot(q, bladeDir) < R * 0.5f && Side(q) == dropArm) continue;
                    keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]);
                }
                m.SetTriangles(DropCrumbs(keep, weld), s);
            }
            m.RecalculateBounds();
            return m;
        }
        float lift = (nmax - nmin) * 0.03f;   // keeps the two coincident blades from z-fighting
        ha = Part(mf.transform, "HalfA", Copy(h2, "_A"), mr, pivot + nrm * lift);
        hb = Part(mf.transform, "HalfB", Copy(h1, "_B"), mr, pivot - nrm * lift);
        mr.enabled = false;
        return true;
    }

    // removes the small slivers a straight cut leaves behind (pieces not connected to the main body)
    static List<int> DropCrumbs(List<int> tris, int[] weld)
    {
        int m = 0; foreach (var w in weld) m = Mathf.Max(m, w + 1);
        var par = new int[m]; for (int i = 0; i < m; i++) par[i] = i;
        int F(int x) { while (par[x] != x) { par[x] = par[par[x]]; x = par[x]; } return x; }
        for (int t = 0; t < tris.Count; t += 3)
        {
            int a = F(weld[tris[t]]), b = F(weld[tris[t + 1]]); par[b] = a;
            int c = F(weld[tris[t + 2]]); par[c] = F(a);
        }
        var size = new Dictionary<int, int>();
        for (int t = 0; t < tris.Count; t += 3) { int r = F(weld[tris[t]]); size[r] = size.TryGetValue(r, out var s) ? s + 1 : 1; }
        int total = tris.Count / 3;
        var outT = new List<int>(tris.Count);
        for (int t = 0; t < tris.Count; t += 3)
            if (size[F(weld[tris[t]])] >= total * 0.04f) { outT.Add(tris[t]); outT.Add(tris[t + 1]); outT.Add(tris[t + 2]); }
        return outT;
    }

    void MakeDynamic(MeshFilter mf, Vector3[] V)
    {
        dyn = Instantiate(mf.sharedMesh);
        dyn.name = mf.sharedMesh.name + "_rig";
        dyn.MarkDynamic();
        baseV = V; baseN = dyn.normals;
        outV = new Vector3[V.Length]; outN = new Vector3[V.Length];
        System.Array.Copy(baseV, outV, V.Length);
        System.Array.Copy(baseN, outN, V.Length);
        mf.sharedMesh = dyn;
    }

    static Transform Part(Transform meshT, string name, Mesh m, MeshRenderer src, Vector3 at)
    {
        var hinge = new GameObject(name).transform;
        hinge.SetParent(meshT, false);
        hinge.localPosition = at;
        var g = new GameObject("Mesh");
        g.transform.SetParent(hinge, false);
        g.AddComponent<MeshFilter>().sharedMesh = m;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterials = src.sharedMaterials;
        r.shadowCastingMode = src.shadowCastingMode;
        g.layer = src.gameObject.layer;
        return hinge;
    }

    // principal axes, largest variance first (Jacobi on the 3x3 covariance)
    static void Axes(Vector3[] V, Vector3 c, out Vector3 e1, out Vector3 e2, out Vector3 e3)
    {
        double[,] A = new double[3, 3];
        foreach (var p0 in V)
        {
            var p = p0 - c;
            A[0, 0] += p.x * p.x; A[0, 1] += p.x * p.y; A[0, 2] += p.x * p.z;
            A[1, 1] += p.y * p.y; A[1, 2] += p.y * p.z; A[2, 2] += p.z * p.z;
        }
        A[1, 0] = A[0, 1]; A[2, 0] = A[0, 2]; A[2, 1] = A[1, 2];
        var E = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
        for (int it = 0; it < 60; it++)
        {
            int p = 0, q = 1;
            if (System.Math.Abs(A[0, 2]) > System.Math.Abs(A[p, q])) { p = 0; q = 2; }
            if (System.Math.Abs(A[1, 2]) > System.Math.Abs(A[p, q])) { p = 1; q = 2; }
            if (System.Math.Abs(A[p, q]) < 1e-12) break;
            double th = 0.5 * System.Math.Atan2(2 * A[p, q], A[q, q] - A[p, p]);
            double cs = System.Math.Cos(th), sn = System.Math.Sin(th);
            for (int k = 0; k < 3; k++) { double x = A[k, p], y = A[k, q]; A[k, p] = cs * x - sn * y; A[k, q] = sn * x + cs * y; }
            for (int k = 0; k < 3; k++) { double x = A[p, k], y = A[q, k]; A[p, k] = cs * x - sn * y; A[q, k] = sn * x + cs * y; }
            for (int k = 0; k < 3; k++) { double x = E[k, p], y = E[k, q]; E[k, p] = cs * x - sn * y; E[k, q] = sn * x + cs * y; }
        }
        int[] idx = { 0, 1, 2 };
        System.Array.Sort(idx, (x, y) => A[y, y].CompareTo(A[x, x]));
        Vector3 Col(int k) => new Vector3((float)E[0, k], (float)E[1, k], (float)E[2, k]).normalized;
        e1 = Col(idx[0]); e2 = Col(idx[1]); e3 = Vector3.Cross(e1, e2).normalized;
    }
}
