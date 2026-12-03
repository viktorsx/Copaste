# Fences, Networks & Curve Editing

Four partials implement everything behind the **Fences** and **Networks**
filter chips: `CopasteToolSystem.Fences.cs` (standalone fences),
`CopasteToolSystem.Networks.cs` (roads, paths, tracks),
`CopasteToolSystem.NetSnap.cs` (snapping a pasted road's open end onto an
existing node) and `CopasteToolSystem.Bending.cs` +
`CopasteToolSystem.LaneAlign.cs` (curve handles and lane alignment).
User-facing behavior is in [features.md](features.md); this page is the how.

## Fence anatomy

A placed fence is two invisible "container" nodes plus a container edge
(`Game.Net.Edge` + `Curve` + `Game.Tools.EditorContainer{m_Prefab =
NetLanePrefab}` + `PseudoRandomSeed`); the visible geometry is generated
lanes owned by that edge. Moving or bending a fence is a direct rewrite of
the curve and node positions plus `Updated` - the game regenerates the
lanes. Chained fences share a container node, so a moved link stretches its
neighbor's curve end to keep the joint closed.

### Net fences (game version 1.7)

The fences of the game's own fence tool are not containers but ordinary
networks on `Game.Net.Layer.NetFence`. They share the road code path
(selection, transforms, curve handles, copy and paste, undo, blueprints)
and differ only in which chip admits them: `NetChipAllows` lets road layers
through under **Networks** and `NetFence` under **Fences**, and turning a
chip off drops only its own kind from the selection. Pasted ends connect
through `NetUtils.CanConnect`, so a fence snaps to fences and never to a
road. Lane alignment does not apply to them.

## Network selection & transforms

Selection units are **nodes and edges**. A click prefers the node within
its own radius (min 6 m), otherwise the nearest edge by curve distance;
comparisons run in the xz plane with a small penalty per height difference
so bridges and tunnels stay pickable. Marquee takes nodes in the box and
edges whose sampled curve touches it.

Every gesture builds a "moving node set" (selected nodes + both nodes of
selected edges) and transforms it as one rigid piece:

- Nodes move with terrain-relative height preserved; **neighbor edges**
  (one node moving, the other anchored) move only the moving end, and
  their control points re-interpolate per-axis so curvature is preserved.
- **Endpoint offsets survive node moves**: a curve end legitimately does
  NOT have to sit on its node - the lateral end-to-node offset *is* lane
  alignment. Node transforms therefore re-derive each end as
  `end' = node' + rot*(end − node)` instead of snapping ends onto nodes;
  height-only operations shift the end's y alone.
- Pillars are node sub-objects and travel with their node; buildings,
  lanes and traffic reconnect through the game's own `Updated` machinery.

### Grab zones of a single segment

When exactly one road segment is selected and nothing else, the press
location decides between bending and moving. `TryBeginHandleDrag` runs
first: a press within `kCurveGrabRadius` (2.5 m) of the centre line, away
from the ends (parameter 0.12 to 0.88), is the curve-body grab that bends
the segment (see the handles section). Outside that strip
`TryGrabSelection` accepts a press anywhere within half the road width plus
1 m (`GetNetHalfWidth` from the prefab's `NetGeometryData.m_DefaultWidth`,
never below the 2.5 m pick threshold) and starts the ordinary move drag,
which carries the whole segment with both nodes (`BuildMovingNodeSet`).
`DrawNetworkOverlays` makes the difference visible: the centre line is drawn
thicker (0.3 instead of 0.2) when the segment is alone in the selection, and
not at all while a handle is being dragged.

Fences have no width, so their body is not a bend target anywhere: the
fixed middle handle described under curve handles is the only bend grip,
and a press elsewhere on the fence falls through to `TryGrabSelection`
(within `kLanePickThreshold`) and moves the whole fence.

## Road copy → paste: the welding pipeline

Copying stores, per edge: the prefab, the **untouched** bezier curve
(centroid-relative, per-point heights above the source centroid terrain),
`Upgraded` flags, and indices into a **clipboard node table** - one entry
per source junction node (offset + height + node upgrade flags + node
prefab). Junction sub-object **markers** (roundabouts, manual traffic
lights, stop signs - prefabs whose `NetObjectData.m_CompositionFlags`
intersects `CompositionFlags.nodeMask`) are captured per node too.

