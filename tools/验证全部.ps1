# 一次运行全部现有自动化验证；不部署、不启动游戏、不改真实存档。
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$workspacePath = Split-Path -Parent $PSScriptRoot
$sourcePath = Join-Path $workspacePath '源码及环境'
$chinaTimeZone = [TimeZoneInfo]::FindSystemTimeZoneById('China Standard Time')
$startedAt = [TimeZoneInfo]::ConvertTime([DateTimeOffset]::UtcNow, $chinaTimeZone)
$recordPath = Join-Path $workspacePath ("历史记录备份\{0}_全量验证" -f $startedAt.ToString('yyyyMMdd-HHmmssfff'))
if (Test-Path -LiteralPath $recordPath) { throw "验证记录路径已存在，未覆盖：$recordPath" }
New-Item -ItemType Directory -Path $recordPath | Out-Null
$steps = [Collections.Generic.List[object]]::new()
$summary = [ordered]@{
    schemaVersion = 1
    timezone = 'Asia/Shanghai'
    startedAt = $startedAt.ToString('o')
    finishedAt = $null
    status = 'running'
    exitCode = $null
    validationScope = '纯规则 + API 替身契约 + Release 编译 + 程序集静态检查 + 发布包白名单与 SHA256'
    realGameValidated = $false
    gameDirectoryWritten = $false
    workspace = $workspacePath
    recordDirectory = $recordPath
    failedOperation = $null
    error = $null
    steps = @()
    artifacts = @()
}
$currentOperation = '加载便携环境'
$runExitCode = 1

function Invoke-LoggedStep {
    param(
        [Parameter(Mandatory)][string]$Name,
        [Parameter(Mandatory)][string]$Command,
        [Parameter(Mandatory)][string[]]$Arguments,
        [ValidateSet('', 'scenarios', 'contracts', 'build')][string]$StatisticsKind = ''
    )
    $script:currentOperation = $Name
    $logPath = Join-Path $recordPath "$Name.log"
    $stepStartedAt = [TimeZoneInfo]::ConvertTime([DateTimeOffset]::UtcNow, $chinaTimeZone)
    $result = [ordered]@{
        name = $Name
        command = $Command
        arguments = $Arguments
        startedAt = $stepStartedAt.ToString('o')
        finishedAt = $null
        status = 'running'
        exitCode = $null
        statistics = $null
        log = $logPath
        error = $null
    }
    Write-Output "开始 $Name；日志：$logPath"
    try {
        & $Command @Arguments 2>&1 | Tee-Object -FilePath $logPath
        $commandExitCode = $LASTEXITCODE
        $result.exitCode = $commandExitCode
        if ($commandExitCode -ne 0) { throw "$Name 失败，退出码：$commandExitCode" }
        $logText = Get-Content -Raw -LiteralPath $logPath
        if ($StatisticsKind -in @('scenarios', 'contracts')) {
            $pattern = '(?m)^\s*(\d+)/(\d+) ' + $StatisticsKind + ' passed;\s*(\d+) assertions;\s*(\d+) failures\.'
            $match = [regex]::Match($logText, $pattern)
            if (!$match.Success) { throw "$Name 未输出完整测试统计，请检查日志。" }
            $result.statistics = [ordered]@{
                passed = [int]$match.Groups[1].Value
                total = [int]$match.Groups[2].Value
                assertions = [int]$match.Groups[3].Value
                failures = [int]$match.Groups[4].Value
            }
            if ($result.statistics.failures -ne 0 -or $result.statistics.passed -ne $result.statistics.total) {
                throw "$Name 测试统计未全部通过。"
            }
        } elseif ($StatisticsKind -eq 'build') {
            $match = [regex]::Match($logText, 'PASS (\d+) Harmony targets;')
            if (!$match.Success -or $logText -notmatch 'PASS package directory/ZIP three-file allowlist;') {
                throw "$Name 缺少程序集或发布包验证成功记录，请检查日志。"
            }
            $result.statistics = [ordered]@{
                harmonyTargets = [int]$match.Groups[1].Value
                packageFiles = 3
                zipFiles = 3
                sourceAndZipHashesVerified = $true
            }
        }
        $result.status = 'passed'
        Write-Output "完成 $Name；退出码：$commandExitCode"
    } catch {
        if ($null -eq $result.exitCode) { $result.exitCode = 1 }
        $result.status = 'failed'
        $result.error = $_.Exception.Message
        Add-Content -LiteralPath $logPath -Encoding utf8 -Value ("ERROR: {0}" -f $_.Exception.Message)
        throw
    } finally {
        $result.finishedAt = ([TimeZoneInfo]::ConvertTime([DateTimeOffset]::UtcNow, $chinaTimeZone)).ToString('o')
        $steps.Add([pscustomobject]$result)
    }
}

