using Godot;
using LocalBrew.Core;

/// <summary>
/// Horizontal tracker of the recognizable brew steps:
/// Mash -> Boil -> Ferment -> Bottle -> Condition -> Ready.
/// Completed steps get a check, the current step glows with a progress
/// ring (or pulses when the player must act), and Ready turns gold while
/// bottles can be sold. Conditioning runs in parallel with the next brew,
/// so Condition/Ready reflect the shelf while the first four steps follow
/// the batch in the fermenter.
/// </summary>
public partial class BrewStageTrackerView : Control
{
    private enum StepStatus { Pending, Active, Done }

    private class StepView
    {
        public StepView(string label) => Label = label;
        public string Label { get; }
        public StepStatus Status { get; set; } = StepStatus.Pending;
        public float Progress { get; set; }
        public bool WaitingForPlayer { get; set; }
        public bool Gold { get; set; }
    }

    private const int FermenterStepCount = 4; // Mash, Boil, Ferment, Bottle
    private const float Radius = 16f;

    private readonly StepView[] _steps =
    {
        new StepView("Mash"),
        new StepView("Boil"),
        new StepView("Ferment"),
        new StepView("Bottle"),
        new StepView("Condition"),
        new StepView("Ready")
    };

    private float _time;
    private bool _anyWaiting;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(0, 96);
        Resized += QueueRedraw;
    }

    /// <summary>Recompute the step states from the game state and redraw.</summary>
    public void SetState(GameState state)
    {
        var brew = state.CurrentBrew;
        bool pastBottling = state.ConditioningBatches.Count > 0 || state.BottlesInStock > 0;

        // The first four steps follow the batch in the fermenter; once the
        // fermenter is empty they stay checked while bottles condition or sell.
        for (int i = 0; i < FermenterStepCount; i++)
        {
            var step = _steps[i];
            step.Progress = 0f;
            step.WaitingForPlayer = false;
            step.Gold = false;

            if (brew is null)
            {
                step.Status = pastBottling ? StepStatus.Done : StepStatus.Pending;
                continue;
            }

            int current = PhaseStepIndex(brew.Phase);
            step.Status = i < current ? StepStatus.Done
                : i == current ? StepStatus.Active
                : StepStatus.Pending;

            if (i == current)
            {
                if (brew.Phase == BrewPhase.ReadyToBottle)
                    step.WaitingForPlayer = true; // the player must start bottling
                else
                    step.Progress = brew.DurationSeconds > 0f
                        ? Mathf.Clamp(brew.ProgressSeconds / brew.DurationSeconds, 0f, 1f)
                        : 1f;
            }
        }

        // Condition runs on the shelf, in parallel with the next brew.
        var condition = _steps[4];
        condition.WaitingForPlayer = false;
        condition.Gold = false;
        if (state.ConditioningBatches.Count > 0)
        {
            condition.Status = StepStatus.Active;
            float progress = 0f;
            foreach (var batch in state.ConditioningBatches)
                progress = Mathf.Max(progress, batch.ProgressPercent / 100f);
            condition.Progress = progress;
        }
        else
        {
            condition.Status = state.BottlesInStock > 0 ? StepStatus.Done : StepStatus.Pending;
            condition.Progress = 0f;
        }

        // Ready lights up gold while sellable bottles are in stock.
        var ready = _steps[5];
        ready.Status = state.BottlesInStock > 0 ? StepStatus.Done : StepStatus.Pending;
        ready.Progress = 0f;
        ready.WaitingForPlayer = false;
        ready.Gold = state.BottlesInStock > 0;

        _anyWaiting = false;
        foreach (var step in _steps)
            _anyWaiting |= step.WaitingForPlayer;

        QueueRedraw();
    }

    private static int PhaseStepIndex(BrewPhase phase) => phase switch
    {
        BrewPhase.Mash => 0,
        BrewPhase.Boil => 1,
        BrewPhase.Fermenting => 2,
        _ => 3 // ReadyToBottle (waiting) and Bottling (running) are the Bottle step
    };

    public override void _Process(double delta)
    {
        _time += (float)delta;
        if (_anyWaiting)
            QueueRedraw(); // pulse the step that needs the player
    }

    public override void _Draw()
    {
        DrawStyleBox(UiFactory.Box(Palette.Cream, Palette.PanelBorder, 18, 3, 16),
            new Rect2(Vector2.Zero, Size));

        float slotWidth = Size.X / _steps.Length;
        float cy = 36f;

        for (int i = 0; i < _steps.Length; i++)
        {
            var step = _steps[i];
            float cx = slotWidth * (i + 0.5f);
            var center = new Vector2(cx, cy);

            // Connector to the next step, green once this step is done.
            if (i < _steps.Length - 1)
            {
                var color = step.Status == StepStatus.Done ? Palette.Green : Palette.PanelBorder;
                var from = new Vector2(cx + Radius + 8f, cy);
                var to = new Vector2(cx + slotWidth - Radius - 8f, cy);
                DrawLine(from, to, color, 3f, true);
                DrawLine(to, to + new Vector2(-9f, -5f), color, 3f, true);
                DrawLine(to, to + new Vector2(-9f, 5f), color, 3f, true);
            }

            DrawStepCircle(step, center);
            DrawStepLabel(step, slotWidth * i, slotWidth, cy);
        }
    }

    private void DrawStepCircle(StepView step, Vector2 center)
    {
        switch (step.Status)
        {
            case StepStatus.Done:
                DrawCircle(center, Radius, step.Gold ? Palette.Gold : Palette.Green);
                DrawCheck(center, step.Gold ? Palette.TextBrown : Palette.Cream);
                break;

            case StepStatus.Active:
                float alpha = step.WaitingForPlayer
                    ? 0.6f + 0.4f * (0.5f + 0.5f * Mathf.Sin(_time * 5f))
                    : 1f;
                DrawCircle(center, Radius, new Color(Palette.Amber, alpha));
                DrawArc(center, Radius, 0f, Mathf.Tau, 32, Palette.AmberPressed, 3f, true);
                if (!step.WaitingForPlayer && step.Progress > 0f)
                {
                    // Progress ring around the active step.
                    DrawArc(center, Radius + 5f, -Mathf.Pi / 2f,
                        -Mathf.Pi / 2f + Mathf.Tau * step.Progress, 40, Palette.Green, 5f, true);
                }
                break;

            default: // Pending
                DrawCircle(center, Radius, Palette.Disabled);
                DrawArc(center, Radius, 0f, Mathf.Tau, 32, Palette.PanelBorder, 2f, true);
                break;
        }
    }

    private void DrawStepLabel(StepView step, float slotLeft, float slotWidth, float cy)
    {
        var font = UiFactory.TitleFont ?? UiFactory.BodyFont;
        if (font is null)
            return;

        var color = step.Status == StepStatus.Pending
            ? new Color(Palette.TextBrown, 0.4f)
            : Palette.TextBrown;

        DrawString(font, new Vector2(slotLeft, cy + Radius + 28f), step.Label,
            HorizontalAlignment.Center, slotWidth, 20, color);
    }

    private void DrawCheck(Vector2 center, Color color)
    {
        DrawLine(center + new Vector2(-6f, 0f), center + new Vector2(-1.5f, 5f), color, 3.5f, true);
        DrawLine(center + new Vector2(-1.5f, 5f), center + new Vector2(7f, -6f), color, 3.5f, true);
    }
}
