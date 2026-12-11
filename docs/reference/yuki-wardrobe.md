# YukiWardrobe (Runtime/YukiWardrobe.cs)

`TsiYuki.Wardrobe.YukiWardrobe : MonoBehaviour, IEditorOnly` — one wardrobe menu, placed anywhere inside the
avatar. Several may coexist (for example Outfits and Hair); each becomes its own menu. Pure data, consumed and
removed at build time. `[DisallowMultipleComponent]`.

- `string displayName`, `Texture2D icon` — the menu's label and icon; an empty name uses the object's name.
- `string parameterName` — the synced int parameter; empty generates `Wardrobe/<id>`.
- `string id` — stable id of the wardrobe.
- `bool saved` — whether selections persist across worlds and sessions, default true.
- `Object menuParent` — where the menu is installed: a `VRCExpressionsMenu`, an object carrying a Modular Avatar
  menu item, or another TsiYuki component that makes a menu. Null is the avatar's root menu. Held as `Object`
  so the runtime assembly needs none of those types.
- `List<WardrobeEntry> entries` — the menu, in menu order. Order is presentation only; values are stable.
- `string defaultEntry` — id of the entry worn at spawn and when a menu toggle is switched off.
- `List<WardrobeLook> looks` — one-click combinations of an entry and its pieces.
- `GameObject changeEffect`, `float changeEffectDuration` (0.1–5 s, default 1) — an object (particles, sound)
  switched on for a moment each time the outfit changes; keep it disabled in the scene.
- `int nextValue` — next int value handed to a new entry.

Methods:

- `WardrobeEntry FindEntry(string entryId)`, `WardrobePiece FindPiece(string pieceId)`.
- `WardrobeEntry DefaultEntry` — the entry named by `defaultEntry`, else the first None or outfit with a root.
- `bool EnsureIds()` — gives the wardrobe, every entry and every piece a stable id, gives every entry a unique
  value in 1–255, and keeps each color's material list as long as the entry's color slots. Returns true when
  anything changed. Runs from `OnValidate`. Ids and values are never derived from names or order, so renaming
  or reordering keeps saved selections.
- `static string NewId()` — a new 6-character id.

`WardrobeEntry` (serializable) — one row of the menu:

- `string id`, `int value` — stable id, and the value of the wardrobe's int for this entry (0 is reserved for
  "the default entry").
- `EntryKind kind` — `Outfit`, or `None` (wears none of the outfits).
- `GameObject root` — parent of the outfit; its direct children can be pieces.
- `string displayName`, `Texture2D icon` — menu label and icon; an empty name uses the root's name.
- `string category` — entries with a category are grouped into a submenu of that name.
- `List<WardrobePiece> pieces` — children of `root` with their own toggle, in menu order.
- `List<BlendshapeOverride> blendshapes`, `List<ObjectOverride> objectOverrides` — set while the entry is worn.
- `OutfitMenuMode menuMode` — what happens to Modular Avatar menus shipped inside the outfit: `Absorb` (moved
  into this entry's submenu, the default), `Keep` (installed where the outfit author meant) or `Hide`.
- `List<ColorSlot> colorSlots`, `List<OutfitColor> colors` — material slots the entry's colors replace, and the
  colors, one material per slot in the same order; the first color is the default.
- `OutfitPlatform platform` — `All`, `PCOnly` or `MobileOnly`.
- `WardrobePiece FindPiece(GameObject target)`.

`WardrobePiece` (serializable) — a direct child of the outfit with its own toggle; its default is the object's
active state in the scene.

- `string id` — stable id used in the parameter name, never derived from names.
- `GameObject target`, `string displayName`, `Texture2D icon`.

`BlendshapeOverride` — `SkinnedMeshRenderer renderer`, `string blendshape`, `float value` (0–100): the weight
set while the entry is worn; other entries restore the value the mesh had at build time.

`ObjectOverride` — `GameObject target`, `bool enable` (default true): an object outside every outfit forced to
that state while the entry is worn; entries that don't mention it restore its scene state.

`ColorSlot` — `Renderer renderer`, `int slot`. `OutfitColor` — `string displayName`, `Texture2D icon`,
`List<Material> materials`.

`WardrobeLook` — `string displayName`, `Texture2D icon`, `string entryId`, `List<LookPiece> pieces`
(`string pieceId`, `bool on`). Pieces a look doesn't list go back to their defaults.


## Reveal areas (3.4.0)

- `List<WardrobeReveal> reveals` on the wardrobe. `WardrobeReveal`: `id` (stable, from `EnsureIds`),
  `displayName`, `List<BlendshapeOverride> blendshapes`, `List<ObjectOverride> objectOverrides` — what is set
  once the area is bare.
- `List<string> covers` on `WardrobeEntry` and on `WardrobePiece`: ids of the areas it covers. A piece covers
  while it is on. The outfit's own list only counts for an area none of its pieces lists.
- `WardrobeReveal FindReveal(string id)`.
