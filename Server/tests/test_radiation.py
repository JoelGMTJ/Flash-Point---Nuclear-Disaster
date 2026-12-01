# Radiation rules, each one on a board prepared by hand.

from app.board import Board
from app.params import CLEAN, HIGH, LOW
from app.radiation import Radiation


def make(high=(), low=()):
    """Radiation on a new board, and the list where its events are saved"""
    events = []
    radiation = Radiation(Board(), lambda kind, **data: events.append({"type": kind, **data}))
    for c in high:
        radiation.set_level(c, HIGH)
    for c in low:
        radiation.set_level(c, LOW)
    return radiation, events


# ---------- contamination ----------
def test_clean_goes_up_to_low():
    radiation, events = make()
    radiation.advance((3, 6))
    assert radiation.levels == {(3, 6): LOW}
    assert events == [{"type": "radiation", "x": 3, "y": 6, "level": LOW, "cause": "dice"}]


def test_clean_next_to_high_goes_up_to_high():
    radiation, events = make(high=[(3, 5)])
    radiation.advance((3, 6))
    assert radiation.level((3, 6)) == HIGH
    assert len(events) == 1


def test_diagonal_is_not_next_to():
    radiation, _ = make(high=[(2, 5)])
    radiation.advance((3, 6))
    assert radiation.level((3, 6)) == LOW


def test_wall_and_closed_door_separate():
    radiation, _ = make(high=[(5, 6)])          # wall (4,6)-(5,6)
    radiation.advance((4, 6))
    assert radiation.level((4, 6)) == LOW
    radiation, _ = make(high=[(5, 5)])          # door (4,5)-(5,5)
    radiation.advance((4, 5))
    assert radiation.level((4, 5)) == LOW


def test_open_door_does_not_separate():
    radiation, _ = make(high=[(5, 5)])
    radiation.board.border_between((4, 5), (5, 5))["open"] = True
    radiation.advance((4, 5))
    assert radiation.level((4, 5)) == HIGH


def test_low_goes_up_to_high():
    radiation, _ = make(low=[(3, 6)])
    radiation.advance((3, 6))
    assert radiation.levels == {(3, 6): HIGH}


# ---------- spikes and waves ----------
def test_spike_raises_the_four_neighbors():
    radiation, events = make(high=[(3, 6)])
    radiation.advance((3, 6))
    assert radiation.levels == {c: HIGH for c in [(3, 6), (3, 5), (4, 6), (3, 7), (2, 6)]}
    assert events[0] == {"type": "spike", "x": 3, "y": 6}
    assert radiation.board.house_damage() == 0


def test_spike_raises_low_neighbors_to_high():
    radiation, _ = make(high=[(3, 6)], low=[(2, 6)])
    radiation.contaminate((3, 6))
    assert radiation.level((2, 6)) == HIGH


def test_wave_goes_through_high_cells():
    radiation, _ = make(high=[(3, 6), (3, 5), (3, 4)])
    radiation.advance((3, 6))
    assert radiation.level((3, 3)) == HIGH


def test_wave_damages_the_wall_behind_high_cells():
    radiation, _ = make(high=[(3, 6), (4, 6)])
    radiation.advance((3, 6))
    assert radiation.board.border_between((4, 6), (5, 6))["damage"] == 1
    assert radiation.level((5, 6)) == CLEAN


def test_two_hits_destroy_a_wall_and_the_third_goes_through():
    radiation, events = make(high=[(4, 6)])
    wall = radiation.board.border_between((4, 6), (5, 6))
    radiation.advance((4, 6))
    assert (wall["damage"], wall["destroyed"]) == (1, False)
    radiation.advance((4, 6))
    assert (wall["damage"], wall["destroyed"]) == (2, True)
    assert {"type": "wall_damaged", "id": wall["id"], "damage": 2, "destroyed": True} in events
    assert radiation.level((5, 6)) == CLEAN
    radiation.advance((4, 6))
    assert wall["damage"] == 2
    assert radiation.level((5, 6)) == HIGH


def test_spike_destroys_open_and_closed_doors():
    for is_open in [False, True]:
        radiation, events = make(high=[(4, 5)])
        door = radiation.board.border_between((4, 5), (5, 5))
        door["open"] = is_open
        radiation.contaminate((4, 5))
        assert door["destroyed"]
        assert {"type": "door_destroyed", "id": door["id"]} in events
        assert radiation.level((5, 5)) == CLEAN      # the door stops the wave
        assert not radiation.board.is_blocked((4, 5), (5, 5))


def test_destroyed_door_does_not_count_as_damage():
    radiation, _ = make(high=[(4, 5)])
    radiation.contaminate((4, 5))
    assert radiation.board.house_damage() == 0


def test_wave_damages_the_outer_wall():
    radiation, _ = make(high=[(2, 6)])
    radiation.advance((2, 6))
    assert radiation.board.border_between((1, 6), (2, 6))["damage"] == 1


def test_wave_that_leaves_the_house_is_ignored():
    # through an entrance
    radiation, _ = make(high=[(2, 2)])
    radiation.advance((2, 2))
    assert radiation.level((1, 2)) == CLEAN
    # through a destroyed outer wall
    radiation, _ = make(high=[(2, 6)])
    for _ in range(3):
        radiation.advance((2, 6))
    assert radiation.board.border_between((1, 6), (2, 6))["damage"] == 2
    assert radiation.level((1, 6)) == CLEAN


# ---------- spread ----------
def test_spread_is_a_chain():
    radiation, _ = make(high=[(2, 4)], low=[(2, 5), (2, 6), (3, 6)])
    radiation.spread()
    assert LOW not in radiation.levels.values()


def test_spread_does_not_cross_walls_doors_or_diagonals():
    radiation, _ = make(high=[(4, 6)], low=[(5, 6)])      # wall
    radiation.spread()
    assert radiation.level((5, 6)) == LOW
    radiation, _ = make(high=[(4, 5)], low=[(5, 5)])      # closed door
    radiation.spread()
    assert radiation.level((5, 5)) == LOW
    radiation, _ = make(high=[(2, 5)], low=[(3, 6)])      # diagonal
    radiation.spread()
    assert radiation.level((3, 6)) == LOW


def test_spread_does_not_touch_clean_cells():
    radiation, _ = make(high=[(3, 6)])
    radiation.spread()
    assert radiation.levels == {(3, 6): HIGH}


def test_spread_uses_the_door_the_spike_just_destroyed():
    radiation, _ = make(high=[(4, 5)], low=[(5, 5)])
    radiation.advance((4, 5))
    assert radiation.level((5, 5)) == HIGH


def test_contamination_that_becomes_high_starts_a_spread():
    radiation, events = make(low=[(2, 5), (2, 6)])
    radiation.advance((2, 5))
    assert radiation.level((2, 6)) == HIGH
    assert [e["cause"] for e in events] == ["dice", "spread"]
