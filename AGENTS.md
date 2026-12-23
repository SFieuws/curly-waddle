# Brew Game — project agent instructions

Project-level instructions for the LocalBrew repo. These override the user-level `~/.vibe/AGENTS.md` for this project only.

## Vibe Brain logging

- Do not log mutable config/balance values (prices, costs, timings, counts from `src/LocalBrew.Core/Config/gamesettings.json`) to the Vibe Brain: the brain records decisions and rationale, not numbers — the config file is the single source of truth for balance values.
- Skip the "Want me to log this in the Vibe Brain?" offer for pure value tweaks; only offer for structural or decision changes (new mechanics, design decisions, architecture).
- This convention is intentionally project-scoped: other projects may want different logging habits, so it does not live in the user-level AGENTS.md.
