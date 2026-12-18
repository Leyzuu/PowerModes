# Isolated integration tests. Read actual taskbar handles but never load ExplorerTAP.
$ErrorActionPreference = 'Stop'
Push-Location "$PSScriptRoot\.."
try {
    $dir = "$pwd\out\store\tests-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory $dir | Out-Null
    $code = [IO.File]::ReadAllText("$pwd\src\TaskbarStyles.cs")
    $start = $code.IndexOf('    void Connect(')
    $end = $code.IndexOf('    HashSet<IntPtr> Occupied()')
    if ($start -lt 0 -or $end -le $start) { throw 'Connection boundary changed' }
    $mock = [IO.File]::ReadAllText("$PSScriptRoot\StyleTests.cs")
    $code = $code.Substring(0,$start) + $mock + $code.Substring($end)
    if ($code.Contains('ConnectTaskbar(bar')) { throw 'Unsafe test setup' }
    [IO.File]::WriteAllText("$dir\Test.cs",$code)
    $meta = "$env:windir\System32\WinMetadata"
    & "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /platform:x64 /define:STORE "/r:$meta\Windows.Storage.winmd" "/r:$meta\Windows.Foundation.winmd" /r:System.Runtime.dll /r:System.Runtime.WindowsRuntime.dll /r:System.Runtime.InteropServices.WindowsRuntime.dll "/out:$dir\Test.exe" "$dir\Test.cs" src\Preferences.cs
    if ($LASTEXITCODE) { throw 'Compile failed' }
    & "$dir\Test.exe"
    if ($LASTEXITCODE) { throw 'Style tests failed' }
} finally { Pop-Location }
