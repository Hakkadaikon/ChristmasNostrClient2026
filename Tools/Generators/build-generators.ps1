# ソースジェネレーターをビルドして Assets/Plugins/Generators に置く（ジェネレーターを直したときだけ必要）
#   使い方:  powershell -ExecutionPolicy Bypass -File Tools/Generators/build-generators.ps1
$ErrorActionPreference = 'Stop'
$project = Split-Path (Split-Path $PSScriptRoot)
$dest = Join-Path $project 'Assets\Plugins\Generators'
dotnet build (Join-Path $PSScriptRoot 'XmasNostr.Generators.csproj') -c Release --nologo -v q | Out-Host
if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }
New-Item -ItemType Directory -Force $dest | Out-Null
$name = 'XmasNostr.Generators.dll'
Copy-Item (Join-Path $PSScriptRoot "bin\Release\netstandard2.0\$name") $dest -Force

# RoslynAnalyzer ラベルを付け、実行時には読み込ませない
$meta = Join-Path $dest "$name.meta"
if (-not (Test-Path $meta)) {
  $text = @"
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
  [IO.File]::WriteAllText($meta, $text.Replace("`r`n", "`n") + "`n", (New-Object Text.UTF8Encoding $false))
}
Write-Host "generator $name"
