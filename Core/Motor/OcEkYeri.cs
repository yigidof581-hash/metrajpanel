namespace MetrajPanel.Core.Motor;

using System;
using System.Collections.Generic;
using System.Linq;

public sealed class Hat
{
    public int Dn { get; }
    public List<Segment> Segmentler { get; }
    public double ToplamUzunlukM { get; }

    public Hat(int dn, List<Segment> segmentler, double toplamUzunlukM)
    {
        Dn = dn;
        Segmentler = segmentler;
        ToplamUzunlukM = toplamUzunlukM;
    }

    public int EkYeriAdet => (int)(ToplamUzunlukM / MaxBoruBoyuM);

    /// <summary>Manşon (boru ek parça) adedi: hat içindeki segment ekleri = segment-1.</summary>
    public int ManSonAdet => Math.Max(0, Segmentler.Count - 1);

    public double MaxBoruBoyuM => 6.0;
}

public sealed class EkYeriSonucu
{
    public int HatSayisi { get; }
    public int ToplamEkYeri { get; }
    public int ToplamManSon { get; }
    public List<Hat> Hatlar { get; }

    public EkYeriSonucu(int hatSayisi, int toplamEkYeri, List<Hat> hatlar, int toplamManSon = 0)
    {
        HatSayisi = hatSayisi;
        ToplamEkYeri = toplamEkYeri;
        Hatlar = hatlar;
        ToplamManSon = toplamManSon;
    }
}

public static class EkYeriMotoru
{
    public static List<Hat> HatlaraGrupla(List<Segment> segmentler, List<int> dnListesi)
    {
        var gruplar = new Dictionary<int, List<Segment>>();
        for (int i = 0; i < segmentler.Count && i < dnListesi.Count; i++)
        {
            var dn = dnListesi[i];
            if (!gruplar.ContainsKey(dn))
                gruplar[dn] = new List<Segment>();
            gruplar[dn].Add(segmentler[i]);
        }

        var hatlar = new List<Hat>();
        foreach (var kvp in gruplar)
        {
            var dn = kvp.Key;
            var seglist = kvp.Value;
            var toplam = seglist.Sum(s => s.Uzunluk);
            hatlar.Add(new Hat(dn, seglist, toplam));
        }

        return hatlar;
    }

    public static EkYeriSonucu EkYeriHesapla(List<Hat> hatlar)
    {
        var toplam = hatlar.Sum(h => h.EkYeriAdet);
        var manSon = hatlar.Sum(h => h.ManSonAdet);
        return new EkYeriSonucu(hatlar.Count, toplam, hatlar, manSon);
    }

    public static List<Segment> CiftSayimOnle(List<Segment> segmentler)
    {
        const double tol = 0.001;
        var benzersiz = new List<Segment>();

        foreach (var s in segmentler)
        {
            var mevcut = false;
            foreach (var b in benzersiz)
            {
                if ((s.Baslangic.Distance(b.Baslangic) < tol && s.Bitis.Distance(b.Bitis) < tol) ||
                    (s.Baslangic.Distance(b.Bitis) < tol && s.Bitis.Distance(b.Baslangic) < tol))
                {
                    mevcut = true;
                    break;
                }
            }
            if (!mevcut)
                benzersiz.Add(s);
        }

        return benzersiz;
    }
}