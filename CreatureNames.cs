using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace MonsterCompendium
{
    internal static class CreatureNames
    {
        private static readonly Regex Markup = new Regex(@"</?[A-Za-z][A-Za-z0-9-]*(?:[ =][^<>]*)?>|<#[0-9A-Fa-f]{3,8}>");
        private static readonly Regex MissingWord = new Regex(@"\[[A-Za-z0-9_]*_[A-Za-z0-9_]+\]|^\[\w+\]$|\$\w+");
        private static readonly Regex WordBoundary = new Regex(@"(?<=[a-z])(?=[A-Z])");

        public static Dictionary<string, string> Build(IEnumerable<(string Id, string Localized)> creatures, bool french)
        {
            var labels = new Dictionary<string, string>(StringComparer.Ordinal);
            var groups = creatures.GroupBy(creature => DisplayName(creature.Id, creature.Localized, french),
                StringComparer.CurrentCultureIgnoreCase);
            foreach (var group in groups)
            {
                var variants = group.OrderBy(creature => creature.Id.Length).ThenBy(creature => creature.Id, StringComparer.Ordinal)
                    .ToArray();
                if (variants.Length == 1)
                {
                    labels.Add(variants[0].Id, group.Key);
                    continue;
                }

                var used = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
                int number = 2;
                foreach (var creature in variants)
                {
                    string description = Variant(creature.Id, french);
                    string label = description.Length == 0 ? group.Key : group.Key + " (" + description + ")";
                    while (!used.Add(label))
                        label = group.Key + (french ? " (variante " : " (variant ") + number++ + ")";
                    labels.Add(creature.Id, label);
                }
            }

            return labels;
        }

        private static string DisplayName(string id, string localized, bool french)
        {
            string name = Markup.Replace(localized ?? "", "").Trim();
            if (name.Length > 0 && !MissingWord.IsMatch(name))
                return name;

            switch (id)
            {
                case "Deer_White": return french ? "Cerf blanc" : "White deer";
                case "DvergerTest": return "Dvergr (test)";
                case "Hive": return french ? "Ruche" : "Hive";
                case "TheHive": return french ? "La Ruche" : "The Hive";
                case "FrostWisp": return french ? "Feu follet de givre" : "Frost wisp";
                case "Bjorn_spiritcaller": return french ? "Ours invoqué" : "Summoned bear";
                case "Boar_spiritcaller": return french ? "Sanglier invoqué" : "Summoned boar";
                case "Moose_spiritcaller": return french ? "Élan invoqué" : "Summoned moose";
                case "Wolf_spiritcaller": return french ? "Loup invoqué" : "Summoned wolf";
                default: return Words(id);
            }
        }

        private static string Variant(string id, bool french)
        {
            var words = Words(id).ToLowerInvariant()
                .Replace("dual wield", "dualwield").Replace("deep north", "deepnorth").Replace("non sleeping", "nonsleeping")
                .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            return string.Join(", ", words.Select(word => VariantWord(word, french)).Where(word => word != null));
        }

        private static string VariantWord(string word, bool french)
        {
            switch (word)
            {
                case "nochest": return french ? "sans coffre" : "no chest";
                case "sleeping": return french ? "endormi" : "sleeping";
                case "nonsleeping": return french ? "éveillé" : "awake";
                case "frozen": return french ? "gelé" : "frozen";
                case "ranged":
                case "archer": return "archer";
                case "noarcher": return french ? "sans arc" : "no bow";
                case "melee": return french ? "mêlée" : "melee";
                case "meadows": return french ? "Prairies" : "Meadows";
                case "mountains": return french ? "Montagnes" : "Mountains";
                case "swamp":
                case "swamps": return french ? "Marais" : "Swamp";
                case "deepnorth": return french ? "Grand Nord" : "Deep North";
                case "ashlands": return french ? "Terres calcinées" : "Ashlands";
                case "cave": return french ? "grotte" : "cave";
                case "ice": return french ? "glace" : "ice";
                case "fire": return french ? "feu" : "fire";
                case "support": return french ? "soutien" : "support";
                case "lantern": return french ? "lanterne" : "lantern";
                case "dualwield": return french ? "deux armes" : "dual wield";
                case "p2": return "phase 2";
                case "p3": return "phase 3";
                default: return null;
            }
        }

        public static string Words(string value)
        {
            string spaced = WordBoundary.Replace(value, " ").Replace('_', ' ').Trim();
            return spaced.Length == 0 ? value : char.ToUpper(spaced[0], CultureInfo.CurrentCulture) + spaced.Substring(1);
        }
    }
}
