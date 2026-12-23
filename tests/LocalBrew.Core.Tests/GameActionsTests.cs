using LocalBrew.Core;

namespace LocalBrew.Core.Tests;

[TestFixture]
public class GameActionsTests
{
    private RecipeConfig _recipe = null!;
    private GameState _initialState = null!;

    [SetUp]
    public void SetUp()
    {
        _recipe = new RecipeConfig
        {
            Id = "belgian-blond",
            Name = "Belgian Blond",
            Style = "Belgian Blond Ale",
            FermentationDurationSeconds = 10.0f,
            BottlesPerBatch = 12,
            PricePerBottle = 4.50m,
            ReputationPerSale = 1
        };

        _initialState = new GameState
        {
            Money = 50.0m,
            Reputation = 0,
            BottlesInStock = 0
        };
    }

    [Test]
    public void StartBrew_CreatesNewBrew()
    {
        var result = GameActions.StartBrew(_initialState, _recipe);

        Assert.That(result.CurrentBrew, Is.Not.Null);
        Assert.That(result.CurrentBrew!.RecipeId, Is.EqualTo("belgian-blond"));
        Assert.That(result.CurrentBrew.ProgressSeconds, Is.EqualTo(0f));
        Assert.That(result.CurrentBrew.IsComplete, Is.False);
    }

    [Test]
    public void StartBrew_ThrowsWhenBrewInProgress()
    {
        var brewing = GameActions.StartBrew(_initialState, _recipe);

        Assert.Throws<InvalidOperationException>(() =>
            GameActions.StartBrew(brewing, _recipe));
    }

    [Test]
    public void Tick_AdvancesProgress()
    {
        var brewing = GameActions.StartBrew(_initialState, _recipe);
        var result = GameActions.Tick(brewing, 5.0f, _recipe);

        Assert.That(result.CurrentBrew!.ProgressSeconds, Is.EqualTo(5.0f));
        Assert.That(result.CurrentBrew.ProgressPercent, Is.EqualTo(50f));
        Assert.That(result.CurrentBrew.IsComplete, Is.False);
    }

    [Test]
    public void Tick_CompletesBrewAndAddsBottles()
    {
        var brewing = GameActions.StartBrew(_initialState, _recipe);
        var result = GameActions.Tick(brewing, 10.0f, _recipe);

        Assert.That(result.CurrentBrew!.IsComplete, Is.True);
        Assert.That(result.BottlesInStock, Is.EqualTo(12));
        Assert.That(result.TotalBrewsCompleted, Is.EqualTo(1));
    }

    [Test]
    public void Tick_CapsProgressAtDuration()
    {
        var brewing = GameActions.StartBrew(_initialState, _recipe);
        var result = GameActions.Tick(brewing, 999f, _recipe);

        Assert.That(result.CurrentBrew!.ProgressSeconds, Is.EqualTo(10.0f));
        Assert.That(result.CurrentBrew.IsComplete, Is.True);
    }

    [Test]
    public void Tick_NoBrewInProgress_ReturnsUnchanged()
    {
        var result = GameActions.Tick(_initialState, 5.0f, _recipe);

        Assert.That(result, Is.EqualTo(_initialState));
    }

    [Test]
    public void SellBottle_IncreasesMoneyAndReputation()
    {
        var withStock = _initialState with { BottlesInStock = 5 };
        var result = GameActions.SellBottle(withStock, _recipe);

        Assert.That(result.Money, Is.EqualTo(54.50m));
        Assert.That(result.Reputation, Is.EqualTo(1));
        Assert.That(result.BottlesInStock, Is.EqualTo(4));
        Assert.That(result.TotalBottlesSold, Is.EqualTo(1));
    }

    [Test]
    public void SellBottle_ThrowsWhenNoStock()
    {
        Assert.Throws<InvalidOperationException>(() =>
            GameActions.SellBottle(_initialState, _recipe));
    }

    [Test]
    public void FullLoop_BrewThenSell()
    {
        // Start brewing
        var state = GameActions.StartBrew(_initialState, _recipe);

        // Tick to completion
        state = GameActions.Tick(state, 10.0f, _recipe);
        Assert.That(state.BottlesInStock, Is.EqualTo(12));

        // Sell one bottle
        state = GameActions.SellBottle(state, _recipe);
        Assert.That(state.Money, Is.EqualTo(54.50m));
        Assert.That(state.Reputation, Is.EqualTo(1));
        Assert.That(state.BottlesInStock, Is.EqualTo(11));
    }
}
