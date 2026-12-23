namespace LocalBrew.Core;

/// <summary>
/// Pure game actions. Each takes a GameState and returns a new GameState.
/// No side effects, no engine dependencies — fully testable with NUnit.
/// </summary>
public static class GameActions
{
    /// <summary>
    /// Start brewing a batch of the specified recipe.
    /// Deducts the recipe's batch cost from money.
    /// Fails if a brew is already in progress or the player cannot afford
    /// the batch (cozy no-soft-lock guard).
    /// </summary>
    public static GameState StartBrew(GameState state, RecipeConfig recipe)
    {
        if (state.CurrentBrew is { IsComplete: false })
            throw new InvalidOperationException("A brew is already in progress.");

        if (state.Money < recipe.CostPerBatch)
            throw new InvalidOperationException(
                $"Not enough money to brew {recipe.Name}: {recipe.CostPerBatch:C} needed, {state.Money:C} available.");

        var newBrew = new BrewState
        {
            RecipeId = recipe.Id,
            RecipeName = recipe.Name,
            DurationSeconds = recipe.FermentationDurationSeconds,
            ProgressSeconds = 0f,
            BottlesProduced = 0
        };

        return state with { CurrentBrew = newBrew, Money = state.Money - recipe.CostPerBatch };
    }

    /// <summary>
    /// Advance fermentation by deltaSeconds. Called by Godot Timer.
    /// When complete, adds bottles to stock.
    /// </summary>
    public static GameState Tick(GameState state, float deltaSeconds, RecipeConfig recipe)
    {
        if (state.CurrentBrew is null)
            return state;

        var brew = state.CurrentBrew;

        // Already complete, nothing to do
        if (brew.IsComplete)
            return state;

        var newProgress = Math.Min(brew.ProgressSeconds + deltaSeconds, brew.DurationSeconds);
        var updatedBrew = brew with { ProgressSeconds = newProgress };

        // Check if this tick completed the brew
        if (updatedBrew.IsComplete && !brew.IsComplete)
        {
            updatedBrew = updatedBrew with { BottlesProduced = recipe.BottlesPerBatch };
            return state with
            {
                CurrentBrew = updatedBrew,
                BottlesInStock = state.BottlesInStock + recipe.BottlesPerBatch,
                TotalBrewsCompleted = state.TotalBrewsCompleted + 1
            };
        }

        return state with { CurrentBrew = updatedBrew };
    }

    /// <summary>
    /// Sell one bottle. Increases money and reputation.
    /// Fails if no bottles in stock.
    /// </summary>
    public static GameState SellBottle(GameState state, RecipeConfig recipe)
    {
        if (state.BottlesInStock <= 0)
            throw new InvalidOperationException("No bottles in stock to sell.");

        return state with
        {
            Money = state.Money + recipe.PricePerBottle,
            Reputation = state.Reputation + recipe.ReputationPerSale,
            BottlesInStock = state.BottlesInStock - 1,
            TotalBottlesSold = state.TotalBottlesSold + 1
        };
    }
}
