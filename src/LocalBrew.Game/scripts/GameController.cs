using Godot;
using LocalBrew.Core;

/// <summary>
/// Owns the game state and builds the whole brewery scene in code:
/// top stats bar, fermenter, bottle shelf and action buttons.
/// All game rules live in LocalBrew.Core; this class is presentation only.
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
    private Button _sellButton;
    private FermenterView _fermenter;
    private BottleShelfView _shelf;
    private Control _overlay;

    private float _moneyDisplay;
    private bool _wasComplete;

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

        _brewTimer = new Timer { WaitTime = 0.1 };
        _brewTimer.Timeout += OnBrewTick;
        AddChild(_brewTimer);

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
        _sellButton = UiFactory.MakeButton("Sell Bottle", Palette.Green, Palette.GreenHover, Palette.GreenPressed);
        bottom.AddChild(_brewButton);
        bottom.AddChild(_sellButton);
        _brewButton.Pressed += OnBrewPressed;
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
        if (_state.CurrentBrew is { IsComplete: false })
            return;
        if (_state.Money < _currentRecipe.CostPerBatch)
            return;

        _state = GameActions.StartBrew(_state, _currentRecipe);
        _wasComplete = false;
        _fermenter.ResetFill();
        _brewTimer.Start();
        SpawnFloatingText($"-{_currentRecipe.CostPerBatch:C}", Palette.BottleCap, _brewButton);
        Pulse(_moneyLabel);
        UpdateView();
    }

    private void OnBrewTick()
    {
        _state = GameActions.Tick(_state, (float)_brewTimer.WaitTime, _currentRecipe);

        bool complete = _state.CurrentBrew?.IsComplete == true;
        if (complete)
        {
            _brewTimer.Stop();
            if (!_wasComplete)
            {
                _wasComplete = true;
                _fermenter.PlayReadyBounce();
            }
        }
        UpdateView();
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
        _stockLabel.Text = $"Bottles {_state.BottlesInStock}";

        bool canAfford = _state.Money >= _currentRecipe.CostPerBatch;
        string costText = _currentRecipe.CostPerBatch.ToString("C");

        if (_state.CurrentBrew is { } brew)
        {
            if (brew.IsComplete)
            {
                _statusLabel.Text = $"{brew.RecipeName} is ready! {brew.BottlesProduced} bottles on the shelf.";
                _fermenter.FillPercent = 100f;
                _fermenter.IsFermenting = false;
                _fermenter.IsReady = true;
                _brewButton.Disabled = !canAfford;
                _brewButton.Text = canAfford ? $"Brew Again - {costText}" : $"Need {costText} to brew";
            }
            else
            {
                _statusLabel.Text = $"Fermenting {brew.RecipeName}... {brew.ProgressPercent:F0}%";
                _fermenter.FillPercent = brew.ProgressPercent;
                _fermenter.IsFermenting = true;
                _fermenter.IsReady = false;
                _brewButton.Disabled = true;
                _brewButton.Text = "Fermenting...";
            }
        }
        else
        {
            _statusLabel.Text = canAfford
                ? "Ready when you are - start a batch!"
                : "Not enough money for a batch - sell some bottles first!";
            _fermenter.FillPercent = 0f;
            _fermenter.IsFermenting = false;
            _fermenter.IsReady = false;
            _brewButton.Disabled = !canAfford;
            _brewButton.Text = canAfford
                ? $"Start Brew ({_currentRecipe.Name}) - {costText}"
                : $"Need {costText} to brew";
        }

        _sellButton.Disabled = _state.BottlesInStock <= 0;
        _sellButton.Text = _state.BottlesInStock > 0
            ? $"Sell Bottle ({_currentRecipe.PricePerBottle:C})"
            : "Sell Bottle";

        _shelf.SetStock(_state.BottlesInStock);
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
    /// --demo-ferment (frozen mid-brew), --demo-ready (batch complete),
    /// --demo-sell-loop (sells a bottle every 1.2s until stock runs out).
    /// </summary>
    private void ApplyDebugArgs()
    {
        foreach (var arg in OS.GetCmdlineUserArgs())
        {
            switch (arg)
            {
                case "--demo-ferment":
                    OnBrewPressed();
                    for (int i = 0; i < 45; i++) OnBrewTick();
                    _brewTimer.Stop(); // freeze mid-brew for inspection
                    break;
                case "--demo-ready":
                    OnBrewPressed();
                    for (int i = 0; i < 120; i++) OnBrewTick();
                    break;
                case "--demo-sell-loop":
                    OnBrewPressed();
                    for (int i = 0; i < 120; i++) OnBrewTick();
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
}
