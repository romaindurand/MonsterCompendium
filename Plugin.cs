using System;
using System.Collections.Generic;
using System.Globalization;
using BepInEx;
using BepInEx.Bootstrap;
using HarmonyLib;
using UnityEngine;

namespace MonsterCompendium
{
    [BepInPlugin(Guid, "MonsterCompendium", Version)]
    [BepInDependency(CraftingBookGuid, BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Guid = "fr.romaindurand.monstercompendium";
        private const string CraftingBookGuid = "fr.romaindurand.craftingbook";
        private const string Version = "1.2.1";
        private const string SaveKey = Guid + ".journal.v1";

        private static readonly Func<Tameable, int> Tameness = AccessTools.MethodDelegate<Func<Tameable, int>>(
            AccessTools.Method(typeof(Tameable), "GetTameness"));
        internal static Plugin Instance { get; private set; }

        internal readonly Creatures Catalog = new Creatures();
        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly Dictionary<Humanoid, (Creature Creature, string Name, float Started, bool Released)> attacks =
            new Dictionary<Humanoid, (Creature, string, float, bool)>();
        private readonly List<Humanoid> finishedAttacks = new List<Humanoid>();
        private Harmony harmony;
        private InventoryGui inventory;
        private CompendiumView view;
        private Player player;
        private Journal journal;
        private ZRoutedRpc rpc;
        private int occluders;
        private float nextLook;
        private bool dirty;
        private bool viewDirty;
        private bool triedAttach;
        private bool sharedBook;
        private bool observationErrorLogged;

        private void Awake()
        {
            Instance = this;
            occluders = LayerMask.GetMask("Default", "Default_small", "static_solid", "piece", "terrain", "viewblock", "vehicle");
            harmony = new Harmony(Guid);
            harmony.PatchAll(typeof(Plugin).Assembly);
            sharedBook = RegisterBookTab();
            Logger.LogInfo($"MonsterCompendium {Version} loaded ({Guid}).");
        }

        private void LateUpdate()
        {
            RegisterNetwork();
            if (Catalog.Refresh())
                viewDirty = true;

            if (EnsurePlayer())
            {
                CheckAttacks();
                LookForCreatures();
            }

            if (!sharedBook)
                UpdateStandaloneBook();

            if (view != null)
            {
                if (!CanUseBook() || !InventoryGui.IsVisible())
                {
                    if (!sharedBook)
                        view.Close();
                }
                else
                {
                    if (!sharedBook)
                        view.PositionIcon();

                    if (view.IsOpen)
                    {
                        if (viewDirty)
                            view.Refresh();
                        view.ReadVisibleFacts();
                    }
                }
            }
            viewDirty = false;
            SaveJournal();
        }

        private bool RegisterBookTab()
        {
            if (!Chainloader.PluginInfos.TryGetValue(CraftingBookGuid, out var info) || !info.Instance)
                return false;

            var factory = new Func<InventoryGui, RectTransform, (Action<bool>, Func<bool>, Action)>(CreateBookTab);
            var register = info.Instance.GetType().GetMethod("RegisterMonsterCompendium", new[] { factory.GetType() });
            if (register == null)
                return false;

            try
            {
                return register.Invoke(info.Instance, new object[] { factory }) is true;
            }
            catch (Exception error)
            {
                Logger.LogWarning($"Could not register the CraftingBook tab: {error}");
                return false;
            }
        }

        private (Action<bool> SetVisible, Func<bool> HandleBack, Action Dispose) CreateBookTab(InventoryGui gui, RectTransform host)
        {
            if (!host)
            {
                sharedBook = false;
                return default;
            }

            CompendiumView page;
            try
            {
                page = CompendiumView.Create(gui, Catalog, () => journal, null, MarkRead, host);
            }
            catch (Exception error)
            {
                Logger.LogWarning($"Could not create the CraftingBook tab: {error}");
                page = null;
            }

            if (page == null)
            {
                sharedBook = false;
                return default;
            }

            view?.Dispose();
            view = page;
            sharedBook = true;
            return (
                visible =>
                {
                    if (!this || !ReferenceEquals(view, page))
                        return;
                    if (visible && EnsurePlayer())
                        page.Open();
                    else
                        page.Close();
                },
                page.HandleBack,
                () =>
                {
                    if (ReferenceEquals(view, page))
                    {
                        view = null;
                        page.Dispose();
                    }
                });
        }

        private void UpdateStandaloneBook()
        {
            var gui = InventoryGui.instance;
            if (!ReferenceEquals(gui, inventory))
            {
                view?.Dispose();
                view = null;
                inventory = gui;
                triedAttach = false;
            }

            if (CanUseBook() && inventory && !triedAttach && Localization.instance != null)
            {
                triedAttach = true;
                view = CompendiumView.Create(inventory, Catalog, () => journal, ToggleBook, MarkRead);
                if (view == null)
                    Logger.LogWarning("MonsterCompendium could not find the inventory toolbar or Skills panel templates.");
            }
        }

        private bool EnsurePlayer()
        {
            var current = Player.m_localPlayer;
            if (!ReferenceEquals(player, current))
            {
                SaveJournal();
                player = current;
                journal = null;
                attacks.Clear();
                view?.Reset();
            }

            if (!player)
                return false;

            if (journal == null)
            {
                player.m_customData.TryGetValue(SaveKey, out string stored);
                journal = Journal.Load(stored);
                nextLook = 0f;
            }
            return true;
        }

        private bool CanUseBook() => player && !player.IsDead() && !player.InCutscene()
            && !player.IsTeleporting() && !Menu.IsVisible() && !Minimap.IsOpen() && !global::Console.IsVisible();

        private void ToggleBook()
        {
            if (view.IsOpen)
                view.Close();
            else if (EnsurePlayer() && CanUseBook() && InventoryGui.IsVisible())
                view.Open();
        }

        private void SaveJournal()
        {
            if (dirty && player && journal != null)
                player.m_customData[SaveKey] = journal.Save();
            dirty = false;
        }

        internal void Observe(Creature creature, FactKind kind, string value)
        {
            if (EnsurePlayer() && journal.Observe(creature.Id, kind, value))
            {
                dirty = true;
                viewDirty = true;
            }
        }

        private bool MarkRead(Fact fact)
        {
            if (!journal.Read(fact))
                return false;
            dirty = true;
            return true;
        }

        private void LookForCreatures()
        {
            if (Time.unscaledTime < nextLook || !CanUseBook() || InventoryGui.IsVisible())
                return;

            nextLook = Time.unscaledTime + 0.25f;
            var camera = Utils.GetMainCamera();
            if (!camera)
                return;

            var hovered = player.GetHoverObject();
            foreach (var character in Character.GetAllCharacters())
            {
                var entry = Catalog.Find(character);
                if (entry == null || !IsVisible(character, camera))
                    continue;

                ObserveSighting(entry, character);
                var tameable = character.GetComponent<Tameable>();
                if (tameable && (tameable.IsTamed()
                    || hovered && hovered.transform.IsChildOf(character.transform) && Tameness(tameable) > 0))
                    Observe(entry, FactKind.Taming, "true");
            }
        }

        internal void QueueAttack(Humanoid character, string trigger)
        {
            if (!EnsurePlayer())
                return;

            var creature = Catalog.Find(character);
            string attack = creature?.AttackForTrigger(trigger);
            if (attack == null)
                return;

            if (journal.Has(creature.Id, FactKind.Attack, attack))
                attacks.Remove(character);
            else
                attacks[character] = (creature, attack, Time.unscaledTime, false);
        }

        internal void ReleaseAttack(Humanoid character)
        {
            if (!EnsurePlayer() || !attacks.TryGetValue(character, out var attack))
                return;

            if (TryWitnessAttack(character, attack.Creature, attack.Name, Utils.GetMainCamera()))
                attacks.Remove(character);
            else
                attacks[character] = (attack.Creature, attack.Name, attack.Started, true);
        }

        private void CheckAttacks()
        {
            if (attacks.Count == 0)
                return;

            finishedAttacks.Clear();
            var camera = Utils.GetMainCamera();
            foreach (var entry in attacks)
            {
                var character = entry.Key;
                var attack = entry.Value;
                if (!character || Time.unscaledTime - attack.Started > 10f
                    || (attack.Released && (!character.InAttack()
                        || TryWitnessAttack(character, attack.Creature, attack.Name, camera))))
                    finishedAttacks.Add(character);
            }

            foreach (var character in finishedAttacks)
                attacks.Remove(character);
            finishedAttacks.Clear();
        }

        private bool TryWitnessAttack(Humanoid character, Creature creature, string attack, Camera camera)
        {
            if (!CanUseBook() || InventoryGui.IsVisible() || !IsVisible(character, camera))
                return false;

            ObserveSighting(creature, character);
            Observe(creature, FactKind.Attack, attack);
            return true;
        }

        private void ObserveSighting(Creature creature, Character character)
        {
            var position = character.transform.position;
            var terrain = Heightmap.FindHeightmap(position);
            if (terrain)
            {
                var biome = terrain.GetBiome(position);
                if (biome != Heightmap.Biome.None)
                    Observe(creature, FactKind.Biome, biome.ToString());
            }

            if (!character.IsTamed())
                Observe(creature, FactKind.Faction, character.GetFaction().ToString());
            Observe(creature, FactKind.Level, character.GetLevel().ToString(CultureInfo.InvariantCulture));
        }

        private bool IsVisible(Character character, Camera camera)
        {
            if (!camera || !character || !character.isActiveAndEnabled || character.IsDead()
                || (!InView(camera, character, character.GetCenterPoint())
                    && !InView(camera, character, character.GetTopPoint())))
                return false;

            var visual = character.GetVisual();
            (visual ? visual : character.gameObject).GetComponentsInChildren(false, renderers);
            foreach (var renderer in renderers)
            {
                if (renderer && renderer.enabled && renderer.isVisible
                    && (camera.cullingMask & (1 << renderer.gameObject.layer)) != 0)
                    return true;
            }

            return false;
        }

        private bool InView(Camera camera, Character character, Vector3 point)
        {
            var viewport = camera.WorldToViewportPoint(point);
            if (viewport.z <= camera.nearClipPlane || viewport.z >= camera.farClipPlane
                || viewport.x <= 0 || viewport.x >= 1 || viewport.y <= 0 || viewport.y >= 1)
                return false;

            var origin = camera.transform.position;
            return (!Physics.Linecast(origin, point, out var hit, occluders, QueryTriggerInteraction.Ignore)
                || hit.collider.transform.IsChildOf(character.transform)) && !ParticleMist.IsMistBlocked(origin, point);
        }

        private void RegisterNetwork()
        {
            var current = ZRoutedRpc.instance;
            if (current == null || ReferenceEquals(current, rpc))
                return;

            rpc = current;
            rpc.Register<ZPackage>(Combat.DamageResultRpc, Combat.ReceiveDamage);
        }

        internal void LogObservationError(Exception error)
        {
            if (observationErrorLogged)
                return;
            observationErrorLogged = true;
            Logger.LogWarning($"MonsterCompendium observation failed: {error}");
        }

        private void OnDestroy()
        {
            SaveJournal();
            harmony?.UnpatchSelf();
            view?.Dispose();
            view = null;
            Instance = null;
        }

        [HarmonyPatch(typeof(Player), nameof(Player.Save))]
        private static class SavingCharacter
        {
            private static void Prefix(Player __instance)
            {
                var plugin = Instance;
                if (plugin && ReferenceEquals(plugin.player, __instance))
                    plugin.SaveJournal();
            }
        }

        [HarmonyPatch(typeof(InventoryGui), nameof(InventoryGui.Hide))]
        private static class InventoryClosed
        {
            private static void Postfix(InventoryGui __instance)
            {
                var plugin = Instance;
                if (plugin && !plugin.sharedBook && plugin.inventory == __instance)
                    plugin.view?.Close();
            }
        }

        private static bool IsSearchFocused => Instance && Instance.view?.IsSearchFocused == true;

        [HarmonyPatch(typeof(PlayerController), "TakeInput")]
        private static class PlayerControls
        {
            private static bool Prefix(ref bool __result)
            {
                if (!IsSearchFocused)
                    return true;

                __result = false;
                return false;
            }
        }

        [HarmonyPatch(typeof(ZInput), nameof(ZInput.GetButtonDown), new[] { typeof(string) })]
        private static class InventoryShortcuts
        {
            private static void Postfix(string __0, ref bool __result)
            {
                // The text field receives the key independently of the game's bound actions.
                if (__result && (__0 == "Use" || __0 == "Inventory") && IsSearchFocused)
                    __result = false;
            }
        }

        [HarmonyPatch(typeof(InventoryGui), "Update")]
        private static class CancelBook
        {
            private static bool Prefix(InventoryGui __instance)
            {
                var plugin = Instance;
                if (!plugin || plugin.sharedBook || plugin.inventory != __instance || plugin.view?.IsOpen != true
                    || !plugin.CanUseBook())
                    return true;

                if (!ZInput.GetKeyDown(KeyCode.Escape, true) && !ZInput.GetButtonDown("JoyButtonB"))
                    return true;

                ZInput.ResetButtonStatus("JoyButtonB");
                if (!plugin.view.HandleBack())
                    plugin.view.Close();
                return false;
            }
        }
    }
}
