using System;
using System.Collections.Generic;
using UnityEngine;
using XmasNostr.Editor.Karateka;

namespace XmasNostr.Editor.Drunkard;

/// <summary>距離関数（負が内側）で形を組み立て、滑らかな三角形の集まりに変える。</summary>
public static class Sdf
{
    public static float Ellipsoid(Vector3 p, Vector3 center, Vector3 radius)
    {
        p -= center;
        var k = new Vector3(p.x / radius.x, p.y / radius.y, p.z / radius.z);
        var g = new Vector3(k.x / radius.x, k.y / radius.y, k.z / radius.z).magnitude;
        return g < 1e-6f ? -Mathf.Min(radius.x, radius.y, radius.z) : k.magnitude * (k.magnitude - 1) / g;
    }

    /// <summary>a から b へ太さが変わる丸棒。</summary>
    public static float Capsule(Vector3 p, Vector3 a, Vector3 b, float ra, float rb)
    {
        var t = Along(p, a, b);
        return (p - Vector3.Lerp(a, b, t)).magnitude - Mathf.Lerp(ra, rb, t);
    }

    /// <summary>a から b へのどこに近いか (0〜1)。</summary>
    public static float Along(Vector3 p, Vector3 a, Vector3 b) => Mathf.Clamp01(Vector3.Dot(p - a, b - a) / (b - a).sqrMagnitude);

    /// <summary>k の幅でなめらかにつなぐ和。</summary>
    public static float Join(float a, float b, float k)
    {
        var h = Mathf.Max(k - Mathf.Abs(a - b), 0) / k;
        return Mathf.Min(a, b) - h * h * k * 0.25f;
    }

    /// <summary>k の幅で角を丸めた共通部分。</summary>
    public static float Cut(float a, float b, float k) => -Join(-a, -b, k);

    /// <summary>表面を網目にする（surface nets）。cell は網目の大きさ (m)。</summary>
    public static List<Vtx[]> Mesh(Func<Vector3, float> distance, Bounds bounds, float cell, Func<Vector3, BoneWeight> weight)
    {
        var n = Vector3Int.CeilToInt(bounds.size / cell) + Vector3Int.one;
        var value = new float[n.x * n.y * n.z];
        int Index(int x, int y, int z) => x + n.x * (y + n.y * z);
        Vector3 At(int x, int y, int z) => bounds.min + new Vector3(x, y, z) * cell;
        for (var z = 0; z < n.z; z++)
            for (var y = 0; y < n.y; y++)
                for (var x = 0; x < n.x; x++) value[Index(x, y, z)] = distance(At(x, y, z));

        Vector3 Gradient(Vector3 p)
        {
            var e = cell * 0.25f;
            return new Vector3(
                distance(p + new Vector3(e, 0, 0)) - distance(p - new Vector3(e, 0, 0)),
                distance(p + new Vector3(0, e, 0)) - distance(p - new Vector3(0, e, 0)),
                distance(p + new Vector3(0, 0, e)) - distance(p - new Vector3(0, 0, e))) / (2 * e);
        }

        // 符号の変わる升ごとに頂点を1つ置き、表面へ寄せる
        Dictionary<int, Vtx> cells = [];
        for (var z = 0; z + 1 < n.z; z++)
            for (var y = 0; y + 1 < n.y; y++)
                for (var x = 0; x + 1 < n.x; x++)
                {
                    var (sum, count) = (Vector3.zero, 0);
                    for (var i = 0; i < 8; i++)
                        for (var axis = 1; axis < 8; axis <<= 1)
                        {
                            if ((i & axis) != 0) continue;
                            var j = i | axis;
                            float a = value[Index(x + (i & 1), y + (i >> 1 & 1), z + (i >> 2))], b = value[Index(x + (j & 1), y + (j >> 1 & 1), z + (j >> 2))];
                            if (a < 0 == b < 0) continue;
                            sum += Vector3.Lerp(At(x + (i & 1), y + (i >> 1 & 1), z + (i >> 2)), At(x + (j & 1), y + (j >> 1 & 1), z + (j >> 2)), a / (a - b));
                            count++;
                        }
                    if (count == 0) continue;
                    var p = sum / count;
                    for (var i = 0; i < 2; i++)
                    {
                        var g = Gradient(p);
                        p -= Vector3.ClampMagnitude(g * (distance(p) / Mathf.Max(g.sqrMagnitude, 0.05f)), cell * 0.5f);
                    }
                    cells[Index(x, y, z)] = new Vtx { P = p, N = Surface.Unit(Gradient(p), Vector3.up), W = weight(p) };
                }

        // 符号の変わる辺を囲む4つの升をつなぐ
        List<Vtx[]> result = [];
        for (var z = 1; z + 1 < n.z; z++)
            for (var y = 1; y + 1 < n.y; y++)
                for (var x = 1; x + 1 < n.x; x++)
                {
                    var inside = value[Index(x, y, z)] < 0;
                    if (inside != value[Index(x + 1, y, z)] < 0) Quad(Index(x, y - 1, z - 1), Index(x, y, z - 1), Index(x, y, z), Index(x, y - 1, z));
                    if (inside != value[Index(x, y + 1, z)] < 0) Quad(Index(x - 1, y, z - 1), Index(x, y, z - 1), Index(x, y, z), Index(x - 1, y, z));
                    if (inside != value[Index(x, y, z + 1)] < 0) Quad(Index(x - 1, y - 1, z), Index(x, y - 1, z), Index(x, y, z), Index(x - 1, y, z));
                }
        return result;

        void Quad(int ia, int ib, int ic, int id)
        {
            Vtx a = cells[ia], b = cells[ib], c = cells[ic], d = cells[id];
            var outward = Vector3.Dot(Vector3.Cross(c.P - a.P, d.P - b.P), a.N + b.N + c.N + d.N) > 0;
            if (!outward) (b, d) = (d, b);
            result.Add([a, b, c]);
            result.Add([a, c, d]);
        }
    }
}
