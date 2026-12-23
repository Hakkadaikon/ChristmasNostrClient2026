# NuGet 依存（R3 / ZLogger / MemoryPack のコア DLL と Source Generator）を
# Assets/Plugins/NuGet に配置する。NuGetForUnity の代わりに dotnet CLI を使う軽量版。
#   使い方:  powershell -ExecutionPolicy Bypass -File Tools/NuGet/restore-nuget.ps1
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
$project = Resolve-Path (Join-Path $here '..\..')
$dest = Join-Path $project 'Assets\Plugins\NuGet'
$out = Join-Path $here 'out'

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
#   エディタの場所は ProjectSettings/ProjectVersion.txt の版数から推定（UNITY_EDITOR_DATA で上書き可）
$editorVersion = ((Get-Content (Join-Path $project 'ProjectSettings\ProjectVersion.txt') | Select-String 'm_EditorVersion:') -split ':\s*')[1].Trim()
$editorData = if ($env:UNITY_EDITOR_DATA) { $env:UNITY_EDITOR_DATA } else { "C:\Program Files\Unity\Hub\Editor\$editorVersion\Editor\Data" }
$unityBcl = Join-Path $editorData 'BCLExtensions\TargetingPacks\netstandard2.1\ref'
if (Test-Path $unityBcl) { $exclude += (Get-ChildItem $unityBcl -Filter *.dll).Name }
else { Write-Warning "BCLExtensions not found: $unityBcl" }

if (Test-Path $dest) { Remove-Item $dest -Recurse -Force }
New-Item -ItemType Directory -Force $dest | Out-Null
New-Item -ItemType Directory -Force (Join-Path $dest 'Analyzers') | Out-Null

Get-ChildItem $out -Filter *.dll | Where-Object { $exclude -notcontains $_.Name } | ForEach-Object {
  Copy-Item $_.FullName $dest
  Write-Host "lib      $($_.Name)"
}

# Source Generator（Unity では RoslynAnalyzer ラベル付き・全プラットフォーム無効で置く）
$nuget = Join-Path $env:USERPROFILE '.nuget\packages'
$assets = Get-Content (Join-Path $here 'obj\project.assets.json') -Raw | ConvertFrom-Json
# SkiaSharp の本体（Windows x64 のネイティブ DLL）。x86_64 フォルダに置くと Unity が 64bit 用と判断する
$skia = $assets.libraries.PSObject.Properties | Where-Object { $_.Name -like "SkiaSharp.NativeAssets.Win32/*" }
$native = Join-Path $dest "x86_64"
New-Item -ItemType Directory -Force $native | Out-Null
Copy-Item (Join-Path $nuget (Join-Path $skia.Value.path "runtimes\win-x64\native\libSkiaSharp.dll")) $native
Write-Host "native   libSkiaSharp.dll"
$analyzers = @()
foreach ($lib in $assets.libraries.PSObject.Properties) {
  $pkgDir = Join-Path $nuget $lib.Value.path
  foreach ($f in $lib.Value.files) {
    if ($f -match '^analyzers/dotnet/(roslyn4\.3/)?cs/[^/]+\.dll$') { $analyzers += (Join-Path $pkgDir $f) }
  }
}
foreach ($a in $analyzers) {
  $name = Split-Path $a -Leaf
  Copy-Item $a (Join-Path $dest "Analyzers\$name")
  $guid = [guid]::NewGuid().ToString('N')
  @"
fileFormatVersion: 2
guid: $guid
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
"@ | Set-Content -Encoding utf8 (Join-Path $dest "Analyzers\$name.meta")
  Write-Host "analyzer $name"
}
