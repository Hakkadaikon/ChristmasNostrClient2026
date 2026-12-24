using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEngine;
using XmasNostr.Editor.Karateka;
using XmasNostr.View;
using XmasNostr.View.Drunkard;
using XmasNostr.View.Karateka;
using static XmasNostr.Editor.Drunkard.Sdf;

namespace XmasNostr.Editor.Drunkard;

/// <summary>
/// NI57721 さんのイラストを立体にしたプレハブを作る。白いキャスケット、黒い格子のシャツ、白いパンツに裸足、右手に日本酒の一升瓶。
/// 形はイラストの寸法を写し（<see cref="Px"/>）、目鼻と口はイラストから切り出した画像を顔に貼る。
/// </summary>
public static class DrunkardBuilder
{
    public const string PrefabPath = AssetUtil.Root + "/Drunkard.prefab";
    const string FaceImage = "ModelSource/NI57721/face.png";

    /// <summary>唇の位置。瓶の口をここへ運ぶ。</summary>
    public static readonly Vector3 Lips = Px(840, 400, 0.165f);

    // 顔の絵を貼る範囲
    static readonly Rect FaceArea = new(-0.21f, 1.0f, 0.42f, 0.45f);
    static readonly Color SkinColor = new(0.945f, 0.735f, 0.655f);

    /// <summary>イラストの画素の位置を、足元が原点の座標 (m) に直す。絵の左が、本人の右手側 (+X)。</summary>
    static Vector3 Px(float x, float y, float z = 0) => new((840 - x) / 750, (1240 - y) / 750, z);

    // ---- 骨格。腕は斜め下へ広げた姿を基本にする ----

    static readonly Vector3 ArmDirection = new Vector3(1, -1, 0).normalized;
    static Vector3 Mirror(Vector3 v, float side) => new(v.x * side, v.y, v.z);
    static Vector3 Shoulder(float s) => Mirror(new(0.150f, 0.930f, 0), s);
    static Vector3 Elbow(float s) => Mirror(new(0.298f, 0.782f, -0.006f), s);
    static Vector3 Wrist(float s) => Mirror(new(0.440f, 0.640f, 0), s);
    static Vector3 Hip(float s) => Mirror(new(0.085f, 0.450f, 0), s);
    static Vector3 Knee(float s) => Mirror(new(0.090f, 0.268f, 0.008f), s);
    static Vector3 Ankle(float s) => Mirror(new(0.093f, 0.085f, -0.012f), s);

    /// <summary>手首から見た手の中の位置。finger は指先、palm は手のひら（体の側）、thumb は親指の方向。</summary>
    static Vector3 InHand(float s, float finger, float palm, float thumb) =>
        Wrist(s) + Mirror(ArmDirection * finger + new Vector3(-1, -1, 0).normalized * palm, s) + Vector3.forward * thumb;

    static Vector3 Head(BoneId id)
    {
        var s = id.ToString().EndsWith("L") ? -1f : 1f;
        var name = id.ToString()[..^1];
        if (name.Length > 2 && int.TryParse(name[^2..], out var segment) && !name.StartsWith("Spine") && !name.StartsWith("Neck"))
        {
            var row = name[..^2] switch { "Index" => 0.028f, "Middle" => 0.010f, "Ring" => -0.010f, "Pinky" => -0.028f, _ => 0.038f };
            return name.StartsWith("Thumb") ? InHand(s, 0.010f + segment * 0.012f, 0.012f, row) : InHand(s, 0.050f + segment * 0.015f, 0, row);
        }
        return id switch
        {
            BoneId.Pelvis => new(0, 0.470f, 0),
            BoneId.Spine01 => new(0, 0.550f, 0),
            BoneId.Spine02 => new(0, 0.670f, 0),
            BoneId.Spine03 => new(0, 0.800f, 0),
            BoneId.Neck01 => new(0, 0.990f, -0.005f),
            BoneId.Head => new(0, 1.055f, -0.005f),
            BoneId.ClavicleL or BoneId.ClavicleR => new(0.045f * s, 0.935f, 0),
            BoneId.UpperarmL or BoneId.UpperarmR => Shoulder(s),
            BoneId.LowerarmL or BoneId.LowerarmR => Elbow(s),
            BoneId.HandL or BoneId.HandR => Wrist(s),
            BoneId.ThighL or BoneId.ThighR => Hip(s),
            BoneId.CalfL or BoneId.CalfR => Knee(s),
            BoneId.FootL or BoneId.FootR => Ankle(s),
            _ => new(0.100f * s, 0.022f, 0.095f), // Ball
        };
    }

