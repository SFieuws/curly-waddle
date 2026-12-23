# Local Brew

A cozy brewing game with no fail state. Built with Godot 4.8 (.NET) and a pure C# core library.

## Project Structure

```
Brew Game/
├── LocalBrew.sln                  # .NET solution (Core + Tests)
├── src/
│   ├── LocalBrew.Core/            # Pure C# game logic (no engine deps)
│   │   ├── GameState.cs           # Immutable state records
│   │   ├── GameConfig.cs          # Config-driven recipes
│   │   ├── GameActions.cs         # StartBrew / Tick / SellBottle
│   │   ├── ConfigLoader.cs        # JSON config loader
│   │   └── Config/
│   │       └── gamesettings.json  # Game data (recipes, prices, timings)
│   └── LocalBrew.Game/            # Godot game project (references Core)
│       ├── project.godot          # Godot project file — open this in Godot
│       ├── LocalBrew.csproj       # Godot .NET project
│       ├── scenes/
│       │   └── main.tscn          # Main game scene
│       ├── scripts/
│       │   └── GameController.cs  # UI + game loop
│       └── Config/
│           └── gamesettings.json  # Copy of game config
├── tests/
│   └── LocalBrew.Core.Tests/      # NUnit tests (13 tests, no engine needed)
│       ├── GameActionsTests.cs
│       └── ConfigLoaderTests.cs
└── README.md
```

Dependency flow: `tests/` and `src/LocalBrew.Game` both reference `src/LocalBrew.Core`. The core library has zero engine dependencies, so tests run without Godot.

## Prerequisites

- **.NET 10 SDK** — installed ✅
- **Godot 4.8 .NET** — installed at `C:\Tools\Godot\` ✅

## Build & Test (Core only, no Godot needed)

```bash
# Build everything
dotnet build LocalBrew.sln

# Run all 13 tests
dotnet test LocalBrew.sln
```

## Run the Game

1. Open Godot: `C:\Tools\Godot\Godot_v4.8-stable_mono_win64.exe`
2. **Import** → navigate to `Brew Game/src/LocalBrew.Game/project.godot`
3. Press **F5** to run

The PoC loop: **Start Brew** → watch fermentation bar fill (10 sec) → **Sell Bottle** for money + reputation.

## Configuration

All game values live in `src/LocalBrew.Core/Config/gamesettings.json` (copied to `src/LocalBrew.Game/Config/` for the Godot project):

| Field | Value | Description |
|-------|-------|-------------|
| `fermentationDurationSeconds` | 10.0 | Brew time (short for PoC) |
| `bottlesPerBatch` | 12 | Bottles per batch |
| `pricePerBottle` | 4.50 | Sale price |
| `reputationPerSale` | 1 | Rep per bottle sold |
| `startingMoney` | 50.0 | Starting cash |

Edit these values and restart — no code changes needed.

## First Recipe: Belgian Blond

Your own perfected recipe. Golden, smooth, subtle sweetness, dry finish. Family approved.
