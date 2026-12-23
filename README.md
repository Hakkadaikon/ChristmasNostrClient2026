# クリスマス特化型Nostrクライアント2026

雪の降る広場に Nostr の投稿（kind:1）が看板になって並ぶ、閲覧専用の3Dクライアントです。

## 遊び方

| 操作 | 動き |
|---|---|
| 看板を左クリック | 雪玉を投げて投稿を吹き飛ばす（「投稿を戻す」で復元。リレー上の投稿は消えません） |
| 看板を右クリック | 長い投稿・閲覧注意の投稿を開閉 |
| マウスホイール | 過去の投稿へ。いちばん下で、さらに古い投稿を取得 |
| 雪だるまをクリック | 次の解説へ |
| 右下の「設定」 | 突きの速さ、走る速さ、雪の量、効果音、本数のリセット |

正拳突きの本数と設定は保存され、次回に引き継がれます。

## 開き方

1. Unity Hub に、このフォルダを追加して Unity 6000.7.1f1 で開く
2. `Assets/_Project/Scenes/Main.unity` を開いて再生
3. コードは Assets > Open C# Project で Visual Studio 2026 が開く（.slnx は Unity が生成）

ビルド済みの exe は `Build/ChristmasNostrClient2026/` にあります。

## アーキテクチャ（MVVM）

矢印はデータの流れです。ViewModel と View は R3、点線は MessagePipe でつないでいます。

```mermaid
flowchart TB
    subgraph EXT["外部"]
        IMG["画像サーバー"]
        RELAY["Nostr リレー<br/>yabu.me / wirednet"]
        FILE[("settings.bin")]
    end

    subgraph M["Model（UnityEngine を参照しない）"]
        IF["ImageFetcher / AvatarDecoder<br/>取得・縮小"]
        RC["RelayConnection<br/>WebSocket・再接続"]
        SV["NostrTimelineService<br/>署名検証・重複除去"]
        ST["SettingsStore"]
    end

    subgraph VM["ViewModel（UnityEngine を参照しない）"]
        TL["TimelineViewModel<br/>PostViewModel"]
        RS["RelayStatusViewModel"]
        SE["SettingsViewModel"]
        KA["KaratekaViewModel"]
        SG["SnowmanGuideViewModel"]
    end

    subgraph V["View（Unity）"]
        AC["AvatarCache"]
        TV["TimelineView / PostCard<br/>SnowballThrower"]
        SM["SnowmanView"]
        HUD["HudView"]
        KV["KaratekaView"]
        SF["SnowfallView / Sfx"]
    end

    IMG --> IF
    RELAY -->|"kind:1 / kind:0"| RC --> SV
    FILE <--> ST

    SV -->|"投稿・プロフィール"| TL
    SV -->|"接続状態"| RS
    ST <--> SE
    SE <-->|"速さ・本数"| KA
    TL -.->|"命中"| SG
    KA -.->|"100本ごと"| SG

    IF -----> AC --> TV
    TL <-->|"投稿 / 吹き飛ばす"| TV
    SG --> SM
    TL & RS & KA ---> HUD
    SE <----> HUD
    KA <---> KV
    SE ----> SF
```

- 層の境界は asmdef で守っています。Model と ViewModel は `noEngineReferences` なので、UnityEngine を使うとコンパイルエラーになります。
- 部品の組み立て（DI）は `View/XmasLifetimeScope.cs` の1か所です。
- アイコン画像だけは、ViewModel から URL を受け取った View の `AvatarCache` が Model の取得処理を直接呼びます。

```
Scripts/Model      Nostr受信・署名検証・画像取得・設定保存
Scripts/ViewModel  画面の状態と操作
Scripts/View       3D表示・入力・HUD。ViewModel を購読する
Scripts/Editor     空手家モデル・シーン・ビルドの生成、速さの計測
Tests/EditMode     Model / ViewModel のテスト
Tests/View         メッシュ・空手家の動き・シーン配置のテスト
Tools/Generators   コンパイル時にコードを生成するソースジェネレーター
```

## 使っている OSS・モデル

ライセンスの表示は [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt) と [Licenses](Licenses) にもあります。

### モデル・フォント

