---
id: spec_floor_mounted
title: Floor-Mounted Embedded Vacuum Chamber Detailed Specification
content: Detailed technical and functional specification for the floor-mounted embedded Vacuum Chamber variant (VC_FloorVacuumChamber).
importance: high
tags: rimworld, odyssey, specification, vacuum-chamber, floor-mounted, iso-3529
---

# Floor-Mounted Embedded Vacuum Chamber — Detailed Specification

## 1. Overview & Variant Identity

The **Floor-Mounted Embedded Vacuum Chamber** (`VC_FloorVacuumChamber`) is a flush, recessed sub-floor variant of the base [Vacuum Chamber](./spec.md) for RimWorld (`1.7`) + **Odyssey**. It provides identical ISO 3529-1 depressurization and pressurization control on both orbital and planetary maps while embedding into the floor (`altitudeLayer = FloorEmplacement`, `isEdifice = false`, `Standable`, `pathCost = 0`), leaving walkways, storage zones, and room layouts unobstructed.

| Attribute | Value |
| :--- | :--- |
| **Def Name** | `VC_FloorVacuumChamber` |
| **Variant Role** | Flush floor-embedded, zero-obstruction room pressure controller |
| **Target RimWorld Version** | `1.7` (verified against `1.7.5021` / `Krafs.Rimworld.Ref` `1.7.5014-unstable`) |
| **Required DLC & Dependencies** | `Ludeon.RimWorld.Odyssey`, `brrainz.harmony` |
| **Supported Languages** | `English`, `Japanese`, `ChineseTraditional` |
| **Base Specification** | [spec.md](./spec.md) |
| **Variant Requirements** | [requirements_floor_mounted.md](./requirements_floor_mounted.md) |

---

## 2. Directory Layout & Required Resources

### 2.1 Variant Asset & Definition Additions

```text
VacuumChamber/ (Mod Root)
├── 1.7/Defs/
│   └── ThingDefs_Buildings/
│       └── Buildings_VacuumChamber.xml         (adds ThingDef VC_FloorVacuumChamber)
├── Textures/
│   └── Things/Building/FloorVacuumChamber/
│       ├── FloorVacuumChamber_MenuIcon.png
│       ├── Unpowered/
│       │   ├── FloorVacuumChamber_Unpowered_{north,east,south,west}.png
│       │   └── FloorVacuumChamber_Unpowered_{north,east,south,west}m.png
│       ├── Operational/
│       │   ├── FloorVacuumChamber_Operational_{north,east,south,west}.png
│       │   └── FloorVacuumChamber_Operational_{north,east,south,west}m.png
│       └── Inoperable/
│           ├── FloorVacuumChamber_Inoperable_{north,east,south,west}.png
│           └── FloorVacuumChamber_Inoperable_{north,east,south,west}m.png
├── Languages/
│   ├── English/DefInjected/ThingDef/Buildings_VacuumChamber.xml            (+ VC_FloorVacuumChamber)
│   ├── Japanese/DefInjected/ThingDef/Buildings_VacuumChamber.xml           (+ VC_FloorVacuumChamber)
│   └── ChineseTraditional/DefInjected/ThingDef/Buildings_VacuumChamber.xml (+ VC_FloorVacuumChamber)
└── VacuumChamber/
    ├── VacuumChamberDefOf.cs       (add VC_FloorVacuumChamber)
    ├── VacuumPatches.cs            (include VC_FloorVacuumChamber in RefreshChambersOnMap)
    └── PlaceWorker_VacuumChamber.cs (reject doorway cells for non-edifice floor placement)
```

### 2.2 Texture Assets & Visual Design

