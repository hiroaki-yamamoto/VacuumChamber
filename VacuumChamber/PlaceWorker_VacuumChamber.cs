using UnityEngine;
using Verse;

namespace VacuumChamber
{
  /// <summary>
  /// Validates placement of a Vacuum Chamber and renders the target sealed room outline
  /// both during placement and while selected: rejects water tiles and unsealed/outdoor locations,
  /// while permitting any roofed indoor tile regardless of foundation, flooring, fertility, or plantability.
  /// </summary>
  public class PlaceWorker_VacuumChamber : PlaceWorker
  {
    private const int MaxRetainedBufferCapacity = 1024;

    /// <summary>
    /// Spacer-cyan highlight color used to outline the sealed indoor room targeted by the chamber.
    /// </summary>
    private static readonly Color TargetRoomEdgeColor = new Color(0.25f, 0.85f, 1.0f, 0.75f);

    [ThreadStatic]
    private static List<IntVec3>? drawCellBuffer;

    /// <inheritdoc />
    public override AcceptanceReport AllowsPlacing(
      BuildableDef checkingDef,
      IntVec3 loc,
      Rot4 rot,
      Map map,
      Thing? thingToIgnore = null,
      Thing? thing = null)
    {
      if (map == null || !loc.InBounds(map))
      {
        return false;
      }

      TerrainDef? terrain = loc.GetTerrain(map);
      if (terrain == null || terrain.IsWater)
      {
        return new AcceptanceReport("VC_CannotPlaceOnWater".Translate());
      }

      if (!RoomSealUtility.IsCellSealedIndoors(loc, map, out _))
      {
        return new AcceptanceReport("VC_MustPlaceIndoors".Translate());
      }

      return AcceptanceReport.WasAccepted;
    }

    /// <summary>
    /// Highlights the perimeter of the sealed indoor room (region) that will be
    /// pressurized or depressurized when placing or selecting a Vacuum Chamber.
    /// </summary>
    public override void DrawGhost(
      ThingDef def,
      IntVec3 center,
      Rot4 rot,
      Color ghostCol,
      Thing? thing = null)
    {
      Map? map = ResolveDrawMap(thing);
      if (map == null || !center.InBounds(map))
      {
        return;
      }

      if (!RoomSealUtility.IsCellSealedIndoors(center, map, out Room? room) || room == null)
      {
        return;
      }

      // Detach thread-local buffer while drawing for reentrancy safety and pre-size to avoid resizes.
      List<IntVec3>? buffer = drawCellBuffer;
      drawCellBuffer = null;
      int cellCount = room.CellCount;
      if (buffer == null)
      {
        buffer = new List<IntVec3>(cellCount > 0 ? cellCount : 0);
      }
      else
      {
        buffer.Clear();
        if (buffer.Capacity < cellCount)
        {
          buffer.Capacity = cellCount;
        }
      }

      try
      {
        foreach (IntVec3 cell in room.Cells)
        {
          buffer.Add(cell);
        }

        if (buffer.Count > 0)
        {
          GenDraw.DrawFieldEdges(buffer, TargetRoomEdgeColor);
        }
      }
      finally
      {
        buffer.Clear();
        if (buffer.Capacity <= MaxRetainedBufferCapacity)
        {
          drawCellBuffer = buffer;
        }
      }
    }

    private static Map? ResolveDrawMap(Thing? thing)
    {
      if (thing != null && thing.Spawned)
      {
        return thing.Map;
      }

      return Find.CurrentMap;
    }
  }
}
