using System;
using TMPro;
using UnityEngine;
using XmasNostr.View.Karateka;
using XmasNostr.ViewModel;

namespace XmasNostr.View;

/// <summary>看板のまわりを巡っていて、頼まれれば看板へ跳びかかり、一撃で吹き飛ばす人。</summary>
public abstract class SignStriker : MonoBehaviour
{
    [SerializeField] internal KaratekaRig rig;
    [SerializeField] internal Vector3[] course;
    [SerializeField] internal TextMeshPro label;
    [SerializeField] internal ParticleSystem footSnow, hitAir;
    [SerializeField] internal Camera cam;

    Transform target;
    Vector3 targetLocal, targetPoint, from, landing;
    Action<Vector3> onImpact;
    float pop, shoutUntil;

    /// <summary>走路のどこにいるか、体の向き（度）。</summary>
    protected float t, yaw = 180;

    protected abstract StrikeMotion Motion { get; }
    /// <summary>構えて突き切ったとき、当たる所が足元から見てどこに来るか（モデルの座標）。</summary>
    protected abstract Vector3 HitOffset { get; }
    protected abstract string StrikeShout { get; }
    /// <summary>頭の上の文字の高さ (m)。</summary>
    protected abstract float LabelHeight { get; }

    /// <summary>吹き飛ばす勢い。</summary>
    public abstract Pitch Pitch { get; }
    public Vector3 Position => rig.transform.position;
    public bool CanStrike => Motion.Ready;

    /// <summary>雪玉が当たった。</summary>
    public abstract void OnSnowball();

    /// <summary>看板へ跳びかかる。当たった瞬間に、当たった場所を impact へ渡す。</summary>
    public void Strike(Transform sign, Vector3 point, Action<Vector3> impact)
    {
        if (!CanStrike) return;
        (target, targetPoint, targetLocal, onImpact) = (sign, point, sign.InverseTransformPoint(point), impact);
        from = rig.transform.position;
        Motion.Begin(Vector3.Distance(from, StandFor(point)));
        OnLeap();
    }

    protected virtual void OnLeap() { }
    protected virtual void OnImpact() { }
    protected virtual void OnLanded() { }
    /// <summary>走路の u の位置で、実際に足を置く場所。</summary>
    protected virtual Vector3 Foothold(float u) => Evaluate(u);
    /// <summary>空中での体の向き。0度で看板を向く。</summary>
    protected virtual float TurnInAir(float dt) => Mathf.LerpAngle(yaw, 0, 1 - Mathf.Exp(-40 * dt));

    Vector3 StandFor(Vector3 point) => point - Vector3.Scale(rig.transform.lossyScale, HitOffset);

    protected void Fly(float dt)
    {
        if (target != null && Motion.Phase is StrikePhase.Leap) targetPoint = target.TransformPoint(targetLocal);
        var stand = StandFor(targetPoint);
        if (Motion.Advance(dt)) Impact(stand);
        var k = Motion.Progress;
        var position = Motion.Phase switch
        {
            StrikePhase.Leap => Vector3.Lerp(from, stand, 1 - (1 - k) * (1 - k)),
            StrikePhase.Hold => stand,
            StrikePhase.Return => new Vector3(Mathf.Lerp(stand.x, landing.x, k), Mathf.Lerp(stand.y, landing.y, k * k), Mathf.Lerp(stand.z, landing.z, k)),
            _ => landing,
        };
        yaw = TurnInAir(dt);
        rig.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        if (Motion.Phase is not StrikePhase.None) return;
        KickSnow(landing, 16);
        OnLanded();
    }

    void Impact(Vector3 stand)
    {
        // 看板の手前で、いちばん近い走路に降りる
        var best = float.MaxValue;
        for (var u = 0f; u < course.Length; u += 0.05f)
        {
            var p = Evaluate(u);
            if (p.z > -0.7f || Mathf.Abs(p.x - stand.x) >= best) continue;
            (best, t) = (Mathf.Abs(p.x - stand.x), u);
        }
        landing = Foothold(t);
        OnImpact();
        Shout(StrikeShout, 0.6f);
        hitAir.transform.SetPositionAndRotation(targetPoint, Quaternion.identity);
        hitAir.Emit(40);
        onImpact?.Invoke(targetPoint);
    }

    protected void KickSnow(Vector3 position, int count)
    {
        footSnow.transform.position = position + Vector3.up * 0.05f;
        footSnow.Emit(count);
    }

    protected bool Shouting => Time.time < shoutUntil;

    protected void Shout(string text, float seconds)
    {
        label.text = text;
        shoutUntil = Time.time + seconds;
        pop = 2;
    }

    /// <summary>頭の上の文字を1回弾ませる。</summary>
    protected void Pop() => pop = 1;

    protected void UpdateLabel(float dt)
    {
        pop = Mathf.Lerp(pop, 0, 1 - Mathf.Exp(-10 * dt));
        label.transform.position = rig.transform.position + Vector3.up * LabelHeight;
        label.transform.rotation = cam.transform.rotation;
        label.transform.localScale = Vector3.one * (1 + pop * 0.22f);
    }

    internal int CourseLength => course.Length;

    /// <summary>走路の u の位置での進行方向（長さは u あたりの距離の 0.02 倍）。</summary>
    protected Vector3 Tangent(float u) => Evaluate(u + 0.01f) - Evaluate(u - 0.01f);

    /// <summary>走路に沿って進む。負なら戻る。</summary>
    protected void Advance(float meters, Vector3 tangent) =>
        t = Mathf.Repeat(t + meters * 0.02f / Mathf.Max(0.001f, tangent.magnitude), course.Length);

    /// <summary>閉じた Catmull-Rom 曲線。u=0..course.Length で1周。</summary>
    internal Vector3 Evaluate(float u)
    {
        var n = course.Length;
        u = Mathf.Repeat(u, n);
        var i = Mathf.FloorToInt(u) % n;
        var f = u - Mathf.Floor(u);
        Vector3 a = course[(i + n - 1) % n], b = course[i], c = course[(i + 1) % n], d = course[(i + 2) % n];
        return 0.5f * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * (f * f) + (3 * b - a - 3 * c + d) * (f * f * f));
    }
}
