# API stub 契约测试：直接链接生产源码；不启动游戏，不验证 Unity/ES3/Harmony 实际绑定。
$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path $PSScriptRoot -Parent) '环境.ps1')
$testProjectPath = Join-Path $PSScriptRoot 'ShelfLife.IntegrationTests.csproj'
$testConfigPath = Join-Path $PSScriptRoot 'NuGet.Config'
$testLogPath = Join-Path $PSScriptRoot 'last-run.txt'
& "$env:DOTNET_ROOT\dotnet.exe" restore $testProjectPath --configfile $testConfigPath
if ($LASTEXITCODE -ne 0) { throw '离线还原失败。' }
& "$env:DOTNET_ROOT\dotnet.exe" run --project $testProjectPath --no-restore -c Release |
    Tee-Object -FilePath $testLogPath
if ($LASTEXITCODE -ne 0) { throw 'API stub 契约测试失败，见 last-run.txt。' }
