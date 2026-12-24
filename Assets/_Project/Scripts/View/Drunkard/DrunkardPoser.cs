using UnityEngine;
using XmasNostr.View.Karateka;

namespace XmasNostr.View.Drunkard;

/// <param name="Stride">歩みの位相（1で2歩。戻れば後ずさり）</param>
/// <param name="Roll">体の左右の傾き（度）</param>
/// <param name="Drink">瓶を口へ運んだ度合い (0〜1)</param>
/// <param name="Swing">瓶を振りかぶった度合い (0〜1)。両足は地面を離れる</param>
/// <param name="Thrust">振り下ろした度合い。1で看板に当たり、2で振り抜く</param>
public readonly record struct DrunkPose(float Stride, float Roll, float Drink = 0, float Swing = 0, float Thrust = 0);

/// <summary>「千鳥足」「瓶からの一口」「瓶での一撃」の姿勢を計算して骨格に適用する。瓶は右手に握っている。</summary>
public sealed class DrunkardPoser
{
    /// <summary>歩みの位相が1進む間に歩く距離 (m、モデルの座標)。足が雪の上を滑らない値。</summary>
    public const float StrideLength = 0.32f / Stance;
    const float Stance = 0.6f;

    // 握った所から見た瓶の寸法 (m)
    const float MouthLength = 0.105f;
    /// <summary>瓶の胴のまん中。ここが看板に当たる。</summary>
    public const float BottleBody = 0.22f;
    const float BottleRadius = 0.053f;

    /// <summary>手首から、瓶を握る手のひらの中まで（指先の方向, 手のひらの方向）。</summary>
    public static readonly Vector2 GripDepth = new(0.055f, 0.021f);

    readonly KaratekaRig rig;
    readonly Transform bottle;
    readonly Quaternion hanging;
    readonly Vector3 twirlAxis, lips;

    public DrunkardPoser(KaratekaRig rig, Transform bottle, Vector3 lips)
    {
        (this.rig, this.bottle) = (rig, bottle);
        rig.Initialize();
        hanging = Quaternion.FromToRotation(Vector3.up, Vector3.back); // 基本姿勢では手のひらの中を前後に貫く
        twirlAxis = (rig.Rest(BoneId.HandR) - rig.Rest(BoneId.LowerarmR)).normalized;
        this.lips = lips - rig.Rest(BoneId.Head);
        Apply(new(0, 0, Swing: 1, Thrust: 1));
        HitOffset = rig.transform.InverseTransformPoint(bottle.TransformPoint(0, BottleBody, 0)) + Vector3.forward * BottleRadius;
    }

    /// <summary>振り下ろした瓶が当たる所。</summary>
    public Vector3 HitOffset { get; }

    public void Apply(in DrunkPose pose)
    {
        var (stride, roll, drink, swing, thrust) = pose;
        var step = Mathf.Sin(stride * Mathf.PI * 2);
        var down = Mathf.Clamp01(thrust);
        var through = Mathf.Clamp01(thrust - 1);
        roll *= 1 - swing;

        // --- 胴体。頭は体より遅れて大きく揺れる ---
        var twist = Mathf.Lerp(38, -34, down) - 14 * through;
        var bend = Mathf.Lerp(-12, 20, down) + 14 * through;
        var pelvis = Quaternion.Euler(4 * (1 - drink) + bend * 0.4f * swing, step * 7 * (1 - swing) + twist * 0.4f * swing, roll * 0.55f);
        var chest = Quaternion.Euler(Mathf.Lerp(9, -9, drink) * (1 - swing) + bend * swing, -step * 9 * (1 - swing) + twist * swing, roll);
        var head = Quaternion.Euler(Mathf.Lerp(12, -24, drink) * (1 - swing) + bend * 0.3f * swing, 0, roll * Mathf.Lerp(1.5f, 0.6f, drink));
        var bob = Mathf.Abs(step) * 0.012f;
        rig.SetTorso(new Vector3(-roll * 0.0025f, rig.HipHeight - 0.03f + bob, rig.Rest(BoneId.Pelvis).z), pelvis, chest, head);

        // --- 脚 ---
        PoseLeg(0, stride, swing);
        PoseLeg(1, stride + 0.5f, swing);

        // --- 左腕。転ばないよう、傾いた側と反対へ広げる ---
        rig.SetClavicle(0, 0);
        var balance = chest * new Vector3(-0.36f, -0.10f + roll * 0.008f, 0.07f - step * 0.10f);
        var fling = chest * Vector3.Lerp(new Vector3(-0.34f, 0.16f, 0.18f), new Vector3(-0.30f, -0.20f, -0.16f), down);
        rig.SetArm(0, rig.ChestPosition + Vector3.Lerp(balance, fling, swing), new Vector3(-0.4f, -0.7f, -0.6f), new Vector3(0.4f, -1, 0.1f));

        PoseBottleArm(chest, step, drink, swing, down, through);
    }

