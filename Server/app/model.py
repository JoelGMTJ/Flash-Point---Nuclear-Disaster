# Rescue model (Mesa).
#
# The model is the only source of truth: Unity asks for a step and draws the
# state it receives.
#
# Each step() is the whole turn of one liquidator:
#   1. Actions: it spends its AP.
#   2. Radiation: the dice choose a cell and the radiation advances there. Then
#      the liquidators and POIs left at level 2 are irradiated or lost.
#   3. Points of interest: if there are less than 3, new ones are placed.
# A round ends when all the liquidators have played; the order never changes.

import mesa

from app.agents import Liquidator
from app.board import Board
from app.map_data import DECONTAMINATION_ZONES, HOUSE_MIN_X, HOUSE_MIN_Y
from app.params import (
    AP_PER_TURN, CLEAN, COLUMN_DIE, HIGH, HOUSE_MAX_DAMAGE, LIQUIDATORS, MAX_SAVED_AP,
    POIS_ON_BOARD, ROW_DIE, START_RADIATION, VICTIMS_TO_LOSE, VICTIMS_TO_WIN,
)
from app.poi import PointsOfInterest
from app.radiation import Radiation
from app.tasks import TaskBoard


class RescueModel(mesa.Model):
    """Simulation of one game.

    - rng: seed; with the same seed the simulation repeats exactly.
    - setup: fixed start ({"radiation": [cells at level 2], "pois": [cells]}). If
      it is None, everything is placed with the dice.
    - The other parameters change the rules, to try them in experiments. Their
      default values are the ones of the game (params.py).
    """

    def __init__(self, rng=None, setup=None, n_liquidators=LIQUIDATORS, ap_per_turn=AP_PER_TURN,
                 max_saved_ap=MAX_SAVED_AP, start_radiation=START_RADIATION,
                 pois_on_board=POIS_ON_BOARD, house_max_damage=HOUSE_MAX_DAMAGE):
        super().__init__(rng=rng)
        self.ap_per_turn = ap_per_turn
        self.max_saved_ap = max_saved_ap
        self.start_radiation = start_radiation
        self.pois_on_board = pois_on_board
        self.over = False          # is the game over?
        self.result = None         # "win" or "lose"
        self.reason = None         # "rescued", "victims_lost" or "collapse"
        self.round = 1
        self.turn = 1              # number of the liquidator who plays next
        self.rescued = 0           # victims rescued
        self.lost = 0              # victims lost
        self.events = []           # what happened in this step, in order, for Unity

        self.board = Board(house_max_damage)
        self.radiation = Radiation(self.board, self.add_event)
        self.pois = PointsOfInterest(self)
        self.tasks = TaskBoard(self)

        # shared out in order: with 6, numbers 1-2 in the first zone, 3-4 in the second...
        zones = len(DECONTAMINATION_ZONES)
        for number in range(1, n_liquidators + 1):
            zone = DECONTAMINATION_ZONES[(number - 1) * zones // n_liquidators]
            Liquidator(self, number, zone)

        if setup is None:
            self.place_random_radiation()
            self.pois.replenish()
        else:
            for c in setup["radiation"]:
                self.radiation.set_level(c, HIGH)
            for c in setup["pois"]:
                self.pois.place(c)
        self.tasks.update()
        self.events = []           # the start is sent in the state, not as events

        self.datacollector = mesa.DataCollector(model_reporters={
            "Round": "round",
            "Rescued": "rescued",
            "Lost": "lost",
            "Damage": lambda m: m.board.house_damage(),
            "Radiation": lambda m: len(m.radiation.levels),
            "Result": "result",
            "Reason": "reason",
        })
        self.datacollector.collect(self)

    # ---------- queries ----------
    def liquidators(self):
        """Liquidators ordered by number"""
        return sorted(self.agents_by_type[Liquidator], key=lambda lq: lq.number)

    def get_liquidator(self, number):
        for lq in self.agents_by_type[Liquidator]:
            if lq.number == number:
                return lq
        return None

    def liquidator_at(self, c):
        for lq in self.liquidators():
            if lq.pos == c:
                return lq
        return None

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
        """Different cells at level 2 (10 in the game); if a cell repeats, it is rolled again"""
        placed = 0
        while placed < self.start_radiation:
            c = self.roll_cell()
            if self.radiation.level(c) == CLEAN:
                self.radiation.set_level(c, HIGH)
                placed += 1

    # ---------- victims ----------
    def rescue(self, liquidator):
        """A liquidator leaves the house with a victim"""
        poi = liquidator.carrying
        liquidator.carrying = None
        self.pois.remove(poi)
        self.rescued += 1
        self.add_event("victim_rescued", liquidator=liquidator.number, poi=poi["id"],
                       x=liquidator.pos[0], y=liquidator.pos[1])
        self.check_end()

    def lose_poi(self, poi):
        """Radiation reaches a POI. It only counts as a lost victim if it was one"""
        self.tasks.release_poi(poi)
        self.pois.remove(poi)
        if poi["victim"]:
            self.lost += 1
        self.add_event("poi_lost", poi=poi["id"], x=poi["pos"][0], y=poi["pos"][1],
                       victim=poi["victim"])

    # ---------- radiation ----------
    def advance_radiation(self):
        c = self.roll_cell()
        self.add_event("roll", x=c[0], y=c[1])
        self.radiation.advance(c)
        self.resolve_effects()

    def nearest_zone(self, c):
        """The closest decontamination zone, counting cells"""
        return min(DECONTAMINATION_ZONES, key=lambda z: abs(z[0] - c[0]) + abs(z[1] - c[1]))

    def resolve_effects(self):
        """Liquidators and POIs left on a cell at level 2"""
        for lq in self.liquidators():
            if self.radiation.level(lq.pos) == HIGH:
                victim = lq.carrying
                lq.carrying = None
                lq.irradiate(self.nearest_zone(lq.pos))
                if victim is not None:
                    self.lose_poi(victim)
        for poi in list(self.pois.active):
            if self.radiation.level(poi["pos"]) == HIGH:
                self.lose_poi(poi)

    # ---------- end ----------
    def finish(self, result, reason):
        self.over = True
        self.running = False       # Mesa's batch_run stops here
        self.result = result
        self.reason = reason
        self.add_event("end", result=result, reason=reason)

    def check_end(self):
        if self.rescued >= VICTIMS_TO_WIN:
            self.finish("win", "rescued")
        elif self.lost >= VICTIMS_TO_LOSE:
            self.finish("lose", "victims_lost")
        elif self.board.house_damage() >= self.board.max_damage:
            self.finish("lose", "collapse")

    # ---------- step ----------
    def next_turn(self):
        self.turn += 1
        if self.turn > len(self.agents_by_type[Liquidator]):
            self.turn = 1
            self.round += 1

    def step(self):
        self.events = []
        if self.over:
            return
        self.get_liquidator(self.turn).step()
        if not self.over:
            self.advance_radiation()
            self.check_end()
        if not self.over:
            self.pois.replenish()
            self.tasks.update()
            self.next_turn()
        self.datacollector.collect(self)

    def state(self):
        """State sent to the client. camelCase keys."""
        return {
            "tick": self.steps,
            "round": self.round,
            "turn": self.turn,
            "over": self.over,
            "result": self.result,
            "reason": self.reason,
            "rescued": self.rescued,
            "lost": self.lost,
            "deck": len(self.pois.deck),
            "houseDamage": self.board.house_damage(),
            "borders": self.board.changed_borders(),
            "radiation": self.radiation.as_list(),
            "pois": self.pois.as_list(),
            "liquidators": [lq.to_dict() for lq in self.liquidators()],
            "events": self.events,
        }
