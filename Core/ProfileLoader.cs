// Kendi profil yükleyici — eski projedeki TesisatProfilDeposu'nun yerine.
// Data/Profiles/*.json dosyalarını okur, TesisatTipi → TesisatProfili döner.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;

namespace MetrajPanel.Core
{
    public sealed class ProfileLoader
    {
        private readonly string _klasor;
        private readonly Dictionary<TesisatTipi, Result<TesisatProfili>> _cache
            = new Dictionary<TesisatTipi, Result<TesisatProfili>>();

        public ProfileLoader(string klasor = null)
        {
            _klasor = klasor
                ?? Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location), "Data", "Profiles");
        }

        public Result<TesisatProfili> Getir(TesisatTipi tip)
        {
            if (_cache.TryGetValue(tip, out var r)) return r;
            r = Yukle(tip);
            _cache[tip] = r;
            return r;
        }

        private Result<TesisatProfili> Yukle(TesisatTipi tip)
        {
            try
            {
                string yol = Path.Combine(_klasor, tip + ".json");
                if (!File.Exists(yol))
                    return Result<TesisatProfili>.BasarisizSonuc("Profil bulunamadi: " + yol);

                var ayarlar = new JsonSerializerSettings();
                ayarlar.Converters.Add(new StringEnumConverter());
                var p = JsonConvert.DeserializeObject<TesisatProfili>(File.ReadAllText(yol), ayarlar);

                if (p == null)
                    return Result<TesisatProfili>.BasarisizSonuc("Profil okunamadi: " + yol);
                if (p.LayerDesenleri == null || p.LayerDesenleri.Count == 0)
                    return Result<TesisatProfili>.BasarisizSonuc("Profilde layer deseni yok: " + yol);

                return Result<TesisatProfili>.BasariliSonuc(p);
            }
            catch (Exception ex)
            {
                return Result<TesisatProfili>.BasarisizSonuc(ex.Message);
            }
        }
    }
}