| 名前 | 用途 | ライセンス |
|---|---|---|
| [MakeHuman / MPFB2](https://github.com/makehumancommunity/mpfb2/tree/30c159e4632ce72a6c0c6ec9650987cf432608cc) | 空手家の素体（人体メッシュ・骨格・体型データ） | [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/)（[全文](ModelSource/MPFB2/LICENSE.ASSETS.md)） |
| [Liberation Sans](https://github.com/liberationfonts/liberation-fonts) | TextMesh Pro 付属の既定フォント。Windows に日本語フォントが無いときの代替 | [SIL OFL 1.1](Assets/TextMesh%20Pro/Fonts/LiberationSans%20-%20OFL.txt) |

胴着、髪、雪だるま、看板、木、効果音などは、このリポジトリのコードで生成しています。

### ライブラリ

| 名前 | バージョン | 用途 | ライセンス |
|---|---|---|---|
| [R3](https://github.com/Cysharp/R3) | 1.3.1 | ViewModel と View の接続（ReactiveProperty / ReactiveCommand） | MIT |
| [ObservableCollections](https://github.com/Cysharp/ObservableCollections) | 3.3.4 | タイムラインの一覧 | MIT |
| [UniTask](https://github.com/Cysharp/UniTask) | 2.5.12 | 雪玉の飛行、雪だるまのセリフ表示 | MIT |
| [MessagePipe](https://github.com/Cysharp/MessagePipe) | 2.0.0 | 「命中した」「100本達成」を雪だるまへ伝える | MIT |
| [ZLogger](https://github.com/Cysharp/ZLogger) | 2.6.2 | ログ | MIT |
| [ZString](https://github.com/Cysharp/ZString) | 2.6.0 | HUD の文字列 | MIT |
| [ZLinq](https://github.com/Cysharp/ZLinq) | 1.6.1 | リレー一覧の変換 | MIT |
| [MemoryPack](https://github.com/Cysharp/MemoryPack) | 1.22.0 | 設定の保存 | MIT |
| [Utf8StringInterpolation](https://github.com/Cysharp/Utf8StringInterpolation) | 1.3.1 | ZLogger が使用 | MIT |
| [VContainer](https://github.com/hadashiA/VContainer) | 1.20.0 | DI | MIT |
| [NBitcoin.Secp256k1](https://github.com/MetacoSA/NBitcoin) | 4.0.5 | Schnorr 署名の検証 | MIT |
| [SkiaSharp](https://github.com/mono/SkiaSharp) | 4.159.0 | アイコン画像（PNG / JPEG / WebP / GIF）の読み込み | [MIT](Licenses/SkiaSharp-LICENSE.txt) |
| [Skia](https://skia.org/) | SkiaSharp に同梱 | 同上（ネイティブ本体） | [BSD 3-Clause ほか](Licenses/SkiaSharp-THIRD-PARTY-NOTICES.txt) |
| [.NET ライブラリ](https://github.com/dotnet/runtime) | 10.0 系ほか | ログの土台（Microsoft.Extensions.\*）、TimeProvider、Channels | MIT |
| [Roslyn](https://github.com/dotnet/roslyn) | 4.8.0 | ソースジェネレーターのビルド（アプリには含まれない） | MIT |

### Unity

OSS ではありませんが、ビルドに必要です。

| 名前 | バージョン | 用途 | ライセンス |
|---|---|---|---|
| [Unity](https://unity.com/) | 6000.7.1f1 | ゲームエンジン | Unity の利用規約 |
| Universal RP | 17.7.0 | 描画 | [Unity Companion License](https://unity.com/legal/licenses/unity-companion-license) |
| Input System | 6.7.0 | マウス操作 | 同上 |
| uGUI / TextMesh Pro | 2.7.0 | HUD と文字 | 同上 |
| Test Framework | 1.9.0 | テスト | 同上 |
| Visual Studio Editor | 2.0.29 | Visual Studio 連携 | MIT |

## C# の書き方

C# 14 で書いています（各 asmdef の横の `csc.rsp` と、Visual Studio 用の `Directory.Build.targets`。変えるときは両方を同じ値に）。
実行環境は Mono / .NET Standard 2.1 なので、ref フィールド、static abstract、InlineArray のように実行側の対応が要る機能は使いません。

繰り返しになるコードはコンパイル時に生成します。

| 属性 | 生成されるもの |
|---|---|
| `[Setting(下限, 上限)]` | 設定項目の ReactiveProperty、範囲の定数、読み込み時の範囲の補正、保存、変更通知 |
| `[SnakeCaseNames]` | enum とボーン名（`spine_01` など）の対応 |
| `[ZLoggerMessage]` | ログの書式化（ZLogger 付属） |
| `[MemoryPackable]` | 設定のシリアライザー（MemoryPack 付属） |

設定を増やすときは、`AppSettings` の末尾に `[Setting]` 付きで1行足し、`HudView` でスライダーにつなぎます。

速さは Unity のメニュー Tools > クリスマスNostr > 速さを測る で計測でき、結果は `TestResults/benchmark.txt` に出ます。

普段のビルドは Mono です。Tools > クリスマスNostr > Windows版をビルド（IL2CPP）で、C++ に変換した AOT 版を `Build/ChristmasNostrClient2026-IL2CPP/` に作れます。
Unity の Windows Build Support (IL2CPP) と、Visual Studio の C++ コンパイラが必要です。

## 接続先

`wss://yabu.me` と `wss://relay-jp.nostr.wirednet.jp`。変更は `NostrTimelineService.DefaultRelays`。
リレーへ送信するのは購読要求（REQ / CLOSE）だけです。

投稿者の名前とアイコンは kind:0 から取ります。名前が無い人は npub の短縮表示、アイコンが無い人や読めない画像は色つきのオーナメントになります。
アイコンは各自が指定した画像サーバーへ直接取りに行きます（https のみ、8MB まで、LAN 内の宛先は拒否）。

## 空手家モデル

MakeHuman / MPFB2 の CC0 素体（`ModelSource/`）から、`KaratekaBuilder.cs` が体型の合成、胴着、帯、髪、ひげ、肌を生成します。
年齢や体格は冒頭の `Age` `Muscle` `Weight` で変えられます（メニュー: Tools > クリスマスNostr）。

## コマンド

```powershell
powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step test    # テスト
powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step build   # Windowsビルド
powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step check   # 実リレーで自動動作確認
powershell -ExecutionPolicy Bypass -File Tools\NuGet\restore-nuget.ps1    # NuGet の DLL を入れ直す
powershell -ExecutionPolicy Bypass -File Tools\Generators\build-generators.ps1  # ジェネレーターを直したとき
```