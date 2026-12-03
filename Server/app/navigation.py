# Navigation with Dijkstra: the cheapest routes in AP.
#
# Moving costs 1 AP, entering a cell at level 2 costs 2 and opening a closed
# door costs 1 more. Walls cannot be crossed. The whole board can be walked,
# also the sidewalk.
#
# Someone carrying a victim pays 2 AP for each cell and cannot enter level 2,
# so those cells also cost what it takes to extract them first.
#
# Between routes that cost the same, the one with fewer cells at level 2 wins.

import heapq
import math

from app.params import (
    DOOR_COST, EXTRACT_COST, HIGH, MOVE_CARRYING_COST, MOVE_COST, MOVE_HIGH_COST,
)


class Routes:
    """Cheapest routes from a cell to all the others"""

    def __init__(self, board, radiation, start, carrying=False):
        self.board = board
        self.radiation = radiation
        self.start = start
        self.carrying = carrying
        self.costs = {start: (0, 0)}   # {cell: (AP, cells at level 2)}
        self.came_from = {}            # from which cell it is reached
        self.dijkstra()

    def step_cost(self, a, b):
        """(AP, cells at level 2) to go from a to its neighbor b, or None if there is a wall"""
        ap = 0
        if self.board.is_blocked(a, b):
            if not self.board.is_door(a, b):
                return None
            ap += DOOR_COST
        is_high = self.radiation.level(b) == HIGH
        if self.carrying:
            ap += MOVE_CARRYING_COST
            if is_high:
                ap += EXTRACT_COST * HIGH
        elif is_high:
            ap += MOVE_HIGH_COST
        else:
            ap += MOVE_COST
        return (ap, 1 if is_high else 0)

    def dijkstra(self):
        closed = set()                 # cells already checked
        heap = [((0, 0), self.start)]
        while len(heap) > 0:
            cost, current = heapq.heappop(heap)
            if current in closed:
                continue
            closed.add(current)
            for n in self.board.neighbors(current):
                step = self.step_cost(current, n)
                if step is None:
                    continue
                new_cost = (cost[0] + step[0], cost[1] + step[1])
                if n not in self.costs or new_cost < self.costs[n]:
                    self.costs[n] = new_cost
                    self.came_from[n] = current
                    heapq.heappush(heap, (new_cost, n))

    def ap_to(self, c):
        """AP it costs to get to the cell (infinite if it cannot be reached)"""
        if c not in self.costs:
            return math.inf
        return self.costs[c][0]

    def path_to(self, c):
        """Cells to go through, without the start. Empty list if there is no route"""
        if c not in self.costs:
            return []
        cells = []
        while c != self.start:
            cells.append(c)
            c = self.came_from[c]
        cells.reverse()
        return cells

    def nearest(self, cells):
        """The cell of the list that costs less to reach, or None"""
        reachable = [c for c in cells if c in self.costs]
        if len(reachable) == 0:
            return None
        return min(reachable, key=lambda c: (self.costs[c], c))
