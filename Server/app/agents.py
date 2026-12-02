# Agents of the game.
#
# Liquidator: reactive agent. After each action it checks these rules from top
# to bottom and applies the first one that fits, while it has AP:
#   R1  it is on a cell at level 2: go on to a safe cell or extract its own cell
#   R2  it carries a victim and a POI is reserved for it: relay
#   R3  it carries a victim and has 2 AP or more: advance to the way out
#   R4  it carries a victim and has less than 2 AP: save AP
#   R5  it has a relay: go for the victim and pick it up
#   R6  it is on its POI and it is a victim: pick it up
#   R7  it is on its POI and it is a false alarm: it is removed when revealed
#   R8  it has a POI: advance to it
#   R9  there is radiation: extract the one with the highest priority
#   R10 nothing useful fits in its AP: save AP
#
# If radiation at level 2 is in the way, it extracts it with its own AP, also
# when it carries a victim.

import mesa

from app.map_data import BOARD_H, BOARD_W, in_house
from app.navigation import Routes
from app.params import (
    AP_PER_TURN, DOOR_COST, HIGH, MAX_SAVED_AP, MOVE_CARRYING_COST, MOVE_COST, MOVE_HIGH_COST,
)


class Liquidator(mesa.Agent):
    def __init__(self, model, number, pos):
        super().__init__(model)
        self.number = number
        self.pos = pos
        self.ap = 0
        self.saved_ap = 0
        self.carrying = None       # POI it carries
        self.goal = None           # cell it is going to

    # ---------- queries ----------
    def routes(self, carrying=False):
        return Routes(self.model.board, self.model.radiation, self.pos, carrying)

    def task(self):
        """What it is doing, for Unity"""
        tasks = self.model.tasks
        if self.carrying is not None:
            return "rescue"
        poi = tasks.poi_of(self)
        if poi is None:
            return "extract"
        if poi["id"] in tasks.relays:
            return "relay"
        return "poi"

    def add_event(self, kind, **data):
        self.model.add_event(kind, liquidator=self.number, **data)

    # ---------- turn ----------
    def step(self):
        self.ap = self.saved_ap + AP_PER_TURN
        self.saved_ap = 0
        self.goal = None
        self.add_event("turn", round=self.model.round, ap=self.ap)
        while not self.model.over and self.act():
            pass
        if self.model.over:
            return
        self.saved_ap = min(MAX_SAVED_AP, self.ap)
        self.ap = 0
        self.add_event("save_ap", ap=self.saved_ap)

    def act(self):
        """Applies the first rule that fits. Returns False when there is nothing else to do"""
        tasks = self.model.tasks
        tasks.update()
        if self.model.radiation.level(self.pos) == HIGH:
            return self.escape()                                   # R1
        if self.carrying is not None:
            if tasks.can_relay(self):
                return self.hand_over()                            # R2
            if self.ap >= MOVE_CARRYING_COST:
                return self.carry_out()                            # R3
            return False                                           # R4
        poi = tasks.poi_of(self)
        if poi is not None:
            if poi["pos"] == self.pos:
                return self.pick_up(poi)                           # R5, R6
            return self.advance(poi["pos"])                        # R5, R8
        return self.extract_priority()                             # R9

    # ---------- rules ----------
    def escape(self):
        """R1: it must not end its turn on a cell at level 2"""
        radiation = self.model.radiation
        if self.goal is not None:
            path = self.routes().path_to(self.goal)
            if len(path) > 0 and self.is_safe_step(path[0]):
                return self.move(path[0])
        if self.ap < HIGH and radiation.has_high_neighbor(self.pos):
            # at level 1 the spread would raise it again: better to leave
            for n in self.model.board.neighbors(self.pos):
                if self.is_safe_step(n):
                    return self.move(n)
        return self.extract(self.pos)

    def is_safe_step(self, c):
        if self.model.board.is_blocked(self.pos, c):
            return False
        return self.model.radiation.level(c) != HIGH and self.ap >= MOVE_COST

    def hand_over(self):
        """R2: leaves the victim for a helper and takes the reserved POI"""
        victim = self.carrying
        # the helper accepts before the victim is dropped, so it always has someone
        helper = self.model.tasks.helper_for(self)
        self.drop()
        self.model.tasks.relay(self, victim, helper)
        return True

    def carry_out(self):
        """R3: advances to the closest way out, through doors and radiation if it has to"""
        routes = self.routes(carrying=True)
        outside = []
        for x in range(1, BOARD_W + 1):
            for y in range(1, BOARD_H + 1):
                if not in_house((x, y)):
                    outside.append((x, y))
        goal = routes.nearest(outside)
        if goal is None:
            return False
        n = routes.path_to(goal)[0]
        if self.model.board.is_blocked(self.pos, n):
            return self.open_door(n)
        if self.model.radiation.level(n) == HIGH:
            return self.extract(n)
        return self.move(n)

    def advance(self, goal):
        """One action towards a cell"""
        self.goal = goal
        path = self.routes().path_to(goal)
        if len(path) == 0:
            return False
        n = path[0]
        if self.model.board.is_blocked(self.pos, n):
            return self.open_door(n)
        if self.model.radiation.level(n) != HIGH or self.can_cross(path):
            return self.move(n)
        return self.extract_if_useful(n)

    def can_cross(self, path):
        """Can it enter the first cell (level 2) and not end its turn at level 2?"""
        left = self.ap - MOVE_HIGH_COST
        if left >= HIGH:
            return True                    # it can extract the whole cell
        if left < MOVE_COST or len(path) < 2:
            return False
        blocked = self.model.board.is_blocked(path[0], path[1])
        return not blocked and self.model.radiation.level(path[1]) != HIGH

    def extract_priority(self):
        """R9: extracts the radiation with the highest priority"""
        best = self.model.tasks.best_radiation(self)
        if best is None:
            return False
        c, position = best
        if position != self.pos:
            return self.advance(position)
        if c != self.pos and self.model.board.is_blocked(self.pos, c):
            return self.open_door(c)
        return self.extract_if_useful(c)

    # ---------- actions ----------
    # They return False if there are not enough AP
    def move(self, c):
        if self.carrying is not None:
            cost = MOVE_CARRYING_COST
        elif self.model.radiation.level(c) == HIGH:
            cost = MOVE_HIGH_COST
        else:
            cost = MOVE_COST
        if self.ap < cost:
            return False
        self.ap -= cost
        self.pos = c
        self.add_event("move", x=c[0], y=c[1], ap=self.ap)
        if self.carrying is not None:
            self.carrying["pos"] = c
        self.model.pois.reveal_at(c)
        if self.carrying is not None and not in_house(c):
            self.model.rescue(self)
        return True

    def open_door(self, c):
        """Opens the closed door between its cell and c"""
        if self.ap < DOOR_COST:
            return False
        self.ap -= DOOR_COST
        border = self.model.board.border_between(self.pos, c)
        self.model.board.open_door(border)
        self.add_event("door_opened", id=border["id"], ap=self.ap)
        return True

    def extract(self, c):
        """Extracts its own cell or a neighbor one, as far as its AP allow"""
        if self.ap == 0:
            return False
        spent = self.model.radiation.extract_cost(c, self.ap)
        self.ap -= spent
        self.add_event("extract", x=c[0], y=c[1], ap=self.ap)
        self.model.radiation.extract(c, spent)
        return True

    def extract_if_useful(self, c):
        """Lowering 2 -> 1 is useless if another cell at level 2 would raise it again"""
        radiation = self.model.radiation
        if radiation.level(c) > self.ap and radiation.has_high_neighbor(c):
            return False
        return self.extract(c)

    def pick_up(self, poi):
        poi["carrier"] = self.number
        self.carrying = poi
        self.model.tasks.release_poi(poi)
        self.add_event("pick_up", poi=poi["id"], x=self.pos[0], y=self.pos[1])
        return True

    def drop(self):
        poi = self.carrying
        poi["carrier"] = None
        self.carrying = None
        self.add_event("drop", poi=poi["id"], x=self.pos[0], y=self.pos[1])

    def irradiate(self, zone):
        """It goes back to a decontamination zone and loses its AP"""
        self.model.tasks.release_liquidator(self)
        self.pos = zone
        self.ap = 0
        self.saved_ap = 0
        self.goal = None
        self.add_event("irradiated", x=zone[0], y=zone[1])

    # ---------- what Unity receives ----------
    def to_dict(self):
        return {
            "id": self.number,
            "x": self.pos[0],
            "y": self.pos[1],
            "savedAp": self.saved_ap,
            "carrying": self.carrying["id"] if self.carrying is not None else None,
            "task": self.task(),
        }
