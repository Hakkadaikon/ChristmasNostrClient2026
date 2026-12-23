---
name: dependencies
description: ライブラリの追加・更新、Renovate の PR の扱い、GitHub Actions の CI と自動マージの仕組み。依存の版を変えるとき、Renovate や CI が止まったときに読む。
---

# 依存と CI

## 版を決める場所

| 種類 | 場所 |
|---|---|
| NuGet（同梱 DLL、テスト、ジェネレーター） | `Tools/Directory.Packages.props` |
| Unity のパッケージ | `Packages/manifest.json` |
| Unity 本体 | `ProjectSettings/ProjectVersion.txt` |

- R3 / ZLogger / MemoryPack / MessagePipe は NuGet と Unity の両方にある。必ず同じ版にする（`PackageVersionTests` が見張る）。
- `Microsoft.Extensions.*` と `System.Text.Json` は、Unity が同梱する 10.0 系に揃える。
- `Microsoft.CodeAnalysis.CSharp` は、Unity のコンパイラで読める 4.8.0 に固定する。

## 手で更新する

1. 版を書き換える。
2. `powershell -ExecutionPolicy Bypass -File Tools\NuGet\restore-nuget.ps1` で同梱 DLL を入れ替える。
3. Unity を1度開くか `unity-ci.ps1 -Step test` を実行し、`packages-lock.json` と新しい `.meta` を作らせる。
4. `develop` スキルの「確認」をすべて行う。IL2CPP 版も確かめる（リフレクションに頼る更新は AOT だけで壊れる）。
5. `README.md` の依存テーブルと `THIRD-PARTY-NOTICES.txt` の版・ライセンスを直す。

新しく足すときは、ライセンスが再配布を許すことを先に確かめる。

## CI（`.github/workflows/ci.yml`）

Unity のライセンスを置いていないため、CI で動くのは Model / ViewModel のテストだけ。
**CI が通っても、View、シーン、Unity でのコンパイル、IL2CPP は確かめられていない。**

- `test`: 読み取り権限だけ。Renovate の PR では、先に DLL を新しい版へ入れ替えてから試す。
- `sync-and-merge`: 書き込み権限を持つ。入れ替えた DLL を PR に積み、`automerge` ラベルがあればマージする。パッケージのコードを実行しない。この分け方を崩さない。

## Renovate（`renovate.json`）

| 対象 | 扱い |
|---|---|
| CI で確かめられる NuGet の minor / patch | テストに通れば自動マージ |
| GitHub Actions の minor / patch | テストに通れば Renovate が自動マージ |
| major | 手動 |
| Unity と版を揃えるもの、Unity だけで使うもの、Unity 本体 | 手動。`needs-unity-test` ラベル |

`needs-unity-test` の PR は、ブランチを手元に取り、上の「手で更新する」の 2 以降を行ってからマージする。

自動マージされた更新も、**次のリリース前に Unity の全テストと IL2CPP 版の確認が要る**（`release` スキルに含まれる）。

### 止まったとき

- 「Approve workflows to run」と出る: CI が DLL を積んだ後の実行は、GitHub の決まりで承認待ちになる。手動で見る PR では、承認してテストの結果を確かめてからマージする。
- 「新しい DLL です」で失敗: 依存が増えた。手元で更新して `.meta` を作る。
- `PackageVersionTests` で失敗: NuGet と Unity の片方だけが上がっている。両方を揃える。
- マージで失敗: ほかの PR が先に入った。Renovate が作り直すのを待つか、PR の rebase のチェックを入れる。
