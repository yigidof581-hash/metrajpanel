// ocERP/yeni proje portu: motor/snapshot.py (saf kısım)
// OlcumSnapshot veri modeli — disiplinden ve formattan bağımsız.
// lineer: uzunluğu olan her şey (boru) · nokta: INSERT (blok) · alan: kapalı bölge · atlananlar: ölçülemeyen.
using System;
using System.Collections.Generic;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Boru (lineer) ölçüm kaydı.</summary>
    public sealed class BoruPoco
    {
        public string Handle { get; set; } = "";
        public string Layer { get; set; } = "";
        public Point2D Baslangic { get; set; } = new Point2D();
        public Point2D Bitis { get; set; } = new Point2D();
        public double UzunlukM { get; set; }
        /// <summary>Ham çizim uzunluğu (çizim biriminde, ör. mm). Excel/panel "ne ise o" gösterimi için.</summary>
        public double UzunlukHam { get; set; }
        public int? Dn { get; set; }
        public string Bmk { get; set; } = "";
    }

    /// <summary>Blok (nokta) ölçüm kaydı.</summary>
    public sealed class BlokPoco
    {
        public string Handle { get; set; } = "";
        public string Layer { get; set; } = "";
        public string BlokAdi { get; set; } = "";
        public Point2D Konum { get; set; } = new Point2D();
        public int? Dn { get; set; }
    }

    /// <summary>Çizimden toplanan serbest metin (DN / B.M.K / kanal ölçüsü adayı).</summary>
    public sealed class MetinPoco
    {
        public Point2D Konum { get; set; } = new Point2D();
        public string Metin { get; set; } = "";
        public string Layer { get; set; } = "";
    }

    /// <summary>Ölçülemeyen nesne (sessiz kayıp yok).</summary>
    public sealed class AtlananNesne
    {
        public string Handle { get; set; } = "";
        public string EntityTipi { get; set; } = "";
        public string Layer { get; set; } = "";
        public string Neden { get; set; } = "";
        public string Onem { get; set; } = "uyari"; // "kritik" | "uyari" | "bilgi"
    }

    /// <summary>Çıkarım anlık görüntüsü.</summary>
    public sealed class OlcumSnapshot
    {
        public string KaynakDosya { get; set; } = "";
        public string KaynakHash { get; set; } = "";
        public string CizimBirimi { get; set; } = ""; // "mm" / "cm" / "m" / "in"
        public List<BoruPoco> Lineer { get; set; } = new List<BoruPoco>();
        public List<BlokPoco> Nokta { get; set; } = new List<BlokPoco>();
        public List<MetinPoco> Metinler { get; set; } = new List<MetinPoco>();
        public DenetimSonucu Denetim { get; set; }
        public List<object> Alan { get; set; } = new List<object>();
        public List<AtlananNesne> Atlananlar { get; set; } = new List<AtlananNesne>();
        public List<string> Uyarilar { get; set; } = new List<string>();
        public DateTime Olusturma { get; set; } = DateTime.Now;
        public int CikarmaSuresiMs { get; set; }

        public int IslenenNesneSayisi => Lineer.Count + Nokta.Count + Alan.Count;
        public int AtlananNesneSayisi => Atlananlar.Count;
    }
}