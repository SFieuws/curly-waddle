namespace LocalBrew.Core;

/// <summary>
/// Base type for events produced by game actions. Events are plain data:
/// the engine-agnostic core returns them alongside the new state, and the
/// presentation layer (Godot) decides how to show them.
/// </summary>
public abstract record GameEvent;

/// <summary>
/// A timed brew stage completed during Tick: mash, boil, fermentation or bottling.
/// Stage is the phase that just finished (e.g. Fermenting completed into ReadyToBottle).
/// </summary>
public record BrewStageCompletedEvent : GameEvent
{
    public required string RecipeId { get; init; }
    public required string RecipeName { get; init; }
    public required BrewPhase Stage { get; init; }
}

/// <summary>
/// A conditioning batch finished during Tick; its bottles moved into sellable stock.
/// </summary>
public record ConditioningCompletedEvent : GameEvent
{
    public required string RecipeId { get; init; }
    public required string RecipeName { get; init; }
    public required int Bottles { get; init; }
}

/// <summary>
/// A new game day started during Tick; the pub's walk-in demand has refreshed.
/// </summary>
public record NewDayEvent : GameEvent
{
    public required int Day { get; init; }
}

/// <summary>
/// Result of TickWithEvents: the new game state plus every event fired during the tick.
/// A single tick can complete several stages, so Events can hold multiple entries.
/// </summary>
public record TickResult
{
    public required GameState State { get; init; }
    public IReadOnlyList<GameEvent> Events { get; init; } = [];
}
