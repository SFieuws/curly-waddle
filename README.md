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
│       ├── icon.svg               # Game icon (hand-authored SVG)
│       ├── assets/
│       │   └── fonts/             # Varela Round + Fredoka SemiBold (OFL) + licenses
│       ├── scenes/
│       │   └── main.tscn          # Root scene — the UI itself is built in code
│       ├── scripts/
│       │   ├── GameController.cs  # Game loop + code-built brewery scene
│       │   └── ui/
│       │       ├── Palette.cs         # Warm cream/copper/amber color palette
│       │       ├── UiFactory.cs       # Fonts, rounded panels, styled buttons
│       │       ├── BackdropView.cs    # Wall + wooden floor (custom drawn)
│       │       ├── FermenterView.cs   # Copper fermenter: beer, bubbles, foam, gauge, steam
│       │       └── BottleShelfView.cs # Wooden shelf; bottles fill up and sell off
│       └── Config/
│           └── gamesettings.json  # Copy of game config
├── tests/
│   └── LocalBrew.Core.Tests/      # NUnit tests (15 tests, no engine needed)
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

# Run all 15 tests
dotnet test LocalBrew.sln

# Build the Godot project's C# assembly
dotnet build src/LocalBrew.Game/LocalBrew.csproj
```

## Run the Game

1. Open Godot: `C:\Tools\Godot\Godot_v4.8-stable_mono_win64.exe`
2. **Import** → navigate to `Brew Game/src/LocalBrew.Game/project.godot`
3. Press **F5** to run

Or run directly from a terminal:

```bash
cd src/LocalBrew.Game
"C:\Tools\Godot\Godot_v4.8-stable_mono_win64.exe" --path .
```

## First Delivery: A Satisfying Look

The PoC loop is wrapped in a cozy brewery scene, drawn entirely in code — no binary art assets:

- **Start Brew** → the batch cost is deducted (a red "-cost" floats up, the money counter counts down), then golden beer rises in the fermenter's sight glass while bubbles wobble up and pop, steam drifts off the lid, and a pressure gauge tracks progress. The button shows the batch cost and disables when you can't afford a brew — no soft-lock, sell bottles first.
- **Batch complete** → the tank does a happy bounce, twinkles appear, a drop drips from the tap, and bottles cascade onto the wooden shelf one by one.
- **Sell Bottle** → the rightmost bottle lifts off the shelf and fades, a golden "+price" floats up, the money counter counts up and the reputation label pulses.

Presentation notes:

- All visuals are custom-drawn in C# (`_Draw()`) or built from rounded `StyleBoxFlat` panels — resolution-independent and fully versionable in text files.
- Fonts: **Varela Round** (body) and **Fredoka SemiBold** (titles/buttons), both SIL Open Font License. License texts live in `src/LocalBrew.Game/assets/fonts/`.
- Money formatting follows the system culture (e.g. `1234,56 €`).
- Core logic, config and tests are untouched by presentation work.

### Debug shortcuts

Pass these after `--` when running from a terminal (handy for screenshots and testing):

| Arg | Effect |
|-----|--------|
| `--demo-ferment` | Freezes mid-brew (beer, bubbles, steam visible) |
| `--demo-ready` | Instantly completes a batch (full shelf) |
| `--demo-sell-loop` | Sells a bottle every 1.2 s until stock runs out |

```bash
"C:\Tools\Godot\Godot_v4.8-stable_mono_win64.exe" --path . -- --demo-ready
```

## Configuration

All game values live in `src/LocalBrew.Core/Config/gamesettings.json` (copied to `src/LocalBrew.Game/Config/` for the Godot project). This file is the single source of truth for balance — the README and tests deliberately do not duplicate its values, so tuning config never requires doc or test edits.

| Field | Description |
|-------|-------------|
| `fermentationDurationSeconds` | Brew time per batch |
| `bottlesPerBatch` | Bottles produced per batch |
| `pricePerBottle` | Sale price per bottle |
| `costPerBatch` | Cost deducted when a brew starts (fixed PoC value; ingredient-based later) |
| `reputationPerSale` | Reputation gained per bottle sold |
| `startingMoney` / `startingReputation` | Starting stats |

Edit these values and restart — no code changes needed.

## First Recipe: Belgian Blond

Your own perfected recipe. Golden, smooth, subtle sweetness, dry finish. Family approved.
