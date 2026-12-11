using System.Collections.Generic;
using System.Linq;
using TsiYuki.Core.Editor;
using TsiYuki.Core.Menus.Editor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDK3.Avatars.ScriptableObjects;

namespace TsiYuki.Wardrobe.Editor
{
    // Editing view over the YukiWardrobe components of one avatar. The window
    // holds no wardrobe data: every edit goes straight to the component
    // through Undo, so it can be closed at any time without losing anything.
    public class WardrobeWindow : EditorWindow
    {
        static YukiLocalizer L => WardrobeText.L;
        static GUILayoutOption IconHeight => GUILayout.Height(EditorGUIUtility.singleLineHeight);

        enum Page { Item, MenuPreview, Issues }
        enum OutfitTab { General, Pieces, Covers, Body, Objects, Menus, Variants }

        const int SettingsIndex = -1;
        const int LooksIndex = -2;

        [SerializeField] VRCAvatarDescriptor avatar;
        [SerializeField] int wardrobeIndex;
        [SerializeField] int selected = SettingsIndex;
        [SerializeField] OutfitTab tab;
        [SerializeField] Page page;
        [SerializeField] string newCategory = "";

        Vector2 leftScroll, rightScroll;
        ReorderableList list;
        YukiWardrobe listOwner;
        PiecesTab pieces;
        PiecesTab Pieces => pieces ??= new PiecesTab(OnChanged);

        WardrobeSet set;
        List<Conflict> conflicts = new List<Conflict>();
        List<ParameterBudget.Usage> budget = new List<ParameterBudget.Usage>();
        double lastRefresh;
        readonly HashSet<string> folded = new HashSet<string>();

        static string _version;
        static string Version
        {
            get
            {
                if (_version != null) return _version;
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(WardrobeWindow).Assembly);
                return _version = info != null ? "v" + info.version : "";
            }
        }

        [MenuItem(YukiMenu.Root + "Wardrobe Editor")]
        public static void ShowWindow() => Open(null);

        public static WardrobeWindow Open(YukiWardrobe config)
        {
            var window = GetWindow<WardrobeWindow>();
            window.titleContent = new GUIContent("Yuki Wardrobe");
            window.minSize = new Vector2(640, 420);
            if (config != null)
            {
                window.avatar = config.GetComponentInParent<VRCAvatarDescriptor>();
                window.Refresh(true);
                window.wardrobeIndex = Mathf.Max(0, window.Wardrobes.IndexOf(config));
            }
            return window;
        }

        void OnEnable()
        {
            YukiLanguage.Changed += OnChanged;
            Undo.undoRedoPerformed += OnChanged;
            Selection.selectionChanged += OnSelectionChanged;
        }

        void OnDisable()
        {
            YukiLanguage.Changed -= OnChanged;
            Undo.undoRedoPerformed -= OnChanged;
            Selection.selectionChanged -= OnSelectionChanged;
            WardrobePreview.Stop();
        }

        void OnChanged()
        {
            lastRefresh = 0;
            Repaint();
        }

        void OnSelectionChanged()
        {
            if (avatar != null || Selection.activeGameObject == null) return;
            var found = Selection.activeGameObject.GetComponentInParent<VRCAvatarDescriptor>();
            if (found != null) { avatar = found; OnChanged(); }
        }

        List<YukiWardrobe> Wardrobes =>
            avatar == null ? new List<YukiWardrobe>() : avatar.GetComponentsInChildren<YukiWardrobe>(true).ToList();

        YukiWardrobe Current
        {
            get
            {
                var all = Wardrobes;
                if (all.Count == 0) return null;
                wardrobeIndex = Mathf.Clamp(wardrobeIndex, 0, all.Count - 1);
                return all[wardrobeIndex];
            }
        }

        void Refresh(bool force = false)
        {
            if (avatar == null) { set = null; return; }
            if (!force && EditorApplication.timeSinceStartup - lastRefresh < 0.5) return;
            lastRefresh = EditorApplication.timeSinceStartup;
            set = WardrobeSet.Resolve(avatar.transform);
            conflicts = ConflictChecker.Check(set);
            budget = ParameterBudget.Measure(avatar);
        }

        // ================================================================ GUI

        void OnGUI()
        {
            using (new EditorGUILayout.VerticalScope(Padded))
            {
                YukiGUI.Header("Yuki Wardrobe", Version);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label(L["ui.avatar"], GUILayout.Width(LeftWidth - 12));
                    EditorGUI.BeginChangeCheck();
                    avatar = (VRCAvatarDescriptor)EditorGUILayout.ObjectField(avatar, typeof(VRCAvatarDescriptor), true);
                    if (EditorGUI.EndChangeCheck()) { WardrobePreview.Stop(); OnChanged(); }
                    if (WardrobePreview.Active && GUILayout.Button(L["ui.stop_preview"], GUILayout.Width(110)))
                        WardrobePreview.Stop();
                }
            }
            if (avatar == null)
            {
                var found = FindObjectsOfType<VRCAvatarDescriptor>().Where(d => d.gameObject.activeInHierarchy).ToArray();
                if (found.Length == 1) avatar = found[0];
            }
            if (avatar == null)
            {
                EditorGUILayout.HelpBox(L["ui.pick_avatar"], MessageType.Info);
                return;
            }

            Refresh();
            DrawWardrobeTabs();
            var config = Current;
            if (config == null)
            {
                EditorGUILayout.HelpBox(L["ui.no_wardrobe"], MessageType.Info);
                if (GUILayout.Button(L["ui.create_wardrobe"], GUILayout.Height(28)))
                {
                    WardrobeActions.CreateWardrobe(avatar, "Wardrobe");
                    OnChanged();
                }
                return;
            }
            var model = set?.For(config);
            using (new EditorGUILayout.VerticalScope(Padded))
                DrawBudget();

