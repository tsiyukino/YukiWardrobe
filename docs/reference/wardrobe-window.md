# WardrobeWindow (Editor/WardrobeWindow.cs)

Dockable editing window (**TsiYuki > Wardrobe Editor**) over the `YukiWardrobe` components of one avatar. It
holds no wardrobe data: every edit goes straight to a component through `UndoEdit` (TsiYuki Core), so the window
can be closed at any time without losing anything.

- `static void ShowWindow()` — opens the window.
- `static void Open(YukiWardrobe config)` — opens it on that component (used by the inspector button).

Layout:

- **Top:** one tab per wardrobe on the avatar, and a button to add another.
- **Left:** **Wardrobe settings**, the list of entries (outfits, and None when enabled) in menu order,
  reorderable by dragging, and a drop area that adds objects as outfits. The avatar's parameter budget is shown
  underneath.
- **Right, wardrobe settings:** object name, menu name, icon, parameter name (with the name that will be used
  when left empty), **Saved**, **Install into** (TsiYuki Core Menus' `MenuParentField`; empty is the avatar's
  root menu), the default entry, the change effect object and its duration, and a summary of outfits, pieces,
  looks and parameter bits.
- **Right, an entry:** try-on preview, icon rendering, making it the default and removing it, then tabs for its
  general settings, pieces, blendshape overrides, object overrides and the menus shipped inside the outfit.
- **Pieces tab** (`Editor/PiecesTab.cs`): the entry's pieces in menu order, each with its object, menu name,
  icon, default state and a remove button, reorderable by dragging; below them the outfit root's other direct
  children, each with an **Add** button that appends it. A reorder is one undo step.

Validation warnings, conflicts and parameter usage come from `WardrobeModel`/`WardrobeSet` and
`ConflictChecker`.


## Reveal and Covers (3.4.0)

- Wardrobe settings end with **Reveal**: one box per area with its name, blendshape rows (renderer, blendshape,
  value) and object rows (object, on/off), **+ Blendshape**, **+ Object**, and **Add area**. Removing an area also
  removes its ticks from every outfit and piece.
- Outfits (not None) get a **Covers** tab: a grid with **Whole outfit** and every piece as rows and the areas as
  columns. A Whole outfit box is greyed out for an area some piece is ticked for, since the pieces decide then.
  With no areas yet it points to the wardrobe settings.