    static BoneId Parent(BoneId id) => id switch
    {
        <= BoneId.Head => id - 1,
        BoneId.ClavicleL or BoneId.ClavicleR => BoneId.Spine03,
        BoneId.ThighL or BoneId.ThighR => BoneId.Pelvis,
        BoneId.Index01L or BoneId.Middle01L or BoneId.Ring01L or BoneId.Pinky01L or BoneId.Thumb01L => BoneId.HandL,
        BoneId.Index01R or BoneId.Middle01R or BoneId.Ring01R or BoneId.Pinky01R or BoneId.Thumb01R => BoneId.HandR,
        _ => id - 2,
    };

    // ---- 組み立て ----

    [MenuItem("Tools/クリスマスNostr/酔っぱらいモデルを再生成")]
    public static GameObject Build()
    {
        var root = new GameObject("Drunkard");
        var bones = new Transform[BoneIdNames.Count];
        var heads = new Vector3[bones.Length];
        for (var i = 0; i < bones.Length; i++) heads[i] = Head((BoneId)i);
        for (var i = 0; i < bones.Length; i++) bones[i] = new GameObject(Regex.Replace(((BoneId)i).ToString(), "(?<=[a-z])(?=[A-Z0-9])|(?<=[0-9])(?=[A-Z])", "_").ToLowerInvariant()).transform;
        for (var i = 0; i < bones.Length; i++)
        {
            bones[i].SetParent(i == 0 ? root.transform : bones[(int)Parent((BoneId)i)], false);
            bones[i].position = heads[i];
        }
        // 親が後から動くことは無いが、親の位置が決まる前に置いた子がずれないよう、もう一度合わせる
        for (var i = 0; i < bones.Length; i++) bones[i].position = heads[i];

        var hair = BuildHair();
        hair.AddRange(BuildButtons());
        var mesh = AssetUtil.Save(Surface.ToMesh("Drunkard", [BuildSkin(), BuildShirt(), BuildPants(), hair, BuildHat()], heads), "Drunkard.asset");
        var renderer = new GameObject("Mesh").AddComponent<SkinnedMeshRenderer>();
        renderer.transform.SetParent(root.transform, false);
        renderer.sharedMesh = mesh;
        renderer.bones = bones;
        renderer.rootBone = bones[0];
        renderer.sharedMaterials = CreateMaterials();
        renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * 3);
        renderer.updateWhenOffscreen = true;

