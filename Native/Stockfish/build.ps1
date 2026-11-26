param(
    [ValidateSet('Windows','Android','All')][string]$Platform = 'All',
    [string]$UnityEditor,
    [string]$Ndk = $env:ANDROID_NDK_ROOT,
    [string]$CMake,
    [string]$Ninja,
    [string]$Cxx,
    [ValidateSet('arm64-v8a','x86_64')][string]$AndroidAbi = 'arm64-v8a',
    [int]$Jobs = 4
)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
function Invoke-Checked([string]$Tool, [string[]]$Arguments) {
    if ((Split-Path $Tool -Leaf) -eq 'cmake.exe') { $Arguments = @($Arguments | ForEach-Object { $_.Replace('\','/') }) }
    & $Tool @Arguments
    if ($LASTEXITCODE -ne 0) { throw "Command failed ($LASTEXITCODE): $Tool $Arguments" }
}
function Write-PluginMetadata([string]$Binary, [string]$Target, [string]$Cpu) {
    $metadata = "$Binary.meta"
    if (Test-Path $metadata) { return }
    $guid = [guid]::NewGuid().ToString('N')
    $preload = if ($Target -eq 'Win64') { 1 } else { 0 }
    $editorEnabled = if ($Target -eq 'Win64') { 1 } else { 0 }
    $editorOS = if ($Target -eq 'Win64') { 'Windows' } else { 'AnyOS' }
@"
fileFormatVersion: 2
guid: $guid
PluginImporter:
  externalObjects: {}
  serializedVersion: 3
  iconMap: {}
  executionOrder: {}
  defineConstraints: []
  isPreloaded: $preload
  isOverridable: 0
  isExplicitlyReferenced: 0
  validateReferences: 1
  platformData:
    $($Target):
      enabled: 1
      settings:
        CPU: $Cpu
    Editor:
      enabled: $editorEnabled
      settings:
        CPU: $Cpu
        DefaultValueInitialized: true
        OS: $editorOS
  userData:
  assetBundleName:
  assetBundleVariant:
"@ | Set-Content -LiteralPath $metadata -Encoding UTF8
}
if (!$UnityEditor) {
    $UnityEditor = Get-Process Unity -ErrorAction SilentlyContinue | Select-Object -First 1 -ExpandProperty Path
}
if (!$UnityEditor) {
    $UnityEditor = Get-ChildItem "$env:ProgramFiles/Unity/Hub/Editor/*/Editor/Unity.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
}
$androidPlayer = if ($UnityEditor) { Join-Path (Split-Path $UnityEditor) 'Data/PlaybackEngines/AndroidPlayer' }
if (!$Ndk -and $env:ANDROID_NDK_HOME) { $Ndk = $env:ANDROID_NDK_HOME }
if (!$Ndk -and $androidPlayer) { $Ndk = Join-Path $androidPlayer 'NDK' }
if (!$CMake) {
    $command = Get-Command cmake -ErrorAction SilentlyContinue
    if ($command) { $CMake = $command.Source }
    elseif ($androidPlayer) {
        $CMake = Get-ChildItem "$androidPlayer/SDK/cmake/*/bin/cmake.exe" -ErrorAction SilentlyContinue |
            Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
    }
}
if (!$CMake -or !(Test-Path $CMake)) { throw 'CMake 3.22+ required. Pass -CMake or install Unity Android Build Support.' }
if (!$Ninja) {
    $command = Get-Command ninja -ErrorAction SilentlyContinue
    if ($command) { $Ninja = $command.Source }
    else { $Ninja = Join-Path (Split-Path $CMake) 'ninja.exe' }
}
if (!(Test-Path $Ninja)) { throw 'Ninja required. Pass -Ninja.' }
$python = (Get-Command python -ErrorAction Stop).Source
Invoke-Checked $python @((Join-Path $PSScriptRoot 'prepare.py'))
if ($Platform -in @('Windows','All')) {
    if (!$Cxx) { $Cxx = (Get-Command g++ -ErrorAction Stop).Source }
    $build = Join-Path $project 'Build/Stockfish/windows-x64'
    Invoke-Checked $CMake @('-S',$PSScriptRoot,'-B',$build,'-G','Ninja',"-DCMAKE_MAKE_PROGRAM=$Ninja",
        "-DCMAKE_CXX_COMPILER=$Cxx",'-DCMAKE_BUILD_TYPE=Release',"-DPython3_EXECUTABLE=$python")
    Invoke-Checked $CMake @('--build',$build,'--parallel',"$Jobs")
    $destination = Join-Path $project 'Assets/Plugins/Stockfish/Windows/x86_64'
    New-Item -ItemType Directory -Force $destination | Out-Null
    Copy-Item -LiteralPath (Join-Path $build 'stockfish_bridge.dll') -Destination $destination -Force
    $strip = Join-Path (Split-Path $Cxx) 'strip.exe'
    if (!(Test-Path $strip)) { throw 'MinGW strip.exe is required alongside g++.' }
    Invoke-Checked $strip @('--strip-unneeded',"$destination/stockfish_bridge.dll")
    Write-PluginMetadata "$destination/stockfish_bridge.dll" 'Win64' 'x86_64'
}
if ($Platform -in @('Android','All')) {
    if (!$Ndk -or !(Test-Path "$Ndk/build/cmake/android.toolchain.cmake")) { throw 'Android NDK r27+ required. Pass -Ndk.' }
    $revision = Get-Content "$Ndk/source.properties" | Select-String 'Pkg.Revision'
    if ($revision -notmatch '=\s*(\d+)\.' -or [int]$Matches[1] -lt 27) { throw 'Android NDK r27 or newer is required for flexible page sizes.' }
    Write-Host "Using $revision"
    $build = Join-Path $project "Build/Stockfish/android-$AndroidAbi"
    Invoke-Checked $CMake @('-S',$PSScriptRoot,'-B',$build,'-G','Ninja',"-DCMAKE_MAKE_PROGRAM=$Ninja",
        "-DCMAKE_TOOLCHAIN_FILE=$Ndk/build/cmake/android.toolchain.cmake","-DANDROID_ABI=$AndroidAbi",
        '-DANDROID_PLATFORM=android-26','-DANDROID_STL=c++_static','-DANDROID_SUPPORT_FLEXIBLE_PAGE_SIZES=ON',
        '-DCMAKE_BUILD_TYPE=Release',"-DPython3_EXECUTABLE=$python")
    Invoke-Checked $CMake @('--build',$build,'--parallel',"$Jobs")
    $destination = Join-Path $project "Assets/Plugins/Stockfish/Android/$AndroidAbi"
    New-Item -ItemType Directory -Force $destination | Out-Null
    Copy-Item -LiteralPath (Join-Path $build 'libstockfish_bridge.so') -Destination $destination -Force
    Invoke-Checked (Join-Path $Ndk 'toolchains/llvm/prebuilt/windows-x86_64/bin/llvm-strip.exe') @('--strip-unneeded',"$destination/libstockfish_bridge.so")
    $androidCpu = if ($AndroidAbi -eq 'arm64-v8a') { 'ARM64' } else { 'X86_64' }
    Write-PluginMetadata "$destination/libstockfish_bridge.so" 'Android' $androidCpu
    $readelf = Join-Path $Ndk 'toolchains/llvm/prebuilt/windows-x86_64/bin/llvm-readelf.exe'
    Invoke-Checked $readelf @('-lW',"$destination/libstockfish_bridge.so")
    Invoke-Checked $readelf @('-d',"$destination/libstockfish_bridge.so")
}
Write-Host 'Stockfish bridge build and plugin copy completed.'
