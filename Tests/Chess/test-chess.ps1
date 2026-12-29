param([string]$Framework = 'net10.0', [switch]$Quick, [switch]$Engine)
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$testDirectory = Join-Path $project 'Build/Chess/ManagedTests'
New-Item -ItemType Directory -Force $testDirectory | Out-Null
$source = [System.Security.SecurityElement]::Escape($project.Replace('\','/'))
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>$Framework</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems><Nullable>disable</Nullable></PropertyGroup>
  <ItemGroup>
    <Compile Include="$source/Assets/Chess/Core/*.cs" />
    <Compile Include="$source/Assets/Chess/Tests/Editor/RulesChecks.cs" />
    <Compile Include="$source/Assets/Chess/Tests/Editor/SessionChecks.cs" />
    <Compile Include="$source/Assets/Chess/Opponent/*.cs" />
    <Compile Include="$source/Assets/Stockfish/Runtime/*.cs" />
    <Compile Include="$source/Tests/Chess/EngineChecks.cs" />
    <Compile Include="$source/Tests/Chess/Program.cs" />
    <None Include="$source/Assets/Plugins/Stockfish/Windows/x86_64/stockfish_bridge.dll" Link="stockfish_bridge.dll" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
"@ | Set-Content (Join-Path $testDirectory 'ChessTests.csproj') -Encoding UTF8
$extra = @()
if ($Quick) { $extra += '--quick' }
if ($Engine) { $extra += '--engine' }
dotnet build (Join-Path $testDirectory 'ChessTests.csproj') --configuration Release --nologo
if ($LASTEXITCODE -ne 0) { throw 'Chess test compilation failed.' }
dotnet (Join-Path $testDirectory "bin/Release/$Framework/ChessTests.dll") @extra
if ($LASTEXITCODE -ne 0) { throw "Chess tests failed: $LASTEXITCODE" }
