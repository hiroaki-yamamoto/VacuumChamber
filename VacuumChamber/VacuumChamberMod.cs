using HarmonyLib;
using Verse;

namespace VacuumChamber
{
  /// <summary>
  /// Mod entry point that applies Harmony patches for Vacuum Chamber on RimWorld startup.
  /// Targets <see cref="VacuumPatches"/> directly instead of scanning all assembly types via reflection.
  /// </summary>
  [StaticConstructorOnStartup]
  public static class VacuumChamberMod
  {
    private const string HarmonyId = "hiroakiyamamoto.VacuumChamber";

    static VacuumChamberMod()
    {
      Harmony harmony = new Harmony(HarmonyId);
      harmony.CreateClassProcessor(typeof(VacuumPatches)).Patch();
    }
  }
}
