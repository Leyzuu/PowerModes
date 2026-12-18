# Run with 64-bit Windows PowerShell 5.1 on an interactive Windows desktop.
param([Parameter(Mandatory)][string]$ExtractedFolder)
$ErrorActionPreference = 'Stop'
$exe = (Resolve-Path "$ExtractedFolder\PowerTray.exe").Path
$assembly = [Reflection.Assembly]::LoadFile($exe)
$panel = $assembly.GetType('PowerTray',$true)
if (!$assembly.GetType('TaskbarStyles') -or $panel.GetMethod('Startup',[Reflection.BindingFlags]'Instance,NonPublic')) {
    throw 'Expected taskbar styles and Windows-managed startup'
}
$readState = $panel.GetMethod('ShellAutoHide',[Reflection.BindingFlags]'Static,NonPublic')
$arguments = New-Object 'object[]' 1
# A null target is read-only.
$state = $readState.Invoke($null,$arguments)
Write-Host "Taskbar auto-hide = $state"
$power = $assembly.GetType('LaptopPower',$true)
foreach ($supply in 'AC','DC') {
    $value = $power.GetMethod($supply).Invoke($null,$null)
    Write-Host "$supply power mode = $value"
}
foreach ($mode in 'dark','styles','dark menu','four','dark edit') {
    $process = Start-Process -FilePath $exe -ArgumentList "preview $mode" -WindowStyle Hidden -Wait -PassThru
    if ($process.ExitCode) { throw "Preview failed for $mode" }
}
Get-ChildItem "$ExtractedFolder\Preview*.png" | Select-Object Name,Length
