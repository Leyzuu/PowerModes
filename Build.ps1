#Requires -Version 5.1
[CmdletBinding()]
param(
    [switch]$Offline,
    [ValidateSet('All','App','Installer')][string]$Stage = 'All',
    [ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$SignerSha256
)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    if (!(Test-Path -LiteralPath $compiler)) { throw 'Windows x64 with the .NET Framework 4.x compiler is required.' }
    foreach ($folder in 'out','vendor') {
        if (!(Test-Path $folder)) { New-Item -ItemType Directory -Path $folder | Out-Null }
        if ((Get-Item $folder).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Refusing linked folder $folder" }
    }

    $dll = 'vendor\ExplorerTAP.dll'
    $expected = 'EE4051D9E1805DC9B940CAA77816423F9CBA31A9F9B5EA51DB840405D365D19C'
    if (!(Test-Path -LiteralPath $dll)) {
        if ($Offline) { throw "Missing $dll. See THIRD-PARTY.md." }
        & .\tools\Restore.ps1
    }
    if ((Get-FileHash -LiteralPath $dll).Hash -ne $expected) { throw 'Incorrect ExplorerTAP.dll. Build stopped.' }
    $common = @('/nologo','/optimize+','/warnaserror+','/platform:x64','/target:winexe','/win32icon:assets\PowerModes.ico','/reference:Microsoft.CSharp.dll')
    $app = 'out\PowerTray.exe'
    $setup = 'out\PowerModes-Setup-x64.exe'
    $sources = 'src\PowerTray.cs','src\Updates.cs','src\Resident.cs','src\Brightness.cs','src\Dimming.cs','src\LaptopPower.cs','src\PanelLight.cs','src\Displays.cs','src\ManageDisplays.cs','src\TaskbarStyles.cs','src\Preferences.cs'
    if ($Stage -eq 'Installer') {
        if (!$SignerSha256) { throw 'Installer-only packaging requires the approved signer certificate SHA-256.' }
        & .\tools\CheckSignature.ps1 -Path $app -SignerSha256 $SignerSha256
    } else {
        if ($SignerSha256) { throw 'Use -Stage Installer to package an already signed app.' }
        & $compiler @common /main:Resident /r:System.Runtime.Serialization.dll /reference:System.Management.dll "/out:$app" /resource:assets\Pulse16.png,Pulse16.png /resource:assets\Pulse48.png,Pulse48.png @sources
        if ($LASTEXITCODE) { throw 'App compilation failed' }
    }
    Copy-Item -LiteralPath $dll,'assets\PowerModes.ico' -Destination out -Force
    if ($Stage -eq 'App') { Get-FileHash $app; return }
    $assets = $app,$dll,'assets\PowerModes.ico','assets\Pulse48.png','LICENSE','THIRD-PARTY.md','README.md','PRIVACY.md'
    $resources = foreach ($path in $assets) { "/resource:$path,$([IO.Path]::GetFileName($path))" }
    & $compiler @common "/out:$setup" src\Setup.cs @resources
    if ($LASTEXITCODE) { throw 'Setup compilation failed' }
    Get-FileHash $app,$setup | Format-List Path,Hash
} finally {
    Pop-Location
}