1. **Object Textures (`Graphic_Multi`, 4 cardinal directions + `_m` masks)**:
   - Uses `ShaderTypeDefOf.CutoutComplex` with `_m` mask textures so metallic `stuff` tints the recessed frame and floor grating (`DrawColor`) while indicator strips and recessed turbine/duct cores keep their accent colors (`DrawColorTwo`).
   - **Visual States**:
     - **Unpowered** (`FloorVacuumChamber_Unpowered`): Darkened indicator strip, closed sub-floor louver blades.
     - **Operational** (`FloorVacuumChamber_Operational`): Lit Spacer-cyan/blue status strip, open/active recessed intake grille.
     - **Inoperable** (`FloorVacuumChamber_Inoperable`): Amber/red warning strip indicating an unsealed/outdoor room condition.
   - **Flush Floor Perspective**:
     - Top-down recessed bevel and grate design (`drawSize = (1,1)`, zero vertical shadow/offset) so pawns, dropped items, and furniture draw cleanly on top of it at higher altitude layers.
   - **Menu Icon**: `Textures/Things/Building/FloorVacuumChamber/FloorVacuumChamber_MenuIcon.png` for the Architect menu and minified item representation.
2. **Command Button Textures**:
   - Reuses `Textures/UI/Commands/VacuumChamber_SetVacuumLevel.png` and `Textures/UI/Commands/VacuumChamber_SetPumpingSpeed.png` via `ChamberTextures`.

### 2.3 Localization Additions

- **`DefInjected/ThingDef/Buildings_VacuumChamber.xml`** (`English`, `Japanese`, `ChineseTraditional`):
  - `VC_FloorVacuumChamber.label`: e.g., `floor-mounted vacuum chamber` / `床埋め込み真空チャンバー` / `嵌入式地板真空室裝置`.
  - `VC_FloorVacuumChamber.description`: Explains flush sub-floor installation, zero movement penalty, indoor/power requirements, auto-halt/recovery on breach, and `250 W` / `100 m³/h` scaling per speed level.
- **`Keyed/VacuumChamber_Keys.xml`**:
  - Existing gizmo, dialog, inspect-pane, and placement keys (`VC_CannotPlaceOnWater`, `VC_MustPlaceIndoors`, etc.) are shared without duplication.

---

## 3. Game Definitions (XML Defs)

Defined in `1.7/Defs/ThingDefs_Buildings/Buildings_VacuumChamber.xml` alongside `VC_VacuumChamber`:

- **`ParentName`**: `BuildingBase`
- **`defName`**: `VC_FloorVacuumChamber`
- **`thingClass`**: `VacuumChamber.Building_VacuumChamber`
- **`label`**: `floor-mounted vacuum chamber`
- **`size`**: `(1,1)`
- **`rotatable`**: `true`
- **`defaultPlacingRot`**: `South`
- **`tickerType`**: `Rare` (`250` ticks = `0.1` in-game hours)
- **`drawerType`**: `MapMeshOnly`
- **`altitudeLayer`**: `FloorEmplacement` (renders above terrain/floors and below pawns, items, and `Building`-layer edifices)
- **`passability`**: `Standable` (`pathCost = 0`, `fillPercent = 0`)
- **`castEdgeShadows`**: `false`
- **`coversFloor`**: `false`
- **`neverOverlapFloors`**: `false`
- **`canOverlapZones`**: `true`
- **`clearBuildingArea`**: `false` (avoids destroying existing non-conflicting floor/passable fixtures on the same cell)
- **`minifiedDef`**: `MinifiedThing` (`thingCategories`: `<li>BuildingsMisc</li>`)
- **`designationCategory`**: `Odyssey` (`uiOrder = 2512`, ordered after `VC_VacuumChamber` at `2510` and `VC_WallVacuumChamber` at `2511`)
- **`researchPrerequisites`**: `<li>VC_VacuumChamber</li>` (unlocked by the shared `Spacer` research project)
- **`constructionSkillPrerequisite`**: `6`
- **`uiIconPath`**: `Things/Building/FloorVacuumChamber/FloorVacuumChamber_MenuIcon`
- **`graphicData`**:
  - `texPath`: `Things/Building/FloorVacuumChamber/Unpowered/FloorVacuumChamber_Unpowered`
  - `graphicClass`: `Graphic_Multi`
  - `shaderType`: `CutoutComplex`
  - `drawSize`: `(1,1)`
  - `damageData.enabled`: `false`
- **`building`**:
  - `isEdifice`: `false`
  - `destroySound`: `BuildingDestroyed_Metal_Small`

