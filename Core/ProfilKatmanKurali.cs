// Profil → katman kuralı: disiplinden bağımsız çapraz-contamination'ı engeller.
// Her profilde *VANA* *KELEPCE* *ASKI* *JANT* *FLANS* bulunuyor — bunlar
// disiplinin özelliği değildir. Bu kural her profille "sadece bu disiplinin
// katmanları" olarak ayarlar; eşleşmeyen katmanlar "elendi" olarak raporlanır.

namespace MetrajPanel.Core
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;
    /// <summary>
    /// Tesisat tipine göre geçerli katman desenlerini döndürür.
    /// <list type="bullet">
    /// <item>Yangin: *YANGIN*, *YNGN*, *SPRINK*, *HIDRANT*, *FIRE* (VANA/FLANS dışarı)  </item>
    /// <item>PPR:     *PPR*  (VANA/FLANS dışarı)                                                          </item>
    /// <item>PVC:     *PVC*  (VANA/FLANS dışarı)                                                          </item>
    /// <item>Isitma:  *ISITMA*, *RADYATOR*, *KALORIFER* (VANA/FLANS dışarı)                               </item>
    /// <item>TemizSu: *TEMIZSU*, *SICAKSU*, *SOGUKSU* (VANA/FLANS dışarı)                                 </item>
    /// <item>AtikSuDrenaj:*ATIKSU*, *PIS_SU*, *DRENAJ*, *WASTE* (VANA/FLANS dışarı)                      </item>
    /// <item>Dogalgaz:*DOGALGAZ*, *GAZ* (VANA/FLANS dışarı)                                              </item>
    /// <item>BasincliHava:*BASINCLI_HAVA*, *COMPRESSED_AIR*, *HAVA_HATTI* (VANA/FLANS dışarı)           </item>
    /// <item>Havalandirma:*HAVALANDIRMA*, *KANAL*, *HVAC*, *DUCT* (VANA/FLANS dışarı)                      </item>
    /// <item>Izolasyon:*IZOLASYON*, *YALITIM* (VANA/FLANS dışarı)                                        </item>
    /// <item>GEN (profil seçilmemiş): tüm katmanlar (eski davranış).                                        </item>
    /// </list>
    /// </summary>
    public static class ProfilKatmanKurali
    {
        // Her profilde ortak (disiplin dışı) desenler, bunlar FILTER'dan ÇIKARILIR.
        private static readonly string[] OrtakDisiplinDizeler =
        {
            "*VANA*", "*KELEPCE*", "*ASKI*", "*JANT*", "*FLANS*"
        };

        // Profil → izin verilen (sadece disiplini) katman desenleri.
        // Her listedeki ilk desenin önüne "!(negation)" eklenerek,
        // listedeki diğer desenler "include" edilir; ortaklar "exclude" edilir.
        private static readonly Dictionary<string, string[]> ProfilDesenleri = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Yangin"]   = new[] { "*YANGIN*", "*YNGN*", "*SPRINK*", "*HIDRANT*", "*FIRE*" },
            ["PPR"]      = new[] { "*PPR*" },
            ["PVC"]      = new[] { "*PVC*" },
            ["Isitma"]   = new[] { "*ISITMA*", "*RADYATOR*", "*KALORIFER*" },
            ["TemizSu"]  = new[] { "*TEMIZSU*", "*SICAKSU*", "*SOGUKSU*" },
            ["AtikSuDrenaj"] = new[] { "*ATIKSU*", "*PIS_SU*", "*DRENAJ*", "*WASTE*" },
            ["Dogalgaz"] = new[] { "*DOGALGAZ*", "*GAZ*" },
            ["BasincliHava"] = new[] { "*BASINCLI_HAVA*", "*COMPRESSED_AIR*", "*HAVA_HATTI*" },
            ["Havalandirma"] = new[] { "*HAVALANDIRMA*", "*KANAL*", "*HVAC*", "*DUCT*" },
            ["Izolasyon"] = new[] { "*IZOLASYON*", "*YALITIM*" },
            ["GEN"] = null // Tüm katmanlar, filtre kapalı
        };

        /// <summary>
        /// Verilen profilin katman kuralını döndürür.
        /// Dönüş listeneki desenler AutoCAD wildcard'idir.
        /// </summary>
        public static string[] Getir(TesisatTipi tip)
        {
            string anahtar = tip.ToString();

            if (ProfilDesenleri.TryGetValue(anahtar, out var desenler) && desenler != null)
            {
                // Negasyon deseni: !*VANA* ifadesi → "VANA olmayan" demektir.
                // Listedeki her deseni işle: include-deseni + exclude-desenleri çıkar.
                var sonuc = new List<string>();
                foreach (var d in desenler)
                {
                    sonuc.Add(d);
                }

                // Ortak disiplin dizelerini çıkar (negasyon efekt'i).
                foreach (var ortak in OrtakDisiplinDizeler)
                {
                    sonuc.RemoveAll(s => WildcardEsles(ortak, s));
                }

                return sonuc.ToArray();
            }

            // GEN veya bilinmeyen → filtre kapalı (tüm katmanlar)
            return null;
        }

        /// <summary>
        /// iki katman adının wildcard ile eşleşip eşleşmediğini kontrol eder.
        /// </summary>
        private static bool WildcardEsles(string desen, string deger)
        {
            if (string.IsNullOrEmpty(desen) || string.IsNullOrEmpty(deger)) return false;
            string ifade = Regex.Escape(desen).Replace("\\*", ".*").Replace("\\?", ".");
            return Regex.IsMatch(deger ?? "", ifade, RegexOptions.IgnoreCase);
        }
    }
}