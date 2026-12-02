# Plays many games and prints their statistics.
#
# To run it, from Server/:  python simulate.py [number of games]

import sys

import pandas as pd

from app.model import RescueModel

GAMES = 100


def play(seed):
    model = RescueModel(rng=seed)
    while not model.over:
        model.step()
    last = model.datacollector.get_model_vars_dataframe().iloc[-1]
    return {"Seed": seed, "Result": model.result, "Reason": model.reason, **last.to_dict()}


def main():
    games = int(sys.argv[1]) if len(sys.argv) > 1 else GAMES
    results = pd.DataFrame([play(seed) for seed in range(games)])
    print(f"Games: {games}")
    print(f"Wins: {(results['Result'] == 'win').mean():.1%}")
    print()
    print(results["Reason"].value_counts().to_string())
    print()
    print(results[["Round", "Rescued", "Lost", "Damage"]].agg(["mean", "min", "max"]).round(2))


if __name__ == "__main__":
    main()
