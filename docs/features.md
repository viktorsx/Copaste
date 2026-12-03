# Copaste Feature Reference

The complete list of everything Copaste does, in one place. For a quick
overview and installation, see the [main README](../README.md); for how the
code works, see the rest of [docs/](README.md).

## Selection

- **Click** selects a single object (white ring on hover, blue when selected).
  Props the game hides from its own cursor ray (a parked-vehicle prop on a
  road) still take the click: the tool tests the ray against object bounds
  itself when the game's ray returns nothing.
- **Shift + click** adds or removes objects from the selection.
- **Marquee**: click on empty ground and drag a camera-aligned box; everything
  inside is selected with live highlight while dragging. Shift adds to the
  existing selection.
- **Ctrl+click** picks props buried inside other objects or buildings that a
  normal click cannot reach; repeated Ctrl+clicks on the same spot cycle
  through everything piled up there. Shift+Ctrl adds the pick to the selection.
- **Selection filters**: seven chips in the panel (Props, Trees, Decals,
  Surfaces, Buildings, Fences, Networks) decide what selection grabs. Any
  combination works. Right-click a chip to solo it; right-click the solo chip
  again to bring all filters back. Buildings, Fences and Networks are off by
  default, so the classic prop workflow is untouched until you opt in.
- **Building elements** switch: when on, selection also reaches things owned
  by buildings - their props, trees, decals and lot surfaces, each still
  following its filter chip. When off, nothing building-owned can be selected,
  not even by click. Vehicles, citizens and the structural parts of roads
  (bridge supports, pylons) are never selectable.
- **Type filter (T or the funnel button)**: press T on a hovered or selected
  object, or click the small funnel at the right end of the prop name row in
  the panel header, to lock the marquee to that exact prefab type; clicking
  another object switches the filter to its type, pressing T (or the funnel)
  again clears it. The funnel is lit while the filter is on and the name row
  then reads "Only: <type>". Works for trees and surfaces too.
- **Selected props list**: selections of 2 to 50 objects get a paged list in
  the panel header, under the prop name row, showing every object by name.
  Hovering a row rings that object in
  the world; clicking a row keeps only it selected. Long names trim with an
  ellipsis and show in full on hover.
- Selection is capped at 1000 objects to keep the game responsive.

## Clipboard and paste

- **Copy (Ctrl+C)** stores the selection with relative positions, rotations,
  heights above terrain, color variations and custom colors. The selection
  flashes for a moment, the game's select sound plays, and the
  Clipboard counter in the panel reads "Copied" for two seconds.
- **Paste (Ctrl+V)** enters paste mode: the group follows the mouse as a ghost
  preview showing real colors. Click stamps a copy; keep clicking to stamp
  more. A quick right-click steps back out.
- **Instant paste**: with "Paste right after Copy" on (Options, General,
  Behavior, or the Instant paste switch at the end of the Clipboard card;
  off by default), Copy puts the copy on the cursor at once and a click
  places it, with no separate Paste step.
- **Paste in place (Ctrl+Shift+V or the In place button)**: the copy appears
  exactly where it was copied from and does not follow the mouse. Ctrl+arrows
  move it, a left click places it and returns to selection, a right click
  cancels. The button is shown while Instant paste is off and is enabled
  when the clipboard was copied from the map rather than loaded from a
  blueprint.
- **Raised props keep their look**: a prop that was lifted into the air is
  copied with its elevation flags and stack range, so the copy looks the same
  in the preview, after placing, through undo and redo, and in blueprints.
  The ghost preview shows the source look (color variation, custom colors,
  elevation, stack) in the same frame it appears, also while the mouse moves.
- **Paste look**: with "Original" (default), pasted props keep the source's
  color variation and any custom color from the game's Customization tab - a
  blue bench stays blue. With "Random", the game rolls new variations per
  stamp. For buildings, "Original" also reproduces the source lot exactly
  (see Buildings below).
- **Paste height**: with "Follow terrain" (default), every pasted prop keeps
  its own height above the ground under it, so a group bends with a slope.
  With "Keep shape", the group is pasted rigid, exactly as copied, which is
  what a walkway or an overpass built from props needs. Fences follow the
  same switch; roads are always rigid.
- **Snap buildings to roads**: with the switch on (end of the Clipboard card,
  visible while the Buildings chip is on), a pasted building glides along the
  nearest road and faces it exactly like hand plopping; the rest of the group
  follows. Turn it off for free placement.
- **Snap road ends**: with the switch on (end of the Clipboard card, visible
  while the Networks chip is on, on by default), a free end of a pasted road
  jumps onto a nearby existing junction or dead end and the stamp connects it
  to that node. The range is half the width of each road plus 8 m, the same
  rule the game's road tool uses; a circle marks the target node in the
  preview. The pasted road keeps the direction it was copied with, so a
  one-way road joined against the flow shows the game's usual dead-end icons.
