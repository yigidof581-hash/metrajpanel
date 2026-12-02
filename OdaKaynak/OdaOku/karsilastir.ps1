# karsilastir.ps1 — OdaOku çıktısını bağımsız olarak doğrular
#
# Ne yapar:
#   1) Özet alanları ile detay kayıtlarını karşılaştırır (iç tutarlılık)
#   2) Katman toplamlarını detay kayıtlarından yeniden hesaplayıp karşılaştırır
#   3) DXF ise: LINE varlıklarının uzunluğunu DXF metninden BAĞIMSIZ hesaplar
#   4) Varlık sayısı / tip dağılımı tutarlılığı
#
# Kullanım:
#   .\karsilastir.ps1 -Dosya "C:\...\cizim.dxf"
#   .\karsilastir.ps1 -Dosya "C:\...\cizim.dwg" -OdaOku "C:\...\OdaOku.exe"
#
# Çıkış kodu: 0 = tüm kontroller geçti, 1 = en az bir kontrol başarısız

param(
    [Parameter(Mandatory = $true)][string]$Dosya,
    [string]$OdaOku = "",
    [double]$Tolerans = 0.01,
    [int]$ZamanAsimiSn = 300
)

$ErrorActionPreference = "Stop"

function Bul-OdaOku {
    if ($OdaOku -and (Test-Path $OdaOku)) { return (Resolve-Path $OdaOku).Path }
    if ($env:ODAOKU_EXE -and (Test-Path $env:ODAOKU_EXE)) { return $env:ODAOKU_EXE }
    $aday = Join-Path $PSScriptRoot "bin\OdaOku.exe"
    if (Test-Path $aday) { return (Resolve-Path $aday).Path }
    return $null
}

$exe = Bul-OdaOku
if (-not $exe) { throw "OdaOku.exe bulunamadi. -OdaOku parametresi verin." }
if (-not (Test-Path $Dosya)) { throw "Dosya bulunamadi: $Dosya" }

Write-Host ("OdaOku  : $exe")
Write-Host ("Dosya   : $Dosya")
Write-Host ("Tolerans: $Tolerans")
Write-Host ""

# --- 1) OdaOku çalıştır ---
$json = & $exe $Dosya --detay --max 0 2>&1 | Out-String
if ($LASTEXITCODE -ne 0) { throw "OdaOku hata verdi (exit $LASTEXITCODE): $json" }

try { $j = $json | ConvertFrom-Json }
catch { throw "OdaOku ciktisi JSON olarak okunamadi: $json" }

if (-not $j.ok) { throw ("OdaOku ok=false: " + $j.hata) }

$kayitlar = @($j.kayitlar)
$hatalar = @()

