using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace VacuumChamber.Tests;

/// <summary>
/// Unit and concurrency test suite for <see cref="ChamberRoomIndex{TRoom, TChamber}"/>.
/// </summary>
[TestClass]
public class ChamberRoomIndexTests
{
  private sealed class FakeRoom
  {
    public bool Dereferenced { get; set; }
  }

  private sealed class FakeChamber
  {
    public int Id { get; }

    public FakeChamber(int id)
    {
      Id = id;
    }
  }

  [TestMethod]
  public void TestRegisterUpdateAndUnregister()
  {
    ChamberRoomIndex<FakeRoom, FakeChamber> index = new ChamberRoomIndex<FakeRoom, FakeChamber>();
    FakeRoom roomA = new FakeRoom();
    FakeRoom roomB = new FakeRoom();
    FakeChamber chamber1 = new FakeChamber(1);
    FakeChamber chamber2 = new FakeChamber(2);

    Assert.AreEqual(0, index.Count, "Empty index has Count 0");

    index.RegisterOrUpdate(chamber1, roomA);
    index.RegisterOrUpdate(chamber2, roomA);
    Assert.AreEqual(2, index.Count, "Count reflects two distinct chambers");

    // Re-registering with the same room is a no-op.
    index.RegisterOrUpdate(chamber1, roomA);
    Assert.AreEqual(2, index.Count, "Re-registering same room preserves count");

    // Moving chamber1 to roomB updates both buckets cleanly.
    index.RegisterOrUpdate(chamber1, roomB);
    List<FakeChamber> collectedA = new List<FakeChamber>();
    List<FakeChamber> collectedB = new List<FakeChamber>();
    index.CollectForRoofChanged(roomA, collectedA);
    index.CollectForRoofChanged(roomB, collectedB);

    CollectionAssert.AreEquivalent(new[] { chamber2 }, collectedA, "roomA contains only chamber2");
    CollectionAssert.AreEquivalent(new[] { chamber1 }, collectedB, "roomB contains only chamber1");

    Assert.IsTrue(index.Unregister(chamber1), "Unregister returns true for registered chamber");
    Assert.IsFalse(index.Unregister(chamber1), "Second unregister returns false");
    Assert.AreEqual(1, index.Count, "Count decrements after unregister");

    index.Clear();
    Assert.AreEqual(0, index.Count, "Clear resets count to 0");
  }

  [TestMethod]
  public void TestCollectForRoofChangedOnlyAffectsTargetRoom()
  {
    ChamberRoomIndex<FakeRoom, FakeChamber> index = new ChamberRoomIndex<FakeRoom, FakeChamber>();
    FakeRoom roomA = new FakeRoom();
    FakeRoom roomB = new FakeRoom();
    FakeRoom emptyRoom = new FakeRoom();
    FakeChamber chamberA = new FakeChamber(1);
    FakeChamber chamberB = new FakeChamber(2);
    FakeChamber unassigned = new FakeChamber(3);

    index.RegisterOrUpdate(chamberA, roomA);
    index.RegisterOrUpdate(chamberB, roomB);
    index.RegisterOrUpdate(unassigned, null);

    List<FakeChamber> result = new List<FakeChamber>();
    index.CollectForRoofChanged(roomA, result);
    CollectionAssert.AreEquivalent(new[] { chamberA }, result, "Roof change in roomA only returns chamberA");

    result.Clear();
    index.CollectForRoofChanged(emptyRoom, result);
    Assert.AreEqual(0, result.Count, "Roof change in empty room returns zero chambers");

    result.Clear();
    index.CollectForRoofChanged(null, result);
    Assert.AreEqual(0, result.Count, "Null room returns zero chambers");
  }

  [TestMethod]
  public void TestCollectForRoomShapeChangedIncludesTargetUnassignedAndDereferenced()
  {
    ChamberRoomIndex<FakeRoom, FakeChamber> index = new ChamberRoomIndex<FakeRoom, FakeChamber>();
    FakeRoom roomTarget = new FakeRoom();
    FakeRoom roomHealthyOther = new FakeRoom();
    FakeRoom roomDereferenced = new FakeRoom { Dereferenced = true };

    FakeChamber cTarget = new FakeChamber(1);
    FakeChamber cHealthyOther = new FakeChamber(2);
    FakeChamber cDereferenced = new FakeChamber(3);
    FakeChamber cUnassigned = new FakeChamber(4);

    index.RegisterOrUpdate(cTarget, roomTarget);
    index.RegisterOrUpdate(cHealthyOther, roomHealthyOther);
    index.RegisterOrUpdate(cDereferenced, roomDereferenced);
    index.RegisterOrUpdate(cUnassigned, null);

    List<FakeChamber> result = new List<FakeChamber>();
    index.CollectForRoomShapeChanged(roomTarget, static r => r.Dereferenced, result);

    CollectionAssert.AreEquivalent(
      new[] { cTarget, cDereferenced, cUnassigned },
      result,
      "Room shape change collects target room, dereferenced rooms, and unassigned chambers while skipping unrelated healthy rooms");
  }

  [TestMethod]
  public void TestCollectForRoomShapeChangedDoesNotDuplicateDereferencedTargetRoom()
  {
    ChamberRoomIndex<FakeRoom, FakeChamber> index = new ChamberRoomIndex<FakeRoom, FakeChamber>();
    FakeRoom roomDereferenced = new FakeRoom { Dereferenced = true };
    FakeChamber chamber = new FakeChamber(1);

    index.RegisterOrUpdate(chamber, roomDereferenced);

    List<FakeChamber> result = new List<FakeChamber>();
    index.CollectForRoomShapeChanged(roomDereferenced, static r => r.Dereferenced, result);

    Assert.AreEqual(1, result.Count, "Dereferenced target room is not collected twice");
    Assert.AreSame(chamber, result[0]);
  }

  [TestMethod]
  public void TestConcurrentRegisterMoveCollectAndUnregister()
  {
    ChamberRoomIndex<FakeRoom, FakeChamber> index = new ChamberRoomIndex<FakeRoom, FakeChamber>();
    FakeRoom[] rooms = Enumerable.Range(0, 8).Select(_ => new FakeRoom()).ToArray();
    FakeChamber[] chambers = Enumerable.Range(0, 64).Select(id => new FakeChamber(id)).ToArray();

    Parallel.For(0, 4000, i =>
    {
      FakeChamber chamber = chambers[i % chambers.Length];
      FakeRoom? room = (i % 5 == 0) ? null : rooms[i % rooms.Length];

      switch (i % 4)
      {
        case 0:
        case 1:
          index.RegisterOrUpdate(chamber, room);
          break;
        case 2:
          List<FakeChamber> roofHits = new List<FakeChamber>();
          index.CollectForRoofChanged(rooms[i % rooms.Length], roofHits);
          List<FakeChamber> shapeHits = new List<FakeChamber>();
          index.CollectForRoomShapeChanged(rooms[(i + 1) % rooms.Length], static r => r.Dereferenced, shapeHits);
          break;
        case 3:
          index.Unregister(chamber);
          break;
      }
    });

    // After concurrent churn, unregistering all chambers must bring Count cleanly back to 0.
    foreach (FakeChamber chamber in chambers)
    {
      index.Unregister(chamber);
    }

    Assert.AreEqual(0, index.Count, "Index count remains consistent under heavy concurrent mutation");
  }
}
