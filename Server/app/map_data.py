# Map of the contaminated house.
#
# Board of 10 x 8 cells. A cell is a tuple (x, y): x is the column (1 = left)
# and y is the row (1 = top). The house is inside columns 2-9 and rows 2-7;
# the outer ring is the sidewalk.
#
# Walls and doors are not cells: they are on the border between two neighboring
# cells, written as a pair (cell, cell).

BOARD_W = 10
BOARD_H = 8

# House limits (inclusive)
HOUSE_MIN_X = 2
HOUSE_MAX_X = 9
HOUSE_MIN_Y = 2
HOUSE_MAX_Y = 7

# Border types (the ones Unity receives)
WALL = 1
DOOR = 2

# Up, right, down and left. Diagonals are never neighbors.
DIRECTIONS = [(0, -1), (1, 0), (0, 1), (-1, 0)]


def in_board(c):
    return 1 <= c[0] <= BOARD_W and 1 <= c[1] <= BOARD_H


def in_house(c):
    return HOUSE_MIN_X <= c[0] <= HOUSE_MAX_X and HOUSE_MIN_Y <= c[1] <= HOUSE_MAX_Y


def border_key(a, b):
    """The same key for a -> b and b -> a"""
    return (min(a, b), max(a, b))


# ---------- Entrances and decontamination zones ----------
# Entrances are gaps in the outer wall: always open.
ENTRANCES = [
    ((1, 3), (2, 3)),        # left (it was at row 2: one row down to make the board easier)
    ((8, 1), (8, 2)),        # top
    ((9, 7), (10, 7)),       # right
]

# Outer cells in front of the entrances: liquidators start here
DECONTAMINATION_ZONES = [(1, 3), (8, 1), (10, 7)]

# ---------- Walls ----------
INNER_WALLS = [
    ((2, 2), (2, 3)), ((3, 2), (3, 3)),
    ((4, 3), (4, 4)), ((5, 3), (5, 4)), ((7, 3), (7, 4)),
    ((5, 2), (6, 2)), ((5, 3), (6, 3)),
    ((6, 2), (7, 2)), ((6, 3), (7, 3)),
    ((8, 4), (8, 5)), ((9, 4), (9, 5)),
    ((4, 4), (5, 4)), ((4, 6), (5, 6)),
    ((5, 5), (5, 6)), ((6, 5), (6, 6)),
    ((6, 6), (7, 6)),
    ((8, 6), (8, 7)), ((9, 6), (9, 7)),
]


def build_outer_walls():
    """Every border between the house and the sidewalk, except the entrances"""
    entrances = [border_key(a, b) for (a, b) in ENTRANCES]
    walls = []
    for y in range(HOUSE_MIN_Y, HOUSE_MAX_Y + 1):
        for x in range(HOUSE_MIN_X, HOUSE_MAX_X + 1):
            for (dx, dy) in DIRECTIONS:
                key = border_key((x, y), (x + dx, y + dy))
                if not in_house((x + dx, y + dy)) and key not in entrances:
                    walls.append(key)
    return walls


OUTER_WALLS = build_outer_walls()

# ---------- Doors ----------
# All of them start closed
DOORS = [
    ((3, 3), (4, 3)),
    ((6, 3), (6, 4)),
    ((7, 4), (8, 4)),
    ((4, 5), (5, 5)),
    ((4, 7), (5, 7)),
    ((7, 6), (7, 7)),
]
