param(
    [string[]]$Types = @('FoodItemDirectory','FoodItemHelper','MachineFridge','ModHook','RichTextBuilder','GameItem','TagState','TagSystem','GameManager'),
    [string]$Output = '原生食物与物品接口.txt'
)
$ErrorActionPreference = 'Stop'
$managedPath = 'D:\Program Files (x86)\Steam\steamapps\common\Probably Stolen\Probably Stolen_Data\Managed'
Add-Type -LiteralPath (Join-Path $managedPath 'Unity.Burst.Cecil.dll')
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Join-Path $managedPath 'Assembly-CSharp.dll'))
$result = [System.Collections.Generic.List[string]]::new()
function Inspect-Type($type) {
    $result.Add("TYPE $($type.FullName) : $($type.BaseType)")
    foreach ($field in $type.Fields) { $result.Add("FIELD $($field.Attributes) $($field.FullName) = $($field.Constant)") }
    foreach ($property in $type.Properties) { $result.Add("PROPERTY $($property.FullName)") }
    foreach ($method in $type.Methods) {
        $result.Add("METHOD $($method.Attributes) $($method.FullName)")
        if ($method.HasBody) {
            foreach ($variable in $method.Body.Variables) { $result.Add("  LOCAL $($variable.Index) $($variable.VariableType)") }
            foreach ($instruction in $method.Body.Instructions) { $result.Add("  $instruction") }
        }
    }
    foreach ($nested in $type.NestedTypes) { Inspect-Type $nested }
}
foreach ($type in $assembly.MainModule.Types) {
    if ($Types -contains $type.Name -or $Types -contains $type.FullName) { Inspect-Type $type }
}
$outputPath = Join-Path $PSScriptRoot '检查资料'
New-Item -ItemType Directory -Path $outputPath -Force | Out-Null
$filePath = Join-Path $outputPath $Output
$result | Set-Content -LiteralPath $filePath -Encoding utf8
Write-Output $filePath
$assembly.Dispose()
