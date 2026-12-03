# Simple drawing of a game, to debug it without Unity.
#
# To run it, from Server/:  python visualize.py [seed]
# Each key or click plays the turn of one liquidator.

import sys

import matplotlib.pyplot as plt

from app.map_data import BOARD_H, BOARD_W, DECONTAMINATION_ZONES, WALL, in_house
from app.model import RescueModel

LEVEL_COLORS = ["white", "#f7e08a", "#e58a8a"]      # levels 0, 1 and 2
SIDEWALK_COLOR = "#e4e4e4"
ZONE_COLOR = "#bfe0bf"


def cell_color(model, c):
    if c in DECONTAMINATION_ZONES:
        return ZONE_COLOR
    if not in_house(c):
        return SIDEWALK_COLOR
    return LEVEL_COLORS[model.radiation.level(c)]


def draw_border(ax, a, b, border):
    if border["destroyed"]:
        return
    if border["type"] == WALL:
        color = "black" if border["damage"] == 0 else "#c05000"
    else:
        color = "#9cc4f0" if border["open"] else "#2a6fd0"
    if a[0] == b[0]:                                # one above the other
        ax.plot([a[0] - 0.5, a[0] + 0.5], [a[1] + 0.5] * 2, color=color, linewidth=4)
    else:
        ax.plot([a[0] + 0.5] * 2, [a[1] - 0.5, a[1] + 0.5], color=color, linewidth=4)


def draw(ax, model):
    ax.clear()
    for x in range(1, BOARD_W + 1):
        for y in range(1, BOARD_H + 1):
            ax.add_patch(plt.Rectangle((x - 0.5, y - 0.5), 1, 1, edgecolor="#cccccc",
                                       facecolor=cell_color(model, (x, y))))
    for (a, b), border in model.board.borders.items():
        draw_border(ax, a, b, border)
    for poi in model.pois.active:
        if poi["carrier"] is None:
            text = "V" if poi["revealed"] else "?"
            ax.text(*poi["pos"], text, ha="center", va="center", fontsize=14, weight="bold")
    for lq in model.liquidators():
        # 6 places inside the cell, so they do not cover each other
        x = lq.pos[0] - 0.3 + 0.3 * ((lq.number - 1) % 3)
        y = lq.pos[1] - 0.28 + 0.56 * ((lq.number - 1) // 3 % 2)
        color = "#b03090" if lq.carrying is not None else "#205080"
        ax.text(x, y, str(lq.number), ha="center", va="center", fontsize=9, color="white",
                bbox={"boxstyle": "circle", "facecolor": color, "edgecolor": "none"})
    title = f"Round {model.round} · rescued {model.rescued} · lost {model.lost}" \
            f" · damage {model.board.house_damage()}"
    if model.over:
        title += f" · {model.result} ({model.reason})"
    ax.set_title(title)
    ax.set_xlim(0.5, BOARD_W + 0.5)
    ax.set_ylim(BOARD_H + 0.5, 0.5)                 # row 1 at the top
    ax.set_xticks(range(1, BOARD_W + 1))
    ax.set_yticks(range(1, BOARD_H + 1))
    ax.set_aspect("equal")


def main():
    seed = int(sys.argv[1]) if len(sys.argv) > 1 else None
    model = RescueModel(rng=seed)
    fig, ax = plt.subplots(figsize=(10, 8))

    def next_turn(event):
        model.step()
        draw(ax, model)
        fig.canvas.draw_idle()

    fig.canvas.mpl_connect("key_press_event", next_turn)
    fig.canvas.mpl_connect("button_press_event", next_turn)
    draw(ax, model)
    plt.show()


if __name__ == "__main__":
    main()
