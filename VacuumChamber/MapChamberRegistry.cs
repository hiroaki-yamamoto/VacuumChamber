using System.Runtime.CompilerServices;
using Verse;

namespace VacuumChamber
{
  /// <summary>
  /// Map-scoped, thread-safe registry of spawned <see cref="CompVacuumChamber"/> instances indexed by room.
  /// Automatically supports any <see cref="ThingDef"/> with <see cref="CompVacuumChamber"/> (Open/Closed Principle)
  /// without <c>DefOf</c> reflection or full-map <see cref="ListerThings"/> scans.
  /// </summary>
  public static class MapChamberRegistry
  {
    private const int MaxRetainedBufferCapacity = 256;

    private static readonly ConditionalWeakTable<Map, ChamberRoomIndex<Room, CompVacuumChamber>> MapIndices =
      new ConditionalWeakTable<Map, ChamberRoomIndex<Room, CompVacuumChamber>>();

    private static readonly Func<Room, bool> IsRoomDereferenced = static room => room.Dereferenced;

    [ThreadStatic]
    private static List<CompVacuumChamber>? refreshBuffer;

    /// <summary>
    /// Registers or updates the room association of <paramref name="chamber"/> on <paramref name="map"/>.
    /// </summary>
    /// <param name="map">Owning map.</param>
    /// <param name="chamber">Spawned chamber component.</param>
    /// <param name="room">Current containing room (including unroofed or outdoor rooms), or <c>null</c>.</param>
    public static void RegisterOrUpdate(Map? map, CompVacuumChamber? chamber, Room? room)
    {
      if (map == null || chamber == null)
      {
        return;
      }

      ChamberRoomIndex<Room, CompVacuumChamber> index = MapIndices.GetOrCreateValue(map);
      index.RegisterOrUpdate(chamber, room);
    }

    /// <summary>
    /// Unregisters <paramref name="chamber"/> from <paramref name="map"/>.
    /// </summary>
    /// <param name="map">Map the chamber was spawned on.</param>
    /// <param name="chamber">Despawning chamber component.</param>
    public static void Unregister(Map? map, CompVacuumChamber? chamber)
    {
      if (map == null || chamber == null)
      {
        return;
      }

      if (MapIndices.TryGetValue(map, out ChamberRoomIndex<Room, CompVacuumChamber>? index))
      {
        index.Unregister(chamber);
      }
    }

    /// <summary>
    /// Refreshes chambers currently located in <paramref name="room"/> after a roof change.
    /// Executes in O(1) when the map or room has no chambers, and O(C_room) otherwise.
    /// </summary>
    /// <param name="map">Target map.</param>
    /// <param name="room">Room whose roof changed.</param>
    public static void RefreshForRoofChanged(Map? map, Room? room)
    {
      if (map == null
        || room == null
        || !MapIndices.TryGetValue(map, out ChamberRoomIndex<Room, CompVacuumChamber>? index)
        || index.Count == 0)
      {
        return;
      }

      List<CompVacuumChamber> buffer = RentBuffer();
      try
      {
        index.CollectForRoofChanged(room, buffer);
        RefreshCollected(buffer);
      }
      finally
      {
        ReturnBuffer(buffer);
      }
    }

    /// <summary>
    /// Refreshes chambers affected by a shape change on <paramref name="room"/>
    /// (chambers in <paramref name="room"/>, unassigned chambers, and chambers in dereferenced rooms).
    /// </summary>
    /// <param name="map">Target map.</param>
    /// <param name="room">Room whose shape changed.</param>
    public static void RefreshForRoomShapeChanged(Map? map, Room? room)
    {
      if (map == null
        || !MapIndices.TryGetValue(map, out ChamberRoomIndex<Room, CompVacuumChamber>? index)
        || index.Count == 0)
      {
        return;
      }

      List<CompVacuumChamber> buffer = RentBuffer();
      try
      {
        index.CollectForRoomShapeChanged(room, IsRoomDereferenced, buffer);
        RefreshCollected(buffer);
      }
      finally
      {
        ReturnBuffer(buffer);
      }
    }

    /// <summary>
    /// Clears and detaches all chamber tracking state for a removed <paramref name="map"/>.
    /// </summary>
    /// <param name="map">Map being removed.</param>
    public static void ClearMap(Map? map)
    {
      if (map == null)
      {
        return;
      }

      if (MapIndices.TryGetValue(map, out ChamberRoomIndex<Room, CompVacuumChamber>? index))
      {
        index.Clear();
      }

      MapIndices.Remove(map);
    }

    private static void RefreshCollected(List<CompVacuumChamber> chambers)
    {
      for (int i = 0; i < chambers.Count; i++)
      {
        chambers[i].RefreshState();
      }
    }

    private static List<CompVacuumChamber> RentBuffer()
    {
      // Detach the thread-local buffer during use so reentrant refreshes remain safe.
      List<CompVacuumChamber>? buffer = refreshBuffer;
      refreshBuffer = null;
      return buffer ?? new List<CompVacuumChamber>();
    }

    private static void ReturnBuffer(List<CompVacuumChamber> buffer)
    {
      buffer.Clear();
      if (buffer.Capacity <= MaxRetainedBufferCapacity)
      {
        refreshBuffer = buffer;
      }
    }
  }
}