Paste emits one `NetCourse` per edge through the game's definition
pipeline. The rules that make welding work:

1. **Curves are pasted bit-identical** (same shape, new anchor): the
   game's node-welding compares positions **bitwise**, so all courses that
   should share a junction must present the exact same point.
2. That shared point goes ONLY into `CoursePos.m_Position` of the course
   ends (from the node table) - the curve itself is never bent toward the
   node. Bending it was the historical "lanes re-centered" bug: ends
   often sit beside the node on purpose (lane alignment, trimmed
   roundabout approaches).
3. Courses carry `DisableMerge` on both ends - welding does not need the
   merge machinery, and letting courses into the game's overlap handling
   visibly reshaped parallel carriageways.
4. Node upgrade flags ride **zero-length courses** at the node point
   (start == end skips edge generation; the flags OR into the node), with
   terrain-relative elevation set - an elevation-less course can win the
   node merge and ground an elevated junction.
5. Markers re-attach after the paste resolves, via
   `CreationDefinition{m_Attached = node, Permanent|Attach}` +
   `ObjectDefinition` - the vanilla way junction markers are placed. The
   node is settled again a few frames later because markers are born
   after the roads.
6. Every road course carries `CreationFlags.SubElevation`, like the courses
   the game's own road tool emits. Only with it does the course splitter read
   the course elevation and divide an elevated course at pylon spacing
   instead of like a ground road. The elevated build flag itself is derived
   from the source edge's composition (`CaptureNetUpgrade`) and rides in the
   upgrade flags, because the game decides "elevated" from the curve and the
   terrain on its own and strips that flag from the finished edge.
7. Edges built from a prefab pattern (a suspension bridge: approach, span,
   span, approach, each carrying `Game.Net.Fixed`) are copied as the **one
   course** they were cut from. `MergeFixedChains` walks the chain, rebuilds
   the parent curve exactly (the pieces are sub-curves of one cubic, and the
   parameter follows from the chain length), or fits one least-squares cubic
   when the chain was bent by moving nodes, and stores a single course. The
   game then divides the copy as it divided the original. Undo and redo do
   the same over snapshots (`MergeSnapshotChains`). A chain no single curve
   can follow within 12 m stays piece by piece, and the game divides every
   piece again.
8. An end that the road end snap attached to an existing node (below)
   carries that node in `CoursePos.m_Entity`, with `m_SplitPosition = 0`
   and `m_Position` equal to the node's position. This is what the game's
   own road tool writes when a control point snaps onto a node:
   `GenerateNodesSystem` reuses the node by entity instead of creating one,
   and `GenerateEdgesSystem` connects the new edge to it. The curve is not
   touched (rule 2 still holds), and no zero-length upgrade course is
   emitted for an attached index.

Heights are **rigid**: one terrain reference at copy (source centroid) and
one at paste (anchor); bridge/tunnel elevation is recomputed against the
destination terrain, so the pasted piece keeps its shape instead of
draping over the new ground.

