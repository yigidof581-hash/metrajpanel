using System.Collections.Generic;

namespace MetrajPanel.Core
{
    /// <summary>Basit sonuç sarmalayıcı (başarılı/başarısız + hata listesi).</summary>
    public sealed class Result<T>
    {
        public bool Basarili { get; private set; }
        public T Deger { get; private set; }
        public List<string> HataListesi { get; private set; } = new List<string>();

        public static Result<T> BasariliSonuc(T deger, IEnumerable<string> uyarilar = null)
            => new Result<T>
            {
                Basarili = true,
                Deger = deger,
                HataListesi = uyarilar != null ? new List<string>(uyarilar) : new List<string>()
            };

        public static Result<T> BasarisizSonuc(params string[] hatalar)
            => new Result<T>
            {
                Basarili = false,
                Deger = default,
                HataListesi = new List<string>(hatalar)
            };
    }
}