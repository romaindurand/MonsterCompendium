using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using DamageType = HitData.DamageType;

namespace MonsterCompendium
{
    internal static class AttackDamage
    {
        private static readonly DamageType[] Types =
        {
            DamageType.Blunt, DamageType.Slash, DamageType.Pierce, DamageType.Fire, DamageType.Frost,
            DamageType.Lightning, DamageType.Poison, DamageType.Spirit, DamageType.Chop, DamageType.Pickaxe,
            DamageType.Damage, DamageType.NonPlayer
        };

        public static IEnumerable<DamageType> Components(DamageType damage) =>
            Types.Where(type => (damage & type) != 0);

        public static DamageType? Resolve(Attack attack, ItemDrop.ItemData weapon, List<ItemDrop.ItemData> equipment)
        {
            var visited = new HashSet<GameObject>();
            var primary = Mask(weapon.GetDamage(weapon.m_quality, 0));
            switch (attack.m_attackType)
            {
                case Attack.AttackType.Horizontal:
                case Attack.AttackType.Vertical:
                    return primary | TriggerDamage(attack, weapon, visited)
                        | SpawnDamage(attack.m_spawnOnHitChance > 0 ? attack.m_spawnOnHit : null, null, visited)
                        | SpawnDamage(weapon.m_shared.m_spawnOnHit, null, visited);
                case Attack.AttackType.Area:
                    return primary | TriggerDamage(attack, weapon, visited);
                case Attack.AttackType.Projectile:
                    if (string.IsNullOrEmpty(weapon.m_shared.m_ammoType))
                        return ProjectileDamage(attack.m_attackProjectile, primary, attack, visited);

                    var alternatives = equipment
                        .Where(item => item.m_shared.m_ammoType == weapon.m_shared.m_ammoType
                            && (item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Ammo
                                || item.m_shared.m_itemType == ItemDrop.ItemData.ItemType.Consumable))
                        .Select(ammo =>
                        {
                            var prefab = ammo.m_shared.m_attack?.m_attackProjectile;
                            return ProjectileDamage(prefab ? prefab : attack.m_attackProjectile,
                                primary | Mask(ammo.GetDamage(ammo.m_quality, 0)), attack, visited);
                        })
                        .Distinct().Take(2).ToArray();
                    return alternatives.Length == 1 ? alternatives[0] : null;
                case Attack.AttackType.None:
                    return EffectDamage(attack.m_triggerEffect, visited)
                        | EffectDamage(weapon.m_shared.m_triggerEffect, visited);
                default:
                    return null;
            }
        }

        private static DamageType? TriggerDamage(Attack attack, ItemDrop.ItemData weapon, HashSet<GameObject> visited) =>
            SpawnDamage(attack.m_spawnOnTrigger, null, visited) | EffectDamage(attack.m_triggerEffect, visited)
                | EffectDamage(weapon.m_shared.m_triggerEffect, visited);

        private static DamageType? EffectDamage(EffectList effects, HashSet<GameObject> visited)
        {
            DamageType? result = (DamageType)0;
            if (effects?.m_effectPrefabs != null)
                foreach (var effect in effects.m_effectPrefabs)
                    if (effect?.m_enabled == true)
                        result |= SpawnDamage(effect.m_prefab, null, visited);
            return result;
        }

        private static DamageType? ProjectileDamage(GameObject prefab, DamageType damage, Attack attack,
            HashSet<GameObject> visited) => prefab ? SpawnDamage(prefab, damage, visited, attack) : null;

        private static DamageType? SpawnDamage(GameObject prefab, DamageType? inherited, HashSet<GameObject> visited,
            Attack attack = null)
        {
            if (!prefab || !visited.Add(prefab))
                return 0;

            DamageType? result = (DamageType)0;
            switch (prefab.GetComponentInChildren<IProjectile>())
            {
                case Projectile projectile:
                    if (!projectile.m_onlySpawnedProjectilesDealDamage)
                        result = inherited ?? Mask(projectile.m_damage);

                    bool overridesSpawn = attack != null && attack.m_spawnOnHit && attack.m_spawnOnHitChance > 0;
                    var impact = overridesSpawn ? attack.m_spawnOnHit : projectile.m_spawnOnHit;
                    if (projectile.m_spawnCount > 0 && (overridesSpawn || projectile.m_spawnOnHitChance > 0))
                    {
                        var passed = projectile.m_projectilesInheritHitData ? inherited : null;
                        result |= SpawnDamage(impact, passed, visited);
                    }

                    if (projectile.m_randomSpawnOnHitCount > 0 && projectile.m_randomSpawnOnHit != null)
                        foreach (var child in projectile.m_randomSpawnOnHit)
                            result |= SpawnDamage(child, null, visited);
                    break;
                case Aoe area:
                    result = area.m_useAttackSettings && inherited.HasValue
                        ? inherited.Value : Mask(area.m_damage) | Mask(area.m_damagePerLevel);
                    break;
                case SpawnAbility ability:
                    result = SpawnDamage(ability.m_aoePrefab, null, visited);
                    if (ability.m_spawnPrefab != null)
                        foreach (var child in ability.m_spawnPrefab)
                            result |= SpawnDamage(child, null, visited);
                    break;
                case TriggerSpawnAbility _:
                    break;
                case IProjectile _:
                    result = null;
                    break;
            }

            visited.Remove(prefab);
            return result;
        }

        internal static DamageType Mask(HitData.DamageTypes damage)
        {
            DamageType mask = 0;
            foreach (var type in Types)
                if (Combat.DamageOfType(damage, type) > 0)
                    mask |= type;
            return mask;
        }
    }
}
