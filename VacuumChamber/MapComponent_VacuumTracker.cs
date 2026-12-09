using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using RimWorld;
using Verse;

namespace VacuumChamber
{
  /// <summary>
  /// Tracks sealed planetary rooms containing active vacuum so Odyssey vacuum mechanics
  /// (room equalization, overlay rendering, pawn exposure, fire suppression, and persistence)
  /// operate cleanly on non-orbital maps without leaking outdoors.
  /// </summary>
  public class MapComponent_VacuumTracker : MapComponent
  {
    private const int SweepIntervalTicks = 250;
    private const int InitialRoomCapacity = 4;

    private static readonly ConditionalWeakTable<Map, MapComponent_VacuumTracker> MapTrackers =
      new ConditionalWeakTable<Map, MapComponent_VacuumTracker>();

    // Fine-grained concurrent set for lock-free steady-state reads and allocation-free sweeps.
    private readonly ConcurrentDictionary<Room, byte> trackedRooms =
      new ConcurrentDictionary<Room, byte>(Environment.ProcessorCount, InitialRoomCapacity);

    // Guards save/load staging buffers only (never held during RimWorld room/component mutations).
    private readonly object scribeSync = new object();

    // Guards lazy subscription/detachment of map.events listeners for planetary maps.
    private readonly object eventSync = new object();

    private int activeRoomCount;
    private int mapRemoved;
    private VacuumComponent? cachedVacuumComponent;
    private MapEventSubscription? eventSubscription;

    // Save/load staging buffers for planetary room vacuum levels.
    private List<IntVec3> savedRoomCells = new List<IntVec3>();
    private List<float> savedRoomVacuums = new List<float>();

    /// <summary>
    /// Initializes a new instance of <see cref="MapComponent_VacuumTracker"/> for <paramref name="map"/>.
    /// </summary>
    /// <param name="map">Owning RimWorld map.</param>
    public MapComponent_VacuumTracker(Map map)
      : base(map)
    {
      if (map != null)
      {
        MapTrackers.AddOrUpdate(map, this);
      }
    }

    private bool IsPlanetaryMap => map?.Biome is { inVacuum: false };

    /// <summary>
    /// Retrieves the <see cref="MapComponent_VacuumTracker"/> for <paramref name="map"/> in O(1) time.
    /// </summary>
    /// <param name="map">Target map.</param>
    /// <returns>The tracker instance, or <c>null</c> if unavailable.</returns>
    public static MapComponent_VacuumTracker? GetTracker(Map? map)
    {
      if (map == null)
      {
        return null;
      }

      if (MapTrackers.TryGetValue(map, out MapComponent_VacuumTracker? tracker))
      {
        return tracker;
      }

      tracker = map.GetComponent<MapComponent_VacuumTracker>();
      if (tracker != null)
      {
        MapTrackers.AddOrUpdate(map, tracker);
      }

      return tracker;
    }

    /// <summary>
    /// Returns <c>true</c> if <paramref name="map"/> currently tracks at least one depressurized planetary room.
    /// Executes in lock-free O(1) time.
    /// </summary>
    /// <param name="map">Target map.</param>
    /// <returns><c>true</c> when planetary vacuum tracking is active on <paramref name="map"/>.</returns>
    public static bool HasActiveVacuumOnMap(Map? map)
    {
      return map != null
        && MapTrackers.TryGetValue(map, out MapComponent_VacuumTracker? tracker)
        && Volatile.Read(ref tracker.activeRoomCount) > 0;
    }

    /// <summary>
    /// Registers a sealed indoor room on a planetary map as containing vacuum.
    /// Uses a lock-free O(1) fast path when the room is already tracked.
    /// </summary>
    /// <param name="room">Room to track.</param>
    public void RegisterRoom(Room? room)
    {
      if (room == null || !IsPlanetaryMap || !RoomSealUtility.IsRoomSealedIndoors(room))
      {
        return;
      }

      if (trackedRooms.ContainsKey(room))
      {
        return;
      }

      if (trackedRooms.TryAdd(room, 0))
      {
        Interlocked.Increment(ref activeRoomCount);
        DirtyVacuumComponent();
      }
    }

    /// <summary>
    /// Removes a planetary room from vacuum tracking and marks the map's vacuum component dirty if removed.
    /// Uses a lock-free O(1) fast path when no rooms are tracked or the room is not registered.
    /// </summary>
    /// <param name="room">Room to remove from tracking.</param>
    public void UnregisterRoom(Room? room)
    {
      if (room == null
        || !IsPlanetaryMap
        || Volatile.Read(ref activeRoomCount) == 0
        || !trackedRooms.ContainsKey(room))
      {
        return;
      }

      if (trackedRooms.TryRemove(room, out _))
      {
        Interlocked.Decrement(ref activeRoomCount);
        DirtyVacuumComponent();
      }
    }

