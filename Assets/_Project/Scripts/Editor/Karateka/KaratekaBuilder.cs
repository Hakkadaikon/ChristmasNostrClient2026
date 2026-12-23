using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using XmasNostr.View.Karateka;

namespace XmasNostr.Editor.Karateka;

/// <summary>
/// MakeHuman の CC0 素体から「空手着を着た中年男性」のプレハブを作る。
/// 胴着・下穿き・帯・襟・髪・眉・口ひげは、素体の表面を切り出して膨らませて作っている。
/// </summary>
public static class KaratekaBuilder
{
    public const string PrefabPath = AssetUtil.Root + "/Karateka.prefab";
    const float Age = 0.42f, Muscle = 0.55f, Weight = 0.42f;

    static SourceHuman h;
    static Vector3 eyeL, neck, mouth;

    [MenuItem("Tools/クリスマスNostr/空手家モデルを再生成")]
    public static GameObject Build()
    {
        var targets = new Dictionary<string, float> { ["asian-male-young"] = 1 - Age, ["asian-male-old"] = Age };
        foreach (var (age, a) in new[] { ("young", 1 - Age), ("old", Age) })
            foreach (var (muscle, m) in new[] { ("averagemuscle", 1 - Muscle), ("maxmuscle", Muscle) })
                foreach (var (weight, w) in new[] { ("averageweight", 1 - Weight), ("maxweight", Weight) })
                    targets[$"universal-male-{age}-{muscle}-{weight}"] = a * m * w;
        h = SourceHuman.Load(Path.GetFullPath("ModelSource/MPFB2"), targets);

        eyeL = h.Joint("joint-l-eye");
        neck = h.Joint("joint-neck");
        mouth = eyeL + Vector3.down * 0.074f; // joint-mouth は口の中にあるので、唇の合わせ目を直接指定する

        var body = h.Groups["body"];
        var jacket = BuildJacket();
        var pants = BuildPants();
        var gi = new List<Vtx[]>(jacket);
        gi.AddRange(pants);
        foreach (var t in gi) // 布目の大きさを全身で揃える
            for (var i = 0; i < 3; i++) t[i].Uv = new Vector2(t[i].P.x + t[i].P.z * 0.7f, t[i].P.y + t[i].P.z * 0.4f) * 4;

        var skin = Surface.Clip(body, v => Mathf.Max(NeckOpening(v.P) + 0.03f, Mathf.Max(ArmAlong(v.P) - 0.28f * ForearmLength, 0) > 0 ? ArmAlong(v.P) - 0.28f * ForearmLength : -1, PantsHem + 0.05f - v.P.y));

        var projection = new List<Vtx[]>(jacket);
        projection.AddRange(body);
        var lapels = BuildLapels(projection);
        gi.AddRange(lapels);
        var belt = BuildBelt(gi, out var knot);
        var hair = BuildHair(body);
        var eyes = BuildEyes();

        var mesh = AssetUtil.Save(Surface.ToMesh("Karateka", new[] { skin, gi, belt, hair, eyes }, h.BoneHeads), "Karateka.asset");
        var materials = CreateMaterials(body);

        var root = new GameObject("Karateka");
        var bones = new Transform[h.BoneNames.Count];
        for (var i = 0; i < bones.Length; i++)
        {
            bones[i] = new GameObject(h.BoneNames[i]).transform;
            bones[i].SetParent(h.BoneParents[i] < 0 ? root.transform : bones[h.BoneParents[i]], false);
            bones[i].position = h.BoneHeads[i];
        }
        var renderer = new GameObject("Mesh").AddComponent<SkinnedMeshRenderer>();
        renderer.transform.SetParent(root.transform, false);
        renderer.sharedMesh = mesh;
        renderer.bones = bones;
        renderer.rootBone = bones[h.BoneNames.IndexOf("pelvis")];
        renderer.sharedMaterials = materials;
        renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 3);
        renderer.updateWhenOffscreen = true;

