# Fixed game for the tests: it never changes between runs.
#
# A normal game rolls dice to place everything. This one always starts with the
# same radiation, points of interest, deck and liquidators, so the tests can
# check exact results. Do not edit these values to make a test pass.

from app.map_data import DECONTAMINATION_ZONES
from app.model import RescueModel

# Seed of the dice and of the deck shuffle
FIXED_SEED = 47     # without setup (like POST /sessions), the liquidators win on the new map

# Cells that start at level 2
FIXED_RADIATION = [
    (5, 4), (6, 4), (6, 5), (7, 5), (3, 5), (3, 6), (4, 6), (8, 3), (9, 3), (9, 4),
]

FIXED_POIS = [(2, 6), (6, 2), (8, 6)]

# Deck of points of interest, before shuffling
FIXED_VICTIMS = 10
FIXED_FALSE_ALARMS = 5

# 6 liquidators: two in each decontamination zone
FIXED_LIQUIDATORS = [zone for zone in DECONTAMINATION_ZONES for _ in range(2)]


def fixed_model():
    """A new model of the fixed game"""
    return RescueModel(rng=FIXED_SEED, setup={"radiation": FIXED_RADIATION, "pois": FIXED_POIS})


def empty_model(radiation=()):
    """A model without POIs, to prepare a board by hand"""
    return RescueModel(rng=FIXED_SEED, setup={"radiation": radiation, "pois": []})


def add_poi(model, c, victim=True, revealed=False):
    """Places a POI that is known to be a victim or a false alarm"""
    model.pois.deck.append(victim)
    model.pois.place(c)
    poi = model.pois.at(c)
    if revealed and not poi["revealed"]:
        model.pois.reveal(poi)
    return poi
