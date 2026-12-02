using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace VacuumChamber.Tests;

/// <summary>
/// Unit and concurrency test suite for <see cref="DialogValueState"/>.
/// </summary>
[TestClass]
public class DialogValueStateTests
{
  [TestMethod]
  public void TestUniformInitialization()
  {
    DialogValueState state = new DialogValueState(initialValue: 40, minValue: 0, maxValue: 100);
    state.GetSnapshot(out int value, out string buffer);

    Assert.IsFalse(state.HasMixedInitialValues, "Uniform initial value is not mixed");
    Assert.IsTrue(state.CanConfirm, "Uniform initial value can confirm immediately");
    Assert.AreEqual(40, value);
    Assert.AreEqual("40", buffer);
    Assert.AreEqual("40", state.EditBuffer);
    Assert.IsTrue(state.TryGetEffectiveValue(out int effective));
    Assert.AreEqual(40, effective);
  }

  [TestMethod]
  public void TestMixedInitializationStartsBlankAndDisablesConfirm()
  {
    DialogValueState state = new DialogValueState(initialValue: null, minValue: 1, maxValue: 50);
    state.GetSnapshot(out int value, out string buffer);

    Assert.IsTrue(state.HasMixedInitialValues, "Null initial value marks mixed state");
    Assert.IsFalse(state.CanConfirm, "Blank mixed dialog cannot confirm until a number is entered");
    Assert.AreEqual(1, value, "Internal fallback is clamped to minValue");
    Assert.AreEqual(string.Empty, buffer, "Edit buffer starts blank when values differ");
    Assert.AreEqual(string.Empty, state.EditBuffer);
    Assert.IsFalse(state.TryGetEffectiveValue(out _), "No effective value while buffer is blank");
  }

  [TestMethod]
  public void TestMixedInputEntryClearingAndStepping()
  {
    DialogValueState state = new DialogValueState(initialValue: null, minValue: 0, maxValue: 100);

    // Typing a valid value enables confirmation and updates effective value.
    state.GetSnapshot(out int snapVal, out string snapBuf);
    Assert.IsTrue(state.TryApplyInput(snapVal, snapBuf, 65, "65"));
    Assert.IsTrue(state.CanConfirm);
    Assert.IsTrue(state.TryGetEffectiveValue(out int entered));
    Assert.AreEqual(65, entered);

    // Clearing the text box back to blank disables confirmation again.
    state.GetSnapshot(out snapVal, out snapBuf);
    Assert.IsTrue(state.TryApplyInput(snapVal, snapBuf, 65, string.Empty));
    Assert.IsFalse(state.CanConfirm);
    Assert.IsFalse(state.TryGetEffectiveValue(out _));

    // Clicking [+] while blank in mixed mode starts from minValue (0) + step.
    state.Step(10);
    Assert.IsTrue(state.CanConfirm);
    Assert.AreEqual("10", state.EditBuffer);
    Assert.IsTrue(state.TryGetEffectiveValue(out int steppedUp));
    Assert.AreEqual(10, steppedUp);

    // Clicking [-] past min clamps cleanly to 0.
    state.Step(-20);
    Assert.AreEqual("0", state.EditBuffer);
    Assert.IsTrue(state.TryGetEffectiveValue(out int clampedMin));
    Assert.AreEqual(0, clampedMin);
  }

  [TestMethod]
  public void TestStaleSnapshotInputRejected()
  {
    DialogValueState state = new DialogValueState(initialValue: 20, minValue: 0, maxValue: 100);
    state.GetSnapshot(out int staleVal, out string staleBuf);

    // Concurrent step modifies state before stale UI snapshot commits.
    state.Step(10);
    Assert.IsFalse(state.TryApplyInput(staleVal, staleBuf, 99, "99"));
    Assert.IsTrue(state.TryGetEffectiveValue(out int effective));
    Assert.AreEqual(30, effective);
  }

  [TestMethod]
  public void TestConcurrentStepAndSnapshotSafety()
  {
    DialogValueState state = new DialogValueState(initialValue: null, minValue: 1, maxValue: 50);
    int failures = 0;

    Parallel.For(0, 4000, i =>
    {
      state.Step(i % 2 == 0 ? 1 : -1);
      state.GetSnapshot(out int snapVal, out string snapBuf);
      if (snapVal < 1 || snapVal > 50 || snapBuf == null)
      {
        Interlocked.Increment(ref failures);
      }
    });

    Assert.AreEqual(0, failures, "Concurrent Step/GetSnapshot calls always remain within bounds");
    Assert.IsTrue(state.CanConfirm);
  }
}
