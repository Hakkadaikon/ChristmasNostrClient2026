using UnityEngine;
using XmasNostr.ViewModel;

namespace XmasNostr.View.Karateka;

/// <summary>「走り」「構え」「正拳突き」の姿勢を計算して骨格に適用する。</summary>
public sealed class KaratekaPoser
{
    readonly KaratekaRig rig;

    public KaratekaPoser(KaratekaRig rig)
    {
        this.rig = rig;
        rig.Initialize();
    }

    /// <param name="run">0=立って突く 1=走りながら突く</param>
    /// <param name="stride">走りの位相（1で2歩）</param>
    /// <param name="speed">走る速さ m/s</param>
    /// <param name="punch">突きの位相。整数部の偶奇で左右が入れ替わる</param>
    public void Apply(float run, float stride, float speed, float punch)
    {
        var index = Mathf.FloorToInt(punch);
        var snap = PunchCurve(punch - index);
        var rightExtend = index % 2 == 0 ? snap : 1 - snap;
        var leftExtend = 1 - rightExtend;
        var amplitude = Mathf.Clamp(speed / 3.5f, 0.35f, 1.35f);

        // --- 胴体 ---
        var bob = Mathf.Abs(Mathf.Sin(stride * Mathf.PI * 2)) * 0.05f * amplitude;
        var pelvisY = Mathf.Lerp(rig.HipHeight - 0.2f, rig.HipHeight - 0.075f + bob, run);
        var sway = (rightExtend - 0.5f) * 2;
        var lean = Mathf.Lerp(2, 11 * amplitude, run);
        var pelvisRest = rig.Rest("pelvis");
        var pelvis = Quaternion.Euler(lean * 0.5f, -sway * 6, 0);
        var chest = Quaternion.Euler(lean, -sway * 17, 0);
        var head = Quaternion.Euler(lean * 0.2f, 0, 0);
        rig.SetTorso(new Vector3(0, pelvisY, pelvisRest.z), pelvis, chest, head);

        // --- 腕（正拳突きと引き手） ---
        PoseArm(0, leftExtend, chest);
        PoseArm(1, rightExtend, chest);

        // --- 脚 ---
        PoseLeg(0, stride, run, amplitude);
        PoseLeg(1, stride + 0.5f, run, amplitude);
    }

    /// <summary>一気に突き切り、残りは極めて止める。</summary>
    static float PunchCurve(float t)
    {
        var x = Mathf.Clamp01(t / PunchClock.ImpactPhase);
        return 1 - (1 - x) * (1 - x) * (1 - x);
    }

    void PoseArm(int arm, float extend, Quaternion chest)
    {
        var side = arm == 0 ? -1f : 1f;
        rig.SetClavicle(arm, chest, Mathf.Lerp(-8, 14, extend));
        var chestPos = rig.transform.InverseTransformPoint(rig.Bone("spine_03").position);
        // 引き手は脇の横・手のひら上、突き手は水月の高さの正中線・手のひら下
        var chamber = chestPos + chest * new Vector3(side * 0.205f, -0.03f, 0.0f);
        var reach = new Vector3(side * 0.03f, chestPos.y + 0.13f, chestPos.z + 0.72f);
        var target = Vector3.Lerp(chamber, reach, extend);
        target.x += side * 0.05f * Mathf.Sin(extend * Mathf.PI);
        var elbow = Vector3.Slerp(chest * new Vector3(side * 0.12f, -0.1f, -1), new Vector3(side * 0.5f, -1, 0), extend);
        var twist = Mathf.Clamp01((extend - 0.35f) / 0.65f) * 180;
        var forward = extend < 0.02f ? Vector3.forward : (target - chamber).normalized;
        var palm = Quaternion.AngleAxis(-side * twist, forward) * Vector3.up;
        rig.SetArm(arm, target, elbow, palm);
    }

    void PoseLeg(int leg, float phase, float run, float amplitude)
    {
        var side = leg == 0 ? -1f : 1f;
        var t = Mathf.Repeat(phase, 1);
        float z, y, pitch;
        const float stance = 0.4f;
        if (t < stance)
        {
            var u = t / stance;
            z = Mathf.Lerp(0.36f, -0.46f, u);
            y = Mathf.Max(0, u - 0.7f) * 0.25f;
            pitch = Mathf.Lerp(-8, 38, Mathf.Clamp01((u - 0.45f) / 0.55f));
        }
        else
        {
            var u = (t - stance) / (1 - stance);
            z = Mathf.Lerp(-0.46f, 0.36f, Mathf.SmoothStep(0, 1, u));
            y = Mathf.Sin(u * Mathf.PI) * 0.36f + 0.075f * (1 - u);
            pitch = Mathf.Lerp(62, -8, Mathf.SmoothStep(0, 1, u)) ;
        }
        var running = new Vector3(side * 0.085f, rig.AnkleHeight + y * amplitude, z * amplitude);
        var standing = new Vector3(side * 0.36f, rig.AnkleHeight, side * 0.02f);
        var target = Vector3.Lerp(standing, running, run);
        target.y += Mathf.Sin(run * Mathf.PI) * 0.06f;
        var knee = Vector3.Slerp(new Vector3(side * 0.55f, 0, 1), new Vector3(side * 0.05f, 0, 1), run);
        rig.SetLeg(leg, target, knee, pitch * run, Mathf.Lerp(side * 28, side * 4, run));
    }
}