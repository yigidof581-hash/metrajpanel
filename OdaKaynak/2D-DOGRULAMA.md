# ODA Drawing Örnekleri — Doğrulama Raporu (2d)

> Tarih: 01.12.2026
> Kaynak: `C:\Users\Furkan\Desktop\ODAToolkit` (trial lisans, kendi PC, ticari değil)
> Amaç: Drawing örneklerinin **AutoCAD açmadan** çalıştığını kanıtlamak.
> Durum: **DOĞRULANDI** — aşağıdaki her komut çalıştırıldı, çıktısı görüldü.

## 0) Kısa özet

ODA SDK'nın **hazır derlenmiş** exe'leri var; derleme gerekmiyor.
`exe\vc16_amd64dll\` altında 239 exe mevcut.

Çalışan zincir:

```
DWG ──(ODAFileConverter)──> DXF ──(panel DXF okuyucusu: YOK)──> metraj
DWG ──(OdReadEx)─────────> tüm DB dökümü (header + tablo + entity)
DWG ──(OdExtractTextEx)──> yazılar (lejant / DN etiketi)
DWG + handle ─(OdGetGeomEx)> 3B geometri (vertex / face / shell)
```

## 1) Çalışma klasörü

```
C:\Users\Furkan\Desktop\ODAToolkit\exe\vc16_amd64dll
```
Tüm komutlar bu klasörden çalıştırılır (native DLL'ler aynı klasörde).

Test DWG'leri (toolkit içinde hazır):
- `...\NetClassic\Examples\ASP_example\testFile.dwg` (111 KB, AC1024 / ACAD2010)
- `...\Drawing\Examples\OdWriteEx\OdWriteEx XRef.dwg` (30,7 KB)

## 2) Doğrulanan komutlar ve çıktılar

### 2.1 OdReadEx — tüm veritabanı dökümü

```powershell
cd "C:\Users\Furkan\Desktop\ODAToolkit\exe\vc16_amd64dll"
.\OdReadEx.exe "<dwg-yolu>"
```

**Sonuç:** exit 0, **1044 satır** çıktı.
İçerik: `File Version`, `SummaryInfo` (Author, LastSavedBy), `Header Variables`
(TDCREATE, ANGBASE, DIMASZ...), tablolar (`AcDbLinetypeTable`,
`AcDbTextStyleTable`), entity'ler.

> Not: Çıktıda `Progress:` / `Meter Limit:` satırları var. Filtrelemek için:
> `$out | Where-Object { $_ -notmatch 'Progress:|Meter Limit:|Started|Stopped' }`

### 2.2 OdExtractTextEx — yazı çıkarma

```powershell
.\OdExtractTextEx.exe "<dwg-yolu>"
```

**Sonuç (OdWriteEx XRef.dwg):**
```
<AcDbMText> . . . . . . . . . . . . [87]
  Text String . . . . . . . . . . . External Reference
Parsing finished
OdExtractTextEx Finished Successfully
```

> **Dikkat:** `testFile.dwg` üzerinde yazı **çıkmadı** — çünkü o dosyada TEXT/MTEXT
> entity'si yok. Araç bozuk değil; doğru DWG ile çalışıyor.
> Çıktı `g_printConsoleFunc` ile **konsola** basılır (dosyaya yazmaz).

### 2.3 OdGetGeomEx — handle ile geometri

```powershell
.\OdGetGeomEx.exe "<dwg-yolu>" <handle>
```
Kullanım (araç kendisi yazıyor):
```
usage: OdGetGeomEx <input file> <entity handle> [> <output file>]
```

**Sonuç (handle 87):** exit 1 (ama döküm tamamlandı), çıktıda:
```
Start shellProc
  numVertices . . . . . . . . . . 66
    Vertex[0] . . . . . . . . . . [3.7 1.0 0.0]
    ...
  Faces
    Face[0] . . . . . . . . . . . {0 1 2 3 ... 65}
  Reduced shell data
    Start polygonOut
      numPoints . . . . . . . . . 3
        Vertex[0] . . . . . . . . [3.8 1.3 0.0]