- **Placement errors ignored while pasting**: overlaps and collisions are
  ignored while pasting (toggleable in Options). When the Anarchy mod is
  installed, pasted props are also protected from being hidden by the game.
- **Clear** button next to the Clipboard counter empties the clipboard.

## Buildings

Available since 1.1.0, behind the Buildings filter chip.

- **Move** buildings by dragging - driveways, sidewalks, purchased upgrades
  and attached props travel along as one piece, and the game reconnects
  everything to the road automatically.
- **Rotate** with right-drag (Alt snaps to 45 degrees), nudge with
  Ctrl+arrows, spin is skipped for buildings.
- **Relocate (Tab or panel button)**: the selected buildings follow the
  cursor with live road snapping, exactly like plopping a new one. Several
  buildings move as one group, and the road snap turns the first one to face
  the road. Click places them, Tab, right-click or Escape cancels and puts
  them back.
- **Height tools** work on buildings: PgUp/PgDn move the whole lot, End drops
  it to the surrounding terrain, Align height levels it with a reference
  object, Align rotation turns a movable building to a reference object's
  angle or to the direction of a road.
- **Copy and paste** whole groups of buildings. Pasted buildings finish
  construction at once, even while the game is paused, and come complete
  with sidewalks, driveways, road connection and attached props, so they can
  be moved right away. With Paste look "Original", the copy's lot surfaces are
  exact copies of the source's - same paths, same front walkway, and surfaces
  you deleted on the original stay deleted on the copy.
- **Delete** works like the game's bulldozer, with undo: the building is
  rebuilt complete with its lot. It comes back as a fresh building though -
  residents and workers are not simulated back.
- Buildings under construction can be deleted (with undo) but not moved.
- **Rearranged and deleted building props stick**: a bench you moved across
  the yard keeps its spot, and a prop you deleted stays deleted for the whole
  session, even when the building is moved or relocated.
- **Lot decoration surfaces**: some lot clutter (clotheslines and similar) is
  respawned randomly by the game and cannot be removed piece by piece. The
  supported way is deleting its decoration surface (Building elements +
  Surfaces filters on): the clutter goes with it, permanently, and nothing is
  written into your save.

## Painted surfaces

- Select surfaces by click or marquee (polygon outline shows what is
  selected), behind the Surfaces filter chip.
- Surfaces move, nudge and rotate together with the group, copy and paste
  with it, and delete with undo. Pasted and repainted surfaces stay fully
  editable with the game's own surface tool.
- Building-owned lot surfaces can be selected and deleted (with undo) behind
  the Building elements switch; they never move individually - the building
  moves them as part of its lot.

## Fences

- Standalone fences and hedges (the kind drawn along a line) are selectable
  behind the **Fences** filter chip (off by default): click near one or catch
  it with box select; the selection shows as a line along the curve.
- Fences move, nudge and rotate with the group and follow the terrain;
  chained fences stay connected - moving one link stretches its neighbor so
  the joint never opens. Dragging the fence body moves the whole fence;
  bending goes through the blue circle at the middle of its curve (see Curve
  bending).
- Copy/paste works with the usual ghost preview, keeps the fence's look, and
  blueprints store fences alongside everything else.
- Delete removes the fence (shared chain joints survive while another link
  still uses them) and undo restores it, reattached to its chain.
- Fences owned by buildings are intentionally not selectable - the building
  manages those.
- Height tools work on fences too: PgUp/PgDn raise and lower them (they hold
  the height on their own), End drops them back onto the terrain.
- The fences of the game's own fence tool (game version 1.7) sit under the
  same chip. They are small networks, so they behave like road segments:
  click a segment or a joint, move it, bend it with the curve handles, copy
  and paste it (pasted ends connect to other fences), delete it with undo.
  Copies keep the fence colour with Paste look Original; Random gives them
  the fence's default colour. Blueprints store the colour too.

## Networks

- Road, path and track **nodes and segments** are selectable behind the
  **Networks** filter chip (off by default): a click prefers the node when
  you aim at a junction, otherwise picks the segment; box select takes
  nodes inside the box and any segment whose curve touches the box.
- A selected segment carries both of its nodes, junction curves stay smooth
  (connected roads stretch to follow with their curvature preserved),
  pillars travel along, and the game reconnects buildings, lanes and
  traffic on its own. Hovering shows a white outline of what a click would
  pick; selected segments outline their real left and right edges.
- **Copy and paste**: selected segments go to the clipboard with their
  upgrades (tree rows, wide sidewalks...) and their junction state - 
  roundabouts, traffic lights and stop signs come along. Paste shows the
  game's ghost preview, pasted pieces weld into a network, form
  intersections with existing roads and get their junction state rebuilt,
  and blueprints store road segments and junctions too.
