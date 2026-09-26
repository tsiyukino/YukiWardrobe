using System;
using System.Linq;
using TsiYuki.Core.Editor;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace TsiYuki.Wardrobe.Editor
{
    // An outfit's pieces tab: the pieces in menu order, reorderable by
    // dragging, then the outfit's other direct children, which can be added.
    internal sealed class PiecesTab
    {
        static YukiLocalizer L => WardrobeText.L;

        const float NameColumn = 150;
        const float IconColumn = 110;
        const float DefaultColumn = 44;
        const float RemoveColumn = 22;
        const float Gap = 4;

        readonly Action changed;
        ReorderableList list;
        WardrobeEntry listEntry;

        public PiecesTab(Action changed) => this.changed = changed;

        public void Draw(YukiWardrobe config, WardrobeEntry entry)
        {
            if (entry.root == null) return;
            EditorGUILayout.LabelField(L["ui.pieces.help"], YukiGUI.WrapMini);
            EditorGUILayout.Space(4);
            EnsureList(config, entry);
            list.DoLayoutList();
            DrawOtherChildren(config, entry);
        }

        void EnsureList(YukiWardrobe config, WardrobeEntry entry)
        {
            if (list != null && listEntry == entry) { list.list = entry.pieces; return; }
            listEntry = entry;
            list = new ReorderableList(entry.pieces, typeof(WardrobePiece), true, true, false, false)
            {
                footerHeight = 0,
                elementHeight = EditorGUIUtility.singleLineHeight + 4,
                drawHeaderCallback = DrawHeader,
                drawElementCallback = (rect, i, active, focused) => DrawRow(rect, config, entry, i),
                drawNoneElementCallback = rect => EditorGUI.LabelField(rect, L["ui.pieces.none"], EditorStyles.miniLabel),
                // The list is already reordered when its callbacks run, so the
                // undo snapshot is taken on mouse down, before any drag.
                onSelectCallback = l => Undo.RegisterCompleteObjectUndo(config, "Reorder pieces"),
                onReorderCallback = l =>
                {
                    UndoEdit.End(config);
                    changed();
                },
            };
        }

        static void DrawHeader(Rect rect)
        {
            // Rows start after the drag handle; the header does not, so it is moved to line up with them.
            rect.xMin += 14;
            var (name, label, icon, state, _) = Columns(rect);
            EditorGUI.LabelField(name, L["ui.col.object"], EditorStyles.miniBoldLabel);
            EditorGUI.LabelField(label, L["ui.col.name"], EditorStyles.miniBoldLabel);
            EditorGUI.LabelField(icon, L["ui.col.icon"], EditorStyles.miniBoldLabel);
            EditorGUI.LabelField(state, L["ui.col.default"], EditorStyles.miniBoldLabel);
        }

        void DrawRow(Rect rect, YukiWardrobe config, WardrobeEntry entry, int index)
        {
            if (index >= entry.pieces.Count || entry.pieces[index] == null) return;
            var piece = entry.pieces[index];
            rect.y += 2;
            rect.height = EditorGUIUtility.singleLineHeight;
            var (name, label, icon, state, remove) = Columns(rect);

            EditorGUI.LabelField(name, piece.target != null ? piece.target.name : L["ui.pieces.missing"]);
            EditorGUI.BeginChangeCheck();
            var display = EditorGUI.TextField(label, piece.displayName);
            var picture = (Texture2D)EditorGUI.ObjectField(icon, piece.icon, typeof(Texture2D), false);
            if (EditorGUI.EndChangeCheck())
            {
                UndoEdit.Begin(config, "Edit piece");
                piece.displayName = display;
                piece.icon = picture;
                UndoEdit.End(config);
            }
            if (piece.target != null)
                EditorGUI.LabelField(state, piece.target.activeSelf ? L["ui.on"] : L["ui.off"]);
            if (GUI.Button(remove, new GUIContent("×", L["ui.pieces.remove.tip"])))
            {
                UndoEdit.Begin(config, "Remove piece");
                entry.pieces.RemoveAt(index);
                UndoEdit.End(config);
                changed();
                GUIUtility.ExitGUI();
            }
        }

        void DrawOtherChildren(YukiWardrobe config, WardrobeEntry entry)
        {
            var others = entry.root.transform.Cast<Transform>()
                .Select(t => t.gameObject)
                .Where(go => entry.FindPiece(go) == null)
                .ToList();
            if (others.Count == 0) return;

            EditorGUILayout.Space(6);
            EditorGUILayout.LabelField(L["ui.pieces.others"], EditorStyles.miniBoldLabel);
            foreach (var go in others)
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField(go.name);
                    if (GUILayout.Button(L["ui.pieces.add"], GUILayout.Width(60)))
                    {
                        UndoEdit.Begin(config, "Add piece");
                        entry.pieces.Add(new WardrobePiece { target = go });
                        config.EnsureIds();
                        UndoEdit.End(config);
                        changed();
                        GUIUtility.ExitGUI();
                    }
                }
            }
        }

        static (Rect name, Rect label, Rect icon, Rect state, Rect remove) Columns(Rect rect)
        {
            var labelWidth = Mathf.Max(60, rect.width - NameColumn - IconColumn - DefaultColumn - RemoveColumn - Gap * 4);
            var x = rect.x;
            Rect Next(float width)
            {
                var r = new Rect(x, rect.y, width, rect.height);
                x += width + Gap;
                return r;
            }
            return (Next(NameColumn), Next(labelWidth), Next(IconColumn), Next(DefaultColumn), Next(RemoveColumn));
        }
    }
}
