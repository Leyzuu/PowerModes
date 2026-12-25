#Requires -Version 5.1
param([switch]$Stress)
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $sandbox = Join-Path "$PWD\out" ("test-" + [guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Path $sandbox | Out-Null
    $compiler = "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    & $compiler /nologo /warnaserror+ /platform:x64 "/out:$sandbox\Tests.exe" /r:System.Runtime.Serialization.dll /r:System.Management.dll tests\Tests.cs tests\DisplayTests.cs tests\DisplayStress.cs src\PanelLight.cs src\Displays.cs src\Preferences.cs src\Updates.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed' }
    & "$sandbox\Tests.exe" "$PWD\out" "$Stress"
    if ($LASTEXITCODE) { throw 'Regression suite failed' }
    $sources = (Get-ChildItem src -Filter '*.cs' | Where-Object Name -ne 'Setup.cs').FullName
    & $compiler /nologo /warnaserror+ /platform:x64 /main:BrightnessTests "/out:$sandbox\BrightnessTests.exe" /r:System.Runtime.Serialization.dll /r:System.Management.dll /r:Microsoft.CSharp.dll tests\BrightnessTests.cs @sources
    if ($LASTEXITCODE) { throw 'Brightness tests failed to compile' }
    & "$sandbox\BrightnessTests.exe"
    if ($LASTEXITCODE) { throw 'Brightness tests failed' }
    & $compiler /nologo /warnaserror+ /platform:x64 /main:PanelTests "/out:$sandbox\PanelTests.exe" /r:System.Runtime.Serialization.dll /r:System.Management.dll /r:Microsoft.CSharp.dll tests\PanelTests.cs @sources
    if ($LASTEXITCODE) { throw 'Panel tests failed to compile' }
    & "$sandbox\PanelTests.exe"
    if ($LASTEXITCODE) { throw 'Panel tests failed' }
    foreach ($case in 'dark','light','dark styles','styles','menu','dark menu','dark edit','four','dark project','project','dark project confirm','dark project manage','dark project manage three','project manage four','dark project manage rates','project manage rates','dark dim','dim sync','blocked') {
        $p = Start-Process -FilePath "$sandbox\app\PowerTray.exe" -ArgumentList "preview $case" -WorkingDirectory "$sandbox\app" -PassThru -WindowStyle Hidden
        if (!$p.WaitForExit(15000) -or $p.ExitCode -ne 0) { throw "Preview failed for $case" }
    }
    $images = @(Get-ChildItem -Path "$sandbox\app\Preview*.png")
    if ($images.Count -ne 19) { throw 'Missing screenshots' }
    Add-Type -AssemblyName System.Drawing
    foreach ($file in $images) {
        $image = [Drawing.Bitmap]::FromFile($file.FullName)
        try {
            if ($image.Width -ne 784 -or $image.Height -lt 852 -or $image.GetPixel(100,100).A -lt 128) { throw "Invalid preview $file" }
        } finally { $image.Dispose() }
    }
    Write-Output "Passed 19 offline previews in $sandbox\app"
} finally { Pop-Location }