```
Yani **vertex + face + shell üçgenleme** geliyor. Bu, `OdaGeometriMetraj` sınıfının
beklediği mesh formatının aynısı.

> Handle bulma: `OdReadEx` çıktısındaki `[87]`, `[8A]` gibi köşeli parantezler.

### 2.4 ODAFileConverter — toplu DWG↔DXF (en değerli)

Bu **gerçek dönüştürücü**. GUI gibi görünür ama CLI argümanı alır ve gizli çalışır.

```powershell
$args = @("<giris-klasoru>","<cikis-klasoru>","ACAD2018","DXF","0","1","*.DWG")
Start-Process -FilePath ".\ODAFileConverter.exe" -ArgumentList $args -Wait -WindowStyle Hidden
```

Argüman sırası:
| # | Anlam | Değer |
|---|---|---|
| 1 | Giriş klasörü | (klasör, dosya değil) |
| 2 | Çıkış klasörü | (klasör) |
| 3 | Sürüm | ACAD12 … ACAD2018 |
| 4 | Tip | DWG / DXF / DXB |
| 5 | Alt klasörleri tara | 0 / 1 |
| 6 | Audit | 0 / 1 |
| 7 | Dosya filtresi | `*.DWG` |

**Sonuç DWG→DXF:** exit 0, `ornek.dxf` **603 KB**, başlık `$ACADVER = AC1032` (ACAD2018).
**Sonuç DXF→DWG:** exit 0, `ornek.dwg` **15,6 KB**.

> Bu araç **klasör bazlı** çalışır. 50 DWG'yi tek çağrıda çevirir — AutoCAD gerekmez.

### 2.5 OdWriteEx — DÖNÜŞTÜRÜCÜ DEĞİL (uyarı)

`OdWriteEx.exe <dosya> [OutVer] [OutType]` DXF/DWG/DXB yazabildiğini söylüyor **ama**
bu bir *filler* örneğidir: veritabanını **demo içerikle doldurup** yazar.
Denendi → DXF üretmedi, giriş dosyasını kendi ürettiği içerikle değiştirdi (30 KB → 1214 KB).

**Kullanma.** Dönüşüm için `ODAFileConverter.exe` kullan.

## 3) Kritik bulgu: `_Mgd` = .NET Framework

`exe\vc16_amd64dll\` içinde her Swig modülünün **4 varyantı** var:

| Sonek | Hedef | Panel (.NET 4.8) ile uyum |
|---|---|---|
| `_Mgd.dll` | **.NET Framework** | **Doğrudan referans verilebilir** |
| `_Net5.dll` | .NET 5 | Uyumsuz (ayrı süreç gerekir) |
| `_27.9_16.dll` | Native (C++) | P/Invoke gerekir |
| `_JNI.dll` | Java | İlgisiz |

### Kanıt (binary içerik kontrolü)

```
OdSwig_TD_DbCoreIntegrated_Mgd.dll    mscorlib=True   System.Runtime=True
OdSwig_TD_RootIntegrated_Mgd.dll      mscorlib=True   System.Runtime=True
OdSwig_TD_DbCoreIntegrated_Net5.dll   mscorlib=False  System.Runtime=True
```
`mscorlib` referansı = .NET Framework. Ayrıca `OdGetGeomExSwig_Mgd.exe` çalıştırıldı,
yüklendi ve usage bastı → .NET Framework tarafı sağlam.

### Daha önce söylenen yanlış bilgi (düzeltme)

> "2a için .NET 5 köprüsü şart, panel .NET 4.8"

**Yanlış.** `_Mgd.dll` sürümleri .NET Framework için derlenmiş. Köprü gerekmez,
doğrudan `Reference` verilebilir.

## 4) C# kullanım deseni (kaynaktan)

Kaynak: `NetClassic\Examples\OdReadExMgd\Sources\OdReadExMgd.cs`

```csharp
using Oda.DatabaseServices;
using Oda.Geometry;
using Oda.GraphicsInterface;
using Oda.Colors;
using Oda;

Oda.Runtime.Services.odActivate(ActivationData.userInfo, ActivationData.userSignature);
using (Oda.Runtime.Services srv = new Oda.Runtime.Services())
{
    HostApplicationServices.Current = new ODASampleCommon.HostApplicationServicesExample();
    // ... readFile / DbDumper / entity iterasyonu
}
```

Gerekli yardımcı sınıflar: `ActivationData`, `ODASampleCommon.HostApplicationServicesExample`
(örnek klasöründe hazır kaynak olarak var).

Ana DLL'ler (yerinde referans, kopyalanmadı):
- `OdSwig_TD_DbCoreIntegrated_Mgd.dll` (17 MB) — DB çekirdeği
- `OdSwig_TD_RootIntegrated_Mgd.dll` (9,8 MB) — kök servisler
- `OdSwig_TG_Db_Mgd.dll` (29 MB) — Teigha DB (gerekirse)

> **Uyarı:** Bu DLL'ler `exe\vc16_amd64dll\` klasöründeki native DLL'lere bağımlı.
> Uygulama ya o klasörden çalışmalı ya da DLL'ler kopyalanmalı (839 DLL, ~birkaç GB).

## 5) Panel açısından anlamı

| Yetenek | Durum |
|---|---|
| DWG'den entity/yazı/geometri okuma (AutoCAD'siz) | ✅ hazır exe ile çalışıyor |
| Toplu DWG→DXF dönüşümü (AutoCAD'siz) | ✅ `ODAFileConverter` |
| Panel içinden .NET 4.8 ile DWG açma | ✅ `_Mgd.dll` ile mümkün (henüz bağlanmadı) |
| DXF okuma (parser) | ❌ panelde **yok** — ayrı iş |

Zincirin eksik halkası **DXF parser**. `Core\Motor\` içinde DXF ayrıştırıcı
bulunmuyor (kontrol edildi: `OcBom`, `OcDnCikar`, `OcGeometri`, `OcKanal`,
`OcMeasure`, `OcPdf`, `OcSprinklerYerlesim` — sadece metin olarak DXF geçiyor).

## 6) Lisans

ODA SDK **trial**. Kendi PC'de, ticari olmayan kullanım için sorun yok.
Ticari dağıtımda tam lisans gerekir. Projeye 839 DLL kopyalanmadı; yerinde referans.

## 7) Sıradaki adımlar

1. ✅ Drawing örnekleri doğrulandı (bu dosya)
2. ⏳ Panelden `_Mgd.dll` ile headless DWG açma prototipi (Faz 2a — artık köprüsüz)
3. ⏳ DXF parser (panelde eksik halka)
4. ⏳ `ODAFileConverter` + parser → toplu metraj akışı
