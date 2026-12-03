# Walls, doors and what Unity receives about them.

from collections import deque

from app.board import Board
from app.map_data import (
    DOOR, DOORS, ENTRANCES, INNER_WALLS, OUTER_WALLS, WALL, in_house,
)


def reachable_house_cells(board, start):
    """House cells connected to start without leaving the house"""
    seen = {start}
    queue = deque([start])
    while len(queue) > 0:
        for n in board.open_neighbors(queue.popleft()):
            if in_house(n) and n not in seen:
                seen.add(n)
                queue.append(n)
    return seen


def test_number_of_borders():
    board = Board()
    assert len(INNER_WALLS) == 18
    assert len(OUTER_WALLS) == 25
    assert len(DOORS) == 6
    assert len(board.borders) == 18 + 25 + 6


def test_diagonals_are_not_neighbors():
    assert sorted(Board().neighbors((5, 5))) == [(4, 5), (5, 4), (5, 6), (6, 5)]


def test_neighbors_stay_in_the_board():
    assert sorted(Board().neighbors((1, 1))) == [(1, 2), (2, 1)]
    assert sorted(Board().neighbors((10, 8))) == [(9, 8), (10, 7)]


def test_wall_blocks_until_destroyed():
    board = Board()
    assert board.is_blocked((2, 2), (2, 3))
    board.border_between((2, 2), (2, 3))["destroyed"] = True
    assert not board.is_blocked((2, 2), (2, 3))


def test_door_blocks_until_open():
    board = Board()
    for (a, b) in DOORS:
        assert board.is_blocked(a, b)
        board.border_between(b, a)["open"] = True     # same border from both sides
        assert not board.is_blocked(a, b)


def test_entrances_are_open():
    board = Board()
    for (a, b) in ENTRANCES:
        assert board.border_between(a, b) is None
        assert not board.is_blocked(a, b)


def test_outer_wall_blocks():
    assert Board().is_blocked((1, 2), (2, 2))


def test_destroyed_outer_wall_is_a_way_out():
    board = Board()
    board.border_between((1, 2), (2, 2))["destroyed"] = True
    assert (1, 2) in board.open_neighbors((2, 2))


def test_whole_house_is_connected_with_open_doors():
    board = Board()
    assert len(reachable_house_cells(board, (2, 2))) == 6      # closed doors
    for (a, b) in DOORS:
        board.border_between(a, b)["open"] = True
    assert len(reachable_house_cells(board, (2, 2))) == 48


def test_house_damage():
    board = Board()
    assert board.house_damage() == 0
    board.border_between((2, 2), (2, 3))["damage"] = 2
    board.border_between((1, 2), (2, 2))["damage"] = 1
    assert board.house_damage() == 3


def test_each_border_is_sent_from_its_two_cells():
    sides = {}
    for cell in Board().as_dict()["cells"]:
        assert len(cell["borders"]) > 0
        for border in cell["borders"]:
            side = ((cell["x"], cell["y"]), (border["x"], border["y"]))
            sides.setdefault(border["id"], []).append(side)
    assert len(sides) == 49
    for (first, second) in sides.values():
        assert first == (second[1], second[0])


def test_cell_with_a_wall_and_a_door():
    cells = {(c["x"], c["y"]): c["borders"] for c in Board().as_dict()["cells"]}
    borders = {(b["x"], b["y"]): b["type"] for b in cells[(3, 3)]}
    assert borders == {(3, 2): WALL, (4, 3): DOOR}


def test_cells_with_nothing_are_not_sent():
    cells = [(c["x"], c["y"]) for c in Board().as_dict()["cells"]]
    assert (1, 1) not in cells
    assert (3, 5) not in cells


def test_only_changed_borders():
    board = Board()
    assert board.changed_borders() == []
    board.border_between((3, 3), (4, 3))["open"] = True
    board.border_between((2, 2), (2, 3))["damage"] = 1
    assert sorted(b["id"] for b in board.changed_borders()) == ["D1", "W1"]


def test_boards_do_not_share_state():
    Board().border_between((2, 2), (2, 3))["damage"] = 1
    assert Board().house_damage() == 0
