# Board of one game: the state of its walls and doors.
#
# A border is the wall or door between two neighboring cells:
#   - id: "W1", "W2"... for walls and "D1", "D2"... for doors.
#   - type: WALL (1) or DOOR (2).
#   - damage: damage markers (walls only).
#   - open: True if it is an open door.
#   - destroyed: True if it no longer blocks the way.
# If there is nothing between two cells, they have no border.

from app.map_data import (
    BOARD_H, BOARD_W, DECONTAMINATION_ZONES, DIRECTIONS, DOOR, DOORS, ENTRANCES, HOUSE_MAX_X,
    HOUSE_MAX_Y, HOUSE_MIN_X, HOUSE_MIN_Y, INNER_WALLS, OUTER_WALLS, WALL, border_key, in_board,
)
from app.params import HOUSE_MAX_DAMAGE, WALL_MAX_DAMAGE


def cell_as_dict(c):
    return {"x": c[0], "y": c[1]}


class Board:
    def __init__(self, max_damage=HOUSE_MAX_DAMAGE):
        self.max_damage = max_damage   # damage that makes the house collapse
        self.borders = {}          # {border key: border}
        for i, (a, b) in enumerate(INNER_WALLS + OUTER_WALLS, start=1):
            self.add_border(f"W{i}", WALL, a, b)
        for i, (a, b) in enumerate(DOORS, start=1):
            self.add_border(f"D{i}", DOOR, a, b)

    def add_border(self, border_id, border_type, a, b):
        self.borders[border_key(a, b)] = {"id": border_id, "type": border_type, "damage": 0,
                                          "open": False, "destroyed": False}

    # ---------- queries ----------
    def border_between(self, a, b):
        """Wall or door between two neighboring cells, or None if there is nothing"""
        return self.borders.get(border_key(a, b))

    def is_door(self, a, b):
        border = self.border_between(a, b)
        return border is not None and border["type"] == DOOR

    def is_blocked(self, a, b):
        """Is there a wall or a closed door between these two neighboring cells?"""
        border = self.border_between(a, b)
        if border is None:
            return False
        return not border["open"] and not border["destroyed"]

    def neighbors(self, c):
        """Up, right, down and left cells, even if something is in the way"""
        cells = []
        for (dx, dy) in DIRECTIONS:
            n = (c[0] + dx, c[1] + dy)
            if in_board(n):
                cells.append(n)
        return cells

    def open_neighbors(self, c):
        """Neighbors with no wall or closed door in between"""
        return [n for n in self.neighbors(c) if not self.is_blocked(c, n)]

    def house_damage(self):
        """Damage markers placed on all the walls"""
        return sum(border["damage"] for border in self.borders.values())

    # ---------- damage ----------
    def damage_wall(self, border):
        """Places one damage marker; with the second one the wall is destroyed"""
        border["damage"] += 1
        if border["damage"] >= WALL_MAX_DAMAGE:
            border["destroyed"] = True

    def destroy_door(self, border):
        border["destroyed"] = True

    def open_door(self, border):
        border["open"] = True

    # ---------- what Unity receives ----------
    def cell_borders(self, c):
        """Walls and doors around a cell, each one with the neighbor on the other side"""
        borders = []
        for n in self.neighbors(c):
            border = self.border_between(c, n)
            if border is not None:
                borders.append({**cell_as_dict(n), **border})
        return borders

    def changed_borders(self):
        """Walls and doors that are no longer as they were at the start"""
        changed = []
        for border in self.borders.values():
            if border["damage"] > 0 or border["open"] or border["destroyed"]:
                changed.append(border)
        return changed

    def as_dict(self):
        """The whole board (camelCase keys): Unity uses it to build the house.

        Only the cells with a wall or a door are sent. Each border shows up in
        its two cells with the same id.
        """
        cells = []
        for y in range(1, BOARD_H + 1):
            for x in range(1, BOARD_W + 1):
                borders = self.cell_borders((x, y))
                if len(borders) > 0:
                    cells.append({"x": x, "y": y, "borders": borders})
        entrances = []
        for (a, b) in ENTRANCES:
            entrances.append({"a": cell_as_dict(a), "b": cell_as_dict(b)})
        return {
            "boardW": BOARD_W,
            "boardH": BOARD_H,
            "house": {"minX": HOUSE_MIN_X, "maxX": HOUSE_MAX_X,
                      "minY": HOUSE_MIN_Y, "maxY": HOUSE_MAX_Y},
            "houseMaxDamage": self.max_damage,
            "wallMaxDamage": WALL_MAX_DAMAGE,
            "entrances": entrances,
            "decontaminationZones": [cell_as_dict(c) for c in DECONTAMINATION_ZONES],
            "cells": cells,
        }
