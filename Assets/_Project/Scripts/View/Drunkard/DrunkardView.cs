using UnityEngine;
using VContainer;
using XmasNostr.View.Karateka;
using XmasNostr.ViewModel;

namespace XmasNostr.View.Drunkard;

/// <summary>日本酒の瓶を片手に、看板のまわりを千鳥足で歩く NI57721 さん。ときどき一口飲む。頼まれれば看板を瓶で殴り飛ばす。</summary>
public sealed class DrunkardView : SignStriker
{
    const string HandleName = "NI57721";

    [SerializeField] internal Transform bottle;
    /// <summary>唇の位置（基本姿勢のモデルの座標）。</summary>
    [SerializeField] internal Vector3 lips;

    readonly DrunkWalk walk = new();
    DrunkardPoser poser;
    Sfx sfx;
    float stride, swing, through, turnFrom;

    protected override StrikeMotion Motion { get; } = StrikeMotion.Bottle();
    protected override Vector3 HitOffset => poser.HitOffset;
    protected override string StrikeShout => "おりゃあ！";
    protected override float LabelHeight => 1.92f;
    public override Pitch Pitch => new(StrikeMotion.BottleKilometersPerHour);

    [Inject]
    public void Construct(Sfx soundEffects)
    {
        sfx = soundEffects;
        t = 2.4f; // 空手家と離れた所から始める
        poser = CreatePoser();
        label.font = Fonts.Main;
        label.text = HandleName;
    }

    internal DrunkardPoser CreatePoser() => new(rig, bottle, lips);

    public override void OnSnowball() => Shout("つめてっ！", 1.6f);

    protected override void OnLeap()
    {
        walk.StopDrinking();
        (turnFrom, through) = (yaw, 0);
    }

    protected override void OnImpact() => sfx.Clink();

    /// <summary>くるりと回って勢いを付けながら跳ぶ。</summary>
    protected override float TurnInAir(float dt) => Motion.Phase is StrikePhase.Leap ? Mathf.Lerp(turnFrom, Mathf.Floor(turnFrom / 360) * 360 + 360, Mathf.Sqrt(Motion.Progress)) : 0;

    protected override Vector3 Foothold(float u)
    {
        var tangent = Tangent(u);
        return Evaluate(u) + new Vector3(tangent.z, 0, -tangent.x).normalized * walk.Side;
    }

    void Update()
    {
        if (poser is null) return;
        var dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (Motion.Phase is StrikePhase.None)
        {
            Walk(dt);
            swing = Mathf.MoveTowards(swing, 0, dt * 4);
        }
        else
        {
            Fly(dt);
            swing = Mathf.MoveTowards(swing, 1, dt * 12);
            through = Motion.Phase is StrikePhase.Leap ? 0 : Mathf.Min(1, through + dt * 5); // 当たっても止まらず振り抜く
        }
        poser.Apply(new(stride, walk.Roll, walk.Drink, swing, Motion.Thrust + through));
        if (!Shouting && label.text != HandleName) label.text = HandleName;
        UpdateLabel(dt);
    }

    void Walk(float dt)
    {
        if (walk.Advance(dt)) Shout("ヒック…", 1.4f);
        var tangent = Tangent(t);
        var before = Mathf.FloorToInt(stride * 2);
        Advance(walk.Speed * dt, tangent);
        stride += walk.Speed * dt / (DrunkardPoser.StrideLength * rig.transform.lossyScale.x);
        var position = Foothold(t);
        if (Mathf.FloorToInt(stride * 2) != before) KickSnow(position, 3);

        // 傾いた方へ体が向く。飲むときは、カメラに見えるよう手前を向く
        var toCamera = cam.transform.position - position;
        var heading = Mathf.Atan2(tangent.x, tangent.z) * Mathf.Rad2Deg - walk.Roll * 1.6f;
        if (walk.Drink > 0 && position.z < 0) heading = Mathf.LerpAngle(heading, Mathf.Atan2(toCamera.x, toCamera.z) * Mathf.Rad2Deg + 25, walk.Drink);
        yaw = Mathf.LerpAngle(yaw, heading, 1 - Mathf.Exp(-6 * dt));
        rig.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
    }
}
