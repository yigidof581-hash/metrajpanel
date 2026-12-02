// ocERP/yeni proje portu: faz4 — Jant/Aksesuar Motoru (Tüm Mekanik Tesisat Profilleri)
// AutoCAD/ezdxf/UI YOK. Sadece System, System.Collections.Generic, System.Linq.
using System;
using System.Collections.Generic;
using System.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>Mekanik tesisat profilleri.</summary>
    public enum JantTesisatProfili
    {
        Yangin,
        PPR,
        PVC,
        Isitma,
        TemizSu,
        AtikSu,
        Dogalgaz,
        BasincliHava,
        Havalandirma
    }

    /// <summary>Jant/fitting tipleri (profil-agnostik genel tipler).</summary>
    public enum JantTipi
    {
        Dirsek,
        Te,
        Reduktor,
        Kapama,
        Flans,
        Manson,
        Damper,
        Klep,
        Musluk,
        VanaliKlep
    }

    /// <summary>Profil için geçerli fitting tiplerini döndürür.</summary>
    public static class ProfilFittingKurallari
    {
        private static readonly Dictionary<JantTesisatProfili, HashSet<JantTipi>> _kurallar = new Dictionary<JantTesisatProfili, HashSet<JantTipi>>
        {
            [JantTesisatProfili.Yangin] = new HashSet<JantTipi> { JantTipi.Dirsek, JantTipi.Te, JantTipi.Reduktor, JantTipi.Kapama, JantTipi.Flans, JantTipi.Manson },
            [JantTesisatProfili.PPR] = new HashSet<JantTipi> { JantTipi.Dirsek, JantTipi.Te, JantTipi.Reduktor, JantTipi.Kapama, JantTipi.Flans },
            [JantTesisatProfili.PVC] = new HashSet<JantTipi> { JantTipi.Dirsek, JantTipi.Te, JantTipi.Kapama, JantTipi.Flans },
            [JantTesisatProfili.Isitma] = new HashSet<JantTipi> { JantTipi.Dirsek, JantTipi.Te, JantTipi.Reduktor, JantTipi.Kapama, JantTipi.Flans, JantTipi.Klep, JantTipi.Musluk },
            [JantTesisatProfili.TemizSu] = new HashSet<JantTipi> { JantTipi.Dirsek, JantTipi.Te, JantTipi.Reduktor, JantTipi.Kapama, JantTipi.Flans, JantTipi.Klep, JantTipi.Musluk, JantTipi.VanaliKlep },
            [JantTesisatProfili.AtikSu] = new HashSet<JantTipi> { JantTipi.Dirsek, JantTipi.Te, JantTipi.Reduktor, JantTipi.Kapama, JantTipi.Flans },
            [JantTesisatProfili.Dogalgaz] = new HashSet<JantTipi> { JantTipi.Dirsek, JantTipi.Te, JantTipi.Reduktor, JantTipi.Kapama, JantTipi.Flans, JantTipi.Klep, JantTipi.VanaliKlep },
            [JantTesisatProfili.BasincliHava] = new HashSet<JantTipi> { JantTipi.Dirsek, JantTipi.Te, JantTipi.Reduktor, JantTipi.Kapama, JantTipi.Flans, JantTipi.Klep },
            [JantTesisatProfili.Havalandirma] = new HashSet<JantTipi> { JantTipi.Dirsek, JantTipi.Te, JantTipi.Kapama, JantTipi.Damper, JantTipi.Flans }
        };

        /// <summary>Profil için geçerli fitting tiplerini döndürür.</summary>
        public static HashSet<JantTipi> GecerliTipler(JantTesisatProfili profil)
        {
            return _kurallar.TryGetValue(profil, out var set) ? set : new HashSet<JantTipi>();
        }

        /// <summary>Fitting tipi profilde geçerli mi?</summary>
        public static bool GecerliMi(JantTesisatProfili profil, JantTipi tip)
        {
            return _kurallar.TryGetValue(profil, out var set) && set.Contains(tip);
        }

        /// <summary>Tüm profil-fitting kombinasyonlarını döndürür (test/katalog için).</summary>
        public static IEnumerable<(JantTesisatProfili Profil, JantTipi Tip)> TumKombinasyonlar()
        {
            foreach (var kvp in _kurallar)
            {
                foreach (var tip in kvp.Value)
                    yield return (kvp.Key, tip);
            }
        }
    }

    /// <summary>Jant/fitting bilgisini tutar.</summary>
    public sealed class JantBilgisi
    {
        public JantTesisatProfili Profil { get; }
        public JantTipi Tip { get; }
        public int Dn { get; }
        public Point2D Konum { get; }
        public int Adet { get; }
        public string Aciklama { get; }

        public JantBilgisi(JantTesisatProfili profil, JantTipi tip, int dn, Point2D konum, int adet = 1, string aciklama = "")
        {
            if (!ProfilFittingKurallari.GecerliMi(profil, tip))
                throw new ArgumentException($"Profil '{profil}' için fitting tipi '{tip}' geçersiz.", nameof(tip));

            Profil = profil;
            Tip = tip;
            Dn = dn;
            Konum = konum ?? throw new ArgumentNullException(nameof(konum));
            Adet = adet > 0 ? adet : 1;
            Aciklama = aciklama ?? string.Empty;
        }

        public override string ToString()
        {
            return $"[{Profil}] {Tip} DN{Dn} ×{Adet} @({Konum.X:F2},{Konum.Y:F2})" +
                   (string.IsNullOrEmpty(Aciklama) ? "" : $" — {Aciklama}");
        }
    }

    /// <summary>Jant/fitting motoru (saf mantık).</summary>
    public static class JantMotoru
    {
        private static readonly List<JantBilgisi> _jantlar = new List<JantBilgisi>();
        private static readonly object _lock = new object();

        /// <summary>Jant/fitting ekler (profil + tip).</summary>
        public static void Ekle(JantTesisatProfili profil, JantTipi tip, int dn, Point2D konum, int adet = 1, string aciklama = "")
        {
            if (dn <= 0) throw new ArgumentException("DN pozitif olmalıdır.", nameof(dn));
            if (konum == null) throw new ArgumentNullException(nameof(konum));

            var jant = new JantBilgisi(profil, tip, dn, konum, adet, aciklama);
            lock (_lock)
            {
                _jantlar.Add(jant);
            }
        }

        /// <summary>Jant/fitting ekler (JantBilgisi nesnesiyle).</summary>
        public static void Ekle(JantBilgisi jant)
        {
            if (jant == null) throw new ArgumentNullException(nameof(jant));
            lock (_lock)
            {
                _jantlar.Add(jant);
            }
        }

        /// <summary>Tüm jant/fittingleri listeler.</summary>
        public static List<JantBilgisi> Listele()
        {
            lock (_lock)
            {
                return _jantlar.OrderBy(j => j.Profil.ToString())
                               .ThenBy(j => j.Tip.ToString())
                               .ThenBy(j => j.Dn)
                               .ThenBy(j => j.Konum.X)
                               .ThenBy(j => j.Konum.Y)
                               .ToList();
            }
        }

        /// <summary>Profile göre listeler.</summary>
        public static List<JantBilgisi> Listele(JantTesisatProfili profil)
        {
            lock (_lock)
            {
                return _jantlar.Where(j => j.Profil == profil)
                               .OrderBy(j => j.Tip.ToString())
                               .ThenBy(j => j.Dn)
                               .ThenBy(j => j.Konum.X)
                               .ThenBy(j => j.Konum.Y)
                               .ToList();
            }
        }

        /// <summary>Profilden ve tipten göre listeler.</summary>
        public static List<JantBilgisi> Listele(JantTesisatProfili profil, JantTipi tip)
        {
            lock (_lock)
            {
                return _jantlar.Where(j => j.Profil == profil && j.Tip == tip)
                               .OrderBy(j => j.Dn)
                               .ThenBy(j => j.Konum.X)
                               .ThenBy(j => j.Konum.Y)
                               .ToList();
            }
        }

        /// <summary>DN'e göre listeler.</summary>
        public static List<JantBilgisi> Listele(int dn)
        {
            lock (_lock)
            {
                return _jantlar.Where(j => j.Dn == dn)
                               .OrderBy(j => j.Profil.ToString())
                               .ThenBy(j => j.Tip.ToString())
                               .ThenBy(j => j.Konum.X)
                               .ThenBy(j => j.Konum.Y)
                               .ToList();
            }
        }

        /// <summary>Jant/fitting özetini üretir.</summary>
        public static JantOzet Ozetle()
        {
            lock (_lock)
            {
                var ozet = new JantOzet
                {
                    ToplamKayit = _jantlar.Count,
                    ToplamAdet = _jantlar.Sum(j => j.Adet),
                    ProfilBazliAdet = _jantlar.GroupBy(j => j.Profil)
                                              .ToDictionary(g => g.Key, g => g.Sum(x => x.Adet)),
                    TipBazliAdet = _jantlar.GroupBy(j => j.Tip)
                                           .ToDictionary(g => g.Key, g => g.Sum(x => x.Adet)),
                    DnBazliAdet = _jantlar.GroupBy(j => j.Dn)
                                          .ToDictionary(g => g.Key, g => g.Sum(x => x.Adet)),
                    ProfilVeTipBazli = _jantlar.GroupBy(j => (j.Profil, j.Tip))
                                               .ToDictionary(g => g.Key, g => g.Sum(x => x.Adet)),
                    ProfilVeDnBazli = _jantlar.GroupBy(j => (j.Profil, j.Dn))
                                              .ToDictionary(g => g.Key, g => g.Sum(x => x.Adet)),
                    EnYuksekDn = _jantlar.Count > 0 ? _jantlar.Max(j => j.Dn) : 0,
                    EnDusukDn = _jantlar.Count > 0 ? _jantlar.Min(j => j.Dn) : 0,
                    FarkliProfilSayisi = _jantlar.Select(j => j.Profil).Distinct().Count(),
                    FarkliTipSayisi = _jantlar.Select(j => j.Tip).Distinct().Count(),
                    FarkliDnSayisi = _jantlar.Select(j => j.Dn).Distinct().Count()
                };
                return ozet;
            }
        }

        /// <summary>Jant/fitting listesini temizler.</summary>
        public static void Temizle()
        {
            lock (_lock)
            {
                _jantlar.Clear();
            }
        }

        /// <summary>Jant/fitting listesini BOM satırlarına dönüştürür.</summary>
        /// <param name="katalog">Malzeme kataloğu (blok adı = Profil_Tip, DN eşleşmesi).</param>
        /// <returns>BOM satırları.</returns>
        public static List<BomSatiri> JantdanBomOlustur(List<BomMalzemeKatalog> katalog)
        {
            if (katalog == null || katalog.Count == 0)
                return new List<BomSatiri>();

            var sonuc = new List<BomSatiri>();
            var liste = Listele();

            if (liste.Count == 0)
                return sonuc;

            var gruplar = liste
                .GroupBy(j => new { j.Profil, j.Tip, j.Dn })
                .OrderBy(g => g.Key.Profil.ToString())
                .ThenBy(g => g.Key.Tip.ToString())
                .ThenBy(g => g.Key.Dn)
                .ToList();

            foreach (var g in gruplar)
            {
                string blokAdi = $"{g.Key.Profil}_{g.Key.Tip}".ToUpperInvariant();
                int toplamAdet = g.Sum(x => x.Adet);

                var kayit = katalog.FirstOrDefault(k =>
                    k.BlokAdi.Equals(blokAdi, StringComparison.OrdinalIgnoreCase) &&
                    (!k.DnMm.HasValue || k.DnMm.Value == 0 || k.DnMm.Value == g.Key.Dn));

                sonuc.Add(new BomSatiri
                {
                    BlokAdi = blokAdi,
                    DnMm = g.Key.Dn,
                    MalzemeKodu = kayit?.MalzemeKodu ?? "",
                    MalzemeAdi = kayit?.MalzemeAdi ?? blokAdi,
                    Birim = kayit?.Birim ?? "Adet",
                    Adet = toplamAdet,
                    BirimFiyat = kayit?.BirimFiyat ?? 0.0
                });
            }

            return sonuc;
        }

        /// <summary>Jant/fitting sayısını döndürür.</summary>
        public static int Say()
        {
            lock (_lock)
            {
                return _jantlar.Count;
            }
        }

        /// <summary>Toplam adet sayısını döndürür.</summary>
        public static int ToplamAdet()
        {
            lock (_lock)
            {
                return _jantlar.Sum(j => j.Adet);
            }
        }

        /// <summary>Profil için geçerli fitting tiplerini döndürür (katalog/UI için).</summary>
        public static HashSet<JantTipi> GecerliTipler(JantTesisatProfili profil)
        {
            return ProfilFittingKurallari.GecerliTipler(profil);
        }
    }

    /// <summary>Jant/fitting özeti.</summary>
    public sealed class JantOzet
    {
        public int ToplamKayit { get; set; }
        public int ToplamAdet { get; set; }
        public Dictionary<JantTesisatProfili, int> ProfilBazliAdet { get; set; } = new Dictionary<JantTesisatProfili, int>();
        public Dictionary<JantTipi, int> TipBazliAdet { get; set; } = new Dictionary<JantTipi, int>();
        public Dictionary<int, int> DnBazliAdet { get; set; } = new Dictionary<int, int>();
        public Dictionary<(JantTesisatProfili Profil, JantTipi Tip), int> ProfilVeTipBazli { get; set; } = new Dictionary<(JantTesisatProfili, JantTipi), int>();
        public Dictionary<(JantTesisatProfili Profil, int Dn), int> ProfilVeDnBazli { get; set; } = new Dictionary<(JantTesisatProfili, int), int>();
        public int EnYuksekDn { get; set; }
        public int EnDusukDn { get; set; }
        public int FarkliProfilSayisi { get; set; }
        public int FarkliTipSayisi { get; set; }
        public int FarkliDnSayisi { get; set; }

        public override string ToString()
        {
            return $"Jant Özeti: {ToplamKayit} kayıt, {ToplamAdet} adet, {FarkliProfilSayisi} profil, {FarkliTipSayisi} tip, {FarkliDnSayisi} DN, DN({EnDusukDn}-{EnYuksekDn})";
        }
    }
}
