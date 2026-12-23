using Godot;
using LocalBrew.Core;
using System.Linq;

/// <summary>
/// Owns the game state and builds the whole brewery scene in code:
/// top stats bar, stage tracker, fermenter, bottle shelf and action buttons.
/// All game rules live in LocalBrew.Core; this class is presentation only.
///
/// Brew loop: Start Brew -> Mash -> Boil -> Fermenting -> ReadyToBottle ->
/// Bottle (packaging cost, fermenter occupied) -> bottles Conditioning on the
/// shelf -> Sell. Every completed stage fires an event for UI feedback.
/// </summary>
public partial class GameController : Control
{
    private GameState _state;
    private GameConfig _config;
    private RecipeConfig _currentRecipe;
    private Timer _brewTimer;

    private Label _moneyLabel;
    private Label _repLabel;
    private Label _stockLabel;
    private Label _statusLabel;
    private Button _brewButton;
    private Button _bottleButton;
    private Button _sellButton;
    private FermenterView _fermenter;
    private BottleShelfView _shelf;
    private BrewStageTrackerView _stageTracker;
    private Control _overlay;

    private float _moneyDisplay;

    public override void _Ready()
    {
        UiFactory.LoadFonts();
        LoadConfig();

        _state = new GameState
        {
            Money = _config.StartingMoney,
            Reputation = _config.StartingReputation
        };
        _moneyDisplay = (float)_state.Money;

        BuildUI();

        // Runs continuously: drives mashing, boiling, fermentation, bottling
        // and conditioning. Tick is a no-op when nothing is in progress.
        _brewTimer = new Timer { WaitTime = 0.1 };
        _brewTimer.Timeout += OnBrewTick;
        AddChild(_brewTimer);
        _brewTimer.Start();

        UpdateView();
        ApplyDebugArgs();
    }

    private void LoadConfig()
    {
        var configPath = ProjectSettings.GlobalizePath("res://Config/gamesettings.json");
        if (!FileAccess.FileExists(configPath))
            configPath = "../LocalBrew.Core/Config/gamesettings.json";
        _config = ConfigLoader.LoadFromFile(configPath);
        _currentRecipe = _config.GetRecipe("belgian-blond");
    }

