# Architecture

## Overview

Copaste is built from four cooperating pieces:

```
┌─────────────────┐   value bindings / triggers   ┌──────────────────┐
│  Copaste.mjs    │ ◄───────────────────────────► │ CopasteUISystem  │
│  (cohtml panel) │                               │ (UISystemBase)   │
└─────────────────┘                               └────────┬─────────┘
                                                           │ direct calls
                                                  ┌────────▼──────────┐
                                                  │ CopasteToolSystem │
                                                  │ (ToolBaseSystem)  │
                                                  └────────┬──────────┘
                                                           │ ECS + definition pipeline
                                                  ┌────────▼──────────┐
                                                  │   Game systems    │
                                                  └───────────────────┘
```

- **`Mod.cs`** implements `IMod`. `OnLoad` creates the settings, registers key
  bindings, adds the localization dictionaries (EN always; DE, FR, SR, ZH, JA
  and RU for the locales the game reports), locates the mod's install
  directory to register the `coui://copaste/` UI host for icons, and
  registers the four systems in their update phases (below).
- **`CopasteToolSystem`** derives from `Game.Tools.ToolBaseSystem`. It is the whole
  tool: selection, marquee, move/rotate/height editing, align tools, paste,
  undo and blueprint IO live here.
- **`CopasteUISystem`** derives from `Game.UI.UISystemBase`. It owns every
  `ValueBinding` (C# → UI state) and `TriggerBinding` (UI → C# action) and is the
  only place UI names are bound to tool methods.
- **`CopasteConstructionSystem`** and **`CopastePreviewFixSystem`** are two
  small `GameSystemBase` helpers that exist only to run tool work in a
  frame phase the tool itself never reaches (below).
- **`ui/Copaste.mjs`** is a game UI module. The game loads it, calls the default
  export with a `moduleRegistry`, and the module appends a toolbar button to
  `GameTopLeft` and the panel to `Game`.

### Partial files of the tool

`CopasteToolSystem` is one `partial class` split by area:

| File | Area |
|---|---|
| `CopasteToolSystem.cs` | core: raycast, selection, move/rotate/height, copy, paste loop, post-paste fix, delete, undo/redo, blueprint IO, lifecycle |
| `CopasteToolSystem.Networks.cs` | roads, paths, tracks: pick, move, copy/paste welding, node upgrades and markers, undo/redo, straighten |
| `CopasteToolSystem.NetSnap.cs` | road end snap: open ends of a pasted road attach to an existing node ([networks.md](networks.md#road-end-snap-netsnapcs)) |
| `CopasteToolSystem.Fences.cs` | standalone fences and hedges (container edge + two nodes + lane) |
| `CopasteToolSystem.Bending.cs` | curve handles for one selected fence or road segment, the fence middle handle |
| `CopasteToolSystem.LaneAlign.cs` | lane alignment triangles at a two-arm joint |
| `CopasteToolSystem.Buildings.cs` | buildings: sub-tree transforms, road snap, Relocate, sub-prop layout, lot surfaces, construction request |
| `CopasteToolSystem.MatchAngle.cs` | Rotation align (match the clicked object's yaw) and the fine height step |
| `CopasteToolSystem.Mirror.cs` | copy feedback (`AfterCopy`) and paste in place (the locked anchor); the clipboard mirroring code in the same file has no key or button and is dormant |
| `CopasteToolSystem.DevLog.cs` | the gesture log (below) |

## Systems and update phases

The game drives every system from `UpdateSystem` in a named phase of the
frame. `Mod.OnLoad` registers:

| System | Phase | Why there |
|---|---|---|
| `CopasteToolSystem` | `ToolUpdate` | where the game runs the active tool; input, raycast and definition output belong here |
| `CopasteUISystem` | `UIUpdate` | binding updates and trigger dispatch |
| `CopasteConstructionSystem` | `PostSimulation` | runs every frame, paused or not, in `LateUpdate`; finishes construction of pasted buildings while the simulation is paused ([buildings-and-surfaces.md](buildings-and-surfaces.md#finishing-construction-while-paused)) |
| `CopastePreviewFixSystem` | `Modification5` | after the game created the frame's Temp entities and before rendering; corrects the paste ghost's look in the same frame ([clipboard-and-paste.md](clipboard-and-paste.md#the-preview-fix-system)) |

**The command buffer window.** The game's `EndFrameBarrier` accepts new
`EntityCommandBuffer`s only after `AllowBarrier` in `MainLoop`; outside that
window a request throws "Trying to create EntityCommandBuffer when it's not
allowed". Two places in Copaste hit that rule and both are solved the same
way, by deferring to a phase inside the window: `ToolUpdate` runs before it,
so calling the game's `BuildingConstructionSystem` from the tool failed and
the call moved into `CopasteConstructionSystem`; the cohtml trigger phase is
outside it too, so the panel's undo and redo buttons (road recreation goes
through definitions and a buffer) only increment pending counters that the
tool's `OnUpdate` plays back on the next frame. A new helper system or UI trigger
has to answer the same question first: which phase does its write land in.

## Tool lifecycle

The game has exactly one active tool at a time (`ToolSystem.activeTool`).
Activating Copaste (Ctrl+Shift+C or the toolbar button) sets
`toolSystem.activeTool = copasteToolSystem`; the game then calls
`OnStartRunning`, per-frame `OnUpdate(JobHandle)`, and `OnStopRunning` when
another tool takes over.

`OnUpdate` is wrapped in try/catch: any exception logs the error and calls
`ResetToolState()` instead of letting the game's tool loop crash. This is a core
safety rule - a bug in Copaste must degrade to "tool reset", never to a CTD.

The tool has three modes (`Mode.Select` / `Mode.Paste` / `Mode.Relocate`)
with separate update paths: `UpdateSelectMode()`, `UpdatePasteMode()` and
`UpdateRelocateMode()` (see
[buildings-and-surfaces.md](buildings-and-surfaces.md)).

## How props are placed (the definition pipeline)

Copaste never constructs placed objects by hand during paste. It follows the
game's official flow, the same one the object placement tool uses:

1. For each clipboard item, create a *definition entity* on the
   `ToolOutputBarrier` command buffer carrying `CreationDefinition` (which prefab,
   which random seed) + `ObjectDefinition` (position, rotation, elevation, age…)
   + `Updated`.
2. The game's generation systems turn definitions into **`Temp` preview
   entities** (the ghost you see under the mouse).
3. When the user clicks, the tool sets `applyMode = ApplyMode.Apply` and the game
   converts the Temp entities into real, permanent objects.

Because the game assigns final entity ids itself, Copaste re-discovers what it
just pasted in a short post-paste scan (see
[clipboard-and-paste.md](clipboard-and-paste.md#post-paste-fix-up)) so undo can
target exactly those entities.

## What the tool edits directly

For operations on props that already exist (move, rotate, height, nudge, align),
the tool writes `Game.Objects.Transform` (and `Game.Objects.Elevation`)
directly via `EntityManager.SetComponentData`, then adds `Updated` and
`BatchesUpdated` so the simulation and renderer pick the change up. This is the
pattern used by established editing mods and does not touch save-format data.

## Safety principles

Every feature must pass all three:

1. **No custom data in save files.** Copaste only writes vanilla components the
   game already serializes. Uninstalling the mod leaves the city 100% clean.
2. **Official pipelines only.** Placement goes through the definition pipeline;
   no Harmony patches anywhere in the mod.
3. **Errors kill the action, never the game.** Try/catch around the update loop,
   safety limits (1000 selected objects, 400 overlay circles - both sliders in Options), and graceful fallback
   when optional integrations (Anarchy) are missing.

## Logging and the gesture log

`Mod.Log` writes `Copaste.log` next to the game's logs; errors are not
surfaced in the game UI (`SetShowsErrorsInUI(false)`). Normal operation
logs one line per significant action (copy, stamp, mode changes, snap state
changes), which is what a bug report is read from.

`CopasteToolSystem.DevLog.cs` adds a second, denser layer behind the hidden
`VerboseLog` setting: `Dev(...)` writes `Copaste[dev]: ...` lines, one per
gesture rather than per frame. Covered are click and marquee selection
results (with a selection summary), grab refusals with the reason (an
unselected node, edge or fence under the cursor), drag begin and end with
the total offset, nudge start and end, every transform undo record with the
name of the method that pushed it, undo, paste and Relocate mode changes,
elevation flag and stack writes on stamped props, stamp attach details for
the road end snap, and resolved pasted edges with their node entities. The
setting is meant to be off in a release build and switched on for a
diagnosis.

## Optional Anarchy integration

Copaste implements "anarchy pasting" itself via the official
`ToolSystem.ignoreErrors` flag. If the Anarchy mod happens to be installed, its
`PreventOverride` component type is resolved by reflection at runtime and added
to pasted props so the game doesn't hide them as overlapping; when Anarchy is
absent everything still works, minus that extra protection. The same scan
resolves Anarchy's `TransformRecord`, the component it gives objects with a
locked elevation and uses to put their transform back on every update. Every
Transform write in Copaste goes through `WriteTransform`
(`CopasteToolSystem.Anarchy.cs`), which rewrites that record to the new
transform (local to the owner for sub-objects), so a locked object moved,
rotated or raised by Copaste stays where it was put. The record is written
through a reflected generic `SetComponentData`; if that ever fails the mod
logs it once and leaves records alone from then on.

## Threading model

Everything runs on the main thread inside `OnUpdate`. The heavy queries
(`m_PropQuery.ToEntityArray` etc.) are synchronous snapshots taken only when
needed (marquee scan steps, click picking, post-paste frames) - the mod
schedules no jobs of its own.
