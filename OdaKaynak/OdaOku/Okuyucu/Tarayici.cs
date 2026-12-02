using System;
using Oda.DatabaseServices;
using OdaOku.Model;

namespace OdaOku.Okuyucu
{
    /// <summary>Çizim birimi → metre katsayısı.</summary>
    internal static class Birim
    {
        public static double MetreKatsayi(UnitsValue u)
        {
            switch (u)
            {
                case UnitsValue.Millimeters: return 0.001;
                case UnitsValue.Centimeters: return 0.01;
                case UnitsValue.Meters: return 1.0;
                case UnitsValue.Kilometers: return 1000.0;
                case UnitsValue.Inches: return 0.0254;
                case UnitsValue.Feet: return 0.3048;
                case UnitsValue.Miles: return 1609.344;
                case UnitsValue.MicroInches: return 2.54e-8;
                case UnitsValue.Mils: return 2.54e-5;
                case UnitsValue.Yards: return 0.9144;
                case UnitsValue.Angstroms: return 1e-10;
                case UnitsValue.Nanometers: return 1e-9;
                case UnitsValue.Microns: return 1e-6;
                case UnitsValue.Decimeters: return 0.1;
                case UnitsValue.Dekameters: return 10.0;
                case UnitsValue.Hectometers: return 100.0;
                case UnitsValue.Gigameters: return 1e9;
                case UnitsValue.Astronomical: return 1.495978707e11;
                case UnitsValue.LightYears: return 9.4607304725808e15;
                case UnitsValue.Parsecs: return 3.0856775814913673e16;
                case UnitsValue.USSurveyFeet: return 1200.0 / 3937.0;
                case UnitsValue.USSurveyInch: return 100.0 / 3937.0;
                case UnitsValue.USSurveyYard: return 3600.0 / 3937.0;
                case UnitsValue.USSurveyMile: return 6336000.0 / 3937.0;
                default: return 1.0; // Undefined
            }
        }
    }

    /// <summary>
    /// Veritabanı taraması ve tip dağıtımı.
    /// Tek giriş noktası: Tara(). Blok içi çağrılar Isle() üzerinden gelir.
    /// </summary>
    internal static class Tarayici
    {
        private const int EnFazlaEntity = 500000;

        public static CizimSonucu Tara(Database db, bool bloklariCoz, int enFazlaDerinlik)
        {
            var sonuc = new CizimSonucu();

            try { sonuc.Surum = db.OriginalFileVersion.ToString(); }
            catch { }

            try
            {
                sonuc.Birim = db.Insunits.ToString();
                sonuc.BirimKodu = (int)db.Insunits;
                sonuc.MetreKatsayi = Birim.MetreKatsayi(db.Insunits);
            }
            catch { }

            Transaction tr = null;
            try
            {
                tr = db.TransactionManager.StartTransaction();

                BlockTableRecord uzay = tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead) as BlockTableRecord;
                if (uzay == null)
                {
                    sonuc.Uyar("model space acilamadi");
                    return sonuc;
                }

                int sayac = 0;
                foreach (ObjectId id in uzay)
                {
                    if (sayac++ >= EnFazlaEntity)
                    {
                        sonuc.Uyar("entity siniri asildi (" + EnFazlaEntity + ")");
                        break;
                    }

                    try
                    {
                        Entity ent = tr.GetObject(id, OpenMode.ForRead) as Entity;
                        if (ent == null) continue;

                        Isle(ent, tr, sonuc, null, 0, bloklariCoz ? enFazlaDerinlik : 0, 1.0);
                    }
                    catch (Exception ex)
                    {
                        sonuc.Uyar("entity hatasi: " + ex.GetType().Name + ": " + ex.Message);
                    }
                }

                tr.Commit();
            }
            catch (Exception ex)
            {
                sonuc.Uyar("tarama hatasi: " + ex.GetType().Name + ": " + ex.Message);
            }
            finally
            {
                if (tr != null)
                {
                    try { tr.Dispose(); }
                    catch { }
                }
            }

            return sonuc;
        }

        /// <summary>
        /// Tek bir varlığı ölçer, sonuca ekler; INSERT ise blok içine iner.
        /// olcek: dönüşüm kopyası alınamadığında uzunluk telafisi için (1.0 = telafi yok).
        /// Dönen kayıt, çağırana (blok çözümleyici) ait düzeltmeler için verilir.
        /// </summary>
        public static EntityKaydi Isle(
            Entity ent,
            Transaction tr,
            CizimSonucu sonuc,
            string ebeveyn,
            int derinlik,
            int enFazlaDerinlik,
            double olcek)
        {
            if (ent == null) return null;

            // ATTDEF bir şablon nesnesidir, çizimde görünmez: ölçüye katılmaz
            if (Ortak.Tip(ent) == "AcDbAttributeDefinition") return null;

            EntityKaydi k = null;

            // Sıra önemli: AttributeReference, DBText'ten türer
            AttributeReference attrib = ent as AttributeReference;
            if (attrib != null)
            {
                k = Yazi.Attrib(attrib, ebeveyn, derinlik);
            }
            else
            {
                BlockReference blok = ent as BlockReference;
                if (blok != null)
                {
                    k = Blok.Isle(blok, tr, sonuc, ebeveyn, derinlik, enFazlaDerinlik);
                }
                else
                {
                    Line ln = ent as Line;
                    if (ln != null) k = Cizgi.Line(ln, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    Polyline pl = ent as Polyline;
                    if (pl != null) k = Cizgi.Polyline(pl, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    Arc arc = ent as Arc;
                    if (arc != null) k = Egriler.Arc(arc, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    Circle c = ent as Circle;
                    if (c != null) k = Egriler.Circle(c, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    Ellipse el = ent as Ellipse;
                    if (el != null) k = Egriler.Ellipse(el, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    Spline sp = ent as Spline;
                    if (sp != null) k = Egriler.Spline(sp, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    MText mt = ent as MText;
                    if (mt != null) k = Yazi.MText(mt, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    DBText tx = ent as DBText;
                    if (tx != null) k = Yazi.Text(tx, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    Hatch h = ent as Hatch;
                    if (h != null) k = Diger.Hatch(h, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    Region rg = ent as Region;
                    if (rg != null) k = Diger.Region(rg, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    Solid3d s3 = ent as Solid3d;
                    if (s3 != null) k = Diger.Solid(s3, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    DBPoint pt = ent as DBPoint;
                    if (pt != null) k = Diger.Nokta(pt, ebeveyn, derinlik);
                }

                if (k == null)
                {
                    Face f = ent as Face;
                    if (f != null) k = Diger.Yuz(f, ebeveyn, derinlik);
                }

                if (k == null) k = Diger.Genel(ent, ebeveyn, derinlik);
            }

            if (olcek != 1.0 && k != null)
            {
                k.Uzunluk *= olcek;
                k.Alan *= olcek * olcek;
                k.Hacim *= olcek * olcek * olcek;

                // Parça uzunlukları da ölçeklenir. Not: kopya alınamadığı için
                // koordinatlar ölçeklenemez; motor bu kayıtlarda geometriyi kullanmamalı.
                if (k.Parcalar != null)
                {
                    for (int i = 0; i < k.Parcalar.Count; i++) k.Parcalar[i][4] *= olcek;
                }

                k.Not = string.IsNullOrEmpty(k.Not) ? "olcekli" : k.Not + "+olcekli";
            }

            sonuc.Ekle(k);
            return k;
        }
    }
}
