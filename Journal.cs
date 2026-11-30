using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace MonsterCompendium
{
    internal enum FactKind
    {
        Level,
        Biome,
        Faction,
        Taming,
        Attack,
        Damage
    }

    internal sealed class Fact
    {
        public string Creature { get; }
        public FactKind Kind { get; }
        public string Value { get; }
        public bool Unread { get; set; }

        public Fact(string creature, FactKind kind, string value, bool unread)
        {
            Creature = creature;
            Kind = kind;
            Value = value;
            Unread = unread;
        }
    }

    internal sealed class Journal
    {
        private readonly Dictionary<string, Dictionary<(FactKind, string), Fact>> creatures =
            new Dictionary<string, Dictionary<(FactKind, string), Fact>>(StringComparer.Ordinal);

        public IEnumerable<Fact> For(string creature) => creatures.TryGetValue(creature, out var facts)
            ? (IEnumerable<Fact>)facts.Values
            : Array.Empty<Fact>();

        public bool Has(string creature, FactKind kind, string value) =>
            creatures.TryGetValue(creature, out var facts) && facts.ContainsKey((kind, value));

        public bool HasSeen(string creature)
        {
            // Only a visual sighting records a level, including in existing journals.
            foreach (var fact in For(creature))
                if (fact.Kind == FactKind.Level)
                    return true;
            return false;
        }

        public bool HasUnread(string creature)
        {
            foreach (var fact in For(creature))
                if (fact.Unread)
                    return true;
            return false;
        }

        public bool Observe(string creature, FactKind kind, string value)
        {
            if (!creatures.TryGetValue(creature, out var facts))
            {
                facts = new Dictionary<(FactKind, string), Fact>();
                creatures.Add(creature, facts);
            }

            var key = (kind, value);
            if (facts.ContainsKey(key))
                return false;

            facts.Add(key, new Fact(creature, kind, value, true));
            return true;
        }

        public bool Read(Fact fact)
        {
            if (!fact.Unread)
                return false;

            fact.Unread = false;
            return true;
        }

        public string Save()
        {
            var data = new StringBuilder();
            foreach (var facts in creatures.Values)
            foreach (var fact in facts.Values)
            {
                data.Append(Encode(fact.Creature)).Append('\t')
                    .Append((int)fact.Kind).Append('\t')
                    .Append(Encode(fact.Value)).Append('\t')
                    .Append(fact.Unread ? '1' : '0').Append('\n');
            }

            return data.ToString();
        }

        public static Journal Load(string data)
        {
            var journal = new Journal();
            if (string.IsNullOrEmpty(data))
                return journal;

            foreach (string line in data.Split('\n'))
            {
                string[] fields = line.Split('\t');
                if (fields.Length != 4 || !int.TryParse(fields[1], out int kind)
                    || !Enum.IsDefined(typeof(FactKind), kind) || (fields[3] != "0" && fields[3] != "1"))
                    continue;

                try
                {
                    string creature = Decode(fields[0]);
                    string value = Decode(fields[2]);
                    if (creature.Length == 0 || value.Length == 0 || !journal.Observe(creature, (FactKind)kind, value))
                        continue;

                    journal.creatures[creature][((FactKind)kind, value)].Unread = fields[3] == "1";
                }
                catch (FormatException)
                {
                    // An invalid row can be skipped without losing the rest of the journal.
                }
            }
            return journal;
        }

        public static bool MatchesName(string name, string query) =>
            string.IsNullOrWhiteSpace(query) || CultureInfo.InvariantCulture.CompareInfo.IndexOf(name, query.Trim(),
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;

        private static string Encode(string value) => Convert.ToBase64String(Encoding.UTF8.GetBytes(value));
        private static string Decode(string value) => Encoding.UTF8.GetString(Convert.FromBase64String(value));
    }
}
