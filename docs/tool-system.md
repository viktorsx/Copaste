# Tool System - Select Mode

Everything in this document lives in `src/CopasteToolSystem.cs` and runs from
`UpdateSelectMode()`.

## Raycasting

The tool relies on the game's `ToolRaycastSystem`, configured per frame in
`InitializeRaycast()`:

- **Select mode:** `TypeMask.StaticObjects | Terrain` - the ray can hit props
  and the ground (the ground is needed so a marquee can start on empty terrain),
  plus `Net` while the Fences or Networks chip is on (otherwise the ray passes
  beside a bridge deck and hits the terrain far behind it).
- **Paste mode, move drag, and while the marquee is held:**
  `TypeMask.Terrain | Net` with road/pathway layers - the ray deliberately
  ignores objects so the dragged/pasted group doesn't "climb" onto props and
  buildings the cursor crosses, but can still land on road surfaces.

`GetRaycastResult(out entity, out hit)` returns **one** hit - the nearest
surface. The hit entity is filtered through `IsCopyable` (see below); anything
that fails it yields `hitEntity == Entity.Null` even though the raw
`raycastEntity` may be something else (a vehicle, a lot decoration…).

**Bounds-ray fallback.** The game's raycast skips any object currently
flagged `Overridden`, which a prop placed on a road is between the game
flagging it and a mod clearing the flag. Such a prop is visible but the ray
passes through it, so a click fell through to the ground and started a
marquee. On a click frame where the ray reached terrain or a road and
nothing selectable, `PickObjectByCursorRay` intersects the same ray (camera to
hit point, extended 2 m) with `ObjectGeometryData.m_Bounds` of objects within
40 m and takes the nearest copyable one. It never runs when the ray hit an
object the tool deliberately rejects (a pillar, a building with its chip off):
the user pointed at that object, so nothing behind it may be picked. Trees and
plants are excluded, since a canopy's bounds are far larger than its leaves.

### IsCopyable

An entity can be selected iff it has `Object` + `Transform` + `PrefabRef` and
passes every gate: not an invisible spawn point (`SpawnLocation` with an empty
prefab `SubMesh` buffer - benches/chairs carry `SpawnLocation` too and stay
selectable), no `Marker`/`UtilityObject`/`Placeholder`, not a regenerating
deep-owned sub-element, its category chip is on (`IsCategoryEnabled` - this is
also how buildings are admitted behind the Buildings chip), no
`Extension`/`Vehicle`/`Moving`/`Creature`/`Pillar` (bridge supports and pylons
belong to the road, which rebuilds them on every update), building-owned only while
**Building elements** is on, and no `Temp`/`Deleted`. Marquee scans and cycle
picking draw from three queries - `m_PropQuery` (free-standing),
`m_OwnedPropQuery` (behind Building elements) and `m_BuildingQuery` (behind
the Buildings chip) - with the per-entity gates applied in the scan; see
[buildings-and-surfaces.md](buildings-and-surfaces.md).

## The click chain

`ClickedThisFrame()` press handling is one prioritized `if/else if` chain. Order
is load-bearing:

1. **"To prop" pick armed** → clicked prop becomes the align reference.
2. **Match H pick armed** → clicked prop donates its height.
3. **Rotation pick armed** (`m_AnglePickArmed`, Shift+Home or the panel's
   Rotation button) → every selected prop and movable building turns in
   place to the clicked object's yaw (`MatchSelectionAngle`, in
   `CopasteToolSystem.MatchAngle.cs`). Arming requires something rotatable
   in the selection (`SelectionHasRotatableObjects`); roads, fences and
   surfaces do not count.
4. **Match H on a network point** → a node, segment or fence under the
   cursor donates its height when no object was hit.
5. **Ctrl+click cycle picking** (see below) - only when the ray actually hit an
   *object* (prop or building) and a candidate exists; otherwise the click falls
   through.
6. **Lane align triangle, curve handle** (see [networks.md](networks.md)).
7. **Press on a prop** → remember it (`m_LeftPressEntity`); on release it's a
   click-select, or if the mouse traveled > 0.4 m first it becomes a move drag.
8. **Press on ground, or on anything not selectable** → marquee start; when
   the ray hit an object (a roof, a canopy), the corner is re-anchored to the
   terrain under the cursor so the box never starts in the air.

Pick modes are mutually exclusive (arming one disarms the others) and auto-disarm
when the selection becomes empty, so a swallowed-click state can't persist.
The whole chain is skipped while a curve handle is being dragged: a modifier
change mid-drag can re-trigger the apply action without a new press, and the
chain would otherwise restart and open a marquee under the drag.

## Click selection

`ApplyClickSelection(entity, shift)`:
- plain click: selection = {entity}; clicking the already-single-selected prop
  keeps it
- Shift+click: toggles membership
- while the type filter is active, clicking a prop *switches the filter* to that
  prop's type instead
