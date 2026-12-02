namespace MetrajPanel.Core
{
    /// <summary>Panelin desteklediği tesisat disiplinleri (profil seçici).</summary>
    public enum TesisatTipi
    {
        /// <summary>Profil seçilmemiş — hiçbir disiplin varsayılmaz (nötr önek).</summary>
        GEN,
        Yangin,
        PPR,
        PVC,
        Isitma,
        TemizSu,
        AtikSuDrenaj,
        Dogalgaz,
        BasincliHava,
        Havalandirma,
        Izolasyon
    }

    /// <summary>
    /// Disiplin → AutoCAD katman/poz öneki. Tek kaynak: panel, motor ve CAD katmanı buradan okur.
    /// Türkçe karakter ve boşluk içermez (katman adı güvenli).
    /// </summary>
    public static class TesisatAdlari
    {
        public static string Onek(TesisatTipi tip)
        {
            switch (tip)
            {
                case TesisatTipi.Yangin: return "YANGIN";
                case TesisatTipi.PPR: return "PPR";
                case TesisatTipi.PVC: return "PVC";
                case TesisatTipi.Isitma: return "ISITMA";
                case TesisatTipi.TemizSu: return "TEMIZSU";
                case TesisatTipi.AtikSuDrenaj: return "ATIKSU";
                case TesisatTipi.Dogalgaz: return "DOGALGAZ";
                case TesisatTipi.BasincliHava: return "BASINCLI_HAVA";
                case TesisatTipi.Havalandirma: return "HAVALANDIRMA";
                case TesisatTipi.Izolasyon: return "IZOLASYON";
                default: return "GEN";
            }
        }
    }
}