#### Stat Bases (`<statBases>`)

| Stat | Value | Rationale |
| :--- | :---: | :--- |
| `MaxHitPoints` | `150` | Reinforced sub-floor armored housing matching base unit |
| `WorkToBuild` | `3500` | Matches base chamber assembly time |
| `Mass` | `25` | Equivalent full-capacity sub-floor turbine assembly |
| `Flammability` | `0.2` | Consistent Spacer-tier fire resistance |
| `Beauty` | `-2` | Flush grate is less intrusive than standing machinery (`-2` vs `-4`) |

#### Manufacturing Material (`Stuff`) & Cost

- **`stuffCategories`**: `<li>Metallic</li>`
- **`costStuffCount`**: `60`
- **`costList`**:
  - `ComponentIndustrial`: `3`
  - `ComponentSpacer`: `1`

#### Terrain Independence

- **`<terrainAffordanceNeeded IsNull="True" />`**
- **`<useStuffTerrainAffordance>false</useStuffTerrainAffordance>`**
  Ensures the floor-embedded unit can be installed on any indoor non-water tile regardless of foundation presence, flooring, fertility, or plantability.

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
   - `unpoweredTexPath`: `Things/Building/FloorVacuumChamber/Unpowered/FloorVacuumChamber_Unpowered`
   - `operationalTexPath`: `Things/Building/FloorVacuumChamber/Operational/FloorVacuumChamber_Operational`
   - `inoperableTexPath`: `Things/Building/FloorVacuumChamber/Inoperable/FloorVacuumChamber_Inoperable`

#### PlaceWorkers

- `<placeWorkers>`:
  - `<li>VacuumChamber.PlaceWorker_VacuumChamber</li>`
- `drawPlaceWorkersWhileSelected`: `true`
- `drawPlaceWorkersWhileInstallBlueprintSelected`: `true`

---

## 4. Functional & Behavioral Specification

### 4.1 Placement Rules & Doorway/Wall Edge Cases

1. **Non-Water & Sealed Indoor Validation (`PlaceWorker_VacuumChamber.AllowsPlacing`)**:
   - Rejects out-of-bounds cells and water tiles (`terrain == null || terrain.IsWater`, returning `VC_CannotPlaceOnWater`).
   - Requires `RoomSealUtility.IsCellSealedIndoors(loc, map, out Room? room)` to succeed (`VC_MustPlaceIndoors` on failure).
   - **Doorway Exclusion (Critical for `isEdifice = false`)**:
     - Because `VC_FloorVacuumChamber` sets `isEdifice = false`, RimWorld's edifice conflict check alone would otherwise allow placement onto a `Door` or `VacBarrier` cell (`room.IsDoorway == true`, `room.CellCount == 1`).
     - `PlaceWorker_VacuumChamber.AllowsPlacing` (and `DrawGhost`) must reject cells where `room == null || room.IsDoorway` (returning `VC_MustPlaceIndoors`), preventing a floor chamber from binding to a 1-tile doorway instead of an enclosed room.
     - Existing wall cells (`loc.GetRoom(map) == null`) are naturally rejected with `VC_MustPlaceIndoors`.
   - Foundation presence, flooring, soil fertility, and plantability are never checked and never block placement.
2. **Target Room Perimeter Highlighting (`DrawGhost`)**:
   - Renders the Spacer-cyan (`(0.25f, 0.85f, 1.0f, 0.75f)`) outline around `room.Cells` during placement, install blueprint selection, and building selection (when `!room.IsDoorway`).

### 4.2 Operating State Machine, Priority & Post-Placement Obstruction

