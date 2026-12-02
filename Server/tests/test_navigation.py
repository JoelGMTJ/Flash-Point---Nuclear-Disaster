# Routes with Dijkstra.

import math

from app.board import Board
from app.map_data import BOARD_H, BOARD_W
from app.navigation import Routes
from app.params import HIGH, LOW
from app.radiation import Radiation
from tests.fixed_game import FIXED_RADIATION


def make(high=(), low=()):
    board = Board()
    radiation = Radiation(board, lambda kind, **data: None)
    for c in high:
        radiation.set_level(c, HIGH)
    for c in low:
        radiation.set_level(c, LOW)
    return board, radiation


def brute_force(board, radiation, start, carrying):
    """Same distances with a much simpler algorithm (Bellman-Ford), to compare"""
    costs = {start: 0}
    routes = Routes(board, radiation, start, carrying)
    changed = True
    while changed:
        changed = False
        for c in list(costs):
            for n in board.neighbors(c):
                step = routes.step_cost(c, n)
                if step is not None and costs[c] + step[0] < costs.get(n, math.inf):
                    costs[n] = costs[c] + step[0]
                    changed = True
    return costs


def test_clean_cells_cost_one():
    board, radiation = make()
    assert Routes(board, radiation, (1, 2)).ap_to((4, 2)) == 3


def test_diagonals_cost_two_steps():
    board, radiation = make()
    assert Routes(board, radiation, (2, 5)).ap_to((3, 6)) == 2


def test_low_radiation_costs_the_same_and_high_costs_two():
    board, radiation = make(low=[(2, 2)])
    assert Routes(board, radiation, (1, 2)).ap_to((2, 2)) == 1
    board, radiation = make(high=[(2, 2)])
    assert Routes(board, radiation, (1, 2)).ap_to((2, 2)) == 2


def test_closed_door_costs_one_more():
    board, radiation = make()
    assert Routes(board, radiation, (4, 3)).ap_to((3, 3)) == 2
    board.border_between((4, 3), (3, 3))["open"] = True
    assert Routes(board, radiation, (4, 3)).ap_to((3, 3)) == 1


def test_walls_cannot_be_crossed():
    board, radiation = make()
    routes = Routes(board, radiation, (2, 2))
    assert routes.path_to((2, 3))[0] != (2, 3)
    board.border_between((2, 2), (2, 3))["destroyed"] = True
    assert Routes(board, radiation, (2, 2)).path_to((2, 3)) == [(2, 3)]


def test_carrying_costs():
    board, radiation = make()
    assert Routes(board, radiation, (4, 2), carrying=True).ap_to((2, 2)) == 4
    board, radiation = make(high=[(3, 2), (3, 3), (4, 3)])
    # moving (2) and extracting the cell first (2)
    assert Routes(board, radiation, (4, 2), carrying=True).ap_to((3, 2)) == 4


def test_same_cost_prefers_less_radiation():
    # level 2 in the middle of the direct route, but another one costs the same
    board, radiation = make(high=[(3, 4)])
    board.border_between((4, 3), (3, 3))["open"] = True
    routes = Routes(board, radiation, (3, 5))
    assert routes.ap_to((3, 3)) == 3            # through (3,4); the others cost 4
    board, radiation = make(high=[(3, 5)])
    routes = Routes(board, radiation, (2, 4))
    assert routes.ap_to((4, 5)) == 3
    assert routes.costs[(4, 5)] == (3, 0)
    # in a straight line: 1 cell at level 2 (3 AP) or around it (4 AP)
    board, radiation = make(high=[(3, 5)])
    assert Routes(board, radiation, (2, 5)).costs[(4, 5)] == (3, 1)
    # two cells at level 2 cost 5 AP; going around costs 5 too, with no radiation
    board, radiation = make(high=[(2, 5), (2, 6)])
    assert Routes(board, radiation, (2, 4)).costs[(2, 7)] == (5, 0)


def test_sidewalk_can_be_walked():
    board, radiation = make()
    assert Routes(board, radiation, (1, 2)).ap_to((8, 1)) == 8


def test_every_cell_can_be_reached():
    board, radiation = make(high=FIXED_RADIATION)
    for carrying in [False, True]:
        assert len(Routes(board, radiation, (5, 6), carrying).costs) == BOARD_W * BOARD_H


def test_same_distances_as_brute_force():
    board, radiation = make(high=FIXED_RADIATION, low=[(2, 2), (7, 6)])
    for start in [(1, 2), (5, 6), (9, 2), (6, 3)]:
        for carrying in [False, True]:
            routes = Routes(board, radiation, start, carrying)
            expected = brute_force(board, radiation, start, carrying)
            assert {c: routes.ap_to(c) for c in routes.costs} == expected


def test_path_cost_matches():
    board, radiation = make(high=FIXED_RADIATION)
    routes = Routes(board, radiation, (1, 2))
    for c in routes.costs:
        total = 0
        previous = (1, 2)
        for n in routes.path_to(c):
            total += routes.step_cost(previous, n)[0]
            previous = n
        assert total == routes.ap_to(c)
