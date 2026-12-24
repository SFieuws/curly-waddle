using LocalBrew.Core;

namespace LocalBrew.Core.Tests;

// All JSON below is fictional test input, not the real gamesettings.json.
[TestFixture]
public class ConfigLoaderTests
{
    [Test]
    public void LoadFromJson_ParsesValidConfig()
    {
        var json = """
        {
            "startingMoney": 100.0,
            "startingReputation": 5,
            "dayDurationSeconds": 90.0,
            "bottlesPerCarton": 6,
            "maxCartonSalesPerDay": 3,
            "recipes": [
                {
                    "id": "test-beer",
                    "name": "Test Beer",
                    "style": "Test Style",
                    "mashingDurationSeconds": 1.0,
                    "boilingDurationSeconds": 2.0,
                    "fermentationDurationSeconds": 5.0,
                    "bottlingDurationSeconds": 2.0,
                    "conditioningDurationSeconds": 3.0,
                    "bottlesPerBatch": 6,
                    "pricePerBottle": 3.00,
                    "costPerBatch": 12.0,
                    "bottlingCostPerBatch": 1.50,
                    "reputationPerSale": 2
                }
            ]
        }
        """;

        var config = ConfigLoader.LoadFromJson(json);

        Assert.That(config.StartingMoney, Is.EqualTo(100.0m));
        Assert.That(config.StartingReputation, Is.EqualTo(5));
        Assert.That(config.DayDurationSeconds, Is.EqualTo(90.0f));
        Assert.That(config.BottlesPerCarton, Is.EqualTo(6));
        Assert.That(config.MaxCartonSalesPerDay, Is.EqualTo(3));
        Assert.That(config.Recipes, Has.Count.EqualTo(1));

        var recipe = config.GetRecipe("test-beer");
        Assert.That(recipe, Is.Not.Null);
        Assert.That(recipe!.Name, Is.EqualTo("Test Beer"));
        Assert.That(recipe.MashingDurationSeconds, Is.EqualTo(1.0f));
        Assert.That(recipe.BoilingDurationSeconds, Is.EqualTo(2.0f));
        Assert.That(recipe.FermentationDurationSeconds, Is.EqualTo(5.0f));
        Assert.That(recipe.BottlingDurationSeconds, Is.EqualTo(2.0f));
        Assert.That(recipe.ConditioningDurationSeconds, Is.EqualTo(3.0f));
        Assert.That(recipe.BottlesPerBatch, Is.EqualTo(6));
        Assert.That(recipe.PricePerBottle, Is.EqualTo(3.00m));
        Assert.That(recipe.CostPerBatch, Is.EqualTo(12.0m));
        Assert.That(recipe.BottlingCostPerBatch, Is.EqualTo(1.50m));
    }

    [Test]
    public void LoadFromJson_MissingStageDurations_DefaultToZero()
    {
        // Older configs without mash/boil durations still load; the stages are instant.
        var json = """
        {
            "startingMoney": 0,
            "startingReputation": 0,
            "recipes": [
                {
                    "id": "test-beer",
                    "name": "Test Beer",
                    "style": "Test Style",
                    "fermentationDurationSeconds": 5.0,
                    "bottlesPerBatch": 6,
                    "pricePerBottle": 3.00,
                    "costPerBatch": 12.0,
                    "reputationPerSale": 2
                }
            ]
        }
        """;

        var recipe = ConfigLoader.LoadFromJson(json).GetRecipe("test-beer");

        Assert.That(recipe, Is.Not.Null);
        Assert.That(recipe!.MashingDurationSeconds, Is.EqualTo(0f));
        Assert.That(recipe.BoilingDurationSeconds, Is.EqualTo(0f));
    }

    [Test]
    public void LoadFromJson_MissingPubFields_UseDefaults()
    {
        // Older configs without the pub/day fields still load:
        // no day cycle, and the standard carton rules apply.
        var json = """
        {
            "startingMoney": 0,
            "startingReputation": 0,
            "recipes": []
        }
        """;

        var config = ConfigLoader.LoadFromJson(json);

        Assert.That(config.DayDurationSeconds, Is.EqualTo(0f));
        Assert.That(config.BottlesPerCarton, Is.EqualTo(6));
        Assert.That(config.MaxCartonSalesPerDay, Is.EqualTo(2));
    }

    [Test]
    public void GetRecipe_ReturnsNullForUnknownId()
    {
        var json = """
        {
            "startingMoney": 0,
            "startingReputation": 0,
            "recipes": []
        }
        """;

        var config = ConfigLoader.LoadFromJson(json);
        var recipe = config.GetRecipe("nonexistent");

        Assert.That(recipe, Is.Null);
    }

    [Test]
    public void GetRecipe_IsCaseInsensitive()
    {
        var json = """
        {
            "startingMoney": 0,
            "startingReputation": 0,
            "recipes": [
                {
                    "id": "Test-Beer",
                    "name": "Test Beer",
                    "style": "Test Style",
                    "fermentationDurationSeconds": 5.0,
                    "bottlesPerBatch": 6,
                    "pricePerBottle": 3.00,
                    "costPerBatch": 12.0,
                    "reputationPerSale": 2
                }
            ]
        }
        """;

        var config = ConfigLoader.LoadFromJson(json);

        Assert.That(config.GetRecipe("test-beer"), Is.Not.Null);
        Assert.That(config.GetRecipe("TEST-BEER"), Is.Not.Null);
        Assert.That(config.GetRecipe("Test-Beer"), Is.Not.Null);
    }
}
