#Requires -Version 5.1
[CmdletBinding()]
param([string]$Archive)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$base = Join-Path (Split-Path -Parent $PSScriptRoot) 'vendor'
if (!(Test-Path $base)) { New-Item -ItemType Directory -Path $base | Out-Null }
if ((Get-Item $base).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Linked vendor directory' }
if (!$Archive) {
    $Archive = Join-Path $base 'TranslucentTB-portable-x64.zip'
    if (!(Test-Path $Archive)) {
        $url = 'https://github.com/TranslucentTB/TranslucentTB/releases/download/2026.4/TranslucentTB-portable-x64.zip'
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $Archive
    }
}
if ((Get-FileHash -LiteralPath $Archive).Hash -ne '7C0007CC1A1A1F6A3124FEE3551FC3653A301D3162AEBA78ED9ECF4CDD16AEA3') {
    throw 'Unexpected archive. Check the official 2026.4 x64 asset and retry with -Archive.'
}
$zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $Archive).Path)
try {
    $entry = $zip.GetEntry('ExplorerTAP.dll')
    if (!$entry) { throw 'Missing ExplorerTAP.dll' }
    $stream = $entry.Open()
    try { $hash = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
    if ($hash -ne 'EE4051D9E1805DC9B940CAA77816423F9CBA31A9F9B5EA51DB840405D365D19C') { throw 'Unexpected DLL' }
    $dest = Join-Path $base 'ExplorerTAP.dll'
    if (Test-Path $dest) {
        if ((Get-FileHash -LiteralPath $dest).Hash -ne $hash) { throw 'Conflicting DLL. Check vendor manually.' }
    } else {
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $dest, $false)
    }
} finally { $zip.Dispose() }
