namespace VacuumChamber
{
  /// <summary>
  /// Thread-safe, generic bidirectional index mapping chambers to their containing rooms.
  /// Enables O(1) registration/unregistration, O(1) empty-map fast paths, O(C_room) roof-change
  /// queries, and O(C_room + R_c + C_null) room-shape-change queries without depending on RimWorld types.
  /// </summary>
  /// <typeparam name="TRoom">Room key type.</typeparam>
  /// <typeparam name="TChamber">Chamber entry type.</typeparam>
  public sealed class ChamberRoomIndex<TRoom, TChamber>
    where TRoom : class
    where TChamber : class
  {
    private readonly object syncLock = new object();
    private readonly Dictionary<TChamber, TRoom?> chamberRooms = new Dictionary<TChamber, TRoom?>();
    private readonly Dictionary<TRoom, HashSet<TChamber>> chambersByRoom =
      new Dictionary<TRoom, HashSet<TChamber>>();
    private readonly HashSet<TChamber> unassignedChambers = new HashSet<TChamber>();

    private int totalCount;

    /// <summary>Gets the number of registered chambers in O(1) lock-free time.</summary>
    public int Count => Volatile.Read(ref totalCount);

    /// <summary>
    /// Registers <paramref name="chamber"/> or updates its associated <paramref name="room"/> in O(1) amortized time.
    /// Passing <c>null</c> for <paramref name="room"/> places the chamber in the unassigned set (e.g., under a wall).
    /// </summary>
    /// <param name="chamber">Chamber to register or update.</param>
    /// <param name="room">Current containing room, or <c>null</c> if unattached.</param>
    public void RegisterOrUpdate(TChamber chamber, TRoom? room)
    {
      ArgumentNullException.ThrowIfNull(chamber);

      lock (syncLock)
      {
        if (chamberRooms.TryGetValue(chamber, out TRoom? previousRoom))
        {
          if (EqualityComparer<TRoom?>.Default.Equals(previousRoom, room))
          {
            return;
          }

          RemoveFromBucket(chamber, previousRoom);
        }
        else
        {
          Volatile.Write(ref totalCount, chamberRooms.Count + 1);
        }

        chamberRooms[chamber] = room;
        AddToBucket(chamber, room);
      }
    }

    /// <summary>
    /// Removes <paramref name="chamber"/> from the index in O(1) amortized time.
    /// </summary>
    /// <param name="chamber">Chamber to remove.</param>
    /// <returns><c>true</c> if the chamber was present and removed; otherwise <c>false</c>.</returns>
    public bool Unregister(TChamber chamber)
    {
      if (chamber == null)
      {
        return false;
      }

      lock (syncLock)
      {
        if (!chamberRooms.Remove(chamber, out TRoom? previousRoom))
        {
          return false;
        }

        RemoveFromBucket(chamber, previousRoom);
        Volatile.Write(ref totalCount, chamberRooms.Count);
        return true;
      }
    }

    /// <summary>
    /// Collects all chambers currently associated with <paramref name="room"/> into <paramref name="destination"/>.
    /// Runs in O(1) when the index is empty or <paramref name="room"/> contains no chambers,
    /// and O(C_room) otherwise.
    /// </summary>
    /// <param name="room">Room whose roof changed.</param>
    /// <param name="destination">Output buffer populated with affected chambers.</param>
    public void CollectForRoofChanged(TRoom? room, List<TChamber> destination)
    {
      ArgumentNullException.ThrowIfNull(destination);

      if (room == null || Volatile.Read(ref totalCount) == 0)
      {
        return;
      }

      lock (syncLock)
      {
        if (chambersByRoom.TryGetValue(room, out HashSet<TChamber>? bucket))
        {
          AppendSet(bucket, destination);
        }
      }
    }

    /// <summary>
    /// Collects all chambers that may be affected by a room shape change on <paramref name="room"/>:
    /// chambers currently in <paramref name="room"/>, unassigned chambers (e.g., previously under a wall),
    /// and any chambers still indexed under dereferenced rooms.
    /// </summary>
    /// <param name="room">Room whose shape changed.</param>
    /// <param name="isDereferenced">Predicate testing whether an indexed room has been dereferenced.</param>
    /// <param name="destination">Output buffer populated with affected chambers.</param>
    public void CollectForRoomShapeChanged(
      TRoom? room,
      Func<TRoom, bool> isDereferenced,
      List<TChamber> destination)
    {
      ArgumentNullException.ThrowIfNull(isDereferenced);
      ArgumentNullException.ThrowIfNull(destination);

      if (Volatile.Read(ref totalCount) == 0)
      {
        return;
      }

      lock (syncLock)
      {
        if (room != null && chambersByRoom.TryGetValue(room, out HashSet<TChamber>? roomBucket))
        {
          AppendSet(roomBucket, destination);
        }

        if (unassignedChambers.Count > 0)
        {
          AppendSet(unassignedChambers, destination);
        }

        // Also sweep any chambers left pointing to dereferenced rooms (e.g., after room merges/rebuilds).
        foreach (KeyValuePair<TRoom, HashSet<TChamber>> entry in chambersByRoom)
        {
          if (!EqualityComparer<TRoom?>.Default.Equals(entry.Key, room) && isDereferenced(entry.Key))
          {
            AppendSet(entry.Value, destination);
          }
        }
      }
    }

    /// <summary>
    /// Removes all indexed chambers and rooms.
    /// </summary>
    public void Clear()
    {
      lock (syncLock)
      {
        chamberRooms.Clear();
        chambersByRoom.Clear();
        unassignedChambers.Clear();
        Volatile.Write(ref totalCount, 0);
      }
    }

    private void AddToBucket(TChamber chamber, TRoom? room)
    {
      if (room == null)
      {
        unassignedChambers.Add(chamber);
        return;
      }

      if (!chambersByRoom.TryGetValue(room, out HashSet<TChamber>? bucket))
      {
        bucket = new HashSet<TChamber>();
        chambersByRoom[room] = bucket;
      }

      bucket.Add(chamber);
    }

    private void RemoveFromBucket(TChamber chamber, TRoom? room)
    {
      if (room == null)
      {
        unassignedChambers.Remove(chamber);
        return;
      }

      if (chambersByRoom.TryGetValue(room, out HashSet<TChamber>? bucket))
      {
        bucket.Remove(chamber);
        if (bucket.Count == 0)
        {
          chambersByRoom.Remove(room);
        }
      }
    }

    private static void AppendSet(HashSet<TChamber> source, List<TChamber> destination)
    {
      foreach (TChamber item in source)
      {
        destination.Add(item);
      }
    }
  }
}
