using LocalBrew.Core;

namespace LocalBrew.Core.Tests;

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
            "recipes": [
                {
                    "id": "test-beer",
                    "name": "Test Beer",
                    "style": "Test Style",
                    "fermentationDurationSeconds": 5.0,
                    "bottlesPerBatch": 6,
                    "pricePerBottle": 3.00,
                    "reputationPerSale": 2
                }
            ]
        }
        """;

        var config = ConfigLoader.LoadFromJson(json);

        Assert.That(config.StartingMoney, Is.EqualTo(100.0m));
        Assert.That(config.StartingReputation, Is.EqualTo(5));
        Assert.That(config.Recipes, Has.Count.EqualTo(1));

        var recipe = config.GetRecipe("test-beer");
        Assert.That(recipe, Is.Not.Null);
        Assert.That(recipe!.Name, Is.EqualTo("Test Beer"));
        Assert.That(recipe.FermentationDurationSeconds, Is.EqualTo(5.0f));
        Assert.That(recipe.BottlesPerBatch, Is.EqualTo(6));
        Assert.That(recipe.PricePerBottle, Is.EqualTo(3.00m));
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
                    "id": "Belgian-Blond",
                    "name": "Belgian Blond",
                    "style": "Belgian Blond Ale",
                    "fermentationDurationSeconds": 10.0,
                    "bottlesPerBatch": 12,
                    "pricePerBottle": 4.50,
                    "reputationPerSale": 1
                }
            ]
        }
        """;

        var config = ConfigLoader.LoadFromJson(json);

        Assert.That(config.GetRecipe("belgian-blond"), Is.Not.Null);
        Assert.That(config.GetRecipe("BELGIAN-BLOND"), Is.Not.Null);
        Assert.That(config.GetRecipe("Belgian-Blond"), Is.Not.Null);
    }
}
