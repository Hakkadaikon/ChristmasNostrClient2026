using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using UnityEngine;

namespace XmasNostr.Editor.Karateka;

/// <summary>補間できる頂点。クリッピングや面の投影で使う。</summary>
public struct Vtx
{
    public Vector3 P, N;
    public Vector2 Uv;
    public BoneWeight W;

    public static Vtx Lerp(in Vtx a, in Vtx b, float t) => new()
    {
        P = Vector3.Lerp(a.P, b.P, t),
        N = Surface.Unit(Vector3.Lerp(a.N, b.N, t), a.N),
        Uv = Vector2.Lerp(a.Uv, b.Uv, t),
        W = Blend((a.W, 1 - t), (b.W, t)),
    };

    public static BoneWeight Blend(params (BoneWeight w, float k)[] items)
    {
        var sum = new Dictionary<int, float>();
        void Add(int bone, float v) { if (v > 0) sum[bone] = sum.TryGetValue(bone, out var x) ? x + v : v; }
        foreach (var (w, k) in items)
        {
            Add(w.boneIndex0, w.weight0 * k); Add(w.boneIndex1, w.weight1 * k);
            Add(w.boneIndex2, w.weight2 * k); Add(w.boneIndex3, w.weight3 * k);
        }
        return FromPairs(sum);
    }

    public static BoneWeight FromPairs(Dictionary<int, float> pairs)
    {
        var list = new List<KeyValuePair<int, float>>(pairs);
        list.Sort((a, b) => b.Value.CompareTo(a.Value));
        var total = 0f;
        for (var i = 0; i < Mathf.Min(4, list.Count); i++) total += list[i].Value;
        if (total <= 0) return new BoneWeight { weight0 = 1 };
        var r = new BoneWeight();
        for (var i = 0; i < Mathf.Min(4, list.Count); i++)
        {
            var (b, w) = (list[i].Key, list[i].Value / total);
            switch (i)
            {
                case 0: r.boneIndex0 = b; r.weight0 = w; break;
                case 1: r.boneIndex1 = b; r.weight1 = w; break;
                case 2: r.boneIndex2 = b; r.weight2 = w; break;
                case 3: r.boneIndex3 = b; r.weight3 = w; break;
            }
        }
        return r;
    }
}

/// <summary>
/// MakeHuman / MPFB2（CC0）の素体を読み、体型ターゲットを混ぜて Unity 座標系（m, +Z正面, 足元が原点）に変換する。
/// </summary>
public sealed class SourceHuman
{
    public readonly List<string> BoneNames = new();
    public readonly List<int> BoneParents = new();
    public readonly List<Vector3> BoneHeads = new();
    public readonly Dictionary<string, List<Vtx[]>> Groups = new();
    readonly Dictionary<string, Vector3> joints = new();

    public Vector3 Joint(string name) => joints[name];
    public Vector3 Bone(string name) => BoneHeads[BoneNames.IndexOf(name)];

