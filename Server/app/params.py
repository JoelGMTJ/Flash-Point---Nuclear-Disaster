# Design parameters

# ---------- House ----------
WALL_MAX_DAMAGE = 2          # damage markers that destroy a wall
HOUSE_MAX_DAMAGE = 24        # total damage markers that make the house collapse

# ---------- Radiation ----------
CLEAN = 0
LOW = 1
HIGH = 2
START_RADIATION = 10         # cells that start at level 2

# ---------- Dice ----------
COLUMN_DIE = 8
ROW_DIE = 6

# ---------- Action points (AP) ----------
AP_PER_TURN = 4
MAX_SAVED_AP = 4
MOVE_COST = 1
MOVE_HIGH_COST = 2           # entering a cell at level 2
MOVE_CARRYING_COST = 2       # never into a cell at level 2
DOOR_COST = 1
EXTRACT_COST = 1             # for each level: 2 -> 1, 1 -> 0
# Picking up, dropping and revealing are free

# ---------- Points of interest ----------
POIS_ON_BOARD = 3            # hidden ones, victims on the floor and carried victims
VICTIMS = 10
FALSE_ALARMS = 5

# ---------- End of the game ----------
VICTIMS_TO_WIN = 7
VICTIMS_TO_LOSE = 4

# ---------- Liquidators ----------
LIQUIDATORS = 6              # shared out among the decontamination zones (2 in each one)

# ---------- Radiation priority (points) ----------
PRIORITY_HIGH = 3
PRIORITY_LOW = 1
PRIORITY_NEXT_TO_POI = 2
PRIORITY_BORDER = 1          # for each wall or door a spike there would damage
PRIORITY_DISTANCE = 1        # subtracted for each AP it costs to get there