    void PoseBottleArm(Quaternion chest, float step, float drink, float swing, float down, float through)
    {
        // grip は瓶を握る所、body は握った所から瓶の底への向き
        var grip = chest * new Vector3(0.27f, -0.13f, 0.17f + step * 0.06f);
        var body = new Vector3(0.12f, -1, 0.15f + step * 0.18f);
        grip += rig.ChestPosition;

        if (drink > 0)
        {
            var neck = rig.Bone(BoneId.Head);
            var mouth = rig.transform.InverseTransformPoint(neck.TransformPoint(lips));
            var pour = new Vector3(0.30f, 0.62f, 0.72f).normalized;
            grip = Vector3.Lerp(grip, mouth + pour * (MouthLength + 0.005f), drink) + Vector3.forward * (0.08f * Mathf.Sin(drink * Mathf.PI));
            // 下から前を通して上へ傾ける
            body = drink < 0.5f ? Vector3.Slerp(body, new Vector3(0.2f, 0, 1), drink * 2) : Vector3.Slerp(new Vector3(0.2f, 0, 1), pour, drink * 2 - 1);
        }
        if (swing > 0)
        {
            // 頭の後ろから真上を通して斜め前へ、さらに左下へ振り抜く。真後ろのカメラから、瓶が体に隠れないように傾ける
            Vector3 raised = new(0.20f, 0.42f, -0.06f), hit = new(-0.14f, 0.13f, 0.34f), end = new(-0.20f, -0.08f, 0.26f);
            var middle = new Vector3(0.14f, 0.48f, 0.22f);
            var arc = Vector3.Lerp(Vector3.Lerp(raised, middle, down), Vector3.Lerp(middle, hit, down), down);
            var over = new Vector3(0.1f, 1, 0.1f);
            var blade = down < 0.5f ? Vector3.Slerp(new Vector3(0.25f, 0.45f, -0.85f), over, down * 2) : Vector3.Slerp(over, new Vector3(-0.66f, 0.02f, 0.75f), down * 2 - 1);
            blade = Vector3.Slerp(blade, new Vector3(-0.85f, -0.5f, 0.15f), through);
            grip = Vector3.Lerp(grip, rig.ChestPosition + Vector3.Lerp(arc, end, through), swing);
            body = Vector3.Slerp(body, blade, swing);
        }

        // 普段は瓶を逆さにしないよう底を小指側に、殴るときは手の中で回して底を親指側に持つ
        var flipped = Mathf.SmoothStep(0, 1, swing);
        body.Normalize();
        bottle.localRotation = Quaternion.AngleAxis(180 * flipped, twirlAxis) * hanging;
        rig.SetClavicle(1, Mathf.Lerp(0, Mathf.Lerp(-12, 16, down), swing));
        var elbow = Vector3.Lerp(new Vector3(0.7f, -0.6f, -0.5f), new Vector3(0.9f, -0.5f, 0.1f), Mathf.Max(swing, drink));
        rig.SetGrip(1, grip, elbow, flipped < 0.5f ? -body : body, GripDepth);
    }

    void PoseLeg(int leg, float phase, float swing)
    {
        var side = leg == 0 ? -1f : 1f;
        var u = Mathf.Repeat(phase, 1);
        float z, lift, pitch;
        if (u < Stance)
        {
            z = Mathf.Lerp(0.16f, -0.16f, u / Stance);
            lift = 0;
            pitch = 0;
        }
        else
        {
            var k = (u - Stance) / (1 - Stance);
            z = Mathf.Lerp(-0.16f, 0.16f, Mathf.SmoothStep(0, 1, k));
            lift = Mathf.Sin(k * Mathf.PI) * 0.07f;
            pitch = Mathf.Sin(k * Mathf.PI * 2) * 22;
        }
        // 踏む場所が一歩ごとに内や外へずれる。足を上げている間にだけずらす
        var foot = Mathf.Floor(phase) + (u < Stance ? 0 : Mathf.SmoothStep(0, 1, (u - Stance) / (1 - Stance)));
        var x = side * 0.095f + 0.035f * Mathf.Sin(foot * 2.4f + leg);
        var walking = new Vector3(x, rig.AnkleHeight + lift, z);
        var flying = leg == 0 ? new Vector3(-0.13f, rig.AnkleHeight + 0.17f, 0.16f) : new Vector3(0.12f, rig.AnkleHeight + 0.10f, -0.24f);
        rig.SetLeg(leg, Vector3.Lerp(walking, flying, swing), new Vector3(side * 0.25f, 0, 1),
            Mathf.Lerp(pitch, leg == 0 ? 0 : 45, swing), side * 16);
    }
}
