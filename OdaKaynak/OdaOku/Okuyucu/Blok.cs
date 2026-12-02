using System;
using Oda.DatabaseServices;
using Oda.Geometry;
using OdaOku.Model;

namespace OdaOku.Okuyucu
{
    /// <summary>
    /// INSERT (blok referansı) okuma ve özyinelemeli çözümleme.
    /// Blok içindeki varlıklar, bloğun dönüşüm matrisi uygulanmış KOPYALARI üzerinden ölçülür.
    /// XREF'lere girilmez (harici dosya); sayılır ve not düşülür.
    /// </summary>
    internal static class Blok
    {
        public const int VarsayilanDerinlik = 6;

        public static EntityKaydi Isle(
            BlockReference br,
            Transaction tr,
            CizimSonucu sonuc,
            string ebeveyn,
            int derinlik,
            int enFazlaDerinlik)
        {
            EntityKaydi k = Baslik(br, ebeveyn, derinlik);

            BlockTableRecord btr = null;
            try
            {
                ObjectId btrId = br.BlockTableRecord;
                if (!btrId.IsNull) btr = (BlockTableRecord)tr.GetObject(btrId, OpenMode.ForRead);
            }
            catch { }

            if (btr == null)
            {
                k.Not = "blok tanimi okunamadi";
                return k;
            }

            bool xref = false;
            string yol = null;
            try
            {
                xref = btr.IsFromExternalReference || btr.IsFromOverlayReference;
                yol = btr.PathName;
            }
            catch { }

            if (xref)
            {
                k.Not = "xref";
                if (!string.IsNullOrEmpty(yol)) k.BlokAdi = yol;
                sonuc.Uyar("xref atlandi: " + (yol ?? k.BlokAdi ?? "?"));
                return k;
            }

            if (derinlik >= enFazlaDerinlik)
            {
                k.Not = "derinlik siniri";
                sonuc.Uyar("blok derinlik siniri (" + enFazlaDerinlik + "): " + (k.BlokAdi ?? "?"));
                return k;
            }

            Cozumle(br, btr, tr, sonuc, Ortak.Handle(br), derinlik, enFazlaDerinlik);
            Nitelikler(br, tr, sonuc, Ortak.Handle(br), derinlik);

            return k;
        }

        private static EntityKaydi Baslik(BlockReference br, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(br, ebeveyn, derinlik);

            try { k.BlokAdi = br.Name; }
            catch { }

            try { k.KonumAta(br.Position.X, br.Position.Y, br.Position.Z); }
            catch { }

            try
            {
                Scale3d s = br.ScaleFactors;
                k.Olcek = (Math.Abs(s.X) + Math.Abs(s.Y)) / 2.0;
            }
            catch { }

            try { k.Donus = br.Rotation * 180.0 / Math.PI; }
            catch { }

            Ortak.Kutu(br, k);
            return k;
        }

        /// <summary>Blok tanımındaki varlıkları dönüşüm uygulanmış kopyalar üzerinden ölçer.</summary>
        private static void Cozumle(
            BlockReference br,
            BlockTableRecord btr,
            Transaction tr,
            CizimSonucu sonuc,
            string ebeveynHandle,
            int derinlik,
            int enFazlaDerinlik)
        {
            Matrix3d m;
            try { m = br.BlockTransform; }
            catch { m = Matrix3d.Identity; }

            double olcek = 1.0;
            try { olcek = Olcek(m); } catch { }

            int sayac = 0;

            foreach (ObjectId id in btr)
            {
                if (sayac++ > 100000)
                {
                    sonuc.Uyar("blok icerigi cok buyuk, kirpildi: " + (ebeveynHandle ?? "?"));
                    break;
                }

                Entity cocuk = null;
                bool kopya = false;

                try
                {
                    DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                    Entity ent = obj as Entity;
                    if (ent == null) continue;

                    try
                    {
                        cocuk = ent.GetTransformedCopy(m);
                        kopya = cocuk != null;
                    }
                    catch
                    {
                        cocuk = ent;
                        kopya = false;
                    }

                    if (cocuk == null) continue;

                    // Kopya alınamadıysa uzunluğu ölçekle telafi et
                    EntityKaydi icKayit = Tarayici.Isle(
                        cocuk, tr, sonuc, ebeveynHandle, derinlik + 1, enFazlaDerinlik, kopya ? 1.0 : olcek);

                    // GetTransformedCopy yeni bir nesne üretir (handle yok):
                    // izlenebilirlik için asıl varlığın handle'ını geri yaz.
                    if (icKayit != null && kopya) icKayit.Handle = Ortak.Handle(ent);
                }
                catch (Exception ex)
                {
                    sonuc.Uyar("blok cocuk hatasi: " + ex.GetType().Name);
                }
                finally
                {
                    if (kopya && cocuk != null)
                    {
                        try { cocuk.Dispose(); }
                        catch { }
                    }
                }
            }
        }

        /// <summary>INSERT'e bağlı ATTRIB değerlerini okur (model space'te görünmezler).</summary>
        private static void Nitelikler(
            BlockReference br,
            Transaction tr,
            CizimSonucu sonuc,
            string ebeveynHandle,
            int derinlik)
        {
            AttributeCollection koleksiyon;
            try { koleksiyon = br.AttributeCollection; }
            catch { return; }

            if (koleksiyon == null) return;

            foreach (ObjectId id in koleksiyon)
            {
                try
                {
                    AttributeReference a = tr.GetObject(id, OpenMode.ForRead) as AttributeReference;
                    if (a == null) continue;
                    sonuc.Ekle(Yazi.Attrib(a, ebeveynHandle, derinlik + 1));
                }
                catch (Exception ex)
                {
                    sonuc.Uyar("attrib hatasi: " + ex.GetType().Name);
                }
            }
        }

        private static double Olcek(Matrix3d m)
        {
            double d = Math.Abs(m.GetDeterminant());
            if (d <= 0.0) return 1.0;
            double s = Math.Sqrt(d);
            if (double.IsNaN(s) || double.IsInfinity(s) || s <= 0.0) return 1.0;
            return s;
        }
    }
}
