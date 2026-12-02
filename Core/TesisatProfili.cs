using System.Collections.Generic;

namespace MetrajPanel.Core
{
    /// <summary>Tesisat profili (Data/Profiles/*.json). Sadece panelin ihtiyaç duyduğu alanlar.</summary>
    public sealed class TesisatProfili
    {
        public int SchemaVersion { get; set; }
        public TesisatTipi TesisatTipi { get; set; }
        public List<string> LayerDesenleri { get; set; } = new List<string>();
        public List<string> FittingBlokDesenleri { get; set; } = new List<string>();
    }
}