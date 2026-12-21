#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('Unsigned','Signed')][string]$Mode,
    [ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$SignerSha256,
    [string]$Directory
)
$ErrorActionPreference = 'Stop'
if (!$Directory) { $Directory = Join-Path $PSScriptRoot '..\out' }
if ($PSVersionTable.PSEdition -ne 'Desktop') { throw 'Use Windows PowerShell 5.1 for reflection-only assembly inspection.' }
if (($Mode -eq 'Signed') -ne [bool]$SignerSha256) { throw 'Provide the approved certificate SHA-256 only in Signed mode.' }
$root = (Get-Item -LiteralPath $Directory)
if ($root.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked output directory' }
$app = Join-Path $root.FullName 'PowerTray.exe'
$setup = Join-Path $root.FullName 'PowerModes-Setup-x64.exe'
$dll = Join-Path $root.FullName 'ExplorerTAP.dll'
foreach ($path in $app,$setup,$dll) {
    if ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked release file' }
}
$pin = 'EE4051D9E1805DC9B940CAA77816423F9CBA31A9F9B5EA51DB840405D365D19C'
if ((Get-FileHash -LiteralPath $dll).Hash -ne $pin) { throw 'ExplorerTAP hash mismatch' }
if ((Get-AuthenticodeSignature -LiteralPath $dll).Status -ne 'Valid') { throw 'ExplorerTAP signature not valid' }
foreach ($path in $app,$setup) {
    if ($Mode -eq 'Signed') {
        & "$PSScriptRoot\CheckSignature.ps1" -Path $path -SignerSha256 $SignerSha256
    } elseif ((Get-AuthenticodeSignature -LiteralPath $path).Status -ne 'NotSigned') {
        throw "Unexpected signature status in unsigned build: $path"
    }
}
$asm = [Reflection.Assembly]::ReflectionOnlyLoad([IO.File]::ReadAllBytes($setup))
$inner = [Reflection.AssemblyName]::GetAssemblyName($app)
if ($inner.Name -ne 'PowerTray' -or $asm.GetName().Name -ne 'PowerModes-Setup-x64' -or
    $inner.Version -ne $asm.GetName().Version) { throw 'Unexpected product identity or mismatched versions' }
$payload = @('PowerTray.exe','ExplorerTAP.dll','PowerModes.ico','Pulse48.png','LICENSE','THIRD-PARTY.md','README.md','PRIVACY.md')
if (Compare-Object $payload $asm.GetManifestResourceNames() -CaseSensitive) { throw 'Unexpected embedded files' }
foreach ($path in $app,$dll) {
    $stream = $asm.GetManifestResourceStream([IO.Path]::GetFileName($path))
    try { $hash = (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
    finally { $stream.Dispose() }
    if ($hash -ne (Get-FileHash -LiteralPath $path).Hash) { throw "Embedded file mismatch: $path" }
}
Write-Output "Verified $Mode desktop build $($inner.Version), embedded app and pinned ExplorerTAP."
