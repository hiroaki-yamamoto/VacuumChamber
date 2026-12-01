using System.Runtime.CompilerServices;
using Verse;

namespace VacuumChamber
{
  /// <summary>
  /// Shared, thread-safe helper for checking whether a cell or room is a sealed, roofed indoor space,
  /// reading raw unsanitized room vacuum without reflection, and performing atomic per-room vacuum updates.
  /// </summary>
  public static class RoomSealUtility
  {
    // Direct JIT-bound accessor to RimWorld's private Verse.Room.vacuum field (zero reflection / zero IL emit).
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "vacuum")]
    private static extern ref float RoomVacuumField(Room room);

    // Per-room private lock objects automatically reclaimed when the Room is garbage-collected.
    private static readonly ConditionalWeakTable<Room, object> RoomLocks =
      new ConditionalWeakTable<Room, object>();

    /// <summary>
    /// Reads the raw unsanitized <c>Room.vacuum</c> field with volatile visibility,
    /// bypassing RimWorld's 1% clamp and biome gate without reflection.
    /// </summary>
    /// <param name="room">Target room.</param>
    /// <returns>Raw vacuum fraction in [0, 1], or <c>0f</c> if <paramref name="room"/> is <c>null</c>.</returns>
    public static float GetRawVacuum(Room? room)
    {
      return room != null ? Volatile.Read(ref RoomVacuumField(room)) : 0f;
    }

    /// <summary>
    /// Determines whether <paramref name="room"/> is a valid, sealed indoor room (excluding doorways).
    /// </summary>
    /// <param name="room">The room to inspect.</param>
    /// <returns><c>true</c> if the room is enclosed, fully roofed, and not a doorway; otherwise <c>false</c>.</returns>
    public static bool IsRoomSealedIndoors(Room? room)
    {
      return room != null
        && !room.Dereferenced
        && !room.IsDoorway
        && !room.PsychologicallyOutdoors
        && !room.TouchesMapEdge
        && room.OpenRoofCount == 0;
    }

    /// <summary>
    /// Determines whether <paramref name="loc"/> on <paramref name="map"/> is roofed and inside a sealed indoor room.
    /// Uses a fast roof check before querying the room grid; sets <paramref name="room"/> to <c>null</c> if unroofed.
    /// </summary>
    /// <param name="loc">Map cell coordinates.</param>
    /// <param name="map">Target map.</param>
    /// <param name="room">Resolved room at <paramref name="loc"/>, or <c>null</c>.</param>
    /// <returns><c>true</c> if the cell is roofed and inside a sealed indoor room.</returns>
    public static bool IsCellSealedIndoors(IntVec3 loc, Map? map, out Room? room)
    {
      room = null;
      if (map == null || !loc.InBounds(map) || !map.roofGrid.Roofed(loc))
      {
        return false;
      }

      room = loc.GetRoom(map);
      return IsRoomSealedIndoors(room);
    }

    /// <summary>
    /// Resolves the containing <see cref="Room"/> at <paramref name="loc"/> (even when unroofed or outdoors)
    /// and reports whether the cell is currently sealed indoors.
    /// </summary>
    /// <param name="loc">Map cell coordinates.</param>
    /// <param name="map">Target map.</param>
    /// <param name="room">Containing room at <paramref name="loc"/>, or <c>null</c> if out of bounds or inside a wall.</param>
    /// <returns><c>true</c> if the cell is roofed and inside a sealed indoor room.</returns>
    public static bool EvaluateCellRoom(IntVec3 loc, Map? map, out Room? room)
    {
      room = null;
      if (map == null || !loc.InBounds(map))
      {
        return false;
      }

      room = loc.GetRoom(map);
      return map.roofGrid.Roofed(loc) && IsRoomSealedIndoors(room);
    }

    /// <summary>
    /// Atomically reads the raw vacuum of <paramref name="room"/>, applies one ISO 3529-1 physics step,
    /// and writes back the updated vacuum while holding a per-room lock.
    /// Prevents lost updates when multiple chambers operate on the same room concurrently.
    /// </summary>
    /// <param name="room">Target sealed room.</param>
    /// <param name="targetFraction">Target vacuum fraction in [0, 1].</param>
    /// <param name="pumpingSpeedLevel">Pumping or pressurization speed level.</param>
    /// <param name="deltaHours">Time step in in-game hours.</param>
    /// <param name="ceilingHeightMeters">Assumed ceiling height in meters.</param>
    /// <param name="speedPerLevel">Volumetric flow rate per level in m³/h.</param>
    /// <param name="resultingVacuum">The room's vacuum fraction after the atomic step.</param>
    /// <returns><c>true</c> if <paramref name="room"/> remained sealed indoors during the step; otherwise <c>false</c>.</returns>
    public static bool TryStepRoomVacuum(
      Room? room,
      float targetFraction,
      int pumpingSpeedLevel,
      float deltaHours,
      float ceilingHeightMeters,
      float speedPerLevel,
      out float resultingVacuum)
    {
      resultingVacuum = 0f;
      if (room == null)
      {
        return false;
      }

      object roomLock = RoomLocks.GetOrCreateValue(room);
      lock (roomLock)
      {
        if (!IsRoomSealedIndoors(room))
        {
          return false;
        }

        float currentVacuum = GetRawVacuum(room);
        if (currentVacuum == targetFraction)
        {
          resultingVacuum = currentVacuum;
          return true;
        }

        float nextVacuum = VacuumPhysics.ComputeNextVacuum(
          currentVacuum,
          targetFraction,
          room.CellCount,
          pumpingSpeedLevel,
          deltaHours,
          ceilingHeightMeters,
          speedPerLevel);

        if (nextVacuum != currentVacuum)
        {
          room.Vacuum = nextVacuum;
        }

        resultingVacuum = nextVacuum;
        return true;
      }
    }

    /// <summary>
    /// Vents any residual vacuum in <paramref name="room"/> back to <c>0f</c> in a thread-safe manner.
    /// Uses a lock-free fast path when raw vacuum is already zero.
    /// </summary>
    /// <param name="room">Room to vent.</param>
    public static void VentRoom(Room? room)
    {
      if (room == null || room.Dereferenced || GetRawVacuum(room) <= 0f)
      {
        return;
      }

      object roomLock = RoomLocks.GetOrCreateValue(room);
      lock (roomLock)
      {
        if (!room.Dereferenced && GetRawVacuum(room) > 0f)
        {
          room.Vacuum = 0f;
        }
      }
    }

    /// <summary>
    /// Safely restores a clamped saved vacuum fraction to <paramref name="room"/> if it is sealed indoors.
    /// </summary>
    /// <param name="room">Room to restore.</param>
    /// <param name="vacuum">Saved vacuum fraction.</param>
    /// <returns><c>true</c> if a positive vacuum fraction was applied; otherwise <c>false</c>.</returns>
    public static bool TryRestoreRoomVacuum(Room? room, float vacuum)
    {
      if (room == null || !float.IsFinite(vacuum) || vacuum <= 0f)
      {
        return false;
      }

      float clamped = Math.Clamp(vacuum, 0f, 1f);
      object roomLock = RoomLocks.GetOrCreateValue(room);
      lock (roomLock)
      {
        if (!IsRoomSealedIndoors(room))
        {
          return false;
        }

        room.Vacuum = clamped;
        return true;
      }
    }
  }
}
