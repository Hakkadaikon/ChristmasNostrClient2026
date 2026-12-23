using System;
using System.Collections.Generic;
using UnityEngine;

namespace XmasNostr.Editor.Karateka;

/// <summary>三角形の集まりに対する加工（切り抜き・変形・投影）と Mesh への書き出し。</summary>
public static class Surface
{
    /// <summary>sdf >= 0 の側だけ残す。境界は三角形を割って滑らかに切る。</summary>
    public static List<Vtx[]> Clip(IEnumerable<Vtx[]> triangles, Func<Vtx, float> sdf)
    {
        var result = new List<Vtx[]>();
        var poly = new List<Vtx>(4);
        foreach (var tri in triangles)
        {
            float a = sdf(tri[0]), b = sdf(tri[1]), c = sdf(tri[2]);
            if (a >= 0 && b >= 0 && c >= 0) { result.Add(tri); continue; }
            if (a < 0 && b < 0 && c < 0) continue;
            poly.Clear();
            var d = new[] { a, b, c };
            for (var i = 0; i < 3; i++)
            {
                var j = (i + 1) % 3;
                if (d[i] >= 0) poly.Add(tri[i]);
                if (d[i] >= 0 != d[j] >= 0) poly.Add(Vtx.Lerp(tri[i], tri[j], d[i] / (d[i] - d[j])));
            }
            for (var i = 1; i + 1 < poly.Count; i++) result.Add(new[] { poly[0], poly[i], poly[i + 1] });
        }
        return result;
    }

    /// <summary>1枚を4枚に割る。布や髪の細かい起伏を付ける前に使う。</summary>
    public static List<Vtx[]> Subdivide(List<Vtx[]> triangles)
    {
        var result = new List<Vtx[]>(triangles.Count * 4);
        foreach (var t in triangles)
        {
            Vtx ab = Vtx.Lerp(t[0], t[1], 0.5f), bc = Vtx.Lerp(t[1], t[2], 0.5f), ca = Vtx.Lerp(t[2], t[0], 0.5f);
            result.Add(new[] { t[0], ab, ca });
            result.Add(new[] { ab, t[1], bc });
            result.Add(new[] { ca, bc, t[2] });
            result.Add(new[] { ab, bc, ca });
        }
        return result;
    }

    public static List<Vtx[]> Deform(List<Vtx[]> triangles, Func<Vtx, Vector3> position)
    {
        var result = new List<Vtx[]>(triangles.Count);
        foreach (var t in triangles)
        {
            var n = new Vtx[3];
            for (var i = 0; i < 3; i++) { n[i] = t[i]; n[i].P = position(t[i]); }
            result.Add(n);
        }
        return result;
    }

    /// <summary>位置で溶接して滑らかな法線を作り直す。</summary>
    public static List<Vtx[]> SmoothNormals(List<Vtx[]> triangles)
    {
        var sum = new Dictionary<Vector3Int, Vector3>();
        static Vector3Int Key(Vector3 p) => Vector3Int.RoundToInt(p * 20000);
        foreach (var t in triangles)
        {
            var n = Vector3.Cross(t[1].P - t[0].P, t[2].P - t[0].P);
            foreach (var v in t) sum[Key(v.P)] = sum.TryGetValue(Key(v.P), out var s) ? s + n : n;
        }
        foreach (var t in triangles)
        {
            // 表裏が重なって打ち消し合う所は、その面の向きを使う
            var face = Unit(Vector3.Cross(t[1].P - t[0].P, t[2].P - t[0].P), t[0].N);
            for (var i = 0; i < 3; i++) t[i].N = Unit(sum[Key(t[i].P)], face);
        }
        return triangles;
    }

    /// <summary>Vector3.normalized は長さ 1e-5 未満を 0 にするが、細かい三角形の外積はそれより短い。</summary>
    public static Vector3 Unit(Vector3 v, Vector3 fallback)
    {
        var length = Math.Sqrt((double)v.x * v.x + (double)v.y * v.y + (double)v.z * v.z);
        return length > 1e-14 ? new Vector3((float)(v.x / length), (float)(v.y / length), (float)(v.z / length)) : fallback;
    }

    public static bool Raycast(List<Vtx[]> triangles, Vector3 origin, Vector3 dir, out Vtx hit)
    {
        hit = default;
        var best = float.MaxValue;
        foreach (var t in triangles)
        {
            Vector3 e1 = t[1].P - t[0].P, e2 = t[2].P - t[0].P, h = Vector3.Cross(dir, e2);
            var det = Vector3.Dot(e1, h);
            if (Mathf.Abs(det) < 1e-12f) continue;
            var s = origin - t[0].P;
            var u = Vector3.Dot(s, h) / det;
            if (u < 0 || u > 1) continue;
            var q = Vector3.Cross(s, e1);
            var v = Vector3.Dot(dir, q) / det;
            if (v < 0 || u + v > 1) continue;
            var d = Vector3.Dot(e2, q) / det;
            if (d <= 0 || d >= best) continue;
            best = d;
            hit = new Vtx
            {
                P = origin + dir * d,
                N = (t[0].N * (1 - u - v) + t[1].N * u + t[2].N * v).normalized,
                W = Vtx.Blend((t[0].W, 1 - u - v), (t[1].W, u), (t[2].W, v)),
            };
        }
        return best < float.MaxValue;
    }

    public static Mesh ToMesh(string name, IReadOnlyList<List<Vtx[]>> submeshes, IReadOnlyList<Vector3> boneHeads)
    {
        var positions = new List<Vector3>();
        var normals = new List<Vector3>();
        var uvs = new List<Vector2>();
        var weights = new List<BoneWeight>();
        var lookup = new Dictionary<(int, Vector3Int, Vector3Int, Vector2Int), int>();
        var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        var indices = new List<int>[submeshes.Count];
        for (var s = 0; s < submeshes.Count; s++)
        {
            indices[s] = new List<int>(submeshes[s].Count * 3);
            foreach (var t in submeshes[s])
                foreach (var v in t)
                {
                    var key = (s, Vector3Int.RoundToInt(v.P * 50000), Vector3Int.RoundToInt(v.N * 200), Vector2Int.RoundToInt(v.Uv * 8192));
                    if (!lookup.TryGetValue(key, out var i))
                    {
                        lookup[key] = i = positions.Count;
                        positions.Add(v.P); normals.Add(v.N); uvs.Add(v.Uv); weights.Add(v.W);
                    }
                    indices[s].Add(i);
                }
        }
        mesh.SetVertices(positions);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.boneWeights = weights.ToArray();
        mesh.subMeshCount = submeshes.Count;
        for (var s = 0; s < submeshes.Count; s++) mesh.SetTriangles(indices[s], s);
        var bind = new Matrix4x4[boneHeads.Count];
        for (var i = 0; i < bind.Length; i++) bind[i] = Matrix4x4.Translate(-boneHeads[i]);
        mesh.bindposes = bind;
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }
}