- marks the selection as non-marquee (`m_SelectionFromMarquee = false`), which
  is what lets the panel show a single prop's name

## Ctrl+click cycle picking

Problem: the ray always hits the topmost surface, so a prop partially buried in
a bigger object (or in a building) can never be click-selected.

`CyclePick(point, topHit)`:
1. Scan `m_PropQuery` for copyable props whose **3D** distance to the hit point
   is within `max(2.5 m, diameter/2 + 0.5 m)` (a cheap 30 m rejection runs
   before the per-entity diameter lookup - the query spans the whole map).
2. Sort candidates by distance.
3. If the click is within 1 m of the previous Ctrl+click, advance an index and
   return the next candidate (wrapping); otherwise return the nearest.

Repeated Ctrl+clicks on the same spot therefore cycle through everything piled
up there. Shift+Ctrl+click adds the pick to the selection. A Ctrl+click on bare
terrain finds no candidates and falls through to normal handling - important
because users hold Ctrl for nudging and still expect click-to-deselect and
marquee to work.

## Marquee selection

The box is **camera-aligned**: at drag start the camera's **right** vector is
projected onto the ground plane (`CameraGroundAxes`) and stored as
`m_MarqueeRight`, with `m_MarqueeForward` as its normal, and membership tests
are dot products in that basis. The right vector is used because it is
horizontal at every pitch; the forward vector's ground projection shrinks to
noise when the camera looks straight down, and the box came out rotated. The box activates after 1 m of
drag (so a sloppy click doesn't open a 5 cm box) and re-scans candidates only
when the corner has moved > 0.25 m - scanning all objects each frame is the
expensive part.

Membership uses each prop's **footprint radius** (from the prefab's geometry
data, cached per prefab), not just its center, so props visually inside the box
don't get skipped when only their center is outside. Selection is capped at
1000 by default - the *Selection limit* slider in Options.

Marquee-built selections are marked `m_SelectionFromMarquee = true`; the panel
uses this to suppress the single-prop name row.

## Network selection

Same release-time geometric pick as fences, through the net quad tree
(`TryPickNetAt`): the nearest selectable **node** wins inside its own
radius (from `NodeGeometry` bounds, min 6 m), otherwise the nearest edge
curve within 2.5 m. Only Road/Pathway/PublicTransportRoad/Train/Tram/
Subway layers are selectable (`NetData.m_RequiredLayers`) - utility nets
never. Everything lives in `src/CopasteToolSystem.Networks.cs`.

## Fence selection

Standalone fences have no `Game.Objects.Transform`, so the raycast never
returns them. Clicking near one is handled on release (like surfaces): a
net quad-tree search around the terrain hit picks the nearest container
curve within 1.5 m (`TryPickLaneAt`). Marquee membership samples the bezier
at 9 points against the camera-aligned box. Everything lives in
`src/CopasteToolSystem.Fences.cs`; the raycast masks are untouched.

## Move drag

