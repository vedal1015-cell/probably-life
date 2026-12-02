$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '环境.ps1')
$workspacePath = Split-Path -Parent $PSScriptRoot
$projectPath = Join-Path $PSScriptRoot 'ShelfLife\ShelfLife.csproj'
[xml]$project = Get-Content -Raw -LiteralPath $projectPath
$version = $project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw '版本号无效' }
$installSourcePath = Join-Path $workspacePath 'docs\INSTALL.md'
if (!(Test-Path -LiteralPath $installSourcePath -PathType Leaf)) { throw '缺少完整发布说明 docs/INSTALL.md。' }
& "$env:DOTNET_ROOT\dotnet.exe" build $projectPath -c Release --configfile (Join-Path $PSScriptRoot 'ShelfLife\NuGet.Config')
$buildExitCode = $LASTEXITCODE
if ($buildExitCode -ne 0) { throw "Mod 构建失败，退出码：$buildExitCode" }
& (Join-Path $PSScriptRoot '验证程序集.ps1')

$packageName = "ShelfLife-$version-待游戏验证"
$outputPath = Join-Path $workspacePath '已完成的mod文件'
$packagePath = Join-Path $outputPath $packageName
$archivePath = Join-Path $outputPath "$packageName.zip"
$sources = [ordered]@{
    'ProbablyLife.ShelfLife.dll' = Join-Path $PSScriptRoot 'ShelfLife\bin\Release\netstandard2.1\ProbablyLife.ShelfLife.dll'
    'manifest.xml' = Join-Path $PSScriptRoot 'ShelfLife\manifest.xml'
    '安装及规则说明.txt' = $installSourcePath
}
$allowedNames = @($sources.Keys)

function Assert-PackageDirectory {
    if (!(Test-Path -LiteralPath $packagePath)) { return }
    $directory = Get-Item -LiteralPath $packagePath -Force
    if (!$directory.PSIsContainer -or ($directory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "打包路径必须是普通目录：$packagePath。未删除或移动任何现有文件。"
    }
    $unexpected = @(Get-ChildItem -LiteralPath $packagePath -Force | Where-Object {
        $_.PSIsContainer -or ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -or
        $allowedNames -cnotcontains $_.Name
    })
    if ($unexpected.Count) {
        throw "打包目录中存在白名单外文件或目录：$($unexpected.Name -join '、')。请人工检查；脚本未删除或移动它们。"
    }
}

if (Test-Path -LiteralPath $outputPath) {
    $outputDirectory = Get-Item -LiteralPath $outputPath -Force
    if (!$outputDirectory.PSIsContainer -or ($outputDirectory.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "产物根路径必须是普通目录：$outputPath"
    }
}
if (Test-Path -LiteralPath $archivePath) {
    $oldArchive = Get-Item -LiteralPath $archivePath -Force
    if ($oldArchive.PSIsContainer -or ($oldArchive.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "ZIP 路径必须是普通文件：$archivePath"
    }
}
Assert-PackageDirectory
New-Item -ItemType Directory -Path $packagePath -Force | Out-Null
$sourceHashes = @{}
foreach ($name in $allowedNames) {
    $source = Get-Item -LiteralPath $sources[$name] -Force
    if ($source.PSIsContainer -or ($source.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw "打包源必须是普通文件：$($source.FullName)"
    }
    $destination = Join-Path $packagePath $name
    Copy-Item -LiteralPath $source.FullName -Destination $destination -Force
    $sourceHashes[$name] = (Get-FileHash -LiteralPath $source.FullName -Algorithm SHA256).Hash
    if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $sourceHashes[$name]) {
        throw "复制后文件 SHA256 不匹配：$name"
    }
}
Assert-PackageDirectory
if (@(Get-ChildItem -LiteralPath $packagePath -Force).Count -ne $allowedNames.Count) {
    throw '打包目录文件数不符合三文件白名单。'
}

if (Test-Path -LiteralPath $archivePath) {
    $stamp = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, [TimeZoneInfo]::FindSystemTimeZoneById('China Standard Time')).ToString('yyyyMMdd-HHmmssfff')
    $backupPath = Join-Path $workspacePath "历史记录备份\ShelfLife-$version-$stamp.zip"
    if (Test-Path -LiteralPath $backupPath) { throw "旧 ZIP 备份路径已存在，未覆盖：$backupPath" }
    Copy-Item -LiteralPath $archivePath -Destination $backupPath
    if ((Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash -ne
        (Get-FileHash -LiteralPath $backupPath -Algorithm SHA256).Hash) {
        throw '旧 ZIP 备份 SHA256 不匹配，未开始覆盖原 ZIP。'
    }
    Write-Output "已备份旧 ZIP：$backupPath"
}

# 显式写入三个文件，避免把产物目录中的其他内容递归收入 ZIP。
$archiveStream = [IO.File]::Open($archivePath, [IO.FileMode]::Create, [IO.FileAccess]::Write, [IO.FileShare]::None)
try {
    $archive = [IO.Compression.ZipArchive]::new($archiveStream, [IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        foreach ($name in $allowedNames) {
            $entry = $archive.CreateEntry("$packageName/$name", [IO.Compression.CompressionLevel]::Optimal)
            $entryStream = $entry.Open()
            try {
                $fileStream = [IO.File]::OpenRead((Join-Path $packagePath $name))
                try { $fileStream.CopyTo($entryStream) } finally { $fileStream.Dispose() }
            } finally { $entryStream.Dispose() }
        }
    } finally { $archive.Dispose() }
} finally { $archiveStream.Dispose() }

$archiveStream = [IO.File]::OpenRead($archivePath)
try {
    $archive = [IO.Compression.ZipArchive]::new($archiveStream, [IO.Compression.ZipArchiveMode]::Read, $true)
    try {
        $expectedEntries = @($allowedNames | ForEach-Object { "$packageName/$_" })
        if ($archive.Entries.Count -ne $expectedEntries.Count) { throw 'ZIP 文件数不符合三文件白名单。' }
        $seenEntries = @{}
        foreach ($entry in $archive.Entries) {
            if ($expectedEntries -cnotcontains $entry.FullName -or $seenEntries.ContainsKey($entry.FullName)) {
                throw "ZIP 中存在白名单外或重复项目：$($entry.FullName)"
            }
            $seenEntries[$entry.FullName] = $true
            $entryStream = $entry.Open()
            $sha256 = [Security.Cryptography.SHA256]::Create()
            try { $entryHash = [BitConverter]::ToString($sha256.ComputeHash($entryStream)).Replace('-', '') }
            finally { $sha256.Dispose(); $entryStream.Dispose() }
            if ($entryHash -ne $sourceHashes[$entry.Name]) { throw "ZIP 项目与源文件 SHA256 不匹配：$($entry.FullName)" }
        }
    } finally { $archive.Dispose() }
} finally { $archiveStream.Dispose() }

Write-Output 'PASS package directory/ZIP three-file allowlist; source, copied file and ZIP entry SHA256.'
foreach ($name in $allowedNames) {
    Write-Output "$($sourceHashes[$name])  $(Join-Path $packagePath $name)"
}
$archiveHash = (Get-FileHash -LiteralPath $archivePath -Algorithm SHA256).Hash
Write-Output "$archiveHash  $archivePath"
Write-Output '构建和打包仅写入工作区。未部署到游戏；产物待游戏内验证。'
