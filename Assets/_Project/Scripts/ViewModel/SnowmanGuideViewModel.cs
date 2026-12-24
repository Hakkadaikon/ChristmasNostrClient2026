using System;
using MessagePipe;
using R3;

namespace XmasNostr.ViewModel;

/// <summary>機能を解説する雪だるま。普段は順番に解説し、出来事があれば割り込んでしゃべる。</summary>
public sealed class SnowmanGuideViewModel : IDisposable
{
    public static readonly string[] Tips =
    [
        "メリークリスマス！ぼくは案内役の雪だるま。ここは Nostr の投稿が看板になって並ぶ広場だよ。ぼくをクリックすると次の解説に進むよ。",
        "気になる看板を左クリックすると、雪玉を投げて投稿を吹き飛ばせるよ！押しっぱなしで連投もできるんだ。",
        "右クリックは時速360kmの超豪速球！看板がはるか彼方まで飛んで、まわりの看板まで揺れるよ。",
        "スペースキーを押すと、雪玉の代わりに空手家が出番！看板をクリックすると、時速400kmの正拳突きで吹き飛ばしてくれるよ。",
        "スペースキーをもう一度押すと、酔っぱらいの NI57721 さんの番！看板をクリックすると、日本酒の瓶で殴り飛ばしてくれるよ。さらに押せば雪玉に戻るよ。",
        "吹き飛ばした投稿は「投稿を戻す」ボタンで元どおり。リレーから消えるわけじゃないから安心してね。",
        "マウスホイールで過去の投稿へ。いちばん下まで行くと、もっと古い投稿を取り寄せるよ。",
        "長い投稿は、看板の上でホイールをクリックするか E キーで広げられるよ。閲覧注意の投稿も、開くまで中身は隠してあるんだ。",
        "走り回っている空手家は、正拳突きを1本ずつ数えているよ。本数は右上に出ていて、次に起動しても続きから！",
        "千鳥足で看板のまわりを歩いているのは NI57721 さん。ときどき立ち止まって一杯やっているよ。",
        "突きの速さと走る速さは「設定」のスライダーで変えられるよ。最速は1秒に12本！",
        "左クリックの雪玉の速さも「設定」で変えられるよ。遅い球だと看板はぽとり、速い球ほど遠くへ飛んでいくんだ。",
        "雪の量や効果音の大きさも「設定」で調整できるよ。",
        "つながっているのは yabu.me と wirednet の2つのリレー。緑のランプなら接続中だよ。",
        "ここは閲覧専用。投稿の送信も秘密鍵の入力もないから、気楽に眺めていってね。",
    ];

    readonly CompositeDisposable disposables = new();
    readonly SerialDisposable timer = new();
    readonly TimeProvider clock;
    readonly ReactiveProperty<string> speech;
    int index;
    bool explainedBlowAway;

    public SnowmanGuideViewModel(ISubscriber<PostBlownAway> blown, ISubscriber<PunchMilestone> milestone, TimeProvider clock)
    {
        this.clock = clock;
        speech = new(Tips[0]);
        timer.AddTo(disposables);
        blown.Subscribe(OnBlownAway).AddTo(disposables);
        milestone.Subscribe(m => Interrupt($"押忍！正拳突きが {m.Total:N0} 本になったよ！")).AddTo(disposables);
        NextCommand.Subscribe(_ => Next()).AddTo(disposables);
        ScheduleNext(14);
    }

    public ReadOnlyReactiveProperty<string> Speech => speech;
    public ReactiveCommand<Unit> NextCommand { get; } = new();

    void OnBlownAway(PostBlownAway message)
    {
        switch (explainedBlowAway, message.TotalBlown)
        {
            case (false, _):
                explainedBlowAway = true;
                Interrupt("命中！投稿が吹き飛んだよ。左下の「投稿を戻す」でいつでも戻せるからね。");
                break;
            case (_, var total) when total % 5 is 0:
                Interrupt($"すごい！もう {total} 件も吹き飛ばしてる！");
                break;
        }
    }

    void Next()
    {
        index = (index + 1) % Tips.Length;
        speech.Value = Tips[index];
        ScheduleNext(12);
    }

    void Interrupt(string text)
    {
        speech.Value = text;
        ScheduleNext(7);
    }

    void ScheduleNext(double seconds) =>
        timer.Disposable = Observable.Timer(TimeSpan.FromSeconds(seconds), clock).Subscribe(_ => Next());

    public void Dispose() => disposables.Dispose();
}