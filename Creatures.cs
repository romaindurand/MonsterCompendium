using System;
using System.Collections.Generic;
using UnityEngine;

namespace MonsterCompendium
{
    internal sealed class Creature
    {
        private readonly Dictionary<string, string> attackTriggers = new Dictionary<string, string>(StringComparer.Ordinal);

        private readonly Dictionary<string, HitData.DamageType?> damageByAttack =
            new Dictionary<string, HitData.DamageType?>(StringComparer.Ordinal);

        public string Id { get; }
        public string NameKey { get; }

        public Creature(Character prefab)
        {
            Id = prefab.gameObject.name;
            NameKey = prefab.m_name;
            if (!(prefab is Humanoid humanoid))
                return;

            var equipment = new List<ItemDrop.ItemData>();
            AddItems(equipment, humanoid.m_defaultItems);
            AddItems(equipment, humanoid.m_randomWeapon);
            if (humanoid.m_randomSets != null)
                foreach (var set in humanoid.m_randomSets)
                    AddItems(equipment, set.m_items);
            if (humanoid.m_randomItems != null)
                foreach (var item in humanoid.m_randomItems)
                    if (item.m_prefab)
                        AddItem(equipment, item.m_prefab.GetComponent<ItemDrop>());
            AddItem(equipment, humanoid.m_unarmedWeapon);

            var unarmed = humanoid.m_unarmedWeapon ? humanoid.m_unarmedWeapon.m_itemData : null;
            // MonsterAI uses primary attacks. A tameable can also be controlled by a rider.
            bool usesSecondary = !prefab.GetComponent<MonsterAI>() || prefab.GetComponent<Tameable>();
            foreach (var item in equipment)
            {
                if (item != unarmed && !item.IsWeapon())
                    continue;

                AddAttack(item.m_shared.m_attack, item, equipment);
                if (usesSecondary)
                    AddAttack(item.m_shared.m_secondaryAttack, item, equipment);
            }
        }

        public string AttackForTrigger(string trigger) =>
            attackTriggers.TryGetValue(trigger, out string attack) ? attack : null;

        public HitData.DamageType? DamageForAttack(string animation) =>
            damageByAttack.TryGetValue(animation, out var damage) ? damage : null;

        private static void AddItems(List<ItemDrop.ItemData> equipment, GameObject[] items)
        {
            if (items == null)
                return;

            foreach (var item in items)
                if (item)
                    AddItem(equipment, item.GetComponent<ItemDrop>());
        }

        private static void AddItem(List<ItemDrop.ItemData> equipment, ItemDrop item)
        {
            if (item && item.m_itemData?.m_shared != null && !equipment.Contains(item.m_itemData))
                equipment.Add(item.m_itemData);
        }

        private void AddAttack(Attack attack, ItemDrop.ItemData weapon, List<ItemDrop.ItemData> equipment)
        {
            if (string.IsNullOrEmpty(attack?.m_attackAnimation))
                return;

            string animation = attack.m_attackAnimation;
            var damage = AttackDamage.Resolve(attack, weapon, equipment);
            if (damageByAttack.TryGetValue(animation, out var previous) && previous != damage)
                damage = null;
            damageByAttack[animation] = damage;

            int variants = attack.m_attackChainLevels > 1 ? attack.m_attackChainLevels : attack.m_attackRandomAnimations;
            if (variants < 2)
                attackTriggers[animation] = animation;
            else
                for (int i = 0; i < variants; i++)
                    attackTriggers[animation + i] = animation;
        }
    }

    internal sealed class Creatures
    {
        private readonly Dictionary<string, Creature> entries = new Dictionary<string, Creature>(StringComparer.Ordinal);
        private ZNetScene scene;
        private int prefabCount;

        public IEnumerable<Creature> Entries => entries.Values;

        public bool Refresh()
        {
            var current = ZNetScene.instance;
            int count = current ? current.m_prefabs.Count : 0;
            if (ReferenceEquals(current, scene) && count == prefabCount)
                return false;

            scene = current;
            prefabCount = count;
            entries.Clear();
            if (scene)
                foreach (var prefab in scene.m_prefabs)
                {
                    var character = prefab ? prefab.GetComponent<Character>() : null;
                    if (character && !character.IsPlayer() && prefab.GetComponent<BaseAI>()
                        && character.GetFaction() != Character.Faction.TrainingDummy)
                        entries[prefab.name] = new Creature(character);
                }

            return true;
        }

        public Creature Find(Character character)
        {
            if (!character || character.IsPlayer())
                return null;

            string id = Utils.GetPrefabName(character.gameObject);
            return entries.TryGetValue(id, out var entry) ? entry : null;
        }

        public Creature Find(ZDO zdo)
        {
            var prefab = scene && zdo != null ? scene.GetPrefab(zdo.GetPrefab()) : null;
            return prefab && entries.TryGetValue(prefab.name, out var entry) ? entry : null;
        }
    }
}
