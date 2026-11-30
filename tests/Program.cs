using System;
using System.Linq;
using MonsterCompendium;

static void Check(bool passed, string message)
{
    if (!passed)
        throw new InvalidOperationException(message);
}

var journal = Journal.Load(null);
Check(!journal.HasUnread("Troll"), "A creature starts without discoveries.");
Check(journal.Observe("Troll", FactKind.Attack, "attack_throw"), "An observed attack is new.");
Check(!journal.Observe("Troll", FactKind.Attack, "attack_throw"), "Repeating an attack is not a discovery.");
Check(journal.Observe("Troll", FactKind.Biome, "BlackForest"), "Different facts are independent.");
Check(journal.Observe("Wolf", FactKind.Biome, "Mountain"), "Different creatures are independent.");
Check(!journal.Has("Wolf", FactKind.Biome, "BlackForest"), "Preset matching is scoped to the creature.");
Check(!journal.Has("Troll", FactKind.Taming, "true"), "Metadata does not count as an observation.");

var attack = journal.For("Troll").Single(fact => fact.Kind == FactKind.Attack);
Check(attack.Unread && journal.HasUnread("Troll"), "New facts mark their creature.");
Check(journal.Read(attack), "Reading a fact changes its state.");
Check(!journal.Read(attack) && journal.HasUnread("Troll"), "An offscreen fact keeps its row highlighted.");

var session = Journal.Load(journal.Save());
Check(!session.For("Troll").Single(fact => fact.Kind == FactKind.Attack).Unread,
    "Read state survives character saves.");
Check(session.HasUnread("Troll") && session.HasUnread("Wolf"), "Unread facts survive character saves.");
Check(!session.Observe("Troll", FactKind.Attack, "attack_throw"), "A read discovery stays read when repeated.");
Check(session.Read(session.For("Troll").Single(fact => fact.Unread)) && !session.HasUnread("Troll"),
    "Reading the last new fact clears the creature marker.");
Check(session.HasUnread("Wolf"), "Reading one creature does not affect the others.");

Check(session.Observe("Troll", FactKind.Damage, "Fire:Resistant:body"), "A damage response is stored.");
Check(session.Observe("Troll", FactKind.Damage, "Fire:Weak:weakspot"), "Different hit locations remain distinct.");
Check(session.HasUnread("Troll"), "A later discovery highlights the creature again.");
Check(session.Observe("Mod\tCreature", FactKind.Attack, "dash\nleft"), "Modded keys can include delimiters.");
Check(Journal.Load(session.Save()).Has("Mod\tCreature", FactKind.Attack, "dash\nleft"), "Keys round trip.");
Check(!Journal.Load("invalid save text").HasUnread("Troll"), "Invalid save data does not create observations.");
Check(Journal.Load("invalid\n" + session.Save()).HasUnread("Troll"), "A damaged row does not discard other facts.");

Check(Journal.MatchesName("Méphite des marais", "  mephite  "), "Name filtering ignores accents and case.");
Check(!Journal.MatchesName("Troll", "wolf"), "Name filtering excludes nonmatches.");
const string legacyJournal = "VHJvbGw=\t0\tMQ==\t0\n";
var sightings = Journal.Load(legacyJournal);
Check(sightings.HasSeen("Troll") && !sightings.HasUnread("Troll"), "Old sightings unlock entries even when read.");
Check(!sightings.HasSeen("Wolf"), "Creatures absent from the journal are hidden.");
Check(sightings.Observe("Wolf", FactKind.Damage, "Pierce:Normal:body") && !sightings.HasSeen("Wolf"),
    "A hit on its own does not reveal a creature.");
Check(sightings.Observe("Wolf", FactKind.Level, "2") && sightings.HasSeen("Wolf"),
    "A sighting reveals the creature without a fight or a kill.");
var persistedSightings = Journal.Load(sightings.Save());
Check(persistedSightings.HasSeen("Wolf") && persistedSightings.HasUnread("Wolf") && persistedSightings.HasSeen("Troll"),
    "Sightings and unread state survive saving and reloading.");

var names = CreatureNames.Build(new[]
{
    (Id: "Wolf_spiritcaller", Localized: ""),
    (Id: "Boar_spiritcaller", Localized: " "),
    (Id: "Deer_White", Localized: "[enemy_deerwhite]"),
    (Id: "TheHive", Localized: "[enemy_thehive]"),
    (Id: "Skeleton_Hildir", Localized: "<color=orange>Brenna</color>"),
    (Id: "Skeleton_Hildir_nochest", Localized: "<color=orange>Brenna</color>"),
    (Id: "GoblinShaman_Hildir", Localized: "<color=orange>Zil</color> "),
    (Id: "Draugr_Ranged_sleeping", Localized: "Draugr"),
    (Id: "Draugr", Localized: "Draugr"),
    (Id: "Draugr_Ranged", Localized: "Draugr"),
    (Id: "CrystalGolem", Localized: "[enemy_crystal_golem]"),
    (Id: "Dverger", Localized: "Brigand dvergr"),
    (Id: "Morgen", Localized: "Morgen"),
    (Id: "Morgen_NonSleeping", Localized: "Morgen"),
    (Id: "Skeleton", Localized: "Squelette"),
    (Id: "Skeleton_DeepNorth", Localized: "Squelette"),
    (Id: "UnusualA", Localized: "Mystère"),
    (Id: "UnusualB", Localized: "Mystère"),
}, french: true);

Check(names["Wolf_spiritcaller"] == "Loup invoqué" && names["Boar_spiritcaller"] == "Sanglier invoqué",
    "Blank translations have distinct, readable names.");
Check(names["Deer_White"] == "Cerf blanc" && names["TheHive"] == "La Ruche",
    "Missing native translation keys have localized fallback names.");
Check(names["CrystalGolem"] == "Crystal Golem" && names["Dverger"] == "Brigand dvergr",
    "Unknown prefab IDs get spacing and valid translations are preserved.");
Check(names["Skeleton_Hildir"] == "Brenna" && names["Skeleton_Hildir_nochest"] == "Brenna (sans coffre)",
    "Boss names have no markup and native variants have a short, distinct label.");
Check(names["GoblinShaman_Hildir"] == "Zil", "Name formatting strips markup and trailing whitespace.");
Check(names["Draugr"] == "Draugr" && names["Draugr_Ranged"] != names["Draugr_Ranged_sleeping"],
    "Overlapping variant descriptors do not make entries indistinguishable.");
Check(names["Morgen_NonSleeping"] == "Morgen (éveillé)" && names["Skeleton_DeepNorth"] == "Squelette (Grand Nord)",
    "Compound variant descriptors keep their intended meaning.");
Check(names["UnusualA"] == "Mystère" && names["UnusualB"] == "Mystère (variante 2)",
    "Unknown variants keep distinct labels without exposing prefab IDs.");
Check(Journal.MatchesName(names["Skeleton_Hildir_nochest"], "sans coffre"), "Search matches the cleaned variant label.");
Console.WriteLine("MonsterCompendium journal and naming tests passed.");
