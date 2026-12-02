using Verse;
using UnityEngine;

namespace VacuumChamber
{
  /// <summary>
  /// Identifies which configurable setting a <see cref="Command_ChamberSetting"/> gizmo controls.
  /// </summary>
  public enum ChamberSettingKind
  {
    /// <summary>Controls the chamber's target vacuum percentage (0% to 100%).</summary>
    TargetVacuum,

    /// <summary>Controls the chamber's pumping / pressurization speed level (1 to max).</summary>
    PumpingSpeed,
  }

  /// <summary>
  /// Multi-selection-aware gizmo command for Vacuum Chamber settings.
  /// Groups across all chamber variants regardless of per-unit setting differences,
  /// updates the grouped gizmo label when values differ, and applies confirmed changes
  /// to every selected chamber.
  /// </summary>
  public class Command_ChamberSetting : Command
  {
    private readonly object syncLock = new object();
    private readonly CompVacuumChamber chamber;
    private readonly ChamberSettingKind settingKind;
    private readonly int initialSettingValue;
    private readonly bool isPressurizing;

    private List<CompVacuumChamber>? collectedChambers;
    private bool hasMixedValues;
    private bool hasMixedDirection;

    /// <summary>
    /// Initializes a new <see cref="Command_ChamberSetting"/> gizmo for <paramref name="chamber"/>.
    /// </summary>
    /// <param name="chamber">Owning chamber component.</param>
    /// <param name="settingKind">Setting controlled by this gizmo.</param>
    /// <param name="currentValue">Current integer value on <paramref name="chamber"/>.</param>
    /// <param name="isPressurizing">Whether <paramref name="chamber"/> is currently in pressurization mode.</param>
    /// <param name="gizmoGroupKey">Shared RimWorld gizmo group key.</param>
    public Command_ChamberSetting(
      CompVacuumChamber chamber,
      ChamberSettingKind settingKind,
      int currentValue,
      bool isPressurizing,
      int gizmoGroupKey)
    {
      this.chamber = chamber ?? throw new ArgumentNullException(nameof(chamber));
      this.settingKind = settingKind;
      initialSettingValue = currentValue;
      this.isPressurizing = isPressurizing;

      groupKey = gizmoGroupKey;
      groupKeyIgnoreContent = gizmoGroupKey;

      if (settingKind == ChamberSettingKind.TargetVacuum)
      {
        icon = ChamberTextures.SetVacuumLevelIcon;
        defaultDesc = "VC_SetVacuumLevel_Desc".Translate();
      }
      else
      {
        icon = ChamberTextures.SetPumpingSpeedIcon;
        defaultDesc = "VC_SetPumpingSpeed_Desc".Translate();
      }

      defaultLabel = ResolveMergedLabel();
    }

    /// <inheritdoc />
    public override void MergeWith(Gizmo other)
    {
      base.MergeWith(other);

      if (other is not Command_ChamberSetting otherCmd || otherCmd.settingKind != settingKind)
      {
        return;
      }

      lock (syncLock)
      {
        if (otherCmd.initialSettingValue != initialSettingValue)
        {
          hasMixedValues = true;
        }

        if (otherCmd.isPressurizing != isPressurizing)
        {
          hasMixedDirection = true;
        }

        defaultLabel = ResolveMergedLabel();
      }
    }

    /// <inheritdoc />
    public override bool InheritInteractionsFrom(Gizmo other)
    {
      if (other is Command_ChamberSetting otherCmd && otherCmd.settingKind == settingKind)
      {
        lock (syncLock)
        {
          collectedChambers ??= new List<CompVacuumChamber>();
          if (!collectedChambers.Contains(otherCmd.chamber))
          {
            collectedChambers.Add(otherCmd.chamber);
          }
        }
      }

      // Return false so ProcessInput opens a single dialog covering all collected chambers.
      return false;
    }

    /// <inheritdoc />
    public override void ProcessInput(Event ev)
    {
      base.ProcessInput(ev);

      List<CompVacuumChamber> targets;
      lock (syncLock)
      {
        int extraCount = collectedChambers?.Count ?? 0;
        targets = new List<CompVacuumChamber>(1 + extraCount) { chamber };
        if (collectedChambers != null)
        {
          for (int i = 0; i < collectedChambers.Count; i++)
          {
            CompVacuumChamber candidate = collectedChambers[i];
            if (!targets.Contains(candidate))
            {
              targets.Add(candidate);
            }
          }
        }
      }

      chamber.OpenSettingDialog(settingKind, targets);
    }

    private string ResolveMergedLabel()
    {
      if (settingKind == ChamberSettingKind.TargetVacuum)
      {
        return hasMixedValues
          ? "VC_SetVacuumLevel_MixedLabel".Translate()
          : "VC_SetVacuumLevel_Label".Translate(initialSettingValue);
      }

      bool usePressurizingLabel = !hasMixedDirection && isPressurizing;
      if (hasMixedValues)
      {
        string mixedKey = usePressurizingLabel
          ? "VC_SetPressurizationSpeed_MixedLabel"
          : "VC_SetPumpingSpeed_MixedLabel";
        return mixedKey.Translate();
      }

      string speedKey = usePressurizingLabel
        ? "VC_SetPressurizationSpeed_Label"
        : "VC_SetPumpingSpeed_Label";
      return speedKey.Translate(initialSettingValue);
    }
  }
}
