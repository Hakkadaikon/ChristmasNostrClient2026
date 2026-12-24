using System;
using UnityEngine;

namespace XmasNostr.View.Karateka;

/// <summary>
/// 空手家と酔っぱらいが共に使う骨格。全ボーンが「回転なし」の状態で基本姿勢になるよう作ってあるので、
/// ボーンの回転 = 基本姿勢からの差分 として扱える。座標はすべてルートのローカル空間（+Z が正面）。
/// Transform の読み書きは Unity 本体との往復で高くつくので、親子の計算は C# 側で済ませ、
/// 動くボーンに1回ずつ書き込むだけにする。
/// </summary>
public sealed class KaratekaRig : MonoBehaviour
{
    [SerializeField] internal Transform[] bones;

    readonly Transform[] byId = new Transform[BoneIdNames.Count];
    readonly Vector3[] rest = new Vector3[BoneIdNames.Count];
    readonly Arm[] arms = new Arm[2];
    readonly Leg[] legs = new Leg[2];
    bool ready;

    // 直前の SetTorso の結果
    Vector3 pelvisPosition, chestPosition;
    Quaternion pelvisRotation, chestRotation;

    public float HipHeight { get; private set; }
    public float AnkleHeight { get; private set; }

    /// <summary>胸のボーンの現在位置。</summary>
    public Vector3 ChestPosition => chestPosition;

    /// <summary>構造体のまま配列に置き、ref で参照する（コピーもヒープ確保もしない）。</summary>
    struct Arm
    {
        public Transform Clavicle, Upper, Lower, Hand;
        public Vector3 ClavicleOffset, UpperOffset; // 親のボーンから見た位置
        public Quaternion ClavicleRotation, UpperRestInverse, LowerRestInverse, LowerPalmRestInverse, HandRestInverse;
        public float UpperLength, LowerLength, Side;
    }

    struct Leg
    {
        public Transform Upper, Lower, Foot, Ball;
        public Vector3 UpperOffset;
        public Quaternion UpperRestInverse, LowerRestInverse;
        public float UpperLength, LowerLength;
    }

    void Awake() => Initialize();

    public void Initialize()
    {
        if (ready) return;
        ready = true;
        foreach (var bone in bones)
        {
            if (!BoneIdNames.TryParse(bone.name, out var id)) continue;
            byId[(int)id] = bone;
            rest[(int)id] = transform.InverseTransformPoint(bone.position);
        }
        for (var id = 0; id < byId.Length; id++)
            if (byId[id] == null) throw new InvalidOperationException($"ボーンがありません: {(BoneId)id}");

        for (var side = 0; side < 2; side++)
        {
            arms[side] = CreateArm(side);
            legs[side] = CreateLeg(side);
        }
        HipHeight = Rest(BoneId.Pelvis).y;
        AnkleHeight = Rest(BoneId.FootL).y;
    }

    public Transform Bone(BoneId id) => byId[(int)id];
    public Vector3 Rest(BoneId id) => rest[(int)id];

    Arm CreateArm(int s)
    {
        var side = s == 0 ? -1f : 1f;
        Vector3 u = Rest(BoneId.UpperarmL + s), l = Rest(BoneId.LowerarmL + s), h = Rest(BoneId.HandL + s);
        Vector3 upperDir = (l - u).normalized, lowerDir = (h - l).normalized, handDir = (Rest(BoneId.Middle01L + s) - h).normalized;
        var across = Rest(BoneId.Index01L + s) - Rest(BoneId.Pinky01L + s);
        // 基本姿勢では手のひらは体の側を向く
        var palm = Vector3.Cross(across, handDir).normalized;
        if (palm.x * side > 0) palm = -palm;
        MakeFist(s, handDir, palm, Vector3.ProjectOnPlane(across, handDir).normalized);
        return new()
        {
            Side = side,
            Clavicle = Bone(BoneId.ClavicleL + s), Upper = Bone(BoneId.UpperarmL + s), Lower = Bone(BoneId.LowerarmL + s), Hand = Bone(BoneId.HandL + s),
            ClavicleOffset = Rest(BoneId.ClavicleL + s) - Rest(BoneId.Spine03),
            UpperOffset = u - Rest(BoneId.ClavicleL + s),
            ClavicleRotation = Quaternion.identity,
            UpperRestInverse = InverseLook(upperDir, Vector3.back),
            LowerRestInverse = InverseLook(lowerDir, Vector3.back),
            LowerPalmRestInverse = InverseLook(lowerDir, palm),
            HandRestInverse = InverseLook(handDir, palm),
            UpperLength = (l - u).magnitude, LowerLength = (h - l).magnitude,
        };
    }

