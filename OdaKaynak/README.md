# ODA Toolkit — Alınanlar (OdaKaynak)

> Kaynak: `C:\Users\Furkan\Desktop\ODAToolkit` (ODA SDK trial, kendi PC, ticari değil)
> Tarih: 30.11.2026 — güncelleme: 01.12.2026

## 0) Klasör haritası

| Yol | Ne | Durum |
|---|---|---|
| `Core\Oda\OdaGeometriMetraj.cs` | 5 PyTools C# portu (mesh alan/hacim/merkez/kütle) | ✅ 23/23 test |
| `Core\Oda\CizimModeli.cs` | AutoCAD'den bağımsız çizim modeli | ✅ derleniyor |
| `Core\Oda\ICizimKaynagi.cs` | Kaynak soyutlaması + hata/tarama tipleri | ✅ derleniyor |
| `Core\Oda\OdaKaynakOkuyucu.cs` | `OdaOku.exe` çağrısı + JSON çözümleme | ✅ 5/5 test |
| `Core\Oda\KlasorTarayici.cs` | Toplu tarama + önbellek + ilerleme | ✅ 5/5 test |
| `OdaKaynak\OdaOku\` | **Ayrı süreç** DWG/DXF okuyucu (kaynak + exe) | ✅ çalışıyor |
| `OdaKaynak\OdaOku\karsilastir.ps1` | Bağımsız doğrulama betiği | ✅ DXF'te geçti |
| `OdaKaynak\PyTools\*.py` | Python kaynak kopyaları (provenans) | arşiv |
| `OdaKaynak\2A-HEADLESS-DOGRULAMA.md` | Headless okuma doğrulama raporu | ✅ |
| `OdaKaynak\2D-DOGRULAMA.md` | Drawing örnekleri doğrulama raporu | ✅ |

## 1) Port edilenler (C#) — AKTİF

5 ODA AI Python aracı C#'a port edildi:

| Python (kaynak) | C# (hedef) | Ne yapar |
|---|---|---|
| `surface_area.py` | `OdaGeometriMetraj.SurfaceArea` | Mesh yüzey alanı (mm²/cm²/m²) |
| `shell_volume.py` | `OdaGeometriMetraj.ShellVolume` | Kapalı shell hacmi (mm³/cm³/m³/L) |
| `center_of_mass.py` | `OdaGeometriMetraj.CenterOfMass` | Kütle merkezi (düzgün yoğunluk) |
| `center_of_extents.py` | `OdaGeometriMetraj.CenterOfExtents` | AABB merkezi + boyut |
| `mass.py` | `OdaGeometriMetraj.Mass` | Hacim + yoğunluk → kütle (g/kg) |

- **Bağımlılık:** yok (saf .NET; AutoCAD/Newtonsoft gerekmez)
- **Mesh tipi:** `OdaMesh` (köşe + yüz). `FromFlatFacelist` ve `FromJagged` desteklenir.
- **Test:** 23/23 PASS (küp + tetrahedron, bilinen değerlerle).

## 2) Faz 2a — AutoCAD'siz DWG/DXF okuma (TAMAM)

**Doğru assembly:** `OdNetClassic_27.9_16.dll` (8,7 MB, .NET Framework 4.x)
→ namespace `Oda.DatabaseServices` / `Oda.Geometry` / `Oda.Runtime`.

> Önceden `OdSwig_*_Mgd.dll` işaret edilmişti — **yanlıştı**. Onlar düşük seviyeli
> SWIG sarmalayıcıları (`ODA.Drawings.TD_DbCoreIntegrated`), panel için kullanılmaz.
> Ayrıca ".NET 5 köprüsü şart" notu da **yanlıştı**: `OdNetClassic` .NET Framework'tür.

**Mimari kararı:** ODA **panele gömülmedi**. `OdaOku.exe` ayrı süreç olarak çalışır.

```
MetrajPanel (AutoCAD içi, ODA'sız)
      │  OdaKaynakOkuyucu.Oku(dosya)
      ▼
OdaOku.exe (ayrı süreç, ODA trial)  →  stdout: JSON
      ▼
CizimBelgesi (Core\Oda\CizimModeli)  →  metraj motoru
```

Gerekçe: (1) ODA trial lisansı ticari kullanıma uymaz, (2) `OdNetClassic` mixed-mode +
~200 native DLL AutoCAD sürecine girerse `AcDb*` çakışması riski, (3) AutoCAD açıkken
ODA'nın ek değeri ~sıfır. `MetrajPanel.csproj` **değişmedi**.

## 3) Henüz bağlanmayanlar (referans)

### 3a) Mechanical BOM başlıkları
- `Mechanical\Include\AcmSymBB\AcmBOMManager.h`, `...\AcmBOMStd.h`
- Parça listesi / balonlama / hole chart mantığı — metraj BOM'una referans.

### 3b) OdMcpBridge (in-process MCP sunucusu)
- Host uygulaması olmadan tek başına çalışmaz. Kullanılmadı.

### 3c) Drawing örnekleri
- `OdReadEx`, `OdExtractTextEx`, `OdGetGeomEx`, `ODAFileConverter` → `2D-DOGRULAMA.md`
- `OdWriteEx` **dönüştürücü değil** (DB'yi demo içerikle doldurur) — kullanılmaz.

## 4) Lisans / kısıt

- ODA SDK **trial**: ticari dağıtımda tam lisans gerekir.
- Kendi PC, ticari olmayan kullanım — sorun yok.
- 839 DLL projeye kopyalanmadı; `OdaOku.exe` ODA klasörünü `--oda` / `ODA_TOOLKIT_BIN`
  / varsayılan yol sırasıyla bulur.

## 5) Faz 2b — Toplu tarama arayüzü (TAMAM)

**Komut:** `METRAJTARA` (tek pencere örneği, `Commands.cs`).

| Dosya | Satır | Ne |
|---|---:|---|
| `Features\Oda\TopluTaramaViewModel.cs` | 667 | tarama + önbellek + metraj hesaplama |
| `Features\Oda\TopluTaramaPenceresi.cs` | 536 | arayüz (tamamen C#, XAML yok) |
| `Features\Oda\TopluTaramaExcel.cs` | 192 | 3 sayfalı xlsx (Interop) |

Sekmeler: Dosyalar · Katman Toplamları · Hatalar · Metraj Kalemleri · Günlük.
Düğmeler: Klasör Seç · Tara · Durdur · Excel'e Aktar · **Metraj Hesapla**.

## 6) Faz 4 — Headless metraj köprüsü (TAMAM, 01.12.2026)

AutoCAD kapalıyken **DN bazlı boru/kanal + vana + manşon** metrajı üretir.
Zincir: `CizimBelgesi` → `OlcumSnapshot` → `PanelMetrajMotorYeni.Zincir`.

| Dosya | Satır | Ne |
|---|---:|---|
| `Features\Oda\OdaMotorKopru.cs` | 251 | `CizimBelgesi` → `OlcumSnapshot` (AutoCAD tipi yok) |
| `Features\Panel\PanelMetrajMotorYeni.cs` | 383 | `Zincir()` ayrıldı + `CalistirSnapshot()` eklendi |

### 6a) Uç nokta geometrisi (`OdaKaynak\OdaOku`)
Kesim/düğüm/vana konumu için `parcalar` JSON alanı eklendi:
`EntityKaydi.cs` (`Parcalar`, `ParcaEkle`) · `JsonYazici.cs` (`"parcalar":[...]`) ·
`Cizgi.cs` (`Line` + `Polyline`, bulge → yay uzunluğu) · `Tarayici.cs` (ölçekli parçalar).

Panel tarafı: `Core\Oda\CizimModeli.cs` (`CizimParca`) · `Core\Oda\OdaKaynakOkuyucu.cs`.

### 6b) Doğrulama (01.12.2026)
`Temp\opencode\kopru-test\TestKopru.cs` — **44/44 PASS**

| Test | Sonuç |
|---|---|
| `2018.dwg` (337 varlık, mm) | 2,9292 m lineer, 22 uçsuz eğri, 80 blok-içi atlandı |
| Bağımsız JSON çapraz kontrol | köprü = exe çıktısı (fark 0,0000) |
| `test_pid.dxf` (2600 m, metre) | 3 parça, uç nokta/uzunluk tutarlı |
| Sentetik belge | DN50 boru 15 m, vanaya DN50 atandı, xref atlandı |
| Blok içi dahil | 18 m |
| Boş / null | hata döner, çökmez |
| Detay kapalı `entitySayisi` | 337 (tuzak kapandı) |

### 6c) Bilinen sınırlar
- **Uç noktası olmayan eğriler** (Arc/Circle/Ellipse/Spline) toplama **eklenmez**; uyarı verilir.
- **Blok içi çizgiler** varsayılan olarak boru sayılmaz (vana/pompa sembol çizgileri).
- **Xref içeriği** okunmaz (sayılır).
- **Ölçekli varlıklar** (INSERT ölçeği ≠ 1) geometride kullanılmaz.
- `3DSolid` hacmi, dinamik blok parametreleri, layout'lar — kapsam dışı.

## 7) Durum

1. ✅ PyTools C# portu (23/23 test)
2. ✅ Drawing örnekleri doğrulandı (`2D-DOGRULAMA.md`)
3. ✅ Headless DWG/DXF okuyucu (`OdaOku.exe`) + panel tarafı okuyucu/tarayıcı
4. ✅ Panel arayüzü: klasör seç → tara → tabloya bas (Faz 2b)
5. ✅ Headless metraj köprüsü: DN bazlı boru/kaynak + vana + manşon (Faz 4, 44/44 test)
6. ⏳ AutoCAD 2021 içinde `METRAJTARA` gerçek testi (kullanıcı yapacak)
7. ⏳ `CizimBelgesi` → `OcProje` poz eşleştirme bağlantısı (ayrı faz, ~500 satır)
