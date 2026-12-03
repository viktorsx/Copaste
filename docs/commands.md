# Copaste Commands & Controls

Every input and panel control in one place. Keyboard defaults are shown;
every keyboard shortcut is rebindable in Options → Copaste → Key bindings.
For what the features do in depth, see [features.md](features.md).

## Mouse

| **Input** | What it does |
|---|---|
| **Left click on an object** | Selects it (white ring on hover, blue when selected) |
| **Left click on empty ground** | Clears the selection |
| **Shift + left click** | Adds the object to the selection, or removes it if already selected |
| **Ctrl + left click** | Picks props buried inside other objects or buildings that a normal click cannot reach; clicking the same spot again cycles through everything piled up there. Shift+Ctrl adds the pick to the selection instead of replacing it |
| **Left click on empty ground + drag** | Marquee: a camera-aligned box selects everything inside, filtered by the Selection chips. Shift adds to the existing selection |
| **Left click on a selected object + drag** | Moves the whole selection; layout and heights are preserved |
| **Alt + left click on an object + drag** | Moves only that one object, the rest of the selection stays put |
| **Hold right mouse button + drag** | Rotates the selection (or the paste preview) around its center; hold Alt to snap to the angle typed in the panel's Rotate by field (45 degrees when the field is empty) |
| **Alt + mouse wheel** | Spins every selected object around its own axis, 15 degrees per notch |
| **Click a curve handle** (one fence/road segment selected) | First click selects the handle (green); dragging the already-selected handle bends the curve or moves its end. PgUp/PgDn move the selected point. The undo step is recorded on the first real mouse movement, so a plain click leaves nothing to undo |
| **Press on a road segment** (one segment selected) | Within 2.5 m of the centre line: marks a point on the curve (green); a second press there drags it and bends the whole segment under the cursor. Anywhere else across the carriageway: moves the whole segment with both of its nodes. The centre line is drawn thicker while the segment is alone in the selection and hidden while a handle is dragged |
| **Click the blue circle at a fence's middle** (one fence selected) | Arms the green bend point (the blue circle hides). While armed, dragging anywhere on the fence bends it; clicking the green point again without moving disarms it. Without the point, dragging the fence body moves the whole fence |
| **Click the lane-align triangle** (one road segment selected) | Cycles the joint's lane alignment: center → left → right |
| **Alt + drag a selected road node** | Slides the node along the line between its neighbors; an end node slides along the road's own direction |
| **Alt + drag a fence end handle** | Slides the joint along the line between its two neighboring links; the chain's outer end slides along its own link's direction, extending or shortening the fence without bending it |
| **Quick right click** | Steps back: cancels paste mode, pick modes and relocate, or exits the tool |

## Keyboard (defaults)

| **Key** | Command | What it does |
|---|---|---|
| **Ctrl+Shift+C** | Toggle tool | Turns Copaste on or off (same as the toolbar button) |
| **Ctrl+C** | Copy | Copies the selection to the clipboard with layout, heights and colors |
| **Ctrl+V** | Paste | Enters paste mode: a ghost preview follows the mouse, each left click stamps a copy |
| **Ctrl+Shift+V** | Paste in place | The copy appears exactly where it was copied from and does not follow the mouse; Ctrl+arrows move it, left click places it and returns to selection, right click cancels. Works only with a clipboard copied from the map, not one loaded from a blueprint |
| **Ctrl+Z** | Undo | Reverts the last action (move, rotate, align, height, nudge, delete, paste, relocate), up to 32 steps |
| **Ctrl+Y** | Redo | Re-applies the last undone action, deletes and pastes included |
| **Tab** | Relocate | The selected buildings follow the cursor as one group and the first one snaps to the road; click places them, Tab, right click or Escape puts them back (needs only finished, movable buildings in the selection) |
| **Del** | Delete | Removes the whole selection at once, undo brings everything back. Refused above 500 objects (error sound) - a removal that large in one frame can crash the game; delete in parts |
| **PgUp / PgDn** | Raise / Lower | Moves the selection (or the paste preview) up and down, 0.5 m per tap; hold for continuous movement |
| **Ctrl+PgUp / Ctrl+PgDn** | Raise / Lower (fine) | The same in 10 cm steps; held, it glides slowly (0.5 m per second) |
| **; and '** | Rotate left / right | Turns the selection (or the paste preview) around its center while held, 60 degrees per second. One undo step per press-and-release |
| **Ctrl+; / Ctrl+'** | Rotate left / right (fine) | The same, slowly: 10 degrees per second, for exact placement |
| **End** | Align ground | Drops the selection back onto the terrain; in paste mode it resets the height offset |
| **Home** | Align height | Arms height picking: the next object you click sets the height for the whole selection |
| **Shift+Home** | Align rotation | Arms rotation picking: the next object, road or fence you click lends its angle, and every selected prop or movable building turns in place to match it. One undo step. Needs props or movable buildings in the selection |
| **T** | Type filter | Locks the marquee to the prefab type of the hovered or selected object; press again to clear |
| **Ctrl + arrow keys** | Nudge | Fine-positions the selection in small steps, relative to the camera. Ctrl is the precision modifier throughout: Ctrl+PgUp/PgDn, Ctrl+rotate keys and Ctrl+click on the panel's raise/lower buttons all take the fine step |
| **[ and ]** | Align gap | While an align button is lit, shrinks or grows the gap of the last align live |
| **U** | Underground view | Switches to the game's underground look; selection reaches only what is below ground. Copy/paste and undo work the same in both worlds. The game's own Underground toggle in the toolbar is inactive while Copaste is on; reporting underground support to the game would also hand PgUp/PgDn to the game's underground shortcuts |
| **Alt (tap)** | Straighten | A clean Alt press-and-release snaps selected middle road nodes onto the straight line between their neighbors and straightens the segments through them |

