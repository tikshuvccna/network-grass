using System.Collections.Generic;
using UnityEngine;

// First-person grips built from a generated "glove holding the tool" model. The generator paints the
// tool flat cyan, so every triangle can be sorted by its texture colour: the glove triangles become the
// hand mesh, the cyan ones only tell us where the tool sits inside the grip. Our own (rigged) tool model is
// then registered onto that cyan shape by principal axes, picking whichever of the 24 axis-aligned
// rotations overlaps best, so the fingers land on the real tool and its open / close animation survives.
public static class GripFit
{
    public class Result
    {
        public Mesh glove;              // glove-only mesh, in the generated model's mesh space
        public Material[] materials;
        public Vector3 toolPos;         // our tool's root placement inside that same space
        public Quaternion toolRot;
        public float toolScale;
        public Vector3 ourCentre;       // our tool's centroid and principal axes, in its root space
        public Vector3[] ourAxes;
    }

    // Turns our tool end for end inside the grip (180 degrees about one of its own principal axes, around
    // its centroid). For tools whose cyan copy is mostly hidden in the fist, overlap alone cannot tell
    // which end is which.
    public static Result Flipped(Result r, int axis)
    {
        if (r == null || axis < 0) return r;
        var q = Quaternion.AngleAxis(180f, r.ourAxes[axis]);
        var c = r.ourCentre;
        return new Result
        {
            glove = r.glove, materials = r.materials, toolScale = r.toolScale, ourCentre = c, ourAxes = r.ourAxes,
            toolRot = r.toolRot * q,
            toolPos = r.toolPos + r.toolRot * ((c - q * c) * r.toolScale),
        };
    }

    static readonly Dictionary<string, Result> cache = new Dictionary<string, Result>();

    // holdModel: Resources/Models name of the generated grip. toolModel: our tool's Resources/Models name.
    public static Result Get(string holdModel, string toolModel)
    {
        string key = holdModel + "|" + toolModel;
        if (cache.TryGetValue(key, out var hit)) return hit;
        cache[key] = null;
        var holdPrefab = Resources.Load<GameObject>("Models/" + holdModel);
        var toolPrefab = Resources.Load<GameObject>("Models/" + toolModel);
        if (holdPrefab == null || toolPrefab == null) return null;
        var mf = holdPrefab.GetComponentInChildren<MeshFilter>();
        var mr = holdPrefab.GetComponentInChildren<MeshRenderer>();
        if (mf == null || mf.sharedMesh == null || mr == null) return null;

        var mesh = mf.sharedMesh;
        var tex = MainTex(mr.sharedMaterial);
        if (tex == null) return null;
        var px = Readback(tex, 512);
        var verts = mesh.vertices; var uvs = mesh.uv; var tris = mesh.triangles;

        var gloveTris = new List<int>(tris.Length);
        var toolPts = new List<Vector3>();
        for (int t = 0; t < tris.Length; t += 3)
        {
            int a = tris[t], b = tris[t + 1], c = tris[t + 2];
            int votes = (Cyan(px, uvs[a]) ? 1 : 0) + (Cyan(px, uvs[b]) ? 1 : 0) + (Cyan(px, uvs[c]) ? 1 : 0)
                      + (Cyan(px, (uvs[a] + uvs[b] + uvs[c]) / 3f) ? 1 : 0);
            if (votes >= 2) { toolPts.Add(verts[a]); toolPts.Add(verts[b]); toolPts.Add(verts[c]); }
            else { gloveTris.Add(a); gloveTris.Add(b); gloveTris.Add(c); }
        }
        if (toolPts.Count < 30) { Debug.LogWarning("GripFit: no cyan tool found in " + holdModel); return null; }

        var glove = new Mesh { name = holdModel + "_glove", indexFormat = mesh.indexFormat };
        glove.vertices = verts; glove.uv = uvs; glove.normals = mesh.normals;
        if (mesh.tangents != null && mesh.tangents.Length == verts.Length) glove.tangents = mesh.tangents;
        glove.SetTriangles(gloveTris, 0);
        glove.RecalculateBounds();

        // our tool's points in its prefab root space
        var ourPts = new List<Vector3>();
        var root = toolPrefab.transform;
        foreach (var f in toolPrefab.GetComponentsInChildren<MeshFilter>())
        {
            if (f.sharedMesh == null) continue;
            var m = root.worldToLocalMatrix * f.transform.localToWorldMatrix;
            foreach (var v in f.sharedMesh.vertices) ourPts.Add(m.MultiplyPoint3x4(v));
        }

        Pca(toolPts, out var cGen, out var aGen, out var eGen);
        Pca(ourPts, out var cOur, out var aOur, out var eOur);
        float scale = Span(toolPts, cGen, aGen[0]) / Mathf.Max(1e-5f, Span(ourPts, cOur, aOur[0]));

        // try every proper signed permutation of our axes onto the generated ones; keep the best overlap
        var genSample = Sample(toolPts, 1500);
        var ourSample = Sample(ourPts, 350);
        Quaternion best = Quaternion.identity; float bestErr = float.MaxValue;
        int[][] perms = { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } };
        foreach (var p in perms)
        for (int s = 0; s < 8; s++)
        {
            var src = new Vector3[3];
            for (int k = 0; k < 3; k++) src[k] = aOur[p[k]] * (((s >> k) & 1) == 0 ? 1f : -1f);
            if (Vector3.Dot(Vector3.Cross(src[0], src[1]), src[2]) < 0f) continue;   // reflections are not rotations
            // rotation taking src[k] onto aGen[k]
            var rot = Quaternion.LookRotation(aGen[2], aGen[1]) * Quaternion.Inverse(Quaternion.LookRotation(src[2], src[1]));
            float err = 0f;
            foreach (var q in ourSample)
            {
                var w = cGen + rot * ((q - cOur) * scale);
                float d = float.MaxValue;
                foreach (var g in genSample) { float dd = (g - w).sqrMagnitude; if (dd < d) d = dd; }
                err += d;
            }
            if (err < bestErr) { bestErr = err; best = rot; }
        }

