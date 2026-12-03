# Liquidators: costs of the actions and decision rules.

from app.model import RescueModel
from app.params import CLEAN, HIGH, LOW
from tests.fixed_game import add_poi, empty_model


def make(pos, ap=4, radiation=(), number=1):
    model = empty_model(radiation)
    liquidator = model.get_liquidator(number)
    liquidator.pos = pos
    liquidator.ap = ap
    return model, liquidator


def types(model):
    return [e["type"] for e in model.events]


def test_two_liquidators_in_each_zone():
    model = empty_model()
    cells = [lq.pos for lq in model.liquidators()]
    assert cells == [(1, 3), (1, 3), (8, 1), (8, 1), (10, 7), (10, 7)]
    assert [lq.number for lq in model.liquidators()] == [1, 2, 3, 4, 5, 6]


# ---------- costs ----------
def test_move_costs():
    model, lq = make((3, 5))
    lq.move((3, 6))
    assert lq.ap == 3
    model.radiation.set_level((3, 5), LOW)
    lq.move((3, 5))
    assert lq.ap == 2
    model.radiation.set_level((3, 6), HIGH)
    lq.move((3, 6))
    assert lq.ap == 0
    assert not lq.move((3, 5))
    assert lq.pos == (3, 6)


def test_door_costs_one():
    model, lq = make((4, 3))
    assert lq.open_door((3, 3))
    assert lq.ap == 3
    assert not model.board.is_blocked((4, 3), (3, 3))


def test_extract_costs():
    model, lq = make((3, 5), ap=4, radiation=[(3, 6)])
    lq.extract((3, 6))                         # 2 -> 0
    assert (model.radiation.level((3, 6)), lq.ap) == (CLEAN, 2)
    model, lq = make((3, 5), ap=1, radiation=[(3, 6)])
    lq.extract((3, 6))                         # 2 -> 1
    assert (model.radiation.level((3, 6)), lq.ap) == (LOW, 0)
    model, lq = make((3, 5), ap=4)
    model.radiation.set_level((3, 6), LOW)
    lq.extract((3, 6))                         # 1 -> 0
    assert (model.radiation.level((3, 6)), lq.ap) == (CLEAN, 3)


def test_picking_up_dropping_and_revealing_are_free():
    model, lq = make((3, 5))
    poi = add_poi(model, (3, 6))
    lq.move((3, 6))
    assert poi["revealed"]
    lq.pick_up(poi)
    lq.drop()
    assert lq.ap == 3
    assert poi["carrier"] is None


def test_carrying_costs_two_and_the_victim_moves_too():
    model, lq = make((3, 5))
    poi = add_poi(model, (3, 5), revealed=True)
    lq.pick_up(poi)
    lq.move((3, 6))
    assert lq.ap == 2
    assert poi["pos"] == (3, 6)


def test_saves_up_to_four_ap():
    model, lq = make((1, 2))                   # nothing to do
    lq.step()
    assert lq.saved_ap == 4
    lq.step()
    assert lq.saved_ap == 4
    assert [e["ap"] for e in model.events if e["type"] == "turn"] == [4, 8]


# ---------- rules ----------
def test_r1_extracts_its_own_cell():
    model, lq = make((3, 6), ap=2, radiation=[(3, 6)])
    lq.act()
    assert model.radiation.level((3, 6)) == CLEAN


def test_r1_goes_on_if_the_next_cell_is_safe():
    model, lq = make((3, 6), ap=2, radiation=[(3, 6)])
    lq.goal = (3, 4)
    lq.act()
    assert lq.pos == (3, 5)


def test_r1_leaves_if_the_cell_would_rise_again():
    model, lq = make((3, 6), ap=1, radiation=[(3, 6), (3, 5)])
    lq.act()
    assert lq.pos != (3, 6)
    assert model.radiation.level(lq.pos) != HIGH


