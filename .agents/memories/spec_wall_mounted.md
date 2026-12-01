---
id: spec_wall_mounted
title: Wall-Mounted Vacuum Chamber Detailed Specification
content: Detailed technical and functional specification for the wall-mounted Vacuum Chamber variant (VC_WallVacuumChamber).
importance: high
tags: rimworld, odyssey, specification, vacuum-chamber, wall-mounted, iso-3529
---

# Wall-Mounted Vacuum Chamber — Detailed Specification

## 1. Overview & Variant Identity

The **Wall-Mounted Vacuum Chamber** (`VC_WallVacuumChamber`) is a wall-attached variant of the base [Vacuum Chamber](./spec.md) for RimWorld (`1.7`) + **Odyssey**. It provides identical ISO 3529-1 depressurization and pressurization control on both orbital and planetary maps while mounting onto an interior wall face as a non-edifice, `Standable` attachment (`isAttachment = true`, `altitudeLayer = BuildingOnTop`), preserving floor space in compact rooms and gravships.

| Attribute | Value |
| :--- | :--- |
| **Def Name** | `VC_WallVacuumChamber` |
| **Variant Role** | Wall-mounted, non-blocking room pressure controller |
| **Target RimWorld Version** | `1.7` (verified against `1.7.5021` / `Krafs.Rimworld.Ref` `1.7.5014-unstable`) |
| **Required DLC & Dependencies** | `Ludeon.RimWorld.Odyssey`, `brrainz.harmony` |
| **Supported Languages** | `English`, `Japanese`, `ChineseTraditional` |
| **Base Specification** | [spec.md](./spec.md) |
| **Variant Requirements** | [requirements_wall_mounted.md](./requirements_wall_mounted.md) |

---

## 2. Directory Layout & Required Resources

### 2.1 Variant Asset & Definition Additions

```text
VacuumChamber/ (Mod Root)
├── 1.7/Defs/
│   └── ThingDefs_Buildings/
│       └── Buildings_VacuumChamber.xml         (adds ThingDef VC_WallVacuumChamber)
├── Textures/
│   └── Things/Building/WallVacuumChamber/
│       ├── WallVacuumChamber_MenuIcon.png
│       ├── Unpowered/
│       │   ├── WallVacuumChamber_Unpowered_{north,east,south,west}.png
│       │   └── WallVacuumChamber_Unpowered_{north,east,south,west}m.png
│       ├── Operational/
│       │   ├── WallVacuumChamber_Operational_{north,east,south,west}.png
│       │   └── WallVacuumChamber_Operational_{north,east,south,west}m.png
│       └── Inoperable/
│           ├── WallVacuumChamber_Inoperable_{north,east,south,west}.png
│           └── WallVacuumChamber_Inoperable_{north,east,south,west}m.png
├── Languages/
│   ├── English/DefInjected/ThingDef/Buildings_VacuumChamber.xml            (+ VC_WallVacuumChamber)
│   ├── Japanese/DefInjected/ThingDef/Buildings_VacuumChamber.xml           (+ VC_WallVacuumChamber)
│   └── ChineseTraditional/DefInjected/ThingDef/Buildings_VacuumChamber.xml (+ VC_WallVacuumChamber)
└── VacuumChamber/
    ├── Building_VacuumChamber.cs   (propagate def.graphicData draw offsets when creating state graphics)
    ├── ChamberRoomIndex.cs         (bidirectional room-to-chamber index shared across all variants)
    ├── MapChamberRegistry.cs       (room-scoped refresh on roof/shape events without DefOf or ListerThings scans)
    ├── CompVacuumChamber.cs        (register/update and unregister chamber in MapChamberRegistry)
    └── RoomSealUtility.cs          (exclude doorway cells via !room.IsDoorway and resolve containing room)
```

### 2.2 Texture Assets & Visual Design

