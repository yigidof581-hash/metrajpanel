# MetrajPanel

AutoCAD 2021 (C# / WPF) metraj ve keşif eklentisi. Panel modeless açılır; çizim değiştiren işler
`MP` önekli komutlarla komut bağlamında çalışır, panel yalnızca komut gönderir.

## Kurulum

1. Visual Studio 2022 (C# 7.3+, .NET Framework 4.8, x64)
2. `MetrajPanel.csproj` → Debug | x64 derle
3. AutoCAD 2021 → `NETLOAD` → `bin\x64\Debug\MetrajPanel.dll`
4. `PANEL` komutu ile paneli aç

> AutoCAD 2021 DLL'leri (`accoremgd`, `acdbmgd`, `acmgd`) ve `Newtonsoft.Json` 13.0.4 gerekir.
> Excel çıktısı için `Microsoft.Office.Interop.Excel` (COM) kullanılır.

## Komutlar

| Komut | İş |
|---|---|
| `PANEL` | Paneli aç |
| `MPPOSLAYER` | Seçili nesneleri poz katmanına al |
| `MPOTOLAYER` | Seçili nesneleri otomatik katmana al |
| `MPKATKOPYALA` / `MPKATSIL` | Kat kopyala / sil (onay ister) |
| `MPKOLONKOPYALA` | Kolon kopyala |
| `MPYAZIGUNCELLE` | Yazı güncelle |
| `MPGORUNUM` | Görünüm yönü |
| `MPENTITYSEC` / `MPSELECTSIMILE` | Nesne seç / benzerlerini seç |
| `MPBORLA` / `MPCOKLUBORLA` | Boru çiz / çoklu boru |
| `MPVANA` / `MPKELEPCE` / `MPJANT` | Ekipman ekle |
| `MPKORIDOR` / `MPKORUMA` | Koridor birleştir / koruma alanı |

## Kütüphane ve fiyat

- `Data\Profiles\*.json` — 10 disiplin profili (katman/blok desenleri, malzemeler)
- `Data\Kutuphane\kutuphane.json` — 1.486 malzeme (eski `library.json` dönüşümü)
- `Data\Kutuphane\ek-kalemler.json` — 45 ek kalem (radyatör, flans, jant, kroşe, izolasyon)
- `Data\hakedis.json` — hakediş ayarları (sözleşme, dönem, avans, stopaj, iskonto, endeks serisi, GFA)

Fiyatlar kütüphanede `0.0` gelir; CSV/XLSX fiyat listesi "Fiyat Yükle" ile bağlanır.
Endeks serisi tanımlıysa fiyatlar hedef döneme/bölgeye uyarlanır.

## Testler

`Temp\ocport-test\rebuild-tests.ps1` 31 testi Roslyn `csc` ile derleyip koşar
(AutoCAD DLL'leri + `MetrajPanel.dll` referans alınır).

## Lisans

MIT — bkz. `LICENSE`.