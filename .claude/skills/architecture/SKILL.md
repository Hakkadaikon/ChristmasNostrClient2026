---
name: architecture
description: このリポジトリの構成（MVVM の層、データの流れ、スレッド、生成物）と、新しいコードをどこに置くかの決め方。コードを読み始めるとき、置き場所や依存の向きに迷うときに読む。
---

# アーキテクチャ

全体図は `README.md` の「アーキテクチャ」。ここには判断に要ることだけを書く。

## 層

| 層 | 場所（`Assets/_Project/`） | 決まり |
|---|---|---|
| Model | `Scripts/Model` | UnityEngine を参照しない。ほかの層を知らない |
| ViewModel | `Scripts/ViewModel` | UnityEngine を参照しない。Model だけを知る |
| View | `Scripts/View` | ViewModel を購読して表示し、操作を伝える。判断を持たない |
| Editor | `Scripts/Editor` | シーン、モデル、ビルドの生成。製品には入らない |

`noEngineReferences` により、Model と ViewModel で UnityEngine を使うとコンパイルエラーになる。

- 部品の組み立ては `View/XmasLifetimeScope.cs` の1か所。新しいクラスはここに登録する。
- ViewModel 同士の通知は MessagePipe（`ViewModel/Messages.cs`）、ViewModel と View は R3。
- 例外は1つ: `AvatarCache`（View）は Model の `ImageFetcher` / `AvatarDecoder` を直接使う。

## どこに書くか

| 書きたいもの | 場所 |
|---|---|
| 通信、解析、検証、保存 | Model |
| 状態、件数、文言の整形、並び、タイミングの計算 | ViewModel（Unity なしでテストできるように） |
| 位置、色、動き、音、入力 | View |
| 見た目の部品の配置 | `Editor/SceneBuilder.cs`。シーンを手で編集しない（作り直すと消える） |

View に条件分岐や計算が増えたら、ViewModel の純粋なクラスに出してテストする（例: `TimelineLayout`、`PunchClock`）。

## 投稿が看板になるまで

1. `RelayConnection` が受信し、`RelayMessage.TryRead` が直接読む（受信スレッド）
2. `NostrTimelineService` が重複を除き、`NostrEventVerifier` で署名を確かめる（受信スレッド）
3. `TimelineViewModel.Receive` が並べる（メインスレッド。`ObserveOn` で移る）
4. `TimelineView` が見える分だけ `PostCard` を使い回して表示する

投稿者は `ProfileRequestQueue` に貯め、まとめて kind:0 を問い合わせる。

## スレッド

- ViewModel と View はメインスレッドだけで触る。
- `NostrTimelineService` の状態は `lock (gate)` で守る。署名の検証は重いので lock の外で行う。
- 画像の取得と縮小は `Task.Run`、`Texture2D` の作成はメインスレッド。

## コンパイル時の生成

| 属性 | 生成元 | 生成物 |
|---|---|---|
| `[GenerateSettings]` / `[Setting]` | `Tools/Generators/SettingsGenerator.cs` | 設定の ReactiveProperty、範囲、読み書き、変更通知 |
| `[JsonRecord]` / `[JsonName]` | `Tools/Generators/JsonRecordGenerator.cs` | record の引数の並びから、JSON を直接読む `TryRead` |
| `[SnakeCaseNames]` | `Tools/Generators/SnakeCaseNamesGenerator.cs` | enum とボーン名の対応 |
| `[ZLoggerMessage]` / `[MemoryPackable]` | 各ライブラリ | ログ、シリアライザー |

## 生成して置いてあるもの

| もの | 作り方 |
|---|---|
| `Scenes/Main.unity`、`Generated/` | `SceneBuilder` / `KaratekaBuilder` / `DrunkardBuilder` |
| `Assets/Plugins/NuGet` | `Tools/NuGet/restore-nuget.ps1` |
| `Assets/Plugins/Generators` | `Tools/Generators/build-generators.ps1` |

## 起動引数（View）

| 引数 | 動き |
|---|---|
| `-capture フォルダ` | 実リレーで自己診断し、画像と `result.txt` を残して終了（`CaptureDriver`） |
| `-benchmark ファイル -benchmark-input json` | 速さを測って終了（`BenchmarkDriver`） |