1. **Object Textures (`Graphic_Multi`, 4 cardinal directions + `_m` masks)**:
   - Uses `ShaderTypeDefOf.CutoutComplex` with `_m` mask textures so metallic `stuff` tints the outer housing (`DrawColor`) while indicator LEDs and intake vents preserve their emissive/accent colors (`DrawColorTwo`).
   - **Visual States**:
     - **Unpowered** (`WallVacuumChamber_Unpowered`): Darkened indicators, closed intake louvers.
     - **Operational** (`WallVacuumChamber_Operational`): Lit Spacer-cyan/blue status accents, active intake grille.
     - **Inoperable** (`WallVacuumChamber_Inoperable`): Amber/red warning indicator showing an unsealed/outdoor room condition.
   - **Wall-Mount Offset Geometry**:
     - Sprites are positioned to mount onto the visible room-facing side of the adjacent wall rather than sitting on top of the wall cap: `drawOffsetNorth = (0,0,0.75)` (front elevation on the South-facing vertical wall face), `drawOffsetSouth = (0,0,-0.60)` (top profile protruding Northward from the inner South wall edge), `drawOffsetWest = (-0.65,0,0)` (side profile protruding Eastward into the room), and `drawOffsetEast = (0.65,0,0)` (side profile protruding Westward into the room).
   - **Menu Icon**: `Textures/Things/Building/WallVacuumChamber/WallVacuumChamber_MenuIcon.png` for the Architect menu and minified item display (with `overrideMinifiedRot = North` and `minifiedDrawOffset = (0, 0, 0.06)`).
2. **Command Button Textures**:
   - Reuses `Textures/UI/Commands/VacuumChamber_SetVacuumLevel.png` and `Textures/UI/Commands/VacuumChamber_SetPumpingSpeed.png` via `ChamberTextures`.

### 2.3 Localization Additions

- **`DefInjected/ThingDef/Buildings_VacuumChamber.xml`** (`English`, `Japanese`, `ChineseTraditional`):
  - `VC_WallVacuumChamber.label`: e.g., `wall-mounted vacuum chamber` / `壁掛け真空チャンバー` / `壁掛式真空室裝置`.
  - `VC_WallVacuumChamber.description`: Explains wall-mounted non-blocking placement, indoor/power requirements, auto-halt/recovery on breach, and `250 W` / `100 m³/h` scaling per speed level.
- **`Keyed/VacuumChamber_Keys.xml`**:
  - Existing gizmo, dialog, inspect-pane, and placement keys (`VC_CannotPlaceOnWater`, `VC_MustPlaceIndoors`, etc.) are shared without duplication.
  - Wall requirement rejection text is provided natively by RimWorld Core's `Placeworker_AttachedToWall` (`MustPlaceOnWall`).

---

## 3. Game Definitions (XML Defs)

Defined in `1.7/Defs/ThingDefs_Buildings/Buildings_VacuumChamber.xml` alongside `VC_VacuumChamber`:

- **`ParentName`**: `BuildingBase`
- **`defName`**: `VC_WallVacuumChamber`
- **`thingClass`**: `VacuumChamber.Building_VacuumChamber`
- **`label`**: `wall-mounted vacuum chamber`
- **`size`**: `(1,1)`
- **`rotatable`**: `true`
- **`defaultPlacingRot`**: `South`
- **`tickerType`**: `Rare` (`250` ticks = `0.1` in-game hours)
- **`drawerType`**: `MapMeshOnly`
- **`altitudeLayer`**: `BuildingOnTop` (draws above walls and standard buildings)
- **`passability`**: `Standable` (`pathCost = 0`, `fillPercent = 0`)
- **`castEdgeShadows`**: `false`
- **`canOverlapZones`**: `true`
- **`minifiedDef`**: `MinifiedThing` (`thingCategories`: `<li>BuildingsMisc</li>`)
- **`overrideMinifiedRot`**: `North`
- **`minifiedDrawOffset`**: `(0, 0, 0.06)`
- **`designationCategory`**: `Odyssey` (`uiOrder = 2511`, immediately after `VC_VacuumChamber` at `2510`)
- **`researchPrerequisites`**: `<li>VC_VacuumChamber</li>` (unlocked by the shared `Spacer` research project)
- **`constructionSkillPrerequisite`**: `6`
- **`uiIconPath`**: `Things/Building/WallVacuumChamber/WallVacuumChamber_MenuIcon`
- **`graphicData`**:
  - `texPath`: `Things/Building/WallVacuumChamber/Unpowered/WallVacuumChamber_Unpowered`
  - `graphicClass`: `Graphic_Multi`
  - `shaderType`: `CutoutComplex`
  - `drawSize`: `(1,1)`
  - `drawOffsetNorth`: `(0,0,0.75)`
  - `drawOffsetSouth`: `(0,0,-0.60)`
  - `drawOffsetWest`: `(-0.65,0,0)`
  - `drawOffsetEast`: `(0.65,0,0)`
  - `damageData.enabled`: `false`
- **`building`**:
  - `isEdifice`: `false`
  - `isAttachment`: `true`
  - `expandHomeArea`: `false`
  - `destroySound`: `BuildingDestroyed_Metal_Small`

#### Stat Bases (`<statBases>`)

