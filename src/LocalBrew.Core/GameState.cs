namespace LocalBrew.Core;

/// <summary>
/// Immutable game state. All mutations return a new GameState instance.
/// </summary>
public record GameState
{
    public decimal Money { get; init; } = 0m;
    public int Reputation { get; init; } = 0;
    public BrewState? CurrentBrew { get; init; }
    public int BottlesInStock { get; init; } = 0;
    public int TotalBrewsCompleted { get; init; } = 0;
    public int TotalBottlesSold { get; init; } = 0;
}

/// <summary>
/// State of an in-progress or completed brew.
/// </summary>
public record BrewState
{
    public required string RecipeId { get; init; }
    public required string RecipeName { get; init; }
    public float ProgressSeconds { get; init; } = 0f;
    public float DurationSeconds { get; init; }
    public bool IsComplete => ProgressSeconds >= DurationSeconds;
    public float ProgressPercent => DurationSeconds > 0 ? Math.Min(ProgressSeconds / DurationSeconds * 100f, 100f) : 0f;
    public int BottlesProduced { get; init; } = 0;
}