- **Grab zones on a single segment**: with exactly one segment selected,
  pressing within 2.5 m of its centre line bends the curve, pressing
  anywhere else across the carriageway moves the whole segment with both of
  its nodes. The centre line is drawn thicker while the segment is alone in
  the selection and hidden while a handle is dragged.
- Height tools: PgUp/PgDn raise and lower selected nodes and segments
  (half-attached roads become ramps), End means "elevation zero" and drops
  them exactly by their lift, Align height levels them with a clicked prop,
  node, segment or fence.
- **Delete** removes selected segments the way the bulldozer would; a
  selected node takes its connecting roads with it, and nodes left
  without roads disappear too. Undo rebuilds the piece welded together,
  upgrades included.
- **Tap Alt to straighten**: a selected middle node (or a run of them)
  snaps onto the straight line between its two neighbors and the road
  through it straightens out - junctions and dead ends stay put. Alt
  still works as a modifier: only a clean press-and-release triggers it.
- **Alt + drag a single selected node** slides it along a straight line: a
  middle node snaps onto the line between its two neighbors and rides
  it, an end node rides the extension of the road's own direction - 
  release Alt mid-drag to move freely again.
- **Lane alignment triangle**: with exactly one segment selected, a small
  triangle sits next to each qualifying joint. Clicking it cycles the
  joint through center → left → right alignment - on a lane-count
  transition the through lanes line up exactly (the classic exit look).
  On streets with sidewalks the targets come from the real driving lanes;
  on highway-style roads the roadway edges align.
- **Underground mode (U or the panel button)**: the view switches to the
  game's underground look and selection - click and box alike - reaches
  only what is below ground (metro, tunnels), so a box over a tunnel can
  never grab the surface above it, and vice versa. Copy/paste and undo
  work the same in both worlds.
- Undo/redo restore node positions, every affected curve and elevation.
- Deliberately out of scope: drawing networks from scratch (the road
  tools exist), and power lines and pipes.

## Curve bending

- Select **exactly one** fence or road segment and grab handles appear:
  white end handles on the curve, and amber control points beside it, each
  tied to its end by a thin line. A click first **selects** a handle (it
  turns green) - dragging starts only on a handle that is already selected,
  so a plain click can never bend the road. Dragging a control point moves
  it one-to-one and reshapes that half of the curve; dragging an end moves
  the whole curve shape-locked (a fence end also re-links its chained
  neighbor, a road end keeps its junction updated live).
- **Grab the curve itself (roads)**: press along the selected segment's
  centre line (within 2.5 m of its axis) and pull - the curve bends right
  under the cursor, and the movement is shared between both control points
  in proportion to their influence at that point, so the shape follows
  smoothly instead of whipping. The same two-step rule applies: the first
  click only marks the point (drawn green), the second press drags. A press
  farther out, anywhere across the carriageway, moves the whole segment
  instead.
- **Fence middle circle**: a selected fence shows a blue circle at the
  middle of its curve. Clicking it arms the green bend point (the blue
  circle hides); while the point is armed, dragging anywhere on the fence
  bends it. Clicking the green point again without moving disarms it, and
  without the point, dragging the fence body moves the whole fence.
- A handle drag records its undo step on the first real mouse movement, so
  a plain click on a handle or a point leaves no empty undo step.
- While dragging a middle handle, an amber guide on the chord aligns just
  that handle, and a violet circle at the chord's center straightens the
  whole segment - as a preview: leave the circle without releasing and the
  bent shape comes back.
- The selected (green) handle answers PgUp/PgDn: they move exactly that
  point - the way to make a sloped fence or a raised arc. Hand-made arcs
  survive later endpoint moves.
- Undo restores the whole curve exactly.

## Editing

- **Move**: drag any selected object and the whole selection follows the
  mouse, layout and heights preserved.
- **Group rotation**: hold the right mouse button and drag to rotate the
  selection (or the paste preview) around its center; hold **Alt** while
  dragging to snap to the angle typed in the **Rotate by** field (45 degrees
  when the field is empty). The **; and '** keys turn it steadily while held
  (60 degrees per second), **Ctrl + ; / '** slowly (10 degrees per second)
  for exact placement. The panel's left and right buttons rotate by the
  Rotate by angle too, so any angle can be applied exactly.
- **Align rotation (Shift+Home or the Rotation button)**: click a reference
  object and every selected prop or movable building turns in place to its
  angle, as one undo step. The button needs props or movable buildings in
  the selection.
- **Alt + drag**: pulls a single object out of the selection and moves only
  it - the rest stays put. Handy for nudging one prop of a group into place.
- **Alt + mouse wheel**: spins every selected object around its own axis, 15
  degrees per notch - great after a Line align to vary the facing.
