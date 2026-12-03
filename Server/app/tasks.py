# Task board: what the liquidators share to coordinate.
#
#   - owners: which liquidator goes to each POI. A POI has only one owner.
#   - relays: victims left on the floor for their owner to pick up.
#   - offers: POIs reserved for a liquidator who carries a victim and is the
#     closest one, until it can hand the victim over (see helper_for).
#
# The POIs are assigned greedily: the pair (free liquidator, POI) with the
# fewest AP between them, then the next one...

import math

from app.map_data import in_house
from app.params import (
    AP_PER_TURN, CLEAN, DOOR_COST, HIGH, LOW, PRIORITY_BORDER, PRIORITY_DISTANCE, PRIORITY_HIGH,
    PRIORITY_LOW, PRIORITY_NEXT_TO_POI,
)


class TaskBoard:
    def __init__(self, model):
        self.model = model
        self.owners = {}           # {POI id: liquidator number}
        self.relays = set()        # POI ids
        self.offers = {}           # {liquidator number: POI id}

    # ---------- queries ----------
    def poi_of(self, liquidator):
        """POI the liquidator has to go to, or None"""
        for poi_id, number in self.owners.items():
            if number == liquidator.number:
                return self.model.pois.get(poi_id)
        return None

    def is_free(self, liquidator):
        return liquidator.carrying is None and self.poi_of(liquidator) is None

    def free_liquidators(self):
        return [lq for lq in self.model.liquidators() if self.is_free(lq)]

    # ---------- changes ----------
    def assign(self, poi, liquidator):
        self.owners[poi["id"]] = liquidator.number

    def release_poi(self, poi):
        self.owners.pop(poi["id"], None)
        self.relays.discard(poi["id"])

    def release_liquidator(self, liquidator):
        poi = self.poi_of(liquidator)
        if poi is not None:
            self.release_poi(poi)
        self.offers.pop(liquidator.number, None)

    def clean(self):
        """Forgets the tasks that no longer make sense"""
        for poi_id in list(self.owners):
            poi = self.model.pois.get(poi_id)
            if poi is None or poi["carrier"] is not None:
                del self.owners[poi_id]
                self.relays.discard(poi_id)
        for number in list(self.offers):
            poi = self.model.pois.get(self.offers[number])
            liquidator = self.model.get_liquidator(number)
            if poi is None or poi["revealed"] or self.helper_for(liquidator) is None:
                del self.offers[number]

    def update(self):
        """Assigns every POI that has no owner"""
        self.clean()
        pending = []
        for poi in self.model.pois.active:
            taken = poi["id"] in self.owners or poi["id"] in self.offers.values()
            if poi["carrier"] is None and not taken:
                pending.append(poi)
        if len(pending) == 0:
            return
        free = self.free_liquidators()
        routes = {lq.number: lq.routes() for lq in free}
        pending = self.offer_to_carriers(pending, routes)
        while len(free) > 0 and len(pending) > 0:
            poi, tied = self.closest_pair(free, pending, routes)
            if poi is None:
                return
            chosen = self.break_tie(tied, poi, free, pending, routes)
            self.assign(poi, chosen)
            free.remove(chosen)
            pending.remove(poi)

    # ---------- greedy assignment ----------
    def closest_pair(self, free, pending, routes):
        """POI with the closest liquidator, and all the liquidators at that distance"""
        best = math.inf
        best_poi = None
        for poi in pending:
            for lq in free:
                ap = routes[lq.number].ap_to(poi["pos"])
                if ap < best:
                    best = ap
                    best_poi = poi
        if best_poi is None:
            return None, []
        tied = [lq for lq in free if routes[lq.number].ap_to(best_poi["pos"]) == best]
        return best_poi, tied

    def is_closest(self, liquidator, poi, free, routes):
        ap = routes[liquidator.number].ap_to(poi["pos"])
        return all(ap <= routes[lq.number].ap_to(poi["pos"]) for lq in free)

    def break_tie(self, tied, poi, free, pending, routes):
        """Who goes to the POI when several liquidators are at the same distance"""
        # 1. the one who is also the closest to another POI goes to that one
        others = [p for p in pending if p is not poi]
        without_other = []
        for lq in tied:
            if not any(self.is_closest(lq, p, free, routes) for p in others):
                without_other.append(lq)
        if len(without_other) > 0:
            tied = without_other
        # 2. the one with the radiation farther away (the other stays to extract it)
        # 3. the one with the lowest number
        return min(tied, key=lambda lq: (-self.radiation_distance(routes[lq.number]), lq.number))

    def radiation_distance(self, routes):
        """AP to the closest cell with radiation"""
        return min((routes.ap_to(c) for c in self.model.radiation.levels), default=math.inf)

    # ---------- relay ----------
    def offer_to_carriers(self, pending, routes):
        """Reserves the hidden POIs whose closest liquidator carries a victim it can hand over.

        Returns the POIs that are still pending.
        """
        carriers = [lq for lq in self.model.liquidators() if lq.carrying is not None]
        left = []
        for poi in pending:
            chosen = None
            best = min((r.ap_to(poi["pos"]) for r in routes.values()), default=math.inf)
            for lq in carriers:
                if poi["revealed"] or lq.number in self.offers or self.helper_for(lq) is None:
                    continue
                ap = lq.routes().ap_to(poi["pos"])
                if ap < best:
                    best = ap
                    chosen = lq
            if chosen is None:
                left.append(poi)
            else:
                self.offers[chosen.number] = poi["id"]
        return left

    def helper_for(self, liquidator):
        """Free liquidator who would pick up the victim, or None if there is no safe relay.

        The cell must be clean, and the helper must get there in its next turn.
        """
        if liquidator.carrying is None or not in_house(liquidator.pos):
            return None
        if self.model.radiation.level(liquidator.pos) != CLEAN:
            return None
        best = None
        best_ap = math.inf
        for lq in self.free_liquidators():
            ap = lq.routes().ap_to(liquidator.pos)
            if ap <= AP_PER_TURN + lq.saved_ap and ap < best_ap:
                best = lq
                best_ap = ap
        return best

    def can_relay(self, liquidator):
        return liquidator.number in self.offers and self.helper_for(liquidator) is not None

    def relay(self, liquidator, victim, helper):
        """The victim goes to the helper, and the reserved POI to the liquidator"""
        poi = self.model.pois.get(self.offers.pop(liquidator.number))
        self.assign(victim, helper)
        self.relays.add(victim["id"])
        self.assign(poi, liquidator)
        self.model.add_event("relay", liquidator=liquidator.number, helper=helper.number,
                             victim=victim["id"], poi=poi["id"])

    # ---------- radiation priority ----------
    def radiation_score(self, c, ap):
        """Priority of a cell with radiation that costs ap to reach"""
        board = self.model.board
        if self.model.radiation.level(c) == HIGH:
            score = PRIORITY_HIGH
        else:
            score = PRIORITY_LOW
        if any(self.model.pois.at(n) is not None for n in board.open_neighbors(c)):
            score += PRIORITY_NEXT_TO_POI
        for n in board.neighbors(c):
            border = board.border_between(c, n)
            if border is not None and not border["destroyed"]:
                score += PRIORITY_BORDER
        return score - PRIORITY_DISTANCE * ap

    def extract_position(self, c, routes):
        """(AP, cell) from which it is cheapest to extract c without stopping at level 2"""
        radiation = self.model.radiation
        board = self.model.board
        options = []
        if radiation.level(c) == LOW:
            options.append((routes.ap_to(c), c))
        for n in board.neighbors(c):
            if radiation.level(n) == HIGH:
                continue
            if not board.is_blocked(c, n):
                options.append((routes.ap_to(n), n))
            elif board.is_door(c, n):
                options.append((routes.ap_to(n) + DOOR_COST, n))
        options = [o for o in options if o[0] < math.inf]
        return min(options, default=None)

    def best_radiation(self, liquidator):
        """(cell to extract, cell to do it from), or None if there is nothing to extract"""
        routes = liquidator.routes()
        best = None
        for c in sorted(self.model.radiation.levels):
            position = self.extract_position(c, routes)
            if position is None:
                continue
            ap, pos = position
            # with the same score, the closest one
            option = (self.radiation_score(c, ap), -ap, c, pos)
            if best is None or option[:2] > best[:2]:
                best = option
        if best is None:
            return None
        return best[2], best[3]
