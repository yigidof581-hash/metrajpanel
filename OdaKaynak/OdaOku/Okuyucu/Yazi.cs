using System;
using Oda.DatabaseServices;
using OdaOku.Model;

namespace OdaOku.Okuyucu
{
    /// <summary>Yazılı varlıklar: TEXT, MTEXT, ATTRIB (blok etiketi).</summary>
    internal static class Yazi
    {
        private const int MetinSinir = 400;

        public static EntityKaydi Text(DBText t, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(t, ebeveyn, derinlik);

            try { k.Metin = Ortak.TekSatir(t.TextString, MetinSinir); }
            catch { }

            try { k.KonumAta(t.Position.X, t.Position.Y, t.Position.Z); }
            catch { }

            Ortak.Kutu(t, k);
            return k;
        }

        public static EntityKaydi MText(MText m, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(m, ebeveyn, derinlik);

            try { k.Metin = Ortak.TekSatir(m.Text, MetinSinir); }
            catch
            {
                try { k.Metin = Ortak.TekSatir(m.Contents, MetinSinir); }
                catch { }
            }

            try { k.KonumAta(m.Location.X, m.Location.Y, m.Location.Z); }
            catch { }

            Ortak.Kutu(m, k);
            return k;
        }

        public static EntityKaydi Attrib(AttributeReference a, string ebeveyn, int derinlik)
        {
            EntityKaydi k = Ortak.Baslangic(a, ebeveyn, derinlik);

            try { k.Etiket = a.Tag; }
            catch { }

            try { k.Metin = Ortak.TekSatir(a.TextString, MetinSinir); }
            catch { }

            try { k.KonumAta(a.Position.X, a.Position.Y, a.Position.Z); }
            catch { }

            Ortak.Kutu(a, k);
            return k;
        }
    }
}
