using LocalBrew.Core;

namespace LocalBrew.Core.Tests;

[TestFixture]
public class GameActionsTests
{
    private RecipeConfig _recipe = null!;
    private GameConfig _config = null!;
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
            MashingDurationSeconds = 2.0f,
            BoilingDurationSeconds = 3.0f,
            FermentationDurationSeconds = 5.0f,
            BottlingDurationSeconds = 2.0f,
            ConditioningDurationSeconds = 4.0f,
            BottlesPerBatch = 6,
            PricePerBottle = 3.25m,
            CostPerBatch = 7.50m,
            BottlingCostPerBatch = 2.00m,
            ReputationPerSale = 2
        };

        _config = new GameConfig
        {
            Recipes = [_recipe],
            DayDurationSeconds = 60f,
            BottlesPerCarton = 6,
            MaxCartonSalesPerDay = 2
        };

        _initialState = new GameState
        {
            Money = 100.0m,
            Reputation = 0,
            BottlesInStock = 0
        };
    }

    private GameState StartBrewing() =>
        GameActions.StartBrew(_initialState, _recipe);

    private GameState StartFermenting()
    {
        // Through mash (2s) and boil (3s) into fermentation.
        var state = StartBrewing();
        state = GameActions.Tick(state, 2.0f, _recipe);
        return GameActions.Tick(state, 3.0f, _recipe);
    }

    private GameState FermentToReady()
    {
        var state = StartFermenting();
        return GameActions.Tick(state, 5.0f, _recipe);
    }

    private GameState BottleToConditioning()
    {
        var state = FermentToReady();
        state = GameActions.StartBottling(state, _recipe);
        return GameActions.Tick(state, 2.0f, _recipe);
    }

    [Test]
    public void StartBrew_CreatesNewBrew()
    {
        var result = StartBrewing();

        Assert.That(result.CurrentBrew, Is.Not.Null);
        Assert.That(result.CurrentBrew!.RecipeId, Is.EqualTo("test-ale"));
        Assert.That(result.CurrentBrew.Phase, Is.EqualTo(BrewPhase.Mash));
        Assert.That(result.CurrentBrew.DurationSeconds, Is.EqualTo(2.0f));
        Assert.That(result.CurrentBrew.ProgressSeconds, Is.EqualTo(0f));
        Assert.That(result.CurrentBrew.IsComplete, Is.False);
    }

    [Test]
    public void StartBrew_ThrowsWhenBrewInProgress()
    {
        var brewing = StartFermenting();

        Assert.Throws<InvalidOperationException>(() =>
            GameActions.StartBrew(brewing, _recipe));
    }

    [Test]
    public void StartBrew_ThrowsWhenReadyToBottle()
    {
        var ready = FermentToReady();

        Assert.Throws<InvalidOperationException>(() =>
            GameActions.StartBrew(ready, _recipe));
    }

    [Test]
    public void StartBrew_ThrowsWhenBottling()
    {
        var ready = FermentToReady();
        var bottling = GameActions.StartBottling(ready, _recipe);

        Assert.Throws<InvalidOperationException>(() =>
            GameActions.StartBrew(bottling, _recipe));
    }

    [Test]
    public void StartBrew_DeductsBatchCost()
    {
        var result = StartBrewing();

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
    public void StartBrew_ThrowsWhenBottlingReserveMissing()
    {
        // Affords the batch alone (7.50) but not the bottling reserve (2.00).
        var shortReserve = _initialState with { Money = 9.49m };

        Assert.Throws<InvalidOperationException>(() =>
            GameActions.StartBrew(shortReserve, _recipe));
    }

    [Test]
    public void StartBrew_ExactMoney_ReservesBottlingCost()
    {
        var exact = _initialState with { Money = 9.50m };

        var result = GameActions.StartBrew(exact, _recipe);

        Assert.That(result.CurrentBrew, Is.Not.Null);
        Assert.That(result.Money, Is.EqualTo(2.00m));
    }

    [Test]
    public void Tick_MashAdvancesProgress()
    {
        var brewing = StartBrewing();
        var result = GameActions.Tick(brewing, 1.0f, _recipe);

        Assert.That(result.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.Mash));
        Assert.That(result.CurrentBrew.ProgressSeconds, Is.EqualTo(1.0f));
        Assert.That(result.CurrentBrew.ProgressPercent, Is.EqualTo(50f));
    }

    [Test]
    public void Tick_MashCompletesIntoBoil()
    {
        var brewing = StartBrewing();
        var result = GameActions.TickWithEvents(brewing, 2.0f, _recipe);

        Assert.That(result.State.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.Boil));
        Assert.That(result.State.CurrentBrew.ProgressSeconds, Is.EqualTo(0f));
        Assert.That(result.State.CurrentBrew.DurationSeconds, Is.EqualTo(3.0f));
        Assert.That(result.Events, Has.Count.EqualTo(1));
        Assert.That(result.Events[0], Is.EqualTo(new BrewStageCompletedEvent
        {
            RecipeId = "test-ale",
            RecipeName = "Test Ale",
            Stage = BrewPhase.Mash
        }));
    }

    [Test]
    public void Tick_BoilCompletesIntoFermenting()
    {
        var boiling = GameActions.Tick(StartBrewing(), 2.0f, _recipe);
        var result = GameActions.TickWithEvents(boiling, 3.0f, _recipe);

        Assert.That(result.State.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.Fermenting));
        Assert.That(result.State.CurrentBrew.ProgressSeconds, Is.EqualTo(0f));
        Assert.That(result.State.CurrentBrew.DurationSeconds, Is.EqualTo(5.0f));
        Assert.That(result.Events, Has.Count.EqualTo(1));
        Assert.That(((BrewStageCompletedEvent)result.Events[0]).Stage, Is.EqualTo(BrewPhase.Boil));
    }

    [Test]
    public void Tick_AdvancesProgress()
    {
        var brewing = StartFermenting();
        var result = GameActions.Tick(brewing, 2.5f, _recipe);

        Assert.That(result.CurrentBrew!.ProgressSeconds, Is.EqualTo(2.5f));
        Assert.That(result.CurrentBrew.ProgressPercent, Is.EqualTo(50f));
        Assert.That(result.CurrentBrew.Phase, Is.EqualTo(BrewPhase.Fermenting));
        Assert.That(result.CurrentBrew.IsComplete, Is.False);
    }

    [Test]
    public void Tick_CompletesFermentationIntoReadyToBottle()
    {
        var brewing = StartFermenting();
        var result = GameActions.Tick(brewing, 5.0f, _recipe);

        Assert.That(result.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.ReadyToBottle));
        Assert.That(result.CurrentBrew.BottlesProduced, Is.EqualTo(6));
        Assert.That(result.BottlesInStock, Is.EqualTo(0));
        Assert.That(result.ConditioningBatches, Is.Empty);
        Assert.That(result.TotalBrewsCompleted, Is.EqualTo(1));
    }

    [Test]
    public void Tick_FermentationCompleted_FiresEvent()
    {
        var fermenting = StartFermenting();
        var result = GameActions.TickWithEvents(fermenting, 5.0f, _recipe);

        Assert.That(result.State.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.ReadyToBottle));
        Assert.That(result.Events, Has.Count.EqualTo(1));
        Assert.That(((BrewStageCompletedEvent)result.Events[0]).Stage, Is.EqualTo(BrewPhase.Fermenting));
    }

    [Test]
    public void Tick_CapsProgressAtDuration()
    {
        var brewing = StartFermenting();
        var result = GameActions.Tick(brewing, 999f, _recipe);

        Assert.That(result.CurrentBrew!.ProgressSeconds, Is.EqualTo(5.0f));
        Assert.That(result.CurrentBrew.Phase, Is.EqualTo(BrewPhase.ReadyToBottle));
    }

    [Test]
    public void Tick_LeftoverTimeCarriesAcrossStages()
    {
        // One big tick covers mash (2) + boil (3) + fermentation (5).
        var brewing = StartBrewing();
        var result = GameActions.TickWithEvents(brewing, 10.0f, _recipe);

        Assert.That(result.State.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.ReadyToBottle));
        Assert.That(result.State.TotalBrewsCompleted, Is.EqualTo(1));
        Assert.That(result.Events, Has.Count.EqualTo(3));
        Assert.That(((BrewStageCompletedEvent)result.Events[0]).Stage, Is.EqualTo(BrewPhase.Mash));
        Assert.That(((BrewStageCompletedEvent)result.Events[1]).Stage, Is.EqualTo(BrewPhase.Boil));
        Assert.That(((BrewStageCompletedEvent)result.Events[2]).Stage, Is.EqualTo(BrewPhase.Fermenting));
    }

    [Test]
    public void Tick_InstantStagesCompleteImmediately()
    {
        // Duration 0 means the stage completes on the next tick (config: "instant").
        var instantRecipe = _recipe with { MashingDurationSeconds = 0f, BoilingDurationSeconds = 0f };
        var brewing = GameActions.StartBrew(_initialState, instantRecipe);
        var result = GameActions.TickWithEvents(brewing, 1.0f, instantRecipe);

        Assert.That(result.State.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.Fermenting));
        Assert.That(result.State.CurrentBrew.ProgressSeconds, Is.EqualTo(1.0f));
        Assert.That(result.Events, Has.Count.EqualTo(2));
        Assert.That(((BrewStageCompletedEvent)result.Events[0]).Stage, Is.EqualTo(BrewPhase.Mash));
        Assert.That(((BrewStageCompletedEvent)result.Events[1]).Stage, Is.EqualTo(BrewPhase.Boil));
    }

    [Test]
    public void Tick_NoBrewInProgress_ReturnsUnchanged()
    {
        var result = GameActions.Tick(_initialState, 5.0f, _recipe);

        Assert.That(result, Is.EqualTo(_initialState));
    }

    [Test]
    public void TickWithEvents_NothingCompletes_NoEvents()
    {
        var fermenting = StartFermenting();
        var result = GameActions.TickWithEvents(fermenting, 1.0f, _recipe);

        Assert.That(result.Events, Is.Empty);
        Assert.That(result.State.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.Fermenting));
        Assert.That(result.State.CurrentBrew.ProgressSeconds, Is.EqualTo(1.0f));
    }

    [Test]
    public void Tick_ReadyToBottle_DoesNotAdvance()
    {
        var ready = FermentToReady();
        var result = GameActions.Tick(ready, 1.0f, _recipe);

        Assert.That(result, Is.EqualTo(ready));
    }

    [Test]
    public void StartBottling_ThrowsWhenNoBrew()
    {
        Assert.Throws<InvalidOperationException>(() =>
            GameActions.StartBottling(_initialState, _recipe));
    }

    [Test]
    public void StartBottling_ThrowsWhenStillFermenting()
    {
        var brewing = StartFermenting();

        Assert.Throws<InvalidOperationException>(() =>
            GameActions.StartBottling(brewing, _recipe));
    }

    [Test]
    public void StartBottling_ThrowsWhenNotEnoughMoney()
    {
        var ready = FermentToReady() with { Money = 1.99m };

        Assert.Throws<InvalidOperationException>(() =>
            GameActions.StartBottling(ready, _recipe));
    }

    [Test]
    public void StartBottling_DeductsCostAndStartsBottling()
    {
        var ready = FermentToReady();
        var result = GameActions.StartBottling(ready, _recipe);

        Assert.That(result.Money, Is.EqualTo(90.50m));
        Assert.That(result.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.Bottling));
        Assert.That(result.CurrentBrew.ProgressSeconds, Is.EqualTo(0f));
        Assert.That(result.CurrentBrew.DurationSeconds, Is.EqualTo(2.0f));
    }

    [Test]
    public void Tick_BottlingCompletes_FreesFermenterAndStartsConditioning()
    {
        var result = BottleToConditioning();

        Assert.That(result.CurrentBrew, Is.Null);
        Assert.That(result.BottlesInStock, Is.EqualTo(0));
        Assert.That(result.ConditioningBatches, Has.Count.EqualTo(1));
        Assert.That(result.ConditioningBatches[0].Bottles, Is.EqualTo(6));
        Assert.That(result.ConditioningBatches[0].RemainingSeconds, Is.EqualTo(4.0f));
        Assert.That(result.BottlesConditioning, Is.EqualTo(6));
    }

    [Test]
    public void Tick_BottlingCompletes_FiresEvent()
    {
        var ready = FermentToReady();
        var bottling = GameActions.StartBottling(ready, _recipe);
        var result = GameActions.TickWithEvents(bottling, 2.0f, _recipe);

        Assert.That(result.State.CurrentBrew, Is.Null);
        Assert.That(result.Events, Has.Count.EqualTo(1));
        Assert.That(((BrewStageCompletedEvent)result.Events[0]).Stage, Is.EqualTo(BrewPhase.Bottling));
    }

    [Test]
    public void Tick_ConditioningAdvancesWithoutCompleting()
    {
        var conditioning = BottleToConditioning();
        var result = GameActions.Tick(conditioning, 1.0f, _recipe);

        Assert.That(result.ConditioningBatches, Has.Count.EqualTo(1));
        Assert.That(result.ConditioningBatches[0].RemainingSeconds, Is.EqualTo(3.0f));
        Assert.That(result.ConditioningBatches[0].ProgressPercent, Is.EqualTo(25f));
        Assert.That(result.BottlesInStock, Is.EqualTo(0));
    }

    [Test]
    public void Tick_ConditioningCompletes_AddsToStock()
    {
        var conditioning = BottleToConditioning();
        var result = GameActions.Tick(conditioning, 4.0f, _recipe);

        Assert.That(result.ConditioningBatches, Is.Empty);
        Assert.That(result.BottlesInStock, Is.EqualTo(6));
        Assert.That(result.BottlesConditioning, Is.EqualTo(0));
    }

    [Test]
    public void Tick_ConditioningCompletes_FiresEvent()
    {
        var conditioning = BottleToConditioning();
        var result = GameActions.TickWithEvents(conditioning, 4.0f, _recipe);

        Assert.That(result.State.BottlesInStock, Is.EqualTo(6));
        Assert.That(result.Events, Has.Count.EqualTo(1));
        var conditioningEvent = (ConditioningCompletedEvent)result.Events[0];
        Assert.That(conditioningEvent.RecipeId, Is.EqualTo("test-ale"));
        Assert.That(conditioningEvent.RecipeName, Is.EqualTo("Test Ale"));
        Assert.That(conditioningEvent.Bottles, Is.EqualTo(6));
    }

    [Test]
    public void Tick_BrewAndConditioningAdvanceInParallel()
    {
        // Pipeline: batch 1 is conditioning while batch 2 brews.
        var conditioning = BottleToConditioning();
        var brewing = GameActions.StartBrew(conditioning, _recipe);
        var result = GameActions.Tick(brewing, 1.0f, _recipe);

        Assert.That(result.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.Mash));
        Assert.That(result.CurrentBrew.ProgressSeconds, Is.EqualTo(1.0f));
        Assert.That(result.ConditioningBatches[0].RemainingSeconds, Is.EqualTo(3.0f));
    }

    [Test]
    public void SellCarton_IncreasesMoneyAndReputation()
    {
        var withStock = _initialState with { BottlesInStock = 12 };
        var result = GameActions.SellCarton(withStock, _recipe, _config);

        // One carton = 6 bottles at 3.25 each, reputation per bottle bundled.
        Assert.That(result.Money, Is.EqualTo(119.50m));
        Assert.That(result.Reputation, Is.EqualTo(12));
        Assert.That(result.BottlesInStock, Is.EqualTo(6));
        Assert.That(result.TotalBottlesSold, Is.EqualTo(6));
        Assert.That(result.CartonsSoldToday, Is.EqualTo(1));
    }

    [Test]
    public void SellCarton_ThrowsWhenNoStock()
    {
        Assert.Throws<InvalidOperationException>(() =>
            GameActions.SellCarton(_initialState, _recipe, _config));
    }

    [Test]
    public void SellCarton_ThrowsWhenPartialStock()
    {
        // Fewer bottles than a full carton cannot be sold yet.
        var partial = _initialState with { BottlesInStock = 5 };

        Assert.Throws<InvalidOperationException>(() =>
            GameActions.SellCarton(partial, _recipe, _config));
    }

    [Test]
    public void SellCarton_LeftoverPartialStockStaysUnsold()
    {
        var withStock = _initialState with { BottlesInStock = 7 };
        var result = GameActions.SellCarton(withStock, _recipe, _config);

        Assert.That(result.BottlesInStock, Is.EqualTo(1));
        Assert.Throws<InvalidOperationException>(() =>
            GameActions.SellCarton(result, _recipe, _config));
    }

    [Test]
    public void SellCarton_ThrowsWhenDailyLimitReached()
    {
        var withStock = _initialState with { BottlesInStock = 18 };
        var afterOne = GameActions.SellCarton(withStock, _recipe, _config);
        var afterTwo = GameActions.SellCarton(afterOne, _recipe, _config);

        Assert.That(afterTwo.CartonsSoldToday, Is.EqualTo(2));
        Assert.That(afterTwo.BottlesInStock, Is.EqualTo(6));
        Assert.Throws<InvalidOperationException>(() =>
            GameActions.SellCarton(afterTwo, _recipe, _config));
    }

    [Test]
    public void SellCarton_ThrowsWhileOnlyConditioning()
    {
        var conditioning = BottleToConditioning();

        Assert.That(conditioning.BottlesConditioning, Is.GreaterThan(0));
        Assert.Throws<InvalidOperationException>(() =>
            GameActions.SellCarton(conditioning, _recipe, _config));
    }

    [Test]
    public void Tick_DayProgressAccumulatesWithoutRollover()
    {
        var result = GameActions.TickWithEvents(_initialState, 10.0f, _recipe, _config.DayDurationSeconds);

        Assert.That(result.State.Day, Is.EqualTo(1));
        Assert.That(result.State.DayProgressSeconds, Is.EqualTo(10.0f));
        Assert.That(result.Events, Is.Empty);
    }

    [Test]
    public void Tick_DayRollover_ResetsDemandAndFiresEvent()
    {
        var endOfDay = _initialState with
        {
            BottlesInStock = 6,
            CartonsSoldToday = 2,
            DayProgressSeconds = 59f
        };
        var result = GameActions.TickWithEvents(endOfDay, 2.0f, _recipe, _config.DayDurationSeconds);

        Assert.That(result.State.Day, Is.EqualTo(2));
        Assert.That(result.State.CartonsSoldToday, Is.EqualTo(0));
        Assert.That(result.State.DayProgressSeconds, Is.EqualTo(1.0f)); // leftover carries over
        Assert.That(result.Events, Has.Count.EqualTo(1));
        Assert.That(result.Events[0], Is.EqualTo(new NewDayEvent { Day = 2 }));
    }

    [Test]
    public void Tick_BigTickCanPassMultipleDays()
    {
        var result = GameActions.TickWithEvents(_initialState, 130.0f, _recipe, _config.DayDurationSeconds);

        Assert.That(result.State.Day, Is.EqualTo(3));
        Assert.That(result.State.DayProgressSeconds, Is.EqualTo(10.0f));
        Assert.That(result.Events, Has.Count.EqualTo(2));
        Assert.That(result.Events[0], Is.EqualTo(new NewDayEvent { Day = 2 }));
        Assert.That(result.Events[1], Is.EqualTo(new NewDayEvent { Day = 3 }));
    }

    [Test]
    public void Tick_NewDay_LeftoverBottlesCarryOverAndDemandRefreshes()
    {
        // Sell one carton, let the day end: unsold bottles stay in stock
        // and the pub's walk-in demand refreshes.
        var withStock = _initialState with { BottlesInStock = 12 };
        var sold = GameActions.SellCarton(withStock, _recipe, _config);
        var nextDay = GameActions.Tick(sold, 60.0f, _recipe, _config.DayDurationSeconds);

        Assert.That(nextDay.Day, Is.EqualTo(2));
        Assert.That(nextDay.BottlesInStock, Is.EqualTo(6));
        Assert.That(nextDay.CartonsSoldToday, Is.EqualTo(0));

        // And a fresh carton can be sold on the new day.
        var soldAgain = GameActions.SellCarton(nextDay, _recipe, _config);
        Assert.That(soldAgain.BottlesInStock, Is.EqualTo(0));
        Assert.That(soldAgain.CartonsSoldToday, Is.EqualTo(1));
    }

    [Test]
    public void FullLoop_BrewBottleConditionSell()
    {
        // Start brewing (costs 7.50)
        var state = StartBrewing();
        Assert.That(state.Money, Is.EqualTo(92.50m));

        // Mash (2s), boil (3s), ferment (5s) to ready-to-bottle: no bottles yet
        state = GameActions.Tick(state, 2.0f, _recipe);
        Assert.That(state.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.Boil));
        state = GameActions.Tick(state, 3.0f, _recipe);
        Assert.That(state.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.Fermenting));
        state = GameActions.Tick(state, 5.0f, _recipe);
        Assert.That(state.CurrentBrew!.Phase, Is.EqualTo(BrewPhase.ReadyToBottle));
        Assert.That(state.BottlesInStock, Is.EqualTo(0));

        // Bottle (costs 2.00), run finishes into conditioning
        state = GameActions.StartBottling(state, _recipe);
        Assert.That(state.Money, Is.EqualTo(90.50m));
        state = GameActions.Tick(state, 2.0f, _recipe);
        Assert.That(state.CurrentBrew, Is.Null);
        Assert.That(state.BottlesConditioning, Is.EqualTo(6));

        // Condition, then bottles become sellable
        state = GameActions.Tick(state, 4.0f, _recipe);
        Assert.That(state.BottlesInStock, Is.EqualTo(6));

        // Sell one carton at the pub (6 bottles)
        state = GameActions.SellCarton(state, _recipe, _config);
        Assert.That(state.Money, Is.EqualTo(110.00m));
        Assert.That(state.Reputation, Is.EqualTo(12));
        Assert.That(state.BottlesInStock, Is.EqualTo(0));
        Assert.That(state.TotalBottlesSold, Is.EqualTo(6));
        Assert.That(state.CartonsSoldToday, Is.EqualTo(1));
    }

    [Test]
    public void NoSoftLock_ReservedMoneyAlwaysCoversBottling()
    {
        // Exactly enough for batch + bottling reserve: every step must succeed.
        var state = _initialState with { Money = 9.50m };

        state = GameActions.StartBrew(state, _recipe);
        Assert.That(state.Money, Is.EqualTo(2.00m));

        state = GameActions.Tick(state, 10.0f, _recipe); // mash 2 + boil 3 + ferment 5
        state = GameActions.StartBottling(state, _recipe);
        Assert.That(state.Money, Is.EqualTo(0m));

        state = GameActions.Tick(state, 2.0f, _recipe);
        state = GameActions.Tick(state, 4.0f, _recipe);
        Assert.That(state.BottlesInStock, Is.EqualTo(6));

        state = GameActions.SellCarton(state, _recipe, _config);
        Assert.That(state.Money, Is.EqualTo(19.50m));
    }
}
