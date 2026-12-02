# Faz 2a — Headless DWG/DXF Okuma (Tam Sürüm)

> Tarih: 01.12.2026
> Kaynak: `C:\Users\Furkan\Desktop\ODAToolkit` (ODA SDK trial, kendi PC, ticari değil)
> Durum: **TAMAM ve DOĞRULANDI** — derlendi, gerçek dosyalarda çalıştırıldı, çıktı görüldü
> İlgili: `2D-DOGRULAMA.md` (Drawing örnekleri), `README.md` (klasör haritası)

## 0) Ne yapıldı

AutoCAD **açmadan** DWG ve DXF okuyan, blokları çözen, birim dönüştüren bir araç:

```
OdaOku.exe <dosya> [--detay] [--max N] [--blok-yok] [--derinlik N] [--oda <klasor>]
   → tek satır JSON (özet + istenirse varlık listesi)
```

Panel tarafında bu exe'yi çağıran, JSON'u `CizimBelgesi` modeline çeviren ve klasörü
toplu tarayan sınıflar var. **ODA panele gömülmedi**; `MetrajPanel.csproj` değişmedi.

## 1) Dosya yapısı ve satır sayıları

### OdaOku.exe (ayrı süreç) — 1.463 satır C# + 247 satır betik

| Dosya | Satır | Ne |
|---|---|---|
| `Program.cs` | 191 | Argüman, ODA başlatma, DLL çözümleme, çıkış kodları |
| `Model\EntityKaydi.cs` | 164 | Varlık kaydı + çizim sonucu (toplamlar, sözlükler) |
| `Model\JsonYazici.cs` | 163 | JSON üretimi (harici kütüphane yok) |
| `Okuyucu\Tarayici.cs` | 245 | Model space taraması, tip dağıtımı, birim katsayısı |
| `Okuyucu\Blok.cs` | 205 | INSERT çözümleme, dönüşüm, ATTRIB, xref atlama |
| `Okuyucu\Egriler.cs` | 124 | Arc, Circle, Ellipse, Spline |
| `Okuyucu\Ortak.cs` | 113 | Güvenli uzunluk/bbox/handle yardımcıları |
| `Okuyucu\Diger.cs` | 111 | Hatch, Region, Solid3d, DBPoint, Face |
| `Okuyucu\Cizgi.cs` | 86 | Line, Polyline (bulge = yay) |
| `Okuyucu\Yazi.cs` | 61 | TEXT, MTEXT, ATTRIB |
| `build.ps1` | 65 | csc bulur, tüm `.cs` dosyalarını derler |
| `karsilastir.ps1` | 182 | Bağımsız doğrulama betiği |

En büyük dosya **245 satır** — tek dev dosya yok.

### Panel tarafı — `Core\Oda` 1.098 satır yeni

| Dosya | Satır | Ne |
|---|---|---|
| `CizimModeli.cs` | 260 | `Nokta3`, `SinirKutusu`, `CizimEntity`, `CizimBelgesi` |
| `OdaKaynakOkuyucu.cs` | 415 | Süreç çağrısı, JSON çözümleme, hata eşlemesi, exe arama |
| `KlasorTarayici.cs` | 237 | Paralel tarama, önbellek, ilerleme olayı |
| `ICizimKaynagi.cs` | 186 | Arayüz + `CizimOkumaHatasi` + tarama tipleri |
| *(mevcut)* `OdaGeometriMetraj.cs` | 302 | Değişmedi |

## 2) Çalışan API deseni

```csharp
using Oda;                      // Runtime, HostApplicationServices
using Oda.DatabaseServices;     // Database, BlockTableRecord, Entity, Line, Polyline...
using Oda.Geometry;             // Point3d, Matrix3d

Oda.Runtime.Services.odActivate("", "");            // trial: boş bilgi
using (Oda.Runtime.Services srv = new Oda.Runtime.Services())
using (Database db = new Database(false, false))
{
    db.ReadDwgFile(path, FileShare.Read, true, "");  // DWG *ve* DXF
    HostApplicationServices.WorkingDatabase = db;

    using (Transaction tr = db.TransactionManager.StartTransaction())
    using (BlockTableRecord ms = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead))
        foreach (ObjectId id in ms) { /* entity ölçümü */ }
}
```

