using Godot;
using LocalBrew.Core;

public partial class GameController : Control
{
    private GameState _state;
    private GameConfig _config;
    private RecipeConfig _currentRecipe;
    private Timer _brewTimer;

    private Label _statsLabel;
    private Label _brewStatusLabel;
    private ProgressBar _progressBar;
    private Button _brewButton;
    private Button _sellButton;

    public override void _Ready()
    {
        // Load config
        var configPath = ProjectSettings.GlobalizePath("res://Config/gamesettings.json");
        if (!FileAccess.FileExists(configPath))
        {
            // Fallback: try relative path from project root
            configPath = "../LocalBrew.Core/Config/gamesettings.json";
        }
        _config = ConfigLoader.LoadFromFile(configPath);
        _currentRecipe = _config.GetRecipe("belgian-blond");

        // Initialize state
        _state = new GameState
        {
            Money = _config.StartingMoney,
            Reputation = _config.StartingReputation
        };

        // Get node references
        _statsLabel = GetNode<Label>("VBox/Stats");
        _brewStatusLabel = GetNode<Label>("VBox/BrewStatus");
        _progressBar = GetNode<ProgressBar>("VBox/ProgressBar");
        _brewButton = GetNode<Button>("VBox/BrewButton");
        _sellButton = GetNode<Button>("VBox/SellButton");

        // Connect signals
        _brewButton.Pressed += OnBrewPressed;
        _sellButton.Pressed += OnSellPressed;

        // Setup brew timer (ticks every 100ms)
        _brewTimer = new Timer();
        _brewTimer.WaitTime = 0.1;
        _brewTimer.Timeout += OnBrewTick;
        AddChild(_brewTimer);

        UpdateUI();
    }

    private void OnBrewPressed()
    {
        if (_state.CurrentBrew is { IsComplete: false })
            return;

        _state = GameActions.StartBrew(_state, _currentRecipe);
        _brewTimer.Start();
        UpdateUI();
    }

    private void OnBrewTick()
    {
        _state = GameActions.Tick(_state, (float)_brewTimer.WaitTime, _currentRecipe);

        if (_state.CurrentBrew?.IsComplete == true)
            _brewTimer.Stop();

        UpdateUI();
    }

    private void OnSellPressed()
    {
        if (_state.BottlesInStock <= 0)
            return;

        _state = GameActions.SellBottle(_state, _currentRecipe);
        UpdateUI();
    }

    private void UpdateUI()
    {
        _statsLabel.Text = $"Money: {_state.Money:C} | Reputation: {_state.Reputation} | Bottles: {_state.BottlesInStock}";

        if (_state.CurrentBrew is { } brew)
        {
            if (brew.IsComplete)
            {
                _brewStatusLabel.Text = $"{brew.RecipeName} ready! ({brew.BottlesProduced} bottles)";
                _progressBar.Value = 100;
                _brewButton.Disabled = false;
                _brewButton.Text = "Brew Again";
            }
            else
            {
                _brewStatusLabel.Text = $"Fermenting {brew.RecipeName}... {brew.ProgressPercent:F0}%";
                _progressBar.Value = brew.ProgressPercent;
                _brewButton.Disabled = true;
            }
        }
        else
        {
            _brewStatusLabel.Text = "No brew in progress";
            _progressBar.Value = 0;
            _brewButton.Disabled = false;
            _brewButton.Text = $"Start Brew ({_currentRecipe.Name})";
        }

        _sellButton.Disabled = _state.BottlesInStock <= 0;
        _sellButton.Text = $"Sell Bottle ({_currentRecipe.PricePerBottle:C})";
    }
}
