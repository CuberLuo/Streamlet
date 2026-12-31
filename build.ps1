[CmdletBinding()]
param(
    [string]$OutDir = "$PSScriptRoot\dist",
    [string]$Check = "",
    [string]$Runtime = ""
)

$ErrorActionPreference = 'Stop'
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$source = Join-Path $PSScriptRoot 'src'
$assets = Join-Path $source 'Desktop\Assets'
$vendor = Join-Path $PSScriptRoot 'vendor'
$dependencies = @(
    @('engine.whl', 'https://files.pythonhosted.org/packages/c8/b0/648ddb4e9c0a03af66f85e363f8034def1ca281c48e73118238e00676299/yt_dlp-2026.12.12-py3-none-any.whl', '76b13e5485f34841bf10807be1103bb9d8e0551c0aef9aedbfd0e8eb69d9d974'),
    @('ejs.whl', 'https://files.pythonhosted.org/packages/96/5b/283da7401a1450e3da44781dc95c6877ffb66769094e4cccf2a3f5443a66/yt_dlp_ejs-0.9.0-py3-none-any.whl', '26645e3c6ef8cf9fe1ecd99fbbc56c4e2571ee00d0e405bf042b8ceeed55659b')
)

function Get-VerifiedWheel([string]$Name, [string]$Url, [string]$Sha256) {
    $destination = Join-Path $vendor $Name
    if (Test-Path -LiteralPath $destination -PathType Leaf) {
        if ((Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -ne $Sha256) {
            throw "Hash mismatch in $destination. Remove the cached wheel and retry."
        }
        return $destination
    }

    $temporary = Join-Path $vendor ([IO.Path]::GetRandomFileName())
    try {
        Invoke-WebRequest -UseBasicParsing -Uri $Url -OutFile $temporary
        if ((Get-FileHash -LiteralPath $temporary -Algorithm SHA256).Hash -ne $Sha256) {
            throw "Hash mismatch downloading $Name"
        }
        Move-Item -LiteralPath $temporary -Destination $destination
        return $destination
    } finally {
        if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary }
    }
}

function Get-ReleaseVersion {
    $buildInfo = Get-Content -LiteralPath "$source\Properties\BuildInfo.cs" -Raw
    if ($buildInfo -notmatch 'const string Release = "(\d+\.\d+\.\d+)"') {
        throw 'Missing release number in BuildInfo.cs'
    }
    $version = $Matches[1]
    $manifest = [xml](Get-Content -LiteralPath "$assets\Streamlet.manifest" -Raw)
    if ($manifest.assembly.assemblyIdentity.version -ne "$version.0") {
        throw 'Streamlet.manifest and BuildInfo.cs disagree on the release number.'
    }
    return $version
}

$version = Get-ReleaseVersion
New-Item -ItemType Directory -Path $OutDir, $vendor -Force | Out-Null
$OutDir = (Resolve-Path -LiteralPath $OutDir).Path
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$flags = @(
    '/nologo', '/codepage:65001', '/optimize+', '/platform:x64', '/langversion:5',
    "/win32icon:$assets\logo.ico", "/win32manifest:$assets\Streamlet.manifest",
    "/r:$fx\WPF\WindowsBase.dll", "/r:$fx\WPF\PresentationFramework.dll", "/r:$fx\WPF\PresentationCore.dll",
    '/r:System.IO.Compression.dll', '/r:Microsoft.VisualBasic.dll', '/r:System.Xaml.dll',
    '/r:System.Windows.Forms.dll', '/r:System.Web.Extensions.dll', '/r:System.Core.dll', '/r:System.Drawing.dll'
)

# Keep flat resource names for both the WPF loader and the isolated Python runtime.
$resources = @("$assets\logo.ico", "$assets\Theme.xaml")
$resources += (Get-ChildItem -LiteralPath "$source\worker" -File -Filter '*.py' | Sort-Object Name).FullName
$resources += (Get-ChildItem -LiteralPath "$source\locales" -File -Filter '*.json' | Sort-Object Name).FullName
foreach ($dependency in $dependencies) {
    $resources += Get-VerifiedWheel @dependency
}

$edition = 'Lite'
if ($Runtime) {
    $edition = 'Full'
    $archive = (Resolve-Path -LiteralPath $Runtime).Path
    $flags += '/define:FULL'
}
if ($Check) {
    $testEntry = Get-Item -LiteralPath $Check
    $flags += @('/target:exe', '/main:Streamlet.QA', "/out:$OutDir\QA.exe")
    $flags += (Get-ChildItem -LiteralPath $testEntry.DirectoryName -Filter '*.cs' -File | Sort-Object Name).FullName
} else {
    $flags += @('/target:winexe', "/out:$OutDir\Streamlet-$version-$edition.exe")
}
$flags += (Get-ChildItem -LiteralPath $source -Recurse -Filter '*.cs' -File | Sort-Object FullName).FullName
# csc treats commas as separators in /resource, even inside a checkout path.
Push-Location -LiteralPath $PSScriptRoot
try {
    foreach ($file in $resources) {
        $relative = Resolve-Path -LiteralPath $file -Relative
        $flags += "/resource:$relative,$([IO.Path]::GetFileName($file))"
    }
    if ($Runtime) {
        $relative = Resolve-Path -LiteralPath $archive -Relative
        $flags += "/resource:$relative,runtime.zip"
    }
    & "$fx\csc.exe" @flags
    if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
} finally {
    Pop-Location
}
