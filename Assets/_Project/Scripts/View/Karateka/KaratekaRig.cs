using System.Collections.Generic;
using UnityEngine;

namespace XmasNostr.View.Karateka;

/// <summary>
/// 空手家の骨格。全ボーンが「回転なし」の状態で基本姿勢になるよう作ってあるので、
/// ボーンの回転 = 基本姿勢からの差分 として扱える。座標はすべてルートのローカル空間（+Z が正面）。
/// </summary>
public sealed class KaratekaRig : MonoBehaviour
{
    [SerializeField] internal Transform[] bones;

    readonly Dictionary<string, Transform> byName = new();
    readonly Dictionary<string, Vector3> rest = new();
    Arm[] arms;
    Leg[] legs;
    bool ready;

    public float HipHeight { get; private set; }
    public float AnkleHeight { get; private set; }

    sealed class Arm
    {
        public Transform Upper, Lower, Hand;
        public Vector3 UpperDir, LowerDir, HandDir, PalmDir, ThumbSide;
        public float UpperLength, LowerLength;
        public Transform[][] Fingers;
        public Transform[] Thumb;
        public Vector3[][] FingerDirs;
        public Vector3[] ThumbDirs;
        public float Side;
    }

    sealed class Leg
    {
        public Transform Upper, Lower, Foot, Ball;
        public Vector3 UpperDir, LowerDir;
        public float UpperLength, LowerLength;
    }

    void Awake() => Initialize();

    public void Initialize()
    {
        if (ready) return;
        ready = true;
        foreach (var b in bones)
        {
            byName[b.name] = b;
            rest[b.name] = transform.InverseTransformPoint(b.position);
        }
        arms = new[] { CreateArm("l", -1), CreateArm("r", 1) };
        legs = new[] { CreateLeg("l"), CreateLeg("r") };
        HipHeight = rest["pelvis"].y;
        AnkleHeight = rest["foot_l"].y;
    }

    public Transform Bone(string boneName) => byName[boneName];
    public Vector3 Rest(string boneName) => rest[boneName];
    Vector3 Local(Transform t) => transform.InverseTransformPoint(t.position);
    void SetRotation(Transform t, Quaternion q) => t.rotation = transform.rotation * q;

    Arm CreateArm(string s, float side)
    {
        Vector3 u = rest["upperarm_" + s], l = rest["lowerarm_" + s], h = rest["hand_" + s];
        var handDir = (rest["middle_01_" + s] - h).normalized;
        var across = rest["index_01_" + s] - rest["pinky_01_" + s];
        // 基本姿勢では手のひらは体の側を向く
        var palm = Vector3.Cross(across, handDir).normalized;
        if (palm.x * side > 0) palm = -palm;
        Transform[] Chain(string f) => new[] { byName[$"{f}_01_{s}"], byName[$"{f}_02_{s}"], byName[$"{f}_03_{s}"] };
        Vector3[] Dirs(string f)
        {
            Vector3 a = rest[$"{f}_01_{s}"], b = rest[$"{f}_02_{s}"], c = rest[$"{f}_03_{s}"];
            return new[] { (b - a).normalized, (c - b).normalized, (c - b).normalized };
        }
        return new Arm
        {
            Side = side,
            Upper = byName["upperarm_" + s], Lower = byName["lowerarm_" + s], Hand = byName["hand_" + s],
            UpperDir = (l - u).normalized, LowerDir = (h - l).normalized, HandDir = handDir, PalmDir = palm,
            ThumbSide = Vector3.ProjectOnPlane(across, handDir).normalized,
            UpperLength = (l - u).magnitude, LowerLength = (h - l).magnitude,
            Fingers = new[] { Chain("index"), Chain("middle"), Chain("ring"), Chain("pinky") },
            Thumb = Chain("thumb"),
            FingerDirs = new[] { Dirs("index"), Dirs("middle"), Dirs("ring"), Dirs("pinky") },
            ThumbDirs = Dirs("thumb"),
        };
    }

    Leg CreateLeg(string s)
    {
        Vector3 u = rest["thigh_" + s], l = rest["calf_" + s], f = rest["foot_" + s];
        return new Leg
        {
            Upper = byName["thigh_" + s], Lower = byName["calf_" + s], Foot = byName["foot_" + s], Ball = byName["ball_" + s],
            UpperDir = (l - u).normalized, LowerDir = (f - l).normalized,
            UpperLength = (l - u).magnitude, LowerLength = (f - l).magnitude,
        };
    }

    /// <summary>骨盤の位置と、骨盤→胸→頭の向きを決める。腕脚より先に呼ぶ。</summary>
    public void SetTorso(Vector3 pelvisPosition, Quaternion pelvis, Quaternion chest, Quaternion head)
    {
        byName["pelvis"].position = transform.TransformPoint(pelvisPosition);
        SetRotation(byName["pelvis"], pelvis);
        SetRotation(byName["spine_01"], Quaternion.Slerp(pelvis, chest, 0.35f));
        SetRotation(byName["spine_02"], Quaternion.Slerp(pelvis, chest, 0.7f));
        SetRotation(byName["spine_03"], chest);
        SetRotation(byName["neck_01"], Quaternion.Slerp(chest, head, 0.5f));
        SetRotation(byName["head"], head);
    }

