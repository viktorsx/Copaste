# UI (cohtml / Gameface)

The in-game UI is `ui/Copaste.mjs` + `ui/Copaste.css`, rendered by the game's
embedded **Coherent Gameface** engine - an HTML/CSS/JS subset, *not* a browser.
There is no build step: the `.mjs` is plain JavaScript shipped as-is.

## Module structure

The game imports the module and calls the default export with a
`moduleRegistry`:

- `moduleRegistry.append("GameTopLeft", CopasteButton)` - the toolbar button
- `moduleRegistry.append("Game", CopastePanel)` - the floating panel
- Everything comes from **globals**: `window.React`, `window["cs2/api"]`
  (`bindValue`, `trigger`, `useValue`), `window["cs2/ui"]` (`Tooltip`,
  `Button`). **Never use `import` in the .mjs** - the game's module loader does
  not resolve bare imports; missing globals are logged and the module bails.

### Toolbar button

Uses the vanilla `Button` from `cs2/ui` with `variant: "floating"`.
No custom classes: the game (or theme
mods) fully controls its look. The icon is our SVG.

### Panel

A single `CopastePanel` component: header (drag handle; the logo's tooltip
carries the how-to hint; a `?` button swaps the body for the shortcuts
list, local React state that resets when the tool goes inactive), then an
always-visible stats block and five foldable cards. All state arrives
through value bindings; all actions leave through triggers.

The stats block holds the Selected and Clipboard counters (the Clipboard
label reads "Copied" for two seconds after each change of `copySerial`),
the Clear button, the Underground toggle button while the Networks chip is
on (it stays while the view is on, so the user can always turn it back
off), the prop name row (shown when `selectedName` or `sameFilter` is set)
with a small funnel button at its right end that fires `actionSelectSame`
and is lit while `sameFilter` is non-empty (the row label then reads
"Only"), and under that the "Selected props" paged list built from
`selectionList`.

The cards are Selection (filter chips, Building elements switch row),
Clipboard (Copy, Paste, In place or nothing depending on `previewAfterCopy`,
Paste look, Paste height, then the switch rows Instant paste, Snap buildings
to roads while the Buildings chip is on, Snap road ends while the Networks
chip is on), Edit (Undo, Redo, Relocate, Delete), Align to object (Ground,
Height, Rotation, the Rotate by field with rotate / raise / lower buttons,
the Align props row with the gap stepper) and Blueprints (Save and the
paged list). Each card is built by one `card(title, bit, right, ...rows)`
helper: clicking the title row toggles that card's bit in `panelFolds` via
the `setPanelFolds` trigger (bits 1 Selection, 2 Selected props, 4
Clipboard, 8 Edit, 16 Align to object, 32 Blueprints), the dot before the
title gets `copasteFoldDotOn` while open, a chevron icon turns with the
state, and a folded card renders only its title row. A `right` element
(such as a pager) stays in the title row and stops click propagation so it
does not fold the card.

**Load self check**: `loaded$` is bound with a default of `false` and the
C# side registers it as `true`. If the value is still `false` four seconds
after the panel mounts (a `setTimeout` in the component), the body is
replaced by the `NOT_LOADED` notice telling the user that the panel is here
but the tool is not. This covers the case where the UI module loaded but
the mod's code did not.

Two render paths, chosen by the **Panel theme** option: the Copaste theme
draws the panel with the mod's own chrome, while **Vanilla** hosts the same
body inside the game's `Panel` component from `cs2/ui` (game colors and
header; dragging goes through the game's header). Without `ui.Panel`
(older game builds) Vanilla falls back to a CSS variant driven by the
game's `--panelColor*`/`--accentColor*` variables. **Text size** sets a
`font-size` on the panel root - every inner text size is in `em`, so
lettering scales without changing the panel's layout.

The panel is draggable by its header: mouse deltas are applied to `top/left`
in **pixels**, and the final position is persisted via the `setPanelPos`
trigger into mod settings (clamped to ≥ 0; `-1` is the "unset" sentinel that
means "use the CSS default position").

## Binding & trigger inventory

