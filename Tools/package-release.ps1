# 配布用の zip を作る。IL2CPP 版をビルドし、動作に要るものだけを集め、個人情報の混入を調べ、展開した exe を実リレーで動かして確かめる。
#   powershell -ExecutionPolicy Bypass -File Tools\package-release.ps1            # ビルドから
#   powershell -ExecutionPolicy Bypass -File Tools\package-release.ps1 -SkipBuild # 作成済みの IL2CPP 版を使う
# 出力: Build\Release\ChristmasNostrClient2026-v<版>-win-x64.zip と .sha256
param([switch]$SkipBuild)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$name = 'ChristmasNostrClient2026'
if (-not $SkipBuild) {
  powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\unity-ci.ps1" -Step build-il2cpp
  if ($LASTEXITCODE -ne 0) { throw 'IL2CPP のビルドに失敗しました' }
}
$source = "$root\Build\$name-IL2CPP"
$version = ((Get-Content "$root\ProjectSettings\ProjectSettings.asset" | Select-String '^\s*bundleVersion:') -split ':\s*')[1].Trim()
$release = "$root\Build\Release"
$folder = "$name-v$version"
$stage = "$release\$folder"
$zip = "$release\$name-v$version-win-x64.zip"
foreach ($old in $stage, $zip, "$zip.sha256", "$release\verify") { if (Test-Path $old) { Remove-Item $old -Recurse -Force } }
New-Item -ItemType Directory -Force $stage | Out-Null

# デバッグ用の中間ファイルと、無くても動くクラッシュ報告は入れない。ライセンスの表示は必須
Get-ChildItem $source | Where-Object { $_.Name -notmatch 'BackUpThisFolder|DoNotShip|\.pdb$' -and $_.Name -ne 'UnityCrashHandler64.exe' } |
  Copy-Item -Destination $stage -Recurse
foreach ($required in "$name.exe", 'GameAssembly.dll', 'THIRD-PARTY-NOTICES.txt', 'Licenses\SkiaSharp-LICENSE.txt') {
  if (-not (Test-Path "$stage\$required")) { throw "必要なファイルがありません: $required" }
}

# 作った PC や人の情報が入っていないか。文字コードは UTF-8 / ASCII と UTF-16 の両方を見る
$words = @("\Users\$env:USERNAME\", "/Users/$env:USERNAME/", $root, $root.Replace('\', '/'), $env:COMPUTERNAME)
# git が PATH に無くても調べられるよう、設定ファイルを直接読む
foreach ($config in "$root\.git\config", "$env:USERPROFILE\.gitconfig") {
  if (Test-Path $config) { $words += Get-Content $config -Encoding UTF8 | ForEach-Object { if ($_ -match '^\s*email\s*=\s*"?([^"\s]+)') { $Matches[1] } } }
}
$words += $words | ForEach-Object { $_.Replace('\', '\\') } # JSON などの中の書き方
$words = $words | Where-Object { $_ -and $_.Length -ge 4 } | Select-Object -Unique
if (-not ($words -match '@')) { Write-Warning 'Git のメールの設定が見つからないので、メールは検査していません' }
$latin1 = [Text.Encoding]::GetEncoding(28591)
$leaks = foreach ($file in Get-ChildItem $stage -Recurse -File) {
  $text = $latin1.GetString([IO.File]::ReadAllBytes($file.FullName))
  foreach ($word in $words) {
    $utf8 = $latin1.GetString([Text.Encoding]::UTF8.GetBytes($word))
    $utf16 = $latin1.GetString([Text.Encoding]::Unicode.GetBytes($word))
    if ($text.IndexOf($utf8, [StringComparison]::OrdinalIgnoreCase) -ge 0 -or $text.IndexOf($utf16, [StringComparison]::OrdinalIgnoreCase) -ge 0) { $file.Name }
  }
}
if ($leaks) { throw "個人や PC の情報が含まれています: $(($leaks | Select-Object -Unique) -join ', ')" }
Write-Host 'OK   個人・PC の情報なし'

Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
# CreateFromDirectory は PowerShell 5.1 だと区切りが \ になり、展開に失敗するソフトがある
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
  foreach ($file in Get-ChildItem $stage -Recurse -File) {
    $entry = $file.FullName.Substring($release.Length + 1).Replace('\', '/')
    [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry, [IO.Compression.CompressionLevel]::Optimal) | Out-Null
  }
} finally { $archive.Dispose() }

# 配るものそのものを展開して動かす
[IO.Compression.ZipFile]::ExtractToDirectory($zip, "$release\verify")
powershell -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\unity-ci.ps1" -Step check -Exe "$release\verify\$folder\$name.exe"
if ($LASTEXITCODE -ne 0) { throw '展開した exe の動作確認に失敗しました' }
# -SkipBuild で古い exe を新しい版として包まないように
if (-not (Select-String "$root\TestResults\check\result.txt" -Pattern "v$version" -SimpleMatch -Encoding UTF8 -Quiet)) { throw "exe の版が v$version ではありません。ビルドし直してください" }
Remove-Item "$release\verify", $stage -Recurse -Force

$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256", "$hash  $(Split-Path $zip -Leaf)`n")
Write-Host "$zip"
Write-Host "$([math]::Round((Get-Item $zip).Length / 1MB, 1)) MB  sha256 $hash"
