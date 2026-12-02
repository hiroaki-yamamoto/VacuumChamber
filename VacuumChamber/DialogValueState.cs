namespace VacuumChamber
{
  /// <summary>
  /// Thread-safe, UI-framework-independent state controller for <see cref="Dialog_ChamberValue"/>.
  /// Handles both uniform initial values and blank initial input when selected objects differ.
  /// </summary>
  public sealed class DialogValueState
  {
    private readonly object syncLock = new object();
    private readonly int minValue;
    private readonly int maxValue;
    private readonly bool hasMixedInitialValues;

    private int currentValue;
    private string editBuffer;

    /// <summary>
    /// Initializes a new <see cref="DialogValueState"/>.
    /// </summary>
    /// <param name="initialValue">
    /// Shared starting integer when all selected objects have the same value,
    /// or <c>null</c> when individual values differ (starting with a blank input buffer).
    /// </param>
    /// <param name="minValue">Inclusive lower bound.</param>
    /// <param name="maxValue">Inclusive upper bound.</param>
    public DialogValueState(int? initialValue, int minValue, int maxValue)
    {
      this.minValue = minValue;
      this.maxValue = Math.Max(minValue, maxValue);
      hasMixedInitialValues = !initialValue.HasValue;

      if (initialValue.HasValue)
      {
        currentValue = Math.Clamp(initialValue.Value, this.minValue, this.maxValue);
        editBuffer = currentValue.ToString();
      }
      else
      {
        currentValue = this.minValue;
        editBuffer = string.Empty;
      }
    }

    /// <summary>Gets the inclusive minimum bound.</summary>
    public int MinValue => minValue;

    /// <summary>Gets the inclusive maximum bound.</summary>
    public int MaxValue => maxValue;

    /// <summary>Gets whether the dialog opened with non-identical values across selected objects.</summary>
    public bool HasMixedInitialValues => hasMixedInitialValues;

    /// <summary>Gets whether the current input buffer contains a valid integer ready for confirmation.</summary>
    public bool CanConfirm => TryGetEffectiveValue(out _);

    /// <summary>Gets the last clamped valid value (or minimum bound when started blank).</summary>
    public int FallbackValue
    {
      get
      {
        lock (syncLock)
        {
          return currentValue;
        }
      }
    }

    /// <summary>Gets the current edit buffer text.</summary>
    public string EditBuffer
    {
      get
      {
        lock (syncLock)
        {
          return editBuffer;
        }
      }
    }

    /// <summary>
    /// Reads a consistent snapshot of the numeric value and text buffer.
    /// </summary>
    /// <param name="value">Current clamped integer value.</param>
    /// <param name="buffer">Current text field buffer.</param>
    public void GetSnapshot(out int value, out string buffer)
    {
      lock (syncLock)
      {
        value = currentValue;
        buffer = editBuffer;
      }
    }

    /// <summary>
    /// Attempts to resolve the effective clamped integer from the current text buffer.
    /// Returns <c>false</c> while the buffer is blank or does not parse as an integer.
    /// </summary>
    /// <param name="value">Resolved clamped integer when successful; otherwise <c>0</c>.</param>
    /// <returns><c>true</c> if the input buffer contains a valid integer; otherwise <c>false</c>.</returns>
    public bool TryGetEffectiveValue(out int value)
    {
      lock (syncLock)
      {
        return VacuumPhysics.TryParseClampedInt(editBuffer, minValue, maxValue, out value);
      }
    }

    /// <summary>
    /// Applies a step delta (such as <c>[-]</c> or <c>[+]</c>) and updates the edit buffer.
    /// </summary>
    /// <param name="delta">Signed step adjustment.</param>
    public void Step(int delta)
    {
      lock (syncLock)
      {
        int fallback = hasMixedInitialValues ? minValue : currentValue;
        currentValue = VacuumPhysics.StepValue(editBuffer, fallback, delta, minValue, maxValue);
        editBuffer = currentValue.ToString();
      }
    }

    /// <summary>
    /// Commits text-field edits only if no concurrent adjustment modified the state
    /// since <paramref name="expectedValue"/> / <paramref name="expectedBuffer"/> were read.
    /// </summary>
    /// <param name="expectedValue">Value snapshot before widget evaluation.</param>
    /// <param name="expectedBuffer">Buffer snapshot before widget evaluation.</param>
    /// <param name="nextValue">Updated numeric value from the widget.</param>
    /// <param name="nextBuffer">Updated text buffer from the widget.</param>
    /// <returns><c>true</c> if the update was applied; otherwise <c>false</c>.</returns>
    public bool TryApplyInput(
      int expectedValue,
      string expectedBuffer,
      int nextValue,
      string nextBuffer)
    {
      lock (syncLock)
      {
        if (currentValue != expectedValue
          || !string.Equals(editBuffer, expectedBuffer, StringComparison.Ordinal))
        {
          return false;
        }

        currentValue = Math.Clamp(nextValue, minValue, maxValue);
        editBuffer = nextBuffer ?? string.Empty;
        return true;
      }
    }
  }
}
