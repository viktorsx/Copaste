# Clipboard & Paste

## The clipboard model

`CopySelection()` converts the selection into a list of `ClipboardItem`s:

| Field | Meaning |
|---|---|
| `m_Prefab` | prefab entity |
| `m_Offset` | position relative to the selection centroid |
| `m_Rotation` | world rotation |
| `m_HeightOffset` | height above terrain at the source location |
| `m_Diameter` | cached footprint diameter (for overlay circles) |
| `m_HadTree`, `m_Tree` | tree growth state, so pasted trees keep their age |
| `m_HasSeed`, `m_Seed` | the original's `PseudoRandomSeed` (color/mesh variation) |
| `m_HasCustomColor`, `m_CustomColor` | custom `ColorSet` if the prop was recolored via the vanilla Customization tab |
| `m_PreviewSeed` | a random-but-fixed seed for stable preview colors (see below) |
| `m_HasStack`, `m_Stack` | the source's `Game.Objects.Stack` range (stretchable meshes), see [the kept look of raised props](#the-kept-look-of-raised-props) |
| `m_HasElevation`, `m_ElevationFlags` | the source's `Game.Objects.ElevationFlags`, same section |

The clipboard is replaced wholesale by every copy (and by loading a blueprint).
The panel's Clear button next to the Clipboard counter (`clearClipboard`
trigger) empties it.

Alongside the items, `CopySelection` stores the world position of the
selection centroid (`m_ClipboardCentroid`) and sets `m_ClipboardHasSource`.
The flag means "this clipboard was captured from the map and knows where its
source stands"; a blueprint load and Clear reset it. Paste in place (below)
is available only while it is set.

## Copy feedback and instant paste

Every copy path (Ctrl+C, the panel button) ends in `AfterCopy()`:

- `CopySerial` is incremented; the panel binds it (`copySerial`) and shows
  its "Copied" label on every change, so a repeated copy of the same
  selection is still visible as a new one.
- The selection overlay flashes for 0.6 s (`kCopyFlashSeconds`): the
  selected color switches to `kCopyFlashColor` while `CopyFlashActive` is
  true.
- The game's select-entity UI sound plays.
- With the *Preview after copy* option (`PreviewAfterCopy`, off by default)
  the tool enters paste mode immediately, so the copy hangs on the cursor
  without a separate Ctrl+V. It is skipped while a curve handle is being
  dragged.

## Entering paste mode

`EnterPasteMode` switches `m_Mode`, remembers the game's previous
`ignoreErrors` flag and, if the *Ignore placement errors when pasting* option is on, sets
`ToolSystem.ignoreErrors = true` so placement validation doesn't reject
overlaps. The flag is restored on exit. ESC or a quick right-click leaves paste
mode.

## The preview loop