| Stat | Value | Rationale |
| :--- | :---: | :--- |
| `MaxHitPoints` | `120` | Lighter wall-mounted chassis compared to `150` HP freestanding unit |
| `WorkToBuild` | `3500` | Equivalent precision assembly work |
| `Mass` | `15` | Compact wall housing (`15` kg vs `25` kg freestanding) |
| `Flammability` | `0.2` | Consistent Spacer-tier fire resistance |
| `Beauty` | `-2` | Recessed wall profile (`-2` vs `-4` freestanding) |

#### Manufacturing Material (`Stuff`) & Cost

- **`stuffCategories`**: `<li>Metallic</li>`
- **`costStuffCount`**: `50` (compact wall casing; core electronics cost remains identical to preserve gameplay parity)
- **`costList`**:
  - `ComponentIndustrial`: `3`
  - `ComponentSpacer`: `1`

#### Terrain Independence

- **`<terrainAffordanceNeeded IsNull="True" />`**
- **`<useStuffTerrainAffordance>false</useStuffTerrainAffordance>`**
  Ensures placement indoors is never blocked by lack of heavy/medium foundations, flooring type, soil fertility, or plantability.

#### Components (`<comps>`)

1. `CompProperties_Power`:
   - `compClass`: `CompPowerTrader`
   - `basePowerConsumption`: `250`
   - `shortCircuitInRain`: `true`
2. `CompProperties_Flickable`
3. `CompProperties_Breakdownable`
4. `VacuumChamber.CompProperties_VacuumChamber`:
   - `ceilingHeightMeters`: `2.5`
   - `pumpingSpeedPerLevel`: `100`
   - `powerPerSpeedLevel`: `250`
   - `maxPumpingSpeedLevel`: `50`
   - `defaultPumpingSpeedLevel`: `1`
   - `defaultTargetVacuum`: `0`
   - `unpoweredTexPath`: `Things/Building/WallVacuumChamber/Unpowered/WallVacuumChamber_Unpowered`
   - `operationalTexPath`: `Things/Building/WallVacuumChamber/Operational/WallVacuumChamber_Operational`
   - `inoperableTexPath`: `Things/Building/WallVacuumChamber/Inoperable/WallVacuumChamber_Inoperable`

#### PlaceWorkers

- `<placeWorkers>`:
  - `<li>Placeworker_AttachedToWall</li>` (RimWorld Core wall-attachment validator)
  - `<li>VacuumChamber.PlaceWorker_VacuumChamber</li>` (non-water, sealed indoor room check + room perimeter outline)
- `drawPlaceWorkersWhileSelected`: `true`
- `drawPlaceWorkersWhileInstallBlueprintSelected`: `true`

---

## 4. Functional & Behavioral Specification

### 4.1 Placement Rules & Room Highlighting

1. **Wall Attachment (`Placeworker_AttachedToWall`)**:
   - Validates that the cell in the rotated attachment direction has a valid wall to mount onto, rejecting unattached cells with RimWorld's `MustPlaceOnWall` message.
   - Because `VC_WallVacuumChamber` mounts on one side of a wall and its `Position` lies in the adjacent floor cell inside the target room, a chamber only acts on the room on its mounted side (two independent chambers may be mounted on opposite faces of a shared wall).
2. **Water & Sealed Indoor Validation (`PlaceWorker_VacuumChamber`)**:
   - `loc` must be in bounds, non-water (`!terrain.IsWater`, otherwise `VC_CannotPlaceOnWater`), roofed, and inside a sealed indoor room (`RoomSealUtility.IsCellSealedIndoors(loc, map, out Room? room)` with `!room.IsDoorway`, otherwise `VC_MustPlaceIndoors`).
   - Foundation presence, flooring, fertility, and plantability are ignored.
3. **Target Room Perimeter Highlighting (`DrawGhost`)**:
   - Draws the Spacer-cyan (`(0.25f, 0.85f, 1.0f, 0.75f)`) perimeter outline around `room.Cells` during placement, install blueprint selection, and building selection.

### 4.2 Operating State Machine, Priority & Wall Offset Rendering

- Uses the exact same state machine (`Unpowered > Inoperable > Operational`) via `VacuumPhysics.EvaluateState(isPowered, isSealedIndoors)` and `CompVacuumChamber.RefreshState`.
- **Supporting Wall vs. Room Breach**:
  - If the room becomes unsealed elsewhere (another wall or roof removed), `Room.Notify_RoofChanged` / `Room.Notify_RoomShapeChanged` calls `MapChamberRegistry.RefreshForRoofChanged` / `MapChamberRegistry.RefreshForRoomShapeChanged`, transitioning `VC_WallVacuumChamber` to `Inoperable` (or `Unpowered` if unpowered) and auto-recovering to `Operational` once repaired.
  - Because `isAttachment = true`, destruction or deconstruction of the directly supporting wall follows RimWorld's native wall-attachment handling.
