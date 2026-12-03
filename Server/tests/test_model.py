# The model: start, turns and end of the game.

import json

from mesa.batchrunner import batch_run

from app.map_data import in_house
from app.model import RescueModel
from app.params import (
    AP_PER_TURN, HIGH, HOUSE_MAX_DAMAGE, LIQUIDATORS, LOW, MAX_SAVED_AP, POIS_ON_BOARD,
    VICTIMS_TO_LOSE, VICTIMS_TO_WIN,
)
from tests.fixed_game import FIXED_RADIATION, add_poi, empty_model, fixed_model


def finished_games(number):
    for seed in range(number):
        model = RescueModel(rng=seed)
        while not model.over:
            model.step()
            assert model.steps < 1000          # every game has to end
        yield model


# ---------- start ----------
def test_fixed_start():
    model = fixed_model()
    assert model.radiation.levels == {c: HIGH for c in FIXED_RADIATION}
    assert model.events == []
    assert (model.round, model.turn) == (1, 1)


def test_random_start():
    for seed in range(50):
        model = RescueModel(rng=seed)
        # a POI may have removed some radiation
        assert 7 <= len(model.radiation.levels) <= 10
        assert all(level == HIGH for level in model.radiation.levels.values())
        assert all(in_house(c) for c in model.radiation.levels)


def test_dice_reach_the_whole_house():
    model = fixed_model()
    cells = {model.roll_cell() for _ in range(5000)}
    assert len(cells) == 48
    assert all(in_house(c) for c in cells)


# ---------- turns ----------
def test_fixed_order_and_rounds():
    model = empty_model()
    played = []
    for _ in range(14):
        model.step()
        turn = model.events[0]
        assert turn["type"] == "turn"
        played.append((turn["round"], turn["liquidator"]))
    assert played == [(r, n) for r in [1, 2, 3] for n in range(1, 7)][:14]


def test_one_roll_after_the_actions():
    model = fixed_model()
    for _ in range(10):
        model.step()
        kinds = [e["type"] for e in model.events]
        assert kinds.count("roll") == 1
        assert kinds.index("save_ap") == kinds.index("roll") - 1


def test_low_radiation_does_not_rise_at_the_end_of_the_round():
    model = empty_model()
    for lq in model.liquidators():
        lq.step = lambda: None                  # nobody extracts it
    model.radiation.advance = lambda c: None    # and the dice do not touch it
    model.pois.deck = []
    model.radiation.set_level((2, 7), LOW)
    for _ in range(12):
        model.step()
    assert model.round == 3
    assert model.radiation.level((2, 7)) == LOW


def test_three_pois_after_each_turn():
    for seed in range(30):
        model = RescueModel(rng=seed)
        while not model.over:
            model.step()
            if len(model.pois.deck) > 0 and not model.over:
                assert len(model.pois.active) == 3


def test_radiation_is_never_left_without_spreading():
    for seed in range(30):
        model = RescueModel(rng=seed)
        while not model.over:
            model.advance_radiation()
            model.check_end()
            for c, level in model.radiation.levels.items():
                assert in_house(c)
                if level == LOW:
                    assert not model.radiation.has_high_neighbor(c)


def test_nobody_is_left_on_high_radiation():
    for seed in range(30):
        model = RescueModel(rng=seed)
        while not model.over:
            model.step()
            if model.reason == "rescued":
                continue                        # it ended before the radiation advanced
            for lq in model.liquidators():
                assert model.radiation.level(lq.pos) != HIGH
            for poi in model.pois.active:
                assert model.radiation.level(poi["pos"]) != HIGH


def test_no_victim_disappears():
    for seed in range(30):
        model = RescueModel(rng=seed)
        while not model.over:
            model.step()
            on_board = sum(poi["victim"] for poi in model.pois.active)
            assert model.rescued + model.lost + on_board + sum(model.pois.deck) == 10


# ---------- events ----------
def test_events_explain_every_change():
    """Unity must reach the same state by playing the events in order"""
    for seed in range(30):
        model = RescueModel(rng=seed)
        state = model.state()
        levels = {(c["x"], c["y"]): c["level"] for c in state["radiation"]}
        cells = {lq["id"]: (lq["x"], lq["y"]) for lq in state["liquidators"]}
        carrying = {lq["id"]: None for lq in state["liquidators"]}
        pois = {p["id"]: (p["x"], p["y"], p["kind"]) for p in state["pois"]}
        damage, opened, destroyed = {}, set(), set()
        rescued = lost = 0
        while not model.over:
            model.step()
            for e in model.events:
                kind = e["type"]
                if kind == "radiation":
                    levels[(e["x"], e["y"])] = e["level"]
                elif kind == "wall_damaged":
                    damage[e["id"]] = e["damage"]
                    if e["destroyed"]:
                        destroyed.add(e["id"])
                elif kind == "door_destroyed":
                    destroyed.add(e["id"])
                elif kind == "door_opened":
                    opened.add(e["id"])
                elif kind == "move":
                    lq = e["liquidator"]
                    cells[lq] = (e["x"], e["y"])
                    if carrying[lq] is not None:
                        pois[carrying[lq]] = (e["x"], e["y"], "victim")
                elif kind == "irradiated":
                    cells[e["liquidator"]] = (e["x"], e["y"])
                    carrying[e["liquidator"]] = None
                elif kind == "pick_up":
                    carrying[e["liquidator"]] = e["poi"]
                elif kind == "drop":
                    carrying[e["liquidator"]] = None
                elif kind == "poi_placed":
                    pois[e["poi"]] = (e["x"], e["y"], "hidden")
                elif kind == "poi_revealed":
                    pois[e["poi"]] = (e["x"], e["y"], "victim")
                elif kind == "poi_removed":
                    del pois[e["poi"]]
                elif kind == "poi_lost":
                    del pois[e["poi"]]
                    lost += e["victim"]
                elif kind == "victim_rescued":
                    del pois[e["poi"]]
                    carrying[e["liquidator"]] = None
                    rescued += 1
            state = model.state()
            assert {c: v for c, v in levels.items() if v > 0} == {
                (c["x"], c["y"]): c["level"] for c in state["radiation"]}
            assert cells == {lq["id"]: (lq["x"], lq["y"]) for lq in state["liquidators"]}
            assert carrying == {lq["id"]: lq["carrying"] for lq in state["liquidators"]}
            assert pois == {p["id"]: (p["x"], p["y"], p["kind"]) for p in state["pois"]}
            assert sum(damage.values()) == state["houseDamage"]
            assert opened == {b["id"] for b in state["borders"] if b["open"]}
            assert destroyed == {b["id"] for b in state["borders"] if b["destroyed"]}
            assert (rescued, lost) == (state["rescued"], state["lost"])


