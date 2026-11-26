param([string]$Framework = 'net10.0')
$ErrorActionPreference = 'Stop'
$project = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$testDirectory = Join-Path $project 'Build/Stockfish/ManagedTests'
New-Item -ItemType Directory -Force $testDirectory | Out-Null
$source = [System.Security.SecurityElement]::Escape($project.Replace('\','/'))
@"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>$Framework</TargetFramework><EnableDefaultCompileItems>false</EnableDefaultCompileItems><Nullable>disable</Nullable></PropertyGroup>
  <ItemGroup>
    <Compile Include="$source/Assets/Stockfish/Runtime/*.cs" />
    <Compile Include="$source/Native/Stockfish/ManagedTests/Program.cs" />
    <None Include="$source/Assets/Plugins/Stockfish/Windows/x86_64/stockfish_bridge.dll" Link="stockfish_bridge.dll" CopyToOutputDirectory="PreserveNewest" />
  </ItemGroup>
</Project>
"@ | Set-Content (Join-Path $testDirectory 'ManagedTests.csproj') -Encoding UTF8
dotnet run --project (Join-Path $testDirectory 'ManagedTests.csproj') --configuration Release
if ($LASTEXITCODE -ne 0) { throw "Managed tests failed: $LASTEXITCODE" }
