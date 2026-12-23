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
│   │   ├── GameActions.cs         # StartBrew / StartBottling / Tick / SellBottle
│   │   ├── GameEvents.cs          # Stage-completed events + TickResult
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
│       │       ├── BrewStageTrackerView.cs # Stage tracker: mash -> boil -> ferment -> bottle -> condition -> ready
│       │       ├── FermenterView.cs   # Copper fermenter: beer, bubbles, foam, gauge, steam
│       │       └── BottleShelfView.cs # Wooden shelf; bottles fill up and sell off
│       └── Config/
│           └── gamesettings.json  # Copy of game config
├── tests/
│   └── LocalBrew.Core.Tests/      # NUnit tests (39 tests, no engine needed)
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

# Run all 39 tests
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

## The Brew Loop

The PoC loop is wrapped in a cozy brewery scene, drawn entirely in code — no binary art assets:

- **Stage tracker** → a row under the stats bar shows the steps (mash → boil → ferment → bottle → condition → ready): done steps get a green check, the current step glows with a progress ring (it pulses when you need to bottle), and Ready turns gold while bottles can be sold.
- **Start Brew** → the batch cost is deducted (a red "-cost" floats up, the money counter counts down), the batch moves through **mashing** and **boiling** (a few seconds each, progress in the status label), then golden beer rises in the fermenter's sight glass while bubbles wobble up and pop, steam drifts off the lid, and a pressure gauge tracks progress. Starting a brew requires affording the batch cost **plus** the bottling supplies reserve, so a batch can never soft-lock in the fermenter.
- **Fermentation complete** → the tank does a happy bounce and twinkles appear. The flat beer is *ready to bottle* and waits in the fermenter — no bottles yet.
- **Bottle** → the packaging cost (bottles, caps, priming sugar) is deducted, and during the bottling run the sight glass drains as beer flows into bottles. The fermenter stays occupied until the run finishes.
- **Bottling complete** → the fermenter is free for the next batch and the bottles cascade onto the shelf's lower plank, drawn unlabeled and dimmed while they **condition** (bottle carbonation). Conditioning runs in parallel with brewing, so the next batch can ferment while the previous one matures.
- **Conditioning complete** → the bottles gain their labels and move up to the ready planks.
- **Sell Bottle** → the rightmost bottle lifts off the shelf and fades, a golden "+price" floats up, the money counter counts up and the reputation label pulses. Only conditioned bottles can be sold.

Presentation notes:

- All visuals are custom-drawn in C# (`_Draw()`) or built from rounded `StyleBoxFlat` panels — resolution-independent and fully versionable in text files.
- Fonts: **Varela Round** (body) and **Fredoka SemiBold** (titles/buttons), both SIL Open Font License. License texts live in `src/LocalBrew.Game/assets/fonts/`.
- Money formatting follows the system culture (e.g. `1234,56 €`).
- Core logic, config and tests are untouched by presentation work.
- Every completed brew stage (mash, boil, fermentation, bottling, conditioning) fires an event from the core (`TickWithEvents`); the UI shows a floating "done!" text per stage.

### Debug shortcuts

Pass these after `--` when running from a terminal (handy for screenshots and testing):

| Arg | Effect |
|-----|--------|
| `--demo-ferment` | Freezes mid-brew (beer, bubbles, steam visible) |
| `--demo-ready` | Fermentation done — flat beer ready to bottle |
| `--demo-bottling` | Freezes mid-bottling (sight glass draining) |
| `--demo-conditioned` | Runs the full pipeline — conditioned bottles on the shelf |
| `--demo-sell-loop` | Runs the full pipeline, then sells a bottle every 1.2 s until stock runs out |

```bash
"C:\Tools\Godot\Godot_v4.8-stable_mono_win64.exe" --path . -- --demo-ready
```

## Configuration

All game values live in `src/LocalBrew.Core/Config/gamesettings.json` (copied to `src/LocalBrew.Game/Config/` for the Godot project). This file is the single source of truth for balance — the README and tests deliberately do not duplicate its values, so tuning config never requires doc or test edits.

| Field | Description |
|-------|-------------|
| `mashingDurationSeconds` | Mash time per batch (a few seconds; 0 = instant) |
| `boilingDurationSeconds` | Boil time per batch (a few seconds; 0 = instant) |
| `fermentationDurationSeconds` | Fermentation time per batch |
| `bottlingDurationSeconds` | Bottling run time per batch (fermenter stays occupied) |
| `conditioningDurationSeconds` | Bottle conditioning time before bottles can be sold |
| `bottlesPerBatch` | Bottles produced per batch |
| `pricePerBottle` | Sale price per bottle |
| `costPerBatch` | Cost deducted when a brew starts (fixed PoC value; ingredient-based later) |
| `bottlingCostPerBatch` | Packaging cost (bottles, caps, priming sugar) deducted when bottling starts |
| `reputationPerSale` | Reputation gained per bottle sold |
| `startingMoney` / `startingReputation` | Starting stats |

Edit these values and restart — no code changes needed. Starting a brew requires
`costPerBatch + bottlingCostPerBatch` on hand (the bottling cost is reserved, not
deducted up front), which guarantees a started batch can always be bottled.

## First Recipe: Belgian Blond

Your own perfected recipe. Golden, smooth, subtle sweetness, dry finish. Family approved.
