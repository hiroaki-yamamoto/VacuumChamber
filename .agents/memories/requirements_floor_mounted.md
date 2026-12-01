---
id: requirements_floor_mounted
title: Floor-Mounted Embedded Vacuum Chamber Requirement Analysis
content: Requirement Analysis for the floor-mounted embedded Vacuum Chamber variant
---

# Overview
This document defines the requirements for adding a **floor-mounted embedded (`VC_FloorVacuumChamber`)** variant of the Vacuum Chamber object to the **Vacuum Chamber** RimWorld (`1.7`) mod. The floor-mounted embedded variant provides the same room depressurization and pressurization capabilities as the freestanding [Vacuum Chamber](./requirements.md) using RimWorld's Odyssey DLC vacuum mechanics and ISO 3529-1 vacuum technology formulas on both orbital and planetary maps, while being recessed flush into the floor so pawns can walk over it freely and zones or non-impassable furniture can coexist on the tile.

# Required Resources

- Texture assets for the floor-mounted embedded object
  - Menu icon (`FloorVacuumChamber_MenuIcon.png`)
  - Unpowered state (4 cardinal directions with `_m` mask textures)
  - Operational state (4 cardinal directions with `_m` mask textures)
  - Inoperable state (4 cardinal directions with `_m` mask textures)
- Shared texture assets for command buttons (reused from base mod)
  - Adjust vacuum level
  - Adjust chamber pumping speed level
- Object definition additions (`1.7/Defs/ThingDefs_Buildings/Buildings_VacuumChamber.xml`)
- Runtime code updates to support the floor-mounted embedded variant (including room-indexed chamber state refresh on room/roof changes—tracking unassigned/wall-obstructed chambers so removal of an obstructing wall wakes the chamber—without `DefOf` registration or full-map scans, and doorway exclusion for non-edifice placement)
- Language file updates (`DefInjected/ThingDef/Buildings_VacuumChamber.xml`):
  - English
  - Japanese
  - Traditional Chinese
- Mod documentation updates (such as `README.md` and `About/About.xml`)

# Non-Functional Requirements

- The object must be designed with the assumption that it can be rotated when placed (4 cardinal orientations for aligning the recessed intake grille and status indicator strip).
- The object's appearance should reference RimWorld's Spacer-tier designs while clearly reading as a flush, recessed floor-grate / sub-floor manifold module consistent with Odyssey orbital hardware and the base Vacuum Chamber.
- Ensure that the manufacturing material (`stuff`) can be selected (`Metallic`), tinting the recessed frame/grate while preserving indicator lights and vents via mask textures.
- The object must reuse the shared physics, dialog, tracking, and patching infrastructure without duplicating core business logic.

# Functional Requirements

- In-game, the object is presented as a `1x1` tile, rotatable, flush floor-embedded non-edifice structure (`altitudeLayer = FloorEmplacement`, `isEdifice = false`).
  - Pawns can walk directly across the tile with zero movement penalty (`Standable`, `pathCost = 0`, `fillPercent = 0`, `castEdgeShadows = false`).
  - The object renders beneath pawns, items, and standard `Building`-layer furniture (`FloorEmplacement`), while allowing zones (`canOverlapZones = true`) and existing non-conflicting floor/passable objects (`clearBuildingArea = false`, `coversFloor = false`, `neverOverlapFloors = false`) to coexist.
  - The object can be uninstalled, minified (`MinifiedThing`), and reinstalled.
- Research is required to unlock the object, sharing the existing Vacuum Chamber research node (`VC_VacuumChamber`):
  - Tech level: `Spacer`
  - Prerequisite research: `Air Conditioning` (with `Hi-Tech Research Bench` and `Multi-Analyzer`)
  - Construction skill prerequisite: `6`
- The object consumes electricity:
  - Power consumption is `250 W` per pumping speed level (`250 W` to `12,500 W`).
  - When unpowered, flicked off, or broken down, the object's appearance changes to the `Unpowered` state.
- Placement constraints:
  - Cannot be placed outdoors or in an unsealed room.
  - Cannot be placed on water.
  - Cannot be placed inside a doorway cell or on an impassable wall tile.
  - As long as the placement location is indoors and not on water or in a doorway, the object can be placed regardless of foundation presence, flooring, fertility, or plantability.
- Post-placement seal & obstruction behavior:
  - If the room becomes outdoors or unsealed after indoor placement (e.g., due to a room wall or roof being destroyed), or if a wall is later constructed over the embedded tile, the object stops operating and changes its appearance to the `Inoperable` state.
  - If the room's walls and roof are repaired (or the obstructing wall removed) and the cell is sealed indoors again, the object resumes operation and changes its appearance back to the `Operational` state.
- Visual state priority:
  - If the `Unpowered` state overlaps with the `Operational` or `Inoperable` state, the `Unpowered` appearance takes priority.
- Target room highlighting:
  - While placing the object, selecting an install blueprint, or selecting a placed object, highlight the perimeter of the targeted sealed indoor room (region).
- Vacuum level and pumping/pressurization speed controls:
  - Adjusted via the same two command buttons and game-pausing numeric dialogs (`-` / text input / `+`) as the base Vacuum Chamber.
  - Target vacuum range: `0%`–`100%` (default `0%`).
  - Pumping speed level range: `1`–`50` (default `1`, `100 m³/h` per level).
- Depressurization and pressurization physics:
  - Uses the exact same ISO 3529-1 formulas, room volume definition (`room area x 2.5 m`), rare-tick interval (`0.1 h`), asymptotic snap (`1e-4`), multi-chamber parallel stacking, and planetary/orbital compatibility as the base Vacuum Chamber.
  - When current room vacuum is below the target vacuum, depressurize until the target is reached; when current room vacuum exceeds the target vacuum, pressurize until the target is reached, reinterpreting pumping speed level as pressurization speed level.
  - Depressurization and pressurization occur only when the object is both powered and in an `Operational` state.