try {
    . (Join-Path $sourcePath '环境.ps1')
    $dotnetPath = Join-Path $env:DOTNET_ROOT 'dotnet.exe'
    if (!(Test-Path -LiteralPath $dotnetPath -PathType Leaf)) { throw "便携 dotnet 不存在：$dotnetPath" }
    $powerShellPath = (Get-Process -Id $PID).Path
    $ruleProjectPath = Join-Path $sourcePath 'ShelfLife.Tests\ShelfLife.Tests.csproj'
    $ruleConfigPath = Join-Path $sourcePath 'ShelfLife.Tests\NuGet.Config'
    Invoke-LoggedStep -Name '01-纯规则还原' -Command $dotnetPath -Arguments @(
        'restore', $ruleProjectPath, '--configfile', $ruleConfigPath
    )
    Invoke-LoggedStep -Name '02-纯规则测试' -Command $dotnetPath -Arguments @(
        'run', '--project', $ruleProjectPath, '--no-restore', '-c', 'Release'
    ) -StatisticsKind 'scenarios'
    Invoke-LoggedStep -Name '03-API契约测试' -Command $powerShellPath -Arguments @(
        '-NoProfile', '-NonInteractive', '-File', (Join-Path $sourcePath 'ShelfLife.IntegrationTests\运行契约测试.ps1')
    ) -StatisticsKind 'contracts'
    # 构建脚本已经依次调用静态检查、打包和 ZIP 核验，不重复运行静态检查。
    Invoke-LoggedStep -Name '04-Release与静态检查及打包' -Command $powerShellPath -Arguments @(
        '-NoProfile', '-NonInteractive', '-File', (Join-Path $sourcePath '构建并打包.ps1')
    ) -StatisticsKind 'build'

    $currentOperation = '记录最终产物'
    [xml]$project = Get-Content -Raw -LiteralPath (Join-Path $sourcePath 'ShelfLife\ShelfLife.csproj')
    $version = $project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
    $packageName = "ShelfLife-$version-待游戏验证"
    $outputPath = Join-Path $workspacePath '已完成的mod文件'
    $packagePath = Join-Path $outputPath $packageName
    $artifactPaths = @(
        (Join-Path $packagePath 'ProbablyLife.ShelfLife.dll'),
        (Join-Path $packagePath 'manifest.xml'),
        (Join-Path $packagePath '安装及规则说明.txt'),
        (Join-Path $outputPath "$packageName.zip")
    )
    $summary.artifacts = @($artifactPaths | ForEach-Object {
        $file = Get-Item -LiteralPath $_
        [pscustomobject]@{
            path = $file.FullName
            bytes = $file.Length
            sha256 = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash
        }
    })
    $summary.artifacts | Export-Csv -LiteralPath (Join-Path $recordPath 'artifacts.csv') -NoTypeInformation -Encoding utf8
    $summary.artifacts | Format-Table -AutoSize | Out-String -Width 240 |
        Tee-Object -FilePath (Join-Path $recordPath 'artifacts.log') | Write-Output
    $summary.status = 'passed'
    $runExitCode = 0
} catch {
    $summary.status = 'failed'
    $summary.failedOperation = $currentOperation
    $summary.error = $_.Exception.Message
    $failureRecord = "失败环节：$currentOperation`n$($_.Exception.Message)"
    $failureRecord | Set-Content -LiteralPath (Join-Path $recordPath 'failure.log') -Encoding utf8
    Write-Output $failureRecord
} finally {
    $summary.exitCode = $runExitCode
    $summary.finishedAt = ([TimeZoneInfo]::ConvertTime([DateTimeOffset]::UtcNow, $chinaTimeZone)).ToString('o')
    $summary.steps = @($steps.ToArray())
    $summary | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $recordPath 'summary.json') -Encoding utf8
    Write-Output "验证记录：$recordPath"
    Write-Output "验证状态：$($summary.status)；退出码：$runExitCode；待游戏内验证。"
}
exit $runExitCode
