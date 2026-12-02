using System.Text;
using RimWorld;
using Verse;

namespace VacuumChamber
{
  /// <summary>
  /// Runtime component managing Vacuum Chamber state evaluation, dynamic power consumption,
  /// ISO 3529 room depressurization and pressurization, gizmos, inspect pane output, and save persistence.
  /// </summary>
  public class CompVacuumChamber : ThingComp
  {
    private const int TargetVacuumGizmoGroupKey = 918273641;
    private const int PumpingSpeedGizmoGroupKey = 918273642;
    private const float RareTickDeltaHours = (float)GenTicks.TickRareInterval / GenDate.TicksPerHour;
    private const int InspectStringInitialCapacity = 192;

    private int targetVacuumPercent = VacuumPhysics.MinVacuumPercent;
    private int pumpingSpeedLevel = VacuumPhysics.MinPumpingSpeedLevel;
    private int currentState = (int)ChamberState.Unpowered;
    private CompPowerTrader? powerComp;

    /// <summary>Gets the XML configuration properties for this chamber.</summary>
    public CompProperties_VacuumChamber Props => (CompProperties_VacuumChamber)props;

    /// <summary>Gets the current evaluated operating state.</summary>
    public ChamberState CurrentState => (ChamberState)Volatile.Read(ref currentState);

    /// <summary>Gets the configured target vacuum percentage in [0, 100].</summary>
    public int TargetVacuumPercent => Volatile.Read(ref targetVacuumPercent);

    /// <summary>Gets the configured pumping speed level in [1, maxPumpingSpeedLevel].</summary>
    public int PumpingSpeedLevel => Volatile.Read(ref pumpingSpeedLevel);

    /// <summary>Gets the target vacuum as a normalized fraction in [0.0, 1.0].</summary>
    public float TargetVacuumFraction => TargetVacuumPercent / 100f;

    /// <summary>Gets whether this chamber is currently inside a sealed room above target vacuum.</summary>
    public bool IsCurrentlyPressurizing
    {
      get
      {
        TryGetSealedRoomStatus(TargetVacuumPercent, out _, out _, out bool isPressurizing);
        return isPressurizing;
      }
    }

    /// <inheritdoc />
    public override void Initialize(CompProperties props)
    {
      base.Initialize(props);

      // Apply XML defaults once on component creation so minified/reinstalled chambers preserve player settings.
      CompProperties_VacuumChamber chamberProps = Props;
      Volatile.Write(
        ref targetVacuumPercent,
        VacuumPhysics.ClampTargetVacuumPercent(chamberProps.defaultTargetVacuum));
      Volatile.Write(
        ref pumpingSpeedLevel,
        VacuumPhysics.ClampPumpingSpeedLevel(
          chamberProps.defaultPumpingSpeedLevel,
          chamberProps.maxPumpingSpeedLevel));
    }

    /// <inheritdoc />
    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
      base.PostSpawnSetup(respawningAfterLoad);

      ClampSettings();
      ResolvePowerComp();
      UpdatePowerConsumption();
      RefreshState(forceDirtyMesh: false);
    }

    /// <inheritdoc />
    public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
    {
      MapChamberRegistry.Unregister(map, this);
      base.PostDeSpawn(map, mode);
    }

    /// <inheritdoc />
    public override void ReceiveCompSignal(string signal)
    {
      base.ReceiveCompSignal(signal);

      if (IsPowerOrStatusSignal(signal))
      {
        UpdatePowerConsumption();
        RefreshState();
      }
    }

    /// <inheritdoc />
    public override void CompTickRare()
    {
      base.CompTickRare();

      UpdatePowerConsumption();
      ChamberState state = RefreshStateCore(forceDirtyMesh: false, out Room? room);

      if (state != ChamberState.Operational || room == null || parent == null || !parent.Spawned)
      {
        return;
      }

      Map? map = parent.Map;
      if (map == null)
      {
        return;
      }

      if (!RoomSealUtility.TryStepRoomVacuum(
        room,
        TargetVacuumFraction,
        PumpingSpeedLevel,
        RareTickDeltaHours,
        Props.ceilingHeightMeters,
        Props.pumpingSpeedPerLevel,
        out float resultingVacuum))
      {
        return;
      }

      if (map.Biome is { inVacuum: false })
      {
        MapComponent_VacuumTracker? tracker = MapComponent_VacuumTracker.GetTracker(map);
        if (resultingVacuum > 0f)
        {
          tracker?.RegisterRoom(room);
        }
        else
        {
          tracker?.UnregisterRoom(room);
        }
      }
    }