- **Height**: PgUp/PgDn raise and lower the selection by 0.5 m (hold for
  continuous), Ctrl+PgUp/PgDn by 10 cm (held, a slow glide at 0.5 m per
  second); Ctrl+click on the panel's raise and lower buttons takes the same
  10 cm step. End drops the selection back to the terrain, Home arms height
  picking - the next object you click sets the height for the whole
  selection.
- **Nudge**: Ctrl+arrows fine-position the selection relative to the camera.
  Ctrl is the precision modifier everywhere in the tool; Shift is not used
  for fine steps.
- **Undo (Ctrl+Z)**: reverts the last action - move, rotate, align, height,
  nudge, delete, paste or relocate - up to 32 steps. Deleted trees come back
  with their growth stage and colors.
- **Redo (Ctrl+Y)**: re-applies the last undone action, deletes and pastes
  included.
- **Align: Line** turns a messy selection into a straight row with equal gaps
  and uniform rotation. **To prop** does the same anchored to a reference
  prop you click. **Circle** arranges the selection evenly on a circle.
  While an align button is lit, [ and ] keys or the panel stepper resize the
  layout live; the gap can be typed in exact meters.
- **Delete (Del)** removes the whole selection at once.

## Controls

Every mouse input, keyboard shortcut and panel control is listed with an
explanation in [commands.md](commands.md). All keyboard shortcuts are
rebindable in Options.

## Blueprints

- **Save** stores the current selection to disk as a text file; blueprints
  work in any city and any save, colors and buildings included - a blueprint
  can hold a whole mini neighborhood.
- Managed from the panel: paged list, load by click (starts pasting
  immediately), inline rename, delete.
- Files live in `...\Colossal Order\Cities Skylines II\ModsData\Copaste\Blueprints\`
  and can be renamed, deleted or shared freely. Objects from missing mods and
  assets are skipped on load; files from older Copaste versions still load.

## Panel

- A top-left toolbar button toggles the tool; the panel is draggable by its
  header and remembers its position between sessions.
- The header is always visible: the Selected and Clipboard counters (the
  latter reads "Copied" for two seconds after a Copy), Clear, the
  Underground button while the Networks chip is on, the selected prop's name
  row with a small funnel button at its right end that toggles the type
  filter (lit while the filter is on; the row then reads "Only: <type>" and
  stays even with nothing selected), and under that the Selected props list
  for selections of 2 to 50 objects. The how-to hint lives in the logo's
  tooltip - hover the Copaste logo in the header.
- Cards: Selection (filter chips and the Building elements switch),
  Clipboard (Copy, Paste, In place, Paste look, Paste height, Instant paste,
  Snap buildings to roads, Snap road ends), Edit (Undo, Redo, Relocate,
  Delete), Align to object (Ground, Height, Rotation, Rotate by with the
  rotate, raise and lower buttons, the Align props row with its gap stepper)
  and Blueprints (Save and the list). Every card folds and unfolds by
  clicking its title; a small dot before the title glows green while the
  card is open and is grey when folded, and the fold state is remembered
  between sessions.
- If the mod's code did not load, the panel shows a notice after four
  seconds instead of staying silent.
- The **?** button in the header swaps the panel body for a list of every
  gesture and key the tool understands, grouped into Selection, Paste,
  Edit, Roads & fences and Panel. Click it again to get the tool back; the
  list also closes when the tool is turned off.
- The look is configurable in Options: a **Vanilla theme** renders the
  panel inside the game's own panel chrome, **Panel size** scales the
  whole panel (80-125%), and a separate **Text size** (90-130%) grows
  the lettering without changing the layout.

## Input and languages

- **Every hotkey is rebindable** in Options → Copaste → Key bindings,
  grouped by purpose (Tool, Clipboard, Editing, Nudge, Align). The list
  includes Raise fine / Lower fine (Ctrl+PgUp / Ctrl+PgDn), Rotate left fine
  / right fine (Ctrl+; / Ctrl+'), Align rotation (Shift+Home) and Paste in
  place (Ctrl+Shift+V). Rotate keys default to ; and ' because the game uses
  . for photo mode; keys already rebound in Options stay.
- Both the Options screen and the in-game panel are localized in **English,
  German, French, Serbian, Simplified Chinese, Japanese and Russian** - by
  default the mod follows the game language and falls back to English, and
  a **Mod language** option pins the mod to a language of its own,
  independent of the game's.
- The three safety limits (selection size, selection outlines, the Selected
  props list) are sliders in Options → General for stronger machines.

## Safety

- **Save-game safe**: Copaste writes only the game's own vanilla components
  and stores no custom data in your save file. A city touched by Copaste
  loads identically with or without the mod, and unsubscribing leaves
  nothing behind. Undo history and session data live in memory only.
- The tool guards its own update loop: an unexpected error disables the
  current action instead of crashing the game.
- Selection and overlay limits (1000 objects, 400 selection circles) keep
  performance stable in dense areas.
