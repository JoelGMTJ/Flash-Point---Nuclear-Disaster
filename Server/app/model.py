# Rescue model (Mesa).
#
# The model is the only source of truth: Unity asks for a step and draws the
# state it receives.

import mesa

from app.board import Board


class RescueModel(mesa.Model):
    """Simulation of one game.

    - rng: seed; with the same seed the simulation repeats exactly.
    """

    def __init__(self, rng=None):
        super().__init__(rng=rng)
        self.board = Board()
        self.over = False          # is the game over?
        self.result = None         # "win" or "lose"
        self.events = []           # what happened in this step, in order, for Unity

    # ---------- step ----------
    def step(self):
        self.events = []

    def state(self):
        """State sent to the client. camelCase keys."""
        return {
            "tick": self.steps,
            "over": self.over,
            "result": self.result,
            "houseDamage": self.board.house_damage(),
            "borders": self.board.changed_borders(),
            "events": self.events,
        }