- Evaluates `ChamberState` (`Unpowered > Inoperable > Operational`) via `VacuumPhysics.EvaluateState(isPowered, isSealedIndoors)` at spawn, on power/flick/breakdown signals, on `CompTickRare()`, and on `Room.Notify_RoofChanged` / `Room.Notify_RoomShapeChanged`.
- **Wall/Roof Breach & Post-Placement Obstruction**:
  - If the room loses its walls or roof, `CompVacuumChamber` transitions to `Inoperable` (or `Unpowered` if unpowered), and auto-recovers to `Operational` when sealed again.
  - Because `isEdifice = false`, if a player later constructs an impassable wall or door directly on top of an already-installed `VC_FloorVacuumChamber`, `loc.GetRoom(map)` becomes `null` or `IsDoorway` (`CompVacuumChamber` should also guard against `room.IsDoorway` when evaluating operational room seal), cleanly placing the embedded unit into `Inoperable` (or `Unpowered`) without throwing exceptions.

### 4.3 Power Consumption & ISO 3529 Physics

- **Power**: $P_{\text{draw}} = 250 \times L_{\text{speed}}\text{ [W]}$ (`250 W`–`12,500 W`), dynamically updated on spawn, signals, rare ticks, and dialog confirmation.
- **Physics**: Runs inside `CompTickRare()` (`\Delta t_h = 0.1\text{ h}`) strictly when `CurrentState == ChamberState.Operational`:
  - Volume: $V = \text{room.CellCount} \times 2.5\text{ [m}^3\text{]}$.
  - Speed: $S = 100 \times L_{\text{speed}}\text{ [m}^3\text{/h]}$.
  - Depressurization ($v_{\text{cur}} < v_{\text{target}}$): $v_{\text{next}} = 1 - (1 - v_{\text{cur}})\exp(-(S / V)\Delta t_h)$.
  - Pressurization ($v_{\text{cur}} > v_{\text{target}}$): $v_{\text{next}} = v_{\text{cur}}\exp(-(S / V)\Delta t_h)$, reinterpreting `pumpingSpeedLevel` as pressurization speed level.
  - Target bounds clamping, `1e-4` asymptotic snap, raw `Room.vacuum` access via `RoomSealUtility.GetRawVacuum`, and multi-chamber parallel stacking behave identically to `VC_VacuumChamber` (including combining freestanding, wall-mounted, and floor-mounted chambers inside the same room).

### 4.4 Planetary & Orbital Map Compatibility

- Reuses `MapComponent_VacuumTracker` and `VacuumPatches` identically on both orbital (`inVacuum == true`) and planetary (`inVacuum == false`) maps.
- **`VacuumChamberDefOf` & `VacuumPatches.RefreshChambersOnMap`**:
  - `VacuumChamberDefOf` adds `public static ThingDef? VC_FloorVacuumChamber;`.
  - `VacuumPatches.RefreshChambersOnMap(Map)` iterates all registered Vacuum Chamber `ThingDef`s (`VC_VacuumChamber` and variants) via `map.listerThings.ThingsOfDef` so roof/shape events immediately refresh floor-embedded chambers as well.

---

## 5. User Interface & Controls

