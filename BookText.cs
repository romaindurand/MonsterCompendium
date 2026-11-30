using System;
using System.Linq;

namespace MonsterCompendium
{
    internal static class BookText
    {
        public static string Label(string english, string french) =>
            Localization.instance?.GetSelectedLanguage() == "French" ? french : english;

        public static string Title => Label("Monster compendium", "Bestiaire");

        public static string Section(FactKind kind)
        {
            switch (kind)
            {
                case FactKind.Level: return Label("Levels seen", "Niveaux observés");
                case FactKind.Biome: return Label("Biomes", "Biomes");
                case FactKind.Faction: return Label("Factions", "Factions");
                case FactKind.Taming: return Label("Taming", "Apprivoisement");
                case FactKind.Attack: return Label("Attacks seen", "Attaques observées");
                default: return Label("Damage responses", "Réactions aux dégâts");
            }
        }

        public static string Value(FactKind kind, string value)
        {
            switch (kind)
            {
                case FactKind.Level:
                    if (int.TryParse(value, out int level))
                    {
                        int stars = level - 1;
                        return stars == 0 ? Label("No stars", "Sans étoile")
                            : stars == 1 ? Label("1 star", "1 étoile") : stars + Label(" stars", " étoiles");
                    }
                    return value;
                case FactKind.Biome:
                    return Enum.TryParse(value, out Heightmap.Biome biome)
                        ? Localization.instance.Localize(BiomeSector.GetBiomeName(biome)) : CreatureNames.Words(value);
                case FactKind.Faction: return Faction(value);
                case FactKind.Taming: return Label("Tameable", "Apprivoisable");
                default: return CreatureNames.Words(value);
            }
        }

        public static string Attack(string animation, HitData.DamageType? damage)
        {
            string name = CreatureNames.Words(animation);
            if (!damage.HasValue)
                return name + " (" + Label("damage type unknown", "type de dégâts inconnu") + ")";

            string types = damage.Value == 0
                ? Label("no direct damage", "sans dégâts directs")
                : string.Join(", ", AttackDamage.Components(damage.Value).Select(type => DamageType(type.ToString())));
            return name + " (" + types + ")";
        }

        public static (string Type, string Response) DamageResponse(string value)
        {
            string[] fields = value.Split(':');
            if (fields.Length != 3)
                return (value, "");

            string region = fields[2] == "weakspot" ? Label(" (weak spot)", " (point faible)") : "";
            return (DamageType(fields[0]), DamageModifier(fields[1]) + region);
        }

        private static string Faction(string value)
        {
            switch (value)
            {
                case "Players": return Label("Players", "Joueurs");
                case "AnimalsVeg": return Label("Wild animals", "Animaux sauvages");
                case "ForestMonsters": return Label("Forest monsters", "Monstres de la forêt");
                case "Undead": return Label("Undead", "Morts-vivants");
                case "Demon": return Label("Demons", "Démons");
                case "MountainMonsters": return Label("Mountain monsters", "Monstres de la montagne");
                case "SeaMonsters": return Label("Sea monsters", "Monstres marins");
                case "PlainsMonsters": return Label("Plains monsters", "Monstres des plaines");
                case "Boss": return Label("Bosses", "Boss");
                case "MistlandsMonsters": return Label("Mistlands monsters", "Monstres des Terres embrumées");
                case "PlayerSpawned": return Label("Player summons", "Invocations des joueurs");
                case "DeepNorth": return Label("Deep North", "Grand Nord");
                default: return CreatureNames.Words(value);
            }
        }

        private static string DamageType(string value)
        {
            switch (value)
            {
                case "Blunt": return Label("Blunt", "Contondant");
                case "Slash": return Label("Slash", "Tranchant");
                case "Pierce": return Label("Pierce", "Perforant");
                case "Chop": return Label("Chop", "Coupe de bois");
                case "Pickaxe": return Label("Pickaxe", "Pioche");
                case "Fire": return Label("Fire", "Feu");
                case "Frost": return Label("Frost", "Gel");
                case "Lightning": return Label("Lightning", "Foudre");
                case "Poison": return Label("Poison", "Poison");
                case "Spirit": return Label("Spirit", "Esprit");
                case "Damage": return Label("Untyped", "Non typé");
                case "NonPlayer": return Label("Non-player", "Hors joueurs");
                default: return CreatureNames.Words(value);
            }
        }

        private static string DamageModifier(string value)
        {
            switch (value)
            {
                case "Normal": return Label("normal", "normal");
                case "Resistant": return Label("resistant", "résistant");
                case "VeryResistant": return Label("very resistant", "très résistant");
                case "SlightlyResistant": return Label("slightly resistant", "légèrement résistant");
                case "Weak": return Label("weak", "vulnérable");
                case "VeryWeak": return Label("very weak", "très vulnérable");
                case "SlightlyWeak": return Label("slightly weak", "légèrement vulnérable");
                case "Immune": return Label("immune", "immunisé");
                default: return CreatureNames.Words(value);
            }
        }
    }
}