Each `UpdatePasteMode` frame raycasts terrain+roads for the anchor point. The
raw hit then passes through three anchor adjustments in a fixed order, first
`ApplyPasteAnchorLock` (paste in place, below), then `ApplyRoadSnap` (building road
snap, see [buildings-and-surfaces.md](buildings-and-surfaces.md#road-snap-and-relocate)),
then `ApplyNetEndSnap` (road end snap, below). While the anchor is locked the
two snaps are cleared for the frame instead of being evaluated. Only
when the resulting anchor moved (or `m_PasteDirty` is set - e.g. a different
blueprint was loaded, or undo ran) does `CreatePasteDefinitions(anchor)`
rebuild the definition entities; otherwise `applyMode = None` keeps the
existing preview. Both snaps therefore compute their anchor from the snap
target and the clipboard offsets, never from the cursor: the value is
identical every frame the snap holds, and the ghost is not re-emitted.

`CreatePasteDefinitions` also records a `PastedRecord` per item in
`m_LastPreview` - prefab, final position, tree state, seed, custom color - used
both for the post-paste fix-up and for preview color correction.

If the anchor lands on a raised surface (a bridge deck, an elevated road), the
whole group is lifted by that delta (`GetAnchorHeightDelta`), so pasting onto a
bridge keeps props on the deck. The threshold is 1 m: a sidewalk or a kerb does
not count, because each prop's stored height above terrain already includes the
surface it stood on, and a sidewalk on both ends would otherwise be added twice.

### Paste height

Two ways to place the group vertically, switched in the Clipboard card
(`PasteKeepShape` setting, `PasteHeight` in code):

- **Follow terrain** (default): every prop is placed at its own stored height
  above the terrain under its new position. On flat ground the group comes back
  identical; on a slope every prop follows the ground and the group bends.
- **Keep shape**: the terrain is sampled once, at the anchor, and every prop
  keeps its full 3D offset from the group's centroid. The group is rigid, as
  copied; its height above the ground is the average of the stored per-prop
  heights. Fences use the same rule. Roads are always rigid.

Both modes write `ObjectDefinition.m_Elevation` as the final height minus the
terrain under the prop, so the game's `Elevation` component keeps the prop in
place afterwards. The clipboard and blueprint formats are unchanged: the vertical
offset was always stored.

### Paste in place (the locked anchor)

`TriggerPasteInPlace` (Ctrl+Shift+V, or the panel's **In place** button via
the `actionPasteInPlace` trigger) puts the copy exactly where it was copied
from. It requires `m_ClipboardHasSource` (a blueprint has no source on the
map) and refuses in Relocate mode. From select mode it enters paste mode
first; already in paste mode it drops whatever the cursor had snapped this
frame. Then it pins the anchor: `m_PasteAnchorLocked` and
`m_PasteAnchorPinned` are set, `m_PasteAnchorLock` is the clipboard centroid
with the terrain height sampled there, and the preview is marked dirty.

While pinned, `ApplyPasteAnchorLock` ignores the mouse entirely and returns
the locked anchor. Ctrl+arrows (`GetNudgeDelta`) move the lock in the
camera-relative basis, re-sampling terrain height, so the copy can be offset
by a precise amount before it is dropped. The building road snap and the
road end snap are cleared for every locked frame. The click stamps once and
calls `ExitPasteMode` - leaving the ghost over the fresh stamp would make a
second click a duplicate. ESC and the quick right-click leave as usual;
`ResetMirrorPick` (shared with the dormant mirror code in the same file)
clears the lock on every mode exit.

The same file, `CopasteToolSystem.Mirror.cs`, also holds `AfterCopy` and a
clipboard mirroring path that has no key and no button in this release.

### Road end snap

With roads in the clipboard, an open end of the pasted group (a clipboard
node referenced by exactly one edge) snaps to an existing network node in
range and the pasted edge is welded to that node by entity, not by position.
The snap lives in `CopasteToolSystem.NetSnap.cs` and runs as the last anchor
adjustment of the paste loop; it is skipped when the building road snap is
engaged, when the hidden `RoadEndSnapPaste` option is off, or while the
anchor is locked. The search range, the sticky pair, and the attach mechanism
in the definition pipeline are described in
[networks.md](networks.md#road-end-snap-netsnapcs).

### Stamping

A click sets `applyMode = ApplyMode.Apply` - the game makes last frame's Temp
preview permanent - and hands `m_LastPreview` to the post-paste fix. The
clipboard stays loaded, so repeated clicks stamp repeatedly. Ctrl+Z inside paste
mode removes the last stamp. The stamp also snapshots the set of existing
nodes the road end snap attached to (`SnapshotNetEndAttachForStamp`), because
the paste loop refills `m_NetEndAttach` every frame while the post-paste fix
runs for ten more.

## Color & variation preservation ("Original" mode)

CS2 props get their look from two sources:

1. **`PseudoRandomSeed`** (vanilla component, ushort) - indexes the prefab's
   built-in color/mesh variations. Assigned by the game from
   `CreationDefinition.m_RandomSeed` at placement.
2. **`Game.Rendering.CustomMeshColor`** (vanilla, `IBufferElementData`,
   enableable) - per-instance custom colors from the game's Customization tab.
   When present *and enabled*, its `ColorSet` overrides the variation. The
   current rendered colors live in the `Game.Rendering.MeshColor` buffer.

With the panel toggle on **Original** (default; persisted in settings as
`RandomPasteVariation == false`):

- Copy captures the source's seed and, if the `CustomMeshColor` buffer exists
  **and is enabled**, its first `ColorSet` (`TryGetCustomColor`).
- Paste definitions use the fixed `m_PreviewSeed` per item **only when the item
  carries an original seed** - the fixed seed keeps the ghost from re-rolling
  colors every frame, and the real seed overwrites it after apply. Items with
  no captured seed (legacy blueprints, props without the component) get a fresh
  random seed per stamp, otherwise every stamp would be an identical clone.
- After apply, `ApplyPastedFix` (below) writes the original `PseudoRandomSeed`
  and, for custom-colored items, `ApplyInstanceColors`.

Since game version 1.7 two more values are kept with **Original**:

- **`Game.Rendering.MeshColorVariation`** (a byte) picks a fixed colour
  variation on some objects. Copy captures it and the paste definition sets
  `ObjectDefinition.m_ColorVariationNumber`, which `GenerateObjectsSystem`
  writes onto the new object; undo restores it on the recreated object.
- **Fence colour.** The game's own fences are networks whose colour lives
  in `NetCustomColorVariation` on the edge. Copy captures the colour set and
  the edge definition gets a `Game.Tools.ColorVariationDefinition`, which
  `GenerateEdgesSystem` turns back into the component. Undo and redo always
  restore it.

With **Random**, records carry no seed/color and the game's own randomization
applies per stamp; pasted fences take the fence's default colour.

## The kept look of raised props

Two more vanilla components decide how a prop in the air is drawn, and the
game assigns both from scratch to a new object:

- **`Game.Objects.Elevation.m_Flags`** (`ElevationFlags`). A newly placed
  elevated object gets `OnGround`, and the renderer's base state then
  stretches the object's base down to the terrain. A prop raised by Copaste
  (PgUp, Match H) has flags 0 and keeps its shape, so a copy of it placed
  through the definition pipeline looked different from its source.
- **`Game.Objects.Stack`** (stretchable meshes with a first, middle and last
  part). The game computes the range for a new object from its height above
  terrain, which lowers the middle part of a copied floating prop down to
  the ground.

Copy captures both (`m_HasElevation`/`m_ElevationFlags`, `m_HasStack`/
`m_Stack`) on `ClipboardItem`, and they ride along in `PastedRecord` and
`TransformSnapshot`. `ApplyElevationFlags` and `ApplyStack` write them onto
three kinds of entity: the preview Temp entity (`UpdatePreviewLook`, so the
ghost already looks right), the stamped entity (`ApplyPastedFix`) and a prop
recreated by undo (`RecreateProp`). Both are no-ops when the value already
matches, and `ApplyStack` does nothing when the entity has no `Stack`
component. The transform undo restore writes the flags together with the
elevation. Blueprints carry them as `EFLAGS` and `STACK` lines (see
[blueprints.md](blueprints.md)).

### ApplyInstanceColors

Writes a `ColorSet` onto an entity the way the vanilla Customization tab does:
fill the `CustomMeshColor` buffer (one element per `MeshColor` submesh),
`SetComponentEnabled<CustomMeshColor>(true)`, mirror the colors into the
`MeshColor` buffer for immediate display, add `BatchesUpdated`. No-ops when the
prefab has no `CustomMeshColor` buffer in its archetype (prop doesn't support
customization) and when the target colors are already applied (the post-paste
fix runs for several frames).

## Post-paste fix-up

The game creates the final entities, so Copaste must find them again.
`RunPostPasteFix()` runs for up to 10 frames after a stamp:

- For records already resolved, it just re-applies the fixes (idempotent).
- Unresolved records are matched against `m_PropQuery` within a bounding box:
  same prefab, position within 10 cm, **at most one entity claimed per record**
  (so pre-existing identical props on the same spot are never captured - that
  matters for undo).
- Per matched entity, `ApplyPastedFix` applies: Anarchy protection
  (`Overridden` removal + `PreventOverride` via reflection), tree age, original
  seed, custom color, the source's `Stack` range and `Elevation` flags.
  Fences, road edges and surfaces branch to their own fix-ups
  (`ApplyPastedLaneFix`, `ApplyPastedNetEdgeFix`, nothing for areas).
- Pasted roads get their junction state back (node upgrade flags, markers)
  only on nodes the paste created; an existing node the road end snap
  attached to keeps its own state (see
  [networks.md](networks.md#attached-nodes-and-junction-upgrades)).
- At frame 3 of the window `RequestPastedConstruction` counts the resolved
  buildings still under construction and hands the number to
  `CopasteConstructionSystem`, which finishes them while the simulation is
  paused (see
  [buildings-and-surfaces.md](buildings-and-surfaces.md#the-construction-trick-why-pasted-buildings-are-complete)).
- The resolved list is *also* the undo record's payload - undo deletes exactly
  the entities the paste created.

## Preview color correction

The ghost Temp entities are created by the game and would show colors derived
from the definition seed, not the original's. `UpdatePreviewLook()` runs for
10 frames after each definition rebuild (Temp entities lag definitions by a
frame) and, for each of **our** Temp entities near the preview, sets the
original `PseudoRandomSeed` / custom colors, the `Stack` range and the
`Elevation` flags so the ghost shows what will really be stamped.

### The preview fix system

The tool runs in the `ToolUpdate` phase and only emits definitions there; the
game creates the Temp entities later in the same frame (the Modification
phases) and then renders them. A look written from the tool's own `OnUpdate`
lands one frame late, and while the mouse moves every frame produces fresh
Temp entities, so the screen always showed an uncorrected ghost (a prop in
the air with its base stretched to the ground). `CopastePreviewFixSystem`
(`src/CopastePreviewFixSystem.cs`) is registered at
`SystemUpdatePhase.Modification5`, after the Temp entities exist and before
rendering, and calls `CopasteToolSystem.RefreshPreviewLook()`, which runs the
same `UpdatePreviewLook` when the tool is active, in paste mode and has a
preview. The ghost is correct in the frame it appears.

Two hard rules learned the hard way:

- **Skip any Temp with `m_Original != Entity.Null`.** The game also creates
  Temp proxies for *existing* objects affected by the placement; recoloring one
  of those would permanently restyle a bystander prop when the user clicks.
- Matching ghost→record is nearest-neighbor per prefab; it is only used for the
  *preview*. The authoritative transfer happens in the post-paste fix, which
  matches by exact position.

## Fences

A placed fence/hedge is a small net: two invisible container nodes plus a
container edge that carries the fence prefab (`Game.Tools.EditorContainer`)
and the curve; the visible lane is a child the game regenerates from that
curve. Copy captures the container edge's curve (as centroid-relative XZ
plus per-point height above terrain) and seed. Paste emits the game's own
net definition (`CreationDefinition` with the invisible lane-container
prefab as `m_Prefab` and the fence prefab as `m_SubPrefab`, plus a
`NetCourse`) - the ghost preview and final entities come from the same
pipeline the net tool uses. Post-paste resolution matches new container
edges by fence prefab and curve midpoint **in the XZ plane** (heights can
drift between the record and the built curve), with the same
one-entity-per-record claim rule as props.

## Duplicate in place

Ctrl+Shift+V (or the **In place** button) right after a copy is the exact
way: the anchor is pinned at the source centroid, so the copy lands on the
originals bit for bit, can be nudged with Ctrl+arrows, and one click stamps
it (see [paste in place](#paste-in-place-the-locked-anchor)). The older way,
Ctrl+V and a click without moving the mouse, still works but places the group
under the cursor. Either way, undo of that paste removes only the new copies
(thanks to the one-entity-per-record rule above), never the originals.

## Gotchas

- `CreationDefinition.m_RandomSeed` → final `PseudoRandomSeed` mapping is the
  game's business; never try to invert it. Overwrite the seed after apply
  instead.
- `CustomMeshColor` is an **enableable** component - checking `HasBuffer` is
  not enough, disabled buffers must be treated as "no custom color".
- Everything written here (seed, tree state, custom colors, transforms) is a
  vanilla, save-serialized component. Copaste adds no custom data to saves.
