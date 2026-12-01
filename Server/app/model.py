# Rescue model (Mesa).
#
# The model is the only source of truth: Unity asks for a step and draws the
# state it receives.
#
# For now each step() is only the radiation part of a turn: the dice choose a
# cell and the radiation advances there.

import mesa

from app.board import Board
from app.map_data import HOUSE_MIN_X, HOUSE_MIN_Y
from app.params import (
    CLEAN, COLUMN_DIE, HIGH, HOUSE_MAX_DAMAGE, ROW_DIE, START_RADIATION,
)
from app.radiation import Radiation


class RescueModel(mesa.Model):
    """Simulation of one game.

    - rng: seed; with the same seed the simulation repeats exactly.
    - setup: fixed start ({"radiation": [cells at level 2]}). If it is None,
      everything is placed with the dice.
    """

    def __init__(self, rng=None, setup=None):
        super().__init__(rng=rng)
        self.over = False          # is the game over?
        self.result = None         # "win" or "lose"
        self.events = []           # what happened in this step, in order, for Unity

        self.board = Board()
        self.radiation = Radiation(self.board, self.add_event)
        if setup is None:
            self.place_random_radiation()
        else:
            for c in setup["radiation"]:
                self.radiation.set_level(c, HIGH)

    def add_event(self, kind, **data):
        self.events.append({"type": kind, **data})

    # ---------- dice ----------
    def roll_cell(self):
        """The dice choose a cell; it is always inside the house"""
        column = self.random.randint(1, COLUMN_DIE)
        row = self.random.randint(1, ROW_DIE)
        return (HOUSE_MIN_X + column - 1, HOUSE_MIN_Y + row - 1)

    # ---------- start ----------
    def place_random_radiation(self):
        """10 different cells at level 2; if a cell repeats, it is rolled again"""
        placed = 0
        while placed < START_RADIATION:
            c = self.roll_cell()
            if self.radiation.level(c) == CLEAN:
                self.radiation.set_level(c, HIGH)
                placed += 1

    # ---------- step ----------
    def advance_radiation(self):
        c = self.roll_cell()
        self.add_event("roll", x=c[0], y=c[1])
        self.radiation.advance(c)

    def check_end(self):
        if self.board.house_damage() >= HOUSE_MAX_DAMAGE:
            self.over = True
            self.result = "lose"
            self.add_event("collapse")

    def step(self):
        self.events = []
        if self.over:
            return
        self.advance_radiation()
        self.check_end()

    def state(self):
        """State sent to the client. camelCase keys."""
        return {
            "tick": self.steps,
            "over": self.over,
            "result": self.result,
            "houseDamage": self.board.house_damage(),
            "borders": self.board.changed_borders(),
            "radiation": self.radiation.as_list(),
            "events": self.events,
        }
