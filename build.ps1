param([string]$OutDir = "$PSScriptRoot\dist", [string]$Check = "", [string]$Runtime = "")
$ErrorActionPreference = "Stop"
$fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$deps = @(
  @('engine.whl', 'https://files.pythonhosted.org/packages/c8/b0/648ddb4e9c0a03af66f85e363f8034def1ca281c48e73118238e00676299/yt_dlp-2026.12.12-py3-none-any.whl','76b13e5485f34841bf10807be1103bb9d8e0551c0aef9aedbfd0e8eb69d9d974'),
  @('ejs.whl','https://files.pythonhosted.org/packages/96/5b/283da7401a1450e3da44781dc95c6877ffb66769094e4cccf2a3f5443a66/yt_dlp_ejs-0.9.0-py3-none-any.whl','26645e3c6ef8cf9fe1ecd99fbbc56c4e2571ee00d0e405bf042b8ceeed55659b')
)
[System.Net.ServicePointManager]::SecurityProtocol = [System.Net.SecurityProtocolType]::Tls12
New-Item -Path $OutDir -ItemType Directory -Force | Out-Null
$OutDir=(Resolve-Path -LiteralPath $OutDir).Path
if ($Runtime) { $Runtime=(Resolve-Path -LiteralPath $Runtime).Path }
if ($Check) { $Check=(Resolve-Path -LiteralPath $Check).Path }
Push-Location -LiteralPath (Join-Path $PSScriptRoot 'src')
try {
    foreach ($dep in $deps) {
        if (!(Test-Path -LiteralPath $dep[0])) { Invoke-WebRequest -UseBasicParsing -Uri $dep[1] -OutFile $dep[0] }
        if ((Get-FileHash -Algorithm SHA256 -LiteralPath $dep[0]).Hash -ne $dep[2]) {throw "Hash mismatch in $($dep[0])"}
    }
    $flags = @('/nologo','/codepage:65001','/optimize+','/platform:x64','/win32icon:logo.ico','/win32manifest:Streamlet.manifest',
        "/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationFramework.dll","/r:$fx\WPF\PresentationCore.dll",
        '/r:System.IO.Compression.dll','/r:Microsoft.VisualBasic.dll','/r:System.Xaml.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll','/r:System.Core.dll','/r:System.Drawing.dll',
        '/resource:logo.ico,logo.ico','/resource:Theme.xaml,Theme.xaml','/resource:worker.py,worker.py','/resource:segments.py,segments.py',
        '/resource:range_plan.py,range_plan.py','/resource:range_cache.py,range_cache.py',
        '/resource:range_http.py,range_http.py','/resource:range_transfer.py,range_transfer.py',
        '/resource:localize.py,localize.py','/resource:locales\zh-CN.json,zh-CN.json',
        '/resource:locales\zh-TW.json,zh-TW.json','/resource:locales\en.json,en.json',
        '/resource:engine.whl,engine.whl','/resource:ejs.whl,ejs.whl')
    $edition="Lite"
    if ($Runtime) { $edition="Full"; $flags += @('/define:FULL',"/resource:$Runtime,runtime.zip") }
    if ($Check) { $flags += @('/target:exe','/main:Streamlet.QA',"/out:$OutDir\QA.exe") }
    else { $flags += @('/target:winexe',"/out:$OutDir\Streamlet-2.3.0-$edition.exe") }
    $flags += @('Locale.cs','Engine.cs','Runner.cs','Models.cs','QueuePolicy.cs','LibraryStore.cs','UI.cs','Jobs.cs','Screens.cs','Design.cs','Transfers.cs','Cleanup.cs')
    if ($Check) { $flags += $Check }
    & "$fx\csc.exe" @flags
    if ($LASTEXITCODE -ne 0) {throw 'Build failed'}
} finally {Pop-Location}