Doğrulanmış üyeler (yansıma ile teyit edildi, tahmin yok):

| İhtiyaç | Üye |
|---|---|
| Eğri uzunluğu | `Curve.GetDistanceAtParameter(EndParam) - ...(StartParam)` |
| Doğru uzunluğu | `Line.Length`, `Polyline.Length`, `Arc.Length`, `Circle.Circumference` |
| Sınır kutusu | `Entity.GeometricExtents` → `Extents3d.MinPoint/MaxPoint` |
| Blok dönüşümü | `BlockReference.BlockTransform` (Matrix3d) + `Entity.GetTransformedCopy(m)` |
| Blok içeriği | `BlockReference.BlockTableRecord` → `BlockTableRecord` (IEnumerable) |
| Blok etiketleri | `BlockReference.AttributeCollection` → `AttributeReference.Tag/TextString` |
| Xref tespiti | `BlockTableRecord.IsFromExternalReference / IsOverlayReference / PathName` |
| Alan | `Hatch.Area`, `Region.Area`, `Circle` → πr² |
| Hacim | `Solid3d.MassProperties.Volume` (yansıma ile, sürüm farkına dayanıklı) |
| Birim | `Database.Insunits` (`UnitsValue` enum) |

## 3) Komut satırı

| Seçenek | Anlam |
|---|---|
| `--detay` | Varlık kayıtlarını JSON'a ekle |
| `--max N` | Detayda en fazla N kayıt (0 = sınırsız) |
| `--blok-yok` | Blok içine inme |
| `--derinlik N` | Blok iç içe geçme sınırı (varsayılan 6, üst sınır 32) |
| `--oda <klasor>` | ODA bin klasörü |

ODA klasörü çözümleme sırası: `--oda` → `ODA_TOOLKIT_BIN` → varsayılan
`C:\Users\Furkan\Desktop\ODAToolkit\exe\vc16_amd64dll`.
`OdNetClassic_27.9_16.dll` exe yanına **kopyalanmaz**: `SetDllDirectory` (native) +
`AssemblyResolve` (managed) ile ODA klasöründen çözülür.

Çıkış kodları: `0` ok · `1` okuma hatası · `2` kullanım/dosya yok · `3` ODA başlatma hatası.
Hata durumunda da geçerli JSON döner: `{"ok":false,"hata":"..."}`.

## 4) JSON şeması

```json
{
  "ok": true,
  "dosya": "C:\\...\\cizim.dwg",
  "surum": "AC1024",
  "birim": "Millimeters",
  "birimKodu": 4,
  "metreKatsayi": 0.001,

  "entitySayisi": 337,
  "uzunluk": 9306.572112,
  "uzunlukMetre": 9.306572,
  "alan": 474.969452,
  "alanMetreKare": 0.000475,
  "hacim": 0,
  "hacimMetreKup": 0,

  "blokSayisi": 2,
  "xrefSayisi": 0,
  "yaziSayisi": 56,
  "hataSayisi": 0,

  "tipler":           { "AcDbLine": 238, "AcDbText": 50 },
  "katmanlar":        { "AM_BOR": 156, "0": 155 },
  "uzunlukTipler":    { "AcDbLine": 8167.376485, "AcDbPolyline": 759.572563 },
  "uzunlukKatmanlar": { "0": 4944.848259, "AM_BOR": 3593.714815 },
  "uyarilar": [],

  "kayitSayisi": 337,
  "kirpildi": false,
  "kayitlar": [
    { "tip":"AcDbLine", "katman":"AM_BOR", "handle":"37F", "ebeveyn":"3D1",
      "derinlik":1, "uzunluk":241.758, "konum":[10,20,0], "kutu":[0,0,0,10,10,0] }
  ]
}
```

`uzunlukTipler` ve `uzunlukKatmanlar` metraj için kritik: boru uzunluğunu katman
adına göre süzmek mümkün (ör. `AM_BOR`). Toplam `uzunluk` **tüm** eğrileri kapsar
(daire çevresi dahil) — filtre çağıran tarafta.