    /// <summary>
    /// Re-evaluates <see cref="CurrentState"/> and dirties the map mesh whenever the visual state changes.
    /// </summary>
    /// <param name="forceDirtyMesh">If <c>true</c>, forces a map mesh rebuild even if the state is unchanged.</param>
    public void RefreshState(bool forceDirtyMesh = false)
    {
      RefreshStateCore(forceDirtyMesh, out _);
    }

    /// <summary>
    /// Sets the target vacuum percentage (clamped to [0, 100]) in a thread-safe manner.
    /// </summary>
    /// <param name="value">Requested target vacuum percentage.</param>
    public void SetTargetVacuumPercent(int value)
    {
      Volatile.Write(
        ref targetVacuumPercent,
        VacuumPhysics.ClampTargetVacuumPercent(value));
    }

    /// <summary>
    /// Sets the pumping/pressurization speed level (clamped to [1, maxPumpingSpeedLevel])
    /// and immediately updates power consumption.
    /// </summary>
    /// <param name="level">Requested pumping speed level.</param>
    public void SetPumpingSpeedLevel(int level)
    {
      Volatile.Write(
        ref pumpingSpeedLevel,
        VacuumPhysics.ClampPumpingSpeedLevel(level, Props.maxPumpingSpeedLevel));
      UpdatePowerConsumption();
    }

    /// <summary>
    /// Updates <see cref="CompPowerTrader.PowerOutput"/> to match the active pumping speed level.
    /// </summary>
    public void UpdatePowerConsumption()
    {
      CompPowerTrader? power = ResolvePowerComp();
      if (power == null)
      {
        return;
      }

      float desiredOutput = -VacuumPhysics.ComputePowerDrawWatts(
        PumpingSpeedLevel,
        Props.powerPerSpeedLevel);

      if (power.PowerOutput != desiredOutput)
      {
        power.PowerOutput = desiredOutput;
      }
    }

    /// <inheritdoc />
    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
      foreach (Gizmo gizmo in base.CompGetGizmosExtra())
      {
        yield return gizmo;
      }

      if (parent.Faction != Faction.OfPlayer)
      {
        yield break;
      }

      int targetPercent = TargetVacuumPercent;
      int speedLevel = PumpingSpeedLevel;
      TryGetSealedRoomStatus(targetPercent, out _, out _, out bool isPressurizing);

      yield return new Command_ChamberSetting(
        this,
        ChamberSettingKind.TargetVacuum,
        targetPercent,
        isPressurizing: false,
        TargetVacuumGizmoGroupKey);