def test_state_can_be_sent_as_json():
    model = fixed_model()
    while not model.over:
        model.step()
        json.dumps(model.state())


# ---------- end ----------
def test_every_game_ends_with_a_valid_reason():
    for model in finished_games(60):
        assert model.events[-1]["type"] == "end"
        if model.reason == "rescued":
            assert model.result == "win"
            assert model.rescued == VICTIMS_TO_WIN
        elif model.reason == "victims_lost":
            assert model.result == "lose"
            assert model.lost >= VICTIMS_TO_LOSE
        else:
            assert (model.result, model.reason) == ("lose", "collapse")
            assert model.board.house_damage() >= HOUSE_MAX_DAMAGE


def test_the_seventh_rescue_wins():
    model = empty_model()
    model.rescued = 6
    liquidator = model.get_liquidator(1)
    liquidator.pos = (2, 3)
    liquidator.pick_up(add_poi(model, (2, 3), revealed=True))
    model.step()
    assert (model.over, model.result, model.reason) == (True, "win", "rescued")
    assert "roll" not in [e["type"] for e in model.events]


def test_the_fourth_lost_victim_loses():
    model = empty_model()
    model.lost = 3
    add_poi(model, (3, 6))
    model.radiation.set_level((3, 6), HIGH)
    model.resolve_effects()
    model.check_end()
    assert (model.result, model.reason) == ("lose", "victims_lost")


def test_collapse():
    model = empty_model()
    walls = [b for b in model.board.borders.values() if b["type"] == 1]
    for border in walls[:12]:
        border["damage"] = 2
    model.check_end()
    assert (model.result, model.reason) == ("lose", "collapse")


def test_nothing_happens_after_the_end():
    model = fixed_model()
    while not model.over:
        model.step()
    before = model.state()
    model.step()
    after = model.state()
    assert after["events"] == []
    for key in before:
        if key not in ["tick", "events"]:
            assert after[key] == before[key]


def test_data_collector():
    model = fixed_model()
    for _ in range(5):
        model.step()
    data = model.datacollector.get_model_vars_dataframe()
    assert len(data) == 6                       # the start and 5 turns
    assert list(data.columns) == ["Round", "Rescued", "Lost", "Damage", "Radiation", "Result",
                                  "Reason"]


# ---------- parameters ----------
def test_default_parameters_are_the_ones_of_the_game():
    model = RescueModel(rng=0)
    assert len(model.liquidators()) == LIQUIDATORS
    assert (model.ap_per_turn, model.max_saved_ap) == (AP_PER_TURN, MAX_SAVED_AP)
    assert (model.pois_on_board, model.board.max_damage) == (POIS_ON_BOARD, HOUSE_MAX_DAMAGE)
    assert model.board.as_dict()["houseMaxDamage"] == HOUSE_MAX_DAMAGE


def test_liquidators_are_shared_out_among_the_zones():
    for number, zones in [(1, [(1, 3)]), (3, [(1, 3), (8, 1), (10, 7)]),
                          (4, [(1, 3), (1, 3), (8, 1), (10, 7)]),
                          (6, [(1, 3), (1, 3), (8, 1), (8, 1), (10, 7), (10, 7)])]:
        model = RescueModel(rng=0, n_liquidators=number)
        assert [lq.pos for lq in model.liquidators()] == zones


def test_a_round_has_one_turn_for_each_liquidator():
    model = RescueModel(rng=0, n_liquidators=4)
    for _ in range(4):
        model.step()
    assert (model.round, model.turn) == (2, 1)


def test_rule_parameters():
    model = RescueModel(rng=0, ap_per_turn=6, start_radiation=4, pois_on_board=5,
                        house_max_damage=40)
    assert len(model.radiation.levels) <= 4
    assert len(model.pois.active) == 5
    assert model.board.as_dict()["houseMaxDamage"] == 40
    model.step()
    assert model.events[0]["ap"] == 6


def test_saved_ap_limit():
    model = RescueModel(rng=0, max_saved_ap=1)
    liquidator = model.get_liquidator(1)
    liquidator.act = lambda: False              # it does nothing and tries to save its 4 AP
    liquidator.step()
    assert liquidator.saved_ap == 1


def test_every_game_ends_with_other_parameters():
    for seed, number in enumerate([1, 2, 9, 12]):
        model = RescueModel(rng=seed, n_liquidators=number, ap_per_turn=3, start_radiation=6,
                            house_max_damage=40)
        while not model.over:
            model.step()
            assert model.steps < 2000
        assert not model.running


def test_batch_run():
    results = batch_run(RescueModel, parameters={"n_liquidators": [3, 6]}, rng=[1, 2],
                        max_steps=1000, display_progress=False)
    assert len(results) == 4
    assert all(r["Result"] in ["win", "lose"] for r in results)