Value bindings (C# → UI), group `copaste`:

| Name | Type | Meaning |
|---|---|---|
| `version` | string | assembly version for the header |
| `toolActive` | bool | panel visibility |
| `pasteMode` | bool | Paste button glow + hint text |
| `selectedCount`, `clipboardCount`, `undoCount`, `redoCount` | int | counters / enablement |
| `copySerial` | int | increments on every Copy; the panel shows "Copied" in place of the Clipboard label for two seconds after each change |
| `loaded` | bool | registered as `true` by C#; the panel's default is `false` and a notice appears if it is still `false` after four seconds |
| `clipboardHasSource` | bool | the clipboard was copied from the map (not loaded from a blueprint) - enables the In place button |
| `copyableCount`, `deletableCount` | int | what Copy and Delete would act on - gate those buttons |
| `propCount` | int | selected non-building objects - gates align buttons |
| `heightCount` | int | selected height targets (props + finished buildings) - gates height buttons |
| `blueprints` | string | newline-separated names |
| `sameFilter` | string | active type filter name ("" = off) |
| `heightPickArmed`, `alignPickArmed`, `anglePickArmed` | bool | pick-mode glow + hints (height, To prop, Align rotation) |
| `selectedName` | string | name when exactly one prop/surface is click-selected |
| `panelX`, `panelY` | int | saved panel position (px; −1 = default) |
| `panelFolds` | int | bitmask of folded cards (1 Selection, 2 Selected props, 4 Clipboard, 8 Edit, 16 Align to object, 32 Blueprints) |
| `randomVariation` | bool | Original/Random paste toggle |
| `pasteKeepShape` | bool | Paste height toggle: false = follow terrain, true = keep shape |
| `roadSnap` | bool | Snap buildings to roads switch (row visible while Buildings filter on) |
| `roadEndSnap` | bool | Snap road ends switch (row visible while Networks filter on) |
| `previewAfterCopy` | bool | Instant paste switch (the "Paste right after Copy" option); while on, the In place button is hidden |
| `buildingProps` | bool | Building elements switch - selection may reach building-owned props/trees/decals/surfaces; off = not even click |
| `selectionFilters` | int | bitmask: 1 Props, 2 Trees, 4 Decals, 8 Surfaces, 16 Buildings, 32 Fences, 64 Networks |
| `uiTheme` | int | 0 Copaste theme, 1 Vanilla (native game panel) |
| `underground` | bool | underground view state (the stats-row button) |
| `panelScale`, `textScale` | int | the Options sliders in %, panel chrome and text |
| `relocateReady`, `relocating` | bool | Relocate button enable / lit state + hint |
| `alignGapLive` | float | current session gap (−1 = no session) |
| `alignSessionSource` | int | 0 none / 1 Line / 2 To prop / 3 Circle |
| `selectionList` | string | `idx:ver:name` lines for selections of 2-50 |

Triggers (UI → C#): `toggleTool`, `actionCopy`, `actionPaste`,
`actionPasteInPlace`, `actionDelete`,
`actionUndo`, `actionRedo`, `actionRelocate`, `clearClipboard`,
`actionSelectSame`, `actionSnapGround`, `actionMatchHeight`,
`actionMatchAngle` (arms the Align rotation pick),
`actionRotate(float degrees)` (the panel's Rotate-by angle, 45 when the
field is empty), `setRotateStep(float degrees)` (sent on every change of
the Rotate by field; the tool uses it as the ALT + right drag snap step,
45 when the field is empty), `actionHeight(int steps)` (0.5 m steps),
`actionHeightFine(int steps)` (10 cm steps, sent on Ctrl+click of the raise
and lower buttons),
`actionAlignLine(gap)`, `actionAlignRef(gap)`, `actionAlignCircle(gap)`,
`adjustAlignGap(int dir)`, `setAlignGapLive(gap)`, `setRandomVariation(bool)`,
`setPasteKeepShape(bool)`, `setRoadSnap(bool)`, `setRoadEndSnap(bool)`,
`setPreviewAfterCopy(bool)`, `setBuildingProps(bool)`,
`toggleSelectionFilter(int bit)`,
`soloSelectionFilter(int bit)` (right-click solo: only that category, or all
back if it was already alone),
`toggleUnderground`,
`saveBlueprint`, `loadBlueprint(name)`, `deleteBlueprint(name)`,
`renameBlueprint("old\nnew")`, `setTyping(bool)`, `setPanelPos("x,y")`,
`setPanelFolds(int mask)`,
`focusProp("idx:ver")`, `selectOnlyProp("idx:ver")`.

A mirror binding and trigger also exist in the code; the feature is hidden
and not part of the current release.

Gap payloads are strings; C# `ParseGap` accepts `.` or `,` decimals and treats
anything unparseable/≤0 as "auto" (−1).

## Typing guard

Any focusable input (blueprint rename, gap stepper) fires
`setTyping(true/false)` on focus/blur. The tool checks `m_UiTyping` before
reacting to raw keys, otherwise typing "8" into the gap field would also
trigger hotkeys.

## Gameface constraints (learned in production)

These are the ones that actually bit us - treat them as law:

1. **SVG needs explicit dimensions.** Every SVG must carry
   `width="100%" height="100%"` (plus `viewBox`); without them Gameface renders
   the image tiny regardless of CSS on the `<img>`.
2. **No styled scrollbars.** `::-webkit-scrollbar` rules are ignored - an
   `overflow-y: auto` area scrolls invisibly. That's why both panel lists use
   explicit **pagination** instead of scrollbars.
3. **Scroll containers clip block children, not bare `<button>`s.** Rows inside
   a max-height container must be wrapped in `<div>`s or the container just
   grows.
4. **Flexbox yes, grid no.** Avoid flex `gap` too - negative-margin +
   per-child margin is the reliable spacing pattern (`.copasteBtns` /
   `.copasteBtn`).
5. **`rem` is the game's scale unit** - roughly 1 px at 1080p, scaling with
   resolution/UI scale. Panel position, however, is stored in *pixels* because
   it comes from mouse coordinates.
6. Linear gradients, border-radius, opacity, transitions, `backdrop-filter`
   (use the game's `--panelBlur` variable) and `box-shadow` all work.
7. React events supported and used: `onClick`, `onChange`, `onFocus`, `onBlur`,
   `onKeyDown`, `onMouseDown`, `onMouseEnter`, `onMouseLeave`, plus
   `window.addEventListener("mousemove"/"mouseup")` for dragging.
8. Panel clicks still reach the tool's **raw** `Mouse.current` reads; the tool
   must gate click reactions on raycast validity (the tool raycast is invalid
   while the cursor is over UI).

## CSS conventions

All classes are prefixed `copaste`. Cards (`copasteCard`) hold sections;
buttons share `copasteBtn` with modifier classes
(`copasteBtnPrimary` - green solid, `copasteBtnDanger` - red tint,
`copasteBtnActive` - green glow toggle, `copasteBtnDisabled`). Icons inside
text buttons use `copasteBtnIcon` (11 rem). The stepper
(`copasteStepper*`) is reused as the shared pager for both lists.
