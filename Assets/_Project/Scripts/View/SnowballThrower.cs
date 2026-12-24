using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using VContainer;
using XmasNostr.View.Drunkard;
using XmasNostr.View.Karateka;
using XmasNostr.ViewModel;

namespace XmasNostr.View;

/// <summary>マウス操作。左で雪玉、右で超豪速球（どちらも長押しで連投）、ホイールクリックか E キーで看板の開閉、ホイールでスクロール。
/// スペースキーで空手家や酔っぱらいに切り替えると、クリックした看板をその人が殴り飛ばす。</summary>
public sealed class SnowballThrower : MonoBehaviour
{
    [SerializeField] internal Camera cam;
    [SerializeField] internal Transform snowballPrefab;
    [SerializeField] internal ParticleSystem burst;

    readonly RaycastHit[] hits = new RaycastHit[16];
    readonly RepeatTrigger normalBall = new(0.2f), superBall = new(0.14f);
    readonly ReadyTrigger blow = new();
    TimelineView timeline;
    KaratekaView karateka;
    DrunkardView drunkard;
    AttackViewModel attack;
    SnowmanGuideViewModel guide;
    SettingsViewModel settings;
    Sfx sfx;

    [Inject]
    public void Construct(TimelineView timelineView, SnowmanGuideViewModel guideViewModel, SettingsViewModel settingsViewModel,
        KaratekaView karatekaView, DrunkardView drunkardView, AttackViewModel attackViewModel, Sfx soundEffects)
    {
        timeline = timelineView;
        guide = guideViewModel;
        settings = settingsViewModel;
        karateka = karatekaView;
        drunkard = drunkardView;
        attack = attackViewModel;
        sfx = soundEffects;
    }

    void Update()
    {
        if (timeline != null && Mouse.current is { } mouse) Operate(mouse, Application.isFocused);
    }

    internal void Operate(Mouse mouse, bool focused)
    {
        var keyboard = Keyboard.current;
        if (focused && keyboard is not null && keyboard.spaceKey.wasPressedThisFrame) attack.ToggleCommand.Execute(R3.Unit.Default);
        var position = mouse.position.ReadValue();
        var overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        var inside = position.x >= 0 && position.y >= 0 && position.x < Screen.width && position.y < Screen.height;
        var aiming = focused && inside && !overUi;
        var (left, right) = (mouse.leftButton, mouse.rightButton);
        var (leftPressed, rightPressed) = (aiming && left.wasPressedThisFrame, aiming && right.wasPressedThisFrame);
        // 使わない方の引き金には「離した」と伝え、切り替えたときに押しっぱなしの分が続かないようにする
        SignStriker striker = attack.Mode.CurrentValue switch
        {
            AttackMode.Karate => karateka,
            AttackMode.Bottle => drunkard,
            _ => null,
        };
        var (ball, fist) = striker == null ? (focused, false) : (false, focused);
        var throwNormal = normalBall.Update(ball && leftPressed, ball && left.isPressed, Time.deltaTime);
        var throwSuper = superBall.Update(ball && rightPressed, ball && right.isPressed, Time.deltaTime);
        var strike = blow.Update(fist && (leftPressed || rightPressed), fist && (left.isPressed || right.isPressed), striker != null && striker.CanStrike);
        if (!aiming)
        {
            timeline.SetHover(null);
            return;
        }

        var wheel = mouse.scroll.ReadValue().y;
        if (wheel != 0) timeline.ScrollBy(-Mathf.Clamp(Mathf.Abs(wheel) >= 20 ? wheel / 120 : wheel, -4, 4) * 0.95f);

        var found = Pick(cam.ScreenPointToRay(position), out var hit, out var card);
        timeline.SetHover(card);
        var toggle = mouse.middleButton.wasPressedThisFrame || keyboard is not null && keyboard.eKey.wasPressedThisFrame;
        if (toggle && card != null) timeline.ToggleExpanded(card);
        if (!found) return;
        if (throwSuper) Throw(hit.point, card, hit.transform, new Pitch(Pitch.SuperFast));
        if (strike && card != null) Strike(striker, card, hit.point);
        if (card == null && hit.collider.GetComponentInParent<SnowmanView>() is { } snowman)
        {
            if (!leftPressed) return; // 長押しのまま通りかかっただけ
            snowman.Poke();
            guide.NextCommand.Execute(R3.Unit.Default);
        }
        else if (throwNormal) Throw(hit.point, card, hit.transform, new Pitch(settings.SnowballSpeed.Value));
    }

