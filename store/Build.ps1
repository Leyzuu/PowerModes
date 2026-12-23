#Requires -Version 5.1
param(
    [string]$MakeAppx = 'MakeAppx.exe',
    [string]$IdentityName, [string]$Publisher, [string]$PublisherDisplayName,
    [string]$DisplayName = 'Power Modes'
)
$ErrorActionPreference = 'Stop'
$packer = (Get-Command $MakeAppx -CommandType Application).Source
Push-Location "$PSScriptRoot\.."
try {
    $dll = 'vendor\ExplorerTAP.dll'
    $expected = 'EE4051D9E1805DC9B940CAA77816423F9CBA31A9F9B5EA51DB840405D365D19C'
    if (!(Test-Path $dll)) { throw 'Run tools\Restore.ps1 first.' }
    if ((Get-FileHash $dll).Hash -ne $expected) { throw 'Unexpected ExplorerTAP component' }
    [xml]$xml = Get-Content store\AppxManifest.xml -Raw
    $pkg = $xml.Package
    $app = $pkg.Applications.Application
    $suffix = 'preview'
    if ($IdentityName -or $Publisher -or $PublisherDisplayName) {
        if (!$IdentityName.Trim() -or !$Publisher.Trim() -or !$PublisherDisplayName.Trim() -or
            $IdentityName -eq $pkg.Identity.Name -or $Publisher -eq $pkg.Identity.Publisher) {
            throw 'Provide all three Partner Center identity fields.'
        }
        $pkg.Identity.Name = $IdentityName
        $pkg.Identity.Publisher = $Publisher
        $pkg.Properties.PublisherDisplayName = $PublisherDisplayName
        $suffix = 'unsigned'
    }
    $pkg.Properties.DisplayName = $DisplayName
    $app.VisualElements.DisplayName = $DisplayName
    $app.Extensions.Extension.StartupTask.DisplayName = $DisplayName
    $base = "$pwd\out\store"
    $stage = "$base\build-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory "$stage\Assets" -Force | Out-Null
    $xml.Save("$stage\AppxManifest.xml")
    $compiler = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $common = @('/nologo','/optimize+','/warnaserror+','/platform:x64','/target:winexe','/win32icon:assets\PowerModes.ico')
    $meta = "$env:windir\System32\WinMetadata"
    & $compiler @common /define:STORE /main:Resident /reference:System.Management.dll "/r:$meta\Windows.Storage.winmd" "/r:$meta\Windows.Foundation.winmd" /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll "/out:$stage\PowerTray.exe" /resource:assets\Pulse16.png,Pulse16.png /resource:assets\Pulse48.png,Pulse48.png "/r:$meta\Windows.Services.winmd" "/r:$meta\Windows.ApplicationModel.winmd" /r:System.Threading.Tasks.dll src\Updates.cs src\PowerTray.cs src\Resident.cs src\Brightness.cs src\Dimming.cs src\LaptopPower.cs src\PanelLight.cs src\Displays.cs src\ManageDisplays.cs src\Preferences.cs src\TaskbarStyles.cs
    if ($LASTEXITCODE) { throw 'Store app compilation failed' }
    & $compiler @common "/out:$stage\Startup.exe" store\Startup.cs
    if ($LASTEXITCODE) { throw 'Startup compilation failed' }
    Copy-Item $dll,LICENSE,THIRD-PARTY.md,store\PRIVACY.md -Destination $stage
    Add-Type -AssemblyName System.Drawing
    $icon = [Drawing.Image]::FromFile("$pwd\assets\Pulse128.png")
    try {
        foreach ($pair in @{Store=50;Tile=150;Icon=44}.GetEnumerator()) {
            $bmp = New-Object Drawing.Bitmap($pair.Value,$pair.Value)
            $g = [Drawing.Graphics]::FromImage($bmp)
            try {
                $g.InterpolationMode = 'HighQualityBicubic'
                $g.DrawImage($icon,0,0,$pair.Value,$pair.Value)
                $bmp.Save("$stage\Assets\$($pair.Key).png",[Drawing.Imaging.ImageFormat]::Png)
            } finally { $g.Dispose(); $bmp.Dispose() }
        }
    } finally { $icon.Dispose() }
    $msix = "$base\PowerModes-$($pkg.Identity.Version)-x64-$suffix.msix"
    & $packer pack /o /d $stage /p $msix
    if ($LASTEXITCODE) { throw 'Packaging failed' }
    $check = "$stage-check"
    & $packer unpack /p $msix /d $check
    if ($LASTEXITCODE) { throw 'Extraction failed' }
    foreach ($name in 'PowerTray.exe','Startup.exe','ExplorerTAP.dll','THIRD-PARTY.md','LICENSE','PRIVACY.md','Assets\Store.png','Assets\Icon.png','Assets\Tile.png') {
        if ((Get-FileHash "$stage\$name").Hash -ne (Get-FileHash "$check\$name").Hash) { throw "Changed file $name" }
    }
    [xml]$actual = Get-Content "$check\AppxManifest.xml" -Raw -Encoding UTF8
    if (($actual.Package.Identity.OuterXml -cne $pkg.Identity.OuterXml) -or
        $actual.Package.Properties.PublisherDisplayName -cne $pkg.Properties.PublisherDisplayName -or
        $actual.Package.Applications.Application.Extensions.Extension.StartupTask.Enabled -ne 'false' -or
        (Get-FileHash "$check\ExplorerTAP.dll").Hash -ne $expected -or
        @(Get-ChildItem $check -Recurse -Filter *.dll).Count -ne 1) { throw 'Unexpected package contents' }
    Get-FileHash $msix | Format-List Path,Hash
    Write-Host "Verified payload in $check"
} finally { Pop-Location }
