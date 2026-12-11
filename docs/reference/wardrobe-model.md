# WardrobeModel (Editor/WardrobeModel.cs)

Resolves `YukiWardrobe` components into the model every other editor module reads. Entry values and piece ids
come from the component and never from list order or names.

- `static WardrobeSet WardrobeSet.Resolve(Transform avatarRoot)` / `Resolve(Transform avatarRoot, bool mobile)`
  — every wardrobe of the avatar, resolved together. An empty parameter name becomes `Wardrobe/<id>`; a name two
  wardrobes share gets a warning. `IsMobileBuild` says whether the active build target is Android or iOS.
  `For(YukiWardrobe config)` finds one model.
- `static WardrobeModel Resolve(YukiWardrobe config, Transform avatarRoot, string parameterName, bool mobile)` —
  one wardrobe.

What `Resolve` checks and skips, each with a warning: a second None, an entry without a root, a root outside
the avatar or used twice, a piece that is not a direct child of its outfit root, a blendshape override outside
the avatar or naming a missing blendshape, an object override outside the avatar or inside an outfit, a color
slot outside the avatar, a look whose entry is gone, and a change effect outside the avatar. Entries for the
other platform go to `ExcludedRoots`.

`WardrobeModel`:

- `Config`, `ParameterName`, `LookParameter` (`<param>/Look`), `MenuName` (display name or object name),
  `MenuIcon`, `Saved`.
- `List<ResolvedOutfit> Entries` — in menu order, None included. `Outfits` is the same without None.
- `ResolvedOutfit Default` — the component's default entry, else the first; its `IsDefault` is set.
- `List<BlendshapeChannel> BlendshapeChannels` — the union of avatar blendshapes any entry sets: `Path`,
  `Renderer`, `Blendshape`, `Baseline` (weight at resolve time), `Property`, `Key`.
- `List<ObjectChannel> ObjectChannels` — the union of objects any entry forces: `Path`, `Target`, `Baseline`
  (active state at resolve time).
- `List<ResolvedLook> Looks` — `DisplayName`, `Icon`, `Value` (1-based), `EntryValue`, and the state of every
  piece of that entry; pieces the look doesn't list keep their default.
- `ChangeEffectPath`, `ChangeEffectDuration`, `ExcludedRoots`, `List<ModelWarning> Warnings` (`Key`, `Args`,
  `Context`, localized `Message`).
- `AllPieces`, `TotalBits` — 8 for the int, 1 per piece, 8 per entry with colors.
- `ResolvedOutfit For(WardrobeEntry entry)`.

`ResolvedOutfit`: `Source`, `Id`, `Value`, `IsNone`, `IsDefault`, `DisplayName`, `Icon`, `Category`, `Path` and
`Root` (null for None), `Pieces`, `BlendshapeValues` (channel key → weight), `ObjectValues` (path → state),
`MenuMode`, `Menus` (from `OutfitMenuScanner`), `ColorParameter` (`<param>/<entryId>/Color`, null with fewer than
two colors) and `Colors`, and `HasSubmenu`.

`ResolvedPiece`: `DisplayName` (the piece's name or the object's), `Icon`, `Id`, `ParameterName`
(`<param>/<pieceId>`), `Path`, `Target`, `DefaultOn` (the object's `activeSelf`). Pieces come in the order of
`WardrobeEntry.pieces`, which is the order the menu shows them in; a target listed twice counts once.

`ResolvedColor`: `DisplayName` (or "Color N"), `Icon`, `Index`, and for each slot its path, renderer type, slot
and material (the scene material when the color leaves the slot empty).


## Reveal areas (3.4.0)

- `ResolvedReveal`: `Id`, `DisplayName`, its own `BlendshapeChannels` / `ObjectChannels` (baselines from the scene)
  and the exposed values `BlendshapeValues` (channel key → weight) / `ObjectValues` (path → state). Areas with
  nothing to set are dropped. `WardrobeModel.Reveals` keeps the wardrobe's order.
- `ResolvedOutfit.Covers` and `ResolvedPiece.Covers`: the area ids from the component.
- `static List<ResolvedPiece> CoveringPieces(ResolvedOutfit, string revealId)` and
  `static bool IsExposed(ResolvedOutfit, string revealId, Func<ResolvedPiece, bool> isOn)`: the rule shared by
  the build and the preview — with ticked pieces, bare when none of them is on; otherwise bare unless the outfit
  itself is ticked.
- Warning `warn.reveal_overlap` when an area sets a blendshape or object an outfit also overrides; the area wins.