## 5) Doğrulama kanıtları

### 5.1 Gerçek dosyalarda exe testleri

| # | Dosya | Sonuç |
|---|---|---|
| 1 | `test_pid.dxf` (kendi dosyan) | 6 varlık, **2600 m**, `Meters`, `AcDbLine`=2600 |
| 2 | `testFile.dwg` (AC1024) | 3 varlık, 7250,9755 mm = **7,250976 m**, daire çevresi dahil |
| 3 | `BorderTemplate.dwg` | 132 kayıt, 2 INSERT, **117 blok içi kayıt**, 19 ATTRIB |
| 4 | `2018.dwg` | 337 varlık, **9,306572 m**, 149 blok içi kayıt, 7 katman |
| 5 | `--blok-yok` (2018.dwg) | 188 varlık, 3308,82 mm → blok içi katkı **5997,75 mm** |
| 6 | `--max 5 --detay` | `kayitSayisi=5`, `kirpildi=true`, `entitySayisi=337` |
| 7 | Olmayan dosya | `ok:false`, exit **2** |
| 8 | Olmayan ODA klasörü | `ok:false`, exit **3** |
| 9 | `--help` | kullanım metni, exit **2** |

### 5.2 Blok dönüşümü (ölçek) kanıtı

`2018.dwg` içindeki `ISO_TITLEA` bloğu ölçek **1,4652** ile yerleştirilmiş.
Blok içi çizgiler dönüşüm uygulanmış kopyalardan ölçüldü:

```
241,758 / 1,4652 = 165,0   (tam)
120,879 / 1,4652 =  82,5   (tam)
```

Yani `GetTransformedCopy` + `BlockTransform` zinciri doğru çalışıyor;
ölçek uygulanmamış olsaydı 165 ve 82,5 okunurdu.

### 5.3 Panel tarafı testleri (5/5 geçti)

Temp'te konsol koşum takımı (`oda-core-test`) ile:

| # | Test | Sonuç |
|---|---|---|
| 1 | `OdaKaynakOkuyucu` → `test_pid.dxf` | 6 varlık, 2600 m, detay 6, `TipUzunluk("AcDbLine")`=2600 |
| 2 | `OdaKaynakOkuyucu` → `2018.dwg` | 2 INSERT, 149 blok içi kayıt, katman dökümü doğru |
| 3 | `KlasorTarayici` (3 DWG) | 3 belge, 0 hata, 3 ilerleme olayı, 6,3 sn |
| 3b | Aynı klasör 2. kez | **3/3 önbellekten**, 0,0 sn |
| 4 | Olmayan dosya | `CizimOkumaHatasi` → "dosya bulunamadi" |
| 5 | `OdaOku.exe` yok | `Kullanilabilir=false` + anlaşılır hata |

### 5.4 Bağımsız doğrulama (`karsilastir.ps1`)

`test_pid.dxf` için DXF metninden LINE uzunluğu **bağımsız** hesaplandı:

```
DXF metni: 3 LINE, 2600,0000 birim
OdaOku   : 3 LINE, 2600,0000 birim   → GEÇTİ
```

Ayrıca özet ↔ detay ↔ katman ↔ tip toplamları çapraz kontrol edilir.
`2018.dwg` üzerinde 15 kontrolün tamamı geçti (bloklu olduğu için DXF bağımsız
kontrolü atlanır).

## 6) Başarım (ölçüldü)

| İş | Süre |
|---|---|
| Tek DWG (~340 varlık, detay açık) | ~2 sn (süreç başlatma + ODA init dahil) |
| 3 DWG, 2 eşzamanlı | 6,3 sn |
| 3 DWG, önbellekten | 0,0 sn |

Süreç başlatma + ODA başlatma ~1,5 sn sabit maliyet. Toplu işte bu yüzden
`KlasorTarayici` önbelleği ve eşzamanlılığı önemli.

## 7) Sınırlar (dürüst)

