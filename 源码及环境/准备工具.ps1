param([switch]$Download)
$ErrorActionPreference = 'Stop'
$toolsPath = Join-Path $PSScriptRoot '工具'
$downloadPath = Join-Path $toolsPath '下载'
$sdkPath = Join-Path $toolsPath 'dotnet'
New-Item -ItemType Directory -Path $downloadPath,$sdkPath -Force | Out-Null
if ($Download) {
    $metadataUrl = 'https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json'
    $metadata = Invoke-RestMethod -Uri $metadataUrl
    $release = $metadata.releases | Where-Object { $_.sdk } | Select-Object -First 1
    $sdkFile = $release.sdk.files | Where-Object { $_.rid -eq 'win-x64' -and $_.name -like '*.zip' } | Select-Object -First 1
    if (!$sdkFile -or !$sdkFile.hash) { throw '没有找到官方 Windows x64 SDK 或校验值。' }
    $archivePath = Join-Path $downloadPath ($sdkFile.url.Split('/')[-1])
    if (!(Test-Path -LiteralPath $archivePath)) {
        Invoke-WebRequest -Uri $sdkFile.url -OutFile $archivePath
    }
    $actualHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA512).Hash
    if ($actualHash -ne $sdkFile.hash) { throw 'SDK SHA512 校验失败。' }
    [ordered]@{version=$release.sdk.version;url=$sdkFile.url;sha512=$actualHash;metadata=$metadataUrl} |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $downloadPath 'dotnet-source.json') -Encoding utf8
    Expand-Archive -LiteralPath $archivePath -DestinationPath $sdkPath -Force
}
$dotnetPath = Join-Path $sdkPath 'dotnet.exe'
if (!(Test-Path -LiteralPath $dotnetPath)) { throw 'SDK 尚未下载。请运行 .\准备工具.ps1 -Download。' }
$env:DOTNET_ROOT = $sdkPath
$env:DOTNET_CLI_HOME = Join-Path $toolsPath 'dotnet-home'
$env:NUGET_PACKAGES = Join-Path $toolsPath 'nuget-packages'
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = '1'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'
& $dotnetPath --info
