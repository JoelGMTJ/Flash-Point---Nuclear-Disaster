# Points of interest (POI): hidden until a liquidator enters their cell.
#
# Each one is a victim or a false alarm. The false alarms are removed when they
# are revealed; the victims stay until they are rescued or lost.
#
# There are always 3 on the board while the deck lasts (pois_on_board of the model). The hidden ones, the
# victims on the floor and the carried victims all count.
#
# A POI is a dictionary:
#   - id: "P1", "P2"...
#   - pos: its cell (the one of the liquidator who carries it, if any).
#   - victim: True or False. The liquidators cannot look at it until it is revealed.
#   - revealed: True or False.
#   - carrier: number of the liquidator who carries it, or None.

from app.params import CLEAN, FALSE_ALARMS, VICTIMS


class PointsOfInterest:
    def __init__(self, model):
        self.model = model
        self.active = []           # the ones on the board
        self.placed = 0            # how many have been placed (for their ids)
        self.deck = [True] * VICTIMS + [False] * FALSE_ALARMS
        model.random.shuffle(self.deck)

    # ---------- queries ----------
    def get(self, poi_id):
        for poi in self.active:
            if poi["id"] == poi_id:
                return poi
        return None

    def at(self, c):
        for poi in self.active:
            if poi["pos"] == c:
                return poi
        return None

    # ---------- placing ----------
    def place(self, c):
        """Takes a POI from the deck and places it. The radiation of the cell is removed"""
        self.placed += 1
        poi = {"id": f"P{self.placed}", "pos": c, "victim": self.deck.pop(), "revealed": False,
               "carrier": None}
        radiation = self.model.radiation
        if radiation.level(c) != CLEAN:
            radiation.change_level(c, CLEAN, "poi")
        self.active.append(poi)
        self.model.add_event("poi_placed", poi=poi["id"], x=c[0], y=c[1])
        if self.model.liquidator_at(c) is not None:
            self.reveal(poi)

    def replenish(self):
        """Places new POIs with the dice until there are 3 (or the deck runs out)"""
        while len(self.active) < self.model.pois_on_board and len(self.deck) > 0:
            c = self.model.roll_cell()
            while self.at(c) is not None:
                c = self.model.roll_cell()
            self.place(c)

    # ---------- changes ----------
    def remove(self, poi):
        self.active.remove(poi)

    def reveal(self, poi):
        x, y = poi["pos"]
        poi["revealed"] = True
        self.model.add_event("poi_revealed", poi=poi["id"], x=x, y=y, victim=poi["victim"])
        if not poi["victim"]:
            self.remove(poi)
            self.model.add_event("poi_removed", poi=poi["id"], x=x, y=y)

    def reveal_at(self, c):
        """A liquidator enters a cell: its hidden POI is revealed for free"""
        for poi in list(self.active):
            if poi["pos"] == c and not poi["revealed"]:
                self.reveal(poi)

    # ---------- what Unity receives ----------
    def as_list(self):
        pois = []
        for poi in self.active:
            pois.append({"id": poi["id"], "x": poi["pos"][0], "y": poi["pos"][1],
                         "kind": "victim" if poi["revealed"] else "hidden",
                         "carrier": poi["carrier"]})
        return pois