- **XREF içeriği okunmaz** — sayılır, `not:"xref"` düşülür, `uyarilar`'a yazılır.
- **Dinamik blok parametreleri** çözülmez (görsel geometri okunur, parametre değil).
- **`3DSolid` hacmi** yansıma ile denenir; üye yoksa `0` + `not:"hacim okunamadi"`.
- **`Face`/`Mesh`** yüzeyleri: sadece sayılır, geometrisi çıkarılmaz.
- **Sadece aktif alan** (model space veya aktif kağıt alanı) taranır; tüm layout'lar gezilmez.
- **AutoCAD 2021 içinde test edilmedi** — bu araç ayrı süreç olduğu için gerekmez,
  ama panel entegrasyonu yapılırsa ölçülmelidir.
- ODA **trial** lisansı: ticari dağıtımda tam lisans gerekir.

## 8) Panelde kullanım (hazır, bağlanmadı)

```csharp
using MetrajPanel.Core.Oda;

// Tek dosya
var okuyucu = new OdaKaynakOkuyucu();                 // exe'yi kendisi bulur
CizimBelgesi belge = okuyucu.Oku(@"C:\proje\plan.dwg", detay: true, enFazlaKayit: 0);

double boruM = belge.KatmanUzunluk("AM_BOR") * belge.MetreKatsayi;
double toplamM = belge.UzunlukMetre;

// Klasör
var tarayici = new KlasorTarayici(okuyucu);
tarayici.Ilerleme += p => { /* UI: p.Tamamlanan / p.Toplam */ };
TaramaSonucu sonuc = tarayici.Tara(@"C:\proje\cizimler",
    new TaramaSecenekleri { AltKlasorler = true, EsZamanli = 2 });

foreach (var kv in sonuc.KatmanToplamlari())   // metre cinsinden
    Console.WriteLine(kv.Key + " = " + kv.Value);
```

Bu kod **derleniyor ve test edildi**; panel arayüzü Faz 2b'de bağlandı (aşağıya bakın).

## 10) Faz 4 — Headless metraj köprüsü (01.12.2026)

AutoCAD kapalıyken DN bazlı boru/kanal + vana + manşon metrajı üretir.
Bu, Faz 2b'yi tamamlar: 2b "ne var" (katman/uzunluk), 4 "ne kadar" (poz bazlı kalem).

### 10a) Uç nokta geometrisi (4a)
Metraj motorunun kesişim/düğüm/vana konumu için **uç noktalar** gerekir. OdaOku'ya eklendi:

| Dosya | Değişiklik |
|---|---|
| `OdaOku\Model\EntityKaydi.cs` | `List<double[]> Parcalar` + `ParcaEkle(x1,y1,x2,y2,L)` |
| `OdaOku\Model\JsonYazici.cs` | `"parcalar":[[x1,y1,x2,y2,L],...]` |
| `OdaOku\Okuyucu\Cizgi.cs` | `Line` → 1 parça; `Polyline` → köşe köşe, bulge = yay uzunluğu |
| `OdaOku\Okuyucu\Tarayici.cs` | ölçekli varlıklarda parça uzunlukları da ölçeklenir |

Panel tarafı: `Core\Oda\CizimModeli.cs` → `CizimParca` + `CizimEntity.Parcalar`;
`Core\Oda\OdaKaynakOkuyucu.cs` → JSON'dan okuma.

**Ölçek kanıtı (2018.dwg):** blok içi dönüşmüş uç noktalar 660,448 → 670,448 = 10 ✓
**Uzunluk kanıtı:** 240 parçalı kayıtta parça toplamı = kayıt uzunluğu (fark 0,000001)

### 10b) Köprü (4b) — `Features\Oda\OdaMotorKopru.cs` (251 satır)
`CizimBelgesi` → `OlcumSnapshot` → `PanelMetrajMotorYeni.CalistirSnapshot`.
AutoCAD tipi **kullanmaz**; hem AutoCAD içinde hem testte çalışır.