    public Vector3 ShoulderPosition(int arm) => Local(arms[arm].Upper);

    /// <summary>鎖骨を前後に回して、突きに肩を乗せる。</summary>
    public void SetClavicle(int arm, Quaternion chest, float forwardDegrees)
    {
        var a = arms[arm];
        SetRotation(byName[arm == 0 ? "clavicle_l" : "clavicle_r"], chest * Quaternion.Euler(0, -a.Side * forwardDegrees, 0));
    }

    /// <summary>手首を target へ。elbow は肘を向ける方向、palm は手のひらの向き。</summary>
    public void SetArm(int arm, Vector3 target, Vector3 elbow, Vector3 palm)
    {
        var a = arms[arm];
        var shoulder = Local(a.Upper);
        SolveTwoBone(shoulder, target, elbow, a.UpperLength, a.LowerLength, out var joint, out var end);
        Vector3 upper = (joint - shoulder).normalized, lower = (end - joint).normalized;
        var restPole = Vector3.back;
        var pole = Vector3.Cross(Vector3.Cross(end - shoulder, elbow), end - shoulder);
        SetRotation(a.Upper, Aim(a.UpperDir, restPole, upper, pole));

        var untwisted = Aim(a.LowerDir, restPole, lower, pole);
        var hand = Aim(a.HandDir, a.PalmDir, lower, palm);
        // 前腕のねじれは手首と半分ずつ分ける
        SetRotation(a.Lower, Quaternion.Slerp(untwisted, Aim(a.LowerDir, a.PalmDir, lower, palm), 0.5f));
        SetRotation(a.Hand, hand);
        MakeFist(a, hand);
    }

    static readonly float[] FingerCurl = { 84, 176, 236 };
    // 親指の各節の向き（指先方向, 親指側, 手のひら側）。人差し指・中指の外側に巻き付ける
    static readonly Vector3[] ThumbPose = { new(0.80f, 0.22f, 0.55f), new(0.55f, -0.25f, 0.80f), new(-0.05f, -0.95f, 0.30f) };

    void MakeFist(Arm a, Quaternion hand)
    {
        // 基本姿勢では指が開いているので、開きを打ち消して平行に揃えてから曲げる
        for (var f = 0; f < a.Fingers.Length; f++)
            for (var i = 0; i < 3; i++)
            {
                var r = FingerCurl[i] * Mathf.Deg2Rad;
                var dir = a.HandDir * Mathf.Cos(r) + a.PalmDir * Mathf.Sin(r);
                SetRotation(a.Fingers[f][i], hand * Aim(a.FingerDirs[f][i], a.ThumbSide, dir, a.ThumbSide));
            }
        for (var i = 0; i < 3; i++)
        {
            var dir = a.HandDir * ThumbPose[i].x + a.ThumbSide * ThumbPose[i].y + a.PalmDir * ThumbPose[i].z;
            SetRotation(a.Thumb[i], hand * Aim(a.ThumbDirs[i], a.PalmDir, dir, a.PalmDir - a.HandDir * 0.3f));
        }
    }

    /// <summary>足首を target へ。pitch は足の甲の角度（+でかかとが上がる）、yaw はつま先の開き。</summary>
    public void SetLeg(int leg, Vector3 target, Vector3 knee, float pitch, float yaw)
    {
        var l = legs[leg];
        var hip = Local(l.Upper);
        SolveTwoBone(hip, target, knee, l.UpperLength, l.LowerLength, out var joint, out var end);
        var pole = Vector3.Cross(Vector3.Cross(end - hip, knee), end - hip);
        SetRotation(l.Upper, Aim(l.UpperDir, Vector3.forward, joint - hip, pole));
        SetRotation(l.Lower, Aim(l.LowerDir, Vector3.forward, end - joint, pole));
        SetRotation(l.Foot, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(pitch, 0, 0));
        SetRotation(l.Ball, Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(Mathf.Clamp(pitch, -10, 60) * 0.4f, 0, 0));
    }

    static Quaternion Aim(Vector3 restDir, Vector3 restPole, Vector3 dir, Vector3 pole) =>
        Quaternion.LookRotation(dir, pole) * Quaternion.Inverse(Quaternion.LookRotation(restDir, restPole));

    static void SolveTwoBone(Vector3 root, Vector3 target, Vector3 pole, float a, float b, out Vector3 joint, out Vector3 end)
    {
        var to = target - root;
        var d = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.001f, (a + b) * 0.998f);
        var dir = to.normalized;
        end = root + dir * d;
        var x = (a * a - b * b + d * d) / (2 * d);
        var y = Mathf.Sqrt(Mathf.Max(0, a * a - x * x));
        joint = root + dir * x + Vector3.ProjectOnPlane(pole, dir).normalized * y;
    }
}