    /// <summary>手前を空手家たちが横切っていても、看板を優先して狙えるようにする。</summary>
    bool Pick(Ray ray, out RaycastHit best, out PostCard card)
    {
        best = default;
        card = null;
        var count = Physics.RaycastNonAlloc(ray, hits, 80);
        var nearest = float.MaxValue;
        for (var i = 0; i < count; i++)
        {
            var c = hits[i].collider.GetComponentInParent<PostCard>();
            if (c != null && c.IsFlying) continue;
            switch (c != null, card != null)
            {
                case (true, false): nearest = float.MaxValue; break; // 初めての看板。手前にあった他のものは忘れる
                case (false, true): continue;
            }
            if (hits[i].distance >= nearest) continue;
            nearest = hits[i].distance;
            best = hits[i];
            card = c;
        }
        return nearest < float.MaxValue;
    }

    void Strike(SignStriker striker, PostCard card, Vector3 point)
    {
        var post = card.Post;
        striker.Strike(card.transform, point, at =>
        {
            var knockback = striker.Pitch.Knockback;
            Burst(at, knockback);
            if (card.Post == post) timeline.BlowAway(card, knockback, 0, at);
        });
    }

    void Burst(Vector3 point, Knockback knockback)
    {
        burst.transform.position = point + Vector3.back * 0.12f;
        burst.Emit(70 + (int)(knockback.Shock * 180));
        sfx.Hit(knockback.Shock);
    }

    public void Throw(Vector3 point, PostCard card, Transform hitTransform, Pitch pitch) =>
        ThrowAsync(point, card, hitTransform, pitch, destroyCancellationToken).Forget();

    async UniTaskVoid ThrowAsync(Vector3 point, PostCard card, Transform hitTransform, Pitch pitch, CancellationToken ct)
    {
        var t = cam.transform;
        var start = t.position + t.right * 0.9f - t.up * 0.9f + t.forward * 1.2f;
        var ball = Instantiate(snowballPrefab, start, Random.rotation);
        var post = card != null ? card.Post : null;
        // 飛んでいる間に看板や空手家が動いても当たるよう、当たった場所を相手の座標で覚えておく
        var local = hitTransform != null ? hitTransform.InverseTransformPoint(point) : point;
        var distance = Vector3.Distance(start, point);
        var (flightTime, arc) = (pitch.FlightTime(distance), pitch.ArcHeight(distance));
        var knockback = pitch.Knockback;
        sfx.Toss();

        for (var time = 0f; time < flightTime;)
        {
            await UniTask.Yield(PlayerLoopTiming.Update, ct);
            time += Time.deltaTime;
            var k = Mathf.Clamp01(time / flightTime);
            var stillThere = hitTransform != null && (card == null || card.Post == post && !card.IsFlying);
            if (stillThere) point = hitTransform.TransformPoint(local);
            ball.position = Vector3.Lerp(start, point, k) + Vector3.up * (4 * k * (1 - k) * arc);
            ball.Rotate(620 * Time.deltaTime, 180 * Time.deltaTime, 0, Space.World);
        }

        Burst(point, knockback);
        Destroy(ball.gameObject, 0.6f);
        ball.GetComponent<Renderer>().enabled = false; // 尾を引く雪だけ少し残す
        if (card != null)
        {
            // 連投で先の球が看板を飛ばしていたら、いまそこにある看板に当たる
            var eye = cam.transform.position;
            var gone = card.Post != post || card.IsFlying || !card.gameObject.activeSelf;
            if (gone) Pick(new Ray(eye, point - eye), out _, out card);
            if (card != null) timeline.BlowAway(card, knockback, (point.x - start.x) / flightTime, point);
        }
        else if (hitTransform != null && hitTransform.GetComponentInParent<SignStriker>() is { } striker) striker.OnSnowball();
    }
}