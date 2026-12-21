#Requires -Version 5.1
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Path,
    [Parameter(Mandatory)][ValidatePattern('^[A-Fa-f0-9]{64}$')][string]$SignerSha256
)
$ErrorActionPreference = 'Stop'
$file = Get-Item -LiteralPath $Path
if ($file.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked input: $Path" }
$sig = Get-AuthenticodeSignature -LiteralPath $file.FullName
if ($sig.Status -ne 'Valid' -or $sig.SignatureType -ne 'Authenticode' -or !$sig.TimeStamperCertificate) {
    throw "Expected valid timestamped Authenticode signature: $Path ($($sig.Status))"
}
$sha = [Security.Cryptography.SHA256]::Create()
try { $fingerprint = [BitConverter]::ToString($sha.ComputeHash($sig.SignerCertificate.RawData)).Replace('-', '') }
finally { $sha.Dispose() }
if ($fingerprint -ne $SignerSha256) { throw "Unexpected signing certificate: $Path" }
