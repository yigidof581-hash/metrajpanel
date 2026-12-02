using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using OdaOku.Model;

namespace OdaOku.Model
{
    /// <summary>
    /// CizimSonucu → tek satır JSON. Harici kütüphane kullanmaz (panel tarafı Newtonsoft ile okur).
    /// </summary>
    public static class JsonYazici
    {
        public static string Yaz(CizimSonucu s, bool detay, int enFazlaKayit)
        {
            var sb = new StringBuilder(4096);

            sb.Append("{\"ok\":true");
            sb.Append(",\"dosya\":").Append(Json(s.Dosya));
            sb.Append(",\"surum\":").Append(Json(s.Surum));
            sb.Append(",\"birim\":").Append(Json(s.Birim));
            sb.Append(",\"birimKodu\":").Append(s.BirimKodu.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"metreKatsayi\":").Append(CizimSonucu.F(s.MetreKatsayi));

            sb.Append(",\"entitySayisi\":").Append(s.EntitySayisi.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"uzunluk\":").Append(CizimSonucu.F(s.Uzunluk));
            sb.Append(",\"uzunlukMetre\":").Append(CizimSonucu.F(s.Uzunluk * s.MetreKatsayi));
            sb.Append(",\"alan\":").Append(CizimSonucu.F(s.Alan));
            sb.Append(",\"alanMetreKare\":").Append(CizimSonucu.F(s.Alan * s.MetreKatsayi * s.MetreKatsayi));
            sb.Append(",\"hacim\":").Append(CizimSonucu.F(s.Hacim));
            sb.Append(",\"hacimMetreKup\":").Append(CizimSonucu.F(s.Hacim * s.MetreKatsayi * s.MetreKatsayi * s.MetreKatsayi));

            sb.Append(",\"blokSayisi\":").Append(s.BlokSayisi.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"xrefSayisi\":").Append(s.XrefSayisi.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"yaziSayisi\":").Append(s.YaziSayisi.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"hataSayisi\":").Append(s.HataSayisi.ToString(CultureInfo.InvariantCulture));

            sb.Append(",\"tipler\":").Append(SayiSozlugu(s.Tipler));
            sb.Append(",\"katmanlar\":").Append(SayiSozlugu(s.Katmanlar));
            sb.Append(",\"uzunlukTipler\":").Append(OndalikSozlugu(s.UzunlukTipler));
            sb.Append(",\"uzunlukKatmanlar\":").Append(OndalikSozlugu(s.UzunlukKatmanlar));
            sb.Append(",\"uyarilar\":").Append(MetinListesi(s.Uyarilar));

            if (detay)
            {
                int adet = s.Kayitlar.Count;
                bool kirpildi = enFazlaKayit > 0 && adet > enFazlaKayit;
                if (kirpildi) adet = enFazlaKayit;

                sb.Append(",\"kayitSayisi\":").Append(adet.ToString(CultureInfo.InvariantCulture));
                sb.Append(",\"kirpildi\":").Append(kirpildi ? "true" : "false");
                sb.Append(",\"kayitlar\":[");
                for (int i = 0; i < adet; i++)
                {
                    if (i > 0) sb.Append(',');
                    KayitYaz(sb, s.Kayitlar[i]);
                }
                sb.Append(']');
            }

            sb.Append('}');
            return sb.ToString();
        }

        public static string Hata(string mesaj)
        {
            return "{\"ok\":false,\"hata\":" + Json(mesaj) + "}";
        }

        private static void KayitYaz(StringBuilder sb, EntityKaydi k)
        {
            sb.Append("{\"tip\":").Append(Json(k.Tip));
            sb.Append(",\"katman\":").Append(Json(k.Katman));
            sb.Append(",\"handle\":").Append(Json(k.Handle));

            if (k.Ebeveyn != null) sb.Append(",\"ebeveyn\":").Append(Json(k.Ebeveyn));
            if (k.Derinlik > 0) sb.Append(",\"derinlik\":").Append(k.Derinlik.ToString(CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(k.BlokAdi)) sb.Append(",\"blok\":").Append(Json(k.BlokAdi));
            if (!string.IsNullOrEmpty(k.Metin)) sb.Append(",\"metin\":").Append(Json(k.Metin));
            if (!string.IsNullOrEmpty(k.Etiket)) sb.Append(",\"etiket\":").Append(Json(k.Etiket));
            if (!string.IsNullOrEmpty(k.Not)) sb.Append(",\"not\":").Append(Json(k.Not));

            if (k.Uzunluk != 0.0) sb.Append(",\"uzunluk\":").Append(CizimSonucu.F(k.Uzunluk));
            if (k.Alan != 0.0) sb.Append(",\"alan\":").Append(CizimSonucu.F(k.Alan));
            if (k.Hacim != 0.0) sb.Append(",\"hacim\":").Append(CizimSonucu.F(k.Hacim));

            if (k.KonumVar)
            {
                sb.Append(",\"konum\":[")
                  .Append(CizimSonucu.F(k.X)).Append(',')
                  .Append(CizimSonucu.F(k.Y)).Append(',')
                  .Append(CizimSonucu.F(k.Z)).Append(']');
            }

            if (k.SinirVar && k.Kutu != null && k.Kutu.Length == 6)
            {
                sb.Append(",\"kutu\":[");
                for (int i = 0; i < 6; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(CizimSonucu.F(k.Kutu[i]));
                }
                sb.Append(']');
            }

            if (k.Olcek != 1.0) sb.Append(",\"olcek\":").Append(CizimSonucu.F(k.Olcek));
            if (k.Donus != 0.0) sb.Append(",\"donus\":").Append(CizimSonucu.F(k.Donus));

            if (k.Parcalar != null && k.Parcalar.Count > 0)
            {
                sb.Append(",\"parcalar\":[");
                for (int i = 0; i < k.Parcalar.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    double[] p = k.Parcalar[i];
                    sb.Append('[');
                    for (int j = 0; j < p.Length; j++)
                    {
                        if (j > 0) sb.Append(',');
                        sb.Append(CizimSonucu.F(p[j]));
                    }
                    sb.Append(']');
                }
                sb.Append(']');
            }

            sb.Append('}');
        }

        private static string SayiSozlugu(Dictionary<string, int> d)
        {
            var parcalar = d.OrderByDescending(kv => kv.Value)
                            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                            .Select(kv => Json(kv.Key) + ":" + kv.Value.ToString(CultureInfo.InvariantCulture));
            return "{" + string.Join(",", parcalar) + "}";
        }

        private static string OndalikSozlugu(Dictionary<string, double> d)
        {
            var parcalar = d.OrderByDescending(kv => kv.Value)
                            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
                            .Select(kv => Json(kv.Key) + ":" + CizimSonucu.F(kv.Value));
            return "{" + string.Join(",", parcalar) + "}";
        }

        private static string MetinListesi(List<string> liste)        {
            var parcalar = liste.Select(Json);
            return "[" + string.Join(",", parcalar) + "]";
        }

        public static string Json(string s)
        {
            if (s == null) return "null";

            var sb = new StringBuilder(s.Length + 8);
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    case '\b': sb.Append("\\b"); break;
                    case '\f': sb.Append("\\f"); break;
                    default:
                        if (c < 0x20)
                            sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
            return sb.ToString();
        }
    }
}