Press on a prop and travel > 0.4 m → the whole selection follows the mouse
(the pressed prop joins the selection if it wasn't in it).

Two subtleties:

- **Parallax fix.** At press time the ray hits the prop's surface; from the next
  frame the drag mask hits terrain only. Those two hit points differ by the
  prop's height projected along the view ray, which used to cause a visible jerk
  at drag start. Therefore `BeginMoveDrag` only flags the drag as pending and
  the per-prop offsets are computed in `InitMoveOffsets` from the **first
  terrain hit** - the same kind of anchor every later frame uses.
- **Undo is pushed in `InitMoveOffsets`,** not at drag start, so a drag that
  aborts before actually moving anything doesn't leave a no-op undo record.

**Alt+drag** moves only the grabbed prop (if it belongs to the selection)
instead of the whole selection - used for touch-ups after align operations.

**Grabbing without a prop:** pressing on an already-selected net node (its
radius), segment, fence curve or painted surface (inside the polygon)
starts the same move drag with `m_LeftPressEntity = Entity.Null` - 
networks-, fence- and surface-only selections drag directly.
Shift is excluded (it edits the selection). `TryGrabSelection` refuses the
grab when the pick under the cursor is an *unselected* node, segment or
fence: the click then belongs to selection, not to the drag.

The grab zones differ by kind. A selected road segment accepts the press
anywhere within half its road width plus 1 m (`GetNetHalfWidth`, never
less than the 2.5 m pick threshold), but when that segment is the only
thing selected the 2.5 m strip along its centre line belongs to bending
(`TryBeginHandleDrag` runs before `TryGrabSelection`), so the sides move
and the middle bends. A fence accepts the press within the lane pick
threshold, except on its blue middle handle, which bends. Details in
[networks.md](networks.md#grab-zones-of-a-single-segment).

Height above terrain is preserved per prop: each `MoveItem` stores
`heightOffset = y - terrainHeight(pos)` and the new y is re-sampled at the
destination.

## Rotation

- **RMB drag** rotates the whole selection around its center; holding **Alt**
  snaps to the panel's **Rotate by** angle when one is entered, otherwise to
  45° steps (`RotateSnapRadians`: the panel reports the field through the
  `setRotateStep` trigger into `SetRotateStep`, 0 meaning an empty field and
  the `kRotateSnap` default).
- **Semicolon / Quote** (and the Ctrl variants for the fine speed, four
  separate bindings so each is visible in Options) rotate while held:
  `GetRotateInputDelta` sums `kKeyRotateSpeed` (60°/s) and
  `kKeyRotateFineSpeed` (10°/s) per frame. The defaults moved off Comma and
  Period because the game binds Period to photo mode.
  In select mode the first frame of a press opens the gesture
  (`m_KeyRotateActive`: selection center + one `PushTransformUndo`), every
  frame rotates, and the frame after the last key is released runs
  `SettleAfterRotation` (buildings, surfaces, lanes, networks) - the same
  shape as an RMB drag. In paste mode the keys rotate the clipboard unless
  road snap holds the facing. `m_UiTyping` mutes them while a panel field
  has focus.
- `TriggerRotate(float degrees)` serves the panel buttons with the
  **Rotate by** angle (clamped to ±360°, under 0.01° ignored).
- **Alt + mouse wheel** spins **each prop around its own axis**, 15° per wheel
  notch (`SpinSelection`). One undo record covers a whole burst (records are
  only pushed when > 1 s passed since the last wheel event). Note the game's
  camera zoom also reacts to the wheel; the tool cannot consume raw input.
- A quick right-click (no drag) steps back: disarm pick modes → clear
  selection → deactivate tool.

## Height controls

- PgUp/PgDn: raise/lower the selection at 4 m/s while held (works in paste
  mode too, adjusting the preview's height boost)
- Ctrl+PgUp/PgDn (`RaiseFine`/`LowerFine` actions): a tap moves 0.1 m
  (`kFineHeightStep`), holding moves at 0.5 m/s (`kFineHeightSpeed`).
  `GetFineHeightDelta` is added into `GetHeightInputDelta`, so every consumer
  (selection, paste boost, the sticky curve handle) gets both speeds from one
  value; the undo push sites test `HeightKeyPressedThisFrame`, which covers
  all four keys. The panel arrows do the same fine step on Ctrl+click
  through `TriggerHeightFine(steps)` (`actionHeightFine` trigger).
- End: snap to ground (reset elevation)
- Home / "Match H": arms height picking; the next clicked prop's absolute
  height is applied to the whole selection
- Elevation is kept consistent: whenever a prop is moved its
  `Game.Objects.Elevation` component is updated via `WriteElevation` so the
  game doesn't later "correct" the height.

## Nudge

Ctrl+Arrow keys move the selection continuously at 1 m/s, camera-relative
(the same `CameraGroundAxes` basis as the marquee). The first press in a burst pushes one
undo record.

## Type filter ("Select same", T)

`ToggleSameFilter()` takes the prefab of the hovered prop (or the first
selected one), narrows the current selection to that prefab, and stores it as
`m_SameFilterPrefab`. While active, marquee scans skip every other prefab and
clicking any prop re-targets the filter. Press T again to clear. The filter's
display name is resolved once per change (not per frame).

## The "Selected props" panel list

For small selections (2 up to the *Selected props list limit*, default 50) `GetSelectionList()` emits
`entityIndex:entityVersion:prefabName` lines for the panel. Hovering a row sets
`m_ListFocusEntity`, which `DrawSelectOverlays` rings in green so identical
props can be told apart; clicking a row calls `SelectOnly(index, version)` which
reduces the selection to that prop. Prefab names are cached per prefab entity
in `m_PrefabNameCache`. When the list is not shown the focus entity is cleared,
so a stale ring can't survive the list unmounting.

## Overlays

`DrawSelectOverlays` draws circles via `OverlayRenderSystem`: blue for selected
props (capped by the *Selection outline limit*, default 400), white for the hovered prop, green for the
panel-focused prop, plus the marquee rectangle. Circle diameters come from the
same cached footprint data as the marquee test.

## Gotchas

- The raycast returns a single hit. Anything "under" another surface needs the
  cycle-pick path - do not try to special-case the raycast masks per prop.
- Branch order in the click chain matters; new gestures must slot in *below*
  the armed pick modes and must not swallow empty-ground clicks (Ctrl is held
  for nudging).
- Never compute drag offsets from a mixed-mask hit (prop surface vs terrain) - 
  that's the parallax jerk.
- Raw `Keyboard.current` / `Mouse.current` reads happen even when the cursor is
  over the panel; state-changing reactions to raw clicks must be guarded by
  raycast validity (panel clicks produce an invalid tool raycast).
