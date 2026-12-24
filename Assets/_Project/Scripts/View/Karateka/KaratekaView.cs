using Cysharp.Text;
using R3;
using UnityEngine;
using VContainer;
using XmasNostr.ViewModel;
using Random = UnityEngine.Random;

namespace XmasNostr.View.Karateka;

/// <summary>看板のまわりを駆けずり回り、ときどき足を止めて正拳突きを連打する。走っている間も突き続ける。頼まれれば看板へ跳びかかって突く。</summary>
public sealed class KaratekaView : SignStriker
{
    KaratekaViewModel vm;
    KaratekaPoser poser;
    Sfx sfx;
    readonly PunchClock clock = new();
    float run, stride, speed;
    float distanceLeft = 5;
    int punchesLeft;

    protected override StrikeMotion Motion { get; } = new();
    // 突き切った拳は、胸より 0.13 上、0.72 前にある（モデルの寸法）
    protected override Vector3 HitOffset => rig.Rest(BoneId.Spine03) + new Vector3(0, 0.05f, 0.8f);
    protected override string StrikeShout => "せいっ！";
    protected override float LabelHeight => 2.12f;
    public override Pitch Pitch => new(StrikeMotion.KilometersPerHour);

    [Inject]
    public void Construct(KaratekaViewModel viewModel, Sfx soundEffects)
    {
        vm = viewModel;
        sfx = soundEffects;
        t = 0.6f;
        poser = new KaratekaPoser(rig);
        label.font = Fonts.Main;
        vm.PunchCount.Subscribe(ShowCount).AddTo(this);
    }

    void ShowCount(long count)
    {
        if (Shouting) return;
        label.SetTextFormat("{0:N0}本", count);
        Pop();
    }

    public override void OnSnowball() => Shout("効かぬ！", 1.6f);
    protected override void OnImpact() => vm.RegisterPunch();
    protected override void OnLanded() => speed = 0;

    void Update()
    {
        if (vm is null) return;
        var dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (Motion.Phase is StrikePhase.None)
        {
            Move(dt);
            Punch(dt);
            poser.Apply(run, stride, speed, clock.Phase);
        }
        else
        {
            Fly(dt);
            poser.Apply(1, 0.18f, 4, Motion.PunchPhase); // 脚を前後に開いた跳び突き
        }
        UpdateLabel(dt);
    }

    void Move(float dt)
    {
        var target = vm.RunSpeed.CurrentValue;
        var running = target > 0.15f && punchesLeft <= 0;
        speed = Mathf.MoveTowards(speed, running ? target : 0, dt * 14);
        run = Mathf.MoveTowards(run, running ? 1 : 0, dt * 4.5f);

        var position = Evaluate(t);
        var tangent = Tangent(t);
        if (speed > 0.01f)
        {
            Advance(speed * dt, tangent);
            var before = Mathf.FloorToInt(stride * 2);
            stride += speed * dt / Mathf.Lerp(1.5f, 2.5f, speed / 9);
            if (Mathf.FloorToInt(stride * 2) != before) KickSnow(position, 5);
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

    internal static bool CanStopAt(Vector3 p) => p.z < -0.7f && p.x is > -4.6f and < 2.9f;

    void Punch(float dt)
    {
        var impacts = clock.Advance(vm.PunchesPerSecond.CurrentValue, dt);
        if (impacts == 0) return;
        punchesLeft -= impacts;
        for (var i = 0; i < impacts; i++) vm.RegisterPunch();
        sfx.Punch();
        var hand = rig.Bone(clock.LastHandIsRight ? BoneId.Middle01R : BoneId.Middle01L);
        hitAir.transform.SetPositionAndRotation(hand.position + rig.transform.forward * 0.1f, rig.transform.rotation);
        hitAir.Emit(5);
    }
}
