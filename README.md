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

## 構成（MVVM）

```
Scripts/Model      Nostr受信・署名検証・設定保存。UnityEngine を参照しない（asmdef で禁止）
Scripts/ViewModel  画面の状態と操作。UnityEngine を参照しない（同上）
Scripts/View       3D表示・入力・HUD。ViewModel を購読する
Scripts/Editor     空手家モデル・シーン・ビルドの生成
Tests/EditMode     Model / ViewModel のテスト
Tests/View         メッシュ・空手家の動き・シーン配置のテスト
```

依存の組み立ては `View/XmasLifetimeScope.cs` の1か所です。

| ライブラリ | 用途 |
|---|---|
| R3 | ReactiveProperty / ReactiveCommand による ViewModel と View の接続 |
| ObservableCollections | タイムラインの一覧 |
| UniTask | 雪玉の飛行、雪だるまのセリフ表示 |
| MessagePipe | 「命中した」「100本達成」を雪だるまへ伝える |
| ZLogger / ZString | ログ / HUD の文字列 |
| ZLinq | リレー一覧の変換 |
| MemoryPack | 設定の保存 |
| VContainer（hadashiA氏） | DI |
| SkiaSharp | アイコン画像（PNG / JPEG / WebP / GIF）の読み込み |
| NBitcoin.Secp256k1 | Schnorr 署名の検証 |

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
```