            using (new EditorGUILayout.HorizontalScope())
            {
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(LeftWidth)))
                    DrawLeft(config, model);
                var line = GUILayoutUtility.GetRect(1, 1, GUILayout.Width(1), GUILayout.ExpandHeight(true));
                EditorGUI.DrawRect(line, Divider);
                using (new EditorGUILayout.VerticalScope())
                    DrawRight(config, model);
            }
        }

        const float LeftWidth = 260;
        static Color Divider => EditorGUIUtility.isProSkin ? new Color(0.1f, 0.1f, 0.1f) : new Color(0.6f, 0.6f, 0.6f);
        static GUIStyle _padded, _content, _panelHeader;
        static GUIStyle Padded => _padded ??= new GUIStyle { padding = new RectOffset(8, 8, 4, 4) };
        static GUIStyle Content => _content ??= new GUIStyle { padding = new RectOffset(10, 10, 8, 10) };
        static GUIStyle PanelHeader => _panelHeader ??= new GUIStyle(EditorStyles.toolbar) { fixedHeight = 22 };

        void DrawWardrobeTabs()
        {
            var all = Wardrobes;
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                for (int i = 0; i < all.Count; i++)
                {
                    var label = WardrobeModel.Fallback(all[i].displayName, all[i].gameObject.name);
                    if (GUILayout.Toggle(i == wardrobeIndex, label, EditorStyles.toolbarButton, GUILayout.MinWidth(80)) && i != wardrobeIndex)
                    {
                        wardrobeIndex = i;
                        selected = SettingsIndex;
                        WardrobePreview.Stop();
                    }
                }
                if (GUILayout.Button(new GUIContent("+", L["ui.add_wardrobe.tip"]), EditorStyles.toolbarButton, GUILayout.Width(28)))
                {
                    var name = all.Count == 0 ? "Wardrobe" : "Wardrobe " + (all.Count + 1);
                    WardrobeActions.CreateWardrobe(avatar, name);
                    wardrobeIndex = all.Count;
                    selected = SettingsIndex;
                    OnChanged();
                }
                GUILayout.FlexibleSpace();
            }
        }

        void DrawBudget()
        {
            var total = budget.Sum(u => u.Bits);
            GUILayout.Space(2);
            var rect = GUILayoutUtility.GetRect(0, 16, GUILayout.ExpandWidth(true));
            EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(0.16f, 0.16f, 0.16f) : new Color(0.78f, 0.78f, 0.78f));
            float x = rect.x;
            int index = 0;
            foreach (var u in budget)
            {
                var w = rect.width * u.Bits / (float)ParameterBudget.Limit;
                var r = new Rect(x, rect.y, Mathf.Min(w, rect.xMax - x), rect.height);
                EditorGUI.DrawRect(r, BudgetColor(u, index++));
                GUI.Label(r, new GUIContent("", $"{u.Source}: {u.Bits} bit"));
                x += w;
                if (x >= rect.xMax) break;
            }
            var status = total > ParameterBudget.Limit ? YukiStatus.Problem : total > ParameterBudget.Limit * 0.9f ? YukiStatus.Approximate : YukiStatus.None;
            var style = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = status == YukiStatus.None ? style.normal.textColor : YukiGUI.StatusColor(status);
            GUI.Label(rect, L.Tr("ui.budget", total, ParameterBudget.Limit), style);
        }

        static Color BudgetColor(ParameterBudget.Usage u, int index)
        {
            if (u.IsWardrobe) return new Color(0.36f, 0.62f, 0.95f, 0.9f);
            var palette = new[] { new Color(0.55f, 0.55f, 0.6f), new Color(0.62f, 0.52f, 0.72f), new Color(0.5f, 0.66f, 0.6f), new Color(0.72f, 0.6f, 0.45f) };
            return palette[index % palette.Length];
        }

        // ------------------------------------------------------------- left

        void DrawLeft(YukiWardrobe config, WardrobeModel model)
        {
            using (new EditorGUILayout.HorizontalScope(PanelHeader))
                GUILayout.Label(model != null ? model.MenuName : config.gameObject.name, EditorStyles.miniBoldLabel);

            // Vertical scrolling only; rows always fit the panel width.
            leftScroll = GUILayout.BeginScrollView(leftScroll, false, false, GUIStyle.none, GUI.skin.verticalScrollbar);
            using (new EditorGUILayout.VerticalScope(new GUIStyle { padding = new RectOffset(6, 6, 6, 6) }, GUILayout.Width(LeftWidth - 14)))
            {
                if (NavButton(L["ui.wardrobe_settings"], selected == SettingsIndex, EditorGUIUtility.IconContent("_Popup").image))
                    Select(SettingsIndex);
                if (NavButton(L.Tr("ui.looks_n", config.looks.Count), selected == LooksIndex, EditorGUIUtility.IconContent("Favorite Icon").image))
                    Select(LooksIndex);
                GUILayout.Space(6);
                GUILayout.Label(L["ui.outfits_header"], EditorStyles.miniLabel);

                EnsureList(config, model);
                list.DoLayoutList();

                GUILayout.Space(8);
                DrawDropArea(config);
            }
            EditorGUILayout.EndScrollView();
        }

        void Select(int index)
        {
            selected = index;
            page = Page.Item;
            GUI.FocusControl(null);
        }

        static bool NavButton(string label, bool active, Texture icon)
        {
            var style = new GUIStyle(EditorStyles.label) { fontStyle = active ? FontStyle.Bold : FontStyle.Normal, padding = new RectOffset(6, 4, 4, 4) };
            var rect = GUILayoutUtility.GetRect(new GUIContent(label), style, GUILayout.Height(24), GUILayout.ExpandWidth(true));
            if (active) EditorGUI.DrawRect(rect, EditorGUIUtility.isProSkin ? new Color(0.24f, 0.37f, 0.59f, 0.6f) : new Color(0.6f, 0.75f, 1f, 0.6f));
            GUI.Label(rect, new GUIContent(" " + label, icon), style);
            return GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        void EnsureList(YukiWardrobe config, WardrobeModel model)
        {
            if (list != null && listOwner == config) { list.list = config.entries; return; }
            listOwner = config;
            list = new ReorderableList(config.entries, typeof(WardrobeEntry), true, false, false, false)
            {
                elementHeight = 40,
                footerHeight = 0,
                headerHeight = 0,
                drawElementCallback = (rect, i, active, focused) => DrawEntryRow(rect, config, i),
                onSelectCallback = l =>
                {
                    Undo.RegisterCompleteObjectUndo(config, "Reorder wardrobe");
                    Select(l.index);
                },
                onReorderCallbackWithDetails = (l, from, to) =>
                {
                    UndoEdit.End(config);
                    Select(to);
                },
                onRemoveCallback = l =>
                {
                    if (l.index < 0 || l.index >= config.entries.Count) return;
                    UndoEdit.Begin(config, "Remove outfit");
                    var removed = config.entries[l.index];
                    config.entries.RemoveAt(l.index);
                    if (removed != null && config.defaultEntry == removed.id) config.defaultEntry = "";
                    UndoEdit.End(config);
                    Select(SettingsIndex);
                    OnChanged();
                },
            };
        }

        void DrawEntryRow(Rect rect, YukiWardrobe config, int index)
        {
            if (index >= config.entries.Count || config.entries[index] == null) return;
            var entry = config.entries[index];
            var resolved = set?.For(config)?.For(entry);
            bool isNone = entry.kind == EntryKind.None;

            if (selected == index)
                EditorGUI.DrawRect(new Rect(rect.x - 18, rect.y, rect.width + 22, rect.height), EditorGUIUtility.isProSkin ? new Color(0.24f, 0.37f, 0.59f, 0.35f) : new Color(0.6f, 0.75f, 1f, 0.35f));

            var iconRect = new Rect(rect.x, rect.y + 4, 32, 32);
            var icon = entry.icon != null ? (Texture)entry.icon : EditorGUIUtility.IconContent(isNone ? "d_winbtn_win_close" : "Prefab Icon").image;
            GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);

            string name = isNone ? WardrobeModel.Fallback(entry.displayName, MenuText.None)
                : entry.root == null ? L["ui.missing_object"] : WardrobeModel.Fallback(entry.displayName, entry.root.name);
            GUI.Label(new Rect(iconRect.xMax + 6, rect.y + 3, rect.width - 80, 18), name, EditorStyles.boldLabel);

            var badges = new List<string>();
            if (config.DefaultEntry == entry) badges.Add(L["ui.badge.default"]);
            if (!string.IsNullOrWhiteSpace(entry.category)) badges.Add(entry.category.Trim());
            if (entry.pieces.Count > 0) badges.Add(L.Tr("ui.badge.pieces", entry.pieces.Count));
            if (resolved != null && resolved.Menus.Count > 0) badges.Add(L.Tr("ui.badge.menus", resolved.Menus.Count));
            if (entry.colors.Count > 1) badges.Add(L.Tr("ui.badge.variants", entry.colors.Count));
            if (entry.platform != OutfitPlatform.All) badges.Add(L["ui.platform." + entry.platform]);
            GUI.Label(new Rect(iconRect.xMax + 6, rect.y + 21, rect.width - 80, 16), string.Join(" · ", badges), EditorStyles.miniLabel);

            var showing = WardrobePreview.IsShowing(config, entry);
            var tryRect = new Rect(rect.xMax - 34, rect.y + 9, 32, 22);
            if ((isNone || entry.root != null) && GUI.Button(tryRect, new GUIContent(showing ? "■" : "▶", L["ui.try_on.tip"]), EditorStyles.miniButton))
            {
                if (showing) WardrobePreview.Stop();
                else WardrobePreview.Show(avatar.transform, config, entry);
            }
        }

        void DrawDropArea(YukiWardrobe config)
        {
            var rect = GUILayoutUtility.GetRect(0, 48, GUILayout.ExpandWidth(true));
            GUI.Box(rect, L["ui.drop_here"], new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, wordWrap = true });
            var e = Event.current;
            if ((e.type == EventType.DragUpdated || e.type == EventType.DragPerform) && rect.Contains(e.mousePosition))
            {
                DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
                if (e.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    foreach (var go in DragAndDrop.objectReferences.OfType<GameObject>())
                        WardrobeActions.AddOutfit(config, avatar, go, newCategory);
                    Select(config.entries.Count - 1);
                    OnChanged();
                }
                e.Use();
            }
            GUILayout.Space(4);
            var labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 60;
            newCategory = EditorGUILayout.TextField(new GUIContent(L["ui.category"], L["ui.category.tip"]), newCategory);
            EditorGUIUtility.labelWidth = labelWidth;
            GUILayout.Space(2);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(L["ui.add_selected"]))
                {
                    foreach (var go in Selection.gameObjects)
                        WardrobeActions.AddOutfit(config, avatar, go, newCategory);
                    OnChanged();
                }
                using (new EditorGUI.DisabledScope(config.entries.Any(x => x != null && x.kind == EntryKind.None)))
                    if (GUILayout.Button(new GUIContent(L["ui.add_none"], L["ui.none.tip"])))
                    {
                        WardrobeActions.AddNone(config);
                        Select(config.entries.Count - 1);
                        OnChanged();
                    }
            }
        }

        // ------------------------------------------------------------ right

        void DrawRight(YukiWardrobe config, WardrobeModel model)
        {
            var issueCount = (model?.Warnings.Count ?? 0) + conflicts.Count;
            var pages = new[] { L["ui.page.item"], L["ui.page.menu"], issueCount > 0 ? L.Tr("ui.page.issues_n", issueCount) : L["ui.page.issues"] };
            using (new EditorGUILayout.HorizontalScope(PanelHeader))
            {
                for (int i = 0; i < pages.Length; i++)
                    if (GUILayout.Toggle((int)page == i, pages[i], EditorStyles.toolbarButton, GUILayout.MinWidth(96)) && (int)page != i)
                        page = (Page)i;
                GUILayout.FlexibleSpace();
            }

            rightScroll = EditorGUILayout.BeginScrollView(rightScroll);
            EditorGUILayout.BeginVertical(Content);
            var previousLabelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = 120;
            switch (page)
            {
                case Page.MenuPreview: DrawMenuPreview(config, model); break;
                case Page.Issues: DrawIssues(model); break;
                default:
                    if (selected == SettingsIndex) DrawSettings(config, model);
                    else if (selected == LooksIndex) DrawLooks(config, model);
                    else if (selected >= 0 && selected < config.entries.Count && config.entries[selected] != null) DrawOutfit(config, model, config.entries[selected]);
                    else DrawSettings(config, model);
                    break;
            }
            EditorGUIUtility.labelWidth = previousLabelWidth;
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
        }

        // ---------------------------------------------------- wardrobe settings

        void DrawSettings(YukiWardrobe config, WardrobeModel model)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(L["ui.wardrobe_settings"], YukiGUI.TitleStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button(L["ui.select_object"], GUILayout.Width(80)))
                    EditorGUIUtility.PingObject(Selection.activeObject = config.gameObject);
            }
            GUILayout.Space(4);
            EditorGUI.BeginChangeCheck();
            var objectName = EditorGUILayout.DelayedTextField(new GUIContent(L["ui.object_name"], L["ui.object_name.tip"]), config.gameObject.name);
            var menuName = EditorGUILayout.TextField(new GUIContent(L["ui.menu_name"], L["ui.menu_name.tip"]), config.displayName);
            var menuIcon = (Texture2D)EditorGUILayout.ObjectField(L["ui.icon"], config.icon, typeof(Texture2D), false, IconHeight);
            var parameter = EditorGUILayout.TextField(new GUIContent(L["ui.parameter"], L["ui.parameter.tip"]), config.parameterName);
            if (string.IsNullOrWhiteSpace(config.parameterName) && model != null)
                EditorGUILayout.LabelField(" ", L.Tr("ui.parameter_auto", model.ParameterName), EditorStyles.miniLabel);
            var saved = EditorGUILayout.Toggle(new GUIContent(L["ui.saved"], L["ui.saved.tip"]), config.saved);
            var menuParent = MenuParentField.Draw(config.menuParent);

            var entries = config.entries.Where(e => e != null && (e.kind == EntryKind.None || e.root != null)).ToList();
            var names = entries.Select(EntryName).ToArray();
            var defaultIndex = EditorGUILayout.Popup(new GUIContent(L["ui.default_entry"], L["ui.default_entry.tip"]), Mathf.Max(0, entries.IndexOf(config.DefaultEntry)), names);

            YukiGUI.Section(L["ui.effect"]);
            EditorGUILayout.LabelField(L["ui.effect.help"], YukiGUI.WrapMini);
            var effect = (GameObject)EditorGUILayout.ObjectField(L["ui.effect_object"], config.changeEffect, typeof(GameObject), true);
            var duration = EditorGUILayout.Slider(L["ui.effect_duration"], config.changeEffectDuration, 0.1f, 5f);

            if (EditorGUI.EndChangeCheck())
            {
                if (objectName != config.gameObject.name && !string.IsNullOrWhiteSpace(objectName))
                {
                    Undo.RecordObject(config.gameObject, "Rename wardrobe");
                    config.gameObject.name = objectName.Trim();
                }
                UndoEdit.Begin(config, "Edit wardrobe settings");
                config.displayName = menuName;
                config.icon = menuIcon;
                config.parameterName = parameter;
                config.saved = saved;
                config.menuParent = menuParent;
                if (defaultIndex >= 0 && defaultIndex < entries.Count) config.defaultEntry = entries[defaultIndex].id;
                config.changeEffect = effect;
                config.changeEffectDuration = duration;
                UndoEdit.End(config);
                OnChanged();
            }

            DrawReveals(config);

            if (model != null)
            {
                YukiGUI.Section(L["ui.summary"]);
                EditorGUILayout.LabelField(L.Tr("ui.summary_text", model.Outfits.Count(), model.AllPieces.Count(), model.Looks.Count, model.TotalBits), YukiGUI.WrapMini);
            }
        }

        // ------------------------------------------------------------ reveals

        void DrawReveals(YukiWardrobe config)
        {
            YukiGUI.Section(L["ui.reveal"]);
            EditorGUILayout.LabelField(L["ui.reveal.help"], YukiGUI.WrapMini);
            if (config.reveals == null) config.reveals = new List<WardrobeReveal>();
            WardrobeReveal removed = null;
            foreach (var reveal in config.reveals)
            {
                if (reveal == null) continue;
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUI.BeginChangeCheck();
                        var name = EditorGUILayout.TextField(L["ui.reveal.name"], reveal.displayName);
                        if (EditorGUI.EndChangeCheck())
                        {
                            UndoEdit.Begin(config, "Rename area");
                            reveal.displayName = name;
                            UndoEdit.End(config);
                            OnChanged();
                        }
                        if (GUILayout.Button(new GUIContent("×", L["ui.remove"]), GUILayout.Width(22))) removed = reveal;
                    }
                    DrawBlendshapeRows(config, reveal.blendshapes);
                    DrawObjectRows(config, reveal.objectOverrides);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        if (GUILayout.Button(L["ui.reveal.add_blendshape"], EditorStyles.miniButton, GUILayout.Width(130)))
                        {
                            UndoEdit.Begin(config, "Add area blendshape");
                            var body = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Body" || r.name == "Body_base");
                            reveal.blendshapes.Add(new BlendshapeOverride { renderer = body, value = 100 });
                            UndoEdit.End(config);
                            OnChanged();
                        }
                        if (GUILayout.Button(L["ui.reveal.add_object"], EditorStyles.miniButton, GUILayout.Width(130)))
                        {
                            UndoEdit.Begin(config, "Add area object");
                            reveal.objectOverrides.Add(new ObjectOverride { enable = true });
                            UndoEdit.End(config);
                            OnChanged();
                        }
                    }
                }
            }
            if (removed != null)
            {
                UndoEdit.Begin(config, "Remove area");
                config.reveals.Remove(removed);
                foreach (var e in config.entries.Where(e => e != null))
                {
                    e.covers?.Remove(removed.id);
                    foreach (var p in e.pieces.Where(p => p != null)) p.covers?.Remove(removed.id);
                }
                UndoEdit.End(config);
                OnChanged();
            }
            if (GUILayout.Button(L["ui.reveal.add"], GUILayout.Width(120)))
            {
                UndoEdit.Begin(config, "Add area");
                config.reveals.Add(new WardrobeReveal { displayName = L["ui.reveal.default_name"] + " " + (config.reveals.Count + 1) });
                config.EnsureIds();
                UndoEdit.End(config);
                OnChanged();
            }
        }

        void DrawBlendshapeRows(YukiWardrobe config, List<BlendshapeOverride> rows)
        {
            BlendshapeOverride remove = null;
            foreach (var over in rows)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var renderer = (SkinnedMeshRenderer)EditorGUILayout.ObjectField(over.renderer, typeof(SkinnedMeshRenderer), true, GUILayout.Width(150));
                    var shape = BlendshapePopup(renderer, over.blendshape, GUILayout.Width(170));
                    var value = EditorGUILayout.Slider(over.value, 0, 100);
                    if (EditorGUI.EndChangeCheck())
                    {
                        UndoEdit.Begin(config, "Edit area blendshape");
                        over.renderer = renderer;
                        over.blendshape = shape;
                        over.value = value;
                        UndoEdit.End(config);
                        OnChanged();
                    }
                    if (GUILayout.Button("×", GUILayout.Width(22))) remove = over;
                }
            }
            if (remove == null) return;
            UndoEdit.Begin(config, "Remove area blendshape");
            rows.Remove(remove);
            UndoEdit.End(config);
            OnChanged();
        }

        void DrawObjectRows(YukiWardrobe config, List<ObjectOverride> rows)
        {
            ObjectOverride remove = null;
            foreach (var over in rows)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var target = (GameObject)EditorGUILayout.ObjectField(over.target, typeof(GameObject), true);
                    var enable = GUILayout.Toggle(over.enable, over.enable ? L["ui.on"] : L["ui.off"], "Button", GUILayout.Width(60));
                    if (EditorGUI.EndChangeCheck())
                    {
                        UndoEdit.Begin(config, "Edit area object");
                        over.target = target;
                        over.enable = enable;
                        UndoEdit.End(config);
                        OnChanged();
                    }
                    if (GUILayout.Button("×", GUILayout.Width(22))) remove = over;
                }
            }
            if (remove == null) return;
            UndoEdit.Begin(config, "Remove area object");
            rows.Remove(remove);
            UndoEdit.End(config);
            OnChanged();
        }

        // One row per covering item, one tick box per area. A ticked piece
        // takes the area over from the whole outfit, so the outfit's box for
        // that area is greyed out.
        void DrawCovers(YukiWardrobe config, WardrobeEntry entry)
        {
            EditorGUILayout.LabelField(L["ui.covers.help"], YukiGUI.WrapMini);
            var reveals = (config.reveals ?? new List<WardrobeReveal>()).Where(r => r != null).ToList();
            if (reveals.Count == 0)
            {
                EditorGUILayout.HelpBox(L["ui.covers.none"], MessageType.Info);
                if (GUILayout.Button(L["ui.wardrobe_settings"], GUILayout.Width(140))) Select(SettingsIndex);
                return;
            }
            if (entry.covers == null) entry.covers = new List<string>();
            foreach (var p in entry.pieces.Where(p => p != null && p.covers == null)) p.covers = new List<string>();

            const float NameWidth = 170, Column = 70;
            EditorGUILayout.Space(4);
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label("", GUILayout.Width(NameWidth));
                foreach (var r in reveals)
                    GUILayout.Label(WardrobeModel.Fallback(r.displayName, "?"), EditorStyles.miniBoldLabel, GUILayout.Width(Column));
            }
            var pieces = entry.pieces.Where(p => p != null && p.target != null).ToList();
            CoverRow(config, L["ui.covers.whole"], entry.covers, reveals, NameWidth, Column,
                     r => pieces.Any(p => p.covers.Contains(r.id)), true);
            foreach (var piece in pieces)
                CoverRow(config, WardrobeModel.Fallback(piece.displayName, piece.target.name), piece.covers, reveals, NameWidth, Column, r => false, false);
        }

        void CoverRow(YukiWardrobe config, string label, List<string> covers, List<WardrobeReveal> reveals,
                      float nameWidth, float column, System.Func<WardrobeReveal, bool> overridden, bool bold)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.Label(label, bold ? EditorStyles.boldLabel : EditorStyles.label, GUILayout.Width(nameWidth));
                foreach (var r in reveals)
                {
                    bool on = covers.Contains(r.id);
                    bool now;
                    using (new EditorGUI.DisabledScope(overridden(r)))
                        now = GUILayout.Toggle(on, GUIContent.none, GUILayout.Width(column));
                    if (now == on) continue;
                    UndoEdit.Begin(config, "Edit covers");
                    if (now) covers.Add(r.id); else covers.Remove(r.id);
                    UndoEdit.End(config);
                    OnChanged();
                }
            }
        }

        string EntryName(WardrobeEntry e) =>
            e.kind == EntryKind.None ? WardrobeModel.Fallback(e.displayName, MenuText.None)
            : e.root == null ? L["ui.missing_object"] : WardrobeModel.Fallback(e.displayName, e.root.name);

        // ------------------------------------------------------------ outfit

        void DrawOutfit(YukiWardrobe config, WardrobeModel model, WardrobeEntry entry)
        {
            var resolved = model?.For(entry);
            bool isNone = entry.kind == EntryKind.None;
            using (new EditorGUILayout.HorizontalScope())
            {
                var icon = entry.icon != null ? (Texture)entry.icon : EditorGUIUtility.IconContent(isNone ? "d_winbtn_win_close" : "Prefab Icon").image;
                GUILayout.Label(icon, GUILayout.Width(48), GUILayout.Height(48));
                using (new EditorGUILayout.VerticalScope())
                {
                    GUILayout.Label(EntryName(entry), YukiGUI.TitleStyle);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        var showing = WardrobePreview.IsShowing(config, entry);
                        if (resolved != null && GUILayout.Button(showing ? L["ui.stop_preview"] : L["ui.try_on"], GUILayout.Width(110)))
                        {
                            if (showing) WardrobePreview.Stop();
                            else WardrobePreview.Show(avatar.transform, config, entry);
                        }
                        if (resolved != null && !isNone && GUILayout.Button(L["ui.make_icon"], GUILayout.Width(110)))
                        {
                            WardrobePreview.Stop();
                            var tex = WardrobeIcons.Capture(avatar.transform, model, resolved);
                            if (tex != null)
                            {
                                UndoEdit.Begin(config, "Outfit icon");
                                entry.icon = tex;
                                UndoEdit.End(config);
                            }
                        }
                        using (new EditorGUI.DisabledScope(config.DefaultEntry == entry))
                            if (GUILayout.Button(config.DefaultEntry == entry ? L["ui.badge.default"] : L["ui.set_default"], GUILayout.Width(110)))
                            {
                                UndoEdit.Begin(config, "Set default outfit");
                                config.defaultEntry = entry.id;
                                UndoEdit.End(config);
                                OnChanged();
                            }
                        if (entry.root != null && GUILayout.Button(L["ui.select_object"], GUILayout.Width(80)))
                            EditorGUIUtility.PingObject(Selection.activeObject = entry.root);
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button(new GUIContent(L["ui.remove"], L["ui.remove.tip"]), GUILayout.Width(70)))
                        {
                            UndoEdit.Begin(config, "Remove outfit");
                            config.entries.Remove(entry);
                            if (config.defaultEntry == entry.id) config.defaultEntry = "";
                            UndoEdit.End(config);
                            WardrobePreview.Stop();
                            Select(SettingsIndex);
                            OnChanged();
                            GUIUtility.ExitGUI();
                        }
                    }
                }
            }

            // Pieces and shipped menus both come from the outfit's root object,
            // which None does not have; everything else applies to it as it does
            // to any other entry.
            var tabs = System.Enum.GetValues(typeof(OutfitTab)).Cast<OutfitTab>()
                .Where(t => !isNone || (t != OutfitTab.Pieces && t != OutfitTab.Menus && t != OutfitTab.Covers))
                .ToList();
            int current = tabs.IndexOf(tab);
            if (current < 0) current = 0;
            var labels = tabs.Select(t => new GUIContent(TabLabel(t, entry, resolved))).ToArray();
            tab = tabs[GUILayout.Toolbar(current, labels)];
            EditorGUILayout.Space(4);

            switch (tab)
            {
                case OutfitTab.General: DrawGeneral(config, entry); break;
                case OutfitTab.Pieces: Pieces.Draw(config, entry); break;
                case OutfitTab.Covers: DrawCovers(config, entry); break;
                case OutfitTab.Body: DrawBody(config, entry, model); break;
                case OutfitTab.Objects: DrawObjects(config, entry); break;
                case OutfitTab.Menus: DrawMenus(config, entry, resolved); break;
                case OutfitTab.Variants: DrawColors(config, entry); break;
            }
        }

        string TabLabel(OutfitTab t, WardrobeEntry g, ResolvedOutfit r)
        {
            var label = L["ui.tab." + t];
            int n = 0;
            switch (t)
            {
                case OutfitTab.Pieces: n = g.pieces.Count; break;
                case OutfitTab.Covers: n = (g.covers?.Count ?? 0) + g.pieces.Sum(p => p?.covers?.Count ?? 0); break;
                case OutfitTab.Body: n = g.blendshapes.Count; break;
                case OutfitTab.Objects: n = g.objectOverrides.Count; break;
                case OutfitTab.Menus: n = r?.Menus.Count ?? 0; break;
                case OutfitTab.Variants: n = g.colors.Count; break;
            }
            return n > 0 ? $"{label} ({n})" : label;
        }

        void DrawGeneral(YukiWardrobe config, WardrobeEntry entry)
        {
            bool isNone = entry.kind == EntryKind.None;
            EditorGUI.BeginChangeCheck();
            var root = entry.root;
            if (!isNone) root = (GameObject)EditorGUILayout.ObjectField(new GUIContent(L["ui.outfit_root"], L["ui.outfit_root.tip"]), entry.root, typeof(GameObject), true);
            var display = EditorGUILayout.TextField(new GUIContent(L["ui.display_name"], L["ui.display_name.tip"]), entry.displayName);
            var icon = (Texture2D)EditorGUILayout.ObjectField(L["ui.icon"], entry.icon, typeof(Texture2D), false, IconHeight);
            var category = EditorGUILayout.TextField(new GUIContent(L["ui.category"], L["ui.category.tip"]), entry.category);
            var platform = entry.platform;
            if (!isNone)
            {
                var platformNames = System.Enum.GetNames(typeof(OutfitPlatform)).Select(n => L["ui.platform." + n]).ToArray();
                platform = (OutfitPlatform)EditorGUILayout.Popup(new GUIContent(L["ui.platform"], L["ui.platform.tip"]), (int)entry.platform, platformNames);
            }
            if (EditorGUI.EndChangeCheck())
            {
                UndoEdit.Begin(config, "Edit outfit");
                if (root != entry.root)
                {
                    entry.root = root;
                    entry.pieces.RemoveAll(p => p == null || p.target == null || root == null || p.target.transform.parent != root.transform);
                }
                entry.displayName = display;
                entry.icon = icon;
                entry.category = category;
                entry.platform = platform;
                UndoEdit.End(config);
                OnChanged();
            }
            EditorGUILayout.LabelField(" ", L.Tr("ui.entry_value", entry.value), EditorStyles.miniLabel);
            if (config.DefaultEntry == entry)
                EditorGUILayout.HelpBox(L["ui.default_outfit.help"], MessageType.None);
        }

        void DrawBody(YukiWardrobe config, WardrobeEntry entry, WardrobeModel model)
        {
            EditorGUILayout.LabelField(L["ui.body.help"], YukiGUI.WrapMini);
            BlendshapeOverride remove = null;
            foreach (var over in entry.blendshapes)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var renderer = (SkinnedMeshRenderer)EditorGUILayout.ObjectField(over.renderer, typeof(SkinnedMeshRenderer), true, GUILayout.Width(150));
                    var shape = BlendshapePopup(renderer, over.blendshape, GUILayout.Width(170));
                    var value = EditorGUILayout.Slider(over.value, 0, 100);
                    if (EditorGUI.EndChangeCheck())
                    {
                        UndoEdit.Begin(config, "Edit blendshape override");
                        over.renderer = renderer;
                        over.blendshape = shape;
                        over.value = value;
                        UndoEdit.End(config);
                        OnChanged();
                    }
                    if (GUILayout.Button("×", GUILayout.Width(22))) remove = over;
                }
            }
            if (remove != null)
            {
                UndoEdit.Begin(config, "Remove blendshape override");
                entry.blendshapes.Remove(remove);
                UndoEdit.End(config);
                OnChanged();
            }
            if (GUILayout.Button(L["ui.add"], GUILayout.Width(80)))
            {
                UndoEdit.Begin(config, "Add blendshape override");
                var body = avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Body" || r.name == "Body_base");
                entry.blendshapes.Add(new BlendshapeOverride { renderer = body, value = 100 });
                UndoEdit.End(config);
            }

            if (model == null) return;
            var candidates = WardrobeActions.ShrinkCandidates(avatar.transform, model)
                .Where(c => !entry.blendshapes.Any(b => b.renderer == c.renderer && b.blendshape == c.shape)).ToList();
            if (candidates.Count == 0) return;
            YukiGUI.Section(L["ui.suggestions"]);
            EditorGUILayout.LabelField(L["ui.suggestions.help"], YukiGUI.WrapMini);
            foreach (var (renderer, shape) in candidates.Take(40))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Label($"{renderer.name} / {shape}", EditorStyles.miniLabel);
                    if (GUILayout.Button(L["ui.add"], EditorStyles.miniButton, GUILayout.Width(60)))
                    {
                        UndoEdit.Begin(config, "Add blendshape override");
                        entry.blendshapes.Add(new BlendshapeOverride { renderer = renderer, blendshape = shape, value = 100 });
                        UndoEdit.End(config);
                        OnChanged();
                    }
                }
            }
        }

        void DrawObjects(YukiWardrobe config, WardrobeEntry entry)
        {
            EditorGUILayout.LabelField(L["ui.objects.help"], YukiGUI.WrapMini);
            ObjectOverride remove = null;
            foreach (var over in entry.objectOverrides)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var target = (GameObject)EditorGUILayout.ObjectField(over.target, typeof(GameObject), true);
                    var enable = GUILayout.Toggle(over.enable, over.enable ? L["ui.on"] : L["ui.off"], "Button", GUILayout.Width(60));
                    if (EditorGUI.EndChangeCheck())
                    {
                        UndoEdit.Begin(config, "Edit object override");
                        over.target = target;
                        over.enable = enable;
                        UndoEdit.End(config);
                        OnChanged();
                    }
                    if (GUILayout.Button("×", GUILayout.Width(22))) remove = over;
                }
            }
            if (remove != null)
            {
                UndoEdit.Begin(config, "Remove object override");
                entry.objectOverrides.Remove(remove);
                UndoEdit.End(config);
                OnChanged();
            }
            if (GUILayout.Button(L["ui.add"], GUILayout.Width(80)))
            {
                UndoEdit.Begin(config, "Add object override");
                entry.objectOverrides.Add(new ObjectOverride());
                UndoEdit.End(config);
            }
        }

        void DrawMenus(YukiWardrobe config, WardrobeEntry entry, ResolvedOutfit resolved)
        {
            EditorGUILayout.LabelField(L["ui.menus.help"], YukiGUI.WrapMini);
            EditorGUI.BeginChangeCheck();
            var modeNames = System.Enum.GetNames(typeof(OutfitMenuMode)).Select(n => L["ui.menu_mode." + n]).ToArray();
            var mode = (OutfitMenuMode)EditorGUILayout.Popup(L["ui.menu_mode"], (int)entry.menuMode, modeNames);
            if (EditorGUI.EndChangeCheck())
            {
                UndoEdit.Begin(config, "Outfit menu mode");
                entry.menuMode = mode;
                UndoEdit.End(config);
                OnChanged();
            }

            if (resolved == null || resolved.Menus.Count == 0)
            {
                EditorGUILayout.HelpBox(L["ui.menus.none"], MessageType.None);
                return;
            }
            foreach (var menu in resolved.Menus)
            {
                EditorGUILayout.Space(4);
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.Label(menu.Source == OutfitMenuSource.VRCFury ? "VRCFury" : "Modular Avatar", EditorStyles.miniBoldLabel, GUILayout.Width(100));
                        if (GUILayout.Button(L["ui.select_object"], EditorStyles.miniButton, GUILayout.Width(90)))
                            EditorGUIUtility.PingObject(Selection.activeObject = menu.Component.gameObject);
                    }
                    if (!menu.CanAbsorb) EditorGUILayout.LabelField(L["ui.menus.vrcfury"], YukiGUI.WrapMini);
                    DrawNode(menu.Root, 0, "m" + menu.Component.GetInstanceID());
                }
            }

            var convertible = WardrobeActions.ConvertibleToggles(entry);
            if (convertible.Count > 0)
            {
                YukiGUI.Section(L["ui.convert"]);
                EditorGUILayout.LabelField(L.Tr("ui.convert.help", string.Join(", ", convertible.Select(c => c.target.name))), YukiGUI.WrapMini);
                if (GUILayout.Button(L["ui.convert.button"], GUILayout.Width(220)) &&
                    EditorUtility.DisplayDialog("Yuki Wardrobe", L["ui.convert.confirm"], L["ui.ok"], L["ui.cancel"]))
                {
                    WardrobeActions.ConvertToPieces(config, entry, convertible);
                    OnChanged();
                }
            }
        }

        static GUIStyle _nodeStyle;
        static GUIStyle NodeStyle => _nodeStyle ??= new GUIStyle(EditorStyles.label) { richText = true };

        void DrawNode(MenuNode node, int depth, string key)
        {
            var type = node.Type.ToString();
            var detail = $"{type}{(string.IsNullOrEmpty(node.Parameter) ? "" : "  " + node.Parameter)}{(node.IsDefault == true ? "  " + L["ui.default_on"] : "")}";
            var text = $"{node.Label}  <color=#8a8a8a>{detail}</color>";
            var rect = GUILayoutUtility.GetRect(new GUIContent(text), NodeStyle, GUILayout.ExpandWidth(true));
            rect.xMin += depth * 16;
            var arrow = new Rect(rect.x, rect.y, 14, rect.height);
            var label = new Rect(rect.x + 16, rect.y, rect.width - 16, rect.height);
            bool open = !folded.Contains(key);
            if (node.Children.Count > 0)
            {
                var now = EditorGUI.Foldout(arrow, open, GUIContent.none, true);
                if (now != open) { if (now) folded.Remove(key); else folded.Add(key); open = now; }
            }
            GUI.Label(label, text, NodeStyle);
            if (node.Toggles.Count > 0)
            {
                var t = GUILayoutUtility.GetRect(GUIContent.none, EditorStyles.miniLabel, GUILayout.ExpandWidth(true));
                t.xMin += depth * 16 + 30;
                GUI.Label(t, string.Join(", ", node.Toggles.Select(x => (x.active ? "+" : "−") + x.target.name)), EditorStyles.miniLabel);
            }
            if (!open) return;
            for (int i = 0; i < node.Children.Count; i++)
                DrawNode(node.Children[i], depth + 1, key + "/" + i);
        }

        // Colors: a table with one row per color and one column per slot.
        void DrawColors(YukiWardrobe config, WardrobeEntry entry)
        {
            EditorGUILayout.LabelField(L["ui.variants.help"], YukiGUI.WrapMini);

            YukiGUI.Section(L["ui.color_slots"]);
            ColorSlot removeSlot = null;
            foreach (var slot in entry.colorSlots)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUI.BeginChangeCheck();
                    var renderer = (Renderer)EditorGUILayout.ObjectField(slot.renderer, typeof(Renderer), true, GUILayout.Width(180));
                    var count = renderer != null ? renderer.sharedMaterials.Length : 0;
                    var slotIndex = EditorGUILayout.Popup(Mathf.Clamp(slot.slot, 0, Mathf.Max(0, count - 1)),
                        Enumerable.Range(0, Mathf.Max(1, count)).Select(i => renderer != null && i < count && renderer.sharedMaterials[i] != null ? $"{i}: {renderer.sharedMaterials[i].name}" : i.ToString()).ToArray());
                    if (EditorGUI.EndChangeCheck())
                    {
                        UndoEdit.Begin(config, "Edit color slot");
                        slot.renderer = renderer;
                        slot.slot = slotIndex;
                        UndoEdit.End(config);
                    }
                    if (GUILayout.Button("×", GUILayout.Width(22))) removeSlot = slot;
                }
            }
            if (removeSlot != null)
            {
                UndoEdit.Begin(config, "Remove color slot");
                var index = entry.colorSlots.IndexOf(removeSlot);
                entry.colorSlots.RemoveAt(index);
                foreach (var c in entry.colors) if (index < c.materials.Count) c.materials.RemoveAt(index);
                UndoEdit.End(config);
                OnChanged();
            }
            if (GUILayout.Button(L["ui.add_material"], GUILayout.Width(140)))
            {
                UndoEdit.Begin(config, "Add color slot");
                var renderer = entry.root != null
                    ? entry.root.GetComponentInChildren<Renderer>(true)
                    : avatar.GetComponentsInChildren<SkinnedMeshRenderer>(true).FirstOrDefault(r => r.name == "Body" || r.name == "Body_base");
                entry.colorSlots.Add(new ColorSlot { renderer = renderer });
                foreach (var c in entry.colors) c.materials.Add(renderer != null && renderer.sharedMaterials.Length > 0 ? renderer.sharedMaterials[0] : null);
                UndoEdit.End(config);
                OnChanged();
            }

            YukiGUI.Section(L["ui.colors"]);
            OutfitColor removeColor = null;
            for (int v = 0; v < entry.colors.Count; v++)
            {
                var color = entry.colors[v];
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUI.BeginChangeCheck();
                        var name = EditorGUILayout.TextField(color.displayName);
                        var icon = (Texture2D)EditorGUILayout.ObjectField(color.icon, typeof(Texture2D), false, GUILayout.Width(110), IconHeight);
                        if (EditorGUI.EndChangeCheck())
                        {
                            UndoEdit.Begin(config, "Edit color");
                            color.displayName = name;
                            color.icon = icon;
                            UndoEdit.End(config);
                        }
                        if (v == 0) GUILayout.Label(L["ui.badge.default"], EditorStyles.miniBoldLabel, GUILayout.Width(50));
                        if ((entry.root != null || entry.kind == EntryKind.None) && GUILayout.Button(L["ui.try_on"], EditorStyles.miniButton, GUILayout.Width(70)))
                            WardrobePreview.Show(avatar.transform, config, entry, v);
                        if (GUILayout.Button("×", GUILayout.Width(22))) removeColor = color;
                    }
                    for (int i = 0; i < entry.colorSlots.Count; i++)
                    {
                        var slot = entry.colorSlots[i];
                        while (color.materials.Count <= i) color.materials.Add(null);
                        EditorGUI.BeginChangeCheck();
                        var label = slot.renderer != null ? $"{slot.renderer.name} [{slot.slot}]" : "—";
                        var material = (Material)EditorGUILayout.ObjectField(label, color.materials[i], typeof(Material), false);
                        if (EditorGUI.EndChangeCheck())
                        {
                            UndoEdit.Begin(config, "Edit color material");
                            color.materials[i] = material;
                            UndoEdit.End(config);
                        }
                    }
                }
            }
            if (removeColor != null)
            {
                UndoEdit.Begin(config, "Remove color");
                entry.colors.Remove(removeColor);
                UndoEdit.End(config);
                OnChanged();
            }
            if (GUILayout.Button(L["ui.add_variant"], GUILayout.Width(140)))
            {
                UndoEdit.Begin(config, "Add color");
                // A new color starts from the scene materials.
                var color = new OutfitColor { displayName = entry.colors.Count == 0 ? L["ui.variant_original"] : "" };
                foreach (var slot in entry.colorSlots)
                    color.materials.Add(slot.renderer != null && slot.slot < slot.renderer.sharedMaterials.Length ? slot.renderer.sharedMaterials[slot.slot] : null);
                entry.colors.Add(color);
                UndoEdit.End(config);
                OnChanged();
            }
        }

        // ------------------------------------------------------------- looks

        void DrawLooks(YukiWardrobe config, WardrobeModel model)
        {
            YukiGUI.Section(L["ui.looks"]);
            EditorGUILayout.LabelField(L["ui.looks.help"], YukiGUI.WrapMini);
            var outfits = config.entries.Where(e => e != null && e.kind == EntryKind.Outfit && e.root != null).ToList();
            var outfitNames = outfits.Select(EntryName).ToArray();

            WardrobeLook remove = null;
            foreach (var look in config.looks)
            {
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    var current = outfits.FirstOrDefault(o => o.id == look.entryId);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        EditorGUI.BeginChangeCheck();
                        var name = EditorGUILayout.TextField(look.displayName);
                        var icon = (Texture2D)EditorGUILayout.ObjectField(look.icon, typeof(Texture2D), false, GUILayout.Width(110), IconHeight);
                        var index = EditorGUILayout.Popup(Mathf.Max(0, outfits.IndexOf(current)), outfitNames, GUILayout.Width(140));
                        if (EditorGUI.EndChangeCheck())
                        {
                            UndoEdit.Begin(config, "Edit look");
                            look.displayName = name;
                            look.icon = icon;
                            if (index >= 0 && index < outfits.Count && look.entryId != outfits[index].id)
                            {
                                look.entryId = outfits[index].id;
                                look.pieces.Clear();
                            }
                            UndoEdit.End(config);
                            OnChanged();
                        }
                        if (GUILayout.Button("×", GUILayout.Width(22))) remove = look;
                    }
                    current = outfits.FirstOrDefault(o => o.id == look.entryId);
                    if (current == null) continue;
                    foreach (var piece in current.pieces.Where(p => p != null && p.target != null))
                    {
                        var state = look.pieces.FirstOrDefault(p => p.pieceId == piece.id);
                        bool on = state != null ? state.on : piece.target.activeSelf;
                        bool now = EditorGUILayout.ToggleLeft(WardrobeModel.Fallback(piece.displayName, piece.target.name), on);
                        if (now != on)
                        {
                            UndoEdit.Begin(config, "Edit look");
                            if (state == null) look.pieces.Add(state = new LookPiece { pieceId = piece.id });
                            state.on = now;
                            UndoEdit.End(config);
                        }
                    }
                }
            }
            if (remove != null)
            {
                UndoEdit.Begin(config, "Remove look");
                config.looks.Remove(remove);
                UndoEdit.End(config);
                OnChanged();
            }
            using (new EditorGUI.DisabledScope(outfits.Count == 0))
                if (GUILayout.Button(L["ui.add_look"], GUILayout.Width(120)))
                {
                    UndoEdit.Begin(config, "Add look");
                    config.looks.Add(new WardrobeLook { entryId = outfits.First().id, displayName = L.Tr("ui.look_n", config.looks.Count + 1) });
                    UndoEdit.End(config);
                    OnChanged();
                }
        }

        // ----------------------------------------------------- menu preview

        void DrawMenuPreview(YukiWardrobe config, WardrobeModel model)
        {
            EditorGUILayout.LabelField(L["ui.menu_preview.help"], YukiGUI.WrapMini);
            if (set == null) return;
            foreach (var m in set.Models)
            {
                EditorGUILayout.Space(4);
                var root = BuildPreviewTree(m);
                DrawNode(root, 0, "p" + m.Config.GetInstanceID());
            }
        }

        static MenuNode BuildPreviewTree(WardrobeModel model)
        {
            var root = new MenuNode { Label = "▣ " + model.MenuName, Type = VRCExpressionsMenu.Control.ControlType.SubMenu };
            var folders = new Dictionary<string, MenuNode>();
            foreach (var entry in model.Entries)
            {
                var parent = root;
                if (!string.IsNullOrEmpty(entry.Category) && !folders.TryGetValue(entry.Category, out parent))
                {
                    parent = folders[entry.Category] = new MenuNode { Label = entry.Category, Type = VRCExpressionsMenu.Control.ControlType.SubMenu };
                    root.Children.Add(parent);
                }
                parent.Children.Add(OutfitNode(entry, model));
            }
            if (model.Looks.Count > 0)
            {
                var looks = new MenuNode { Label = MenuText.Looks, Type = VRCExpressionsMenu.Control.ControlType.SubMenu };
                foreach (var look in model.Looks)
                    looks.Children.Add(new MenuNode { Label = look.DisplayName, Type = VRCExpressionsMenu.Control.ControlType.Button, Parameter = $"{model.LookParameter} = {look.Value}" });
                root.Children.Add(looks);
            }
            return root;
        }

        static MenuNode OutfitNode(ResolvedOutfit outfit, WardrobeModel model)
        {
            var label = outfit.IsDefault ? outfit.DisplayName + " ★" : outfit.DisplayName;
            if (!outfit.HasSubmenu) return Toggle(label, model.ParameterName, outfit.Value);
            var node = new MenuNode { Label = label, Type = VRCExpressionsMenu.Control.ControlType.SubMenu };
            node.Children.Add(Toggle(MenuText.Wear, model.ParameterName, outfit.Value));
            foreach (var e in outfit.Pieces)
                node.Children.Add(new MenuNode { Label = e.DisplayName, Type = VRCExpressionsMenu.Control.ControlType.Toggle, Parameter = e.ParameterName, IsDefault = e.DefaultOn });
            if (outfit.ColorParameter != null)
            {
                var colors = new MenuNode { Label = MenuText.Colors, Type = VRCExpressionsMenu.Control.ControlType.SubMenu };
                foreach (var v in outfit.Colors) colors.Children.Add(Toggle(v.DisplayName, outfit.ColorParameter, v.Index));
                node.Children.Add(colors);
            }
            if (outfit.MenuMode == OutfitMenuMode.Absorb)
                foreach (var m in outfit.Menus.Where(m => m.CanAbsorb))
                    node.Children.Add(m.Root);
            return node;
        }

        static MenuNode Toggle(string label, string parameter, int value) =>
            new MenuNode { Label = label, Type = VRCExpressionsMenu.Control.ControlType.Toggle, Parameter = $"{parameter} = {value}" };

        // ------------------------------------------------------------ issues

        void DrawIssues(WardrobeModel model)
        {
            var any = false;
            if (set != null)
                foreach (var m in set.Models)
                    foreach (var w in m.Warnings)
                    {
                        any = true;
                        IssueRow(MessageType.Warning, w.Message, w.Context);
                    }
            foreach (var c in conflicts)
            {
                any = true;
                IssueRow(MessageType.Info, c.Message, c.Objects.FirstOrDefault());
            }
            if (!any) EditorGUILayout.HelpBox(L["ui.no_issues"], MessageType.None);
        }

        static void IssueRow(MessageType type, string message, Object context)
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.HelpBox(message, type);
                if (context != null && GUILayout.Button(L["ui.select_object"], GUILayout.Width(80), GUILayout.Height(38)))
                    EditorGUIUtility.PingObject(Selection.activeObject = context);
            }
        }

        // ----------------------------------------------------------- helpers

        static string BlendshapePopup(SkinnedMeshRenderer renderer, string current, params GUILayoutOption[] options)
        {
            var mesh = renderer == null ? null : renderer.sharedMesh;
            if (mesh == null || mesh.blendShapeCount == 0)
            {
                GUILayout.Label(L["ui.no_blendshapes"], EditorStyles.miniLabel, options);
                return current;
            }
            var names = new List<string>(mesh.blendShapeCount);
            for (int i = 0; i < mesh.blendShapeCount; i++) names.Add(mesh.GetBlendShapeName(i));
            int index = names.IndexOf(current);
            bool placeholder = index < 0;
            if (placeholder)
            {
                names.Insert(0, string.IsNullOrEmpty(current) ? L["ui.select"] : current + " (" + L["ui.missing"] + ")");
                index = 0;
            }
            int chosen = EditorGUILayout.Popup(index, names.ToArray(), options);
            if (placeholder && chosen == 0) return current;
            return names[chosen];
        }
    }
}