    private void BuildUI()
    {
        var backdrop = new BackdropView();
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(backdrop);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 40);
        margin.AddThemeConstantOverride("margin_right", 40);
        margin.AddThemeConstantOverride("margin_top", 20);
        margin.AddThemeConstantOverride("margin_bottom", 20);
        AddChild(margin);

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 14);
        margin.AddChild(root);

        // --- Top stats bar ---
        var topBar = new PanelContainer();
        topBar.AddThemeStyleboxOverride("panel", UiFactory.Box(Palette.Cream, Palette.PanelBorder, 18, 3, 16));
        root.AddChild(topBar);

        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 40);
        topBar.AddChild(topRow);

        topRow.AddChild(UiFactory.MakeLabel("Local Brew", 36, Palette.TextBrown, title: true));
        topRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _moneyLabel = UiFactory.MakeLabel("", 28, Palette.Green, title: true);
        _repLabel = UiFactory.MakeLabel("", 28, Palette.TextBrown, title: true);
        _stockLabel = UiFactory.MakeLabel("", 28, Palette.TextBrown, title: true);
        topRow.AddChild(_moneyLabel);
        topRow.AddChild(_repLabel);
        topRow.AddChild(_stockLabel);

        // --- Brew stage tracker: the recognizable steps of the process ---
        _stageTracker = new BrewStageTrackerView();
        root.AddChild(_stageTracker);

        // --- Middle: fermenter + shelf ---
        var middle = new HBoxContainer();
        middle.SizeFlagsVertical = SizeFlags.ExpandFill;
        middle.AddThemeConstantOverride("separation", 30);
        root.AddChild(middle);

        var fermenterPane = new VBoxContainer();
        fermenterPane.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        fermenterPane.SizeFlagsStretchRatio = 1.1f;
        fermenterPane.AddThemeConstantOverride("separation", 8);
        middle.AddChild(fermenterPane);

        _statusLabel = UiFactory.MakeLabel("", 26, Palette.TextBrown);
        _statusLabel.HorizontalAlignment = HorizontalAlignment.Center;
        fermenterPane.AddChild(_statusLabel);

        _fermenter = new FermenterView { SizeFlagsVertical = SizeFlags.ExpandFill };
        fermenterPane.AddChild(_fermenter);

        var shelfPane = new VBoxContainer();
        shelfPane.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        shelfPane.AddThemeConstantOverride("separation", 8);
        middle.AddChild(shelfPane);

        var shelfTitle = UiFactory.MakeLabel("Your stock", 26, Palette.TextBrown);
        shelfTitle.HorizontalAlignment = HorizontalAlignment.Center;
        shelfPane.AddChild(shelfTitle);

        _shelf = new BottleShelfView { SizeFlagsVertical = SizeFlags.ExpandFill };
        shelfPane.AddChild(_shelf);

        // --- Bottom action buttons ---
        var bottom = new HBoxContainer();
        bottom.Alignment = BoxContainer.AlignmentMode.Center;
        bottom.AddThemeConstantOverride("separation", 40);
        root.AddChild(bottom);

        _brewButton = UiFactory.MakeButton("Start Brew", Palette.Amber, Palette.AmberHover, Palette.AmberPressed);
        _bottleButton = UiFactory.MakeButton("Bottle", Palette.BottleCap,
            Palette.BottleCap.Lightened(0.08f), Palette.BottleCap.Darkened(0.08f));
        _sellButton = UiFactory.MakeButton("Sell Bottle", Palette.Green, Palette.GreenHover, Palette.GreenPressed);
        bottom.AddChild(_brewButton);
        bottom.AddChild(_bottleButton);
        bottom.AddChild(_sellButton);
        _brewButton.Pressed += OnBrewPressed;
        _bottleButton.Pressed += OnBottlePressed;
        _sellButton.Pressed += OnSellPressed;

        // --- Overlay for floating reward text ---
        _overlay = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _overlay.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_overlay);
    }

    public override void _Process(double delta)
    {
        // Money counts up smoothly toward the actual value.
        float target = (float)_state.Money;
        if (Mathf.Abs(_moneyDisplay - target) > 0.005f)
        {
            _moneyDisplay = Mathf.Lerp(_moneyDisplay, target, Mathf.Min(1f, (float)delta * 7f));
            if (Mathf.Abs(_moneyDisplay - target) <= 0.005f)
                _moneyDisplay = target;
            _moneyLabel.Text = _moneyDisplay.ToString("C");
        }
    }

    private void OnBrewPressed()
    {
        if (_state.CurrentBrew is not null)
            return;

        // Batch cost + bottling supplies reserve (cozy no-soft-lock guard).
        decimal required = _currentRecipe.CostPerBatch + _currentRecipe.BottlingCostPerBatch;
        if (_state.Money < required)
            return;

        _state = GameActions.StartBrew(_state, _currentRecipe);
        _fermenter.ResetFill();
        SpawnFloatingText($"-{_currentRecipe.CostPerBatch:C}", Palette.BottleCap, _brewButton);
        Pulse(_moneyLabel);
        UpdateView();
    }

    private void OnBottlePressed()
    {
        if (_state.CurrentBrew is not { Phase: BrewPhase.ReadyToBottle })
            return;
        if (_state.Money < _currentRecipe.BottlingCostPerBatch)
            return;

        _state = GameActions.StartBottling(_state, _currentRecipe);
        SpawnFloatingText($"-{_currentRecipe.BottlingCostPerBatch:C}", Palette.BottleCap, _bottleButton);
        Pulse(_moneyLabel);
        UpdateView();
    }

    private void OnBrewTick()
    {
        var result = GameActions.TickWithEvents(_state, (float)_brewTimer.WaitTime, _currentRecipe);
        _state = result.State;

        // UI feedback per completed stage (floating text, ready bounce).
        foreach (var gameEvent in result.Events)
        {
            switch (gameEvent)
            {
                case BrewStageCompletedEvent stageEvent:
                    OnBrewStageCompleted(stageEvent);
                    break;
                case ConditioningCompletedEvent:
                    SpawnFloatingText("Conditioning done!", Palette.Gold, _shelf);
                    break;
            }
        }

        UpdateView();
    }

    private void OnBrewStageCompleted(BrewStageCompletedEvent stageEvent)
    {
        switch (stageEvent.Stage)
        {
            case BrewPhase.Mash:
                SpawnFloatingText("Mash done!", Palette.Gold, _fermenter);
                break;
            case BrewPhase.Boil:
                SpawnFloatingText("Boil done!", Palette.Gold, _fermenter);
                break;
            case BrewPhase.Fermenting:
                // Happy bounce when fermentation finishes and the batch is ready to bottle.
                _fermenter.PlayReadyBounce();
                SpawnFloatingText("Fermentation done!", Palette.Gold, _fermenter);
                break;
            case BrewPhase.Bottling:
                SpawnFloatingText("Bottling done!", Palette.Gold, _fermenter);
                break;
        }
    }

    private void OnSellPressed()
    {
        if (_state.BottlesInStock <= 0)
            return;

        _state = GameActions.SellBottle(_state, _currentRecipe);
        SpawnFloatingText($"+{_currentRecipe.PricePerBottle:C}", Palette.Gold, _sellButton);
        Pulse(_repLabel);
        UpdateView();
    }

    private void UpdateView()
    {
        _moneyLabel.Text = _state.Money.ToString("C");
        _repLabel.Text = $"Reputation {_state.Reputation}";
        _stockLabel.Text = _state.BottlesConditioning > 0
            ? $"Bottles {_state.BottlesInStock} (+{_state.BottlesConditioning} conditioning)"
            : $"Bottles {_state.BottlesInStock}";

        decimal brewRequired = _currentRecipe.CostPerBatch + _currentRecipe.BottlingCostPerBatch;
        bool canAffordBrew = _state.Money >= brewRequired;
        bool canAffordBottling = _state.Money >= _currentRecipe.BottlingCostPerBatch;
        string brewCostText = brewRequired.ToString("C");
        string bottlingCostText = _currentRecipe.BottlingCostPerBatch.ToString("C");

        switch (_state.CurrentBrew)
        {
            case { Phase: BrewPhase.Mash } brew:
                _statusLabel.Text = $"Mashing {brew.RecipeName}... {brew.ProgressPercent:F0}%";
                _fermenter.FillPercent = 0f;
                _fermenter.IsFermenting = false;
                _fermenter.IsReady = false;
                _brewButton.Disabled = true;
                _brewButton.Text = "Mashing...";
                _bottleButton.Disabled = true;
                _bottleButton.Text = "Bottle";
                break;

            case { Phase: BrewPhase.Boil } brew:
                _statusLabel.Text = $"Boiling {brew.RecipeName}... {brew.ProgressPercent:F0}%";
                _fermenter.FillPercent = 0f;
                _fermenter.IsFermenting = false;
                _fermenter.IsReady = false;
                _brewButton.Disabled = true;
                _brewButton.Text = "Boiling...";
                _bottleButton.Disabled = true;
                _bottleButton.Text = "Bottle";
                break;

            case { Phase: BrewPhase.Fermenting } brew:
                _statusLabel.Text = $"Fermenting {brew.RecipeName}... {brew.ProgressPercent:F0}%";
                _fermenter.FillPercent = brew.ProgressPercent;
                _fermenter.IsFermenting = true;
                _fermenter.IsReady = false;
                _brewButton.Disabled = true;
                _brewButton.Text = "Fermenting...";
                _bottleButton.Disabled = true;
                _bottleButton.Text = "Bottle";
                break;

            case { Phase: BrewPhase.ReadyToBottle } brew:
                _statusLabel.Text = $"{brew.RecipeName} is ready! Bottle {brew.BottlesProduced} bottles to free the fermenter.";
                _fermenter.FillPercent = 100f;
                _fermenter.IsFermenting = false;
                _fermenter.IsReady = true;
                _brewButton.Disabled = true;
                _brewButton.Text = "Fermenter occupied";
                _bottleButton.Disabled = !canAffordBottling;
                _bottleButton.Text = canAffordBottling
                    ? $"Bottle ({bottlingCostText})"
                    : $"Need {bottlingCostText} for supplies";
                break;

            case { Phase: BrewPhase.Bottling } brew:
                _statusLabel.Text = $"Bottling {brew.RecipeName}... {brew.ProgressPercent:F0}%";
                _fermenter.FillPercent = 100f - brew.ProgressPercent; // beer drains into the bottles
                _fermenter.IsFermenting = false;
                _fermenter.IsReady = false;
                _brewButton.Disabled = true;
                _brewButton.Text = "Bottling...";
                _bottleButton.Disabled = true;
                _bottleButton.Text = "Bottling...";
                break;

            default:
                // Fermenter is empty.
                if (_state.BottlesConditioning > 0)
                {
                    float soonest = _state.ConditioningBatches.Min(b => b.RemainingSeconds);
                    _statusLabel.Text = $"Conditioning: {_state.BottlesConditioning} bottles - next ready in {soonest:F0}s";
                }
                else
                {
                    _statusLabel.Text = canAffordBrew
                        ? "Ready when you are - start a batch!"
                        : "Not enough money for a batch - sell some bottles first!";
                }
                _fermenter.FillPercent = 0f;
                _fermenter.IsFermenting = false;
                _fermenter.IsReady = false;
                _brewButton.Disabled = !canAffordBrew;
                _brewButton.Text = canAffordBrew
                    ? $"Start Brew ({_currentRecipe.Name}) - {brewCostText}"
                    : $"Need {brewCostText} to brew";
                _bottleButton.Disabled = true;
                _bottleButton.Text = "Bottle";
                break;
        }

        _sellButton.Disabled = _state.BottlesInStock <= 0;
        _sellButton.Text = _state.BottlesInStock > 0
            ? $"Sell Bottle ({_currentRecipe.PricePerBottle:C})"
            : "Sell Bottle";

        _shelf.SetStock(_state.BottlesInStock, _state.BottlesConditioning);
        _stageTracker.SetState(_state);
    }

    private void SpawnFloatingText(string text, Color color, Control anchor)
    {
        var label = UiFactory.MakeLabel(text, 36, color, title: true);
        label.AddThemeColorOverride("font_outline_color", Palette.TextBrown);
        label.AddThemeConstantOverride("outline_size", 8);
        _overlay.AddChild(label);

        var buttonRect = anchor.GetGlobalRect();
        label.Position = new Vector2(buttonRect.GetCenter().X - 70, buttonRect.Position.Y - 20);

        var tween = label.CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(label, "position", label.Position + new Vector2(0, -90), 1.0f)
            .SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
        tween.TweenProperty(label, "modulate", new Color(1, 1, 1, 0), 0.5f).SetDelay(0.5f);
        tween.Chain().TweenCallback(Callable.From(() => label.QueueFree()));
    }

    private static void Pulse(Control control)
    {
        control.PivotOffset = control.Size / 2f;
        var tween = control.CreateTween();
        tween.TweenProperty(control, "scale", new Vector2(1.25f, 1.25f), 0.1f);
        tween.TweenProperty(control, "scale", Vector2.One, 0.25f)
            .SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
    }

    /// <summary>
    /// Debug helpers for screenshots and testing, passed after "--":
    /// --demo-ferment     (frozen mid-fermentation),
    /// --demo-ready       (fermentation done, ready to bottle),
    /// --demo-bottling    (frozen mid-bottling, fermenter draining),
    /// --demo-conditioned (full pipeline done, bottles on the shelf),
    /// --demo-sell-loop   (sells a bottle every 1.2s until stock runs out).
    /// </summary>
    private void ApplyDebugArgs()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            switch (arg)
            {
                case "--demo-ferment":
                    OnBrewPressed();
                    // Freeze mid-fermentation: mash + boil + half the fermentation.
                    TickSeconds(SecondsToReady() - _currentRecipe.FermentationDurationSeconds / 2f);
                    _brewTimer.Stop(); // freeze mid-brew for inspection
                    break;
                case "--demo-ready":
                    OnBrewPressed();
                    TickSeconds(SecondsToReady() + 1f); // +1s buffer for tick rounding
                    break;
                case "--demo-bottling":
                    OnBrewPressed();
                    TickSeconds(SecondsToReady() + 1f);
                    OnBottlePressed();
                    TickSeconds(_currentRecipe.BottlingDurationSeconds / 2f);
                    _brewTimer.Stop(); // freeze mid-bottling for inspection
                    break;
                case "--demo-conditioned":
                    OnBrewPressed();
                    TickSeconds(SecondsToReady() + 1f);
                    OnBottlePressed();
                    // Bottling + conditioning done (+1s buffer: a batch that finishes
                    // bottling during a tick only starts conditioning on the next tick).
                    TickSeconds(_currentRecipe.BottlingDurationSeconds + _currentRecipe.ConditioningDurationSeconds + 1f);
                    break;
                case "--demo-sell-loop":
                    OnBrewPressed();
                    TickSeconds(SecondsToReady() + 1f);
                    OnBottlePressed();
                    TickSeconds(_currentRecipe.BottlingDurationSeconds + _currentRecipe.ConditioningDurationSeconds + 1f);
                    var sellTimer = new Timer { WaitTime = 1.2 };
                    sellTimer.Timeout += () =>
                    {
                        if (_state.BottlesInStock > 0)
                            OnSellPressed();
                    };
                    AddChild(sellTimer);
                    sellTimer.Start();
                    break;
            }
        }
    }

    private void TickTimes(int count)
    {
        for (int i = 0; i < count; i++)
            OnBrewTick();
    }

    private void TickSeconds(float seconds) =>
        TickTimes(Mathf.CeilToInt(seconds / _brewTimer.WaitTime));

    /// <summary>Seconds from brew start until the batch is ready to bottle.</summary>
    private float SecondsToReady() =>
        _currentRecipe.MashingDurationSeconds + _currentRecipe.BoilingDurationSeconds +
        _currentRecipe.FermentationDurationSeconds;
}
