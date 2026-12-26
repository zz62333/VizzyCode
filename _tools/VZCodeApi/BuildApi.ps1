[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$UnityEditor
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\..')).Path
$data = Join-Path $UnityEditor 'Data'
$compiler = Join-Path $data 'DotNetSdkRoslyn\csc.dll'
$framework = Join-Path $data 'UnityReferenceAssemblies\unity-4.8-api'
$modApi = Join-Path $root 'Assets\ModTools\Assemblies\EditorAssemblies'
$references = @(
    (Join-Path $framework 'mscorlib.dll')
    (Join-Path $framework 'System.dll')
    (Join-Path $framework 'System.Core.dll')
    (Join-Path $framework 'Facades\netstandard.dll')
    (Join-Path $data 'Managed\UnityEngine\UnityEngine.CoreModule.dll')
    (Join-Path $modApi 'ModApi.Core.dll')
    (Join-Path $modApi 'ModApi.dll')
)
foreach ($file in @($compiler) + $references) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "Missing $file. Check -UnityEditor and the ModTools setup in BUILDING.md."
    }
}

# Keep the installed plugin intact until the developer chooses to replace it.
$output = Join-Path $root '_build\api\VZCodeApi.dll'
[void][System.IO.Directory]::CreateDirectory((Split-Path -Parent $output))
$refs = $references | ForEach-Object { "-r:$_" }
$source = Join-Path $PSScriptRoot 'Vz.cs'
& dotnet $compiler -noconfig -nologo -nostdlib+ -target:library -langversion:9.0 -debug- "-out:$output" @refs $source
if ($LASTEXITCODE -ne 0) {
    throw "VZCodeApi compilation failed (exit code $LASTEXITCODE)."
}
Write-Output $output
