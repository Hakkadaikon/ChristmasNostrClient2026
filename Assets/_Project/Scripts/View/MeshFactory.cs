using System;
using System.Collections.Generic;
using UnityEngine;

namespace XmasNostr.View;

static class TriangleListExtensions
{
    // AddRange に配列を渡すと面ごとに確保が起きるので、1つずつ足す
    extension(List<int> triangles)
    {
        public void AddTriangle(int a, int b, int c)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
        }

        /// <summary>四角形 a-b-c-d を、a-b-c と a-c-d に分けて足す。</summary>
        public void AddQuad(int a, int b, int c, int d)
        {
            triangles.AddTriangle(a, b, c);
            triangles.AddTriangle(a, c, d);
        }
    }
}

/// <summary>看板・積もった雪・雪玉などの手続きメッシュ。</summary>
public static class MeshFactory
{
    /// <summary>角丸の板。原点中心、表は -Z（カメラ側）。</summary>
    public static Mesh Board(float w, float h, float depth, float radius, Mesh reuse = null)
    {
        const int corner = 6;
        radius = Mathf.Min(radius, w * 0.5f, h * 0.5f);
        List<Vector2> outline = [];
        for (var c = 0; c < 4; c++)
        {
            var center = new Vector2((c is 0 or 3 ? 1 : -1) * (w * 0.5f - radius), (c < 2 ? 1 : -1) * (h * 0.5f - radius));
            for (var i = 0; i <= corner; i++)
            {
                var a = (c * 90 + 90f * i / corner) * Mathf.Deg2Rad;
                outline.Add(center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius);
            }
        }
        List<Vector3> v = [];
        List<Vector3> n = [];
        List<Vector2> uv = [];
        List<int> t = [];
        var bevel = Mathf.Min(0.035f, depth * 0.4f);
        int Ring(float inset, float z, Func<Vector2, Vector3> normal)
        {
            var start = v.Count;
            var k = new Vector2(1 - 2 * inset / w, 1 - 2 * inset / h);
            foreach (var o in outline)
            {
                v.Add(new Vector3(o.x * k.x, o.y * k.y, z));
                n.Add(normal(o));
                uv.Add(new Vector2(o.x * k.x, o.y * k.y) * 0.4f);
            }
            return start;
        }
        Vector3 Side(Vector2 o)
        {
            var d = new Vector2(o.x - Mathf.Clamp(o.x, -(w * 0.5f - radius), w * 0.5f - radius), o.y - Mathf.Clamp(o.y, -(h * 0.5f - radius), h * 0.5f - radius));
            return d.sqrMagnitude < 1e-8f ? Vector3.right : new Vector3(d.x, d.y, 0).normalized;
        }
        void Connect(int a, int b)
        {
            for (var i = 0; i < outline.Count; i++)
            {
                var j = (i + 1) % outline.Count;
                t.AddQuad(a + i, b + i, b + j, a + j);
            }
        }
        void Cap(int ring, bool front)
        {
            var c = v.Count;
            v.Add(new Vector3(0, 0, v[ring].z)); n.Add(front ? Vector3.back : Vector3.forward); uv.Add(Vector2.zero);
            for (var i = 0; i < outline.Count; i++)
            {
                var j = (i + 1) % outline.Count;
                if (front) t.AddTriangle(c, ring + j, ring + i);
                else t.AddTriangle(c, ring + i, ring + j);
            }
        }
        float f = -depth * 0.5f, b = depth * 0.5f;
        Cap(Ring(bevel, f, _ => Vector3.back), true);
        Connect(Ring(bevel, f, o => (Side(o) + Vector3.back * 2).normalized), Ring(0, f + bevel, o => (Side(o) * 2 + Vector3.back).normalized));
        Connect(Ring(0, f + bevel, Side), Ring(0, b, Side));
        Cap(Ring(0, b, _ => Vector3.forward), false);
        return Fill(reuse, "Board", v, n, uv, t);
    }

