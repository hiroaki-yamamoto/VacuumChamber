---
id: requirements_wall_mounted
title: Wall-Mounted Vacuum Chamber Requirement Analysis
content: Requirement Analysis for the wall-mounted Vacuum Chamber variant
---

# Overview
This document defines the requirements for adding a **wall-mounted (`VC_WallVacuumChamber`)** variant of the Vacuum Chamber object to the **Vacuum Chamber** RimWorld (`1.7`) mod. The wall-mounted variant provides the same room depressurization and pressurization capabilities as the freestanding [Vacuum Chamber](./requirements.md) using RimWorld's Odyssey DLC vacuum mechanics and ISO 3529-1 vacuum technology formulas on both orbital and planetary maps, while mounting onto an interior wall face so the underlying floor tile remains completely unobstructed and walkable.

# Required Resources

- Texture assets for the wall-mounted object
  - Menu icon (`WallVacuumChamber_MenuIcon.png`)
  - Unpowered state (4 cardinal directions with `_m` mask textures)
  - Operational state (4 cardinal directions with `_m` mask textures)
  - Inoperable state (4 cardinal directions with `_m` mask textures)
- Shared texture assets for command buttons (reused from base mod)
  - Adjust vacuum level
  - Adjust chamber pumping speed level
- Object definition additions (`1.7/Defs/ThingDefs_Buildings/Buildings_VacuumChamber.xml`)
- Runtime code updates to support the wall-mounted variant (including room-indexed chamber state refresh on room/roof changes without `DefOf` registration or full-map scans, doorway exclusion, and wall draw-offset propagation across state graphics)
- Language file updates (`DefInjected/ThingDef/Buildings_VacuumChamber.xml` and any variant-specific keys if needed):
  - English
  - Japanese
  - Traditional Chinese
- Mod documentation updates (such as `README.md` and `About/About.xml`)

# Non-Functional Requirements

- The object must be designed with the assumption that it can be rotated when placed (4 cardinal orientations matching the attached wall face).
- The object's appearance should reference RimWorld's Spacer-tier and Odyssey wall-mounted designs (such as `OxygenPump` and `WallLamp`), while remaining visually consistent with the freestanding Vacuum Chamber's housing, vents, and status indicators.
- Ensure that the manufacturing material (`stuff`) can be selected (`Metallic`), tinting the chassis while preserving indicator lights and vents via mask textures.
- The object must reuse the shared physics, dialog, tracking, and patching infrastructure without duplicating core business logic.

# Functional Requirements

- In-game, the object is presented as a `1x1` tile, rotatable, wall-mounted non-edifice attachment (`isAttachment = true`, `isEdifice = false`) occupying the `BuildingOnTop` render layer.
  - Pawns can walk freely through the tile in front of the wall (`Standable`, `pathCost = 0`), and the unit must not block movement or room floor space.
  - Directional draw offsets must shift the sprite onto the attached wall face in all 4 rotations (`North`, `East`, `South`, `West`).
  - The object can be uninstalled, minified (`MinifiedThing`), and reinstalled.
- Research is required to unlock the object, sharing the existing Vacuum Chamber research node (`VC_VacuumChamber`):
  - Tech level: `Spacer`
  - Prerequisite research: `Air Conditioning` (with `Hi-Tech Research Bench` and `Multi-Analyzer`)
  - Construction skill prerequisite: `6`
- The object consumes electricity:
  - Power consumption is `250 W` per pumping speed level (`250 W` to `12,500 W`).
  - When unpowered, flicked off, or broken down, the object's appearance changes to the `Unpowered` state.
- Placement constraints:
  - Must be mounted against a valid wall (`Placeworker_AttachedToWall`), facing the attached wall from the interior room cell.
  - Cannot be placed outdoors or in an unsealed room.
  - Cannot be placed on water.
  - Cannot be placed inside a doorway cell.
  - As long as the mounting cell is indoors, adjacent to a valid wall, and not on water, the object can be placed regardless of foundation presence, flooring, fertility, or plantability.
- Post-placement seal & wall integrity behavior:
  - If the room becomes outdoors or unsealed after indoor placement (e.g., due to a room wall or roof being destroyed), the object stops operating and changes its appearance to the `Inoperable` state.
  - If the room's walls and roof are repaired and it becomes sealed indoors again, the object resumes operation and changes its appearance back to the `Operational` state.
  - If the supporting wall itself is destroyed or deconstructed, RimWorld's native wall-attachment lifecycle applies.
- Visual state priority:
  - If the `Unpowered` state overlaps with the `Operational` or `Inoperable` state, the `Unpowered` appearance takes priority.
- Target room highlighting:
  - While placing the object, selecting an install blueprint, or selecting a placed object, highlight the perimeter of the targeted sealed indoor room (region) containing the mounting cell.
- Vacuum level and pumping/pressurization speed controls:
  - Adjusted via the same two command buttons and game-pausing numeric dialogs (`-` / text input / `+`) as the base Vacuum Chamber.
  - Target vacuum range: `0%`–`100%` (default `0%`).
  - Pumping speed level range: `1`–`50` (default `1`, `100 m³/h` per level).
- Depressurization and pressurization physics:
  - Uses the exact same ISO 3529-1 formulas, room volume definition (`room area x 2.5 m`), rare-tick interval (`0.1 h`), asymptotic snap (`1e-4`), multi-chamber parallel stacking, and planetary/orbital compatibility as the base Vacuum Chamber.
  - When current room vacuum is below the target vacuum, depressurize until the target is reached; when current room vacuum exceeds the target vacuum, pressurize until the target is reached, reinterpreting pumping speed level as pressurization speed level.
  - Depressurization and pressurization occur only when the object is both powered and in an `Operational` state.