- **Graphic Offset Propagation in `Building_VacuumChamber`**:
  - `Building_VacuumChamber.GetOrCreateStateGraphics(CompProperties_VacuumChamber props)` must supply `def.graphicData` when instantiating each state's `Graphic_Multi` (instead of omitting `GraphicData`), ensuring `drawOffsetNorth/South/East/West` from `VC_WallVacuumChamber`'s XML `<graphicData>` are applied in all 3 visual states (`Unpowered`, `Operational`, `Inoperable`) while remaining cached in the immutable `StateGraphicSet` snapshot.

### 4.3 Power Consumption & ISO 3529 Physics

- **Power**: $P_{\text{draw}} = 250 \times L_{\text{speed}}\text{ [W]}$ (`250 W`–`12,500 W`), dynamically updated on spawn, signals, rare ticks, and dialog confirmation.
- **Physics**: Runs inside `CompTickRare()` (`\Delta t_h = 0.1\text{ h}`) strictly when `CurrentState == ChamberState.Operational`:
  - Volume: $V = \text{room.CellCount} \times 2.5\text{ [m}^3\text{]}$.
  - Speed: $S = 100 \times L_{\text{speed}}\text{ [m}^3\text{/h]}$.
  - Depressurization ($v_{\text{cur}} < v_{\text{target}}$): $v_{\text{next}} = 1 - (1 - v_{\text{cur}})\exp(-(S / V)\Delta t_h)$.
  - Pressurization ($v_{\text{cur}} > v_{\text{target}}$): $v_{\text{next}} = v_{\text{cur}}\exp(-(S / V)\Delta t_h)$, reinterpreting `pumpingSpeedLevel` as pressurization speed level.
  - Target bounds clamping, `1e-4` asymptotic snap, raw `Room.vacuum` access via `RoomSealUtility.GetRawVacuum`, and multi-chamber parallel stacking behave identically to `VC_VacuumChamber` (including mixing freestanding, wall-mounted, and floor-mounted chambers in the same room).

### 4.4 Planetary & Orbital Map Compatibility

- Reuses `MapComponent_VacuumTracker` and `VacuumPatches` identically on both orbital (`inVacuum == true`) and planetary (`inVacuum == false`) maps.
- **Room-Indexed Refresh (`MapChamberRegistry` & `ChamberRoomIndex`)**:
  - `CompVacuumChamber` registers and updates each spawned `VC_WallVacuumChamber` under its containing `Room` via `MapChamberRegistry.RegisterOrUpdate` (using `RoomSealUtility.EvaluateCellRoom`) and unregisters on `PostDeSpawn`.
  - `VacuumPatches` routes `Room.Notify_RoofChanged` and `Room.Notify_RoomShapeChanged` to `MapChamberRegistry.RefreshForRoofChanged` / `MapChamberRegistry.RefreshForRoomShapeChanged`, automatically refreshing wall-mounted chambers alongside all other `CompVacuumChamber` variants without `DefOf` registration or full-map `ListerThings` scans.

---

## 5. User Interface & Controls