    /// <summary>板の上に積もった雪。下端が y=0。</summary>
    public static Mesh SnowCap(float w, float depth, float height, int seed, Mesh reuse = null)
    {
        const int across = 9;
        var along = Mathf.Max(12, (int)(w * 9));
        List<Vector3> v = [];
        List<Vector2> uv = [];
        List<int> t = [];
        for (var i = 0; i <= along; i++)
        {
            var u = i / (float)along;
            var x = (u - 0.5f) * w;
            var end = Mathf.Sqrt(Mathf.Clamp01(Mathf.Min(u, 1 - u) * w / 0.14f));
            var noise = Mathf.PerlinNoise(x * 1.7f + seed * 3.1f, seed * 0.7f);
            var hh = height * (0.55f + noise * 0.9f) * end;
            var drip = 0.03f + 0.10f * Mathf.Pow(Mathf.PerlinNoise(x * 3.3f + seed, 9.1f), 2) * end;
            for (var j = 0; j <= across; j++)
            {
                var a = Mathf.PI * j / across;
                var z = -Mathf.Cos(a) * (depth * 0.5f + 0.03f) * Mathf.Lerp(0.6f, 1, end);
                var y = Mathf.Pow(Mathf.Max(0, Mathf.Sin(a)), 0.7f) * hh;
                if (j == 0) y = -drip;
                v.Add(new Vector3(x, y, z));
                uv.Add(new Vector2(x, j / (float)across) * 0.6f);
                if (i == along || j == across) continue;
                var k = i * (across + 1) + j;
                t.AddQuad(k, k + 1, k + across + 2, k + across + 1);
            }
        }
        return Fill(reuse, "SnowCap", v, null, uv, t);
    }

    /// <summary>でこぼこの球（雪玉・雪だるま）。</summary>
    public static Mesh LumpySphere(int segments, float bump, float freq, int seed)
    {
        List<Vector3> v = [];
        List<Vector2> uv = [];
        List<int> t = [];
        var rings = segments / 2;
        for (var i = 0; i <= rings; i++)
            for (var j = 0; j <= segments; j++)
            {
                float a = Mathf.PI * i / rings, b = 2 * Mathf.PI * j / segments;
                var d = new Vector3(Mathf.Sin(a) * Mathf.Cos(b), Mathf.Cos(a), Mathf.Sin(a) * Mathf.Sin(b));
                var noise = (Mathf.PerlinNoise(d.x * freq + seed, d.y * freq + 5) + Mathf.PerlinNoise(d.z * freq + seed + 40, d.y * freq + 9)) * 0.5f - 0.5f;
                v.Add(d * (0.5f * (1 + noise * bump)));
                uv.Add(new Vector2(j / (float)segments * 3, i / (float)rings * 2));
                if (i == rings || j == segments) continue;
                var k = i * (segments + 1) + j;
                t.AddQuad(k, k + 1, k + segments + 2, k + segments + 1);
            }
        var mesh = Fill(null, "LumpySphere", v, null, uv, t);
        // 経線の継ぎ目の法線を揃える
        var n = mesh.normals;
        for (var i = 0; i <= rings; i++)
        {
            int a = i * (segments + 1), b = a + segments;
            n[a] = n[b] = (n[a] + n[b]).normalized;
        }
        mesh.normals = n;
        return mesh;
    }

    /// <summary>断面 (半径, 高さ) を回転させた形。もみの木・帽子・にんじん等。</summary>
    public static Mesh Lathe(ReadOnlySpan<Vector2> profile, int segments, float wobble = 0)
    {
        List<Vector3> v = [];
        List<Vector2> uv = [];
        List<int> t = [];
        for (var i = 0; i < profile.Length; i++)
            for (var j = 0; j <= segments; j++)
            {
                var a = 2 * Mathf.PI * j / segments;
                var r = profile[i].x * (1 + wobble * Mathf.Sin(a * 7 + i * 1.3f));
                v.Add(new Vector3(Mathf.Cos(a) * r, profile[i].y + (profile[i].x > 0.01f ? wobble * 0.5f * Mathf.Sin(a * 7 + i) * profile[i].x : 0), Mathf.Sin(a) * r));
                uv.Add(new Vector2(j / (float)segments * 4, profile[i].y));
                if (i == profile.Length - 1 || j == segments) continue;
                var k = i * (segments + 1) + j;
                t.AddQuad(k, k + segments + 1, k + segments + 2, k + 1);
            }
        return Fill(null, "Lathe", v, null, uv, t);
    }