    Leg CreateLeg(int s)
    {
        Vector3 u = Rest(BoneId.ThighL + s), l = Rest(BoneId.CalfL + s), f = Rest(BoneId.FootL + s);
        return new()
        {
            Upper = Bone(BoneId.ThighL + s), Lower = Bone(BoneId.CalfL + s), Foot = Bone(BoneId.FootL + s), Ball = Bone(BoneId.BallL + s),
            UpperOffset = u - Rest(BoneId.Pelvis),
            UpperRestInverse = InverseLook((l - u).normalized, Vector3.forward),
            LowerRestInverse = InverseLook((f - l).normalized, Vector3.forward),
            UpperLength = (l - u).magnitude, LowerLength = (f - l).magnitude,
        };
    }

    /// <summary>拳の形は手首に対して変わらないので、最初に1度だけ握らせる。</summary>
    void MakeFist(int s, Vector3 handDir, Vector3 palmDir, Vector3 thumbSide)
    {
        ReadOnlySpan<BoneId> fingers = [BoneId.Index01L, BoneId.Middle01L, BoneId.Ring01L, BoneId.Pinky01L];
        ReadOnlySpan<float> curl = [84, 176, 236];
        // 親指の各節の向き（指先方向, 親指側, 手のひら側）。人差し指・中指の外側に巻き付ける
        ReadOnlySpan<Vector3> thumb = [new(0.80f, 0.22f, 0.55f), new(0.55f, -0.25f, 0.80f), new(-0.05f, -0.95f, 0.30f)];

        // 基本姿勢では指が開いているので、開きを打ち消して平行に揃えてから曲げる
        foreach (var finger in fingers)
        {
            var parent = Quaternion.identity;
            for (var i = 0; i < 3; i++)
            {
                var r = curl[i] * Mathf.Deg2Rad;
                var dir = handDir * Mathf.Cos(r) + palmDir * Mathf.Sin(r);
                Curl(finger + s, i, ref parent, Quaternion.LookRotation(dir, thumbSide) * InverseLook(SegmentDirection(finger + s, i), thumbSide));
            }
        }
        var thumbParent = Quaternion.identity;
        for (var i = 0; i < 3; i++)
        {
            var dir = handDir * thumb[i].x + thumbSide * thumb[i].y + palmDir * thumb[i].z;
            Curl(BoneId.Thumb01L + s, i, ref thumbParent, Quaternion.LookRotation(dir, palmDir - handDir * 0.3f) * InverseLook(SegmentDirection(BoneId.Thumb01L + s, i), palmDir));
        }

        // rotation は手首から見た向き
        void Curl(BoneId first, int segment, ref Quaternion parent, Quaternion rotation)
        {
            Bone(first + segment * 2).localRotation = Quaternion.Inverse(parent) * rotation;
            parent = rotation;
        }

        // 指先の節には次のボーンが無いので、手前の節と同じ向きとみなす
        Vector3 SegmentDirection(BoneId first, int segment)
        {
            var from = first + Math.Min(segment, 1) * 2;
            return (Rest(from + 2) - Rest(from)).normalized;
        }
    }

    /// <summary>骨盤の位置と、骨盤→胸→頭の向きを決める。腕脚より先に呼ぶ。</summary>
    public void SetTorso(Vector3 position, Quaternion pelvis, Quaternion chest, Quaternion head)
    {
        var spine1 = Quaternion.Slerp(pelvis, chest, 0.35f);
        var spine2 = Quaternion.Slerp(pelvis, chest, 0.7f);
        var neck = Quaternion.Slerp(chest, head, 0.5f);
        (pelvisPosition, pelvisRotation, chestRotation) = (position, pelvis, chest);
        chestPosition = position
            + pelvis * (Rest(BoneId.Spine01) - Rest(BoneId.Pelvis))
            + spine1 * (Rest(BoneId.Spine02) - Rest(BoneId.Spine01))
            + spine2 * (Rest(BoneId.Spine03) - Rest(BoneId.Spine02));

        Bone(BoneId.Pelvis).SetPositionAndRotation(transform.TransformPoint(position), transform.rotation * pelvis);
        Bone(BoneId.Spine01).localRotation = Quaternion.Inverse(pelvis) * spine1;
        Bone(BoneId.Spine02).localRotation = Quaternion.Inverse(spine1) * spine2;
        Bone(BoneId.Spine03).localRotation = Quaternion.Inverse(spine2) * chest;
        Bone(BoneId.Neck01).localRotation = Quaternion.Inverse(chest) * neck;
        Bone(BoneId.Head).localRotation = Quaternion.Inverse(neck) * head;
    }

