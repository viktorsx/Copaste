# Undo & Redo

Two bounded stacks (`kMaxUndo = 32` each) of `UndoRecord`s, each record one
of three kinds: `Transforms`, `Delete`, `Paste`. Undoing moves a record (or
its inverse) onto the redo stack; redoing moves it back. Any NEW action
clears the redo stack (`PushUndo` → `m_RedoStack.Clear()`). The undo/redo/
delete hotkeys are ignored while a gesture is active (move drag, RMB
rotation, marquee) - firing mid-gesture would eat the gesture's own record.

## Transform records

`UndoKind.Transforms` - pushed before any operation that mutates existing
props: move drag (at the moment offsets are initialized, so an aborted drag
leaves no empty record), rotation bursts, height changes (full and fine
keys alike, on the first press of a burst via `HeightKeyPressedThisFrame`),
nudge bursts, align operations including the angle match (pushed only when
at least one object's yaw actually differs), Alt+wheel spin bursts, and
curve handle drags. A handle drag follows the same "no empty record" rule
as the move drag: the press only sets `m_HandleUndoPending`, and
`UpdateHandleDrag` pushes the record on the first frame the mouse has moved
at least 3 px from the press position (`m_HandleDragMouse`). A click that
only arms or disarms a handle point leaves nothing on the stack.

The payload is a `TransformSnapshot` per selected prop:

| Field | Restores |
|---|---|
| `m_Entity`, `m_Prefab` | identity |
| `m_Transform` | position **and rotation** |
| `m_HadElevation`, `m_Elevation`, `m_ElevationFlags` | the `Game.Objects.Elevation` component (added/removed to match), flags written together with the value |
| `m_HadTree`, `m_Tree` | tree growth state |
| `m_HasSeed`, `m_Seed` | `PseudoRandomSeed` (color variation) |
| `m_HasCustomColor`, `m_CustomColor` | Customization-tab colors |
| `m_HasStack`, `m_Stack` | `Game.Objects.Stack` range of stretchable meshes |

Undoing a Transforms record writes the snapshot back onto the still-existing
entities; the pre-undo state is captured into a fresh inverse record for the
redo stack. Building snapshots route through `MoveBuildingTo` (sub-tree
move + delayed settle + orphan sweep around the departure position);
surfaces restore through the parallel `m_Surfaces` snapshot list; fences
through the parallel `m_Lanes` list (the whole bezier curve plus seed, so
restoration is exact and re-anchors both end nodes).

For burst-type inputs (nudge held, wheel spinning) one record covers the whole
burst: a record is pushed only on the first event, or when more than a second
passed since the previous one.

## Delete records

`UndoKind.Delete` - pushed by Delete with a full `TransformSnapshot` list
(props, buildings - including under-construction ones - and surfaces).
Undo rebuilds every entity (below), redo deletes them again. Order matters:
the record is placed on the redo stack **before** recreation, so
`RemapHistoryEntity` can rewrite the old entity ids inside it (and in every
other record on both stacks) as each entity comes back - without the remap,
a second undo/redo cycle would reference dead entities.

Recreating a deleted building adds the `UnderConstruction` kick (sidewalk +
driveways regenerate) and schedules a delayed settle; recreating a building
sub-prop also calls `ForgetDeletedSubProp` so the session registry stops
re-deleting it (see
[buildings-and-surfaces.md](buildings-and-surfaces.md#deleted-sub-props-the-session-registry)).

## Recreating deleted props

`RecreateProp(snapshot)` creates an entity
directly from the prefab's `ObjectData.m_Archetype`, then set `PrefabRef`,
transform, elevation (value and `ElevationFlags`, so a prop that was raised
with flags 0 does not come back with a base stretched to the ground), tree
state, the snapshot's `PseudoRandomSeed` (so a deleted blue bench comes back
blue; a random seed is used only if the snapshot has none), custom colors via
`ApplyInstanceColors`, and the `Stack` range when the archetype has the
component.

Two placement quirks:

- `EntityManager.CreateEntity(archetype)` (the 1-arg overload) doesn't compile
  under the net48 toolchain (span types); the 3-arg
  `CreateEntity(archetype, 1, Allocator.Temp)` variant is used instead.
- Freshly created entities can stay invisible (batches never built) or get
  instantly hidden as overlapping. `BatchesUpdated` fixes the former; adding
  Anarchy's `PreventOverride` (when available) prevents the latter.

## Paste records

`UndoKind.Paste` - pushed at stamp time. The payload is the same
`PastedRecord` list the post-paste fix resolves (see
[clipboard-and-paste.md](clipboard-and-paste.md#post-paste-fix-up)); by the
time the user hits Ctrl+Z the records carry the actual entity ids the paste
created. Undo deletes exactly those entities - identical pre-existing props on
the same spot are untouched, because resolution claims at most one entity per
record.

Undo works inside paste mode too (it removes the last stamp and marks the
preview dirty so it rebuilds).

Redo of an undone paste recreates the pasted entities from the snapshots the
undo took just before deleting them (`SnapshotResolvedPasted` /
`SnapshotResolvedPastedAreas`), with the same remap discipline as delete
records. Stamp-time records also carry a pre-stamp exclusion set of
identical existing buildings in the paste bounds, so resolution can never
"adopt" a pre-existing twin and undo can never delete it.

## Network records

Road edges ride the same three record kinds with their own snapshots
(`NetEdgeSnapshot`): the full bezier curve, prefab, upgrade flags, both
node positions, per-end elevations, and the junction state of both nodes
(node upgrade flags plus marker sub-objects - roundabouts, traffic
lights, stop signs).

- **Delete undo** re-emits the pieces through the game's definition
  pipeline (the same road-course encoding paste uses) and re-welds them.
  Junction upgrades come back as zero-length node courses that carry the
  terrain-relative elevation (a course without it can win the node merge
  and ground an elevated junction); markers re-attach by position once
  the recreated node physically exists - they get their own frame window,
  because nodes are born a few frames after the edges.
- The game may **split** a recreated piece (tunnel portals, retaining
  walls), so when a recorded entity id is dead, redo deletes by geometry:
  every same-prefab piece lying wholly on the recorded curve, matched in
  xz **and height** - a stacked tunnel or bridge of the same road type is
  never a false match.
- Transform undo restores node positions and every affected curve;
  endpoint lateral offsets (lane alignment) are part of the curve and
  survive the round trip.
- Definitions emitted outside paste mode need a few frames of
  `ApplyMode.None` to survive (`KeepDefinitionsAlive`); every one of
  those frames also freezes the paste preview and clicks, so a stray
  click can never stamp an untracked duplicate.
- Undo/redo snapshots of *unresolved* paste records read the clipboard
  node tables only while the clipboard **generation** still matches the
  stamp - a later copy rebuilds the tables and stale indices would
  otherwise pick up a different clipboard's markers.
- **Attached ends.** A `PastedRecord` for a road edge carries
  `m_StartAttached` / `m_EndAttached` when the road end snap welded that
  end onto an existing node (see
  [networks.md](networks.md#attached-nodes-and-junction-upgrades)). The
  node belongs to the city, not to the stamp: the post-paste pass writes no
  clipboard junction flags or markers onto it, and the redo snapshot of an
  unresolved record leaves node upgrades and markers out for an attached
  end, so a redo cannot stamp a roundabout or traffic lights onto a junction
  that never had them.

## What is *not* undoable

Loading another city discards the whole history (`DiscardWorldBoundState`,
called from `OnGameLoadingComplete`): entity ids and recorded positions mean
something else in the new city, so an undo there could remove one of its own
buildings. The clipboard is kept - prefabs survive a load.

Blueprint file operations (save/delete/rename) and settings changes. Undo also
ends any live align session before applying (the session's geometry would be
stale after the world changed).
