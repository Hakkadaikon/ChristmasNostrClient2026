---
name: develop
description: このリポジトリで機能を足す・直す・書き換えるときの進め方。TDD の手順、C# の書き方、テストと動作確認のコマンド。コードを1行でも変える前に読む。
---

# 開発の進め方

置き場所に迷ったら先に `architecture` スキルを読む。

## 手順（TDD）

1. **失敗するテストを書く**。名前は日本語で、期待する振る舞いを書く（例: `返事があれば数え直す`）。
2. **失敗を確かめる**。理由が「まだ実装が無いから」であることまで見る。
3. 通るだけの実装を書く。
4. テストを通したまま整理する。
5. 下の「確認」を行う。

書き換え（速度改善やリファクタリング）では、先に今の出力を固定する。
- 素直な実装をテストの中に置いて乱数で突き合わせる: `EquivalenceTests.cs`
- 今の結果をファイルに記録して比べる: `KaratekaPoseTests.cs` と `karateka-poses.csv`

| テスト | 対象 | 必要なもの |
|---|---|---|
| `Assets/_Project/Tests/EditMode` | Model / ViewModel | Unity または .NET SDK だけ |
| `Assets/_Project/Tests/View` | メッシュ、姿勢、シーンの配置 | Unity |

`Tests/EditMode` は CI でも動く。UnityEngine を使わない（例外は `Application.dataPath`。代役は `Tools/CoreTests/UnityStub.cs`）。

## 確認

```powershell
dotnet test Tools/CoreTests                                                # 速い。Unity 不要
powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step test     # Unity の全テスト
powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step build    # Mono 版をビルド
powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step check    # 実リレーで自己診断。最後が PASSED なら合格
```

- Unity を使う手順は、Unity Hub を起動し、このプロジェクトを開いているエディターを閉じてから行う。同時に2つ動かせない。
- 画面に関わる変更は、`TestResults/check/*.png` を実際に見て確かめる。
- 画面の機能を足したら、`CaptureDriver` にも確認項目を足す。
- `SceneBuilder.cs` を変えたら、シーンを作り直して差分ごとコミットする: `unity-ci.ps1 -Step scene`
- 空手家や酔っぱらいのモデルを変えたら、メニュー Tools > クリスマスNostr から作り直す。

## C# の書き方

- C# 14。`csc.rsp`（各 asmdef の横）と `Directory.Build.targets` の両方で指定している。変えるときは必ず両方。
- 実行環境は Mono / IL2CPP の .NET Standard 2.1。ref フィールド、static abstract、InlineArray、`DefaultInterpolatedStringHandler` に頼る機能は使えない。`dotnet test` は通っても Unity で通らないことがある。
- 使う: プライマリコンストラクター、コレクション式、パターンマッチ、生文字列、`u8`、`readonly record struct`、`file` 型、`field`、拡張ブロック、`x?.Y = …`。
- 小さな一覧を回すときは `foreach (var x in (ReadOnlySpan<int>)[-1, 1])`。数値の定数だけなら確保が無い。async とラムダの中をまたぐ所では使えない。
- `List` に決まった数を足すときは `AddRange([…])` を避け、1つずつ `Add` する。`AddRange` に渡すと毎回配列の確保が起きる。
- `UnityEngine.Object` の派生型には `is null` / `??` / `?.` を使わない。破棄済みの判定が効かなくなる。`== null` のままにする。
- 受信スレッドや毎フレーム通る所では確保を避ける: `Span` / `stackalloc`、`ArrayPool`（必ず `finally` で返す）、`Utf8JsonReader`、`static` ラムダ + 状態引数（`Subscribe(this, static (x, self) => …)`）、`ref readonly`。
- `Transform` の読み書きはネイティブとの往復で高い。計算は C# 側で済ませ、書き込みは1回にする。
- 分岐は `switch` とパターン（型・プロパティ・リスト・タプル）で「形」を並べて書く。`if` の連なりを増やさない。ただし受信のたびに通る所では、外の変数を捕まえるラムダ（`Array.Exists(…, x => host…)` など）より `foreach` の方が速い。
- 繰り返しはソースジェネレーターに任せる。JSON を読むなら `[JsonRecord]` を付けた partial record を書き、読める型を増やすときは `JsonField.TryRead` のオーバーロードを足す。リフレクションと実行時のコード生成は使わない（AOT で動かなくなる）。
- コメントは「なぜ」を書く。コードを読めば分かることは書かない。
- 速さを理由に変えるときは、前後を測る。メニュー「速さを測る」、または exe に `-benchmark 出力 -benchmark-input Assets/_Project/Tests/EditMode/sample-events.json`。差が出なければ、読みやすい方を選ぶ。

### 設定項目を増やす

1. `AppSettings` の**末尾**に `[Setting(下限, 上限)] public float Name { get; set; } = 初期値;` を足す。
2. `SettingsViewModel` に 範囲（`Min` / `Max`）付きのプロパティ `Name` と、読み込み・保存が自動で生える。
3. `SceneBuilder` にスライダー、`HudView` に `Bind` を足す。

ジェネレーター（`Tools/Generators`）を直したら `Tools\Generators\build-generators.ps1` を実行し、できた DLL もコミットする。

## 外から来るデータ

リレーの通知、プロフィール、画像 URL はすべて信用しない。
- 壊れた入力は例外を外へ出さずに捨てる。そのテストも書く。
- 投稿とプロフィールは、署名の検証を通ったものだけを使う。
- 画像は https のみ、大きさの上限あり、LAN 内の宛先は拒否（`ImageUrl` / `ImageFetcher`）。この制限を緩めない。

## はまりやすい所

- PowerShell 5.1 は BOM の無い UTF-8 を読み違える。日本語を含む `.ps1` は BOM 付きで保存する。
- 新しいファイルは、Unity が作った `.meta` も一緒にコミットする。
- `ObserveOn` は Unity では次のフレームに回る。テストからは `TimelineViewModel.Receive` / `ReceiveProfile` を直接呼ぶ。
- ごく短いベクトルに `Vector3.normalized` を使うと 0 になり、描画が白く壊れる。メッシュ生成では `Surface.Unit` を使う。