Undo/redo for all of this is described in [undo.md](undo.md#network-records).

## Road end snap (NetSnap.cs)

Pasted segments weld to each other through the clipboard node table, but a
copy's end never met an existing node: the game finds a node by a bitwise
identical position, and an existing node is never on one. The snap closes
that gap in two steps, the group move and the attach.

**Open ends.** `ResetNetEndSnap` lists the clipboard node indices
referenced by exactly one clipboard edge (`m_OpenEndNodeIndices`). It runs
on `EnterPasteMode`, after every clipboard change and after a blueprint load
in paste mode (`RefreshPastePreview`).

**Search.** `ApplyNetEndSnap` runs in the paste loop after the building
road snap and is skipped while that one is engaged, when the hidden
`RoadEndSnapPaste` option is off, or while the paste anchor is locked. For
each open end it asks `TryFindNetEndTarget` for the nearest node in the net
quad tree that passes `IsSelectableNetNode`, `MatchesUndergroundMode` and a
layer check (`Game.Net.NetUtils.CanConnect` between the edge prefab's
`NetData` and the node prefab's `NetData`, so a road attaches to a road, a
path to a path, a track to a track). The range is the game's own: half the
pasted road's width plus half the width of the node's road plus 8 m
(`kNetEndSnapExtra`, the road tool's snap distance). The nearest (end, node)
pair over all open ends wins.

**Sticky pair.** The game's preview hides the existing node as soon as a
course attaches to it, so a fresh tree search on the next frame could miss
it, the snap would release and the ghost would jump. The winning pair is
therefore kept (`m_NetEndStickyNode` / `m_NetEndStickyIndex`) and tested
directly by entity while the end stays within the range plus a 4 m margin
(`kNetEndStickyMargin`); only when it leaves does the search run again.

**Anchor.** The new anchor is the node position minus that node index's
clipboard offset, with terrain height sampled there. It is computed from the
node and the offset only, never from the cursor, so the value is identical
every frame the pair holds and the paste loop's `m_LastAnchor` comparison
does not re-emit the preview. `m_NetEndAttach` maps the clipboard node index
to the node entity; after the group has moved, every other open end that
lands within 0.75 m (`kNetEndAttachTolerance`) of a different node is
attached too. `CreateNetworkDefinitions` reads the map through
`TryGetNetEndAttach` (welding rule 8 above). A pasted road keeps the
direction it was copied with; one-way roads are not flipped to match the
node they attach to.

### Attached nodes and junction upgrades

A stamp must never write the clipboard's junction state onto somebody
else's junction. `PastedRecord` carries `m_StartAttached` / `m_EndAttached`,
and the click snapshots the attached node set (`SnapshotNetEndAttachForStamp`
into `m_StampAttachedNodes`) because the paste loop refills `m_NetEndAttach`
every frame while the post-paste window lasts ten more. In that window
`ApplyPastedNetNodeUpgradeAt` returns early for an attached side and
`ApplyPastedNetNodeUpgrade` for any node in the stamp set, so neither
clipboard node flags nor roundabout and traffic-light markers reach the
existing node. The redo snapshot for records that never resolved
(`SnapshotResolvedPastedNetEdges`) likewise leaves node upgrades and markers
out for attached ends. With the gesture log on, the resolved edge is logged
with both node entities and whether each is an attached node.

## Curve handles (Bending.cs)

With exactly one fence or road segment selected, four handles appear: two
end handles on `a` and `d`, and two control-point handles at `b` and `c`
off the curve, each tied to its end by a thin line. Interaction is
**two-step**: the first click
only selects a handle (sticky, drawn green - PgUp/PgDn act on it), and a
drag starts only when the press lands on the already-selected handle, so
click jitter can never bend a road. Picks and drags both project the
cursor onto the horizontal plane at the handle's height - a raw terrain
hit lands tens of meters behind an elevated handle (parallax).

The undo record for a handle drag is not pushed at the press. The press
sets `m_HandleUndoPending` and remembers the mouse position
(`m_HandleDragMouse`); `UpdateHandleDrag` pushes `PushTransformUndo` on the
first frame the mouse has moved at least 3 px and only then starts writing
the curve. A press and release without movement (selecting or deselecting
a point) leaves no record.

**The fence middle handle.** A fence has no width, so its body cannot be a
bend target along its whole length without taking the move gesture away.
Instead the body grab of a fence is a fixed handle at the curve midpoint
(t = 0.5) with radius `kLaneMidGrabRadius` (2.2 m), drawn as a blue circle
(`kLaneMidHandleColor`) whenever no handle is being dragged and the body
point is not armed. The two-step rule applies: pressing the circle arms the
sticky body point (green), and while armed any press within
`kLanePickThreshold` of the fence starts the bend drag, so the whole trunk
bends from its midpoint. A click without movement on the armed point
disarms it (`EndHandleDrag` sees `m_HandleUndoPending` still set and clears
the sticky handle), and with no armed point a press on the body falls
through to `TryGrabSelection` and moves the whole fence. For roads the body
grab stays the 2.5 m strip along the axis described below; the two gestures
share the index `kCurveHandleIndex`.

Moving an end keeps the shape: the control points are carried as
*offsets from the chord* at 1/3 and 2/3, rotated and scaled with the chord
(`RotateAndScale`), so manual arcs survive endpoint moves and a turn past
90° no longer mirrors the bend. Chord proportions were the earlier model
and were dropped: on a near-degenerate axis they exploded and flattened
hand-raised arcs. Mid-handle drags move the control point one-to-one, with
snap guides for straightening one half or the whole segment. The
*curve-body* grab (`kCurveHandleIndex`, within `kCurveGrabRadius` of the
axis) is what solves both control points so the curve passes through the
cursor: the required shift is split between `b` and `c` by their basis
weights at the grab parameter, and the grab is relative to the click point
so the curve never jumps to the cursor.

## Lane alignment (LaneAlign.cs)

With one road segment selected, a triangle sits beside each qualifying
joint (a node with exactly two real arms). Net fences have no lanes and get
no triangles. Clicking cycles the joint
center → left → right:

- Targets come from the **composition's lane layout**
  (`NetCompositionLane`), not the live lane entities - the live sub-lane
  buffer briefly holds duplicate lane sets after every change and the
  measurements drifted. A live mid-edge measurement is kept only to
  orient the composition's axis sign, and as fallback.
- Roads **without pedestrian lanes** (highways, rural roads) use half the
  prefab-width difference instead - no sidewalks means total width IS the
  roadway, and edge-flush is exact there.
- The measuring/apply axis is anchored to the **wide** edge (alignment
  never moves it), so repeated clicks are idempotent; the narrow edge's
  travel direction only decides which side is "left".
- The shift moves the curve end **and its adjacent control point** by the
  same vector, keeping the joint tangent parallel to the through road - 
  moving the end alone kinked the lane line right at the node.
- Equal lane layouts fall back to a quarter-roadway side-step preset.

## Straighten & slide

- **Tap Alt** puts every selected middle node (chains supported) onto the
  straight 3D line between its two anchors (first junction/dead end on
  each side), preserving spacing along the polyline, and flattens every
  chain edge - anchor edges included - into straight lines. Alt is also a
  modifier for other gestures, so the tap is edge-triggered: press arms,
  any click/wheel/other key disarms, clean release fires.
- **Alt during a node drag** slides the node along a line instead of
  following the cursor: a two-arm node projects onto the segment between
  its neighbors (clamped 1.5 m off each), an end node onto the extension
  of the line through the next two nodes - dragging the end of a crooked
  road straightens its last segment into the road's continuation.

## Underground mode

`UndergroundMode` (U key or the panel button) sets the tool's
`requireUnderground`, which flips the game into the underground view (the
bulldozer's mechanism). The tool deliberately does not report
`allowUnderground`: a tool that does also receives the game's Enter and
Exit Underground Mode shortcuts, PageDown and PageUp by default, which are
the mod's Raise and Lower keys. The game therefore draws its own toolbar
toggle disabled while Copaste is active. Picking and marquee require
`MatchesUndergroundMode`: the candidate's position must be below terrain
(−1.5 m) exactly when the mode is on - for networks, props, buildings,
fences and surfaces alike. Copy/paste/undo are mode-agnostic.

## Gotchas

- Never bend a pasted course toward its junction: the shared point
  belongs in `CoursePos.m_Position` only. Bending the curve re-centers
  lane transitions (see the welding rules above).
- Zero-length node courses MUST carry elevation, or elevated junctions
  lose their `Elevation` on merge.
- The live sub-lane buffer of an edge is unreliable right after an edit:
  it can hold two full lane generations (neither `Deleted` nor `Temp`)
  with centimeter-level disagreement. Measure lane layout from
  `NetCompositionLane` instead.
- Marker attach definitions and recreated-road definitions need
  `KeepDefinitionsAlive` (a few frames of `ApplyMode.None`) or the
  tool's own per-frame `Clear` kills them before the game consumes them;
  every kept frame must also freeze paste preview/clicks.
- Deleting network pieces by geometry must compare **height** as well as
  xz - tunnels and bridges of the same prefab stack directly under/over
  surface roads.
- An existing node a pasted end attached to is not the paste's node: no
  clipboard upgrade flags, no markers, no zero-length course for it. The
  attached flags on the record and the stamp-time node set are what keep
  the post-paste pass and redo honest about that.
- The road end snap anchor must come from the node and the clipboard
  offset only. Mixing the cursor in makes the anchor differ every frame,
  and the paste loop would rebuild the ghost on every one of them.
