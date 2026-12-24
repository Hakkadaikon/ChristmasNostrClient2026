using System;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using VContainer;
using XmasNostr.Model.Nostr;
using XmasNostr.View.Benchmarks;
using XmasNostr.View.Drunkard;
using XmasNostr.View.Karateka;
using XmasNostr.ViewModel;

namespace XmasNostr.View;

/// <summary>
/// 起動引数 -capture フォルダ を付けたときだけ動く自己診断。
/// 実リレーに接続し、各機能を動かしてスクリーンショットと result.txt を残して終了する。設定も別フォルダに分ける。
/// </summary>
public sealed class CaptureDriver : MonoBehaviour
{
    /// <summary>診断しないときは null。</summary>
    public static string OutputDirectory { get; } =
        BenchmarkDriver.Argument("-capture") is { } folder ? Directory.CreateDirectory(folder).FullName : null;

    StreamWriter report;
    int errors, failed;

    [Inject]
    public void Construct(TimelineViewModel timeline, TimelineView timelineView, SnowballThrower thrower, KaratekaViewModel karateka,
        KaratekaView karatekaView, DrunkardView drunkard, SettingsViewModel settings, RelayStatusViewModel relays, SnowmanGuideViewModel guide, AttackViewModel attack)
    {
        if (OutputDirectory is null) return;
        report = new StreamWriter(Path.Combine(OutputDirectory, "result.txt")) { AutoFlush = true };
        Application.logMessageReceivedThreaded += (message, stack, type) =>
        {
            if (type is not (LogType.Exception or LogType.Error or LogType.Assert)) return;
            lock (report)
            {
                errors++;
                report.WriteLine($"LOG {type}: {message}\n{stack}");
            }
        };
        // 診断中にマウスが触れても結果が変わらないよう、操作を受け付けない
        thrower.enabled = false;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus; // 窓が後ろに回っても仮想の入力を届ける
        foreach (var events in FindObjectsByType<EventSystem>(FindObjectsInactive.Exclude)) events.enabled = false;
        RunAsync(timeline, timelineView, thrower, karateka, karatekaView, drunkard, settings, relays, guide, attack, destroyCancellationToken).Forget();
    }

    void Check(string title, bool ok, string detail = "")
    {
        if (!ok) failed++;
        report.WriteLine($"{(ok ? "OK  " : "FAIL")} {title} {detail}");
    }

    static async UniTask<bool> WaitAsync(Func<bool> condition, float seconds, CancellationToken ct)
    {
        for (var end = Time.realtimeSinceStartup + seconds; Time.realtimeSinceStartup < end;)
        {
            if (condition()) return true;
            await UniTask.Yield(ct);
        }
        return condition();
    }

    static async UniTask ShotAsync(string shot, CancellationToken ct)
    {
        ScreenCapture.CaptureScreenshot(Path.Combine(OutputDirectory, shot + ".png"));
        await UniTask.DelayFrame(3, cancellationToken: ct);
    }

