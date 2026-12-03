# Points of interest: placing, revealing, rescuing and losing them.

from app.map_data import in_house
from app.model import RescueModel
from app.params import CLEAN, HIGH
from tests.fixed_game import FIXED_POIS, add_poi, empty_model, fixed_model


def types(model):
    return [e["type"] for e in model.events]


def test_fixed_start():
    model = fixed_model()
    assert [poi["pos"] for poi in model.pois.active] == FIXED_POIS
    assert not any(poi["revealed"] for poi in model.pois.active)
    assert len(model.pois.deck) == 12


def test_random_start():
    for seed in range(50):
        model = RescueModel(rng=seed)
        cells = [poi["pos"] for poi in model.pois.active]
        assert len(set(cells)) == 3
        assert all(in_house(c) for c in cells)
        assert all(model.radiation.level(c) == CLEAN for c in cells)


def test_hidden_poi_does_not_tell_what_it_is():
    model = fixed_model()
    for poi in model.state()["pois"]:
        assert poi["kind"] == "hidden"
        assert "victim" not in poi


def test_placing_removes_the_radiation():
    model = empty_model([(3, 6)])
    add_poi(model, (3, 6))
    assert model.radiation.level((3, 6)) == CLEAN


def test_placing_on_a_liquidator_reveals_it():
    model = empty_model()
    model.get_liquidator(1).pos = (3, 6)
    poi = add_poi(model, (3, 6))
    assert poi["revealed"]


def test_false_alarm_is_removed_when_revealed():
    model = empty_model()
    poi = add_poi(model, (3, 6), victim=False)
    model.pois.reveal(poi)
    assert model.pois.active == []
    assert model.lost == 0


def test_replenish_up_to_three_counting_carried_victims():
    model = empty_model()
    poi = add_poi(model, (3, 6), revealed=True)
    liquidator = model.get_liquidator(1)
    liquidator.pos = (3, 6)
    liquidator.pick_up(poi)
    model.pois.replenish()
    assert len(model.pois.active) == 3


def test_no_more_pois_without_deck():
    model = empty_model()
    model.pois.deck = [True]
    model.pois.replenish()
    assert len(model.pois.active) == 1


def test_two_pois_are_never_on_the_same_cell():
    for seed in range(30):
        model = RescueModel(rng=seed)
        model.pois.deck = [True] * 60
        for _ in range(20):
            model.pois.active.pop(0)
            model.pois.replenish()
            cells = [poi["pos"] for poi in model.pois.active]
            assert len(cells) == len(set(cells))


def test_hidden_victim_lost_by_radiation():
    model = empty_model()
    add_poi(model, (3, 6), victim=True)
    model.radiation.set_level((3, 6), HIGH)
    model.resolve_effects()
    assert model.pois.active == []
    assert model.lost == 1


def test_hidden_false_alarm_lost_by_radiation_is_not_a_victim():
    model = empty_model()
    add_poi(model, (3, 6), victim=False)
    model.radiation.set_level((3, 6), HIGH)
    model.resolve_effects()
    assert model.pois.active == []
    assert model.lost == 0
    assert types(model)[-1] == "poi_lost"


def test_low_radiation_does_not_lose_a_poi():
    model = empty_model()
    add_poi(model, (3, 6))
    model.radiation.set_level((3, 6), 1)
    model.resolve_effects()
    assert len(model.pois.active) == 1


def test_irradiated_carrier_loses_its_victim():
    model = empty_model()
    poi = add_poi(model, (3, 6), revealed=True)
    liquidator = model.get_liquidator(6)
    liquidator.pos = (3, 6)
    liquidator.saved_ap = 3
    liquidator.pick_up(poi)
    model.radiation.set_level((3, 6), HIGH)
    model.resolve_effects()
    assert liquidator.pos == (1, 3)            # the closest decontamination zone
    assert liquidator.carrying is None
    assert liquidator.saved_ap == 0
    assert model.lost == 1
    assert model.pois.active == []


def test_leaving_the_house_rescues_the_victim():
    model = empty_model()
    poi = add_poi(model, (2, 3), revealed=True)
    liquidator = model.get_liquidator(1)
    liquidator.pos = (2, 3)
    liquidator.pick_up(poi)
    liquidator.ap = 2
    liquidator.move((1, 3))
    assert model.rescued == 1
    assert liquidator.carrying is None
    assert model.pois.active == []


def test_a_destroyed_outer_wall_is_a_way_out():
    model = empty_model()
    model.board.border_between((1, 6), (2, 6))["destroyed"] = True
    poi = add_poi(model, (2, 6), revealed=True)
    liquidator = model.get_liquidator(1)
    liquidator.pos = (2, 6)
    liquidator.pick_up(poi)
    liquidator.ap = 2
    assert liquidator.carry_out()
    assert liquidator.pos == (1, 6)
    assert model.rescued == 1