    /// <summary>
    /// Vents any vacuum from an unsealed planetary room and removes it from tracking.
    /// </summary>
    /// <param name="room">Room that lost its roof or enclosure.</param>
    public void NotifyRoomUnsealed(Room? room)
    {
      if (room == null || !IsPlanetaryMap)
      {
        return;
      }

      RoomSealUtility.VentRoom(room);
      UnregisterRoom(room);
    }

    /// <inheritdoc />
    public override void MapComponentTick()
    {
      base.MapComponentTick();

      if (!IsPlanetaryMap
        || Volatile.Read(ref activeRoomCount) == 0
        || !map.IsHashIntervalTick(SweepIntervalTicks))
      {
        return;
      }

      bool removedAny = false;
      foreach (KeyValuePair<Room, byte> entry in trackedRooms)
      {
        Room room = entry.Key;
        if (!room.Dereferenced
          && RoomSealUtility.IsRoomSealedIndoors(room)
          && RoomSealUtility.GetRawVacuum(room) > 0f)
        {
          continue;
        }

        if (trackedRooms.TryRemove(room, out _))
        {
          Interlocked.Decrement(ref activeRoomCount);
          removedAny = true;
          RoomSealUtility.VentRoom(room);
        }
      }

      if (removedAny)
      {
        DirtyVacuumComponent();
      }
    }

    /// <inheritdoc />
    public override void ExposeData()
    {
      base.ExposeData();

      lock (scribeSync)
      {
        if (Scribe.mode == LoadSaveMode.Saving)
        {
          savedRoomCells.Clear();
          savedRoomVacuums.Clear();

          if (IsPlanetaryMap && Volatile.Read(ref activeRoomCount) > 0)
          {
            foreach (KeyValuePair<Room, byte> entry in trackedRooms)
            {
              Room room = entry.Key;
              if (room.Dereferenced || !RoomSealUtility.IsRoomSealedIndoors(room))
              {
                continue;
              }

              float rawVacuum = RoomSealUtility.GetRawVacuum(room);
              if (rawVacuum <= 0f)
              {
                continue;
              }

              using IEnumerator<IntVec3> cellEnum = room.Cells.GetEnumerator();
              if (cellEnum.MoveNext())
              {
                savedRoomCells.Add(cellEnum.Current);
                savedRoomVacuums.Add(rawVacuum);
              }
            }
          }
        }

        Scribe_Collections.Look(ref savedRoomCells, "savedRoomCells", LookMode.Value);
        Scribe_Collections.Look(ref savedRoomVacuums, "savedRoomVacuums", LookMode.Value);

        if (Scribe.mode == LoadSaveMode.LoadingVars)
        {
          savedRoomCells ??= new List<IntVec3>();
          savedRoomVacuums ??= new List<float>();
        }
        else if (Scribe.mode == LoadSaveMode.Saving)
        {
          // Release staged save entries immediately after serialization completes.
          savedRoomCells.Clear();
          savedRoomVacuums.Clear();
        }
      }
    }

    /// <inheritdoc />
    public override void FinalizeInit()
    {
      base.FinalizeInit();

      if (!IsPlanetaryMap)
      {
        ClearSavedBuffers();
        return;
      }

      List<IntVec3> cellsToRestore;
      List<float> vacuumsToRestore;
      lock (scribeSync)
      {
        if (savedRoomCells.Count == 0 || savedRoomCells.Count != savedRoomVacuums.Count)
        {
          savedRoomCells.Clear();
          savedRoomVacuums.Clear();
          return;
        }

        cellsToRestore = new List<IntVec3>(savedRoomCells);
        vacuumsToRestore = new List<float>(savedRoomVacuums);
        savedRoomCells.Clear();
        savedRoomVacuums.Clear();
      }

      for (int i = 0; i < cellsToRestore.Count; i++)
      {
        IntVec3 cell = cellsToRestore[i];
        float vacuum = vacuumsToRestore[i];
        if (!cell.InBounds(map))
        {
          continue;
        }

        Room? room = cell.GetRoom(map);
        if (RoomSealUtility.TryRestoreRoomVacuum(room, vacuum))
        {
          RegisterRoom(room);
        }
      }
    }