    /// <summary>仮想のマウスで、左右の長押しとホイールクリックを確かめる。</summary>
    async UniTask CheckMouseAsync(TimelineViewModel timeline, TimelineView view, SnowballThrower thrower, KaratekaViewModel karateka,
        KaratekaView karatekaView, DrunkardView drunkard, AttackViewModel attack, CancellationToken ct)
    {
        var (mouse, keyboard) = (InputSystem.AddDevice<Mouse>(), InputSystem.AddDevice<Keyboard>());
        async UniTask HoldAsync(MouseButton? button, float seconds, params Key[] keys)
        {
            var target = view.VisibleCards.OrderByDescending(x => x.Top).Skip(1).First();
            var state = new MouseState { position = thrower.cam.WorldToScreenPoint(target.transform.position) };
            if (button is { } b) state = state.WithButton(b);
            for (var end = Time.time + seconds; Time.time < end;)
            {
                InputSystem.QueueStateEvent(mouse, state);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
                await UniTask.Yield(ct);
                thrower.Operate(mouse, true);
            }
        }
        try
        {
            await HoldAsync(null, 0.2f);
            var opened = view.VisibleCards.Count(x => x.Post.IsExpanded.CurrentValue);
            await HoldAsync(MouseButton.Middle, 0.2f);
            Check("ホイールクリックで看板を開く", view.VisibleCards.Count(x => x.Post.IsExpanded.CurrentValue) == opened + 1);
            foreach (var (button, name) in ((MouseButton, string)[])[(MouseButton.Left, "左"), (MouseButton.Right, "右")])
            {
                await HoldAsync(null, 0.6f);
                var before = timeline.BlownCount.CurrentValue;
                await HoldAsync(button, 1.5f);
                var held = timeline.BlownCount.CurrentValue;
                if (button == MouseButton.Right) await ShotAsync("10-rapid", ct);
                await HoldAsync(null, 0.8f);
                var released = timeline.BlownCount.CurrentValue;
                await HoldAsync(null, 0.8f);
                Check($"{name}の長押しで連投", held - before >= 3 && timeline.BlownCount.CurrentValue == released, $"1.5秒で {held - before}件");
            }

            await HoldAsync(null, 0.1f, Key.Space);
            Check("スペースキーで空手家に切り替わる", attack.Mode.CurrentValue is AttackMode.Karate);
            await HoldAsync(null, 0.4f);
            var target = view.VisibleCards.OrderByDescending(x => x.Top).Skip(1).First();
            var punches = karateka.PunchCount.CurrentValue;
            await HoldAsync(MouseButton.Left, 0.03f);
            for (var end = Time.time + 2; !target.IsFlying && Time.time < end;) await HoldAsync(null, 0.001f);
            Check("空手家が看板まで跳んで突く", target.IsFlying && karatekaView.Position.y > 0.8f, $"高さ {karatekaView.Position.y:F1}m、奥へ {target.rigid.linearVelocity.z:F1} m/秒");
            await ShotAsync("11-punch", ct);
            await HoldAsync(null, 0.07f);
            await ShotAsync("12-punch-after", ct);
            Check("突きの本数に入る", karateka.PunchCount.CurrentValue > punches);
            await HoldAsync(null, 1.2f);
            Check("突いた看板が奥へ飛び去る", target.transform.position.z > 15, $"看板の奥 {target.transform.position.z:F1}m");
            Check("地面に戻る", karatekaView.Position.y < 0.05f && karatekaView.CanStrike);
            var blown = timeline.BlownCount.CurrentValue;
            await HoldAsync(MouseButton.Left, 1.5f);
            var strikes = timeline.BlownCount.CurrentValue - blown;
            Check("長押しで突き続ける", strikes >= 3, $"1.5秒で {strikes}件");
            await HoldAsync(null, 0.3f);
            await ShotAsync("13-punch-rapid", ct);
            await HoldAsync(null, 0.1f, Key.Space);
            Check("もう一度スペースキーで酔っぱらいに切り替わる", attack.Mode.CurrentValue is AttackMode.Bottle);
            timeline.RestoreCommand.Execute(Unit.Default);
            await HoldAsync(null, 0.6f);
            target = view.VisibleCards.OrderByDescending(x => x.Top).Skip(1).First();
            punches = karateka.PunchCount.CurrentValue;
            await HoldAsync(MouseButton.Left, 0.03f);
            await HoldAsync(null, 0.12f);
            await ShotAsync("14-bottle-leap", ct);
            for (var end = Time.time + 2; !target.IsFlying && Time.time < end;) await HoldAsync(null, 0.001f);
            Check("酔っぱらいが看板まで跳んで瓶で殴る", target.IsFlying && drunkard.Position.y > 0.8f, $"高さ {drunkard.Position.y:F1}m、奥へ {target.rigid.linearVelocity.z:F1} m/秒");
            await ShotAsync("15-bottle", ct);
            await HoldAsync(null, 0.12f);
            await ShotAsync("16-bottle-after", ct);
            await HoldAsync(null, 1.2f);
            Check("殴った看板が奥へ飛び去る", target.transform.position.z > 8, $"看板の奥 {target.transform.position.z:F1}m");
            Check("酔っぱらいが地面に戻る", drunkard.Position.y < 0.05f && drunkard.CanStrike);
            blown = timeline.BlownCount.CurrentValue;
            await HoldAsync(MouseButton.Left, 1.5f);
            strikes = timeline.BlownCount.CurrentValue - blown;
            Check("長押しで殴り続ける", strikes >= 2, $"1.5秒で {strikes}件");
            await HoldAsync(null, 0.1f, Key.Space);
            Check("スペースキーで雪玉に戻る", attack.Mode.CurrentValue is AttackMode.Snowball);
            await HoldAsync(null, 0.8f);
        }
        finally
        {
            InputSystem.RemoveDevice(mouse);
            InputSystem.RemoveDevice(keyboard);
        }
    }

