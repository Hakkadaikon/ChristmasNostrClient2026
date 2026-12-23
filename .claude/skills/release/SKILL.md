---
name: release
description: 版を上げ、IL2CPP 版の zip を作って検査し、GitHub Releases に公開する手順と、リリース文面のひな形。リリース、配布、公開、バージョンを上げる話のときに読む。
---

# リリース

配るのは **Windows x64 の IL2CPP 版の zip だけ**。zip や exe をリポジトリにコミットしない。

公開は元に戻しにくい。版と公開してよいことを、利用者がはっきり指示しているときだけ行う。

## 版の付け方

`主.副.修正`。保存した設定が読めなくなる変更は主、機能の追加は副、不具合の修正は修正を上げる。
決める場所は `BuildScript.cs` の `ProjectSetup.Version` だけ。画面左上の表示、exe、zip の名前はここから決まる。

## 必要なもの

- Unity（`ProjectSettings/ProjectVersion.txt` の版）と Windows Build Support (IL2CPP)
- Visual Studio の C++ ツールと Windows SDK
- Unity Hub が起動していること、このプロジェクトを開いているエディターが無いこと

## 手順

1. `main` が最新で、未コミットの変更が無いことを確かめる。
2. 版を上げる。初回リリースなど、既に目的の版ならそのまま。
3. 前のリリースからの自動マージで版が変わっていないかを `Tools/Directory.Packages.props` で見て、`README.md` の依存テーブル、`THIRD-PARTY-NOTICES.txt`、同梱するライセンス文を合わせる。
4. テストをすべて通す。
   ```powershell
   dotnet test Tools/CoreTests
   powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step scene
   powershell -ExecutionPolicy Bypass -File Tools\unity-ci.ps1 -Step test
   ```
5. zip を作る（初回は5分ほど）。
   ```powershell
   powershell -ExecutionPolicy Bypass -File Tools\package-release.ps1
   ```
   ビルド、不要物の除外、個人・PC 情報の検査、展開した exe の実リレー診断までを行う。途中で失敗したら公開しない。
6. `TestResults/check/*.png` を見て、画面左上の版と表示の崩れを確かめる。
7. ビルドで変わった `ProjectSettings` などを見て、要るものだけコミットする。プッシュして CI の合格を確かめる。
8. zip を作ったときの内容と、タグを付けるコミットが同じであることを確かめ、タグを付ける。
   ```powershell
   git tag -a v1.2.3 -m "v1.2.3"
   git push origin v1.2.3
   ```
9. 文面を [release-notes.md](release-notes.md) から作り、GitHub Releases に公開する。
   - タイトル: `v1.2.3`
   - 添付: `Build/Release/ChristmasNostrClient2026-v1.2.3-win-x64.zip` と `.sha256`
   - GitHub CLI があれば: `gh release create v1.2.3 <zip> <sha256> --title v1.2.3 --notes-file <文面> --verify-tag`
   - 無ければ、利用者がサインインしたブラウザで行う。パスワードやトークンを代わりに入力しない。
10. 公開されたページから zip を落とし、SHA-256 が手元と同じことを確かめる。

## zip に入れるもの・入れないもの

| 入れる | 入れない |
|---|---|
| exe、`*_Data`、`GameAssembly.dll`、`UnityPlayer.dll`、`D3D12`、VC++ などの実行時 DLL | `*_BackUpThisFolder_ButDontShipItWithYourGame`、`.pdb` |
| `THIRD-PARTY-NOTICES.txt`、`Licenses`（表示の義務があるので必須） | `UnityCrashHandler64.exe` |

## 個人情報

`package-release.ps1` はユーザー名を含むパス、プロジェクトの場所、PC 名、Git のメールを全ファイルから探す。検査を外したり、見つかったまま公開したりしない。
`GameAssembly.dll` に入る PDB の場所は、`BuildScript.cs` の `/PDBALTPATH` で消している。

文面とスクリーンショットにも、パス、PC の構成、他人の投稿が写り込んだ画像を載せない。

## やり直すとき

公開済みの版の zip を差し替えない。直したら修正番号を上げて出し直す。