    public static SourceHuman Load(string dir, IReadOnlyDictionary<string, float> targets)
    {
        var h = new SourceHuman();
        var positions = new List<Vector3>();
        var uvs = new List<Vector2>();
        var faces = new List<(string group, int[] v, int[] t)>();
        var group = "";
        foreach (var line in File.ReadLines(Path.Combine(dir, "base.obj")))
        {
            if (line.StartsWith("v ")) { var s = line.Split(' '); positions.Add(new Vector3(F(s[1]), F(s[2]), F(s[3]))); }
            else if (line.StartsWith("vt ")) { var s = line.Split(' '); uvs.Add(new Vector2(F(s[1]), F(s[2]))); }
            else if (line.StartsWith("g ")) group = line[2..].Trim();
            else if (line.StartsWith("f "))
            {
                var s = line[2..].Trim().Split(' ');
                var v = new int[s.Length];
                var t = new int[s.Length];
                for (var i = 0; i < s.Length; i++)
                {
                    var q = s[i].Split('/');
                    v[i] = int.Parse(q[0]) - 1;
                    t[i] = q.Length > 1 && q[1] != "" ? int.Parse(q[1]) - 1 : -1;
                }
                faces.Add((group, v, t));
            }
        }

        foreach (var (name, weight) in targets)
        {
            using var gz = new GZipStream(File.OpenRead(Path.Combine(dir, "targets", name + ".target.gz")), CompressionMode.Decompress);
            using var reader = new StreamReader(gz);
            while (reader.ReadLine() is { } line)
            {
                if (line.Length == 0 || line[0] == '#') continue;
                var s = line.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
                positions[int.Parse(s[0])] += new Vector3(F(s[1]), F(s[2]), F(s[3])) * weight;
            }
        }

        // 単位は dm。右手系→左手系のため X を反転する
        var p = new Vector3[positions.Count];
        for (var i = 0; i < p.Length; i++) p[i] = new Vector3(-positions[i].x, positions[i].y, positions[i].z) * 0.1f;
        var ground = float.MaxValue;
        for (var i = 0; i < 13380; i++) ground = Mathf.Min(ground, p[i].y);
        for (var i = 0; i < p.Length; i++) p[i].y -= ground;

        using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "basemesh_vertex_groups.json"))))
            foreach (var g in doc.RootElement.EnumerateObject())
            {
                if (!g.Name.StartsWith("joint-")) continue;
                var sum = Vector3.zero;
                var n = 0;
                foreach (var range in g.Value.EnumerateArray())
                    for (var i = range[0].GetInt32(); i <= range[1].GetInt32(); i++, n++) sum += p[i];
                h.joints[g.Name] = sum / n;
            }
        h.joints["joint-ground"] = Vector3.zero;

        using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "rig.game_engine.json"))))
        {
            var rig = doc.RootElement.TryGetProperty("bones", out var b) ? b : doc.RootElement;
            void Add(string name)
            {
                if (name == "" || h.BoneNames.Contains(name)) return;
                var parent = rig.GetProperty(name).GetProperty("parent").GetString() ?? "";
                Add(parent);
                h.BoneNames.Add(name);
                h.BoneParents.Add(parent == "" ? -1 : h.BoneNames.IndexOf(parent));
                h.BoneHeads.Add(h.joints[rig.GetProperty(name).GetProperty("head").GetProperty("cube_name").GetString()]);
            }
            foreach (var bone in rig.EnumerateObject()) Add(bone.Name);
        }

        var weights = new Dictionary<int, float>[p.Length];
        using (var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(dir, "weights.game_engine.json"))))
            foreach (var bone in doc.RootElement.GetProperty("weights").EnumerateObject())
            {
                var index = h.BoneNames.IndexOf(bone.Name);
                foreach (var pair in bone.Value.EnumerateArray())
                    (weights[pair[0].GetInt32()] ??= new())[index] = pair[1].GetSingle();
            }

        var normals = new Vector3[p.Length];
        foreach (var (_, v, _) in faces)
            for (var i = 1; i + 1 < v.Length; i++)
            {
                var n = Vector3.Cross(p[v[i + 1]] - p[v[0]], p[v[i]] - p[v[0]]);
                normals[v[0]] += n; normals[v[i]] += n; normals[v[i + 1]] += n;
            }

        Vtx Make(int vi, int ti) => new()
        {
            P = p[vi], N = Surface.Unit(normals[vi], Vector3.up), Uv = ti >= 0 ? uvs[ti] : default,
            W = weights[vi] is { } w ? Vtx.FromPairs(w) : new BoneWeight { boneIndex0 = h.BoneNames.IndexOf("pelvis"), weight0 = 1 },
        };
        foreach (var (g, v, t) in faces)
        {
            if (g.StartsWith("joint-")) continue;
            if (!h.Groups.TryGetValue(g, out var list)) h.Groups[g] = list = new();
            for (var i = 1; i + 1 < v.Length; i++) // X反転に合わせて巻き順も反転
                list.Add(new[] { Make(v[0], t[0]), Make(v[i + 1], t[i + 1]), Make(v[i], t[i]) });
        }
        return h;
    }

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);
}