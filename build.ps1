# Kol Pili'yi derler. Windows'ta hazır gelen .NET Framework derleyicisini (csc.exe) kullanır,
# ek bir kurulum gerekmez.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path $csc)) { throw '.NET Framework 4 derleyicisi (csc.exe) bulunamadı.' }

& $csc /nologo /codepage:65001 /target:winexe /optimize+ /win32icon:KolPili.ico `
    /out:KolPili.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll KolPili.cs
if ($LASTEXITCODE -ne 0) { throw "Derleme başarısız (çıkış kodu $LASTEXITCODE)." }
Write-Host 'KolPili.exe oluşturuldu.'