## Panel

| **Control** | What it does |
|---|---|
| **Card titles (Selection, Clipboard, Edit, Align to object, Blueprints)** | Click a title to fold or unfold the card. The small dot before the title glows green while the card is open and is grey when folded; fold state is remembered between sessions. The header above the cards is always visible |
| **Counters (header)** | Selected and Clipboard counts. For two seconds after a Copy the Clipboard counter reads "Copied" |
| **Clear** (header) | Empties the clipboard |
| **Underground button** (header, Networks chip on) | Toggles underground view - same as U; filled while active. Stays visible while the view is on, even after the chip is turned off |
| **Prop name row + funnel button** (header) | Shows the name of the single click-selected object. The small funnel at its right end toggles the type filter (same as T); it is lit while the filter is on, the row then reads "Only: <type>" and stays visible even with nothing selected |
| **Selected props list** (header, under the name row) | Selections of 2 to 50 objects listed by name; hovering a row rings that object in the world, clicking a row keeps only it selected |
| **Logo (hover)** | The how-to hint: what click, box select and Ctrl+click do in the current mode |
| **? (header)** | Swaps the panel body for the list of every gesture and key, grouped into Selection, Paste, Edit, Roads & fences and Panel. Click again to return; the list also closes with the tool |
| **Selection chips (Props, Trees, Decals, Surfaces, Buildings, Fences, Networks)** | Decide what selection grabs; any mix works. Right-click a chip to solo it; right-click the solo chip again to restore what was on before the solo (or the default set - Props, Trees, Decals, Surfaces - if nothing was remembered). Buildings, Fences and Networks never turn on as a side effect. Turning a chip off also drops already-selected items of that kind from the selection, so Delete can never touch what the panel says is not selectable |
| **Building elements switch** (under the chips) | When on, selection also reaches things owned by buildings (their props, trees, decals and lot surfaces), each still following its chip. When off, nothing building-owned can be selected |
| **Copy / Paste** | Same as Ctrl+C / Ctrl+V. After Copy the selection flashes for a moment and the game's select sound plays |
| **In place** (next to Copy and Paste) | Same as Ctrl+Shift+V. Shown only while Instant paste is off; enabled when the clipboard was copied from the map, not loaded from a blueprint |
| **Paste look (Original / Random)** | Original keeps the copied colors and, for buildings, reproduces the source lot exactly; Random lets the game roll new variations |
| **Paste height (Follow terrain / Keep shape)** | Follow terrain lets every pasted prop keep its own height above the ground under it; Keep shape pastes the group rigid, exactly as copied |
| **Instant paste switch** (end of the Clipboard card) | On: Copy puts the copy on the cursor at once and a click places it. Off: Copy only fills the clipboard and Paste shows the copy. Same as the "Paste right after Copy" option |
| **Snap buildings to roads switch** (end of the Clipboard card, Buildings chip on) | Pasted and relocated buildings glide along the nearest road and face it; off = free placement |
| **Snap road ends switch** (end of the Clipboard card, Networks chip on) | A free end of a pasted road jumps onto a nearby existing junction or dead end and connects to it when placed; a circle marks the target node in the preview. On by default |
| **Undo / Redo** | Same as Ctrl+Z / Ctrl+Y |
| **Relocate** | Same as Tab; lit while relocating, clicking it again cancels |
| **Delete** | Same as Del |
| **Ground / Height / Rotation** (Align to object card) | Same as End / Home / Shift+Home. Rotation turns every selected prop or movable building in place to the angle of the object you click next |
| **Rotate by + left / right buttons** | Rotates the selection (or the paste preview) around its center by the angle in the field; empty means 45 degrees. The stepper moves the angle in 5 degree steps, or type any angle and press Enter. The same angle is the snap step for ALT + right drag rotation |
| **Raise / Lower buttons** | Same as PgUp / PgDn (0.5 m); Ctrl+click takes the 10 cm step |
| **Line / To prop / Circle** (Align props row) | Align tools: a straight row with equal gaps, a row through a reference prop you click, or an even circle. The stepper next to them sets the gap in exact meters |
| **Save** (Blueprints card) | Stores the selection as a blueprint |
| **Blueprints list** | Click a name to load it and start pasting; the pencil renames inline, the x deletes the file. Lists are paged, 5 per page |
| **Load notice** | If the mod's code did not load, the panel shows a notice after four seconds instead of staying silent |
