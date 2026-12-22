param([string]$Target = 'TrayVista.exe', [switch]$Tests, [switch]$Gallery, [switch]$UiTests)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $fx=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
    $sdk=(dotnet --list-sdks | Select-Object -Last 1)
    if ($sdk -notmatch '^(\S+) \[(.*)\]') { throw 'Build requires the .NET 8+ SDK.' }
    $csc=Join-Path (Join-Path $Matches[2] $Matches[1]) 'Roslyn\bincore\csc.dll'
    $flags=@('/noconfig','/nologo','/nostdlib+','/utf8output','/langversion:latest','/target:winexe','/platform:x64','/optimize+','/deterministic+','/codepage:65001')
    $refs=@('mscorlib','System','System.Core','System.Drawing','System.Xml','System.Windows.Forms','Microsoft.CSharp','System.Web.Extensions','System.Xaml','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase')
    $refs += @('WPF\UIAutomationClient','WPF\UIAutomationTypes')
    foreach ($name in $refs) { $flags += "/reference:$fx\$name.dll" }
    $common=@('Core.cs','TrayLayout.cs','Inspector.cs')
    $panel=@('App.cs','Panel.cs','Strings.cs','Channel.cs')
    if ($Tests) {
        dotnet $csc @flags /target:exe /out:..\QA\CoreTests.exe @common ..\QA\CoreTests.cs
        if ($LASTEXITCODE -ne 0) { throw 'Test build failed.' }
        & ..\QA\CoreTests.exe
        if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
        return
    }
    dotnet $csc @flags /out:MakeIcon.exe MakeIcon.cs
    if ($LASTEXITCODE -ne 0) { throw 'Icon build failed.' }
    $icon=Start-Process -FilePath (Join-Path $PSScriptRoot 'MakeIcon.exe') -PassThru -Wait -WindowStyle Hidden
    if ($icon.ExitCode -ne 0) { throw 'Logo rendering failed.' }
    foreach ($name in @('Logo.ico','Opening.ico','Logo.xaml','Artwork.xaml','Main.xaml')) { $flags+="/resource:$name,$name" }
    if ($Gallery) {
        dotnet $csc @flags /target:exe /out:..\QA\Gallery.exe /main:Gallery /win32manifest:app.manifest @common @panel ..\QA\ControlTests.cs ..\QA\Gallery.cs
        if ($LASTEXITCODE -ne 0) { throw 'Gallery build failed.' }
        & ..\QA\Gallery.exe
        if ($LASTEXITCODE -ne 0) { throw 'Gallery generation failed.' }
        return
    }
    if ($UiTests) {
        dotnet $csc @flags /target:exe /out:..\QA\ControlTests.exe /main:ControlTests /win32manifest:app.manifest @common @panel ..\QA\ControlTests.cs
        if ($LASTEXITCODE -ne 0) { throw 'UI test build failed.' }
        & ..\QA\ControlTests.exe
        if ($LASTEXITCODE -ne 0) { throw 'UI tests failed.' }
        return
    }
    dotnet $csc @flags "/out:$Target" /win32manifest:app.manifest /win32icon:Logo.ico @common @panel Setup.cs Host.cs
    if ($LASTEXITCODE -ne 0) { throw 'Application build failed.' }
} finally { Pop-Location }
