# Task board: assignment, ties, relays and radiation priority.

from app.model import RescueModel
from app.params import HIGH, LOW
from tests.fixed_game import add_poi, empty_model


def place(model, cells):
    """Moves the liquidators by number; the others stay in their zones"""
    for number, c in cells.items():
        model.get_liquidator(number).pos = c


def owner(model, poi):
    model.tasks.update()
    return model.tasks.owners.get(poi["id"])


# ---------- assignment ----------
def test_the_closest_by_route_goes():
    model = empty_model()
    # 2 is next to the POI in a straight line, but there is a wall in between
    place(model, {1: (3, 6), 2: (5, 6)})
    poi = add_poi(model, (4, 6))
    assert owner(model, poi) == 1


def test_one_owner_for_each_poi_and_one_poi_for_each_owner():
    for seed in range(30):
        model = RescueModel(rng=seed)
        while not model.over:
            model.step()
            owners = list(model.tasks.owners.values())
            assert len(owners) == len(set(owners))
            for number in owners:
                assert model.get_liquidator(number).carrying is None


def test_a_carrier_is_not_assigned():
    model = empty_model()
    place(model, {1: (3, 2)})
    model.get_liquidator(1).pick_up(add_poi(model, (3, 2), revealed=True))
    model.radiation.set_level((3, 2), LOW)      # no relay from here
    poi = add_poi(model, (4, 2))
    assert owner(model, poi) == 2


def test_irradiated_liquidator_releases_its_poi():
    model = empty_model()
    place(model, {1: (3, 6)})
    poi = add_poi(model, (4, 6))
    assert owner(model, poi) == 1
    model.radiation.set_level((3, 6), HIGH)
    model.resolve_effects()
    assert poi["id"] not in model.tasks.owners


# ---------- ties ----------
def test_tie_1_the_one_with_another_close_poi_goes_to_that_one():
    model = empty_model()
    place(model, {1: (2, 5), 2: (4, 5), 3: (10, 8), 4: (10, 8)})
    middle = add_poi(model, (3, 5))             # 1 AP from both
    other = add_poi(model, (2, 7))              # 1 is the closest (2 AP)
    model.tasks.update()
    assert model.tasks.owners[middle["id"]] == 2
    assert model.tasks.owners[other["id"]] == 1


def test_tie_2_the_one_next_to_radiation_stays():
    model = empty_model([(2, 4)])
    place(model, {1: (2, 5), 2: (4, 5)})
    poi = add_poi(model, (3, 5))
    assert owner(model, poi) == 2


def test_tie_3_the_lowest_number():
    model = empty_model()
    place(model, {1: (4, 5), 2: (2, 5)})
    poi = add_poi(model, (3, 5))
    assert owner(model, poi) == 1


# ---------- relay ----------
def relay_scene():
    """1 carries a victim next to a new POI; 2 is free and close"""
    model = empty_model()
    place(model, {1: (4, 2), 2: (2, 2)})
    victim = add_poi(model, (4, 2), revealed=True)
    carrier = model.get_liquidator(1)
    carrier.pick_up(victim)
    poi = add_poi(model, (5, 2))
    return model, carrier, victim, poi


def test_relay():
    model, carrier, victim, poi = relay_scene()
    carrier.ap = 4
    carrier.act()
    assert carrier.carrying is None
    assert model.tasks.owners == {victim["id"]: 2, poi["id"]: 1}
    assert model.get_liquidator(2).task() == "relay"
    assert carrier.task() == "poi"
    assert [e["type"] for e in model.events[-2:]] == ["drop", "relay"]
    # the helper picks it up in its turn
    model.get_liquidator(2).step()
    assert model.get_liquidator(2).carrying is victim
    assert model.tasks.relays == set()


def test_no_relay_on_a_cell_with_radiation():
    model, carrier, victim, poi = relay_scene()
    model.radiation.set_level((4, 2), LOW)
    carrier.ap = 4
    carrier.act()
    assert carrier.carrying is victim
    assert model.tasks.owners[poi["id"]] == 2


def test_no_relay_if_the_helper_is_too_far():
    model, carrier, victim, poi = relay_scene()
    for number in [2, 3, 4, 5, 6]:
        place(model, {number: (10, 8)})
    carrier.ap = 4
    carrier.act()
    assert carrier.carrying is victim


def test_saved_ap_let_the_helper_come_from_farther():
    model, carrier, _, _ = relay_scene()
    for number in [2, 3, 4, 5, 6]:
        place(model, {number: (10, 8)})
    place(model, {2: (1, 3)})                   # 5 AP away (through D1)
    assert model.tasks.helper_for(carrier) is None
    model.get_liquidator(2).saved_ap = 1
    assert model.tasks.helper_for(carrier) is model.get_liquidator(2)


def test_no_relay_if_a_free_liquidator_is_as_close():
    model, carrier, victim, poi = relay_scene()
    place(model, {2: (5, 3)})
    carrier.ap = 4
    carrier.act()
    assert carrier.carrying is victim
    assert model.tasks.owners[poi["id"]] == 2


def test_relayed_victims_always_have_someone():
    relays = 0
    for seed in range(40):
        model = RescueModel(rng=seed)
        while not model.over:
            model.step()
            for e in model.events:
                if e["type"] == "relay":
                    relays += 1
                    assert e["helper"] != e["liquidator"]
    assert relays > 0


# ---------- radiation priority ----------
def test_score_by_level_and_distance():
    model = empty_model([(3, 5)])
    model.radiation.set_level((3, 6), LOW)
    tasks = model.tasks
    assert tasks.radiation_score((3, 5), 0) == 3
    assert tasks.radiation_score((3, 6), 0) == 1
    assert tasks.radiation_score((3, 5), 2) == 1


def test_score_next_to_a_poi():
    model = empty_model([(3, 5)])
    add_poi(model, (3, 6))
    assert model.tasks.radiation_score((3, 5), 0) == 5


def test_score_of_walls_and_doors():
    model = empty_model([(4, 5), (4, 6)])
    assert model.tasks.radiation_score((4, 5), 0) == 4      # a door
    assert model.tasks.radiation_score((4, 6), 0) == 4      # a wall
    model.board.border_between((4, 6), (5, 6))["destroyed"] = True
    assert model.tasks.radiation_score((4, 6), 0) == 3


def test_nothing_to_extract():
    model = empty_model()
    assert model.tasks.best_radiation(model.get_liquidator(1)) is None