Identical to [spec.md §5](./spec.md#5-user-interface--controls):
- **Gizmos**: `Target vacuum: {0}%` (`groupKey = 918273641`) and `Pumping speed: Lv {0}` / `Pressurization speed: Lv {0}` (`groupKey = 918273642`), supporting multi-selection across variants.
- **Dialog**: Opens `Dialog_ChamberValue` (`forcePause = true`, `[-]`, numeric text input, `[+]`, `Shift` step `10%` / `5` levels).
- **Inspect Pane**: Shows `State`, `Target vacuum`, `Room vacuum` (with volume in $\text{m}^3$), and active `Pumping speed` / `Pressurization speed` with flow rate and wattage.
- **Selection Note**: Because `VC_FloorVacuumChamber` sits on `FloorEmplacement` (`isEdifice = false`) and may coexist beneath zones or furniture, RimWorld's standard multi-click tile selection cycles through items, furniture, and the embedded floor chamber on the same cell.

---

## 6. Persistence (`ExposeData`)

- `CompVacuumChamber.PostExposeData()` saves/loads `targetVacuumPercent` (`0..100`) and `pumpingSpeedLevel` (`1..50`) identically for `VC_FloorVacuumChamber`, including when minified inside `MinifiedThing` (`innerThing`).
- `MapComponent_VacuumTracker` persists planetary room vacuum levels identically.

---

## 7. Architecture, Complexity & Verification

### 7.1 Component Reuse & Minimal Delta

- **Reused without duplication**: `Building_VacuumChamber`, `CompVacuumChamber`, `CompProperties_VacuumChamber`, `VacuumPhysics`, `ChamberState`, `ChamberTextures`, `Dialog_ChamberValue`, `RoomSealUtility`, `MapComponent_VacuumTracker`.
- **Shared enhancements**:
  - `VacuumChamberDefOf` + `VacuumPatches.RefreshChambersOnMap`: Support all chamber `ThingDef`s in `O(\sum C_i)` time with zero per-call heap allocations.
  - `PlaceWorker_VacuumChamber` / `CompVacuumChamber`: Exclude `room.IsDoorway` so non-edifice floor chambers cannot target 1-tile doorways during placement or operation.

### 7.2 Complexity & Thread-Safety

- **Time Complexity**: $O(1)$ per chamber `CompTickRare()`; $O(1)$ `AllowsPlacing`; $O(\text{room.CellCount})$ `DrawGhost` with `[ThreadStatic]` buffer reuse; $O(\sum C_i)$ map refresh on room events.
- **Space Complexity**: $O(1)$ per floor-embedded chamber instance.
- **Thread-Safety**: Inherits `Volatile` / `Interlocked` synchronization in `Building_VacuumChamber` and `CompVacuumChamber`, stateless `VacuumPhysics`, and `[ThreadStatic]` `drawCellBuffer`.

### 7.3 Acceptance Criteria Checklist

- [ ] `1x1` rotatable floor-embedded building (`altitudeLayer = FloorEmplacement`, `isEdifice = false`, `Standable`, `pathCost = 0`, `clearBuildingArea = false`, `canOverlapZones = true`), stuff-selectable (`Metallic`), Spacer-tier recessed grate aesthetic.
- [ ] Unlocked by `VC_VacuumChamber` research (`Spacer`, `AirConditioning`, `HiTechResearchBench`, `MultiAnalyzer`), construction skill `6`.
- [ ] Power draw `250 W * pumpingSpeedLevel` (`250 W`–`12,500 W`).
- [ ] Placement rejects water, doorways, walls, and unsealed/outdoor locations, while permitting any sealed indoor tile regardless of foundation, flooring, fertility, or plantability.
- [ ] Target sealed indoor room perimeter highlighted in Spacer-cyan during placement, install blueprint selection, and selection.
- [ ] Visual state transitions (`Unpowered > Inoperable > Operational`) reflect on the floor-embedded sprites and auto-recover on wall/roof repair.
- [ ] Target vacuum (`0%`–`100%`) and speed (`1`–`50`) UI dialogs pause the game and drive ISO 3529 evacuation/pressurization identically on orbital and planetary maps.
- [ ] Localized in `English`, `Japanese`, and `ChineseTraditional`.

---

## 8. Sources & References

- **Requirements**: [requirements_floor_mounted.md](./requirements_floor_mounted.md), [requirements.md](./requirements.md)
- **Base Specification**: [spec.md](./spec.md)
- **RimWorld Core Defs**: `Data/Core/Defs/ThingDefs_Buildings/Buildings_Power.xml` (`HiddenConduit`), `Data/Core/Defs/ThingDefs_Buildings/Buildings_Misc.xml` (`FloorEtching`), `Data/Anomaly/Defs/ThingDefs_Buildings/Buildings_PsychicRituals.xml` (`PsychicRitualSpot`).
- **RimWorld `1.7` API (`Krafs.Rimworld.Ref` `1.7.5014-unstable`)**: `Verse.AltitudeLayer.FloorEmplacement`, `Verse.BuildingProperties.isEdifice`, `Verse.ThingDef.clearBuildingArea`, `Verse.ThingDef.canOverlapZones`, `Verse.ThingDef.coversFloor`, `Verse.ThingDef.neverOverlapFloors`, `Verse.Room.IsDoorway`.
- **ISO 3529-1**: Vacuum technology — Vocabulary — Part 1: General terms.
