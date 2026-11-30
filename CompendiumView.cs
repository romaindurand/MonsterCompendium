using System;
using System.Collections.Generic;
using System.Linq;
using GUIFramework;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace MonsterCompendium
{
    internal sealed class CompendiumView : IDisposable
    {
        private const float LeftWidth = 310;
        private const float RowHeight = 32;
        private const float FactHeight = 29;
        private const float IconSize = 64;
        private static readonly string[] ToolbarNames = { "Texts", "Skills", "Trophies", "Achievements", "PVP", "CraftingBook" };
        private static readonly Color Gold = new Color32(255, 194, 104, 255);
        private static readonly Color Ink = new Color32(16, 14, 13, 224);
        private static readonly Color RowFill = new Color32(215, 201, 181, 18);
        private static readonly Color SelectedFill = new Color32(193, 129, 47, 143);
        private static readonly Color UnreadFill = new Color32(193, 129, 47, 46);
        private static readonly Color Muted = new Color32(205, 191, 169, 255);
        private static readonly Color Rule = new Color32(173, 116, 53, 125);

        private readonly RectTransform bar;
        private readonly RectTransform icon;
        private readonly RectTransform modal;
        private readonly RectTransform presetOverlay;
        private readonly Canvas canvas;
        private readonly bool embedded;
        private readonly Texture2D texture;
        private readonly Sprite sprite;
        private readonly BookScroll list;
        private readonly BookScroll details;
        private readonly BookScroll menu;
        private readonly GuiInputField search;
        private readonly TMP_Text presetLabel;
        private readonly TMP_Text detailTitle;
        private readonly TMP_Text body;
        private readonly Creatures catalog;
        private readonly Func<Journal> currentJournal;
        private readonly Func<Fact, bool> markRead;
        private readonly List<(Creature Creature, Image Background, TMP_Text Label, Image Marker)> creatureRows =
            new List<(Creature, Image, TMP_Text, Image)>();
        private readonly List<(Fact Fact, float Top, float Height)> detailRows = new List<(Fact, float, float)>();
        private readonly HashSet<Fact> highlighted = new HashSet<Fact>();
        private readonly List<RectTransform> toolbarButtons = new List<RectTransform>();
        private readonly Dictionary<RectTransform, (Vector3 Original, Vector3 Applied)> toolbarPositions =
            new Dictionary<RectTransform, (Vector3, Vector3)>();
        private (FactKind Kind, string Value)? preset;
        private Dictionary<string, string> creatureNames;
        private Creature selected;
        private FactKind? menuGroup;

        public bool IsOpen => modal && modal.gameObject.activeInHierarchy;
        public bool IsSearchFocused => IsOpen && search.isActiveAndEnabled && search.isFocused;

        public static CompendiumView Create(InventoryGui gui, Creatures catalog, Func<Journal> currentJournal,
            Action toggle, Func<Fact, bool> markRead, RectTransform host = null)
        {
            var bar = gui.m_info;
            var sourceCanvas = bar ? bar.GetComponentInParent<Canvas>(true) : null;
            var skills = gui.m_skillsDialog ? gui.m_skillsDialog.transform.Find("SkillsFrame") : null;
            var background = gui.m_crafting ? gui.m_crafting.Find("Bkg")?.GetComponent<Image>() : null;
            if (!background && skills)
                background = skills.Find("bkg")?.GetComponent<Image>();
            var close = skills ? skills.Find("Closebutton")?.GetComponent<Image>() : null;
            var title = skills ? skills.Find("topic")?.GetComponent<TMP_Text>() : null;
            if (!title || !gui.m_recipeDecription || (!host && (!sourceCanvas || !background || !close)))
                return null;

            var group = gui.m_skillsDialog.GetComponent<UIGroupHandler>();
            var recipeScroll = gui.m_recipeListRoot ? gui.m_recipeListRoot.GetComponentInParent<ScrollRect>(true) : null;
            return new CompendiumView(bar, sourceCanvas, background, close, title, gui.m_recipeDecription,
                group ? group.m_groupPriority : 2, recipeScroll ? recipeScroll.scrollSensitivity : 3000f,
                catalog, currentJournal, toggle, markRead, gui, host);
        }

        private CompendiumView(RectTransform bar, Canvas sourceCanvas, Image background, Image buttonStyle,
            TMP_Text titleStyle, TMP_Text body, int priority, float sensitivity, Creatures catalog,
            Func<Journal> currentJournal, Action toggle, Func<Fact, bool> markRead, InventoryGui gui, RectTransform host)
        {
            this.bar = bar;
            this.body = body;
            this.catalog = catalog;
            this.currentJournal = currentJournal;
            this.markRead = markRead;

            embedded = host;
            float frameWidth = embedded ? 1120 : 1080;
            RectTransform panel;
            if (embedded)
            {
                modal = BookUi.Rect("Monster compendium", host);
                panel = modal;
            }
            else
            {
                icon = BookUi.Rect("MonsterCompendium", bar);
                icon.sizeDelta = Vector2.one * IconSize;
                texture = BookUi.LoadBookTexture();
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f);
                var image = BookUi.Image(icon, Color.white);
                image.sprite = sprite;
                image.preserveAspect = true;
                BookUi.Button(icon, image, toggle);

                var styleTooltip = bar.Find("Skills")?.GetComponent<UITooltip>();
                if (styleTooltip && styleTooltip.m_tooltipPrefab)
                {
                    var tooltip = icon.gameObject.AddComponent<UITooltip>();
                    tooltip.m_tooltipPrefab = styleTooltip.m_tooltipPrefab;
                    tooltip.m_text = BookText.Title;
                }
                var canvasObject = new GameObject("MonsterCompendium Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvas = canvasObject.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingLayerID = sourceCanvas.sortingLayerID;
                canvas.sortingOrder = sourceCanvas.sortingOrder + 1;
                canvas.targetDisplay = sourceCanvas.targetDisplay;
                var scaler = canvasObject.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920, 1080);
                scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

                modal = BookUi.Rect("Monster compendium", canvas.transform);
                modal.gameObject.AddComponent<CanvasGroup>();
                var group = modal.gameObject.AddComponent<UIGroupHandler>();
                group.m_groupPriority = priority;

                var shade = BookUi.Rect("Backdrop", modal);
                BookUi.Fill(shade);
                BookUi.Button(shade, BookUi.Image(shade, new Color32(13, 9, 6, 184)), Close);

                panel = BookUi.Rect("Frame", modal);
                panel.sizeDelta = new Vector2(frameWidth, 704);
                BookUi.Image(panel, background.color, background, raycast: true);
                BookUi.Label(BookUi.Place("Title", panel, 170, 13, 740, 44), titleStyle,
                    BookText.Title, 32, TextAlignmentOptions.Center).color = Gold;
                var close = BookUi.Place("Close", panel, 924, 16, 132, 38);
                group.m_defaultElement = close.gameObject;
                BookUi.Button(close, BookUi.Image(close, buttonStyle.color, buttonStyle), Close);
                Label(close, BookText.Label("Close", "Fermer"), 19, TextAlignmentOptions.Center);
            }
            BookUi.Fill(modal);
            modal.gameObject.SetActive(false);

            var descriptionStyle = body.GetComponentInParent<Image>(true);
            var recipeScroll = gui.m_recipeListRoot ? gui.m_recipeListRoot.GetComponentInParent<ScrollRect>(true) : null;
            var listStyle = recipeScroll ? recipeScroll.GetComponent<Image>() : null;
            var scrollbarStyle = gui.m_recipeListScroll;
            var left = BookUi.Place("Creatures", panel, 24, 70, LeftWidth, 610);
            BookUi.Image(left, listStyle ? listStyle.color : Ink, listStyle);
            search = AddSearch(left);
            var presetButton = BookUi.Place("Presets", left, 8, 47, LeftWidth - 16, 35);
            var tabSkin = gui.m_tabCraft ? gui.m_tabCraft.image : null;
            var presetImage = BookUi.Image(presetButton, tabSkin ? tabSkin.color : RowFill, tabSkin);
            BookUi.Button(presetButton, presetImage, ToggleMenu);
            presetLabel = Label(presetButton, "", 17, TextAlignmentOptions.MidlineLeft, 10, 38);
            AddChevron(presetButton, LeftWidth - 37, 15);
            UpdatePresetCaption();
            list = new BookScroll(BookUi.Place("Creature list", left, 3, 88, LeftWidth - 6, 519),
                LeftWidth - 6, true, sensitivity, scrollbarStyle);

            const float sheetLeft = 348;
            float rightWidth = frameWidth - sheetLeft - 24;
            var right = BookUi.Place("Creature sheet", panel, sheetLeft, 70, rightWidth, 610);
            BookUi.Image(right, descriptionStyle ? descriptionStyle.color : Ink, descriptionStyle);
            detailTitle = BookUi.Label(BookUi.Place("Creature", right, 20, 11, rightWidth - 40, 44),
                gui.m_recipeName ? gui.m_recipeName : titleStyle, "", 31, TextAlignmentOptions.MidlineLeft);
            detailTitle.color = Gold;
            detailTitle.richText = false;
            BookUi.Image(BookUi.Place("Sheet rule", right, 20, 58, rightWidth - 40, 1), Rule);
            details = new BookScroll(BookUi.Place("Observations", right, 13, 65, rightWidth - 26, 536),
                rightWidth - 26, true, sensitivity, scrollbarStyle);

            presetOverlay = BookUi.Rect("Preset overlay", modal);
            BookUi.Fill(presetOverlay);
            var catcher = BookUi.Rect("Dismiss presets", presetOverlay);
            BookUi.Fill(catcher);
            BookUi.Button(catcher, BookUi.Image(catcher, Color.clear), CloseMenu);
            var menuRoot = BookUi.Rect("Preset choices", presetOverlay);
            menuRoot.anchorMin = menuRoot.anchorMax = Vector2.one * .5f;
            menuRoot.pivot = new Vector2(0, 1);
            menuRoot.anchoredPosition = new Vector2(32 - frameWidth / 2, 198);
            menuRoot.sizeDelta = new Vector2(LeftWidth - 16, 314);
            BookUi.Image(menuRoot, tabSkin ? tabSkin.color : Ink, tabSkin, raycast: true);
            menu = new BookScroll(menuRoot, LeftWidth - 16, true, sensitivity, scrollbarStyle);
            CloseMenu();
        }

        private static void AddChevron(RectTransform parent, float x, float y)
        {
            var left = BookUi.Place("Chevron left", parent, x, y, 7, 1.5f);
            left.localRotation = Quaternion.Euler(0, 0, -40);
            BookUi.Image(left, Muted);
            var right = BookUi.Place("Chevron right", parent, x + 5, y + 4.5f, 7, 1.5f);
            right.localRotation = Quaternion.Euler(0, 0, 40);
            BookUi.Image(right, Muted);
        }

        private GuiInputField AddSearch(RectTransform left)
        {
            var rect = BookUi.Place("Name filter", left, 8, 8, LeftWidth - 16, 33);
            var background = BookUi.Image(rect, new Color32(33, 30, 27, 255), raycast: true);
            var textArea = BookUi.Rect("Text Area", rect);
            BookUi.Fill(textArea, 10, 0, 34, 0);
            textArea.gameObject.AddComponent<RectMask2D>();
            var text = Label(textArea, "", 19, TextAlignmentOptions.MidlineLeft);
            var placeholder = Label(textArea, BookText.Label("Filter by name", "Filtrer par nom"),
                19, TextAlignmentOptions.MidlineLeft);
            placeholder.color = Muted;

            var field = rect.gameObject.AddComponent<GuiInputField>();
            field.targetGraphic = background;
            field.textViewport = textArea;
            field.textComponent = text;
            field.placeholder = placeholder;
            field.lineType = TMP_InputField.LineType.SingleLine;
            field.richText = false;
            field.onValueChanged.AddListener(_ => RefreshList(reset: true));

            var clear = BookUi.Place("Clear filter", rect, LeftWidth - 49, 2, 31, 29);
            BookUi.Button(clear, BookUi.Image(clear, Color.clear), () => field.text = "");
            Label(clear, "×", 25, TextAlignmentOptions.Center).color = Gold;
            return field;
        }

        public void PositionIcon()
        {
            if (!icon)
                return;

            toolbarButtons.Clear();
            foreach (string name in ToolbarNames)
            {
                var button = bar.Find(name) as RectTransform;
                if (button && button.gameObject.activeSelf)
                    toolbarButtons.Add(button);
            }
            if (toolbarButtons.Count == 0)
                return;

            float y = toolbarButtons[0].localPosition.y;
            toolbarButtons.Add(icon);
            float width = bar.rect.width > IconSize ? bar.rect.width : 560;
            float spacing = Mathf.Min(84, (width - IconSize - 36) / (toolbarButtons.Count - 1));
            float left = bar.rect.center.x - spacing * (toolbarButtons.Count - 1) / 2;
            for (int i = 0; i < toolbarButtons.Count; i++)
            {
                var button = toolbarButtons[i];
                Vector3 current = button.localPosition;
                var applied = new Vector3(left + spacing * i, y, current.z);
                if (button != icon)
                {
                    var original = toolbarPositions.TryGetValue(button, out var saved) && current == saved.Applied
                        ? saved.Original : current;
                    toolbarPositions[button] = (original, applied);
                }

                if (current != applied)
                    button.localPosition = applied;
            }
        }

        public void Open()
        {
            ClearFocus();
            UpdateCreatureNames();
            modal.gameObject.SetActive(true);
            highlighted.Clear();
            RefreshList(reset: !embedded);
            if (embedded)
                DisplaySelected(reset: false);
            else
                Select(null);
        }

        public void Close()
        {
            if (!modal || !modal.gameObject.activeSelf)
                return;

            ClearFocus();
            CloseMenu();
            modal.gameObject.SetActive(false);
        }

        public void Reset()
        {
            Close();
            selected = null;
            highlighted.Clear();
            search.SetTextWithoutNotify("");
            preset = null;
            UpdatePresetCaption();
        }

        public bool HandleBack()
        {
            if (!IsOpen)
                return false;

            if (presetOverlay.gameObject.activeSelf)
                CloseMenu();
            else if (search.isFocused || (EventSystem.current && EventSystem.current.currentSelectedGameObject == search.gameObject))
                ClearFocus();
            else
                return false;

            return true;
        }

        private void ClearFocus()
        {
            if (search.isFocused)
                search.DeactivateInputField();
            if (EventSystem.current)
                EventSystem.current.SetSelectedGameObject(null);
        }

        public void Refresh()
        {
            UpdateCreatureNames();
            RefreshList(reset: false);
            DisplaySelected(reset: false);
            if (presetOverlay.gameObject.activeSelf)
                ShowMenu(menuGroup, reset: false);
        }

        private void RefreshList(bool reset)
        {
            var journal = currentJournal();
            if (!IsOpen || journal == null)
                return;

            var creatures = SeenCreatures(journal).OrderBy(CreatureName, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(creature => creature.Id, StringComparer.Ordinal);
            BookUi.Clear(list.Content);
            creatureRows.Clear();
            float y = 0;
            foreach (var creature in creatures)
            {
                string name = CreatureName(creature);
                if (!Journal.MatchesName(name, search.text)
                    || (preset.HasValue && !journal.Has(creature.Id, preset.Value.Kind, preset.Value.Value)))
                    continue;

                var row = BookUi.Place(creature.Id, list.Content, 0, y, list.Width, RowHeight);
                var fill = BookUi.Image(row, RowFill);
                var marker = BookUi.Image(BookUi.Place("Unread marker", row, 0, 0, 3, RowHeight), Gold);
                BookUi.Button(row, fill, () => Select(creature));
                var label = Label(row, name, 18, TextAlignmentOptions.MidlineLeft, 12, 8);
                creatureRows.Add((creature, fill, label, marker));
                y += RowHeight + 3;
            }
            if (creatureRows.Count == 0)
            {
                Label(BookUi.Place("No matches", list.Content, 0, 0, list.Width, RowHeight),
                    creatureNames.Count == 0
                        ? BookText.Label("No creatures sighted yet.", "Aucune créature aperçue.")
                        : BookText.Label("No matching creatures.", "Aucune créature correspondante."),
                    17, TextAlignmentOptions.MidlineLeft, 8);
                y = RowHeight;
            }

            list.SetHeight(y, reset);
            if (selected != null && !creatureRows.Any(row => row.Creature == selected))
                Select(null);
            else
                RefreshMarkers();
        }

        private void RefreshMarkers()
        {
            var journal = currentJournal();
            foreach (var row in creatureRows)
            {
                bool unread = journal.HasUnread(row.Creature.Id);
                row.Background.color = row.Creature == selected ? SelectedFill : RowFill;
                row.Label.color = unread ? Gold : body.color;
                row.Marker.enabled = unread;
            }
        }

        private void Select(Creature creature)
        {
            if (selected != creature)
            {
                selected = creature;
                highlighted.Clear();
            }
            DisplaySelected(reset: true);
            RefreshMarkers();
        }

        private void DisplaySelected(bool reset)
        {
            detailTitle.text = selected == null
                ? BookText.Label("Select a creature", "Sélectionnez une créature") : CreatureName(selected);
            BookUi.Clear(details.Content);
            detailRows.Clear();
            if (selected == null)
            {
                details.SetHeight(0, reset);
                return;
            }

            var sections = currentJournal().For(selected.Id).OrderBy(fact => fact.Kind)
                .ThenBy(fact => fact.Value, StringComparer.OrdinalIgnoreCase).GroupBy(fact => fact.Kind).ToArray();
            float y = 0;
            foreach (var section in sections)
            {
                bool isSummary = section.Key < FactKind.Attack;
                if (!isSummary)
                    y = AddSectionTitle(y, BookText.Section(section.Key));

                bool first = true;
                foreach (var fact in section)
                {
                    AddObservation(fact, y, first && isSummary ? BookText.Section(section.Key) : "");
                    y += FactHeight + 2;
                    first = false;
                }
            }

            if (sections.Length == 0)
            {
                Label(BookUi.Place("No observations", details.Content, 0, 0, details.Width, RowHeight),
                    BookText.Label("No observations yet.", "Aucune observation pour le moment."),
                    18, TextAlignmentOptions.MidlineLeft, 8);
                y = RowHeight;
            }

            details.SetHeight(y, reset);
        }

        private float AddSectionTitle(float y, string title)
        {
            y += 12;
            BookUi.Image(BookUi.Place("Section rule", details.Content, 7, y, details.Width - 14, 1), Rule);
            Label(BookUi.Place("Section", details.Content, 0, y + 5, details.Width, 31), title,
                21, TextAlignmentOptions.MidlineLeft, 12).color = Gold;
            return y + 39;
        }

        private void AddObservation(Fact fact, float top, string caption)
        {
            if (fact.Unread)
                highlighted.Add(fact);

            bool isNew = highlighted.Contains(fact);
            var row = BookUi.Place("Observation", details.Content, 0, top, details.Width, FactHeight);
            if (isNew)
            {
                BookUi.Image(row, UnreadFill);
                BookUi.Image(BookUi.Place("New observation", row, 0, 0, 2, FactHeight), Gold);
            }
            else
                BookUi.Image(BookUi.Place("Row rule", row, 8, FactHeight - 1, details.Width - 16, 1), RowFill);

            if (fact.Kind == FactKind.Attack)
            {
                string attack = BookText.Attack(fact.Value, selected.DamageForAttack(fact.Value));
                var label = Label(row, attack, 18, TextAlignmentOptions.MidlineLeft, 12, 12);
                label.enableAutoSizing = true;
                label.fontSizeMin = 15;
                label.fontSizeMax = 18;
                if (isNew)
                    label.color = Gold;
            }
            else
            {
                const float valueInset = 223;
                string value;
                if (fact.Kind == FactKind.Damage)
                    (caption, value) = BookText.DamageResponse(fact.Value);
                else
                    value = BookText.Value(fact.Kind, fact.Value);

                Label(row, caption, 17, TextAlignmentOptions.MidlineLeft, 12, details.Width - valueInset + 10).color = Muted;
                var label = Label(row, value, 18, TextAlignmentOptions.MidlineLeft, valueInset, 12);
                if (isNew)
                    label.color = Gold;
            }

            detailRows.Add((fact, top, FactHeight));
        }

        public void ReadVisibleFacts()
        {
            if (presetOverlay.gameObject.activeSelf)
                return;

            bool changed = false;
            foreach (var row in detailRows)
                if (row.Fact.Unread && details.Shows(row.Top, row.Height))
                    changed |= markRead(row.Fact);

            if (changed)
                RefreshMarkers();
        }

        private void ToggleMenu()
        {
            if (presetOverlay.gameObject.activeSelf)
                CloseMenu();
            else
            {
                ClearFocus();
                presetOverlay.gameObject.SetActive(true);
                ShowMenu(null);
            }
        }

        private void CloseMenu() => presetOverlay.gameObject.SetActive(false);

        private void ShowMenu(FactKind? group, bool reset = true)
        {
            menuGroup = group;
            BookUi.Clear(menu.Content);
            float y = 0;
            if (!group.HasValue)
            {
                AddChoice(ref y, BookText.Label("All sighted creatures", "Toutes les créatures aperçues"), () => SetPreset(null), preset == null);
                AddChoice(ref y, BookText.Section(FactKind.Biome) + "  >", () => ShowMenu(FactKind.Biome),
                    preset?.Kind == FactKind.Biome);
                AddChoice(ref y, BookText.Section(FactKind.Faction) + "  >", () => ShowMenu(FactKind.Faction),
                    preset?.Kind == FactKind.Faction);
                AddChoice(ref y, BookText.Value(FactKind.Taming, "true"), () => SetPreset((FactKind.Taming, "true")),
                    preset?.Kind == FactKind.Taming);
            }
            else
            {
                AddChoice(ref y, BookText.Label("<  Back", "<  Retour"), () => ShowMenu(null));
                var journal = currentJournal();
                var values = SeenCreatures(journal).SelectMany(creature => journal.For(creature.Id))
                    .Where(fact => fact.Kind == group.Value).Select(fact => fact.Value).Distinct()
                    .OrderBy(value => BookText.Value(group.Value, value), StringComparer.CurrentCultureIgnoreCase).ToArray();
                foreach (string value in values)
                    AddChoice(ref y, BookText.Value(group.Value, value), () => SetPreset((group.Value, value)),
                        preset?.Kind == group.Value && preset?.Value == value);

                if (values.Length == 0)
                {
                    Label(BookUi.Place("No presets", menu.Content, 0, y, menu.Width, RowHeight),
                        BookText.Label("No observations yet.", "Aucune observation pour le moment."),
                        17, TextAlignmentOptions.MidlineLeft, 8);
                    y += RowHeight;
                }
            }
            menu.SetHeight(y, reset);
        }

        private void AddChoice(ref float y, string text, Action onClick, bool active = false)
        {
            var rect = BookUi.Place("Preset choice", menu.Content, 0, y, menu.Width, RowHeight);
            BookUi.Button(rect, BookUi.Image(rect, active ? SelectedFill : RowFill), onClick);
            var label = Label(rect, text, 18, TextAlignmentOptions.MidlineLeft, 10, 5);
            if (active)
                label.color = Gold;
            y += RowHeight + 3;
        }

        private void SetPreset((FactKind Kind, string Value)? value)
        {
            preset = value;
            CloseMenu();
            UpdatePresetCaption();
            RefreshList(reset: true);
        }

        private void UpdatePresetCaption()
        {
            presetLabel.text = preset.HasValue ? BookText.Value(preset.Value.Kind, preset.Value.Value)
                : BookText.Label("All sighted creatures", "Toutes les créatures aperçues");
            presetLabel.color = preset.HasValue ? Gold : body.color;
        }

        private TMP_Text Label(RectTransform parent, string text, int size, TextAlignmentOptions alignment,
            float left = 0, float right = 0)
        {
            var rect = BookUi.Rect("Label", parent);
            BookUi.Fill(rect, left, 0, right, 0);
            var label = BookUi.Label(rect, body, text, size, alignment);
            label.richText = false;
            return label;
        }

        private void UpdateCreatureNames()
        {
            var localization = Localization.instance;
            creatureNames = CreatureNames.Build(SeenCreatures(currentJournal()).Select(creature =>
                (creature.Id, localization.Localize(creature.NameKey))), localization.GetSelectedLanguage() == "French");
        }

        private IEnumerable<Creature> SeenCreatures(Journal journal) =>
            catalog.Entries.Where(creature => journal.HasSeen(creature.Id));

        private string CreatureName(Creature creature) => creatureNames[creature.Id];

        public void Dispose()
        {
            Close();
            foreach (var position in toolbarPositions)
                if (position.Key && position.Key.localPosition == position.Value.Applied)
                    position.Key.localPosition = position.Value.Original;
            if (icon)
                Object.Destroy(icon.gameObject);
            if (embedded)
            {
                if (modal)
                    Object.Destroy(modal.gameObject);
            }
            else
            {
                if (canvas)
                    Object.Destroy(canvas.gameObject);
                Object.Destroy(sprite);
                Object.Destroy(texture);
            }
        }
    }
}
