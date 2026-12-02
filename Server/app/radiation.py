# Radiation: how it advances and damages the house.
#
# Each cell of the house has a level: CLEAN (0), LOW (1) or HIGH (2).
#
# When a cell is contaminated:
#   1. CLEAN goes up to LOW, or straight to HIGH if it has a HIGH neighbor.
#   2. LOW goes up to HIGH.
#   3. HIGH causes a spike: a wave goes out in each of the 4 directions.
# Then comes the spread: every LOW cell next to a HIGH one goes up to HIGH, in
# a chain.
#
# Walls and closed doors separate cells: the cells on their two sides are not
# neighbors.

from collections import deque

from app.map_data import DIRECTIONS, WALL, in_house
from app.params import CLEAN, EXTRACT_COST, HIGH, LOW


class Radiation:
    """Radiation levels of the house.

    - add_event: function of the model that reports to Unity what happened.
    """

    def __init__(self, board, add_event):
        self.board = board
        self.add_event = add_event
        self.levels = {}           # {cell: level}; the cells that are not here are clean

    # ---------- levels ----------
    def level(self, c):
        return self.levels.get(c, CLEAN)

    def set_level(self, c, level):
        if level == CLEAN:
            self.levels.pop(c, None)
        else:
            self.levels[c] = level

    def change_level(self, c, level, cause):
        """Changes the level of a cell and reports it"""
        self.set_level(c, level)
        self.add_event("radiation", x=c[0], y=c[1], level=level, cause=cause)

    def house_neighbors(self, c):
        """Cells of the house the radiation can reach from c"""
        return [n for n in self.board.open_neighbors(c) if in_house(n)]

    # ---------- extraction ----------
    def extract_cost(self, c, ap):
        """AP that can be spent on a cell: each level costs 1"""
        return min(self.level(c) * EXTRACT_COST, ap)

    def extract(self, c, ap):
        """Lowers as many levels as the AP pay for"""
        self.change_level(c, self.level(c) - ap // EXTRACT_COST, "extract")

    # ---------- advance ----------
    def advance(self, c):
        """Everything that happens when the dice choose a cell"""
        self.contaminate(c)
        self.spread()

    def contaminate(self, c):
        level = self.level(c)
        if level == HIGH:
            self.spike(c)
        elif level == LOW or self.has_high_neighbor(c):
            self.change_level(c, HIGH, "dice")
        else:
            self.change_level(c, LOW, "dice")

    def has_high_neighbor(self, c):
        for n in self.house_neighbors(c):
            if self.level(n) == HIGH:
                return True
        return False

    def spike(self, c):
        """A HIGH cell is contaminated again: one wave in each direction"""
        self.add_event("spike", x=c[0], y=c[1])
        for direction in DIRECTIONS:
            self.wave(c, direction)

    def wave(self, c, direction):
        """Advances through HIGH cells until it finds a wall, a door or a cell to raise"""
        while True:
            n = (c[0] + direction[0], c[1] + direction[1])
            border = self.board.border_between(c, n)
            if border is not None and not border["destroyed"]:
                self.hit(border)
                return
            if not in_house(n):
                return                     # it leaves the house: ignored
            if self.level(n) != HIGH:
                self.change_level(n, HIGH, "spike")
                return
            c = n

    def hit(self, border):
        """A wave reaches a wall (one damage marker) or a door (destroyed, open or closed)"""
        if border["type"] == WALL:
            self.board.damage_wall(border)
            self.add_event("wall_damaged", id=border["id"], damage=border["damage"],
                           destroyed=border["destroyed"])
        else:
            self.board.destroy_door(border)
            self.add_event("door_destroyed", id=border["id"])

    def spread(self):
        """Every LOW cell next to a HIGH one goes up to HIGH, in a chain"""
        queue = deque(c for c in sorted(self.levels) if self.level(c) == HIGH)
        while len(queue) > 0:
            c = queue.popleft()
            for n in self.house_neighbors(c):
                if self.level(n) == LOW:
                    self.change_level(n, HIGH, "spread")
                    queue.append(n)

    # ---------- what Unity receives ----------
    def as_list(self):
        """Cells with radiation; the clean ones are not sent"""
        return [{"x": c[0], "y": c[1], "level": self.levels[c]} for c in sorted(self.levels)]