    /// <summary>鎖骨を前後に回して、突きに肩を乗せる。SetArm より先に呼ぶ。</summary>
    public void SetClavicle(int arm, float forwardDegrees)
    {
        ref var a = ref arms[arm];
        var local = Quaternion.Euler(0, -a.Side * forwardDegrees, 0);
        a.ClavicleRotation = chestRotation * local;
        a.Clavicle.localRotation = local;
    }

    /// <summary>手首を target へ。elbow は肘を向ける方向、palm は手のひらの向き。</summary>
    public void SetArm(int arm, Vector3 target, Vector3 elbow, Vector3 palm)
    {
        ref readonly var a = ref arms[arm];
        var shoulder = Shoulder(a);
        SolveTwoBone(shoulder, target, elbow, a.UpperLength, a.LowerLength, out var joint, out var end);
        ApplyArm(a, shoulder, joint, end, elbow, (end - joint).normalized, palm);
    }

    /// <summary>棒を握った手を grip へ。axis は小指側から親指側への棒の向きで、手首を曲げてぴったり合わせる。</summary>
    /// <param name="depth">手首から棒まで、指先の方向 (x) と手のひらの方向 (y) の距離</param>
    public void SetGrip(int arm, Vector3 grip, Vector3 elbow, Vector3 axis, Vector2 depth)
    {
        ref readonly var a = ref arms[arm];
        var shoulder = Shoulder(a);
        SolveTwoBone(shoulder, grip, elbow, a.UpperLength, a.LowerLength, out var joint, out var end);
        var hand = Vector3.ProjectOnPlane(end - joint, axis).normalized;
        SolveTwoBone(shoulder, grip - hand * depth.x - a.Side * depth.y * Vector3.Cross(hand, axis), elbow, a.UpperLength, a.LowerLength, out joint, out end);
        ApplyArm(a, shoulder, joint, end, elbow, hand, a.Side * Vector3.Cross(hand, axis));
    }

    Vector3 Shoulder(in Arm a) => chestPosition + chestRotation * a.ClavicleOffset + a.ClavicleRotation * a.UpperOffset;

    static void ApplyArm(in Arm a, Vector3 shoulder, Vector3 joint, Vector3 end, Vector3 elbow, Vector3 handDir, Vector3 palm)
    {
        Vector3 upperDir = (joint - shoulder).normalized, lowerDir = (end - joint).normalized;
        var pole = Vector3.Cross(Vector3.Cross(end - shoulder, elbow), end - shoulder);

        var upper = Quaternion.LookRotation(upperDir, pole) * a.UpperRestInverse;
        var towardPalm = Quaternion.LookRotation(lowerDir, palm);
        // 前腕のねじれは手首と半分ずつ分ける
        var lower = Quaternion.Slerp(Quaternion.LookRotation(lowerDir, pole) * a.LowerRestInverse, towardPalm * a.LowerPalmRestInverse, 0.5f);
        var hand = Quaternion.LookRotation(handDir, palm) * a.HandRestInverse;

        a.Upper.localRotation = Quaternion.Inverse(a.ClavicleRotation) * upper;
        a.Lower.localRotation = Quaternion.Inverse(upper) * lower;
        a.Hand.localRotation = Quaternion.Inverse(lower) * hand;
    }

    /// <summary>足首を target へ。pitch は足の甲の角度（+でかかとが上がる）、yaw はつま先の開き。</summary>
    public void SetLeg(int leg, Vector3 target, Vector3 knee, float pitch, float yaw)
    {
        ref readonly var l = ref legs[leg];
        var hip = pelvisPosition + pelvisRotation * l.UpperOffset;
        SolveTwoBone(hip, target, knee, l.UpperLength, l.LowerLength, out var joint, out var end);
        var pole = Vector3.Cross(Vector3.Cross(end - hip, knee), end - hip);

        var upper = Quaternion.LookRotation(joint - hip, pole) * l.UpperRestInverse;
        var lower = Quaternion.LookRotation(end - joint, pole) * l.LowerRestInverse;
        var foot = Quaternion.Euler(0, yaw, 0) * Quaternion.Euler(pitch, 0, 0);
        l.Upper.localRotation = Quaternion.Inverse(pelvisRotation) * upper;
        l.Lower.localRotation = Quaternion.Inverse(upper) * lower;
        l.Foot.localRotation = Quaternion.Inverse(lower) * foot;
        // つま先と足は同じ軸（X）で回るので、差だけを書けばよい
        l.Ball.localRotation = Quaternion.Euler(Mathf.Clamp(pitch, -10, 60) * 0.4f - pitch, 0, 0);
    }

    static Quaternion InverseLook(Vector3 direction, Vector3 pole) => Quaternion.Inverse(Quaternion.LookRotation(direction, pole));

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