function Kontrol($ad, $beklenen, $gercek, $birim) {
    $fark = [math]::Abs([double]$beklenen - [double]$gercek)
    $gecti = $fark -le $Tolerans
    $durum = if ($gecti) { "OK  " } else { "HATA" }
    Write-Host ("  [{0}] {1,-42} beklenen={2,14:N4} gercek={3,14:N4} {4}" -f `
        $durum, $ad, [double]$beklenen, [double]$gercek, $birim)
    if (-not $gecti) { $script:hatalar += $ad }
    return $gecti
}

Write-Host "=== 1) Ozet <-> detay tutarliligi ==="
$detayToplam = 0.0
foreach ($k in $kayitlar) { if ($k.uzunluk) { $detayToplam += [double]$k.uzunluk } }
Kontrol "toplam uzunluk (ozet vs detay)" $j.uzunluk $detayToplam "cizim birimi" | Out-Null
Kontrol "varlik sayisi" $j.entitySayisi $kayitlar.Count "adet" | Out-Null

Write-Host ""
Write-Host "=== 2) Katman toplamlari (detaydan yeniden) ==="
$katmanHesap = @{}
foreach ($k in $kayitlar) {
    if (-not $k.uzunluk) { continue }
    $kat = if ($k.katman) { [string]$k.katman } else { "" }
    if (-not $katmanHesap.ContainsKey($kat)) { $katmanHesap[$kat] = 0.0 }
    $katmanHesap[$kat] += [double]$k.uzunluk
}
$katmanJson = $j.uzunlukKatmanlar
$katmanAdlari = @()
if ($katmanJson) { $katmanAdlari = $katmanJson.PSObject.Properties.Name }
$tumKatmanlar = @(@($katmanAdlari) + @($katmanHesap.Keys) | Sort-Object -Unique)
foreach ($kat in $tumKatmanlar) {
    $beklenen = if ($katmanJson -and $katmanJson.PSObject.Properties[$kat]) { [double]$katmanJson.$kat } else { 0.0 }
    $gercek = if ($katmanHesap.ContainsKey($kat)) { $katmanHesap[$kat] } else { 0.0 }
    if ($beklenen -eq 0 -and $gercek -eq 0) { continue }
    Kontrol ("katman '" + $kat + "'") $beklenen $gercek "cizim birimi" | Out-Null
}

Write-Host ""
Write-Host "=== 3) Tip toplamlari (detaydan yeniden) ==="
$tipHesap = @{}
foreach ($k in $kayitlar) {
    if (-not $k.uzunluk) { continue }
    $t = [string]$k.tip
    if (-not $tipHesap.ContainsKey($t)) { $tipHesap[$t] = 0.0 }
    $tipHesap[$t] += [double]$k.uzunluk
}
$tipJson = $j.uzunlukTipler
if ($tipJson) {
    foreach ($p in $tipJson.PSObject.Properties) {
        $beklenen = [double]$p.Value
        $gercek = if ($tipHesap.ContainsKey($p.Name)) { $tipHesap[$p.Name] } else { 0.0 }
        Kontrol ("tip '" + $p.Name + "'") $beklenen $gercek "cizim birimi" | Out-Null
    }
}

# --- 4) DXF ise bağımsız hesap ---
$uzanti = [System.IO.Path]::GetExtension($Dosya).ToLowerInvariant()
Write-Host ""
if ($uzanti -ne ".dxf") {
    Write-Host "=== 4) Bagimsiz DXF kontrolu: ATLANDI (dosya DXF degil) ==="
}
elseif ([int]$j.blokSayisi -gt 0) {
    Write-Host "=== 4) Bagimsiz DXF kontrolu: ATLANDI (blok var, ENTITIES disi geometri) ==="
}
else {
    Write-Host "=== 4) Bagimsiz DXF kontrolu (LINE uzunlugu DXF metninden) ==="

    $satirlar = [System.IO.File]::ReadAllLines($Dosya)
    $lineToplam = 0.0
    $lineAdet = 0
    $tip = ""
    $x1 = 0.0; $y1 = 0.0; $x2 = 0.0; $y2 = 0.0

    for ($i = 0; $i -lt $satirlar.Count - 1; $i += 2) {
        $kod = $satirlar[$i].Trim()
        $deger = $satirlar[$i + 1].Trim()

        if ($kod -eq "0") {
            # önceki varlığı kapat
            if ($tip -eq "LINE") {
                $dx = $x2 - $x1; $dy = $y2 - $y1
                $lineToplam += [math]::Sqrt($dx * $dx + $dy * $dy)
                $lineAdet++
            }
            $tip = $deger
            $x1 = 0.0; $y1 = 0.0; $x2 = 0.0; $y2 = 0.0
            continue
        }

        if ($tip -ne "LINE") { continue }

        switch ($kod) {
            "10" { $x1 = [double]::Parse($deger, [System.Globalization.CultureInfo]::InvariantCulture) }
            "20" { $y1 = [double]::Parse($deger, [System.Globalization.CultureInfo]::InvariantCulture) }
            "11" { $x2 = [double]::Parse($deger, [System.Globalization.CultureInfo]::InvariantCulture) }
            "21" { $y2 = [double]::Parse($deger, [System.Globalization.CultureInfo]::InvariantCulture) }
        }
    }
    if ($tip -eq "LINE") {
        $dx = $x2 - $x1; $dy = $y2 - $y1
        $lineToplam += [math]::Sqrt($dx * $dx + $dy * $dy)
        $lineAdet++
    }

    $odaLine = 0.0
    if ($tipJson -and $tipJson.PSObject.Properties["AcDbLine"]) { $odaLine = [double]$tipJson.AcDbLine }
    $odaAdet = 0
    if ($j.tipler -and $j.tipler.PSObject.Properties["AcDbLine"]) { $odaAdet = [int]$j.tipler.AcDbLine }

    Write-Host ("  DXF metni: {0} LINE, {1:N4} birim" -f $lineAdet, $lineToplam)
    Write-Host ("  OdaOku   : {0} LINE, {1:N4} birim" -f $odaAdet, $odaLine)
    Kontrol "LINE uzunlugu (DXF metni vs OdaOku)" $lineToplam $odaLine "cizim birimi" | Out-Null
    Kontrol "LINE adedi" $lineAdet $odaAdet "adet" | Out-Null
}

# --- Özet ---
Write-Host ""
Write-Host ("=== SONUC ===")
Write-Host ("  OdaOku ozeti : " + $j.entitySayisi + " varlik, " + $j.uzunlukMetre + " m, birim=" + $j.birim)
if ($j.uyarilar -and $j.uyarilar.Count -gt 0) {
    Write-Host ("  Uyarilar     : " + $j.uyarilar.Count)
    $j.uyarilar | Select-Object -First 5 | ForEach-Object { Write-Host ("    - " + $_) }
}

if ($script:hatalar.Count -eq 0) {
    Write-Host "  TUM KONTROLLER GECTI"
    exit 0
}

Write-Host ("  BASARISIZ: " + ($script:hatalar -join ", "))
exit 1
