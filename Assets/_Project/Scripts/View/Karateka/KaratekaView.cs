using System;
using Cysharp.Text;
using R3;
using TMPro;
using UnityEngine;
using VContainer;
using XmasNostr.ViewModel;
using Random = UnityEngine.Random;

namespace XmasNostr.View.Karateka;

/// <summary>看板のまわりを駆けずり回り、ときどき足を止めて正拳突きを連打する。走っている間も突き続ける。頼まれれば看板へ跳びかかって突く。</summary>
public sealed class KaratekaView : MonoBehaviour
{
    [SerializeField] internal KaratekaRig rig;
    [SerializeField] internal Vector3[] course;
    [SerializeField] internal TextMeshPro counter;
    [SerializeField] internal ParticleSystem footSnow, fistAir;
    [SerializeField] internal Camera cam;

    KaratekaViewModel vm;
    KaratekaPoser poser;
    Sfx sfx;
    readonly PunchClock clock = new();
    readonly StrikeMotion strike = new();
    Transform target;
    Vector3 targetLocal, targetPoint, from, landing;
    Action<Vector3> onImpact;
    float t = 0.6f, yaw = 180, run, stride, speed, pop, shoutUntil;
    float distanceLeft = 5;
    int punchesLeft;

    public Vector3 Position => rig.transform.position;
    public bool CanStrike => strike.Ready;

    /// <summary>看板へ跳びかかって突く。拳が当たった瞬間に、当たった場所を onImpact へ渡す。</summary>
    public void Strike(Transform sign, Vector3 point, Action<Vector3> impact)
    {
        if (!strike.Ready) return;
        (target, targetPoint, targetLocal, onImpact) = (sign, point, sign.InverseTransformPoint(point), impact);
        from = rig.transform.position;
        strike.Begin(Vector3.Distance(from, StandFor(point)));
    }

    /// <summary>拳がちょうど届く足元の位置。</summary>
    Vector3 StandFor(Vector3 point)
    {
        // 突き切った拳は、胸より 0.13 上、0.72 前にある（モデルの寸法）
        var fist = rig.Rest(BoneId.Spine03) + new Vector3(0, 0.05f, 0.8f);
        return point - Vector3.Scale(rig.transform.lossyScale, fist);
    }

    [Inject]
    public void Construct(KaratekaViewModel viewModel, Sfx soundEffects)
    {
        vm = viewModel;
        sfx = soundEffects;
        poser = new KaratekaPoser(rig);
        counter.font = Fonts.Main;
        vm.PunchCount.Subscribe(ShowCount).AddTo(this);
    }

    void ShowCount(long count)
    {
        if (Time.time < shoutUntil) return;
        counter.SetTextFormat("{0:N0}本", count);
        pop = 1;
    }

    public void OnSnowball() => Shout("効かぬ！", 1.6f);

    void Shout(string text, float seconds)
    {
        counter.text = text;
        shoutUntil = Time.time + seconds;
        pop = 2;
    }

    void Update()
    {
        if (vm is null) return;
        var dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (strike.Phase is StrikePhase.None)
        {
            Move(dt);
            Punch(dt);
            poser.Apply(run, stride, speed, clock.Phase);
        }
        else
        {
            Fly(dt);
            poser.Apply(1, 0.18f, 4, strike.PunchPhase); // 脚を前後に開いた跳び突き
        }

        pop = Mathf.Lerp(pop, 0, 1 - Mathf.Exp(-10 * dt));
        counter.transform.position = rig.transform.position + Vector3.up * 2.12f;
        counter.transform.rotation = cam.transform.rotation;
        counter.transform.localScale = Vector3.one * (1 + pop * 0.22f);
    }