        BuildBottle(bones[(int)BoneId.HandR]);
        root.AddComponent<KaratekaRig>().bones = bones;
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        UnityEngine.Object.DestroyImmediate(root);
        Debug.Log($"[DrunkardBuilder] {mesh.vertexCount} verts");
        return prefab;
    }

    static BoneWeight Weight(BoneId bone) => new() { boneIndex0 = (int)bone, weight0 = 1 };
    static BoneWeight Weight(BoneId a, BoneId b, float t) => Vtx.Blend((Weight(a), 1 - t), (Weight(b), t));
    static float Ramp(float from, float to, float x) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(from, to, x));
    static BoneId Side(BoneId left, float x) => x < 0 ? left : left + 1;

    static Bounds Box(Vector3 min, Vector3 max)
    {
        var b = new Bounds();
        b.SetMinMax(min, max);
        return b;
    }

    // ---- 肌 ----

    static List<Vtx[]> BuildSkin()
    {
        static float HeadShape(Vector3 p)
        {
            var a = new Vector3(Mathf.Abs(p.x), p.y, p.z);
            var d = Ellipsoid(p, new(0, 1.255f, 0), new(0.160f, 0.200f, 0.165f));
            d = Join(d, Ellipsoid(p, new(0, 1.130f, 0.020f), new(0.118f, 0.098f, 0.128f)), 0.07f);
            d = Join(d, Ellipsoid(p, Px(834, 354, 0.166f), new(0.013f, 0.015f, 0.014f)), 0.016f);
            var ear = Ellipsoid(a, new(0.171f, 1.192f, -0.012f), new(0.027f, 0.049f, 0.024f));
            ear = Cut(ear, -Ellipsoid(a, new(0.182f, 1.196f, 0.016f), new(0.015f, 0.030f, 0.015f)), 0.008f); // 耳のくぼみ
            d = Join(d, ear, 0.012f);
            d = Join(d, Capsule(p, new(0, 0.93f, -0.008f), new(0, 1.10f, -0.008f), 0.056f, 0.052f), 0.025f);
            return Join(d, Ellipsoid(p, new(0, 0.905f, 0), new(0.120f, 0.100f, 0.098f)), 0.03f);
        }
        var result = Mesh(HeadShape, Box(new(-0.22f, 0.79f, -0.20f), new(0.22f, 1.48f, 0.22f)), 0.009f,
            p => p.y > 1.0f ? Weight(BoneId.Neck01, BoneId.Head, Ramp(1.0f, 1.075f, p.y)) : Weight(BoneId.Spine03, BoneId.Neck01, Ramp(0.93f, 1.0f, p.y)));

        foreach (var s in (ReadOnlySpan<float>)[-1f, 1f])
        {
            float Hand(Vector3 p)
            {
                var d = Capsule(p, Vector3.Lerp(Elbow(s), Wrist(s), 0.2f), InHand(s, 0.01f, 0, 0), 0.041f, 0.031f);
                d = Join(d, Capsule(p, InHand(s, 0.042f, -0.004f, 0.018f), InHand(s, 0.042f, -0.004f, -0.018f), 0.027f, 0.025f), 0.02f);
                for (var i = 0; i < 4; i++)
                {
                    var row = 0.030f - i * 0.0195f;
                    var finger = Capsule(p, InHand(s, 0.064f, -0.008f, row), InHand(s, 0.079f, 0.026f, row), 0.0125f, 0.0120f);
                    finger = Join(finger, Capsule(p, InHand(s, 0.079f, 0.026f, row), InHand(s, 0.050f, 0.046f, row), 0.0120f, 0.0110f), 0.006f);
                    d = Join(d, finger, 0.005f);
                }
                var thumb = Join(Capsule(p, InHand(s, 0.022f, 0.006f, 0.034f), InHand(s, 0.040f, 0.034f, 0.042f), 0.015f, 0.0135f),
                    Capsule(p, InHand(s, 0.040f, 0.034f, 0.042f), InHand(s, 0.066f, 0.050f, 0.030f), 0.0135f, 0.0115f), 0.006f);
                return Join(d, thumb, 0.007f);
            }
            Vector3 hand = InHand(s, 0.04f, 0, 0), elbow = Elbow(s);
            result.AddRange(Mesh(Hand, Box(Vector3.Min(hand, elbow) - Vector3.one * 0.09f, Vector3.Max(hand, elbow) + Vector3.one * 0.09f), 0.0065f,
                p => Weight(Side(BoneId.LowerarmL, s), Side(BoneId.HandL, s), Ramp(-0.03f, 0.015f, Vector3.Dot(p - Wrist(s), Mirror(ArmDirection, s))))));

            float Foot(Vector3 p)
            {
                p.x *= s;
                var d = Capsule(p, new(0.093f, 0.16f, -0.006f), new(0.093f, 0.06f, -0.014f), 0.040f, 0.037f);
                d = Join(d, Ellipsoid(p, new(0.095f, 0.030f, -0.022f), new(0.036f, 0.034f, 0.040f)), 0.02f);
                d = Join(d, Ellipsoid(p, new(0.100f, 0.028f, 0.045f), new(0.046f, 0.032f, 0.080f)), 0.035f);
                for (var i = 0; i < 5; i++)
                {
                    var size = i == 0 ? 0.0175f : 0.0135f - i * 0.0006f;
                    d = Join(d, Ellipsoid(p, new(0.067f + i * 0.0185f, size, 0.122f - i * i * 0.0022f), new(size * 0.88f, size, size * 1.25f)), 0.006f);
                }
                return Cut(d, 0.002f - p.y, 0.006f);
            }
            result.AddRange(Mesh(Foot, Box(new(s * 0.1f - 0.08f, -0.02f, -0.09f), new(s * 0.1f + 0.08f, 0.21f, 0.17f)), 0.0065f,
                p => p.y > 0.06f ? Weight(Side(BoneId.FootL, s), Side(BoneId.CalfL, s), Ramp(0.07f, 0.11f, p.y)) : Weight(Side(BoneId.FootL, s), Side(BoneId.BallL, s), Ramp(0.075f, 0.105f, p.z))));
        }

        // 顔は正面から絵を写す。後ろを向いた面は、絵の無い左右の端の色にする
        foreach (var t in result)
            for (var i = 0; i < 3; i++)
            {
                var uv = Rect.PointToNormalized(FaceArea, t[i].P);
                t[i].Uv = t[i].N.z > 0 ? uv : new Vector2(t[i].P.x < 0 ? 0 : 1, uv.y);
            }
        return result;
    }

    // ---- 髪と帽子 ----

    // 帽子は、絵の右（本人の左）へ傾けてかぶる
    static readonly Vector3 HatPivot = Px(850, 165);
    static readonly Quaternion HatTilt = Quaternion.Inverse(Quaternion.Euler(-4, 0, 11));
    static Vector3 OnHat(Vector3 p) => HatTilt * (p - HatPivot);
    static float BrimHeight(Vector3 onHat) => -0.012f - Mathf.Max(0, onHat.z - 0.12f) * 0.35f - onHat.x * onHat.x * 0.9f;

    static List<Vtx[]> BuildHair()
    {
        // 前髪とこめかみの毛束。イラストの位置（奥行きは額に沿わせる）
        (Vector3 root, Vector3 tip, float width)[] locks =
        [
            (Px(905, 160, 0.112f), Px(884, 236, 0.147f), 0.024f), (Px(928, 165, 0.100f), Px(914, 246, 0.133f), 0.023f), (Px(880, 155, 0.125f), Px(866, 214, 0.160f), 0.020f),
            (Px(772, 160, 0.112f), Px(754, 250, 0.128f), 0.025f), (Px(796, 155, 0.120f), Px(780, 222, 0.150f), 0.021f),
            (Px(820, 160, 0.120f), Px(812, 188, 0.160f), 0.018f), (Px(850, 160, 0.120f), Px(842, 187, 0.162f), 0.018f),
            (Px(712, 195, -0.05f), Px(670, 188, -0.03f), 0.024f), (Px(706, 225, -0.05f), Px(668, 242, -0.03f), 0.024f), (Px(702, 262, -0.05f), Px(678, 288, -0.02f), 0.022f),
            (Px(970, 235, -0.05f), Px(1014, 252, -0.03f), 0.024f), (Px(972, 262, -0.05f), Px(1004, 286, -0.02f), 0.022f),
            (new(0.06f, 1.17f, -0.15f), new(0.075f, 1.115f, -0.155f), 0.022f), (new(0, 1.17f, -0.16f), new(-0.005f, 1.105f, -0.165f), 0.022f), (new(-0.06f, 1.17f, -0.15f), new(-0.08f, 1.115f, -0.155f), 0.022f),
        ];
        float Shape(Vector3 p)
        {
            var angle = Mathf.Atan2(p.x, p.z);
            var wave = Mathf.Sin(angle * 17 + p.y * 38) * 0.0035f + Mathf.Sin(angle * 29 - p.y * 61) * 0.0018f;
            var d = Ellipsoid(p, new(0, 1.290f, -0.022f), new(0.204f, 0.180f, 0.192f)) - wave;
            // 顔の側を大きく開ける。もみあげは耳の前まで、後ろはうなじまで
            d = Cut(d, -Ellipsoid(p, new(0, 1.215f, 0.180f), new(0.153f, 0.196f, 0.190f)), 0.010f);
            var bottom = Mathf.Lerp(1.130f, 1.225f, Ramp(-0.08f, 0.03f, p.z));
            d = Cut(d, bottom + wave * 3 - p.y, 0.02f);
            foreach (var (root, tip, width) in locks) d = Join(d, Capsule(p, root, tip, width, 0.004f), 0.014f);
            var q = OnHat(p);
            return Mathf.Max(d, q.y - (q.z > 0 ? BrimHeight(q) : 0)); // 帽子から突き出さない
        }
        return Mesh(Shape, Box(new(-0.25f, 1.08f, -0.24f), new(0.25f, 1.50f, 0.20f)), 0.009f, _ => Weight(BoneId.Head));
    }

    static List<Vtx[]> BuildHat()
    {
        float Shape(Vector3 p)
        {
            p = OnHat(p);
            var angle = Mathf.Atan2(p.x, p.z);
            var puff = 0.004f * Mathf.Abs(Mathf.Sin(angle * 4)); // 8枚はぎの縫い目のへこみ
            var d = Ellipsoid(p, new(0, 0.052f, -0.025f), new(0.226f, 0.100f, 0.222f)) - puff;
            d = Cut(d, -0.022f - p.y, 0.03f);
            var brim = Ellipsoid(p, new(0, BrimHeight(p), 0.120f), new(0.165f, 0.016f, 0.112f));
            d = Join(d, brim, 0.012f);
            return Join(d, Ellipsoid(p, new(0, 0.155f, -0.025f), new(0.022f, 0.013f, 0.022f)), 0.006f);
        }
        var hat = Mesh(Shape, Box(new(-0.28f, 1.32f, -0.28f), new(0.28f, 1.64f, 0.27f)), 0.0075f, _ => Weight(BoneId.Head));
        foreach (var t in hat)
            for (var i = 0; i < 3; i++)
            {
                var p = OnHat(t[i].P);
                t[i].Uv = new Vector2(p.x / 0.5f + 0.5f, (p.z + 0.025f) / 0.5f + 0.5f);
            }
        return hat;
    }

    // ---- 服 ----

    static (float x, float z) TorsoRadius(float y)
    {
        var t = Mathf.InverseLerp(0.48f, 0.92f, y);
        return (Mathf.Lerp(0.184f, 0.164f, t), Mathf.Lerp(0.128f, 0.112f, t));
    }

    static float Torso(Vector3 p)
    {
        var (rx, rz) = TorsoRadius(p.y);
        var k = Mathf.Pow(Mathf.Pow(Mathf.Abs(p.x) / rx, 2.4f) + Mathf.Pow(Mathf.Abs(p.z) / rz, 2.4f), 1 / 2.4f);
        return (k - 1) * rz;
    }

    static float Sleeve(Vector3 p, float s)
    {
        var cuff = Vector3.Lerp(Elbow(s), Wrist(s), 0.22f);
        var d = Join(Capsule(p, Shoulder(s), Elbow(s), 0.062f, 0.055f), Capsule(p, Elbow(s), cuff, 0.055f, 0.053f), 0.02f);
        d = Join(d, Capsule(p, Vector3.Lerp(Elbow(s), Wrist(s), 0.06f), cuff, 0.060f, 0.060f), 0.004f); // まくった袖口
        d = Cut(d, Vector3.Dot(p - Vector3.Lerp(Elbow(s), Wrist(s), 0.36f), Mirror(ArmDirection, s)), 0.012f);
        return d - Mathf.Sin(Vector3.Dot(p, Mirror(ArmDirection, s)) * 95 + p.z * 40) * 0.0012f; // しわ
    }

    static List<Vtx[]> BuildShirt()
    {
        static float Opening(Vector3 p, float bottom, float slope) => Mathf.Max((Mathf.Abs(p.x) - (p.y - bottom) * slope) * 0.86f, 0.01f - p.z);
        static float Body(Vector3 p)
        {
            var x = Mathf.Abs(p.x);
            var d = Torso(p) - Mathf.Sin(p.y * 46 + p.x * 21) * 0.0012f;
            d = Cut(d, (p.y - (1.012f - 0.42f * x)) * 0.92f, 0.03f);
            return Cut(d, 0.472f + 1.25f * x * x - p.y, 0.008f);
        }
        static float Collar(Vector3 p)
        {
            var radius = Mathf.Lerp(0.088f, 0.066f, Mathf.InverseLerp(0.965f, 1.035f, p.y));
            var ring = Mathf.Abs(new Vector2(p.x, (p.z + 0.005f) * 0.95f).magnitude - radius) - 0.008f;
            ring = Cut(ring, Mathf.Abs(p.y - 1.000f) - 0.036f, 0.006f);
            ring = Cut(ring, -Opening(p, 0.945f, 0.62f), 0.004f);
            var q = new Vector3(Mathf.Abs(p.x), p.y, p.z);
            // 襟先。薄い板にするため、面に垂直な向きだけ縮めて測る
            Vector3 top = new(0.058f, 1.020f, 0.058f), point = new(0.074f, 0.945f, 0.112f), normal = new Vector3(0.35f, 0.42f, 0.84f).normalized;
            var t = Along(q, top, point);
            var offset = q - Vector3.Lerp(top, point, t);
            var depth = Vector3.Dot(offset, normal);
            var flap = Mathf.Max((offset - normal * depth).magnitude - Mathf.Lerp(0.030f, 0.012f, t), Mathf.Abs(depth) - 0.008f);
            return Join(ring, flap, 0.012f);
        }
        static float Shape(Vector3 p)
        {
            var d = Join(Body(p), Mathf.Min(Sleeve(p, -1), Sleeve(p, 1)), 0.035f);
            return Cut(d, -Opening(p, 0.905f, 0.62f), 0.006f);
        }
        // 襟は薄いので、細かい網目で別に作る
        var shirt = Mesh(Collar, Box(new(-0.13f, 0.91f, -0.11f), new(0.13f, 1.06f, 0.15f)), 0.004f, p => Weight(BoneId.Spine03, BoneId.Neck01, 0.35f * Ramp(0.97f, 1.03f, p.y)));
        shirt.AddRange(Mesh(Shape, Box(new(-0.45f, 0.44f, -0.17f), new(0.45f, 1.07f, 0.17f)), 0.0105f, p =>
        {
            var s = Mathf.Sign(p.x);
            var torso = Vtx.Blend(
                (Weight(BoneId.Pelvis, BoneId.Spine01, Ramp(0.48f, 0.58f, p.y)), 1 - Ramp(0.56f, 0.70f, p.y)),
                (Weight(BoneId.Spine02, BoneId.Spine03, Ramp(0.68f, 0.82f, p.y)), Ramp(0.56f, 0.70f, p.y)));
            if (p.y > 0.97f && Mathf.Abs(p.x) < 0.11f) torso = Weight(BoneId.Spine03, BoneId.Neck01, 0.35f * Ramp(0.97f, 1.03f, p.y));
            var arm = Weight(Side(BoneId.UpperarmL, s), Side(BoneId.LowerarmL, s), Ramp(-0.035f, 0.035f, Vector3.Dot(p - Elbow(s), Mirror(ArmDirection, s))));
            // 肩から袖へ、体から離れるほど腕について動く
            var k = Ramp(-0.05f, 0.055f, Vector3.Dot(p - Shoulder(s), Mirror(ArmDirection, s))) * Ramp(-0.035f, 0.03f, Torso(p) - Sleeve(p, s));
            return Vtx.Blend((torso, 1 - k), (arm, k));
        }));

        // 格子柄。胴と袖に筒状に巻き、背中と袖の継ぎ目では模様の周期を合わせる
        const float period = 0.062f;
        foreach (var t in shirt)
        {
            var c = (t[0].P + t[1].P + t[2].P) / 3;
            var s = Mathf.Sign(c.x);
            var sleeve = Sleeve(c, s) < Torso(c) && Mathf.Abs(c.x) > 0.13f;
            var around = sleeve ? 6 : 15;
            for (var i = 0; i < 3; i++)
            {
                var p = t[i].P;
                if (sleeve)
                {
                    var q = p - Shoulder(s);
                    var along = Vector3.Dot(q, Mirror(ArmDirection, s));
                    var outward = Vector3.Dot(q, Mirror(new Vector3(1, 1, 0).normalized, s));
                    t[i].Uv = new Vector2(Mathf.Atan2(p.z, outward) / (2 * Mathf.PI) * around, along / period);
                }
                else t[i].Uv = new Vector2(Mathf.Atan2(p.x, p.z) / (2 * Mathf.PI) * around, p.y / period);
                if (i > 0) t[i].Uv.x += Mathf.Round((t[0].Uv.x - t[i].Uv.x) / around) * around;
            }
        }
        return shirt;
    }

    static List<Vtx[]> BuildButtons()
    {
        List<Vtx[]> result = [];
        foreach (var y in (ReadOnlySpan<float>)[577, 642, 713, 783])
        {
            var at = Px(840, y);
            at.z = TorsoRadius(at.y).z + 0.0045f;
            var bone = at.y > 0.8f ? BoneId.Spine03 : at.y > 0.67f ? BoneId.Spine02 : BoneId.Spine01;
            result.AddRange(Mesh(p => Ellipsoid(p, at, new(0.0095f, 0.0095f, 0.004f)), new Bounds(at, Vector3.one * 0.03f), 0.003f, _ => Weight(bone)));
        }
        return result;
    }

    static List<Vtx[]> BuildPants()
    {
        static float Leg(Vector3 p, float s)
        {
            var d = Join(Capsule(p, Hip(s), Knee(s), 0.081f, 0.071f), Capsule(p, Knee(s), Mirror(new(0.093f, 0.11f, -0.004f), s), 0.071f, 0.060f), 0.02f);
            d = Join(d, Capsule(p, Mirror(new(0.093f, 0.145f, -0.004f), s), Mirror(new(0.093f, 0.09f, -0.004f), s), 0.066f, 0.066f), 0.004f); // 折り返した裾
            d = Mathf.Max(d, 0.002f - p.x * s); // 左右の脚を分ける
            return Cut(d, 0.098f - p.y, 0.008f) - Mathf.Sin(p.y * 70 + p.z * 45) * 0.0010f;
        }
        static float Shape(Vector3 p)
        {
            var d = Join(Mathf.Min(Leg(p, -1), Leg(p, 1)), Ellipsoid(p, new(0, 0.490f, 0), new(0.166f, 0.075f, 0.112f)), 0.03f);
            return Cut(d, p.y - 0.55f, 0.01f);
        }
        return Mesh(Shape, Box(new(-0.19f, 0.07f, -0.14f), new(0.19f, 0.58f, 0.14f)), 0.0115f, p =>
        {
            var s = Mathf.Sign(p.x);
            var leg = Weight(Side(BoneId.CalfL, s), Side(BoneId.ThighL, s), Ramp(0.225f, 0.315f, p.y));
            return Vtx.Blend((leg, 1 - Ramp(0.39f, 0.50f, p.y)), (Weight(BoneId.Pelvis), Ramp(0.39f, 0.50f, p.y)));
        });
    }

    // ---- 日本酒の瓶。握る所が原点で、+Y が底 ----

    static void BuildBottle(Transform hand)
    {
        var bottle = new GameObject("Bottle").transform;
        bottle.SetParent(hand, false);
        bottle.position = InHand(1, DrunkardPoser.GripDepth.x, DrunkardPoser.GripDepth.y, 0);
        bottle.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.back);

        void Part(string name, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(bottle, false);
            go.AddComponent<MeshFilter>().sharedMesh = AssetUtil.Save(mesh, $"Bottle{name}.asset");
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
        Part("Glass", MeshFactory.Lathe([new(0.001f, -0.100f), new(0.0165f, -0.099f), new(0.0165f, -0.080f), new(0.0135f, -0.077f), new(0.0140f, 0.005f), new(0.0175f, 0.035f), new(0.0300f, 0.062f),
            new(0.0450f, 0.085f), new(0.0510f, 0.105f), new(0.0525f, 0.125f), new(0.0525f, 0.318f), new(0.0500f, 0.329f), new(0.0440f, 0.334f), new(0.001f, 0.331f)], 28), AssetUtil.Lit("BottleGlass", new Color(0.020f, 0.115f, 0.055f), 0.93f));
        Part("Label", MeshFactory.Lathe([new(0.0531f, 0.150f), new(0.0534f, 0.151f), new(0.0534f, 0.294f), new(0.0531f, 0.295f)], 28), AssetUtil.Lit("BottleLabel", new Color(0.95f, 0.92f, 0.84f), 0.15f));
        foreach (var back in (ReadOnlySpan<bool>)[false, true])
        {
            var text = new GameObject("Text").AddComponent<TextMeshPro>();
            text.transform.SetParent(bottle, false);
            text.transform.localPosition = new Vector3(0, 0.2225f, back ? 0.0545f : -0.0545f);
            text.transform.localRotation = Quaternion.Euler(0, back ? 180 : 0, 180); // 口を上にしたとき正しく読める向き
            text.rectTransform.sizeDelta = new Vector2(0.08f, 0.15f);
            text.text = "日\n本\n酒";
            text.fontSize = 0.42f;
            text.fontStyle = FontStyles.Bold;
            text.lineSpacing = -22;
            text.alignment = TextAlignmentOptions.Center;
            text.color = new Color(0.12f, 0.06f, 0.05f);
            text.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    // ---- 材質 ----

    static Material[] CreateMaterials() =>
    [
        AssetUtil.Lit("DrunkardSkin", Color.white, 0.22f, map: BakeFace()),
        AssetUtil.Lit("DrunkardShirt", Color.white, 0.10f, map: AssetUtil.SaveTexture("DrunkardPlaid.png", 128, 128, (u, v) =>
        {
            float Band(float x) => Mathf.SmoothStep(0, 1, (0.25f - Mathf.Abs(x - 0.5f)) * 14 + 0.5f);
            var thread = (Mathf.PerlinNoise(u * 90, v * 90) - 0.5f) * 0.02f;
            var c = 0.075f + 0.085f * (Band(u) + Band(v)) + thread;
            return new Color(c, c, c * 1.04f);
        })),
        AssetUtil.Lit("DrunkardPants", new Color(0.93f, 0.91f, 0.89f), 0.08f),
        AssetUtil.Lit("DrunkardHair", new Color(0.022f, 0.022f, 0.026f), 0.38f),
        AssetUtil.Lit("DrunkardHat", Color.white, 0.10f, map: AssetUtil.SaveTexture("DrunkardHat.png", 512, 512, (u, v) =>
        {
            var (x, y) = (u - 0.5f, v - 0.5f);
            var radius = Mathf.Sqrt(x * x + y * y) * 0.5f;
            var seam = Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(x, y) * Mathf.Rad2Deg * 8, 0)) / 8 * Mathf.Deg2Rad * radius; // いちばん近い縫い目までの距離 (m)
            return Color.Lerp(new Color(0.70f, 0.68f, 0.68f), new Color(0.95f, 0.94f, 0.93f), Mathf.InverseLerp(0.0008f, 0.0022f, seam));
        }, clamp: true)),
    ];

    /// <summary>肌色の地に、イラストの眉・目・鼻・口を写し、酔って赤い頬と鼻を足す。</summary>
    static Texture2D BakeFace()
    {
        var face = new Texture2D(2, 2);
        face.LoadImage(File.ReadAllBytes(FaceImage));
        const float left = 730, top = 250, feather = 9; // 切り出した範囲の、元の絵での位置
        static float Inside(float x, float y, Rect area) =>
            Mathf.Clamp01(Mathf.Min(x - area.xMin, area.xMax - x, Mathf.Min(y - area.yMin, area.yMax - y)) / feather);
        var texture = AssetUtil.SaveTexture("DrunkardFace.png", 1024, 1024, (u, v) =>
        {
            var x = 840 - (FaceArea.x + u * FaceArea.width) * 750;
            var y = 1240 - (FaceArea.y + v * FaceArea.height) * 750;
            static float Blob(float dx, float dy, float rx, float ry) => Mathf.Exp(-(dx * dx / (rx * rx) + dy * dy / (ry * ry)));
            var c = SkinColor;
            var k = Mathf.Max(Inside(x, y, Rect.MinMaxRect(734, 252, 946, 352)), Inside(x, y, Rect.MinMaxRect(785, 330, 895, 438)));
            if (k > 0) c = Color.Lerp(c, face.GetPixelBilinear((x - left) / face.width, 1 - (y - top) / face.height), Mathf.SmoothStep(0, 1, k));
            // 白目や歯まで赤くしないよう、掛け算で染める
            var flush = Mathf.Clamp01(0.75f * (Blob(x - 768, y - 368, 27, 16) + Blob(x - 912, y - 368, 27, 16)) + 0.6f * Blob(x - 833, y - 354, 13, 10));
            c *= Color.Lerp(Color.white, new Color(1, 0.62f, 0.60f), flush);
            c.a = 1;
            return c;
        }, clamp: true);
        UnityEngine.Object.DestroyImmediate(face);
        return texture;
    }
}
