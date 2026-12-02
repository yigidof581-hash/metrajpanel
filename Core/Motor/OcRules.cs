using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace MetrajPanel.Core.Motor
{
    /// <summary>
    /// Kural çalışma sonucu.
    /// </summary>
    public sealed class KuralSonuc
    {
        public bool Basarili { get; }
        public object Deger { get; }
        public IReadOnlyList<string> Hatalar { get; }
        public IReadOnlyList<string> Uyarilar { get; }

        public KuralSonuc(bool basarili, object deger = null, IEnumerable<string> hatalar = null, IEnumerable<string> uyarilar = null)
        {
            Basarili = basarili;
            Deger = deger;
            Hatalar = (hatalar ?? Array.Empty<string>()).ToList();
            Uyarilar = (uyarilar ?? Array.Empty<string>()).ToList();
        }
    }

    /// <summary>
    /// Profil modeli — JSON'dan yüklenen kural setini taşır.
    /// </summary>
    public sealed class Profil
    {
        public string ProfilId { get; set; }
        public Dictionary<string, object> Kurallar { get; set; } = new Dictionary<string, object>();
        public Dictionary<string, object> DigerAlanlar { get; set; } = new Dictionary<string, object>();

        public static Profil FromJson(string json)
        {
            var jobj = JObject.Parse(json);
            var profil = new Profil
            {
                ProfilId = jobj["profil_id"]?.ToString() ?? jobj["profilId"]?.ToString() ?? ""
            };

            if (jobj["kurallar"] is JObject kurallarObj)
            {
                foreach (var prop in kurallarObj.Properties())
                {
                    profil.Kurallar[prop.Name] = prop.Value.ToObject<object>();
                }
            }

            // Geri kalan alanları DigerAlanlar'a koy
            foreach (var prop in jobj.Properties())
            {
                if (prop.Name != "profil_id" && prop.Name != "profilId" && prop.Name != "kurallar")
                {
                    profil.DigerAlanlar[prop.Name] = prop.Value.ToObject<object>();
                }
            }

            return profil;
        }
    }

    /// <summary>
    /// Kural motoru — disiplinden bağımsız.
    /// Profil JSON'dan `kural_seti` (veya `kurallar`) alanı yüklenir; motor içinde disiplin kontrolü YOK.
    /// </summary>
    public sealed class KuralMotoru
    {
        private readonly Profil _profil;
        private readonly Dictionary<string, object> _kurallar;

        public KuralMotoru(Profil profil)
        {
            _profil = profil ?? throw new ArgumentNullException(nameof(profil));
            _kurallar = profil.Kurallar ?? new Dictionary<string, object>();
        }

        public KuralMotoru(string profilJson) : this(Profil.FromJson(profilJson))
        {
        }

        /// <summary>
        /// Mekanik T-fitting aktif mi?
        /// </summary>
        public bool DugumFittingAktif()
        {
            return GetBool("mekanik_te_aktif", false);
        }

        /// <summary>
        /// Dirsek minimum açısı (derece).
        /// </summary>
        public double DirsekMinAci()
        {
            return GetDouble("dirsek_min_aci", 25.0);
        }

        /// <summary>
        /// Düz hat kabul açısı (derece).
        /// </summary>
        public double DuzHatAci()
        {
            return GetDouble("duz_hat_aci", 150.0);
        }

        /// <summary>
        /// Branşman açı aralığı (min, max) derece.
        /// </summary>
        public (double Min, double Max) BransmanAraligi()
        {
            double min = GetDouble("bransman_aci_min", 20.0);
            double max = GetDouble("bransman_aci_max", 160.0);
            return (min, max);
        }

        /// <summary>
        /// Ek yeri maksimum boyu (mm).
        /// </summary>
        public double EkYeriMaxBoy()
        {
            return GetDouble("ek_yeri_max_boy_mm", 6000.0);
        }

        /// <summary>
        /// Kol gruplama toleransı (mm).
        /// </summary>
        public double Tolerans()
        {
            return GetDouble("kol_gruplama_tol", 12.0);
        }

        /// <summary>
        /// Ham kural değerini alır (tip güvenli değil).
        /// </summary>
        public object GetRaw(string anahtar)
        {
            _kurallar.TryGetValue(anahtar, out var val);
            return val;
        }

        private bool GetBool(string anahtar, bool varsayilan)
        {
            if (_kurallar.TryGetValue(anahtar, out var val))
            {
                if (val is bool b) return b;
                if (val is long l) return l != 0;
                if (val is double d) return d != 0.0;
                if (val is string s) return bool.TryParse(s, out var sb) && sb;
            }
            return varsayilan;
        }

        private double GetDouble(string anahtar, double varsayilan)
        {
            if (_kurallar.TryGetValue(anahtar, out var val))
            {
                if (val is double d) return d;
                if (val is long l) return (double)l;
                if (val is int i) return (double)i;
                if (val is float f) return (double)f;
                if (val is string s && double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var sd))
                    return sd;
            }
            return varsayilan;
        }

        public override string ToString()
        {
            return $"KuralMotoru(profil={_profil.ProfilId})";
        }
    }
}