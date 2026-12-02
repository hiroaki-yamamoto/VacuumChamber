using RimWorld;
using UnityEngine;
using Verse;
using Verse.Sound;

namespace VacuumChamber
{
  /// <summary>
  /// Game-pausing modal dialog featuring <c>[-]</c>, numeric text input, and <c>[+]</c> controls
  /// for adjusting either the target vacuum percentage or the pumping speed level across one or more
  /// selected chambers. Opens with an empty numeric field and a differing-values notice when selected
  /// objects do not share an identical value.
  /// </summary>
  public class Dialog_ChamberValue : Window
  {
    private const float WindowWidth = 360f;
    private const float WindowHeight = 196f;
    private const float TitleHeight = 32f;
    private const float SummaryOffsetY = 34f;
    private const float SummaryHeight = 28f;
    private const float InputRowOffsetY = 68f;
    private const float RowHeight = 34f;
    private const float StepButtonWidth = 44f;
    private const float ControlGap = 8f;
    private const float UnitLabelWidth = 32f;
    private const float UnitLabelPadding = 4f;
    private const float FooterButtonWidth = 110f;

    private readonly string title;
    private readonly int shiftStep;
    private readonly string unitSuffix;
    private readonly string mixedSummary;
    private readonly Func<int, string>? summaryFormatter;
    private readonly Action<int> onConfirm;
    private readonly DialogValueState state;

    private int committed;

    /// <inheritdoc />
    public override Vector2 InitialSize => new Vector2(WindowWidth, WindowHeight);

    /// <summary>
    /// Initializes a new <see cref="Dialog_ChamberValue"/> modal window that pauses the simulation while open.
    /// </summary>
    /// <param name="title">Localized dialog header title.</param>
    /// <param name="initialValue">
    /// Starting integer value when uniform across selected objects, or <c>null</c> to open with a blank field
    /// when selected objects have differing values.
    /// </param>
    /// <param name="minValue">Inclusive minimum bound.</param>
    /// <param name="maxValue">Inclusive maximum bound.</param>
    /// <param name="shiftStep">Step increment/decrement when Shift is held.</param>
    /// <param name="unitSuffix">Optional unit suffix shown after the numeric field.</param>
    /// <param name="summaryFormatter">Optional formatter for the live preview subtitle.</param>
    /// <param name="onConfirm">Callback invoked with the clamped integer on confirmation.</param>
    /// <param name="mixedSummary">
    /// Optional localized message shown in the summary area when <paramref name="initialValue"/> is <c>null</c>
    /// and no value has been entered yet.
    /// </param>
    public Dialog_ChamberValue(
      string title,
      int? initialValue,
      int minValue,
      int maxValue,
      int shiftStep,
      string unitSuffix,
      Func<int, string>? summaryFormatter,
      Action<int> onConfirm,
      string? mixedSummary = null)
    {
      this.title = title ?? string.Empty;
      this.shiftStep = Math.Max(1, shiftStep);
      this.unitSuffix = unitSuffix ?? string.Empty;
      this.summaryFormatter = summaryFormatter;
      this.onConfirm = onConfirm ?? throw new ArgumentNullException(nameof(onConfirm));
      this.mixedSummary = string.IsNullOrEmpty(mixedSummary)
        ? "VC_Dialog_MixedValues".Translate().ToString()
        : mixedSummary;

      state = new DialogValueState(initialValue, minValue, maxValue);

      forcePause = true;
      absorbInputAroundWindow = true;
      doCloseX = true;
      closeOnAccept = true;
      closeOnCancel = true;
      onlyOneOfTypeAllowed = true;
    }

    /// <inheritdoc />
    public override void DoWindowContents(Rect inRect)
    {
      TextAnchor prevAnchor = Text.Anchor;
      GameFont prevFont = Text.Font;
      Color prevColor = GUI.color;

      try
      {
        DrawHeader(inRect);
        DrawInputRow(inRect);
        DrawFooter(inRect);
      }
      finally
      {
        Text.Font = prevFont;
        Text.Anchor = prevAnchor;
        GUI.color = prevColor;
      }
    }

    /// <inheritdoc />
    public override void OnAcceptKeyPressed()
    {
      if (!state.TryGetEffectiveValue(out _))
      {
        SoundDefOf.ClickReject.PlayOneShotOnCamera();
        Event.current?.Use();
        return;
      }

      CommitAndClose();
      Event.current?.Use();
    }

