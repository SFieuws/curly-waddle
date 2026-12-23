namespace LocalBrew.Core;

/// <summary>
/// Configuration for a beer recipe. All values are data-driven from JSON.
/// </summary>
public record RecipeConfig
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Style { get; init; }

    /// <summary>Mash time per batch. 0 means the stage completes instantly on the next tick.</summary>
    public float MashingDurationSeconds { get; init; }

    /// <summary>Boil time per batch. 0 means the stage completes instantly on the next tick.</summary>
    public float BoilingDurationSeconds { get; init; }

    public float FermentationDurationSeconds { get; init; }
    public float BottlingDurationSeconds { get; init; }
    public float ConditioningDurationSeconds { get; init; }
    public int BottlesPerBatch { get; init; }
    public decimal PricePerBottle { get; init; }
    public decimal CostPerBatch { get; init; }
    public decimal BottlingCostPerBatch { get; init; }
    public int ReputationPerSale { get; init; }
    public string Description { get; init; } = string.Empty;
}

/// <summary>
/// Game-wide configuration loaded from JSON.
/// </summary>
public record GameConfig
{
    public required List<RecipeConfig> Recipes { get; init; }
    public decimal StartingMoney { get; init; } = 0m;
    public int StartingReputation { get; init; } = 0;

    public RecipeConfig? GetRecipe(string id) =>
        Recipes.FirstOrDefault(r => r.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
}
