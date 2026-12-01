# The fixed game has to be valid and repeat exactly.

from app.map_data import in_house
from tests.fixed_game import (
    FIXED_FALSE_ALARMS, FIXED_LIQUIDATORS, FIXED_POIS, FIXED_RADIATION, FIXED_VICTIMS, fixed_model,
)


def test_radiation():
    assert len(FIXED_RADIATION) == 10
    assert len(set(FIXED_RADIATION)) == 10
    assert all(in_house(c) for c in FIXED_RADIATION)


def test_pois_are_on_clean_cells():
    assert len(set(FIXED_POIS)) == 3
    assert all(in_house(c) for c in FIXED_POIS)
    assert not set(FIXED_POIS) & set(FIXED_RADIATION)


def test_deck():
    assert FIXED_VICTIMS + FIXED_FALSE_ALARMS == 15


def test_two_liquidators_in_each_zone():
    assert FIXED_LIQUIDATORS == [(1, 2), (1, 2), (8, 1), (8, 1), (10, 7), (10, 7)]


def test_the_game_repeats_exactly():
    a = fixed_model()
    b = fixed_model()
    for _ in range(20):
        assert a.state() == b.state()
        # the dice are also the same, not only the visible state
        assert a.random.random() == b.random.random()
        a.step()
        b.step()
