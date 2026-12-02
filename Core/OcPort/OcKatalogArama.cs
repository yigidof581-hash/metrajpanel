// ocERP portu: modules/catalog/synonyms.py (saf kısım)
// Kaynak: Copyright (c) 2026 Artem Boiko / DataDrivenConstruction (AGPL).
// Yapı/malzeme arama sözlüğü: aksan+büyük/küçük harf duyarsız fold + eşanlamlı/kısaltma genişletme.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace MetrajPanel.Core.OcPort
{
    /// <summary>Katalog/malzeme arama eşanlamlıları (synonyms.py portu).</summary>
    public static class OcKatalogArama
    {
        /// <summary>Aksan+büyük/küçük harf duyarsız karşılaştırma için normalize (Béton→beton).</summary>
        public static string Fold(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var decomposed = text.Normalize(NormalizationForm.FormKD);
            var sb = new StringBuilder(decomposed.Length);
            foreach (var ch in decomposed)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                    sb.Append(ch);
            }
            var collapsed = System.Text.RegularExpressions.Regex.Replace(sb.ToString(), @"\s+", " ");
            return collapsed.Trim().ToLowerInvariant();
        }

        // Eşanlamlı grupları (her grup birbirinin yerine kullanılabilir).
        private static readonly HashSet<string>[] SynonymGroups =
        {
            Group("concrete","beton","béton","hormigón","calcestruzzo","бетон"),
            Group("cement","opc","portland cement","zement","ciment","cemento","цемент"),
            Group("rebar","reinforcement","reinforcing","reinforcing bar","reinforcing steel","reinforcement steel","bewehrung","betonstahl","armature","armadura","armatura","арматура"),
            Group("steel","stahl","acier","acero","acciaio","сталь"),
            Group("formwork","shuttering","schalung","coffrage","encofrado","cassaforma","опалубка"),
            Group("brick","brickwork","ziegel","brique","ladrillo","mattone","кирпич"),
            Group("block","blockwork","hohlblock","bloc","bloque","blocco","блок"),
            Group("plaster","plastering","render","rendering","putz","enduit","enlucido","revoco","intonaco","штукатурка"),
            Group("paint","painting","emulsion","anstrich","peinture","pintura","pittura","vernice","краска"),
            Group("insulation","insulating","dämmung","dammung","isolation","aislamiento","isolamento","изоляция","утеплитель"),
            Group("excavation","excavate","earthwork","earthworks","aushub","erdarbeiten","terrassement","excavación","excavacion","scavo","земляные","выемка"),
            Group("waterproofing","waterproof","tanking","abdichtung","étanchéité","etancheite","impermeabilización","impermeabilizacion","impermeabilizzazione","гидроизоляция"),
            Group("scaffold","scaffolding","gerüst","geruest","échafaudage","echafaudage","andamio","ponteggio","леса"),
            Group("timber","lumber","wood","holz","bois","madera","legno","древесина","дерево"),
            Group("tile","tiles","tiling","fliese","carrelage","baldosa","azulejo","piastrella","плитка"),
            Group("door","doors","tür","porte","puerta","porta","дверь"),
            Group("window","windows","fenster","fenêtre","fenetre","ventana","finestra","окно"),
            Group("roof","roofing","dach","toiture","tejado","cubierta","tetto","copertura","крыша","кровля"),
            Group("labour","labor","manpower","workman","arbeit","lohn","main d oeuvre","mano de obra","manodopera","труд"),
            Group("plant","equipment","machinery","geräte","geraete","maschinen","maquinaria","attrezzatura","оборудование"),
            Group("pipe","piping","rohr","tuyau","tube","tubo","труба"),
            Group("sand","sable","arena","sabbia","песок"),
            Group("aggregate","gravel","ballast","kies","schotter","gravier","grava","árido","arido","ghiaia","щебень","гравий"),
            Group("glass","glazing","glas","verre","vidrio","vetro","стекло"),
            Group("mortar","mörtel","moertel","mortier","mortero","malta","раствор"),
            Group("asphalt","tarmac","blacktop","asphalte","asfalto","асфальт"),
            Group("waterstop","waterbar"),
            Group("fibre","fiber"),
            Group("aluminium","aluminum"),
            Group("colour","color"),
            Group("mould","mold"),
            Group("galvanised","galvanized"),
        };

        // İngilizce/US-UK çekirdek terimler (substring aramada güvenli OR'lanacaklar).
        private static readonly HashSet<string> CoreTerms = new HashSet<string>(StringComparer.Ordinal)
        {
            "aggregate","aluminium","aluminum","asphalt","ballast","blacktop","block","blockwork",
            "brick","brickwork","cement","color","colour","concrete","door","doors","earthwork",
            "earthworks","emulsion","equipment","excavate","excavation","fiber","fibre","formwork",
            "galvanised","galvanized","glass","glazing","gravel","insulating","insulation","labor",
            "labour","lumber","machinery","manpower","mold","mortar","mould","opc","paint","painting",
            "pipe","piping","plant","plaster","plastering","portland cement","rebar","reinforcement",
            "reinforcement steel","reinforcing","reinforcing bar","reinforcing steel","render","rendering",
            "roof","roofing","sand","scaffold","scaffolding","shuttering","steel","tanking","tarmac",
            "tile","tiles","tiling","timber","waterbar","waterproof","waterproofing","waterstop",
            "window","windows","wood","workman",
        };

        // Kısaltma → açılım (tek yönlü).
        private static readonly Dictionary<string, string[]> Abbreviations = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["rc"] = new[] { "reinforced concrete" },
            ["rcc"] = new[] { "reinforced cement concrete" },
            ["pcc"] = new[] { "plain cement concrete" },
            ["cmu"] = new[] { "concrete masonry unit", "concrete block" },
            ["dpc"] = new[] { "damp proof course" },
            ["dpm"] = new[] { "damp proof membrane" },
            ["mep"] = new[] { "mechanical electrical plumbing" },
            ["hvac"] = new[] { "heating ventilation air conditioning" },
        };

        private static HashSet<string> Group(params string[] terms) => new HashSet<string>(terms, StringComparer.Ordinal);

        private static readonly HashSet<string> CoreFolded = new HashSet<string>(CoreTerms.Select(Fold), StringComparer.Ordinal);

        // fold(term) -> grubun İngilizce çekirdeği (her grup terimi aynı çekirdeğe gider).
        private static readonly Dictionary<string, HashSet<string>> CoreIndex = BuildCoreIndex();

        private static Dictionary<string, HashSet<string>> BuildCoreIndex()
        {
            var idx = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            foreach (var group in SynonymGroups)
            {
                var core = new HashSet<string>(group.Where(t => CoreFolded.Contains(Fold(t))), StringComparer.Ordinal);
                foreach (var term in group)
                {
                    var key = Fold(term);
                    if (!idx.ContainsKey(key)) idx[key] = core;
                }
            }
            return idx;
        }

        /// <summary>Sorgu + eşanlamlı/kısaltma terimlerini döner (sorgu ilk; folded dedup; limit).</summary>
        public static List<string> ExpandQuery(string q, int limit = 8)
        {
            var original = (q ?? "").Trim();
            if (original.Length == 0) return new List<string>();
            var folded = Fold(original);
            var terms = new List<string> { original };
            if (CoreIndex.TryGetValue(folded, out var core))
                terms.AddRange(core.OrderBy(t => t, StringComparer.Ordinal).Where(t => Fold(t) != folded));
            if (Abbreviations.TryGetValue(folded, out var abbr)) terms.AddRange(abbr);
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var outp = new List<string>();
            foreach (var term in terms)
            {
                var key = Fold(term);
                if (seen.Add(key)) outp.Add(term);
                if (outp.Count >= limit) break;
            }
            return outp;
        }
    }
}