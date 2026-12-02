$ErrorActionPreference = 'Stop'
$managedPath = 'D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed'
Add-Type -LiteralPath (Join-Path $managedPath 'Unity.Burst.Cecil.dll')
$game = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $managedPath 'Assembly-CSharp.dll'))
$modPath = Join-Path $PSScriptRoot 'ShelfLife\bin\Release\netstandard2.1\ProbablyLife.ShelfLife.dll'
$mod = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($modPath)
$count = 0
foreach ($type in $mod.MainModule.Types) {
    foreach ($attribute in $type.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'HarmonyLib.HarmonyPatch' }) {
        $argsList = $attribute.ConstructorArguments
        $targetTypeName = $argsList[0].Value.FullName
        $targetName = $argsList[1].Value
        $target = $game.MainModule.Types | Where-Object FullName -EQ $targetTypeName
        $methods = @($target.Methods | Where-Object Name -EQ $targetName)
        if ($argsList.Count -gt 2) {
            $parameterNames = @($argsList[2].Value | ForEach-Object { $_.Value.FullName })
            $methods = @($methods | Where-Object { (@($_.Parameters | ForEach-Object { $_.ParameterType.FullName }) -join '|') -eq ($parameterNames -join '|') })
        }
        if ($methods.Count -ne 1) { throw "Harmony 目标不存在或不唯一：$targetTypeName.$targetName ($($methods.Count))" }
        $method = $methods[0]
        foreach ($patch in $type.Methods | Where-Object Name -In @('Prefix','Postfix')) {
            foreach ($parameter in $patch.Parameters) {
                if ($parameter.Name -notlike '__*' -and !($method.Parameters.Name -contains $parameter.Name)) {
                    throw "Harmony 注入参数不存在：$($type.Name).$($parameter.Name)"
                }
            }
        }
        Write-Output "PASS Harmony target: $targetTypeName.$targetName"
        $count++
    }
}
function Find-ExecutableReferences($types) {
    foreach ($type in $types) {
        foreach ($method in $type.Methods) {
            if (!$method.HasBody) { continue }
            foreach ($instruction in $method.Body.Instructions) {
                $operand = $instruction.Operand
                if ($operand -is [Mono.Cecil.MemberReference] -and $operand.DeclaringType -and
                    $operand.DeclaringType.Namespace -match '^System\.(IO|Net|Reflection|Diagnostics|Threading)(\.|$)') {
                    $operand.FullName
                }
            }
        }
        Find-ExecutableReferences $type.NestedTypes
    }
}
$forbiddenRefs = @(Find-ExecutableReferences $mod.MainModule.Types)
if ($forbiddenRefs.Count) { throw "空能力声明中存在应人工检查的引用：$($forbiddenRefs.FullName -join ', ')" }
[xml]$manifest = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'ShelfLife\manifest.xml')
if ($manifest.Manifest.Assemblies.Assembly -ne 'ProbablyLife.ShelfLife.dll') { throw '清单程序集不匹配' }
if ($manifest.Manifest.ID -notmatch '^[A-Za-z0-9_-][A-Za-z0-9_.-]{0,63}$') { throw '清单 ID 无效' }
Write-Output "PASS $count Harmony targets; empty-capability reference check; manifest assembly/ID."
Write-Output '此为静态检查，不替代游戏内 mod-scan 或实际游玩验证。'
$game.Dispose()
$mod.Dispose()
