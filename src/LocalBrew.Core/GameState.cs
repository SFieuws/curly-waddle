namespace LocalBrew.Core;

/// <summary>
/// The stage of the batch currently being brewed.
/// </summary>
public enum BrewPhase
{
    /// <summary>Mashing is running; progress advances with Tick.</summary>
    Mash,

    /// <summary>Boiling is running; progress advances with Tick.</summary>
    Boil,

    /// <summary>Fermentation is running; progress advances with Tick.</summary>
    Fermenting,

    /// <summary>Fermentation is done; flat beer waits for the player to bottle it.</summary>
    ReadyToBottle,

    /// <summary>Bottling run in progress; the fermenter stays occupied until it finishes.</summary>
    Bottling
}

/// <summary>
/// Immutable game state. All mutations return a new GameState instance.
/// </summary>
public record GameState
{
    public decimal Money { get; init; } = 0m;
    public int Reputation { get; init; } = 0;
    public BrewState? CurrentBrew { get; init; }

    /// <summary>Conditioned bottles ready to sell.</summary>
    public int BottlesInStock { get; init; } = 0;

    /// <summary>Bottled batches still conditioning; not sellable yet.</summary>
    public IReadOnlyList<ConditioningBatch> ConditioningBatches { get; init; } = [];

    public int TotalBrewsCompleted { get; init; } = 0;
    public int TotalBottlesSold { get; init; } = 0;

    /// <summary>Current game day, starting at 1. Days pass in real time (config-driven).</summary>
    public int Day { get; init; } = 1;

    /// <summary>Seconds elapsed within the current day.</summary>
    public float DayProgressSeconds { get; init; } = 0f;

    /// <summary>Cartons sold at the pub today; reset at each day rollover.</summary>
    public int CartonsSoldToday { get; init; } = 0;

    /// <summary>Total bottles currently conditioning.</summary>
    public int BottlesConditioning => ConditioningBatches.Sum(b => b.Bottles);
}

/// <summary>
/// State of the batch currently being brewed.
/// ProgressSeconds/DurationSeconds track the current phase:
/// mash, boil or fermentation progress while brewing, bottling progress while Bottling.
/// Stages advance automatically through Mash -&gt; Boil -&gt; Fermenting -&gt; ReadyToBottle;
/// ReadyToBottle waits for the player and Bottling is started manually.
/// </summary>
public record BrewState
{
    public required string RecipeId { get; init; }
    public required string RecipeName { get; init; }
    public BrewPhase Phase { get; init; } = BrewPhase.Fermenting;
    public float ProgressSeconds { get; init; } = 0f;
    public float DurationSeconds { get; init; }
    public bool IsComplete => ProgressSeconds >= DurationSeconds;
    public float ProgressPercent => DurationSeconds > 0 ? Math.Min(ProgressSeconds / DurationSeconds * 100f, 100f) : 0f;
    public int BottlesProduced { get; init; } = 0;
}

/// <summary>
/// A bottled batch conditioning on the shelf before it can be sold.
/// Bottle conditioning carbonates the beer, like priming sugar in real brewing.
/// </summary>
public record ConditioningBatch
{
    public required string RecipeId { get; init; }
    public required string RecipeName { get; init; }
    public int Bottles { get; init; }
    public float RemainingSeconds { get; init; }
    public float DurationSeconds { get; init; }
    public float ProgressPercent => DurationSeconds > 0
        ? Math.Min((DurationSeconds - RemainingSeconds) / DurationSeconds * 100f, 100f)
        : 100f;
}