        AddBeltKnot(bones[h.BoneNames.IndexOf("spine_01")], knot, materials[2]);
        var rig = root.AddComponent<KaratekaRig>();
        rig.bones = bones;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log($"[KaratekaBuilder] {mesh.vertexCount} verts, height {BodyHeight(body):F2}m");
        return prefab;
    }

    static float BodyHeight(List<Vtx[]> body)
    {
        var y = 0f;
        foreach (var t in body) foreach (var v in t) y = Mathf.Max(y, v.P.y);
        return y;
    }

    // ---- 目印になる寸法 ----

    /// <summary>関節の高さを基準に、標準体型での高さ（骨盤0.056〜頭0.697）を実寸へ写す。</summary>
    static float Y(float v)
    {
        (float, string)[] map = { (-0.749f, "joint-l-ankle"), (-0.343f, "joint-l-knee"), (0.056f, "joint-pelvis"), (0.1357f, "joint-spine-4"),
            (0.202f, "joint-spine-3"), (0.277f, "joint-spine-2"), (0.5248f, "joint-l-clavicle"), (0.596f, "joint-neck"), (0.697f, "joint-head") };
        for (var i = 1; i < map.Length; i++)
            if (v <= map[i].Item1 || i == map.Length - 1)
                return Mathf.LerpUnclamped(h.Joint(map[i - 1].Item2).y, h.Joint(map[i].Item2).y, Mathf.InverseLerp(map[i - 1].Item1, map[i].Item1, v));
        return 0;
    }

    static float PantsHem => h.Joint("joint-l-ankle").y + 0.075f;
    static float BeltY => Y(0.095f);
    static float ForearmLength => (h.Joint("joint-l-hand") - h.Joint("joint-l-elbow")).magnitude;

    /// <summary>肘から手首方向への距離 (m)。腕以外は負。</summary>
    static float ArmAlong(Vector3 p)
    {
        var side = Mathf.Sign(p.x) == Mathf.Sign(eyeL.x) ? "l" : "r";
        Vector3 e = h.Joint($"joint-{side}-elbow"), w = h.Joint($"joint-{side}-hand");
        return Mathf.Min(Vector3.Dot(p - e, (w - e).normalized), Mathf.Abs(p.x) - Mathf.Abs(e.x) + 0.05f);
    }

    /// <summary>襟ぐり。正で肌が見える側。前はV字、後ろは首の付け根。</summary>
    static float NeckOpening(Vector3 p)
    {
        var x = Mathf.Abs(p.x);
        var front = Y(0.335f) + x * (Y(0.555f) - Y(0.335f)) / 0.088f;
        var back = Y(0.598f);
        var t = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(neck.z - 0.02f, neck.z + 0.055f, p.z));
        var d = p.y - Mathf.Lerp(back, Mathf.Min(front, Y(0.60f)), t);
        return Mathf.Min(d, 0.115f - x);
    }

    // ---- 胴着 ----

    static float Fold(Vector3 p, float scale) =>
        (Mathf.PerlinNoise(p.x * scale + 7.3f, p.y * scale * 0.55f + p.z * scale + 3.1f) - 0.5f) * 2;

    static float Ridge(Vector3 p, float scale) => 1 - Mathf.Abs(Fold(p, scale)) * 2;

    static List<Vtx[]> BuildJacket()
    {
        var tights = Surface.Subdivide(h.Groups["helper-tights"]);
        var upper = Surface.Clip(tights, v => v.P.y - (BeltY - 0.015f) + (Mathf.Abs(v.P.x) > 0.27f ? 1 : 0));
        upper = Surface.Clip(upper, v => 0.45f * ForearmLength - ArmAlong(v.P));
        upper = Surface.Clip(upper, v => -NeckOpening(v.P));
        upper = Surface.Deform(upper, v => InflateSleeve(v, InflateTorso(v)));

        // 裾は素体のスカート用ジオメトリを腿の中ほどで切って使う
        var hem = Y(-0.115f);
        var skirt = Surface.Clip(Surface.Subdivide(h.Groups["helper-skirt"]), v => v.P.y - hem);
        skirt = Surface.Clip(skirt, v => BeltY + 0.02f - v.P.y);
        skirt = Surface.Deform(skirt, v =>
        {
            var down = Mathf.InverseLerp(BeltY, hem, v.P.y);
            var radial = new Vector3(v.P.x, 0, v.P.z - h.Joint("joint-pelvis").z).normalized;
            var wave = Mathf.Sin(Mathf.Atan2(radial.x, radial.z) * 9 + 0.7f) * 0.007f * down;
            return v.P + radial * (0.017f + 0.026f * down + wave + Fold(v.P, 14) * 0.004f);
        });
        upper.AddRange(skirt);
        return Surface.SmoothNormals(upper);
    }

    static Vector3 InflateTorso(Vtx v)
    {
        var blouse = Mathf.Exp(-Mathf.Pow((v.P.y - BeltY - 0.075f) / 0.06f, 2)) * 0.014f; // 帯の上のたるみ
        return v.P + v.N * (0.015f + blouse + Fold(v.P, 11) * 0.004f + Ridge(v.P, 7) * 0.003f);
    }

    static Vector3 InflateSleeve(Vtx v, Vector3 torso)
    {
        var side = Mathf.Sign(v.P.x) == Mathf.Sign(eyeL.x) ? "l" : "r";
        Vector3 s = h.Joint($"joint-{side}-shoulder"), e = h.Joint($"joint-{side}-elbow"), w = h.Joint($"joint-{side}-hand");
        var blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Mathf.Abs(s.x) - 0.01f, Mathf.Abs(s.x) + 0.1f, Mathf.Abs(v.P.x)));
        if (blend <= 0) return torso;
        var radial = RadialFromChain(v.P, s, e, w, out var t);
        var tube = Mathf.Lerp(0.066f, 0.080f, t / 1.45f);
        var r = radial.normalized * Mathf.Max(radial.magnitude * 1.15f, tube) + radial.normalized * (0.006f + Ridge(v.P, 13) * 0.004f + Fold(v.P, 19) * 0.003f);
        return Vector3.Lerp(torso, v.P - radial + r, blend);
    }

    static List<Vtx[]> BuildPants()
    {
        var legs = Surface.Clip(Surface.Subdivide(h.Groups["helper-tights"]), v => Mathf.Min(BeltY + 0.005f - v.P.y, 0.27f - Mathf.Abs(v.P.x)));
        legs = Surface.Clip(legs, v => v.P.y - PantsHem);
        legs = Surface.Deform(legs, v =>
        {
            var side = Mathf.Sign(v.P.x) == Mathf.Sign(eyeL.x) ? "l" : "r";
            Vector3 hip = h.Joint($"joint-{side}-upper-leg"), k = h.Joint($"joint-{side}-knee"), a = h.Joint($"joint-{side}-ankle");
            var radial = RadialFromChain(v.P, hip, k, a, out var t);
            var blend = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(hip.y - 0.03f, hip.y - 0.2f, v.P.y));
            // 膝から下はふくらはぎの形を拾わず、まっすぐ落ちる筒にする
            var tube = Mathf.Lerp(0.088f, 0.106f, Mathf.InverseLerp(0.7f, 1.95f, t)) * Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.35f, 0.95f, t));
            var leg = v.P - radial + radial.normalized * Mathf.Max(radial.magnitude * 1.1f, tube) + radial.normalized * (0.006f + Ridge(v.P, 11) * 0.004f + Fold(v.P, 17) * 0.004f);
            var result = Vector3.Lerp(v.P + v.N * 0.008f, leg, blend);
            // 膨らませた内腿が反対側の脚に食い込まないようにする
            if (Mathf.Abs(v.P.x) > 0.002f && result.x * v.P.x < 0) result.x = 0;
            return result;
        });
        return Surface.SmoothNormals(legs);
    }

    static Vector3 RadialFromChain(Vector3 p, Vector3 a, Vector3 b, Vector3 c, out float t)
    {
        var t1 = Mathf.Clamp01(Vector3.Dot(p - a, b - a) / (b - a).sqrMagnitude);
        var t2 = Mathf.Clamp(Vector3.Dot(p - b, c - b) / (c - b).sqrMagnitude, 0, 1.2f);
        Vector3 q1 = Vector3.Lerp(a, b, t1), q2 = Vector3.LerpUnclamped(b, c, t2);
        var second = (p - q2).sqrMagnitude < (p - q1).sqrMagnitude;
        t = second ? 1 + t2 : t1;
        return p - (second ? q2 : q1);
    }

    // ---- 襟と帯（表面に沿わせた帯状の布） ----

    static List<Vtx[]> BuildLapels(List<Vtx[]> surface)
    {
        // (首の軸まわりの角度, 高さ)。0度が正面。右前は使わず左身頃を上に重ねる
        (float, float)[] keys = { (180, 0.612f), (150, 0.610f), (118, 0.608f), (92, 0.603f), (68, 0.578f), (48, 0.52f), (32, 0.45f), (17, 0.385f), (3, 0.325f), (-11, 0.26f), (-21, 0.19f), (-28, 0.105f) };
        var result = new List<Vtx[]>();
        foreach (var side in new[] { -1f, 1f })
        {
            var path = new List<(float, float)>();
            const int steps = 72;
            for (var i = 0; i <= steps; i++)
            {
                var f = i / (float)steps * (keys.Length - 1);
                var k = Mathf.Min((int)f, keys.Length - 2);
                f -= k;
                f = Mathf.Lerp(f, Mathf.SmoothStep(0, 1, f), 0.15f);
                path.Add((side * Mathf.Lerp(keys[k].Item1, keys[k + 1].Item1, f), Y(Mathf.Lerp(keys[k].Item2, keys[k + 1].Item2, f))));
            }
            result.AddRange(Ribbon(surface, path, new Vector2(0, neck.z - 0.005f), 0.044f, side < 0 ? 0.012f : 0.007f));
        }
        return result;
    }

    static List<Vtx[]> BuildBelt(List<Vtx[]> gi, out Vtx knot)
    {
        var z = h.Joint("joint-spine-4").z;
        var path = new List<(float, float)>();
        for (var i = 0; i <= 72; i++) path.Add((i * 5 - 180, BeltY + 0.012f * Mathf.Cos(i * 5 * Mathf.Deg2Rad)));
        Surface.Raycast(gi, new Vector3(0, BeltY - 0.01f, 1), Vector3.back, out knot);
        return Ribbon(gi, path, new Vector2(0, z), 0.046f, 0.012f);
    }

    static List<Vtx[]> Ribbon(List<Vtx[]> surface, List<(float deg, float y)> path, Vector2 axis, float width, float thickness)
    {
        float[] across = { -0.5f, -0.5f, -0.42f, 0f, 0.42f, 0.5f, 0.5f };
        float[] lift = { -0.012f, 0.6f, 1, 1.05f, 1, 0.6f, -0.012f };
        var rows = new List<Vtx[]>();
        var center = new List<Vector3>();
        var length = 0f;

        Vtx Project(float deg, float y)
        {
            var d = new Vector3(Mathf.Sin(deg * Mathf.Deg2Rad), 0, Mathf.Cos(deg * Mathf.Deg2Rad));
            var origin = new Vector3(axis.x, y, axis.y) + d * (axis.y == neck.z - 0.005f ? Mathf.Lerp(0.26f, 0.112f, Mathf.InverseLerp(22, 50, Mathf.Abs(deg))) : 0.26f); // 首の横では肩に当たらない距離から内向きに撃つ
            return Surface.Raycast(surface, origin, -d, out var hit) ? hit : default;
        }

        foreach (var (deg, y) in path) center.Add(Project(deg, y).P);
        for (var i = 0; i < path.Count; i++)
        {
            var a = Mathf.Max(0, i - 1);
            var b = Mathf.Min(path.Count - 1, i + 1);
            var c = center[i];
            if (c == Vector3.zero) continue;
            if (i > 0) length += (center[i] - center[i - 1]).magnitude;
            var radius = Mathf.Max(0.03f, new Vector2(c.x - axis.x, c.z - axis.y).magnitude);
            // 展開面（角度×半径, 高さ）での進行方向に直交する向きへ幅を取る
            var tangent = new Vector2((path[b].deg - path[a].deg) * Mathf.Deg2Rad * radius, path[b].y - path[a].y).normalized;
            var w = new Vector2(-tangent.y, tangent.x) * width;
            var row = new Vtx[across.Length];
            for (var j = 0; j < across.Length; j++)
            {
                var hit = Project(path[i].deg + w.x * across[j] / radius * Mathf.Rad2Deg, path[i].y + w.y * across[j]);
                if (hit.P == Vector3.zero) hit = new Vtx { P = c, N = (c - new Vector3(axis.x, c.y, axis.y)).normalized, W = rows.Count > 0 ? rows[^1][j].W : default };
                var outward = new Vector3(hit.P.x - axis.x, 0, hit.P.z - axis.y).normalized;
                hit.P += Vector3.Slerp(hit.N, outward, 0.5f) * (lift[j] < 0 ? lift[j] : lift[j] * thickness);
                hit.Uv = new Vector2(length * 4, across[j] * width * 4);
                row[j] = hit;
            }
            rows.Add(row);
        }
        var result = new List<Vtx[]>();
        for (var i = 0; i + 1 < rows.Count; i++)
            for (var j = 0; j + 1 < across.Length; j++)
            {
                Vtx a = rows[i][j], b = rows[i + 1][j], c = rows[i][j + 1], d = rows[i + 1][j + 1];
                var outward = a.P - new Vector3(axis.x, a.P.y, axis.y);
                var flip = Vector3.Dot(Vector3.Cross(rows[i + 1][3].P - rows[i][3].P, rows[i][4].P - rows[i][3].P), outward) < 0;
                result.Add(flip ? new[] { a, c, b } : new[] { a, b, c });
                result.Add(flip ? new[] { c, d, b } : new[] { b, d, c });
            }
        return Surface.SmoothNormals(result);
    }

    static void AddBeltKnot(Transform parent, Vtx at, Material material)
    {
        var knot = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        UnityEngine.Object.DestroyImmediate(knot.GetComponent<Collider>());
        knot.name = "BeltKnot";
        knot.transform.SetParent(parent, false);
        knot.transform.position = at.P + Vector3.forward * 0.018f;
        knot.transform.localScale = new Vector3(0.062f, 0.046f, 0.036f);
        knot.GetComponent<Renderer>().sharedMaterial = material;
        var tail = AssetUtil.Save(BeltTail(), "BeltTail.asset");
        foreach (var side in new[] { -1, 1 })
        {
            var go = new GameObject(side < 0 ? "BeltTailL" : "BeltTailR");
            go.transform.SetParent(parent, false);
            go.transform.position = at.P + new Vector3(side * 0.012f, -0.008f, 0.024f);
            go.transform.localRotation = Quaternion.Euler(-10, 0, side * 14);
            go.AddComponent<MeshFilter>().sharedMesh = tail;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }

    static Mesh BeltTail()
    {
        const float w = 0.021f, length = 0.27f, d = 0.004f;
        var tris = new List<Vtx[]>();
        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 e)
        {
            var n = Surface.Unit(Vector3.Cross(b - a, c - a), Vector3.forward);
            Vtx V(Vector3 p) => new() { P = p, N = n, Uv = new Vector2(p.y * 4, p.x * 4) };
            tris.Add(new[] { V(a), V(b), V(c) });
            tris.Add(new[] { V(a), V(c), V(e) });
        }
        Vector3 P(float x, float y, float z) => new(x * w, y * length, z * d);
        Quad(P(1, 0, 1), P(1, -1, 1), P(-1, -1, 1), P(-1, 0, 1));
        Quad(P(-1, 0, -1), P(-1, -1, -1), P(1, -1, -1), P(1, 0, -1));
        Quad(P(1, 0, -1), P(1, -1, -1), P(1, -1, 1), P(1, 0, 1));
        Quad(P(-1, 0, 1), P(-1, -1, 1), P(-1, -1, -1), P(-1, 0, -1));
        Quad(P(-1, -1, 1), P(1, -1, 1), P(1, -1, -1), P(-1, -1, -1));
        var mesh = Surface.ToMesh("BeltTail", new[] { tris }, new[] { Vector3.zero });
        mesh.boneWeights = null;
        mesh.bindposes = null;
        return mesh;
    }

    // ---- 顔まわり ----

    /// <summary>白髪まじりの短髪。生え際は少し後退している。</summary>
    static float HairMask(Vector3 p)
    {
        float x = Mathf.Abs(p.x), y = p.y - eyeL.y, z = p.z - eyeL.z;
        var hairline = 0.068f + 0.020f * Mathf.SmoothStep(0, 1, x / 0.045f);
        var top = Mathf.Min(y - hairline, -0.004f - z + (y - hairline) * 1.2f);
        var sides = Mathf.Min(y - 0.022f, -0.066f - z);           // もみあげより後ろ
        var nape = Mathf.Min(y + 0.052f, -0.122f - z);             // 耳の後ろ〜うなじ
        return Mathf.Max(top, Mathf.Max(sides, nape));
    }

    static float Ellipse(Vector3 p, Vector2 c, float rx, float ry, float slope)
    {
        var x = Mathf.Abs(p.x) - c.x;
        var y = p.y - c.y - x * slope;
        return (1 - Mathf.Sqrt(x * x / (rx * rx) + y * y / (ry * ry))) * Mathf.Min(rx, ry);
    }

    static float BrowMask(Vector3 p) => Mathf.Min(Ellipse(p, new Vector2(Mathf.Abs(eyeL.x) + 0.002f, eyeL.y + 0.0225f), 0.023f, 0.0062f, 0.10f), p.z - eyeL.z + 0.02f);
    static float MustacheMask(Vector3 p) => Mathf.Min(Ellipse(p, new Vector2(0.013f, mouth.y + 0.0135f), 0.021f, 0.0068f, -0.30f), p.z - eyeL.z + 0.02f);

    static List<Vtx[]> BuildHair(List<Vtx[]> body)
    {
        var headOnly = Surface.Clip(body, v => v.P.y - (eyeL.y - 0.10f));
        var fine = Surface.Subdivide(headOnly);
        List<Vtx[]> Shell(Func<Vector3, float> mask, float height, float edge, float noise)
        {
            var shell = Surface.Clip(fine, v => mask(v.P) + 0.0004f);
            shell = Surface.Subdivide(shell);
            return Surface.SmoothNormals(Surface.Deform(shell, v =>
            {
                var k = Mathf.SmoothStep(0, 1, Mathf.Clamp01(mask(v.P) / edge));
                var bump = Mathf.PerlinNoise(v.P.x * 160 + 9, v.P.z * 60 + v.P.y * 90 + 4) - 0.5f;
                return v.P + v.N * (-0.0008f + k * (height + bump * noise));
            }));
        }
        var hair = Shell(HairMask, 0.011f, 0.016f, 0.006f);
        hair.AddRange(Shell(BrowMask, 0.0038f, 0.004f, 0.0016f));
        hair.AddRange(Shell(MustacheMask, 0.0062f, 0.005f, 0.0022f));
        foreach (var t in hair)
            for (var i = 0; i < 3; i++) t[i].Uv = new Vector2((t[i].P.x + t[i].P.z * 0.3f) * 9, (t[i].P.y - t[i].P.z) * 3);
        return hair;
    }

    static List<Vtx[]> BuildEyes()
    {
        var result = new List<Vtx[]>();
        foreach (var side in new[] { "l", "r" })
        {
            var tris = h.Groups[$"helper-{side}-eye"];
            var b = new Bounds(tris[0][0].P, Vector3.zero);
            foreach (var t in tris) foreach (var v in t) b.Encapsulate(v.P);
            var r = b.extents.y;
            foreach (var t in tris)
            {
                var n = new Vtx[3];
                for (var i = 0; i < 3; i++)
                {
                    n[i] = t[i];
                    var d = t[i].P - b.center;
                    n[i].Uv = d.z > 0 ? new Vector2(d.x / r * 0.5f + 0.5f, d.y / r * 0.5f + 0.5f) : new Vector2(0.02f, 0.5f);
                }
                result.Add(n);
            }
        }
        return result;
    }

    // ---- 材質 ----

    static Material[] CreateMaterials(List<Vtx[]> body)
    {
        var weave = AssetUtil.NormalFromHeight("GiWeave_N.png", 256, 5, (u, v) =>
            Mathf.Sin(u * Mathf.PI * 2 * 32) * Mathf.Sin(v * Mathf.PI * 2 * 32) * 0.12f + AssetUtil.Tile(u, v, 5, 2) * 0.5f);
        var strands = AssetUtil.SaveTexture("Hair.png", 256, 256, (u, v) =>
        {
            var s = AssetUtil.Tile(u, v * 0.12f, 60, 5);
            var gray = Mathf.SmoothStep(0, 1, (s - 0.5f) * 5);
            return Color.Lerp(new Color(0.045f, 0.04f, 0.04f), new Color(0.42f, 0.41f, 0.40f), gray * 0.6f);
        });
        var iris = AssetUtil.SaveTexture("Eye.png", 256, 256, (u, v) =>
        {
            var r = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2;
            var a = Mathf.Atan2(v - 0.5f, u - 0.5f);
            if (new Vector2(u - 0.56f, v - 0.57f).magnitude < 0.028f) return Color.white;
            if (r < 0.17f) return new Color(0.01f, 0.01f, 0.01f);
            if (r < 0.42f) return Color.Lerp(new Color(0.20f, 0.10f, 0.05f), new Color(0.06f, 0.03f, 0.02f), Mathf.InverseLerp(0.3f, 0.42f, r) + Mathf.PerlinNoise(a * 6 + 20, r * 4) * 0.35f);
            return Color.Lerp(new Color(0.90f, 0.87f, 0.84f), new Color(0.82f, 0.62f, 0.56f), Mathf.InverseLerp(0.6f, 1, r) * 0.7f);
        }, clamp: true);
        return new[]
        {
            AssetUtil.Lit("KaratekaSkin", Color.white, 0.36f, map: BakeSkin(body)),
            AssetUtil.Lit("KaratekaGi", new Color(0.93f, 0.93f, 0.91f), 0.08f, bump: weave, bumpScale: 0.14f, doubleSided: true),
            AssetUtil.Lit("KaratekaBelt", new Color(0.022f, 0.022f, 0.028f), 0.3f, bump: weave, bumpScale: 0.12f),
            AssetUtil.Lit("KaratekaHair", Color.white, 0.28f, map: strands, doubleSided: true),
            AssetUtil.Lit("KaratekaEye", Color.white, 0.85f, map: iris),
        };
    }

    /// <summary>肌の色を、体の表面の位置から決めて UV に焼き込む。</summary>
    static Texture2D BakeSkin(List<Vtx[]> body)
    {
        const int size = 2048;
        var px = new Color[size * size];
        var filled = new bool[size * size];
        foreach (var t in body)
        {
            Vector2 a = t[0].Uv * size, b = t[1].Uv * size, c = t[2].Uv * size;
            var det = (b.y - c.y) * (a.x - c.x) + (c.x - b.x) * (a.y - c.y);
            if (Mathf.Abs(det) < 1e-6f) continue;
            int x0 = Mathf.Max(0, (int)Mathf.Min(a.x, b.x, c.x) - 1), x1 = Mathf.Min(size - 1, (int)Mathf.Max(a.x, b.x, c.x) + 1);
            int y0 = Mathf.Max(0, (int)Mathf.Min(a.y, b.y, c.y) - 1), y1 = Mathf.Min(size - 1, (int)Mathf.Max(a.y, b.y, c.y) + 1);
            for (var y = y0; y <= y1; y++)
                for (var x = x0; x <= x1; x++)
                {
                    float qx = x + 0.5f, qy = y + 0.5f;
                    var u = ((b.y - c.y) * (qx - c.x) + (c.x - b.x) * (qy - c.y)) / det;
                    var v = ((c.y - a.y) * (qx - c.x) + (a.x - c.x) * (qy - c.y)) / det;
                    var w = 1 - u - v;
                    if (u < -0.02f || v < -0.02f || w < -0.02f) continue;
                    px[y * size + x] = SkinColor(t[0].P * u + t[1].P * v + t[2].P * w, (t[0].N * u + t[1].N * v + t[2].N * w).normalized);
                    filled[y * size + x] = true;
                }
        }
        // UV の継ぎ目が出ないよう外側へ数ピクセル広げる
        for (var pass = 0; pass < 6; pass++)
        {
            var src = (bool[])filled.Clone();
            for (var y = 1; y < size - 1; y++)
                for (var x = 1; x < size - 1; x++)
                {
                    var i = y * size + x;
                    if (src[i]) continue;
                    foreach (var o in new[] { -1, 1, -size, size })
                        if (src[i + o]) { px[i] = px[i + o]; filled[i] = true; break; }
                }
        }
        for (var i = 0; i < px.Length; i++) if (!filled[i]) px[i] = new Color(0.78f, 0.56f, 0.44f);
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        tex.SetPixels(px);
        return AssetUtil.SaveTexture("KaratekaSkin.png", tex);
    }

    static Color SkinColor(Vector3 p, Vector3 n)
    {
        var c = new Color(0.80f, 0.575f, 0.445f);
        var mottled = Mathf.PerlinNoise(p.x * 60 + 5, p.y * 60 + p.z * 40) - 0.5f;
        c *= 1 + mottled * 0.09f + (Mathf.PerlinNoise(p.x * 700, p.y * 700 + p.z * 500) - 0.5f) * 0.06f;

        float x = Mathf.Abs(p.x), y = p.y - eyeL.y, z = p.z - eyeL.z;
        void Tint(Color to, float k) => c = Color.Lerp(c, to, Mathf.Clamp01(k));
        static float Blob(float dx, float dy, float rx, float ry) => Mathf.Exp(-(dx * dx / (rx * rx) + dy * dy / (ry * ry)));

        if (y > -0.14f && z > -0.09f && x < 0.09f)
        {
            // 寒さで赤い鼻と頬
            Tint(new Color(0.80f, 0.36f, 0.30f), Blob(x - 0.043f, y + 0.040f, 0.02f, 0.016f) * 0.42f);
            Tint(new Color(0.80f, 0.34f, 0.28f), Blob(x, y + 0.042f, 0.017f, 0.013f) * 0.5f * (z > 0 ? 1 : 0));
            // ひげの剃り跡
            var beard = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(mouth.y - eyeL.y + 0.02f, mouth.y - eyeL.y - 0.008f, y - x * 0.35f));
            Tint(new Color(0.43f, 0.36f, 0.34f), beard * 0.42f * Mathf.InverseLerp(-0.09f, -0.055f, z));
            // 唇
            Tint(new Color(0.60f, 0.31f, 0.27f), Blob(x, p.y - mouth.y, 0.021f, 0.0062f) * 0.75f * (z > -0.02f ? 1 : 0));
            // 目の下のくま、額のしわ、ほうれい線、目尻のしわ
            Tint(new Color(0.52f, 0.33f, 0.28f), Blob(x - Mathf.Abs(eyeL.x), y + 0.016f, 0.016f, 0.005f) * 0.45f);
            var crease = new Color(0.47f, 0.28f, 0.21f);
            if (z > -0.045f)
                foreach (var line in new[] { 0.042f, 0.052f, 0.061f })
                    Tint(crease, Mathf.Exp(-Mathf.Pow((y - line - 0.0025f * Mathf.Cos(x * 70)) / 0.0011f, 2)) * 0.55f * Mathf.InverseLerp(0.045f, 0.03f, x));
            var fold = Mathf.Lerp(0.020f, 0.034f, Mathf.InverseLerp(-0.040f, -0.078f, y));
            Tint(crease, Mathf.Exp(-Mathf.Pow((x - fold) / 0.0016f, 2)) * 0.6f * Mathf.InverseLerp(-0.036f, -0.044f, y) * Mathf.InverseLerp(-0.084f, -0.072f, y));
            foreach (var slope in new[] { -0.45f, 0f, 0.4f })
            {
                var dx = x - Mathf.Abs(eyeL.x) - 0.021f;
                Tint(crease, Mathf.Exp(-Mathf.Pow((y - dx * slope) / 0.0009f, 2)) * 0.5f * (dx > 0 && dx < 0.014f ? 1 : 0));
            }
        }
        // 拳だこ・指先は少し赤く
        if (ArmAlong(p) > ForearmLength) Tint(new Color(0.78f, 0.43f, 0.35f), 0.22f);
        c.a = 1;
        return c;
    }
}