def test_r3_carries_the_victim_to_the_way_out():
    model, lq = make((4, 3))
    lq.pick_up(add_poi(model, (4, 3), revealed=True))
    lq.step()
    assert lq.pos == (3, 3)
    lq.step()
    assert model.rescued == 1


def test_r3_opens_doors():
    model, lq = make((4, 3))
    lq.pick_up(add_poi(model, (4, 3), revealed=True))
    lq.act()
    assert types(model)[-1] == "door_opened"


def test_r3_extracts_the_radiation_in_its_way():
    model, lq = make((3, 3), radiation=[(2, 3)])
    lq.pick_up(add_poi(model, (3, 3), revealed=True))
    lq.act()
    assert model.radiation.level((2, 3)) == CLEAN
    assert lq.ap == 2
    lq.act()
    assert lq.pos == (2, 3)


def test_carriers_never_enter_high():
    for seed in range(40):
        model = RescueModel(rng=seed)
        while not model.over:
            levels = dict(model.radiation.levels)
            carrying = {lq.number for lq in model.liquidators() if lq.carrying is not None}
            model.step()
            for e in model.events:
                if e["type"] == "radiation":
                    levels[(e["x"], e["y"])] = e["level"]
                elif e["type"] == "pick_up":
                    carrying.add(e["liquidator"])
                elif e["type"] in ["drop", "victim_rescued", "irradiated"]:
                    carrying.discard(e["liquidator"])
                elif e["type"] == "move" and e["liquidator"] in carrying:
                    assert levels.get((e["x"], e["y"]), CLEAN) != HIGH


def test_r4_saves_with_less_than_two_ap():
    model, lq = make((4, 2), ap=1)
    lq.pick_up(add_poi(model, (4, 2), revealed=True))
    assert not lq.act()
    assert lq.ap == 1


def test_r6_picks_up_its_victim():
    model, lq = make((3, 6))
    poi = add_poi(model, (3, 6), revealed=True)
    lq.act()
    assert lq.carrying is poi


def test_r7_is_free_after_a_false_alarm():
    model, lq = make((3, 5))
    add_poi(model, (3, 6), victim=False)
    lq.act()
    assert lq.pos == (3, 6)
    model.tasks.update()
    assert model.tasks.is_free(lq)


def test_r8_advances_to_its_poi():
    model, lq = make((2, 4))
    add_poi(model, (2, 6))
    lq.act()
    assert lq.pos == (2, 5)


def test_r8_does_not_enter_high_without_ap_to_get_out():
    model, lq = make((2, 4), ap=2, radiation=[(2, 5), (3, 5), (4, 5)])
    add_poi(model, (2, 6))
    lq.act()
    assert lq.pos == (2, 4)


def test_r9_extracts_the_neighbor():
    model, lq = make((3, 5), radiation=[(3, 6)])
    lq.act()
    assert model.radiation.level((3, 6)) == CLEAN


def test_r9_does_not_extract_diagonals_or_through_walls():
    model, lq = make((2, 5), radiation=[(3, 6)])
    lq.act()
    assert types(model)[-1] == "move"
    model, lq = make((4, 6), radiation=[(5, 6)])
    lq.act()
    assert types(model)[-1] != "extract"


def test_r9_does_not_waste_its_last_ap():
    # with 1 AP it would become 1, and the spread would raise it again
    model, lq = make((3, 5), ap=1, radiation=[(3, 6), (3, 7)])
    assert not lq.act()
    assert lq.ap == 1


def test_nobody_ends_its_actions_at_level_two():
    for seed in range(40):
        model = RescueModel(rng=seed)
        while not model.over:
            levels = dict(model.radiation.levels)
            number = model.turn
            pos = model.get_liquidator(number).pos
            model.step()
            for e in model.events:
                if e["type"] == "save_ap":
                    break
                if e["type"] == "radiation":
                    levels[(e["x"], e["y"])] = e["level"]
                elif e["type"] == "move":
                    pos = (e["x"], e["y"])
            assert levels.get(pos, CLEAN) != HIGH