    private void DrawHeader(Rect inRect)
    {
      Text.Font = GameFont.Medium;
      Text.Anchor = TextAnchor.UpperLeft;
      Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, TitleHeight), title);

      Text.Font = GameFont.Small;
      GUI.color = ColoredText.SubtleGrayColor;
      Rect summaryRect = new Rect(inRect.x, inRect.y + SummaryOffsetY, inRect.width, SummaryHeight);

      if (state.TryGetEffectiveValue(out int effectiveValue))
      {
        if (summaryFormatter != null)
        {
          Widgets.Label(summaryRect, summaryFormatter(effectiveValue));
        }
      }
      else if (state.HasMixedInitialValues)
      {
        Widgets.Label(summaryRect, mixedSummary);
      }
      else if (summaryFormatter != null)
      {
        Widgets.Label(summaryRect, summaryFormatter(state.FallbackValue));
      }

      GUI.color = Color.white;
    }

    private void DrawInputRow(Rect inRect)
    {
      float rowY = inRect.y + InputRowOffsetY;
      float unitWidth = string.IsNullOrEmpty(unitSuffix) ? 0f : UnitLabelWidth;
      float inputWidth = inRect.width - (StepButtonWidth * 2f) - (ControlGap * 2f) - unitWidth;

      Rect minusRect = new Rect(inRect.x, rowY, StepButtonWidth, RowHeight);
      Rect inputRect = new Rect(minusRect.xMax + ControlGap, rowY, inputWidth, RowHeight);
      Rect unitRect = new Rect(
        inputRect.xMax + UnitLabelPadding,
        rowY,
        Math.Max(0f, unitWidth - UnitLabelPadding),
        RowHeight);
      Rect plusRect = new Rect(inRect.xMax - StepButtonWidth, rowY, StepButtonWidth, RowHeight);

      int step = Event.current?.shift == true ? shiftStep : 1;

      if (Widgets.ButtonText(minusRect, "-"))
      {
        SoundDefOf.Click.PlayOneShotOnCamera();
        state.Step(-step);
      }

      DrawNumericInput(inputRect);

      if (!string.IsNullOrEmpty(unitSuffix))
      {
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(unitRect, unitSuffix);
        Text.Anchor = TextAnchor.UpperLeft;
      }

      if (Widgets.ButtonText(plusRect, "+"))
      {
        SoundDefOf.Click.PlayOneShotOnCamera();
        state.Step(step);
      }
    }

    private void DrawFooter(Rect inRect)
    {
      float footerY = inRect.yMax - RowHeight;
      Rect cancelRect = new Rect(inRect.x, footerY, FooterButtonWidth, RowHeight);
      Rect confirmRect = new Rect(inRect.xMax - FooterButtonWidth, footerY, FooterButtonWidth, RowHeight);

      if (Widgets.ButtonText(cancelRect, "VC_Dialog_Cancel".Translate()))
      {
        Close();
        return;
      }

      bool canConfirm = state.CanConfirm;
      GUI.color = canConfirm ? Color.white : ColoredText.SubtleGrayColor;
      bool clickedConfirm = Widgets.ButtonText(
        confirmRect,
        "VC_Dialog_Confirm".Translate(),
        active: canConfirm);
      GUI.color = Color.white;

      if (clickedConfirm && canConfirm)
      {
        CommitAndClose();
      }
    }

    private void DrawNumericInput(Rect inputRect)
    {
      state.GetSnapshot(out int valueCopy, out string bufferCopy);

      int originalValue = valueCopy;
      string originalBuffer = bufferCopy;
      Widgets.TextFieldNumeric(inputRect, ref valueCopy, ref bufferCopy, state.MinValue, state.MaxValue);

      if (valueCopy != originalValue || !string.Equals(bufferCopy, originalBuffer, StringComparison.Ordinal))
      {
        state.TryApplyInput(originalValue, originalBuffer, valueCopy, bufferCopy);
      }
    }

    private void CommitAndClose()
    {
      if (!state.TryGetEffectiveValue(out int finalValue))
      {
        return;
      }

      if (Interlocked.Exchange(ref committed, 1) != 0)
      {
        return;
      }

      onConfirm(finalValue);
      Close();
    }
  }
}