      yield return new Command_ChamberSetting(
        this,
        ChamberSettingKind.PumpingSpeed,
        speedLevel,
        isPressurizing,
        PumpingSpeedGizmoGroupKey);
    }

    /// <inheritdoc />
    public override string CompInspectStringExtra()
    {
      StringBuilder sb = new StringBuilder(InspectStringInitialCapacity);
      int targetPercent = TargetVacuumPercent;
      int speedLevel = PumpingSpeedLevel;

      string stateKey = CurrentState switch
      {
        ChamberState.Operational => "VC_State_Operational",
        ChamberState.Inoperable => "VC_State_Inoperable",
        _ => "VC_State_Unpowered",
      };
      sb.Append(stateKey.Translate());

      sb.AppendLine();
      sb.Append("VC_Inspect_TargetVacuum".Translate(targetPercent));

      sb.AppendLine();
      bool hasSealedRoom = TryGetSealedRoomStatus(
        targetPercent,
        out Room? room,
        out float rawVacuum,
        out bool isPressurizing);

      if (hasSealedRoom && room != null)
      {
        double volumeM3 = VacuumPhysics.ComputeRoomVolumeM3(room.CellCount, Props.ceilingHeightMeters);
        sb.Append("VC_Inspect_RoomVacuum".Translate(
          (rawVacuum * 100f).ToString("F1"),
          volumeM3.ToString("F1")));
      }
      else
      {
        sb.Append("VC_Inspect_RoomVacuumOutdoors".Translate());
      }

      sb.AppendLine();
      double speedM3H = VacuumPhysics.ComputePumpingSpeedM3PerHour(
        speedLevel,
        Props.pumpingSpeedPerLevel);
      float watts = VacuumPhysics.ComputePowerDrawWatts(
        speedLevel,
        Props.powerPerSpeedLevel);
      string speedInspectKey = isPressurizing
        ? "VC_Inspect_PressurizationSpeed"
        : "VC_Inspect_PumpingSpeed";
      sb.Append(speedInspectKey.Translate(
        speedLevel,
        speedM3H.ToString("F0"),
        watts.ToString("F0")));

      return sb.ToString();
    }

    /// <inheritdoc />
    public override void PostExposeData()
    {
      base.PostExposeData();

      int target = TargetVacuumPercent;
      int speed = PumpingSpeedLevel;
      Scribe_Values.Look(ref target, "targetVacuumPercent", Props.defaultTargetVacuum);
      Scribe_Values.Look(ref speed, "pumpingSpeedLevel", Props.defaultPumpingSpeedLevel);

      if (Scribe.mode == LoadSaveMode.LoadingVars || Scribe.mode == LoadSaveMode.PostLoadInit)
      {
        Volatile.Write(ref targetVacuumPercent, VacuumPhysics.ClampTargetVacuumPercent(target));
        Volatile.Write(
          ref pumpingSpeedLevel,
          VacuumPhysics.ClampPumpingSpeedLevel(speed, Props.maxPumpingSpeedLevel));
      }
    }

    private void ClampSettings()
    {
      Volatile.Write(
        ref targetVacuumPercent,
        VacuumPhysics.ClampTargetVacuumPercent(TargetVacuumPercent));
      Volatile.Write(
        ref pumpingSpeedLevel,
        VacuumPhysics.ClampPumpingSpeedLevel(PumpingSpeedLevel, Props.maxPumpingSpeedLevel));
    }

    private ChamberState RefreshStateCore(bool forceDirtyMesh, out Room? sealedRoom)
    {
      sealedRoom = null;
      CompPowerTrader? power = ResolvePowerComp();
      bool isPowered = power != null && power.PowerOn;
      bool isSpawned = parent != null && parent.Spawned;
      Map? map = isSpawned ? parent!.Map : null;

      bool isSealedIndoors = false;
      if (isSpawned && map != null)
      {
        // Index under the true containing room (even if unroofed/outdoors) so roof/shape changes wake this chamber.
        isSealedIndoors = RoomSealUtility.EvaluateCellRoom(parent!.Position, map, out Room? actualRoom);
        MapChamberRegistry.RegisterOrUpdate(map, this, actualRoom);
        sealedRoom = isSealedIndoors ? actualRoom : null;
      }

      ChamberState nextState = VacuumPhysics.EvaluateState(isPowered, isSealedIndoors);
      int previousState = Interlocked.Exchange(ref currentState, (int)nextState);
      if ((previousState != (int)nextState || forceDirtyMesh) && map != null)
      {
        parent!.DirtyMapMesh(map);
      }

      return nextState;
    }

    private CompPowerTrader? ResolvePowerComp()
    {
      CompPowerTrader? existing = Volatile.Read(ref powerComp);
      if (existing != null || parent == null)
      {
        return existing;
      }

      CompPowerTrader? resolved = parent.GetComp<CompPowerTrader>();
      if (resolved == null)
      {
        return null;
      }

      return Interlocked.CompareExchange(ref powerComp, resolved, null) ?? resolved;
    }

    private bool TryGetSealedRoomStatus(
      int targetPercent,
      out Room? sealedRoom,
      out float rawVacuum,
      out bool isPressurizing)
    {
      if (parent != null
        && parent.Spawned
        && RoomSealUtility.IsCellSealedIndoors(parent.Position, parent.Map, out sealedRoom)
        && sealedRoom != null)
      {
        rawVacuum = RoomSealUtility.GetRawVacuum(sealedRoom);
        isPressurizing = VacuumPhysics.IsPressurizing(rawVacuum, targetPercent / 100f);
        return true;
      }

      sealedRoom = null;
      rawVacuum = 0f;
      isPressurizing = false;
      return false;
    }

    /// <summary>
    /// Opens the setting dialog for <paramref name="settingKind"/> targeting every chamber
    /// in <paramref name="targets"/>.
    /// </summary>
    /// <param name="settingKind">Setting to edit.</param>
    /// <param name="targets">All selected chambers in the grouped gizmo.</param>
    public void OpenSettingDialog(
      ChamberSettingKind settingKind,
      IReadOnlyList<CompVacuumChamber> targets)
    {
      if (targets == null || targets.Count == 0)
      {
        return;
      }

      if (settingKind == ChamberSettingKind.TargetVacuum)
      {
        OpenTargetVacuumDialog(targets);
        return;
      }

      OpenPumpingSpeedDialog(targets);
    }

    private void OpenTargetVacuumDialog(IReadOnlyList<CompVacuumChamber> targets)
    {
      int? initialValue = ResolveUniformSetting(targets, static target => target.TargetVacuumPercent);

      Find.WindowStack.Add(new Dialog_ChamberValue(
        "VC_Dialog_TargetVacuumTitle".Translate(),
        initialValue,
        VacuumPhysics.MinVacuumPercent,
        VacuumPhysics.MaxVacuumPercent,
        shiftStep: 10,
        unitSuffix: "%",
        summaryFormatter: value => "VC_Dialog_TargetSummary".Translate(value),
        onConfirm: value =>
        {
          for (int i = 0; i < targets.Count; i++)
          {
            CompVacuumChamber target = targets[i];
            if (target.parent != null && !target.parent.Destroyed)
            {
              target.SetTargetVacuumPercent(value);
            }
          }
        },
        mixedSummary: "VC_Dialog_MixedValues".Translate()));
    }

    private void OpenPumpingSpeedDialog(IReadOnlyList<CompVacuumChamber> targets)
    {
      int? initialLevel = ResolveUniformSetting(targets, static target => target.PumpingSpeedLevel);

      int effectiveMaxLevel = VacuumPhysics.MinPumpingSpeedLevel;
      bool allPressurizing = true;
      for (int i = 0; i < targets.Count; i++)
      {
        CompVacuumChamber target = targets[i];
        if (target.Props.maxPumpingSpeedLevel > effectiveMaxLevel)
        {
          effectiveMaxLevel = target.Props.maxPumpingSpeedLevel;
        }

        if (allPressurizing && !target.IsCurrentlyPressurizing)
        {
          allPressurizing = false;
        }
      }

      string titleKey = allPressurizing
        ? "VC_Dialog_PressurizationSpeedTitle"
        : "VC_Dialog_PumpingSpeedTitle";

      Find.WindowStack.Add(new Dialog_ChamberValue(
        titleKey.Translate(),
        initialLevel,
        VacuumPhysics.MinPumpingSpeedLevel,
        effectiveMaxLevel,
        shiftStep: 5,
        unitSuffix: string.Empty,
        summaryFormatter: level =>
        {
          double speed = VacuumPhysics.ComputePumpingSpeedM3PerHour(level, Props.pumpingSpeedPerLevel);
          float watts = VacuumPhysics.ComputePowerDrawWatts(level, Props.powerPerSpeedLevel);
          return "VC_Dialog_SpeedSummary".Translate(speed.ToString("F0"), watts.ToString("F0"));
        },
        onConfirm: level =>
        {
          for (int i = 0; i < targets.Count; i++)
          {
            CompVacuumChamber target = targets[i];
            if (target.parent != null && !target.parent.Destroyed)
            {
              target.SetPumpingSpeedLevel(level);
            }
          }
        },
        mixedSummary: "VC_Dialog_MixedValues".Translate()));
    }

    private static int? ResolveUniformSetting(
      IReadOnlyList<CompVacuumChamber> targets,
      Func<CompVacuumChamber, int> selector)
    {
      if (targets.Count == 0)
      {
        return null;
      }

      int first = selector(targets[0]);
      for (int i = 1; i < targets.Count; i++)
      {
        if (selector(targets[i]) != first)
        {
          return null;
        }
      }

      return first;
    }

    private static bool IsPowerOrStatusSignal(string signal)
    {
      return signal == CompPowerTrader.PowerTurnedOnSignal
        || signal == CompPowerTrader.PowerTurnedOffSignal
        || signal == CompFlickable.FlickedOnSignal
        || signal == CompFlickable.FlickedOffSignal
        || signal == CompBreakdownable.BreakdownSignal;
    }
  }
}
