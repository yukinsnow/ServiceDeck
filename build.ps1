param([switch]$Test)

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$build = Join-Path $root '.build'
New-Item -ItemType Directory -Force -Path $build | Out-Null

Push-Location $root
try {
    $common = @(
        '/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/codepage:65001',
        '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.ServiceProcess.dll'
    )
    $sources = @('Program.cs', 'Core.cs', 'Theme.cs', 'Controls.cs', 'Panels.cs', 'Dialogs.cs', 'MainForm.cs')
    $icon = Join-Path $root 'assets\ServiceDeck.ico'
    $manifest = Join-Path $root 'app.manifest'
    $exe = Join-Path $root 'ServiceDeck.exe'

    & $csc @common "/win32icon:$icon" "/win32manifest:$manifest" "/out:$exe" @sources
    if ($LASTEXITCODE -ne 0) { throw "ServiceDeck build failed ($LASTEXITCODE)." }
    Write-Host "Built $exe ($((Get-Item $exe).Length) bytes)"

    if ($Test) {
        $tests = Join-Path $build 'CoreTests.exe'
        & $csc /nologo /target:exe /platform:anycpu /optimize+ /codepage:65001 /r:System.ServiceProcess.dll "/out:$tests" Core.cs tests\CoreTests.cs
        if ($LASTEXITCODE -ne 0) { throw "CoreTests build failed ($LASTEXITCODE)." }
        & $tests
        if ($LASTEXITCODE -ne 0) { throw "CoreTests failed ($LASTEXITCODE)." }
    }
}
finally {
    Pop-Location
}
