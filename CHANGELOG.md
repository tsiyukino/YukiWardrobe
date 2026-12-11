# Changelog

## [3.4.0] - 2026-12-11

### Added
- **Reveal** in the wardrobe settings: body areas (for example Chest, Crotch) with the blendshapes and objects to
  set once nothing worn covers them, such as Nipple_On to 100 or a separately modelled part switched on. While an
  area is covered they keep their scene values.
- A **Covers** tab on every outfit: one row for the whole outfit and one per piece, one tick box per area. Once a
  piece is ticked for an area the pieces decide (covered while any ticked piece is on); otherwise the outfit's own
  tick does.
- One FX layer per area, driven only by the wardrobe's existing parameters, so revealing costs no synced bits.
  **Try on** shows the revealed areas too.

## [3.3.0] - 2026-09-26

### Added
- Pieces can be dragged into any order in the pieces tab, and the menu follows it. The tab lists the pieces
  first, then the outfit's other children with an **Add** button.

### Changed
- A piece's place in the menu is its place in the pieces list, no longer its object's place in the hierarchy.
  Saved selections are unaffected. Lists ticked in a different order than the hierarchy should be put back in
  hierarchy order once, by dragging, if the old menu order is wanted.

## [3.2.0] - 2026-09-26

### Added
- **Install into** in the wardrobe settings. 3.1.0 added the setting and the build honoured it, but the window
  had no field for it.

### Fixed
- **Install into** another TsiYuki menu now works whether it holds that menu's component or the object carrying
  it, which is what dragging it from the Hierarchy gives. Before, the object was never understood, and the
  component only when its tool ran after this one: Yuki Material runs first and removes its component, so a
  wardrobe pointed at a Material menu stayed in the root menu without a word.

### Changed
- Undo-safe editing and the FX controller's layers, states and entry transitions now come from TsiYuki Core
  0.4.0 instead of this package's own copies. The generated controller is the same. Requires TsiYuki Core
  0.4.0.
- Build warnings are reported to NDMF through TsiYuki Core's `YukiNdmfReport`. The messages are unchanged.
- The FX controller's layers, states and entry transitions come from TsiYuki Core Animation, and the menu's
  items and its placement (**Install into**) from TsiYuki Core Menus. The generated menu and controller are
  unchanged. The three placement warnings are now TsiYuki Core Menus' own.

## [3.1.0] - 2026-09-22

### Added
- **Install into** on the wardrobe: which menu it appears in, instead of always the avatar's root menu.
  Takes a menu asset, an object carrying a Modular Avatar menu item, or another TsiYuki menu.

## [3.0.0] - 2026-09-21

### Added
- **Absorbs outfit menus.** Modular Avatar menus that ship inside an outfit (for example a "Cloth Change"
  submenu) are moved into that outfit's wardrobe submenu instead of adding their own entry to the root
  menu. Per outfit: move (default), leave in place, or hide. Their parameters are untouched. The editor
  lists each outfit's menus and every item in them.
- **Several wardrobes per avatar** (for example Outfits and Hair). Each wardrobe is its own top-level menu,
  named after its object; parameter names are generated per wardrobe and never collide.
- **Custom display names and icons** for wardrobes, outfits, pieces, colors and looks. Renaming never
  changes parameter names, so saved selections survive.
- **Checks** shown in the editor and in NDMF's error window: objects or blendshapes that a wardrobe controls
  and that are also controlled by another wardrobe, an MA Object Toggle, an MA Shape Changer or an animator.
- **Whole-avatar parameter budget** bar, split by source.
- **Looks**: one-click outfit + piece combinations through a local-only parameter and parameter drivers.
- **Try on** in the editor through AnimationMode (nothing is written to the scene) and **menu icons**
  rendered from the avatar.
- **Outfit import**: drop a prefab to place it under the avatar, run MA Setup Outfit and add it; body
  blendshape suggestions for hiding skin under clothes.
- **Colors / material variants** per outfit, **PC-only / mobile-only** outfits, an optional **change
  effect** object, and **conversion of an outfit's simple MA toggles into wardrobe pieces**.
- **"None" is configurable like any other entry**: body blendshapes, object overrides and colors now have
  their own tabs on it and are applied while it is worn (Pieces and Menus stay hidden, since both come from
  an outfit's root object, which None has none of).
- New two-pane editor window with menu preview; English, Chinese and Japanese UI (TsiYuki > Language).
- NDMF parameter provider, so MA / NDMF tools see the wardrobe's parameters before the build.

### Changed
- The menu is generated as Modular Avatar Menu Items instead of menu assets (MA handles paging).
- All piece toggles share one Direct Blend Tree layer instead of one layer each.
- Warnings go to NDMF's error report.

### Changed data model (not compatible with 2.x)
- Entries have fixed parameter values: reordering the menu or changing the default no longer shifts saved
  selections. Value 0 means "the default entry", which is also what a switched-off toggle falls back to.
- The default entry is chosen explicitly instead of being the first in the list.
- Pieces, colors and wardrobes use generated ids in parameter names, so renaming objects or labels keeps saved values.
- Pieces are one list (target, name, icon); "None" is a normal entry that can sit anywhere in the menu.
- Colors are a table: the slots that change, and one material per slot for each color.
- One display name for the wardrobe menu (empty = object name).

## [2.0.0] - 2026-07-15

- Rewritten as a `YukiWardrobe` component plus an NDMF plugin that emits Modular Avatar
  components at build time (see `docs/decisions/2026-07-15_component-ndmf-rewrite.md`).
- Per-piece toggles, blendshape overrides, object overrides, categories, optional None.