    void Fly(float dt)
    {
        if (target != null && strike.Phase is StrikePhase.Leap) targetPoint = target.TransformPoint(targetLocal);
        var stand = StandFor(targetPoint);
        if (strike.Advance(dt)) Impact(stand);
        var k = strike.Progress;
        var position = strike.Phase switch
        {
            StrikePhase.Leap => Vector3.Lerp(from, stand, 1 - (1 - k) * (1 - k)),
            StrikePhase.Hold => stand,
            StrikePhase.Return => new Vector3(Mathf.Lerp(stand.x, landing.x, k), Mathf.Lerp(stand.y, landing.y, k * k), Mathf.Lerp(stand.z, landing.z, k)),
            _ => landing,
        };
        yaw = Mathf.LerpAngle(yaw, 0, 1 - Mathf.Exp(-40 * dt)); // 看板の方を向く
        rig.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        if (strike.Phase is not StrikePhase.None) return;
        speed = 0;
        footSnow.transform.position = landing + Vector3.up * 0.05f;
        footSnow.Emit(16);
    }

    void Impact(Vector3 stand)
    {
        // 看板の手前で、いちばん近い走路に降りる
        var best = float.MaxValue;
        for (var u = 0f; u < course.Length; u += 0.05f)
        {
            var p = Evaluate(u);
            if (p.z > -0.7f || Mathf.Abs(p.x - stand.x) >= best) continue;
            (best, t, landing) = (Mathf.Abs(p.x - stand.x), u, p);
        }
        vm.RegisterPunch();
        Shout("せいっ！", 0.6f);
        fistAir.transform.SetPositionAndRotation(targetPoint, Quaternion.identity);
        fistAir.Emit(40);
        onImpact?.Invoke(targetPoint);
    }

    void Move(float dt)
    {
        var target = vm.RunSpeed.CurrentValue;
        var running = target > 0.15f && punchesLeft <= 0;
        speed = Mathf.MoveTowards(speed, running ? target : 0, dt * 14);
        run = Mathf.MoveTowards(run, running ? 1 : 0, dt * 4.5f);

        var position = Evaluate(t);
        var tangent = Evaluate(t + 0.01f) - Evaluate(t - 0.01f);
        if (speed > 0.01f)
        {
            t = Mathf.Repeat(t + speed * dt * 0.02f / Mathf.Max(0.001f, tangent.magnitude), course.Length);
            var before = Mathf.FloorToInt(stride * 2);
            stride += speed * dt / Mathf.Lerp(1.5f, 2.5f, speed / 9);
            if (Mathf.FloorToInt(stride * 2) != before)
            {
                footSnow.transform.position = position + Vector3.up * 0.05f;
                footSnow.Emit(5);
            }
            distanceLeft -= speed * dt;
            // 止まって突くのは、カメラから見える手前側だけ
            if (distanceLeft <= 0 && CanStopAt(position))
            {
                punchesLeft = Random.Range(4, 9);
                distanceLeft = Random.Range(7f, 18f);
            }
        }
        // 走るときは進行方向、突くときはカメラの方を向く
        var toCamera = cam.transform.position - position;
        var heading = running ? tangent : new Vector3(toCamera.x, 0, toCamera.z);
        yaw = Mathf.LerpAngle(yaw, Mathf.Atan2(heading.x, heading.z) * Mathf.Rad2Deg, 1 - Mathf.Exp(-9 * dt));
        rig.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
    }

    internal int CourseLength => course.Length;

    internal static bool CanStopAt(Vector3 p) => p.z < -0.7f && p.x is > -4.6f and < 2.9f;

    void Punch(float dt)
    {
        var impacts = clock.Advance(vm.PunchesPerSecond.CurrentValue, dt);
        if (impacts == 0) return;
        punchesLeft -= impacts;
        for (var i = 0; i < impacts; i++) vm.RegisterPunch();
        sfx.Punch();
        var hand = rig.Bone(clock.LastHandIsRight ? BoneId.Middle01R : BoneId.Middle01L);
        fistAir.transform.SetPositionAndRotation(hand.position + rig.transform.forward * 0.1f, rig.transform.rotation);
        fistAir.Emit(5);
    }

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