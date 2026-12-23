# NuGet 依存のコア DLL と Source Generator を Assets/Plugins/NuGet に配置する。NuGetForUnity の代わりに dotnet CLI を使う軽量版。
# 版は Tools/Directory.Packages.props で決める。
#   使い方:  powershell -ExecutionPolicy Bypass -File Tools/NuGet/restore-nuget.ps1
#   -RequireMeta  .meta の無い DLL が増えたら失敗にする（Unity の無い CI 用。.meta は Unity で一度開くと作られる）
param([switch]$RequireMeta)
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$project = (Resolve-Path (Join-Path $here '../..')).Path
$dest = Join-Path $project 'Assets/Plugins/NuGet'
$out = Join-Path $here 'out'

if (Test-Path $out) { Remove-Item $out -Recurse -Force }
dotnet build (Join-Path $here 'NuGetDeps.csproj') -c Release -o $out | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }

# Unity (.NET Standard 2.1 プロファイル) が既に持っているもの、ダミー本体は除外
$exclude = @(
  'NuGetDeps.dll',
  'System.Buffers.dll', 'System.Memory.dll', 'System.Numerics.Vectors.dll',
  'System.Runtime.CompilerServices.Unsafe.dll', 'System.Threading.Tasks.Extensions.dll',
  'System.ComponentModel.Annotations.dll'
)
# Unity 6.7 以降は Editor/Data/BCLExtensions に同梱されているもの（重複させると CS1705/CS0433）
#   Unity があるときは実物から一覧を作って unity-bcl.txt に控え、CI ではその控えを使う
$bclList = Join-Path $here 'unity-bcl.txt'
$editorVersion = ((Get-Content (Join-Path $project 'ProjectSettings/ProjectVersion.txt') | Select-String 'm_EditorVersion:') -split ':\s*')[1].Trim()
$editorData = if ($env:UNITY_EDITOR_DATA) { $env:UNITY_EDITOR_DATA } else { "C:\Program Files\Unity\Hub\Editor\$editorVersion\Editor\Data" }
$unityBcl = Join-Path $editorData 'BCLExtensions\TargetingPacks\netstandard2.1\ref'
if (Test-Path $unityBcl) { [IO.File]::WriteAllText($bclList, (((Get-ChildItem $unityBcl -Filter *.dll).Name | Sort-Object) -join "`n") + "`n") }
$exclude += Get-Content $bclList

# 置くもの: 相対パス → 元ファイル
$files = [ordered]@{}
Get-ChildItem $out -Filter *.dll | Where-Object { $exclude -notcontains $_.Name } | ForEach-Object { $files[$_.Name] = $_.FullName }
$assets = Get-Content (Join-Path $here 'obj/project.assets.json') -Raw | ConvertFrom-Json
$nuget = @($assets.packageFolders.PSObject.Properties)[0].Name
# SkiaSharp の本体（Windows x64 のネイティブ DLL）。x86_64 フォルダに置くと Unity が 64bit 用と判断する
$skia = $assets.libraries.PSObject.Properties | Where-Object { $_.Name -like 'SkiaSharp.NativeAssets.Win32/*' }
$files['x86_64/libSkiaSharp.dll'] = Join-Path $nuget "$($skia.Value.path)/runtimes/win-x64/native/libSkiaSharp.dll"
foreach ($lib in $assets.libraries.PSObject.Properties) {
  foreach ($f in $lib.Value.files) {
    if ($f -match '^analyzers/dotnet/(roslyn4\.3/)?cs/([^/]+\.dll)$') { $files["Analyzers/$($Matches[2])"] = Join-Path $nuget "$($lib.Value.path)/$f" }
  }
}

# 不要になった DLL は .meta ごと消す。残るものの .meta（GUID と取り込み設定）は変えない
New-Item -ItemType Directory -Force $dest, (Join-Path $dest 'Analyzers'), (Join-Path $dest 'x86_64') | Out-Null
$keep = $files.Keys | ForEach-Object { [IO.Path]::GetFullPath((Join-Path $dest $_)) }
Get-ChildItem $dest -Recurse -Filter *.dll | Where-Object { $keep -notcontains $_.FullName } | ForEach-Object {
  Write-Host "remove   $($_.Name)"
  Remove-Item $_.FullName
  if (Test-Path "$($_.FullName).meta") { Remove-Item "$($_.FullName).meta" }
}

foreach ($name in $files.Keys) {
  $target = Join-Path $dest $name
  Copy-Item $files[$name] $target -Force
  Write-Host "copy     $name"
  if (Test-Path "$target.meta") { continue }
  if ($RequireMeta) { throw "$name は新しい DLL です。Unity で開いて .meta を作ってください" }
  if ($name -notlike 'Analyzers/*') { continue } # 普通の DLL の .meta は Unity が作る
  # Source Generator は RoslynAnalyzer ラベル付き・全プラットフォーム無効で置く
  $meta = @"
fileFormatVersion: 2
guid: $([guid]::NewGuid().ToString('N'))
labels:
- RoslynAnalyzer
PluginImporter:
  externalObjects: {}
  serializedVersion: 3
  iconMap: {}
  executionOrder: {}
  defineConstraints: []
  isPreloaded: 0
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
  - first:
      : Any
    second:
      enabled: 0
      settings: {}
  - first:
      Editor: Editor
    second:
      enabled: 0
      settings:
        DefaultValueInitialized: true
  userData:
  assetBundleName:
  assetBundleVariant:
"@
  [IO.File]::WriteAllText("$target.meta", $meta.Replace("`r`n", "`n") + "`n")
}
