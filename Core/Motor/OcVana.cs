// ocERP/yeni proje portu: faz5 — Vana / Kelepçe Yönetimi (Tüm Mekanik Disiplinler)
// .NET Framework 4.8, AutoCAD 2021 uyumlu
// Sadece System, System.Collections.Generic, System.Linq.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    #region Tesisat Profili ve Vana Tipleri

    /// <summary>
    /// Mekanik tesisat disiplinleri (profil).
    /// </summary>
    public enum VanaTesisatProfili
    {
        Bilinmiyor = 0,
        Yangin = 1,           // Yangın söndürme (sprinkler, hidrant, yangın dolabı)
        PPR = 2,              // PPR boru sistemleri (sıcak/soğuk su)
        PVC = 3,              // PVC boru sistemleri (atik su, yağmur suyu)
        Isitma = 4,           // Isıtma sistemleri (radyatör, soba, ısıtıcı)
        TemizSu = 5,          // Temiz su dağıtımı (içme suyu, PPR/PEX/Çelik)
        AtikSu = 6,           // Atık su / yağmur suyu (PVC, PP, HDPE)
        Dogalgaz = 7,         // Doğalgaz dağıtımı (çelik, peçeli, kauçuk)
        BasincliHava = 8,     // Basınçlı hava / pneümatik sistemler
        Havalandirma = 9,     // Havalandırma / klima kanalları (damper, kapak)
        Izolasyon = 10        // İzolasyon malzemeleri (kauçuk, cam yünü, elastomerik)
    }

    /// <summary>
    /// Vana türleri — TÜM DİSİPLİNLER.
    /// Not: Aynı tip farklı profillerde geçebilir (örn. KüreselVana hem PPR hem Doğalgaz'da).
    /// </summary>
    public enum VanaTipi
    {
        Bilinmiyor = 0,

        // --- Ortak / Genel ---
        Kelepce = 1,              // Grooved kelepçe (yangın, suya, gazda ortak)
        Flans = 2,                // Flanşlı bağlantı
        KapamaVana = 3,           // Genel kapama vanası (gate/ball)
        KupesVana = 4,            // Küpés vana (radyatör giriş/çıkış)
        OtomatikHavaTahliye = 5,  // Otomatik hava tahliye vanası (havalandırma, ısıtma)
        ManuelHavaTahliye = 6,    // Manuel hava tahliye (köşe vana)
        Filtre = 7,               // Filtre / çamur tutucu
        BasincOlcumNoktasi = 8,   // Basınç ölçüm noktası (manometre bağlantısı)
        DebiOlcumOrofi = 9,       // Debi ölçüm orifi / venturi

        // --- Yangın (Yangın) ---
        NRV = 20,                 // Non-Return Valve (geri akış önleyici / kontrol vanası)
        PitotVana = 21,           // Pitot vana (debi ölçüm test)
        YanginDolabi = 22,        // Yangın dolabı vanası (açma/kapama)
        HidrantVana = 23,         // Hidrant vanası (yumruk/küresel)
        AlarmVana = 24,           // Alarm vanası (basınç farklı / akış anahtarı)
        DelikliLevha = 25,        // Delikli levha (orifice plate)
        SprinklerKontrolVana = 26,// Sprinkler kontrol vanası (pre-action, deluge)

        // --- PPR / Temiz Su / Isıtma (Polipropilen sistemler) ---
        PPR_KureselVana = 40,     // PPR Küresel vana (ball valve)
        PPR_Kepce = 41,           // PPR Kelepçe (elektroerime / kaynaklı)
        PPR_Tee = 42,             // PPR Tee (üçlü)
        PPR_Donus = 43,           // PPR Dönüş (dirsek 45/90)
        PPR_Nipple = 44,          // PPR Nipple (uzatma)
        PPR_Reduksiyon = 45,      // PPR Redüksiyon
        PPR_EndCap = 46,          // PPR End Cap (sonlandırma)
        PPR_RadyatorVana = 47,    // PPR Radyatör vanası (termostatik başlıklı)
        PPR_BypassVana = 48,      // PPR Bypass vanası

        // --- PVC / Atık Su / Yağmur Suyu ---
        PVC_Kepce = 60,           // PVC Kelepçe (kauçuk contalı / flanslı)
        PVC_KapamaVana = 61,      // PVC Kapama vanası (küresel / kepçe)
        PVC_TemizlemeKapo = 62,   // PVC Temizleme kapağı (rogon)
        PVC_Sifon = 63,           // PVC Sifon / köşe
        PVC_HavaAdemi = 64,       // PVC Hava ademi (yüzlü vana)
        PVC_YuzluKontrolVana = 65,// PVC Yüzdürme kontrollü vana

        // --- Doğalgaz ---
        Gaz_KureselVana = 80,     // Gaz küresel vana (tam geçiş, PN16/25)
        Gaz_GuvenlikVana = 81,    // Gaz güvenlik vanası (basınç sınırlayıcı)
        Gaz_Regulator = 82,       // Gaz basınç regulatörü
        Gaz_SelenoidVana = 83,    // Gaz selenoid vanası (manyetik)
        Gaz_EsnekBoruBaglanti = 84,// Gaz esnek boru bağlantı seti
        Gaz_AparatVana = 85,      // Gaz aparat vanası (ocak, kazan giriş)

        // --- Basınçlı Hava ---
        Hava_KureselVana = 100,   // Hava küresel vana
        Hava_KontrolVana = 101,   // Hava kontrol vanası (iğne / akış kontrol)
        Hava_HizliBaglanti = 102, // Hava hızlı bağlantı (quick coupler)
        Hava_YagAyristi = 103,    // Hava yağ ayırıcı
        Hava_FiltreRegulator = 104,// Hava filtre + regulatör (FRL)

        // --- Havalandırma / Klima ---
        Damper_Hava = 120,        // Hava dampers (kapak, motorlu/manuel)
        Damper_Duman = 121,       // Duman dampers (yangın + havalandırma)
        Damper_Kontrol = 122,     // Kontrol dampers (VAV, CAV)
        KanatVana = 123,          // Kanat vana (butterfly - kanal başlangıcı)
        EsnekKanalBaglanti = 124, // Esnek kanal bağlantı (flex connector)
        SesSusturucu = 125,       // Ses süstürücü (kanal içi)

        // --- İzolasyon (Malzeme olarak vana/fitting'e eklenir) ---
        Izolasyon_Kauçuk = 140,   // Kauçuk izolasyon (Armaflex vb.)
        Izolasyon_CamYunu = 141,  // Cam yünü izolasyon (folyolu)
        Izolasyon_Elastomerik = 142,// Elastomerik köpük izolasyon
        Izolasyon_PVC_Jakka = 143 // PVC jaket izolasyon (dış mekan)
    }

    /// <summary>
    /// Profil → Geçerli VanaTipleri eşleşmesi yardımcıları.
    /// </summary>
    public static class VanaTipiYardimci
    {
        private static readonly Dictionary<VanaTesisatProfili, VanaTipi[]> ProfilVanaMap = new Dictionary<VanaTesisatProfili, VanaTipi[]>
        {
            { VanaTesisatProfili.Yangin, new[]
                { VanaTipi.Kelepce, VanaTipi.Flans, VanaTipi.KapamaVana, VanaTipi.NRV, VanaTipi.PitotVana,
                  VanaTipi.YanginDolabi, VanaTipi.HidrantVana, VanaTipi.AlarmVana, VanaTipi.DelikliLevha, VanaTipi.SprinklerKontrolVana,
                  VanaTipi.OtomatikHavaTahliye, VanaTipi.ManuelHavaTahliye, VanaTipi.BasincOlcumNoktasi, VanaTipi.DebiOlcumOrofi } },

            { VanaTesisatProfili.PPR, new[]
                { VanaTipi.Kelepce, VanaTipi.KapamaVana, VanaTipi.KupesVana, VanaTipi.OtomatikHavaTahliye, VanaTipi.ManuelHavaTahliye,
                  VanaTipi.Filtre, VanaTipi.BasincOlcumNoktasi,
                  VanaTipi.PPR_KureselVana, VanaTipi.PPR_Kepce, VanaTipi.PPR_Tee, VanaTipi.PPR_Donus,
                  VanaTipi.PPR_Nipple, VanaTipi.PPR_Reduksiyon, VanaTipi.PPR_EndCap, VanaTipi.PPR_RadyatorVana, VanaTipi.PPR_BypassVana } },

            { VanaTesisatProfili.TemizSu, new[]
                { VanaTipi.Kelepce, VanaTipi.Flans, VanaTipi.KapamaVana, VanaTipi.NRV, VanaTipi.KupesVana,
                  VanaTipi.OtomatikHavaTahliye, VanaTipi.ManuelHavaTahliye, VanaTipi.Filtre,
                  VanaTipi.BasincOlcumNoktasi, VanaTipi.DebiOlcumOrofi,
                  VanaTipi.PPR_KureselVana, VanaTipi.PPR_Kepce, VanaTipi.PPR_Tee, VanaTipi.PPR_Donus,
                  VanaTipi.PPR_Nipple, VanaTipi.PPR_Reduksiyon, VanaTipi.PPR_EndCap } },

            { VanaTesisatProfili.Isitma, new[]
                { VanaTipi.Kelepce, VanaTipi.Flans, VanaTipi.KapamaVana, VanaTipi.KupesVana,
                  VanaTipi.OtomatikHavaTahliye, VanaTipi.ManuelHavaTahliye, VanaTipi.Filtre,
                  VanaTipi.BasincOlcumNoktasi, VanaTipi.DebiOlcumOrofi,
                  VanaTipi.PPR_KureselVana, VanaTipi.PPR_RadyatorVana, VanaTipi.PPR_BypassVana } },

            { VanaTesisatProfili.PVC, new[]
                { VanaTipi.Kelepce, VanaTipi.KapamaVana, VanaTipi.PVC_Kepce, VanaTipi.PVC_KapamaVana,
                  VanaTipi.PVC_TemizlemeKapo, VanaTipi.PVC_Sifon, VanaTipi.PVC_HavaAdemi, VanaTipi.PVC_YuzluKontrolVana } },

            { VanaTesisatProfili.AtikSu, new[]
                { VanaTipi.Kelepce, VanaTipi.KapamaVana, VanaTipi.PVC_Kepce, VanaTipi.PVC_KapamaVana,
                  VanaTipi.PVC_TemizlemeKapo, VanaTipi.PVC_Sifon, VanaTipi.PVC_HavaAdemi, VanaTipi.PVC_YuzluKontrolVana } },

            { VanaTesisatProfili.Dogalgaz, new[]
                { VanaTipi.Kelepce, VanaTipi.Flans, VanaTipi.KapamaVana, VanaTipi.NRV,
                  VanaTipi.Gaz_KureselVana, VanaTipi.Gaz_GuvenlikVana, VanaTipi.Gaz_Regulator,
                  VanaTipi.Gaz_SelenoidVana, VanaTipi.Gaz_EsnekBoruBaglanti, VanaTipi.Gaz_AparatVana,
                  VanaTipi.BasincOlcumNoktasi } },

            { VanaTesisatProfili.BasincliHava, new[]
                { VanaTipi.Kelepce, VanaTipi.Flans, VanaTipi.KapamaVana, VanaTipi.NRV,
                  VanaTipi.Hava_KureselVana, VanaTipi.Hava_KontrolVana, VanaTipi.Hava_HizliBaglanti,
                  VanaTipi.Hava_YagAyristi, VanaTipi.Hava_FiltreRegulator,
                  VanaTipi.OtomatikHavaTahliye, VanaTipi.ManuelHavaTahliye, VanaTipi.BasincOlcumNoktasi } },

            { VanaTesisatProfili.Havalandirma, new[]
                { VanaTipi.Damper_Hava, VanaTipi.Damper_Duman, VanaTipi.Damper_Kontrol,
                  VanaTipi.KanatVana, VanaTipi.EsnekKanalBaglanti, VanaTipi.SesSusturucu,
                  VanaTipi.OtomatikHavaTahliye, VanaTipi.ManuelHavaTahliye } },

            { VanaTesisatProfili.Izolasyon, new[]
                { VanaTipi.Izolasyon_Kauçuk, VanaTipi.Izolasyon_CamYunu, VanaTipi.Izolasyon_Elastomerik, VanaTipi.Izolasyon_PVC_Jakka } }
        };

        /// <summary>
        /// Profil için geçerli vana tiplerini döner.
        /// </summary>
        public static VanaTipi[] ProfillereGoreVanaTipleri(VanaTesisatProfili profil)
        {
            if (ProfilVanaMap.TryGetValue(profil, out var tipler))
                return tipler;
            return new[] { VanaTipi.Bilinmiyor };
        }

        /// <summary>
        /// Vana tipinin hangi profillerde geçerli olduğunu döner.
        /// </summary>
        public static List<VanaTesisatProfili> VanaTipininProfilleri(VanaTipi tip)
        {
            var sonuc = new List<VanaTesisatProfili>();
            foreach (var kvp in ProfilVanaMap)
            {
                if (kvp.Value.Contains(tip))
                    sonuc.Add(kvp.Key);
            }
            return sonuc;
        }

        /// <summary>
        /// Vana tipinin profil için geçerli olup olmadığını kontrol eder.
        /// </summary>
        public static bool ProfilIcinGecerliMi(VanaTesisatProfili profil, VanaTipi tip)
        {
            return ProfillereGoreVanaTipleri(profil).Contains(tip);
        }
    }

    /// <summary>
    /// Vana bilgi kaydı — Tüm disiplinler için.
    /// </summary>
    public sealed class VanaBilgisi
    {
        public VanaTesisatProfili Profil { get; set; } = VanaTesisatProfili.Bilinmiyor;
        public VanaTipi Tip { get; set; } = VanaTipi.Bilinmiyor;
        public int DN { get; set; } = 0;              // Nominal çap (mm)
        public string Konum { get; set; } = string.Empty; // Örn: "Kat1-Kolon A", "Su Deposu Giriş"
        public int Adet { get; set; } = 1;
        public string BlokAdi { get; set; } = string.Empty; // AutoCAD blok adı (opsiyonel)
        public string Aciklama { get; set; } = string.Empty;
        public double? BasincAyariBar { get; set; }   // İş/kg, regulatör, güvenlik vanası için basınç ayarı (bar)
        public double? KvDegeri { get; set; }         // Akış katsayısı (m³/saat/bar^0.5)
        public string Malzeme { get; set; } = string.Empty; // Malzeme: "Çelik", "PPR", "PVC", "Pीत", "Bakır", "HDPE"
        public double? BasincSinifiPN { get; set; }   // Basınç sınıfı (PN10, PN16, PN25, PN40)
        public bool IzolasyonVarMi { get; set; } = false;
        public VanaTipi? IzolasyonTipi { get; set; }  // Eğer izolasyon varsa tipi
    }

    /// <summary>
    /// Kelepçe / su deposu / kollektör / hava deposu kayıt yapısı.
    /// </summary>
    public sealed class KelepceKaydi
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N").Substring(0, 8);
        public VanaTesisatProfili Profil { get; set; } = VanaTesisatProfili.Bilinmiyor;
        public string Ad { get; set; } = string.Empty;        // Örn: "Ana Kelepçe", "Yangın Dolabı Kelepçesi", "Hava Deposu"
        public string Tur { get; set; } = "Kelepce";          // "Kelepce" | "SuDeposu" | "Kollektor" | "HavaDeposu" | "GazRegulatorGrubu"
        public int DN { get; set; } = 0;                      // Nominal çap (mm)
        public string Konum { get; set; } = string.Empty;     // Konum bilgisi
        public int Adet { get; set; } = 1;
        public List<VanaBilgisi> Vanalar { get; set; } = new List<VanaBilgisi>(); // Bu kelepçeye bağlı vanalar
        public string Aciklama { get; set; } = string.Empty;
        public double? BasincBar { get; set; }                // Depo/regulator için çalışma basıncı
        public double? HacimLitre { get; set; }               // Depo hacmi (litre)
        public DateTime OlusturmaZamani { get; set; } = DateTime.Now;
    }

    #endregion

    #region Vana Motoru

    /// <summary>
    /// Vana ve kelepçe yönetim motoru (saf mantık, UI/AutoCAD bağımlılığı yok).
    /// </summary>
    public static class VanaMotoru
    {
        private static readonly List<VanaBilgisi> _vanalar = new List<VanaBilgisi>();
        private static readonly List<KelepceKaydi> _kelepceler = new List<KelepceKaydi>();

        /// <summary>
        /// Tüm vanaları temizler (test/yeniden başlatma için).
        /// </summary>
        public static void Temizle()
        {
            _vanalar.Clear();
            _kelepceler.Clear();
        }

        // -------------------- Vana İşlemleri --------------------

        /// <summary>
        /// Yeni vana ekler (tüm disiplinler için).
        /// </summary>
        /// <param name="profil">Tesisat profili (Yangin, PPR, PVC, Isitma, TemizSu, AtikSu, Dogalgaz, BasincliHava, Havalandirma, Izolasyon).</param>
        /// <param name="tip">Vana tipi (profil için geçerli olmalı).</param>
        /// <param name="dn">Nominal çap (mm).</param>
        /// <param name="konum">Konum bilgisi.</param>
        /// <param name="adet">Adet (varsayılan 1).</param>
        /// <param name="blokAdi">AutoCAD blok adı (opsiyonel).</param>
        /// <param name="aciklama">Açıklama (opsiyonel).</param>
        /// <param name="malzeme">Malzeme (opsiyonel: Çelik, PPR, PVC, Bakır, HDPE, Kauçuk...).</param>
        /// <param name="basincSinifiPN">Basınç sınıfı PN (opsiyonel: 10, 16, 25, 40).</param>
        /// <param name="basincAyariBar">Basınç ayarı (bar, opsiyonel: güvenlik/regulator/İş/kg vanası).</param>
        /// <param name="kvDegeri">Kv değeri (opsiyonel).</param>
        /// <param name="izolasyonVarMi">İzolasyon var mı.</param>
        /// <param name="izolasyonTipi">İzolasyon tipi (Izolasyon_Kauçuk, Izolasyon_CamYunu...).</param>
        /// <returns>Eklenen vana kaydı.</returns>
        public static VanaBilgisi Ekle(
            VanaTesisatProfili profil,
            VanaTipi tip,
            int dn,
            string konum,
            int adet = 1,
            string blokAdi = "",
            string aciklama = "",
            string malzeme = "",
            double? basincSinifiPN = null,
            double? basincAyariBar = null,
            double? kvDegeri = null,
            bool izolasyonVarMi = false,
            VanaTipi? izolasyonTipi = null)
        {
            if (dn <= 0) throw new ArgumentOutOfRangeException(nameof(dn), "DN pozitif olmalıdır.");
            if (adet <= 0) throw new ArgumentOutOfRangeException(nameof(adet), "Adet pozitif olmalıdır.");
            if (string.IsNullOrWhiteSpace(konum)) throw new ArgumentException("Konum boş olamaz.", nameof(konum));
            if (!VanaTipiYardimci.ProfilIcinGecerliMi(profil, tip))
                throw new ArgumentException($"Vana tipi '{tip}' profil '{profil}' için geçerli değil.", nameof(tip));

            var vana = new VanaBilgisi
            {
                Profil = profil,
                Tip = tip,
                DN = dn,
                Konum = konum.Trim(),
                Adet = adet,
                BlokAdi = blokAdi?.Trim() ?? string.Empty,
                Aciklama = aciklama?.Trim() ?? string.Empty,
                Malzeme = malzeme?.Trim() ?? string.Empty,
                BasincSinifiPN = basincSinifiPN,
                BasincAyariBar = basincAyariBar,
                KvDegeri = kvDegeri,
                IzolasyonVarMi = izolasyonVarMi,
                IzolasyonTipi = izolasyonTipi
            };

            _vanalar.Add(vana);
            return vana;
        }

        /// <summary>
        /// Basit ekleme (profil=Yangin, varsayılanlar).
        /// </summary>
        public static VanaBilgisi Ekle(VanaTipi tip, int dn, string konum, int adet = 1,
            string blokAdi = "", string aciklama = "", double? basincAyariBar = null, double? kvDegeri = null)
        {
            return Ekle(VanaTesisatProfili.Yangin, tip, dn, konum, adet, blokAdi, aciklama, "", null, basincAyariBar, kvDegeri, false, null);
        }

        /// <summary>
        /// Mevcut bir vanayı günceller (index'e göre).
        /// </summary>
        public static bool Guncelle(int index, VanaBilgisi yeniVana)
        {
            if (index < 0 || index >= _vanalar.Count) return false;
            if (yeniVana == null) throw new ArgumentNullException(nameof(yeniVana));
            if (!VanaTipiYardimci.ProfilIcinGecerliMi(yeniVana.Profil, yeniVana.Tip))
                throw new ArgumentException($"Vana tipi '{yeniVana.Tip}' profil '{yeniVana.Profil}' için geçerli değil.");
            _vanalar[index] = yeniVana;
            return true;
        }

        /// <summary>
        /// İndex'e göre vana siler.
        /// </summary>
        public static bool Sil(int index)
        {
            if (index < 0 || index >= _vanalar.Count) return false;
            _vanalar.RemoveAt(index);
            return true;
        }

        /// <summary>
        /// Tüm vanaları listeler (salt okunur kopya).
        /// </summary>
        public static List<VanaBilgisi> Listele()
        {
            return new List<VanaBilgisi>(_vanalar);
        }

        /// <summary>
        /// Profile göre vanaları filtreler.
        /// </summary>
        public static List<VanaBilgisi> Listele(VanaTesisatProfili profil)
        {
            return _vanalar.Where(v => v.Profil == profil).ToList();
        }

        /// <summary>
        /// Tipine göre vanaları filtreler.
        /// </summary>
        public static List<VanaBilgisi> Listele(VanaTipi tip)
        {
            return _vanalar.Where(v => v.Tip == tip).ToList();
        }

        /// <summary>
        /// Profile ve tipe göre vanaları filtreler.
        /// </summary>
        public static List<VanaBilgisi> Listele(VanaTesisatProfili profil, VanaTipi tip)
        {
            return _vanalar.Where(v => v.Profil == profil && v.Tip == tip).ToList();
        }

        /// <summary>
        /// Konuma göre vanaları filtreler (büyük/küçük harf duyarsız, kısmi eşleşme).
        /// </summary>
        public static List<VanaBilgisi> ListeleKonumIle(string konumParcasi)
        {
            if (string.IsNullOrWhiteSpace(konumParcasi)) return new List<VanaBilgisi>();
            string aranan = konumParcasi.Trim().ToUpperInvariant();
            return _vanalar.Where(v => v.Konum.ToUpperInvariant().Contains(aranan)).ToList();
        }

        /// <summary>
        /// Vana özeti üretir (profil ve tip bazında adet ve toplam DN).
        /// </summary>
        public static VanaOzet Ozetle()
        {
            var ozet = new VanaOzet
            {
                ToplamVanaAdedi = _vanalar.Count,
                ToplamAdet = _vanalar.Sum(v => v.Adet),
                ProfilBazliAdet = new Dictionary<VanaTesisatProfili, int>(),
                TipBazliAdet = new Dictionary<VanaTipi, int>(),
                TipBazliToplamDn = new Dictionary<VanaTipi, int>(),
                KonumBazliAdet = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            };

            foreach (var v in _vanalar)
            {
                if (!ozet.ProfilBazliAdet.ContainsKey(v.Profil)) ozet.ProfilBazliAdet[v.Profil] = 0;
                ozet.ProfilBazliAdet[v.Profil] += v.Adet;

                if (!ozet.TipBazliAdet.ContainsKey(v.Tip)) ozet.TipBazliAdet[v.Tip] = 0;
                ozet.TipBazliAdet[v.Tip] += v.Adet;

                if (!ozet.TipBazliToplamDn.ContainsKey(v.Tip)) ozet.TipBazliToplamDn[v.Tip] = 0;
                ozet.TipBazliToplamDn[v.Tip] += v.DN * v.Adet;

                if (!ozet.KonumBazliAdet.ContainsKey(v.Konum)) ozet.KonumBazliAdet[v.Konum] = 0;
                ozet.KonumBazliAdet[v.Konum] += v.Adet;
            }

            return ozet;
        }

        /// <summary>
        /// Profil bazlı özet.
        /// </summary>
        public static VanaOzet Ozetle(VanaTesisatProfili profil)
        {
            var profilVanalar = _vanalar.Where(v => v.Profil == profil).ToList();
            var ozet = new VanaOzet
            {
                ToplamVanaAdedi = profilVanalar.Count,
                ToplamAdet = profilVanalar.Sum(v => v.Adet),
                ProfilBazliAdet = new Dictionary<VanaTesisatProfili, int>(),
                TipBazliAdet = new Dictionary<VanaTipi, int>(),
                TipBazliToplamDn = new Dictionary<VanaTipi, int>(),
                KonumBazliAdet = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            };

            ozet.ProfilBazliAdet[profil] = ozet.ToplamAdet;

            foreach (var v in profilVanalar)
            {
                if (!ozet.TipBazliAdet.ContainsKey(v.Tip)) ozet.TipBazliAdet[v.Tip] = 0;
                ozet.TipBazliAdet[v.Tip] += v.Adet;

                if (!ozet.TipBazliToplamDn.ContainsKey(v.Tip)) ozet.TipBazliToplamDn[v.Tip] = 0;
                ozet.TipBazliToplamDn[v.Tip] += v.DN * v.Adet;

                if (!ozet.KonumBazliAdet.ContainsKey(v.Konum)) ozet.KonumBazliAdet[v.Konum] = 0;
                ozet.KonumBazliAdet[v.Konum] += v.Adet;
            }

            return ozet;
        }

        // -------------------- Kelepçe İşlemleri --------------------

        /// <summary>
        /// Yeni kelepçe/su deposu/kollektör/hava deposu/gaz grup ekler.
        /// </summary>
        public static KelepceKaydi KelepceEkle(
            VanaTesisatProfili profil,
            string ad,
            string tur,
            int dn,
            string konum,
            int adet = 1,
            string aciklama = "",
            double? basincBar = null,
            double? hacimLitre = null)
        {
            if (string.IsNullOrWhiteSpace(ad)) throw new ArgumentException("Ad boş olamaz.", nameof(ad));
            if (string.IsNullOrWhiteSpace(tur)) throw new ArgumentException("Tür boş olamaz.", nameof(tur));
            if (dn <= 0) throw new ArgumentOutOfRangeException(nameof(dn), "DN pozitif olmalıdır.");
            if (adet <= 0) throw new ArgumentOutOfRangeException(nameof(adet), "Adet pozitif olmalıdır.");
            if (string.IsNullOrWhiteSpace(konum)) throw new ArgumentException("Konum boş olamaz.", nameof(konum));

            var kayit = new KelepceKaydi
            {
                Profil = profil,
                Ad = ad.Trim(),
                Tur = tur.Trim(),
                DN = dn,
                Konum = konum.Trim(),
                Adet = adet,
                Aciklama = aciklama?.Trim() ?? string.Empty,
                BasincBar = basincBar,
                HacimLitre = hacimLitre
            };

            _kelepceler.Add(kayit);
            return kayit;
        }

        /// <summary>
        /// Basit kelepçe ekleme (profil=Yangin).
        /// </summary>
        public static KelepceKaydi KelepceEkle(string ad, string tur, int dn, string konum, int adet = 1, string aciklama = "")
        {
            return KelepceEkle(VanaTesisatProfili.Yangin, ad, tur, dn, konum, adet, aciklama, null, null);
        }

        /// <summary>
        /// Kelepçeye vana bağlar.
        /// </summary>
        public static bool KelepceyeVanaBagla(string kelepceId, VanaBilgisi vana)
        {
            var kelepce = _kelepceler.FirstOrDefault(k => k.Id == kelepceId);
            if (kelepce == null || vana == null) return false;
            // Profil uyumu kontrolü
            if (kelepce.Profil != vana.Profil && vana.Profil != VanaTesisatProfili.Bilinmiyor)
            {
                // Uyarı ama engelleme (esnek olsun)
            }
            kelepce.Vanalar.Add(vana);
            return true;
        }

        /// <summary>
        /// Tüm kelepçeleri listeler.
        /// </summary>
        public static List<KelepceKaydi> KelepceleriListele()
        {
            return new List<KelepceKaydi>(_kelepceler);
        }

        /// <summary>
        /// Profile göre kelepçeleri listeler.
        /// </summary>
        public static List<KelepceKaydi> KelepceleriListele(VanaTesisatProfili profil)
        {
            return _kelepceler.Where(k => k.Profil == profil).ToList();
        }

        /// <summary>
        /// Kelepçe özeti.
        /// </summary>
        public static KelepceOzet KelepceOzetle()
        {
            var ozet = new KelepceOzet
            {
                ToplamKelepceAdedi = _kelepceler.Count,
                ToplamVanaAdedi = _kelepceler.Sum(k => k.Vanalar.Count),
                ProfilBazliAdet = new Dictionary<VanaTesisatProfili, int>(),
                TurBazliAdet = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            };

            foreach (var k in _kelepceler)
            {
                if (!ozet.ProfilBazliAdet.ContainsKey(k.Profil)) ozet.ProfilBazliAdet[k.Profil] = 0;
                ozet.ProfilBazliAdet[k.Profil] += k.Adet;

                if (!ozet.TurBazliAdet.ContainsKey(k.Tur)) ozet.TurBazliAdet[k.Tur] = 0;
                ozet.TurBazliAdet[k.Tur] += k.Adet;
            }

            return ozet;
        }

        /// <summary>
        /// Profil bazlı kelepçe özeti.
        /// </summary>
        public static KelepceOzet KelepceOzetle(VanaTesisatProfili profil)
        {
            var profilKelepceler = _kelepceler.Where(k => k.Profil == profil).ToList();
            var ozet = new KelepceOzet
            {
                ToplamKelepceAdedi = profilKelepceler.Count,
                ToplamVanaAdedi = profilKelepceler.Sum(k => k.Vanalar.Count),
                ProfilBazliAdet = new Dictionary<VanaTesisatProfili, int>(),
                TurBazliAdet = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase)
            };

            ozet.ProfilBazliAdet[profil] = profilKelepceler.Sum(k => k.Adet);

            foreach (var k in profilKelepceler)
            {
                if (!ozet.TurBazliAdet.ContainsKey(k.Tur)) ozet.TurBazliAdet[k.Tur] = 0;
                ozet.TurBazliAdet[k.Tur] += k.Adet;
            }

            return ozet;
        }

        // -------------------- BOM Dönüşümü --------------------

        /// <summary>
        /// Vana listesini BOM satırlarına dönüştürür (TÜM PROFİLLER).
        /// Her vana tipi için blok adı ve malzeme kodu eşleştirmesi yapılır.
        /// </summary>
        public static List<BomSatiri> VanadanBomOlustur(
            List<VanaBilgisi> vanalar = null,
            List<BomMalzemeKatalog> katalog = null)
        {
            var kaynak = vanalar ?? _vanalar;
            var sonuc = new List<BomSatiri>();

            if (kaynak == null || kaynak.Count == 0) return sonuc;

            // Vana tiplerini blok adı ve malzeme kodu ile eşleştir (TÜM DİSİPLİNLER)
            var tipiMap = new Dictionary<VanaTipi, (string BlokAdi, string MalzemeKodu, string MalzemeAdi, string Birim, string VarsayilanMalzeme)>
            {
                // Ortak / Genel
                { VanaTipi.Kelepce, ("KELEPCE", "VNA-KLP", "Kelepçe (Grooved)", "Adet", "Çelik") },
                { VanaTipi.Flans, ("FLANS", "VNA-FLN", "Flanş", "Adet", "Çelik") },
                { VanaTipi.KapamaVana, ("KAPAMVANA", "VNA-KAP", "Kapama Vana (Gate/Ball)", "Adet", "Çelik") },
                { VanaTipi.KupesVana, ("KUPESVANA", "VNA-KPS", "Küpés Vana (Radyatör)", "Adet", "Çelik") },
                { VanaTipi.OtomatikHavaTahliye, ("OTHVATLHYE", "VNA-OTH", "Otomatik Hava Tahliye", "Adet", "Çelik/Pीत") },
                { VanaTipi.ManuelHavaTahliye, ("MNHVATLHYE", "VNA-MNH", "Manuel Hava Tahliye", "Adet", "Çelik/Pीत") },
                { VanaTipi.Filtre, ("FILTRE", "VNA-FLT", "Filtre / Çamur Tutucu", "Adet", "Çelik/Pीत") },
                { VanaTipi.BasincOlcumNoktasi, ("BSNCPNKT", "VNA-BSN", "Basınç Ölçüm Noktası", "Adet", "Çelik") },
                { VanaTipi.DebiOlcumOrofi, ("DBORFI", "VNA-ORF", "Debi Ölçüm Orifi", "Adet", "Çelik") },

                // Yangın
                { VanaTipi.NRV, ("NRV", "VNA-NRV", "Geri Akış Önleyici (NRV)", "Adet", "Çelik") },
                { VanaTipi.PitotVana, ("PITOTVANA", "VNA-PITOT", "Pitot Vana (Debi Ölçüm)", "Adet", "Çelik") },
                { VanaTipi.YanginDolabi, ("YANGINDOLABI", "VNA-YD", "Yangın Dolabı Vanası", "Adet", "Çelik") },
                { VanaTipi.HidrantVana, ("HIDRANTVANA", "VNA-HDR", "Hidrant Vanası", "Adet", "Çelik") },
                { VanaTipi.AlarmVana, ("ALARMVANA", "VNA-ALM", "Alarm Vanası (Basınç Farklı)", "Adet", "Çelik") },
                { VanaTipi.DelikliLevha, ("DELIKLILVH", "VNA-DLK", "Delikli Levha (Orifice)", "Adet", "Çelik") },
                { VanaTipi.SprinklerKontrolVana, ("SPRKLKNTRL", "VNA-SPK", "Sprinkler Kontrol Vanası", "Adet", "Çelik") },

                // PPR / Temiz Su / Isıtma
                { VanaTipi.PPR_KureselVana, ("PPRKRSL", "VNA-PPR-KRS", "PPR Küresel Vana", "Adet", "PPR") },
                { VanaTipi.PPR_Kepce, ("PPRKEPCE", "VNA-PPR-KPC", "PPR Kelepçe (Kaynaklı)", "Adet", "PPR") },
                { VanaTipi.PPR_Tee, ("PPRTEE", "VNA-PPR-TEE", "PPR Tee (Üçlü)", "Adet", "PPR") },
                { VanaTipi.PPR_Donus, ("PPRDONUS", "VNA-PPR-DNS", "PPR Dönüş (Dirsek)", "Adet", "PPR") },
                { VanaTipi.PPR_Nipple, ("PPRNIPL", "VNA-PPR-NPL", "PPR Nipple (Uzatma)", "Adet", "PPR") },
                { VanaTipi.PPR_Reduksiyon, ("PPRRED", "VNA-PPR-RED", "PPR Redüksiyon", "Adet", "PPR") },
                { VanaTipi.PPR_EndCap, ("PPRENDCP", "VNA-PPR-ECP", "PPR End Cap (Sonlandırma)", "Adet", "PPR") },
                { VanaTipi.PPR_RadyatorVana, ("PPRRADVNA", "VNA-PPR-RDV", "PPR Radyatör Vana (Termostatik)", "Adet", "PPR") },
                { VanaTipi.PPR_BypassVana, ("PPRBYPVNA", "VNA-PPR-BYP", "PPR Bypass Vana", "Adet", "PPR") },

                // PVC / Atık Su
                { VanaTipi.PVC_Kepce, ("PVCKEPCE", "VNA-PVC-KPC", "PVC Kelepçe (Kontalı)", "Adet", "PVC") },
                { VanaTipi.PVC_KapamaVana, ("PVCKAPVNA", "VNA-PVC-KAP", "PVC Kapama Vana", "Adet", "PVC") },
                { VanaTipi.PVC_TemizlemeKapo, ("PVCTEMKP", "VNA-PVC-TMK", "PVC Temizleme Kapak (Rogon)", "Adet", "PVC") },
                { VanaTipi.PVC_Sifon, ("PVCSIFON", "VNA-PVC-SFN", "PVC Sifon / Köşe", "Adet", "PVC") },
                { VanaTipi.PVC_HavaAdemi, ("PVCHVADM", "VNA-PVC-HAD", "PVC Hava Ademi (Yüzlü)", "Adet", "PVC") },
                { VanaTipi.PVC_YuzluKontrolVana, ("PVCYZLKT", "VNA-PVC-YZK", "PVC Yüzdürme Kontrollü Vana", "Adet", "PVC") },

                // Doğalgaz
                { VanaTipi.Gaz_KureselVana, ("GAZKRSL", "VNA-GAZ-KRS", "Gaz Küresel Vana", "Adet", "Çelik/Pीत") },
                { VanaTipi.Gaz_GuvenlikVana, ("GAZGUVVNA", "VNA-GAZ-GUV", "Gaz Güvenlik Vanası", "Adet", "Çelik/Pीत") },
                { VanaTipi.Gaz_Regulator, ("GAZREG", "VNA-GAZ-REG", "Gaz Basınç Regülatörü", "Adet", "Çelik/Alüminyum") },
                { VanaTipi.Gaz_SelenoidVana, ("GAZSEL", "VNA-GAZ-SEL", "Gaz Selenoid Vana", "Adet", "Çelik/Pीत") },
                { VanaTipi.Gaz_EsnekBoruBaglanti, ("GAZESNEK", "VNA-GAZ-ESN", "Gaz Esnek Boru Bağlantı Seti", "Adet", "Kauçuk/Çelik") },
                { VanaTipi.Gaz_AparatVana, ("GAZAPRTVNA", "VNA-GAZ-APR", "Gaz Aparat Vanası", "Adet", "Çelik/Pीत") },

                // Basınçlı Hava
                { VanaTipi.Hava_KureselVana, ("HAVAKRSL", "VNA-HAV-KRS", "Hava Küresel Vana", "Adet", "Çelik/Alüminyum") },
                { VanaTipi.Hava_KontrolVana, ("HAVAKNTRL", "VNA-HAV-KNT", "Hava Kontrol Vanası (İğne)", "Adet", "Çelik/Alüminyum") },
                { VanaTipi.Hava_HizliBaglanti, ("HAVAHZL", "VNA-HAV-HZL", "Hava Hızlı Bağlantı", "Adet", "Çelik/Plastik") },
                { VanaTipi.Hava_YagAyristi, ("HAVAYAG", "VNA-HAV-YAG", "Hava Yağ Ayırıcı", "Adet", "Alüminyum") },
                { VanaTipi.Hava_FiltreRegulator, ("HAVAFRL", "VNA-HAV-FRL", "Hava Filtre+Regülatör (FRL)", "Adet", "Alüminyum") },

                // Havalandırma
                { VanaTipi.Damper_Hava, ("DMPRHVA", "VNA-DMP-HVA", "Hava Dampers (Kapak)", "Adet", "Galvanize/Çelik") },
                { VanaTipi.Damper_Duman, ("DMPRDUM", "VNA-DMP-DUM", "Duman Dampers", "Adet", "Galvanize/Çelik") },
                { VanaTipi.Damper_Kontrol, ("DMPRKNTRL", "VNA-DMP-KNT", "Kontrol Dampers (VAV/CAV)", "Adet", "Galvanize/Çelik") },
                { VanaTipi.KanatVana, ("KANAT", "VNA-KNT", "Kanat Vana (Butterfly)", "Adet", "Çelik/Dökme Demir") },
                { VanaTipi.EsnekKanalBaglanti, ("ESNEKKNL", "VNA-ESK", "Esnek Kanal Bağlantı (Flex)", "Adet", "Alüminyum/Polyester") },
                { VanaTipi.SesSusturucu, ("SESSSTRC", "VNA-SES", "Ses Süstürücü (Kanal İçi)", "Adet", "Galvanize/İç Yün") },

                // İzolasyon (malzeme olarak eklenir)
                { VanaTipi.Izolasyon_Kauçuk, ("IZO-KAUCUK", "IZO-KAU", "Kauçuk İzolasyon (Armaflex)", "m", "Kauçuk Köpük") },
                { VanaTipi.Izolasyon_CamYunu, ("IZO-CAMYUN", "IZO-CMY", "Cam Yünü İzolasyon (Folyolu)", "m²", "Cam Yünü") },
                { VanaTipi.Izolasyon_Elastomerik, ("IZO-ELAST", "IZO-ELA", "Elastomerik Köpük İzolasyon", "m", "Elastomerik") },
                { VanaTipi.Izolasyon_PVC_Jakka, ("IZO-PVCJKT", "IZO-PVC", "PVC Jaket İzolasyon (Dış Mekan)", "m", "PVC") }
            };

            // Aynı (Profil, Tip, DN, Malzeme) kombinasyonlarını grupla
            var gruplar = kaynak
                .GroupBy(v => new { v.Profil, v.Tip, v.DN, Malzeme = string.IsNullOrWhiteSpace(v.Malzeme) ? tipiMap.ContainsKey(v.Tip) ? tipiMap[v.Tip].VarsayilanMalzeme : "" : v.Malzeme })
                .OrderBy(g => g.Key.Profil.ToString())
                .ThenBy(g => g.Key.Tip.ToString())
                .ThenBy(g => g.Key.DN)
                .ToList();

            foreach (var g in gruplar)
            {
                var tip = g.Key.Tip;
                var dn = g.Key.DN;
                var malzeme = g.Key.Malzeme;
                var blokAdi = tipiMap.ContainsKey(tip) ? tipiMap[tip].BlokAdi : "BILINMIYOR";
                int toplamAdet = g.Sum(v => v.Adet);

                string malzemeKodu = "";
                string malzemeAdi = "";
                string birim = "Adet";
                double birimFiyat = 0.0;

                if (katalog != null && katalog.Count > 0)
                {
                    var kayit = katalog.FirstOrDefault(k =>
                        k.BlokAdi.Equals(blokAdi, StringComparison.OrdinalIgnoreCase) &&
                        (!k.DnMm.HasValue || k.DnMm.Value == 0 || k.DnMm.Value == dn));

                    if (kayit == null)
                    {
                        kayit = katalog.FirstOrDefault(k =>
                            k.BlokAdi.Equals(blokAdi, StringComparison.OrdinalIgnoreCase));
                    }

                    if (kayit != null)
                    {
                        malzemeKodu = kayit.MalzemeKodu;
                        malzemeAdi = kayit.MalzemeAdi;
                        birim = kayit.Birim;
                        birimFiyat = kayit.BirimFiyat;
                    }
                }

                if (string.IsNullOrEmpty(malzemeKodu) && tipiMap.ContainsKey(tip))
                {
                    var varsayilan = tipiMap[tip];
                    malzemeKodu = varsayilan.MalzemeKodu;
                    malzemeAdi = varsayilan.MalzemeAdi;
                    birim = varsayilan.Birim;
                }

                if (string.IsNullOrEmpty(malzemeAdi))
                {
                    malzemeAdi = tip.ToString();
                }

                if (!string.IsNullOrWhiteSpace(malzeme))
                    malzemeAdi += $" ({malzeme})";

                if (dn > 0)
                    malzemeAdi += $" DN{dn}";

                sonuc.Add(new BomSatiri
                {
                    BlokAdi = blokAdi,
                    DnMm = dn,
                    MalzemeKodu = malzemeKodu,
                    MalzemeAdi = malzemeAdi,
                    Birim = birim,
                    Adet = toplamAdet,
                    BirimFiyat = birimFiyat
                });
            }

            return sonuc;
        }

        /// <summary>
        /// Kelepçe listesini BOM satırlarına dönüştürür (kelepçe + bağlı vanalar) — TÜM PROFİLLER.
        /// </summary>
        public static List<BomSatiri> KelepcedenBomOlustur(
            List<KelepceKaydi> kelepceler = null,
            List<BomMalzemeKatalog> katalog = null)
        {
            var kaynak = kelepceler ?? _kelepceler;
            var sonuc = new List<BomSatiri>();

            if (kaynak == null || kaynak.Count == 0) return sonuc;

            foreach (var k in kaynak)
            {
                string blokAdi;
                string varsayilanKod;
                string varsayilanAd;

                switch (k.Tur.ToUpperInvariant())
                {
                    case "SUDEPOSU":
                    case "SU_DEPOSU":
                    case "SUTANKI":
                        blokAdi = "SU_DEPOSU";
                        varsayilanKod = "SDP-001";
                        varsayilanAd = "Su Deposu";
                        break;
                    case "HAVADEPOSU":
                    case "HAVA_DEPOSU":
                    case "HAVATANKI":
                        blokAdi = "HAVA_DEPOSU";
                        varsayilanKod = "HDP-001";
                        varsayilanAd = "Hava Deposu";
                        break;
                    case "KOLLEKTOR":
                    case "KOLEKTOR":
                    case "MANIFOLD":
                        blokAdi = "KOLLEKTOR";
                        varsayilanKod = "KOL-001";
                        varsayilanAd = "Kollektor / Manifold";
                        break;
                    case "GAZREGULATORGRUBU":
                    case "GAZ_REGULATOR_GRUBU":
                    case "GAZGRUP":
                        blokAdi = "GAZ_REGULATOR_GRUBU";
                        varsayilanKod = "GAZ-GRP-001";
                        varsayilanAd = "Gaz Regülatör Grubu";
                        break;
                    case "POMPAGRUBU":
                    case "POMPA_GRUBU":
                        blokAdi = "POMPA_GRUBU";
                        varsayilanKod = "PMP-GRP-001";
                        varsayilanAd = "Pompa Grubu";
                        break;
                    default: // KELEPCE
                        blokAdi = "KELEPCE";
                        varsayilanKod = "KLP-001";
                        varsayilanAd = "Kelepçe";
                        break;
                }

                string malzemeKodu = "";
                string malzemeAdi = "";
                string birim = "Adet";
                double birimFiyat = 0.0;

                if (katalog != null && katalog.Count > 0)
                {
                    var kayit = katalog.FirstOrDefault(kat =>
                        kat.BlokAdi.Equals(blokAdi, StringComparison.OrdinalIgnoreCase) &&
                        (!kat.DnMm.HasValue || kat.DnMm.Value == 0 || kat.DnMm.Value == k.DN));
                    if (kayit == null)
                        kayit = katalog.FirstOrDefault(kat =>
                            kat.BlokAdi.Equals(blokAdi, StringComparison.OrdinalIgnoreCase));

                    if (kayit != null)
                    {
                        malzemeKodu = kayit.MalzemeKodu;
                        malzemeAdi = kayit.MalzemeAdi;
                        birim = kayit.Birim;
                        birimFiyat = kayit.BirimFiyat;
                    }
                }

                if (string.IsNullOrEmpty(malzemeKodu))
                {
                    malzemeKodu = varsayilanKod;
                    malzemeAdi = varsayilanAd;
                }
                else if (k.DN > 0)
                {
                    malzemeAdi += $" DN{k.DN}";
                }

                sonuc.Add(new BomSatiri
                {
                    BlokAdi = blokAdi,
                    DnMm = k.DN,
                    MalzemeKodu = malzemeKodu,
                    MalzemeAdi = malzemeAdi,
                    Birim = birim,
                    Adet = k.Adet,
                    BirimFiyat = birimFiyat
                });

                // Bağlı vanaları da ekle
                if (k.Vanalar != null && k.Vanalar.Count > 0)
                {
                    var vanaBom = VanadanBomOlustur(k.Vanalar, katalog);
                    sonuc.AddRange(vanaBom);
                }
            }

            return sonuc;
        }

        /// <summary>
        /// Profil bazlı BOM oluşturur (vana + kelepçe).
        /// </summary>
        public static List<BomSatiri> ProfilBomOlustur(VanaTesisatProfili profil, List<BomMalzemeKatalog> katalog = null)
        {
            var sonuc = new List<BomSatiri>();
            var profilVanalar = _vanalar.Where(v => v.Profil == profil).ToList();
            var profilKelepceler = _kelepceler.Where(k => k.Profil == profil).ToList();

            sonuc.AddRange(VanadanBomOlustur(profilVanalar, katalog));
            sonuc.AddRange(KelepcedenBomOlustur(profilKelepceler, katalog));

            return sonuc;
        }
    }

    #endregion

    #region Özet Modelleri

    /// <summary>
    /// Vana özeti.
    /// </summary>
    public sealed class VanaOzet
    {
        public int ToplamVanaAdedi { get; set; }
        public int ToplamAdet { get; set; }
        public Dictionary<VanaTesisatProfili, int> ProfilBazliAdet { get; set; }
        public Dictionary<VanaTipi, int> TipBazliAdet { get; set; }
        public Dictionary<VanaTipi, int> TipBazliToplamDn { get; set; }
        public Dictionary<string, int> KonumBazliAdet { get; set; }
    }

    /// <summary>
    /// Kelepçe özeti.
    /// </summary>
    public sealed class KelepceOzet
    {
        public int ToplamKelepceAdedi { get; set; }
        public int ToplamVanaAdedi { get; set; }
        public Dictionary<VanaTesisatProfili, int> ProfilBazliAdet { get; set; }
        public Dictionary<string, int> TurBazliAdet { get; set; }
    }

    #endregion
}