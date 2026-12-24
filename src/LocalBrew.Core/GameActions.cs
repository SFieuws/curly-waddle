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
    /// The player must also afford the bottling supplies (reserved, not deducted),
    /// so a started batch can never soft-lock in the fermenter (cozy guard).
    /// The batch starts in the Mash stage and advances through Boil and
    /// Fermenting automatically as Tick is called.
    /// Fails if the fermenter is occupied: brewing, ready to bottle or bottling.
    /// </summary>
    public static GameState StartBrew(GameState state, RecipeConfig recipe)
    {

        if (state.CurrentBrew is not null)
            throw new InvalidOperationException("The fermenter is occupied.");

        decimal required = recipe.CostPerBatch + recipe.BottlingCostPerBatch;
        if (state.Money < required)
            throw new InvalidOperationException(
                $"Not enough money to brew {recipe.Name}: {required:C} needed (batch + bottling supplies), {state.Money:C} available.");

        var newBrew = new BrewState
        {
            RecipeId = recipe.Id,
            RecipeName = recipe.Name,
            Phase = BrewPhase.Mash,
            DurationSeconds = recipe.MashingDurationSeconds,
            ProgressSeconds = 0f,
            BottlesProduced = 0
        };

        return state with { CurrentBrew = newBrew, Money = state.Money - recipe.CostPerBatch };
    }

    /// <summary>
    /// Start the bottling run for a fermented batch, straight from the fermenter.
    /// Deducts the packaging cost (bottles, caps, priming sugar).
    /// The fermenter stays occupied until the run finishes.
    /// Fails if no batch is ready to bottle or supplies are unaffordable.
    /// </summary>
    public static GameState StartBottling(GameState state, RecipeConfig recipe)
    {
        if (state.CurrentBrew is not { Phase: BrewPhase.ReadyToBottle } brew)
            throw new InvalidOperationException("No fermented batch is ready to bottle.");

        if (state.Money < recipe.BottlingCostPerBatch)
            throw new InvalidOperationException(
                $"Not enough money for bottling supplies: {recipe.BottlingCostPerBatch:C} needed, {state.Money:C} available.");

        var bottling = brew with
        {
            Phase = BrewPhase.Bottling,
            ProgressSeconds = 0f,
            DurationSeconds = recipe.BottlingDurationSeconds
        };

        return state with
        {
            CurrentBrew = bottling,
            Money = state.Money - recipe.BottlingCostPerBatch
        };
    }

    /// <summary>
    /// Advance all timers by deltaSeconds. Called by Godot Timer.
    /// Convenience wrapper around TickWithEvents that discards the events.
    /// </summary>
    public static GameState Tick(GameState state, float deltaSeconds, RecipeConfig recipe, float dayDurationSeconds = 0f) =>
        TickWithEvents(state, deltaSeconds, recipe, dayDurationSeconds).State;

    /// <summary>
    /// Advance all timers by deltaSeconds and report every completed stage as an event.
    /// Brewing advances automatically through Mash -&gt; Boil -&gt; Fermenting -&gt; ReadyToBottle;
    /// leftover time carries over between stages, so a single tick can complete
    /// several stages (a stage with duration 0 completes instantly).
    /// Fermentation completes into ReadyToBottle (flat beer waits for the player).
    /// A finished bottling run frees the fermenter and puts the bottles into
    /// conditioning. Finished conditioning moves bottles into sellable stock.
    /// Conditioning runs in parallel with the fermenter, so the next batch can
    /// brew while the previous one conditions.
    /// When dayDurationSeconds is positive, the day clock advances too: at each
    /// rollover the day counter increases, the pub's walk-in demand refreshes
    /// (CartonsSoldToday resets) and a NewDayEvent fires. Leftover time carries
    /// into the new day, so one big tick can pass several days. Unsold bottles
    /// carry over. A non-positive dayDurationSeconds disables the day cycle.
    /// </summary>
    public static TickResult TickWithEvents(GameState state, float deltaSeconds, RecipeConfig recipe, float dayDurationSeconds = 0f)
    {
        var next = state;
        var events = new List<GameEvent>();

        // 1. Advance the batches that were already conditioning when this tick
        //    started. A batch that finishes bottling during this tick is added
        //    below and deliberately not advanced yet.
        if (state.ConditioningBatches.Count > 0)
        {
            var stillConditioning = new List<ConditioningBatch>();
            int newlyReady = 0;
            foreach (var batch in state.ConditioningBatches)
            {
                float remaining = batch.RemainingSeconds - deltaSeconds;
                if (remaining <= 0f)
                {
                    newlyReady += batch.Bottles;
                    events.Add(new ConditioningCompletedEvent
                    {
                        RecipeId = batch.RecipeId,
                        RecipeName = batch.RecipeName,
                        Bottles = batch.Bottles
                    });
                }
                else
                {
                    stillConditioning.Add(batch with { RemainingSeconds = remaining });
                }
            }

            next = next with
            {
                ConditioningBatches = stillConditioning.ToArray(),
                BottlesInStock = next.BottlesInStock + newlyReady
            };
        }

        // 2. Advance the brewing phase machine.
        if (next.CurrentBrew is { } brew)
        {
            float remaining = deltaSeconds;

            // Timed stages advance automatically: Mash -> Boil -> Fermenting.
            // Leftover time carries into the next stage; ReadyToBottle waits for
            // the player, so any leftover time is discarded there.
            while (brew.Phase is BrewPhase.Mash or BrewPhase.Boil or BrewPhase.Fermenting)
            {
                float progress = brew.ProgressSeconds + remaining;
                if (progress < brew.DurationSeconds)
                {
                    brew = brew with { ProgressSeconds = progress };
                    break;
                }

                // Stage completed: fire the event and move to the next stage.
                events.Add(new BrewStageCompletedEvent
                {
                    RecipeId = brew.RecipeId,
                    RecipeName = brew.RecipeName,
                    Stage = brew.Phase
                });
                float overflow = progress - brew.DurationSeconds;

                brew = brew.Phase switch
                {
                    BrewPhase.Mash => brew with
                    {
                        Phase = BrewPhase.Boil,
                        ProgressSeconds = 0f,
                        DurationSeconds = recipe.BoilingDurationSeconds
                    },
                    BrewPhase.Boil => brew with
                    {
                        Phase = BrewPhase.Fermenting,
                        ProgressSeconds = 0f,
                        DurationSeconds = recipe.FermentationDurationSeconds
                    },
                    _ => brew with
                    {
                        Phase = BrewPhase.ReadyToBottle,
                        ProgressSeconds = brew.DurationSeconds,
                        BottlesProduced = recipe.BottlesPerBatch
                    }
                };

                if (brew.Phase == BrewPhase.ReadyToBottle)
                {
                    next = next with { TotalBrewsCompleted = next.TotalBrewsCompleted + 1 };
                    break;
                }

                remaining = overflow;
            }

            if (brew.Phase == BrewPhase.Bottling)
            {
                // Bottling is started manually and runs to completion;
                // leftover time is discarded, same as before.
                float progress = Math.Min(brew.ProgressSeconds + remaining, brew.DurationSeconds);
                var updated = brew with { ProgressSeconds = progress };
                if (updated.IsComplete)
                {
                    // Bottling done: fermenter is free, bottles start conditioning.
                    events.Add(new BrewStageCompletedEvent
                    {
                        RecipeId = brew.RecipeId,
                        RecipeName = brew.RecipeName,
                        Stage = BrewPhase.Bottling
                    });
                    var conditioning = new ConditioningBatch
                    {
                        RecipeId = brew.RecipeId,
                        RecipeName = brew.RecipeName,
                        Bottles = brew.BottlesProduced,
                        RemainingSeconds = recipe.ConditioningDurationSeconds,
                        DurationSeconds = recipe.ConditioningDurationSeconds
                    };
                    next = next with
                    {
                        CurrentBrew = null,
                        ConditioningBatches = next.ConditioningBatches.Concat(new[] { conditioning }).ToArray()
                    };
                }
                else
                {
                    next = next with { CurrentBrew = updated };
                }
            }
            else
            {
                next = next with { CurrentBrew = brew };
            }
        }

        // 3. Advance the day clock. At each rollover the pub's walk-in demand
        //    refreshes; leftover time carries into the new day, so one big tick
        //    can pass several days. Unsold bottles carry over untouched.
        if (dayDurationSeconds > 0f)
        {
            float dayProgress = next.DayProgressSeconds + deltaSeconds;
            while (dayProgress >= dayDurationSeconds)
            {
                dayProgress -= dayDurationSeconds;
                next = next with { Day = next.Day + 1, CartonsSoldToday = 0 };
                events.Add(new NewDayEvent { Day = next.Day });
            }
            next = next with { DayProgressSeconds = dayProgress };
        }

        return new TickResult { State = next, Events = events };
    }

    /// <summary>
    /// Sell one carton of conditioned bottles at the pub. Money and reputation
    /// are per bottle, bundled into the carton; the sale counts toward the
    /// pub's daily walk-in demand cap.
    /// Fails if fewer than a full carton is in stock (conditioning bottles
    /// don't count) or if today's walk-in demand is already used up.
    /// </summary>
    public static GameState SellCarton(GameState state, RecipeConfig recipe, GameConfig config)
    {
        if (state.BottlesInStock < config.BottlesPerCarton)
            throw new InvalidOperationException(
                $"Not enough conditioned bottles for a carton: {config.BottlesPerCarton} needed, {state.BottlesInStock} in stock.");

        if (state.CartonsSoldToday >= config.MaxCartonSalesPerDay)
            throw new InvalidOperationException("The pub has no more walk-in demand today.");

        return state with
        {
            Money = state.Money + recipe.PricePerBottle * config.BottlesPerCarton,
            Reputation = state.Reputation + recipe.ReputationPerSale * config.BottlesPerCarton,
            BottlesInStock = state.BottlesInStock - config.BottlesPerCarton,
            TotalBottlesSold = state.TotalBottlesSold + config.BottlesPerCarton,
            CartonsSoldToday = state.CartonsSoldToday + 1
        };
    }
}
