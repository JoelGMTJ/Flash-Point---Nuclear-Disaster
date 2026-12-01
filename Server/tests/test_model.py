# The model: start, steps and end of the game.

import json

from app.map_data import in_house
from app.model import RescueModel
from app.params import HIGH, HOUSE_MAX_DAMAGE, LOW
from tests.fixed_game import FIXED_RADIATION, fixed_model


def test_fixed_start():
    model = fixed_model()
    assert model.radiation.levels == {c: HIGH for c in FIXED_RADIATION}
    assert model.events == []


def test_random_start():
    for seed in range(50):
        model = RescueModel(rng=seed)
        assert len(model.radiation.levels) == 10
        assert all(level == HIGH for level in model.radiation.levels.values())
        assert all(in_house(c) for c in model.radiation.levels)


def test_dice_reach_the_whole_house():
    model = fixed_model()
    cells = {model.roll_cell() for _ in range(5000)}
    assert len(cells) == 48
    assert all(in_house(c) for c in cells)


def test_each_step_starts_with_one_roll():
    model = fixed_model()
    for _ in range(10):
        model.step()
        assert [e["type"] for e in model.events].count("roll") == 1
        assert model.events[0]["type"] == "roll"


def test_radiation_is_never_left_without_spreading():
    for seed in range(30):
        model = RescueModel(rng=seed)
        while not model.over:
            model.step()
            for c, level in model.radiation.levels.items():
                assert in_house(c)
                if level == LOW:
                    assert not model.radiation.has_high_neighbor(c)


def test_events_explain_every_change():
    """Unity must reach the same state by playing the events in order"""
    for seed in range(30):
        model = RescueModel(rng=seed)
        levels = dict(model.radiation.levels)
        damage = {}
        destroyed = set()
        while not model.over:
            model.step()
            for e in model.events:
                if e["type"] == "radiation":
                    levels[(e["x"], e["y"])] = e["level"]
                elif e["type"] == "wall_damaged":
                    damage[e["id"]] = e["damage"]
                    if e["destroyed"]:
                        destroyed.add(e["id"])
                elif e["type"] == "door_destroyed":
                    destroyed.add(e["id"])
            state = model.state()
            assert levels == {(c["x"], c["y"]): c["level"] for c in state["radiation"]}
            assert sum(damage.values()) == state["houseDamage"]
            assert destroyed == {b["id"] for b in state["borders"] if b["destroyed"]}


def test_collapse():
    model = fixed_model()
    while not model.over:
        model.step()
    assert model.result == "lose"
    assert model.board.house_damage() >= HOUSE_MAX_DAMAGE
    assert model.events[-1]["type"] == "collapse"


def test_nothing_happens_after_the_end():
    model = fixed_model()
    while not model.over:
        model.step()
    before = model.state()
    model.step()
    after = model.state()
    assert after["events"] == []
    assert after["radiation"] == before["radiation"]
    assert after["borders"] == before["borders"]


def test_state_can_be_sent_as_json():
    model = fixed_model()
    for _ in range(50):
        model.step()
        json.dumps(model.state())