Davranış:
- DN, katman adından regex ile çıkarılır (`DN50`, `DN 65`, `DN-80`)
- Bloklar → `Nokta`; vana bloklarına en yakın borudan DN atanır
- **Blok içi çizgiler** varsayılan olarak boru sayılmaz (sembol çizgileri)
- **Xref** sayılır, içeriği okunmaz
- **Ölçekli** varlıklar (INSERT ölçeği ≠ 1) geometride kullanılmaz (uç nokta güvenilmez)
- **Uç noktası olmayan** eğriler (Arc/Circle/Ellipse/Spline) toplama **eklenmez**, uyarı verilir

### 10c) Zincir ayrımı (4c) — `Features\Panel\PanelMetrajMotorYeni.cs`
`Calistir()` içindeki zincir `Zincir(snapshot, segmentler, dnListesi, katalog, sw, sonuc)` olarak
ayrıldı. `CalistirSnapshot(snapshot, katalog)` eklendi. AutoCAD yolu **davranış olarak değişmedi**.

### 10d) Arayüz (4d)
`METRAJTARA` penceresinde "Metraj Hesapla" düğmesi + "Metraj Kalemleri" sekmesi
(Dosya · Tanım · Kategori · DN · Miktar · Birim · Kaynak).

### 10e) Doğrulama (4e) — **44/44 PASS**
`Temp\opencode\kopru-test\TestKopru.cs`

| Test | Beklenen | Gerçekleşen |
|---|---|---|
| `2018.dwg` varlık | 337 | 337 ✓ |
| `2018.dwg` lineer toplam | 2,9292 m | 2,9292 m ✓ |
| Bağımsız JSON çapraz kontrol | = köprü | fark 0,0000 ✓ |
| Uçsuz eğri (Arc/Circle/Spline) | 22 adet | 22 ✓ |
| Blok içi atlanan | 80 adet / 6 m | 80 / 5,9978 ✓ |
| `test_pid.dxf` toplam | 2600 m | 2600 ✓ |
| Uç nokta ↔ uzunluk tutarlılığı | 3/3 | tutarlı ✓ |
| Sentetik: DN50 boru | 15 m | 15 ✓ |
| Sentetik: vana DN ataması | DN50 | DN50 ✓ |
| Sentetik: xref | atlanır | atlandı ✓ |
| Sentetik: blok içi dahil | 18 m | 18 ✓ |
| Boş / null | çökmez | hata döner ✓ |
| Detay kapalı `entitySayisi` | 337 | 337 ✓ |

### 10f) Bilinen sınırlar (bilinçli erteleme)
| Kalem | Durum |
|---|---|
| Uç noktası olmayan eğriler (Arc/Circle/Ellipse/Spline) | ⚠️ toplama eklenmez, uyarı verilir |
| Blok içi çizgiler | ⚠️ varsayılan boru sayılmaz |
| Xref içeriği | ⚠️ okunmaz (sayılır) |
| Dinamik blok parametreleri | ⚠️ çözülmez |
| `3DSolid` hacmi | ⚠️ best-effort |
| Layout'lar (model space dışı) | ⚠️ yalnızca aktif uzay |
| `CizimBelgesi` → `OcProje` poz eşleştirme | ⏳ ayrı faz (~500 satır) |
| AutoCAD 2021 içinde gerçek test | ⏳ kullanıcı yapacak |

## 11) Durum

| Kalem | Durum |
|---|---|
| Headless DWG okuma | ✅ |
| Headless DXF okuma | ✅ |
| Blok çözümleme (ölçek/dönüş) | ✅ (ölçek kanıtlı) |
| ATTRIB okuma | ✅ |
| Birim → metre | ✅ |
| Katman/tip bazlı uzunluk | ✅ |
| Toplu klasör tarama + önbellek | ✅ |
| Uç nokta geometrisi (`parcalar`) | ✅ |
| Bağımsız doğrulama betiği | ✅ |
| Panel arayüzü (Faz 2b) | ✅ |
| Headless metraj köprüsü (Faz 4) | ✅ 44/44 |
| AutoCAD 2021 içi test | ⏳ kullanıcı |
| Xref / dinamik blok / 3DSolid hacmi | ⏳ kapsam dışı |
