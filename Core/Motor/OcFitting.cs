namespace MetrajPanel.Core.Motor;

using System;
using System.Collections.Generic;
using System.Linq;

public sealed class FittingKarari
{
    public string Tur { get; }
    public Dugum Dugum { get; }
    public double? Aci { get; }
    public bool DnDegisikligi { get; }

    public FittingKarari(string tur, Dugum dugum, double? aci = null, bool dnDegisikligi = false)
    {
        Tur = tur;
        Dugum = dugum;
        Aci = aci;
        DnDegisikligi = dnDegisikligi;
    }
}

public static class FittingMotoru
{
    public static List<FittingKarari> FittingKarari(Dugum dugum, Dictionary<string, object> kurallar)
    {
        var kollar = dugum.BagliSegmentler;
        var sonuclar = new List<FittingKarari>();

        if (kollar.Count == 0)
        {
            return new List<FittingKarari> { new FittingKarari("YOK", dugum) };
        }

        if (kollar.Count == 1)
        {
            return new List<FittingKarari> { new FittingKarari("DUZ_HAT", dugum) };
        }

        if (kollar.Count == 2)
        {
            var aci = DugumKurma.IkiSegmentArasiAci(kollar[0], kollar[1]);
            var duzHatAci = GetDouble(kurallar, "duz_hat_aci", 150.0);

            // 1. DÜZ HAT → redüksiyon (DN değişiyorsa) veya hiçbir şey (DN aynıysa)
            if (aci >= duzHatAci)
            {
                var dnDegisti = GetBool(kurallar, "dn_kontrol_aktif", false);
                return new List<FittingKarari>
                {
                    new FittingKarari(
                        dnDegisti ? "REDUKSYON" : "DUZ_HAT",
                        dugum,
                        aci,
                        dnDegisti)
                };
            }

            // 2. MEKANİK TE (profil kurallarına bağlı)
            var mekanikTeAktif = GetBool(kurallar, "mekanik_te_aktif", false);
            if (mekanikTeAktif && MekanikTeUygun(kollar, kurallar))
            {
                return new List<FittingKarari> { new FittingKarari("TE", dugum, aci) };
            }

            // 3. DİRSEK
            var dirsekMinAci = GetDouble(kurallar, "dirsek_min_aci", 25.0);
            if (aci >= dirsekMinAci)
            {
                return new List<FittingKarari> { new FittingKarari("DIRSEK", dugum, aci) };
            }

            return new List<FittingKarari> { new FittingKarari("YOK", dugum, aci) };
        }

        if (kollar.Count >= 3)
        {
            return new List<FittingKarari> { new FittingKarari("TE", dugum) };
        }

        return new List<FittingKarari> { new FittingKarari("YOK", dugum) };
    }

    private static bool MekanikTeUygun(List<Segment> kollar, Dictionary<string, object> kurallar)
    {
        if (kollar.Count != 2) return false;
        var aci = DugumKurma.IkiSegmentArasiAci(kollar[0], kollar[1]);
        var minAci = GetDouble(kurallar, "bransman_aci_min", 20.0);
        var maxAci = GetDouble(kurallar, "bransman_aci_max", 160.0);
        return minAci <= aci && aci <= maxAci;
    }

    private static double GetDouble(Dictionary<string, object> dict, string key, double defaultValue)
    {
        if (dict.TryGetValue(key, out var value) && value is double d) return d;
        if (value is int i) return i;
        return defaultValue;
    }

    private static bool GetBool(Dictionary<string, object> dict, string key, bool defaultValue)
    {
        if (dict.TryGetValue(key, out var value) && value is bool b) return b;
        return defaultValue;
    }
}