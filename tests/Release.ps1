#Requires -Version 5.1
$ErrorActionPreference = 'Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    # Use separate assembly contexts for the real package and the tamper fixture.
    & "$PSHOME\powershell.exe" -NoProfile -NonInteractive -File .\tools\CheckRelease.ps1 -Mode Unsigned
    if ($LASTEXITCODE) { throw 'Unsigned release validation failed' }
    function Assert-Rejected([scriptblock]$Case, [string]$Reason) {
        try { & $Case } catch {
            if ($_.Exception.Message -notlike "*$Reason*") { throw }
            Write-Output "Passed rejection: $Reason"
            return
        }
        throw "Accepted invalid release: $Reason"
    }
    $pin = '0' * 64
    Assert-Rejected { & .\tools\CheckRelease.ps1 -Mode Signed } 'approved certificate'
    Assert-Rejected { & .\tools\CheckRelease.ps1 -Mode Signed -SignerSha256 $pin } 'Expected valid timestamped'
    Assert-Rejected { & .\Build.ps1 -Offline -Stage Installer -SignerSha256 $pin } 'Expected valid timestamped'
    $test = New-Item -ItemType Directory -Path ("out\release-test-" + [guid]::NewGuid().ToString('N'))
    Copy-Item -LiteralPath 'out\PowerTray.exe','out\PowerModes-Setup-x64.exe','out\ExplorerTAP.dll' -Destination $test.FullName
    [IO.File]::AppendAllText((Join-Path $test.FullName 'PowerTray.exe'), 'test')
    Assert-Rejected { & .\tools\CheckRelease.ps1 -Mode Unsigned -Directory $test.FullName } 'Embedded file mismatch'
    [IO.File]::AppendAllText((Join-Path $test.FullName 'ExplorerTAP.dll'), 'test')
    Assert-Rejected { & .\tools\CheckRelease.ps1 -Mode Unsigned -Directory $test.FullName } 'ExplorerTAP hash mismatch'
} finally { Pop-Location }
