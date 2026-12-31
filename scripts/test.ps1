[CmdletBinding()]
param(
    [string]$OutDir = "$PSScriptRoot\..\dist",
    [string]$Runtime = "",
    [switch]$UI,
    [switch]$Screenshots,
    [switch]$Media
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$tests = Join-Path $root 'tests'

function Invoke-PythonTest([string]$File) {
    & python -X utf8 (Join-Path $tests $File)
    if ($LASTEXITCODE -ne 0) { throw "Test failed in $File" }
}

function Test-CoreLayers {
    # A standalone compile prevents accidental dependencies on the desktop or runtime.
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $flags = @(
        '/nologo', '/codepage:65001', '/target:library', '/langversion:5',
        '/r:System.Web.Extensions.dll', '/r:System.Core.dll'
    )
    foreach ($layer in 'Domain', 'Contracts', 'Application') {
        $flags += (Get-ChildItem -LiteralPath "$root\src\$layer" -Filter '*.cs' -Recurse -File).FullName
        & $compiler "/out:$OutDir\$layer.check.dll" @flags
        if ($LASTEXITCODE -ne 0) { throw "Check dependencies in $layer" }
    }
    Write-Host 'PASS core layers compile independently of WPF and infrastructure'
}

New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$OutDir = (Resolve-Path -LiteralPath $OutDir).Path
Test-CoreLayers
Invoke-PythonTest 'locales_test.py'

& "$root\build.ps1" -Check "$tests\desktop\Interface.cs" -OutDir $OutDir -Runtime $Runtime
$qaFlags = @()
if ($Screenshots) { $qaFlags += '--screenshots' }
elseif (-not $UI) { $qaFlags += '--policy' }
& "$OutDir\QA.exe" @qaFlags
if ($LASTEXITCODE -ne 0) { throw 'Desktop checks failed' }

Invoke-PythonTest 'worker\options_test.py'
Invoke-PythonTest 'worker\ranges_test.py'
Invoke-PythonTest 'worker\resume_test.py'
if ($Media) { Invoke-PythonTest 'worker\smoke_test.py' }