    async UniTaskVoid RunAsync(TimelineViewModel timeline, TimelineView view, SnowballThrower thrower, KaratekaViewModel karateka,
        KaratekaView karatekaView, DrunkardView drunkard, SettingsViewModel settings, RelayStatusViewModel relays, SnowmanGuideViewModel guide, AttackViewModel attack, CancellationToken ct)
    {
        try
        {
            var version = FindAnyObjectByType<HudView>().versionLabel.text;
            Check("バージョンを表示", version == $"v{Application.version}", version);
            Check("両リレーに接続", await WaitAsync(() => relays.Relays.All(x => x.State.CurrentValue == RelayState.Connected), 15, ct),
                string.Join(" / ", relays.Relays.Select(x => $"{x.Name}={x.State.CurrentValue}")));
            Check("投稿を受信", await WaitAsync(() => timeline.Posts.Count >= 30, 10, ct), $"{timeline.Posts.Count}件");
            foreach (var name in (string[])["yabu.me", "wirednet"])
                Check($"{name} から受信", await WaitAsync(() => timeline.Posts.Any(x => x.Relays.CurrentValue.Contains(name)), 10, ct));
            int Named() => timeline.Posts.Count(x => !x.AuthorName.CurrentValue.StartsWith("npub1"));
            Check("名前を取得", await WaitAsync(() => Named() >= timeline.Posts.Count * 0.6f, 10, ct), $"{Named()}/{timeline.Posts.Count}件");
            Check("アイコンを表示", await WaitAsync(() => view.VisibleCards.Any(x => x.HasAvatar), 10, ct));
            await UniTask.Delay(2500, cancellationToken: ct);
            report.WriteLine($"INFO 見えている看板のうちアイコンあり {view.VisibleCards.Count(x => x.HasAvatar)}/{view.VisibleCards.Count()}");
            await ShotAsync("1-timeline", ct);

            // 突きの速さ
            settings.PunchesPerSecond.Value = 4;
            var start = karateka.PunchCount.CurrentValue;
            var (from, drunkFrom) = (karatekaView.Position, drunkard.Position);
            var time = Time.time;
            await UniTask.Delay(3000, cancellationToken: ct);
            var rate = (karateka.PunchCount.CurrentValue - start) / (Time.time - time);
            Check("突きの速さ 4本/秒 が反映", Mathf.Abs(rate - 4) < 0.6f, $"実測 {rate:F2}本/秒");
            Check("空手家が移動", (karatekaView.Position - from).magnitude > 0.5f);
            Check("酔っぱらいが歩く", (drunkard.Position - drunkFrom).magnitude > 0.3f && drunkard.Position.y < 0.05f, $"3秒で {(drunkard.Position - drunkFrom).magnitude:F1}m");
            await ShotAsync("2-karateka", ct);

            // 雪玉
            var card = view.VisibleCards.OrderByDescending(x => x.Top).Skip(1).First();
            var (id, count) = (card.Post.Id, timeline.Posts.Count);
            thrower.Throw(card.transform.position + new Vector3(1.2f, 0.1f, -0.1f), card, card.transform, new Pitch(settings.SnowballSpeed.Value));
            await UniTask.Delay(250, cancellationToken: ct);
            await ShotAsync("3-throw", ct);
            Check("雪玉が命中して投稿が消える", await WaitAsync(() => timeline.Posts.All(x => x.Id != id), 2, ct));
            await UniTask.Delay(260, cancellationToken: ct);
            await ShotAsync("4-blown", ct);
            Check("雪だるまが命中を解説", guide.Speech.CurrentValue.Contains("命中"));
            timeline.RestoreCommand.Execute(Unit.Default);
            Check("投稿を戻せる", timeline.Posts.Any(x => x.Id == id) && timeline.Posts.Count >= count);

            // 速さで飛び方が変わる
            var forward = 0f;
            foreach (var (speed, name) in ((float, string)[])[(settings.SnowballSpeed.Min, "7-slow"), (settings.SnowballSpeed.Max, "8-fast"), (Pitch.SuperFast, "9-super")])
            {
                var target = view.VisibleCards.OrderByDescending(x => x.Top).Skip(1).First();
                thrower.Throw(target.transform.position + new Vector3(1.2f, 0.1f, -0.1f), target, target.transform, new Pitch(speed));
                await WaitAsync(() => target.IsFlying, 3, ct);
                var launched = target.rigid.linearVelocity.z;
                Check($"時速{speed:F0}kmで飛ぶ", target.IsFlying && launched > forward, $"奥へ {launched:F1} m/秒");
                forward = launched;
                await UniTask.Delay(200, cancellationToken: ct);
                await ShotAsync(name, ct);
                await UniTask.Delay(600, cancellationToken: ct);
                Check("　手前へ跳ね返らない", target.transform.position.z > 0.8f, $"看板の奥 {target.transform.position.z:F1}m");
            }
            await CheckMouseAsync(timeline, view, thrower, karateka, karatekaView, drunkard, attack, ct);
            timeline.RestoreCommand.Execute(Unit.Default);

            // 過去へ
            view.ScrollBy(400);
            var before = timeline.Posts.Count;
            Check("下端で過去の投稿を取得", await WaitAsync(() => timeline.Posts.Count >= before + 10, 8, ct), $"{before} → {timeline.Posts.Count}件");
            var expand = view.VisibleCards.OrderByDescending(x => x.Post.DisplayBody.Length).First();
            view.ToggleExpanded(expand);
            settings.IsOpen.Value = true;
            await UniTask.Delay(700, cancellationToken: ct);
            await ShotAsync("5-older-settings", ct);
            settings.IsOpen.Value = false;
            view.ScrollToTop();

            var frames = Time.frameCount;
            time = Time.realtimeSinceStartup;
            await UniTask.Delay(2000, DelayType.Realtime, cancellationToken: ct);
            report.WriteLine($"INFO fps={(Time.frameCount - frames) / (Time.realtimeSinceStartup - time):F0} gpu={SystemInfo.graphicsDeviceName}");
            var snowman = FindAnyObjectByType<SnowmanView>();
            Check("雪だるまが自動で次の解説へ進む", await WaitAsync(() => !snowman.speech.text.Contains("命中"), 8, ct));
            var spoken = snowman.speech.maxVisibleCharacters;
            Check("雪だるまの文字送りが進む", await WaitAsync(() => snowman.speech.maxVisibleCharacters > spoken + 5, 3, ct));
            guide.NextCommand.Execute(Unit.Default);
            await UniTask.Delay(1500, cancellationToken: ct);
            await ShotAsync("6-final", ct);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            failed++;
            report.WriteLine($"FAIL {e}");
        }
        Check("エラーログなし", errors == 0, $"{errors}件");
        report.WriteLine(failed == 0 ? "PASSED" : $"FAILED {failed}");
        Application.Quit(failed == 0 ? 0 : 1);
    }
}