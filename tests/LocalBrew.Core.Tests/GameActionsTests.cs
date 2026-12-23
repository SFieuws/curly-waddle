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
        // Fixtures are deliberately fictional and independent of
        // Config/gamesettings.json: tweak the real config freely,
        // these tests never need updating.
        _recipe = new RecipeConfig
        {
            Id = "test-ale",
            Name = "Test Ale",
            Style = "Test Style",
            FermentationDurationSeconds = 5.0f,
            BottlesPerBatch = 6,
            PricePerBottle = 3.25m,
            CostPerBatch = 7.50m,
            ReputationPerSale = 2
        };

        _initialState = new GameState
        {
            Money = 100.0m,
            Reputation = 0,
            BottlesInStock = 0
        };
    }

    [Test]
    public void StartBrew_CreatesNewBrew()
    {
        var result = GameActions.StartBrew(_initialState, _recipe);

        Assert.That(result.CurrentBrew, Is.Not.Null);
        Assert.That(result.CurrentBrew!.RecipeId, Is.EqualTo("test-ale"));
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
    public void StartBrew_DeductsBatchCost()
    {
        var result = GameActions.StartBrew(_initialState, _recipe);

        Assert.That(result.Money, Is.EqualTo(92.50m));
    }

    [Test]
    public void StartBrew_ThrowsWhenNotEnoughMoney()
    {
        var broke = _initialState with { Money = 7.49m };

        Assert.Throws<InvalidOperationException>(() =>
            GameActions.StartBrew(broke, _recipe));
    }

    [Test]
    public void StartBrew_ExactMoney_SucceedsAndLeavesZero()
    {
        var exact = _initialState with { Money = 7.50m };

        var result = GameActions.StartBrew(exact, _recipe);

        Assert.That(result.CurrentBrew, Is.Not.Null);
        Assert.That(result.Money, Is.EqualTo(0m));
    }

    [Test]
    public void Tick_AdvancesProgress()
    {
        var brewing = GameActions.StartBrew(_initialState, _recipe);
        var result = GameActions.Tick(brewing, 2.5f, _recipe);

        Assert.That(result.CurrentBrew!.ProgressSeconds, Is.EqualTo(2.5f));
        Assert.That(result.CurrentBrew.ProgressPercent, Is.EqualTo(50f));
        Assert.That(result.CurrentBrew.IsComplete, Is.False);
    }

    [Test]
    public void Tick_CompletesBrewAndAddsBottles()
    {
        var brewing = GameActions.StartBrew(_initialState, _recipe);
        var result = GameActions.Tick(brewing, 5.0f, _recipe);

        Assert.That(result.CurrentBrew!.IsComplete, Is.True);
        Assert.That(result.BottlesInStock, Is.EqualTo(6));
        Assert.That(result.TotalBrewsCompleted, Is.EqualTo(1));
    }

    [Test]
    public void Tick_CapsProgressAtDuration()
    {
        var brewing = GameActions.StartBrew(_initialState, _recipe);
        var result = GameActions.Tick(brewing, 999f, _recipe);

        Assert.That(result.CurrentBrew!.ProgressSeconds, Is.EqualTo(5.0f));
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

        Assert.That(result.Money, Is.EqualTo(103.25m));
        Assert.That(result.Reputation, Is.EqualTo(2));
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
        // Start brewing (costs 7.50)
        var state = GameActions.StartBrew(_initialState, _recipe);
        Assert.That(state.Money, Is.EqualTo(92.50m));

        // Tick to completion
        state = GameActions.Tick(state, 5.0f, _recipe);
        Assert.That(state.BottlesInStock, Is.EqualTo(6));

        // Sell one bottle
        state = GameActions.SellBottle(state, _recipe);
        Assert.That(state.Money, Is.EqualTo(95.75m));
        Assert.That(state.Reputation, Is.EqualTo(2));
        Assert.That(state.BottlesInStock, Is.EqualTo(5));
    }
}
