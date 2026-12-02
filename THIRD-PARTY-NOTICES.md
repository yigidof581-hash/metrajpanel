# Üçüncü taraf telif ve lisans bildirimi

Bu projede aşağıdaki kaynaklardan port edilmiş kodlar bulunmaktadır.
Telif hakları sahiplerinde kalır; lisansları korunur.

## AGPL-3.0 kaynaklar (port)

| Dosya | Kaynak | Telif |
|---|---|---|
| `Core/OcPort/OcHakedis.cs` | OpenConstructionERP `modules/contracts/hakedis_rules.py` | Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL-3.0) |
| `Core/OcPort/OcPriceIndex.cs` | OpenConstructionERP `modules/price_index/index_math.py` | Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL-3.0) |
| `Core/OcPort/OcNormFiyat.cs` | OpenConstructionERP `core/norm_bases.py` (`graded_hourly_rate`, `cost_components`) + `modules/norm_pricing/service.py` | Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL-3.0) |
| `Core/OcPort/OcPaymentTerms.cs` | OpenConstructionERP `modules/payment_release/release_math.py` | Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL-3.0) |
| `Core/OcPort/OcTaxWithholding.cs` | OpenConstructionERP `modules/tax_withholding/place_of_supply.py` | Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL-3.0) |
| `Core/OcPort/OcPaymentPlan.cs` | OpenConstructionERP `modules/contracts/payment_plan.py` | Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL-3.0) |
| `Core/OcPort/OcElemental.cs` | OpenConstructionERP `modules/costmodel/elemental.py` | Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL-3.0) |
| `Core/OcPort/OcBoq.cs` | OpenConstructionERP `modules/boq` (kalem/toplam mantığı) | Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL-3.0) |

## Bağımlılıklar (paket)

| Paket | Lisans |
|---|---|
| Newtonsoft.Json 13.0.4 | MIT |
| Microsoft.Office.Interop.Excel 15.0 | Microsoft (COM Interop) |
| AutoCAD 2021 managed DLL'leri | Autodesk (ticari) — dağıtılmaz, kullanıcıda kurulu olmalı |

## Kendi kodumuz

`Core/`, `Features/`, `PanelViewModel.cs`, `PanelWindow.*`, `Commands.cs`,
`PanelServices.cs`, `Data/` — Copyright (c) 2026 Furkan, AGPL-3.0.