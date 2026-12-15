# LevelLab

Offline tools for building and grading Beambloom levels.

| File | What it does |
|------|--------------|
| `beams.py` | Board model, beam tracing (mirrors, stones, portals), exhaustive solver, level asset read/write |
| `rockets.py` | Rockets and frozen flowers on top of `beams.py`; asset read/write with `iced` |
| `bots.py` | Simulated players (casual / average / expert) that play a level tap by tap without seeing the solution |
| `report.py` | Runs every bot on every level in the project and writes `difficulty.csv` |

```
python report.py 100      # 100 games per bot per level, about 40 s for 50 levels
```

## Difficulty index

Each bot gets up to 150 taps per game. A game it gives up on counts as 150 taps.
The index is the mean effort as a share of 150, weighted like a player population:
casual 30 %, average 50 %, expert 20 %.

- 0 means everyone solves it at once.
- 100 means almost nobody solves it.

The bots are a first model. Their numbers become reliable once they are calibrated
against real play data.