    /// <inheritdoc />
    public override void MapRemoved()
    {
      base.MapRemoved();

      Volatile.Write(ref mapRemoved, 1);
      DetachVacuumEvents();

      // Remove entries via TryRemove to preserve exact 1-to-1 accounting on activeRoomCount.
      foreach (KeyValuePair<Room, byte> entry in trackedRooms)
      {
        if (trackedRooms.TryRemove(entry.Key, out _))
        {
          Interlocked.Decrement(ref activeRoomCount);
        }
      }

      ClearSavedBuffers();
      Volatile.Write(ref cachedVacuumComponent, null);

      if (map != null)
      {
        MapChamberRegistry.ClearMap(map);
        MapTrackers.Remove(map);
      }
    }

    private void ClearSavedBuffers()
    {
      lock (scribeSync)
      {
        savedRoomCells.Clear();
        savedRoomVacuums.Clear();
      }
    }

    private void DirtyVacuumComponent()
    {
      if (Volatile.Read(ref mapRemoved) != 0)
      {
        return;
      }

      if (Volatile.Read(ref activeRoomCount) > 0)
      {
        EnsureVacuumEventsSubscribed();
      }

      MarkVacuumComponentDirty();
    }

    private void MarkVacuumComponentDirty()
    {
      VacuumComponent? vacuumComp = Volatile.Read(ref cachedVacuumComponent);
      if (vacuumComp == null && map != null)
      {
        VacuumComponent? resolved = map.GetComponent<VacuumComponent>();
        if (resolved != null)
        {
          vacuumComp = Interlocked.CompareExchange(ref cachedVacuumComponent, resolved, null) ?? resolved;
        }
      }

      vacuumComp?.Dirty();
    }

    private void EnsureVacuumEventsSubscribed()
    {
      // Lock-free fast path: already subscribed or map is tearing down.
      if (Volatile.Read(ref eventSubscription) != null
        || Volatile.Read(ref mapRemoved) != 0
        || map?.events == null)
      {
        return;
      }

      lock (eventSync)
      {
        if (eventSubscription != null
          || Volatile.Read(ref mapRemoved) != 0
          || map?.events == null)
        {
          return;
        }

        MapEventSubscription subscription = new MapEventSubscription(this);
        subscription.Attach(map.events);
        Volatile.Write(ref eventSubscription, subscription);
      }
    }

    private void DetachVacuumEvents()
    {
      if (Volatile.Read(ref eventSubscription) == null)
      {
        return;
      }

      MapEventSubscription? subscription;
      lock (eventSync)
      {
        subscription = eventSubscription;
        if (subscription == null)
        {
          return;
        }

        Volatile.Write(ref eventSubscription, null);
      }

      if (map?.events != null)
      {
        subscription.Detach(map.events);
      }
    }

    private void OnVacuumTopologyChanged()
    {
      if (Volatile.Read(ref activeRoomCount) > 0 && Volatile.Read(ref mapRemoved) == 0)
      {
        MarkVacuumComponentDirty();
      }
    }

    private void OnDoorVacuumChanged(Building_Door _)
    {
      OnVacuumTopologyChanged();
    }

    private void OnCellVacuumChanged(IntVec3 _)
    {
      OnVacuumTopologyChanged();
    }

    /// <summary>
    /// Cached delegate bundle matching vanilla <see cref="VacuumComponent"/>'s <see cref="MapEvents"/>
    /// subscriptions so planetary maps only attach listeners when vacuum becomes active.
    /// </summary>
    private sealed class MapEventSubscription
    {
      private readonly Action onRegionsRoomsChanged;
      private readonly Action<Building_Door> onDoorChanged;
      private readonly Action<IntVec3> onCellChanged;

      public MapEventSubscription(MapComponent_VacuumTracker owner)
      {
        onRegionsRoomsChanged = owner.OnVacuumTopologyChanged;
        onDoorChanged = owner.OnDoorVacuumChanged;
        onCellChanged = owner.OnCellVacuumChanged;
      }

      public void Attach(MapEvents events)
      {
        events.RegionsRoomsChanged += onRegionsRoomsChanged;
        events.DoorOpened += onDoorChanged;
        events.DoorClosed += onDoorChanged;
        events.TerrainChanged += onCellChanged;
        events.RoofChanged += onCellChanged;
      }

      public void Detach(MapEvents events)
      {
        events.RegionsRoomsChanged -= onRegionsRoomsChanged;
        events.DoorOpened -= onDoorChanged;
        events.DoorClosed -= onDoorChanged;
        events.TerrainChanged -= onCellChanged;
        events.RoofChanged -= onCellChanged;
      }
    }
  }
}