        var r = new Result
        {
            glove = glove,
            materials = mr.sharedMaterials,
            toolRot = best,
            toolScale = scale,
            toolPos = cGen - best * (cOur * scale),
            ourCentre = cOur,
            ourAxes = aOur,
        };
        cache[key] = r;
        return r;
    }

    static Texture MainTex(Material m)
    {
        if (m == null) return null;
        if (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture") != null) return m.GetTexture("baseColorTexture");
        if (m.HasProperty("_MainTex")) return m.GetTexture("_MainTex");
        return null;
    }

    struct Px { public Color32[] c; public int w, h; }

    static Px Readback(Texture tex, int size)
    {
        // remember the active target before Blit, which leaves its destination active
        var prev = RenderTexture.active;
        var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(tex, rt);
        RenderTexture.active = rt;
        var cpu = new Texture2D(size, size, TextureFormat.RGBA32, false);
        cpu.ReadPixels(new Rect(0, 0, size, size), 0, 0); cpu.Apply();
        RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt);
        var px = new Px { c = cpu.GetPixels32(), w = size, h = size };
        Object.Destroy(cpu);
        return px;
    }

    // The generator's flat cyan: strong green and blue, little red. Lime trims and charcoal fabric fail it.
    static bool Cyan(Px px, Vector2 uv)
    {
        int x = Mathf.Clamp((int)(Mathf.Repeat(uv.x, 1f) * px.w), 0, px.w - 1);
        int y = Mathf.Clamp((int)(Mathf.Repeat(uv.y, 1f) * px.h), 0, px.h - 1);
        var c = px.c[y * px.w + x];
        return c.b > 110 && c.g > 90 && c.b - c.r > 70 && c.g - c.r > 50;
    }

    static List<Vector3> Sample(List<Vector3> pts, int n)
    {
        if (pts.Count <= n) return pts;
        var o = new List<Vector3>(n);
        float step = pts.Count / (float)n;
        for (int i = 0; i < n; i++) o.Add(pts[(int)(i * step)]);
        return o;
    }

    static float Span(List<Vector3> pts, Vector3 c, Vector3 axis)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (var p in pts) { float d = Vector3.Dot(p - c, axis); lo = Mathf.Min(lo, d); hi = Mathf.Max(hi, d); }
        return hi - lo;
    }

    // Principal axes, longest first (Jacobi eigen solve of the 3x3 covariance).
    static void Pca(List<Vector3> pts, out Vector3 c, out Vector3[] axes, out float[] ev)
    {
        c = Vector3.zero;
        foreach (var p in pts) c += p;
        c /= pts.Count;
        var a = new double[3, 3];
        foreach (var p in pts)
        {
            var d = p - c;
            double[] v = { d.x, d.y, d.z };
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) a[i, j] += v[i] * v[j];
        }
        var V = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
        for (int sweep = 0; sweep < 30; sweep++)
        for (int p = 0; p < 2; p++)
        for (int q = p + 1; q < 3; q++)
        {
            if (System.Math.Abs(a[p, q]) < 1e-12) continue;
            double th = 0.5 * System.Math.Atan2(2 * a[p, q], a[q, q] - a[p, p]);
            double cs = System.Math.Cos(th), sn = System.Math.Sin(th);
            for (int k = 0; k < 3; k++)
            {
                double akp = a[k, p], akq = a[k, q];
                a[k, p] = cs * akp - sn * akq; a[k, q] = sn * akp + cs * akq;
            }
            for (int k = 0; k < 3; k++)
            {
                double apk = a[p, k], aqk = a[q, k];
                a[p, k] = cs * apk - sn * aqk; a[q, k] = sn * apk + cs * aqk;
            }
            for (int k = 0; k < 3; k++)
            {
                double vkp = V[k, p], vkq = V[k, q];
                V[k, p] = cs * vkp - sn * vkq; V[k, q] = sn * vkp + cs * vkq;
            }
        }
        var idx = new[] { 0, 1, 2 };
        System.Array.Sort(idx, (i, j) => a[j, j].CompareTo(a[i, i]));
        axes = new Vector3[3]; ev = new float[3];
        for (int k = 0; k < 3; k++)
        {
            int i = idx[k];
            axes[k] = new Vector3((float)V[0, i], (float)V[1, i], (float)V[2, i]).normalized;
            ev[k] = (float)a[i, i];
        }
        // keep the frame right-handed so LookRotation pairs stay proper rotations
        if (Vector3.Dot(Vector3.Cross(axes[0], axes[1]), axes[2]) < 0f) axes[2] = -axes[2];
    }
}