Identical to [spec.md §5](./spec.md#5-user-interface--controls):
- **Gizmos**: `Target vacuum: {0}%` (`groupKey = 918273641`) and `Pumping speed: Lv {0}` / `Pressurization speed: Lv {0}` (`groupKey = 918273642`), supporting multi-selection across variants.
- **Dialog**: Opens `Dialog_ChamberValue` (`forcePause = true`, `[-]`, numeric text input, `[+]`, `Shift` step `10%` / `5` levels).
- **Inspect Pane**: Shows `State`, `Target vacuum`, `Room vacuum` (with volume in $\text{m}^3$), and active `Pumping speed` / `Pressurization speed` with flow rate and wattage.

---

## 6. Persistence (`ExposeData`)

- `CompVacuumChamber.PostExposeData()` saves/loads `targetVacuumPercent` (`0..100`) and `pumpingSpeedLevel` (`1..50`) identically for `VC_WallVacuumChamber`, including when minified inside `MinifiedThing` (`innerThing`).
- `MapComponent_VacuumTracker` persists planetary room vacuum levels identically.

---

## 7. Architecture, Complexity & Verification

### 7.1 Component Reuse & Minimal Delta

- **Reused without duplication**: `CompVacuumChamber`, `CompProperties_VacuumChamber`, `VacuumPhysics`, `ChamberState`, `ChamberTextures`, `Dialog_ChamberValue`, `RoomSealUtility`, `MapComponent_VacuumTracker`, `MapChamberRegistry`, `ChamberRoomIndex<TRoom, TChamber>`.
- **Shared enhancements**:
  - `Building_VacuumChamber`: Passes `def.graphicData` when resolving state `Graphic_Multi` instances so wall draw offsets render accurately for all states (`O(1)` cached lookup).
  - `MapChamberRegistry` + `ChamberRoomIndex<Room, CompVacuumChamber>`: Automatically supports any `ThingDef` with `CompVacuumChamber` (Open/Closed Principle) without `DefOf` registration or full-map `ListerThings` scans.
  - `RoomSealUtility` (`IsRoomSealedIndoors` / `EvaluateCellRoom`): Excludes doorway cells (`!room.IsDoorway`) consistently during both placement and state evaluation.

### 7.2 Complexity & Thread-Safety

- **Time Complexity**: $O(1)$ per chamber `CompTickRare()`; $O(1)$ `AllowsPlacing`; $O(\text{room.CellCount})$ `DrawGhost` with detached `[ThreadStatic]` buffer reuse; $O(1)$ empty/unoccupied fast path or $O(C_{\text{room}})$ on roof change and $O(C_{\text{room}} + R_c + C_{\text{null}})$ on room shape change via `MapChamberRegistry`.
- **Space Complexity**: $O(1)$ per wall-mounted chamber instance.
- **Thread-Safety**: Inherits `Volatile` / `Interlocked` synchronization in `Building_VacuumChamber` and `CompVacuumChamber`, `syncLock` / `Volatile.Read` in `ChamberRoomIndex`, per-room `RoomLocks` in `RoomSealUtility`, stateless `VacuumPhysics`, and detached `[ThreadStatic]` buffers (`drawCellBuffer` and `refreshBuffer`).

### 7.3 Acceptance Criteria Checklist

- [x] `1x1` rotatable wall-mounted building (`isAttachment = true`, `isEdifice = false`, `Standable`, `BuildingOnTop`), stuff-selectable (`Metallic`), Spacer-tier aesthetic with wall-side directional draw offsets (`North: +0.75`, `South: -0.60`, `West/East: ±0.65`).
- [x] Unlocked by `VC_VacuumChamber` research (`Spacer`, `AirConditioning`, `HiTechResearchBench`, `MultiAnalyzer`), construction skill `6`.
- [x] Power draw `250 W * pumpingSpeedLevel` (`250 W`–`12,500 W`).
- [x] Placement requires an attached wall (`Placeworker_AttachedToWall`), rejects water, doorways, and unsealed/outdoor locations, and ignores foundation/flooring/fertility/plantability indoors.
- [x] Target sealed indoor room perimeter highlighted in Spacer-cyan during placement, install blueprint selection, and selection.
- [x] Visual state transitions (`Unpowered > Inoperable > Operational`) reflect on the wall-offset sprites and auto-recover on wall/roof repair.
- [x] Target vacuum (`0%`–`100%`) and speed (`1`–`50`) UI dialogs pause the game and drive ISO 3529 evacuation/pressurization identically on orbital and planetary maps.
- [x] Localized in `English`, `Japanese`, and `ChineseTraditional`.

---

## 8. Sources & References

- **Requirements**: [requirements_wall_mounted.md](./requirements_wall_mounted.md), [requirements.md](./requirements.md)
- **Base Specification**: [spec.md](./spec.md)
- **RimWorld Core & Odyssey Defs**: `Data/Odyssey/Defs/ThingDefs_Buildings/Buildings_Orbital.xml` (`OxygenPump`), `Data/Core/Defs/ThingDefs_Buildings/Buildings_Furniture.xml` (`WallLamp`), `Data/Core/Languages/English/Keyed/Misc_Gameplay.xml` (`MustPlaceOnWall`).
- **RimWorld `1.7` API (`Krafs.Rimworld.Ref` `1.7.5014-unstable`)**: `RimWorld.Placeworker_AttachedToWall`, `Verse.AltitudeLayer.BuildingOnTop`, `Verse.BuildingProperties.isAttachment`, `Verse.BuildingProperties.isEdifice`, `Verse.GraphicData`.
- **ISO 3529-1**: Vacuum technology — Vocabulary — Part 1: General terms.
