using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using HitModifier = HitData.DamageModifier;
using HitType = HitData.DamageType;

namespace MonsterCompendium
{
    internal static class Combat
    {
        internal const string DamageResultRpc = Plugin.Guid + ".damage.v1";

        private static readonly HitType[] Types =
        {
            HitType.Blunt, HitType.Slash, HitType.Pierce, HitType.Chop, HitType.Pickaxe,
            HitType.Fire, HitType.Frost, HitType.Lightning, HitType.Poison, HitType.Spirit
        };

        [HarmonyPatch(typeof(ZSyncAnimation), "RPC_SetTrigger")]
        private static class AttackTrigger
        {
            private static void Postfix(ZSyncAnimation __instance, string __1)
            {
                var plugin = Plugin.Instance;
                if (!plugin || !Player.m_localPlayer)
                    return;

                try
                {
                    var character = __instance.GetComponentInParent<Humanoid>();
                    if (character && !character.IsPlayer())
                        plugin.QueueAttack(character, __1);
                }
                catch (Exception error)
                {
                    plugin.LogObservationError(error);
                }
            }
        }

        // Both Hit and OnAttackTrigger animation events dispatch here, including on observing peers.
        [HarmonyPatch(typeof(Humanoid), nameof(Humanoid.OnAttackTrigger))]
        private static class AttackReleased
        {
            private static void Postfix(Humanoid __instance)
            {
                var plugin = Plugin.Instance;
                if (!plugin || !Player.m_localPlayer || __instance.IsPlayer())
                    return;

                try
                {
                    plugin.ReleaseAttack(__instance);
                }
                catch (Exception error)
                {
                    plugin.LogObservationError(error);
                }
            }
        }

        [HarmonyPatch(typeof(Character), "RPC_Damage")]
        private static class DamageResolution
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var original = AccessTools.Method(typeof(HitData), nameof(HitData.ApplyResistance));
                var replacement = AccessTools.Method(typeof(Combat), nameof(ApplyAndObserve));
                foreach (var instruction in instructions)
                {
                    if (!instruction.Calls(original))
                    {
                        yield return instruction;
                        continue;
                    }

                    var target = new CodeInstruction(OpCodes.Ldarg_0);
                    target.labels.AddRange(instruction.labels);
                    target.blocks.AddRange(instruction.blocks);
                    yield return target;
                    yield return new CodeInstruction(OpCodes.Call, replacement);
                }
            }
        }

        private static void ApplyAndObserve(HitData hit, HitData.DamageModifiers modifiers, out HitModifier result,
            Character target)
        {
            // Keep the native calculation intact, including immunity when it reduces damage to zero.
            var incoming = hit.m_damage;
            hit.ApplyResistance(modifiers, out result);

            var plugin = Plugin.Instance;
            if (!plugin || !target || target.IsPlayer())
                return;

            try
            {
                ObserveDamage(plugin, target, hit, incoming, modifiers);
            }
            catch (Exception error)
            {
                plugin.LogObservationError(error);
            }
        }

        private static void ObserveDamage(Plugin plugin, Character target, HitData hit, HitData.DamageTypes damage,
            HitData.DamageModifiers modifiers)
        {
            if (!(hit.GetAttacker() is Player attacker) || !attacker)
                return;

            var creature = plugin.Catalog.Find(target);
            if (creature == null)
                return;

            short spot = hit.m_weakSpot;
            bool weakSpot = spot >= 0 && target.m_weakSpots != null
                && spot < target.m_weakSpots.Length && target.m_weakSpots[spot];
            var local = Player.m_localPlayer;
            uint applied = 0;
            for (int i = 0; i < Types.Length; i++)
            {
                if (DamageOfType(damage, Types[i]) <= 0)
                    continue;

                var modifier = modifiers.GetModifier(Types[i]);
                if (modifier == HitModifier.Ignore || !Enum.IsDefined(typeof(HitModifier), modifier))
                    continue;

                if (attacker == local)
                    StoreDamage(plugin, creature, Types[i], modifier, weakSpot);
                else
                    applied |= 1u << i;
            }

            if (applied == 0)
                return;

            var rpc = ZRoutedRpc.instance;
            var attackerId = attacker.GetZDOID();
            long owner = ZDOMan.instance?.GetZDO(attackerId)?.GetOwner() ?? 0L;
            if (rpc == null || owner == 0L || owner == ZNet.GetUID())
                return;

            var packet = new ZPackage();
            packet.Write(attackerId);
            packet.Write(target.GetZDOID());
            packet.Write(weakSpot);
            for (int i = 0; i < Types.Length; i++)
            {
                if ((applied & (1u << i)) != 0)
                {
                    packet.Write((byte)i);
                    packet.Write((byte)modifiers.GetModifier(Types[i]));
                }
            }
            rpc.InvokeRoutedRPC(owner, DamageResultRpc, packet);
        }

        internal static void ReceiveDamage(long sender, ZPackage packet)
        {
            var plugin = Plugin.Instance;
            var player = Player.m_localPlayer;
            if (!plugin || !player || packet == null)
                return;

            try
            {
                // Two ZDOIDs, the location flag, and at most one pair per damage type.
                int size = packet.Size();
                const int headerSize = 25;
                if (size <= headerSize || size > headerSize + 2 * Types.Length || (size - headerSize) % 2 != 0
                    || packet.ReadZDOID() != player.GetZDOID())
                    return;

                var target = ZDOMan.instance?.GetZDO(packet.ReadZDOID());
                if (target == null || target.GetOwner() != sender)
                    return;

                var creature = plugin.Catalog.Find(target);
                if (creature == null)
                    return;

                bool weakSpot = packet.ReadBool();
                while (packet.GetPos() < size)
                {
                    int index = packet.ReadByte();
                    var modifier = (HitModifier)packet.ReadByte();
                    if (index < Types.Length && modifier != HitModifier.Ignore
                        && Enum.IsDefined(typeof(HitModifier), modifier))
                        StoreDamage(plugin, creature, Types[index], modifier, weakSpot);
                }
            }
            catch (Exception error)
            {
                plugin.LogObservationError(error);
            }
        }

        private static void StoreDamage(Plugin plugin, Creature creature, HitType type, HitModifier modifier, bool weakSpot) =>
            plugin.Observe(creature, FactKind.Damage, $"{type}:{modifier}:{(weakSpot ? "weakspot" : "body")}");

        internal static float DamageOfType(HitData.DamageTypes damage, HitType type)
        {
            switch (type)
            {
                case HitType.Blunt: return damage.m_blunt;
                case HitType.Slash: return damage.m_slash;
                case HitType.Pierce: return damage.m_pierce;
                case HitType.Chop: return damage.m_chop;
                case HitType.Pickaxe: return damage.m_pickaxe;
                case HitType.Fire: return damage.m_fire;
                case HitType.Frost: return damage.m_frost;
                case HitType.Lightning: return damage.m_lightning;
                case HitType.Poison: return damage.m_poison;
                case HitType.Spirit: return damage.m_spirit;
                case HitType.Damage: return damage.m_damage;
                case HitType.NonPlayer: return damage.m_nonPlayer;
                default: return 0;
            }
        }
    }
}
