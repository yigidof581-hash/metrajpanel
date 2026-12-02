# OdaOku.exe derleme betiği
#
# Kullanım:
#   .\build.ps1
#   .\build.ps1 -Oda "D:\baska\ODAToolkit\exe\vc16_amd64dll"
#
# Gereksinim: .NET Framework 4.x + Visual Studio 2022 (csc.exe)
# Çıktı: .\bin\OdaOku.exe
#
# Tüm .cs dosyaları (Program.cs + Model\ + Okuyucu\) birlikte derlenir.

param(
    [string]$Oda = "C:\Users\Furkan\Desktop\ODAToolkit\exe\vc16_amd64dll"
)

$ErrorActionPreference = "Stop"

# --- csc.exe bul ---
$adaylar = @(
    "C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe",
    "C:\Program Files (x86)\Microsoft Visual Studio\2019\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
)

$csc = $adaylar | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $csc) { throw "csc.exe bulunamadi. Visual Studio 2022 gerekli." }

# --- ODA assembly kontrolu ---
$asm = Join-Path $Oda "OdNetClassic_27.9_16.dll"
if (-not (Test-Path $asm)) { throw "ODA assembly bulunamadi: $asm" }

# --- kaynak dosyalar ---
$kaynaklar = Get-ChildItem -Path $PSScriptRoot -Recurse -File -Filter *.cs |
             Where-Object { $_.FullName -notmatch '\\bin\\|\\obj\\' } |
             Select-Object -ExpandProperty FullName

if ($kaynaklar.Count -eq 0) { throw "Kaynak .cs dosyasi bulunamadi." }

# --- derle ---
$bin = Join-Path $PSScriptRoot "bin"
New-Item -ItemType Directory -Force -Path $bin | Out-Null

$out = Join-Path $bin "OdaOku.exe"

Write-Host "csc      : $csc"
Write-Host "referans : $asm"
Write-Host "kaynak   : $($kaynaklar.Count) dosya"
Write-Host "cikti    : $out"

& $csc /nologo /platform:x64 /target:exe /optimize+ /warn:2 `
    /out:"$out" `
    $kaynaklar `
    /r:"$asm"

if ($LASTEXITCODE -ne 0) { throw "Derleme basarisiz (exit $LASTEXITCODE)" }

$f = Get-Item $out
Write-Host ("TAMAM  {0}  {1} KB" -f $f.Name, [math]::Round($f.Length / 1KB, 1))
Write-Host ""
Write-Host "Deneme:"
Write-Host ("  .\bin\OdaOku.exe `"C:\yol\cizim.dwg`" --detay --max 50")
Write-Host ""
Write-Host "Not: OdNetClassic DLL'i exe yanina KOPYALANMAZ."
Write-Host "     Exe, ODA klasorunu --oda parametresi > ODA_TOOLKIT_BIN > varsayilan yol sirasiyla bulur."