    /// <summary>折れ線に沿った管。</summary>
    public static Mesh Tube(IReadOnlyList<Vector3> path, Func<float, float> radius, int segments)
    {
        List<Vector3> v = [];
        List<Vector2> uv = [];
        List<int> t = [];
        var length = 0f;
        for (var i = 0; i < path.Count; i++)
        {
            var dir = (path[Mathf.Min(i + 1, path.Count - 1)] - path[Mathf.Max(i - 1, 0)]).normalized;
            var q = Quaternion.FromToRotation(Vector3.up, dir);
            if (i > 0) length += (path[i] - path[i - 1]).magnitude;
            var r = radius(i / (float)(path.Count - 1));
            for (var j = 0; j <= segments; j++)
            {
                var a = 2 * Mathf.PI * j / segments;
                v.Add(path[i] + q * new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * r);
                uv.Add(new Vector2(j / (float)segments, length));
                if (i == path.Count - 1 || j == segments) continue;
                var k = i * (segments + 1) + j;
                t.AddQuad(k, k + segments + 1, k + segments + 2, k + 1);
            }
        }
        return Fill(null, "Tube", v, null, uv, t);
    }

    /// <summary>アイコンを貼る丸い面。わずかに膨らみ、表は -Z（カメラ側）。</summary>
    public static Mesh AvatarDisc(float radius, int segments)
    {
        const int rings = 6;
        const float dome = 0.12f;
        List<Vector3> v = [new(0, 0, -dome * radius)];
        List<Vector3> n = [Vector3.back];
        List<Vector2> uv = [new(0.5f, 0.5f)];
        List<int> t = [];
        for (var r = 1; r <= rings; r++)
            for (var s = 0; s < segments; s++)
            {
                var k = r / (float)rings;
                var a = s * Mathf.PI * 2 / segments;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * k;
                v.Add(new Vector3(d.x * radius, d.y * radius, -dome * radius * (1 - k * k)));
                n.Add(new Vector3(d.x * 2 * dome, d.y * 2 * dome, -1).normalized);
                uv.Add(d * 0.5f + new Vector2(0.5f, 0.5f));
                int At(int ring, int i) => ring == 0 ? 0 : 1 + (ring - 1) * segments + i % segments;
                t.AddTriangle(At(r - 1, s), At(r, s + 1), At(r, s));
                if (r > 1) t.AddTriangle(At(r - 1, s), At(r - 1, s + 1), At(r, s + 1));
            }
        return Fill(null, "AvatarDisc", v, n, uv, t);
    }

    /// <summary>六花の雪結晶。平たい棒の集まりで、回転すると立体に見える。</summary>
    public static Mesh SnowCrystal()
    {
        List<Vector3> v = [];
        List<Vector3> n = [];
        List<Vector2> uv = [];
        List<int> t = [];
        void Bar(Vector2 a, Vector2 b, float w)
        {
            var d = (b - a).normalized * w;
            var s = new Vector2(-d.y, d.x);
            Vector3 P(Vector2 p, float z) => new(p.x, p.y, z);
            const float z = 0.035f;
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
            {
                var normal = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                var i = v.Count;
                v.Add(p0); v.Add(p1); v.Add(p2); v.Add(p3);
                for (var k = 0; k < 4; k++) { n.Add(normal); uv.Add(Vector2.one * 0.5f); }
                t.AddQuad(i, i + 1, i + 2, i + 3);
            }
            Quad(P(a - s, -z), P(a + s, -z), P(b + s, -z), P(b - s, -z));
            Quad(P(a + s, z), P(a - s, z), P(b - s, z), P(b + s, z));
            Quad(P(a + s, -z), P(a + s, z), P(b + s, z), P(b + s, -z));
            Quad(P(a - s, z), P(a - s, -z), P(b - s, -z), P(b - s, z));
        }
        for (var i = 0; i < 6; i++)
        {
            Vector2 Dir(float deg) => new(Mathf.Cos((i * 60 + deg) * Mathf.Deg2Rad), Mathf.Sin((i * 60 + deg) * Mathf.Deg2Rad));
            Bar(Vector2.zero, Dir(0) * 0.5f, 0.035f);
            foreach (var (at, len) in (ReadOnlySpan<(float, float)>)[(0.2f, 0.13f), (0.33f, 0.12f)])
                foreach (var s in (ReadOnlySpan<float>)[-60f, 60f])
                    Bar(Dir(0) * at, Dir(0) * at + Dir(s) * len, 0.026f);
        }
        return Fill(null, "SnowCrystal", v, n, uv, t);
    }

    static Mesh Fill(Mesh mesh, string name, List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)
    {
        if (mesh == null) mesh = new Mesh { name = name };
        else mesh.Clear();
        mesh.SetVertices(v);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(t, 0);
        if (n is not null) mesh.SetNormals(n);
        else mesh.RecalculateNormals();
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }
}