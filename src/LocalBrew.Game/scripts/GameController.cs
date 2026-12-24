using Godot;
using LocalBrew.Core;
using System.Linq;

/// <summary>
/// Owns the game state and builds the whole scene in code: top stats bar,
/// the brewery screen (stage tracker, fermenter, bottle shelf, brew/bottle
/// buttons) and the friend's pub screen (a drawn interior per the LB-056
/// mockup, with the physical carton as the sale interaction). All game rules
/// live in LocalBrew.Core; this class is presentation only.
///
/// Brew loop: Start Brew -> Mash -> Boil -> Fermenting -> ReadyToBottle ->
/// Bottle (packaging cost, fermenter occupied) -> bottles Conditioning on the
/// shelf -> sell cartons at the pub (walk-in demand is capped per day).
/// The brewery screen is production-only; selling is a deliberate trip to
/// the pub. Every completed stage fires an event for UI feedback.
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
    private Label _dayLabel;
    private Label _statusLabel;
    private Button _brewButton;
    private Button _bottleButton;
    private FermenterView _fermenter;
    private BottleShelfView _shelf;
    private BrewStageTrackerView _stageTracker;

    // Screens: the brewery is production-only, sales happen at the pub.
    private Control _breweryScreen;
    private Control _pubScreen;
    private bool _showingPub;
    private Button _visitPubButton;
    private Button _backToBreweryButton;

    // Pub screen: a drawn pub interior; the physical carton is the sale action.
    private PubView _pubView;
    private Label _pubHintLabel;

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
        topRow.AddThemeConstantOverride("separation", 32);
        topBar.AddChild(topRow);

        topRow.AddChild(UiFactory.MakeLabel("Local Brew", 36, Palette.TextBrown, title: true));
        topRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _moneyLabel = UiFactory.MakeLabel("", 28, Palette.Green, title: true);
        _repLabel = UiFactory.MakeLabel("", 28, Palette.TextBrown, title: true);
        _stockLabel = UiFactory.MakeLabel("", 28, Palette.TextBrown, title: true);
        _dayLabel = UiFactory.MakeLabel("", 24, Palette.TextBrown, title: true);
        topRow.AddChild(_moneyLabel);
        topRow.AddChild(_repLabel);
        topRow.AddChild(_stockLabel);
        topRow.AddChild(_dayLabel);

        // --- Brewery screen: production only (brew, bottle, stock on shelves) ---
        _breweryScreen = new VBoxContainer();
        _breweryScreen.AddThemeConstantOverride("separation", 14);
        _breweryScreen.SizeFlagsVertical = SizeFlags.ExpandFill;
        root.AddChild(_breweryScreen);

        // --- Brew stage tracker: the recognizable steps of the process ---
        _stageTracker = new BrewStageTrackerView();
        _breweryScreen.AddChild(_stageTracker);

        // --- Middle: fermenter + shelf ---
        var middle = new HBoxContainer();
        middle.SizeFlagsVertical = SizeFlags.ExpandFill;
        middle.AddThemeConstantOverride("separation", 30);
        _breweryScreen.AddChild(middle);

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

        // --- Bottom action buttons: production only, no selling here ---
        var bottom = new HBoxContainer();
        bottom.Alignment = BoxContainer.AlignmentMode.Center;
        bottom.AddThemeConstantOverride("separation", 40);
        _breweryScreen.AddChild(bottom);

        _brewButton = UiFactory.MakeButton("Start Brew", Palette.Amber, Palette.AmberHover, Palette.AmberPressed);
        _bottleButton = UiFactory.MakeButton("Bottle", Palette.BottleCap,
            Palette.BottleCap.Lightened(0.08f), Palette.BottleCap.Darkened(0.08f));
        _visitPubButton = UiFactory.MakeButton("Visit the Pub", Palette.Copper,
            Palette.CopperLight, Palette.CopperDark);
        bottom.AddChild(_brewButton);
        bottom.AddChild(_bottleButton);
        bottom.AddChild(_visitPubButton);
        _brewButton.Pressed += OnBrewPressed;
        _bottleButton.Pressed += OnBottlePressed;
        _visitPubButton.Pressed += () => ShowPubScreen(true);

        // --- Pub screen: the friend's pub interior (see PubView) ---
        _pubScreen = new VBoxContainer();
        _pubScreen.AddThemeConstantOverride("separation", 10);
        _pubScreen.SizeFlagsVertical = SizeFlags.ExpandFill;
        _pubScreen.Visible = false;
        root.AddChild(_pubScreen);

        var pubTitle = UiFactory.MakeLabel("The Friend's Pub", 30, Palette.TextBrown, title: true);
        _pubScreen.AddChild(pubTitle);
        var pubSubtitle = UiFactory.MakeLabel("A familiar local pub.", 18, Palette.TextBrown);
        _pubScreen.AddChild(pubSubtitle);

        // The interior keeps the mockup's ~2.3:1 proportions, centered.
        var pubAspect = new AspectRatioContainer
        {
            Ratio = 2.3f,
            StretchMode = AspectRatioContainer.StretchModeEnum.Fit,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _pubScreen.AddChild(pubAspect);

        _pubView = new PubView();
        pubAspect.AddChild(_pubView);
        _pubView.CartonClicked += OnSellCartonPressed;

        // Bottom row: contextual hint strip + back button.
        var pubBottom = new HBoxContainer();
        pubBottom.AddThemeConstantOverride("separation", 20);
        _pubScreen.AddChild(pubBottom);

        var hintPanel = new PanelContainer();
        hintPanel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        hintPanel.AddThemeStyleboxOverride("panel", UiFactory.Box(Palette.Cream, Palette.PanelBorder, 14, 2, 12));
        pubBottom.AddChild(hintPanel);

        _pubHintLabel = UiFactory.MakeLabel("", 20, Palette.TextBrown);
        _pubHintLabel.VerticalAlignment = VerticalAlignment.Center;
        hintPanel.AddChild(_pubHintLabel);

        _backToBreweryButton = UiFactory.MakeButton("Back to the Brewery", Palette.Copper,
            Palette.CopperLight, Palette.CopperDark);
        pubBottom.AddChild(_backToBreweryButton);
        _backToBreweryButton.Pressed += () => ShowPubScreen(false);

        var pubHint = UiFactory.MakeLabel("Daily pub demand is capped • unsold bottles carry over • no fail state", 16, Palette.Cream);
        pubHint.HorizontalAlignment = HorizontalAlignment.Center;
        pubHint.AddThemeColorOverride("font_outline_color", Palette.TextBrown);
        pubHint.AddThemeConstantOverride("outline_size", 4);
        _pubScreen.AddChild(pubHint);

        // --- Overlay for floating reward text ---
        _overlay = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _overlay.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_overlay);
    }

    /// <summary>Switch between the brewery (production) and the pub (sales).</summary>
    private void ShowPubScreen(bool show)
    {
        _showingPub = show;
        _pubScreen.Visible = show;
        _breweryScreen.Visible = !show;
        UpdateView();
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
        var result = GameActions.TickWithEvents(_state, (float)_brewTimer.WaitTime, _currentRecipe, _config.DayDurationSeconds);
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
                case NewDayEvent dayEvent:
                    SpawnFloatingText($"Day {dayEvent.Day} - fresh demand at the pub!", Palette.Gold, _dayLabel);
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

    private void OnSellCartonPressed()
    {
        int cartonSize = _config.BottlesPerCarton;
        if (_state.BottlesInStock < cartonSize || _state.CartonsSoldToday >= _config.MaxCartonSalesPerDay)
            return;

        _state = GameActions.SellCarton(_state, _currentRecipe, _config);
        decimal cartonPrice = _currentRecipe.PricePerBottle * cartonSize;
        _pubView.PlaySaleAnimation();
        SpawnFloatingText($"+{cartonPrice:C}", Palette.Gold, _pubView.CartonGlobalCenter);
        Pulse(_repLabel);
        UpdateView();
    }

    private void UpdateView()
    {
        int cartonSize = _config.BottlesPerCarton;
        int demandLeft = _config.MaxCartonSalesPerDay - _state.CartonsSoldToday;

        _moneyLabel.Text = _state.Money.ToString("C");
        _repLabel.Text = $"Reputation {_state.Reputation}";
        // The stats bar is contextual: bottle stock at the brewery, remaining
        // walk-in demand at the pub (stock there is only sale context).
        _stockLabel.Text = _showingPub
            ? $"Sales left {demandLeft}"
            : _state.BottlesConditioning > 0
                ? $"Bottles {_state.BottlesInStock} (+{_state.BottlesConditioning} conditioning)"
                : $"Bottles {_state.BottlesInStock}";
        _dayLabel.Text = $"Day {_state.Day}";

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
                        : "Not enough money for a batch - sell a carton at the pub!";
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

        // Pub screen: the drawn interior plus contextual sale info only
        // (no inventory grid; stock appears solely as sale context).
        bool canSellCarton = _state.BottlesInStock >= cartonSize && demandLeft > 0;
        _pubView.SetState(_currentRecipe.Name, cartonSize, canSellCarton, demandLeft);

        if (canSellCarton)
            _pubHintLabel.Text = $"Next: click the glowing carton to sell {cartonSize} {_currentRecipe.Name} bottles at the pub.";
        else if (demandLeft <= 0)
            _pubHintLabel.Text = _config.DayDurationSeconds > 0f
                ? $"Next: today's walk-in demand is used up - fresh demand in {Mathf.Max(_config.DayDurationSeconds - _state.DayProgressSeconds, 0f):F0}s. Unsold bottles carry over."
                : "Next: today's walk-in demand is used up - come back tomorrow. Unsold bottles carry over.";
        else
            _pubHintLabel.Text = $"Next: a carton needs {cartonSize} bottles - {_state.BottlesInStock} ready" +
                (_state.BottlesConditioning > 0 ? $", {_state.BottlesConditioning} conditioning" : "") +
                ". Brew, bottle and let them condition.";

        _shelf.SetStock(_state.BottlesInStock, _state.BottlesConditioning);
        _stageTracker.SetState(_state);
    }

    private void SpawnFloatingText(string text, Color color, Control anchor) =>
        SpawnFloatingText(text, color, anchor.GetGlobalRect().GetCenter(), anchor.GetGlobalRect().Position.Y - 20);

    private void SpawnFloatingText(string text, Color color, Vector2 globalCenter, float? topY = null)
    {
        var label = UiFactory.MakeLabel(text, 36, color, title: true);
        label.AddThemeColorOverride("font_outline_color", Palette.TextBrown);
        label.AddThemeConstantOverride("outline_size", 8);
        _overlay.AddChild(label);

        label.Position = new Vector2(globalCenter.X - 70, topY ?? globalCenter.Y - 60);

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
    /// --demo-pub         (full pipeline done, pub screen shown),
    /// --demo-sell-loop   (pub screen, sells a carton every 1.2s until stock
    ///                     or the daily walk-in demand runs out).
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
                    RunFullPipeline();
                    break;
                case "--demo-pub":
                    RunFullPipeline();
                    ShowPubScreen(true);
                    break;
                case "--demo-sell-loop":
                    RunFullPipeline();
                    ShowPubScreen(true);
                    var sellTimer = new Timer { WaitTime = 1.2 };
                    sellTimer.Timeout += () =>
                    {
                        // Inject real mouse clicks at the carton so the demo
                        // exercises the same PubView hit-test path as a player.
                        var center = _pubView.CartonGlobalCenter;
                        Input.ParseInputEvent(new InputEventMouseButton
                        {
                            ButtonIndex = MouseButton.Left,
                            Pressed = true,
                            Position = center
                        });
                        Input.ParseInputEvent(new InputEventMouseButton
                        {
                            ButtonIndex = MouseButton.Left,
                            Pressed = false,
                            Position = center
                        });
                    };
                    AddChild(sellTimer);
                    sellTimer.Start();
                    break;
            }
        }
    }

    /// <summary>Run one batch through the full pipeline into conditioned stock.</summary>
    private void RunFullPipeline()
    {
        OnBrewPressed();
        TickSeconds(SecondsToReady() + 1f);
        OnBottlePressed();
        // Bottling + conditioning done (+1s buffer: a batch that finishes
        // bottling during a tick only starts conditioning on the next tick).
        TickSeconds(_currentRecipe.BottlingDurationSeconds + _currentRecipe.ConditioningDurationSeconds + 1f);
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
