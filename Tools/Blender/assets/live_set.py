"""SURVIS live set (Docs/ModeLive.md 16): the TV-show hardware around the live arena. Props/LiveSet.fbx, static meshes,
one shared palette (the LED swatches glow a little through M_Cordon; LiveStage adds the bright flares and beams).

Tower     floodlight tower: concrete ballast with a REGEN stripe, a 7.5 m square truss mast, a head of 8 lamps aimed down
          at the stage (they face Blender +Y = Unity -Z, toward the camera side).
TVCam     studio camera on a pedestal: white REGEN body, cyan stripe, black lens aimed at the stage (Unity +Z), red tally.
Jib       camera crane: tripod, counterweights, a 6 m truss arm reaching toward the stage, a small camera at its tip.
Rail      4 m of dolly track (two rails on sleepers).
Barrier   REGEN crowd barrier, 2 m: white front panel, cyan band, steel top rail, foot plate on the crowd side (+Y).
Case      flight case (black, aluminium corners and lid line, cyan stencil bar); Case_Tall a rack case.
Par       floor par can on its yoke, tilted up toward the stage, white lens.
Screen    LED wall 7.2 x 4 m on two ground-support truss towers (the picture is drawn by Unity in front of the panel).
Speaker   two subs and a top cabinet, grill toward the camera.
Gate      the hordes' entry gate (at the arena's left / right): two posts striped red and white, a crossbar of red lamps.
Everything stands on Z = 0, origin at the bottom center.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import _props_lib as L  # noqa: E402
from _props_lib import K, V, xf  # noqa: E402

K.reset()


def bar(a, b, w, swatch, h=None):
    """A square bar from a to b (w x h section)."""
    a, b = V(a), V(b)
    d = b - a
    q = d.normalized().to_track_quat("Z", "Y")
    e = q.to_euler()
    return K.box((w, h or w, d.length), tuple((a + b) / 2), rot=tuple(math.degrees(x) for x in e), swatch=swatch)


def rod(a, b, r, swatch, seg=6):
    a, b = V(a), V(b)
    d = b - a
    e = d.normalized().to_track_quat("Z", "Y").to_euler()
    return K.cyl(r, d.length, tuple((a + b) / 2), rot=tuple(math.degrees(x) for x in e), swatch=swatch, segments=seg, smooth=False)


def truss(a, b, s=0.4, sw="truss_alu", step=0.55, chord=0.045, lace=0.022, up=(0, 0, 1)):
    """Square box truss from a to b: four chords and zig-zag lacing on every face."""
    a, b = V(a), V(b)
    d = b - a
    f = d.normalized()
    upv = V(up)
    if abs(f.dot(upv)) > 0.95:
        upv = V((0, 1, 0))
    u = f.cross(upv).normalized()
    w = f.cross(u).normalized()
    h = s / 2
    corners = [u * h + w * h, -u * h + w * h, -u * h - w * h, u * h - w * h]
    parts = [bar(a + c, b + c, chord, sw) for c in corners]
    n = max(1, int(d.length / step))
    for i in range(n):
        p0, p1 = a + d * (i / n), a + d * ((i + 1) / n)
        for k in range(4):
            c0, c1 = corners[k], corners[(k + 1) % 4]
            parts.append(bar(p0 + c0, p1 + c1, lace, sw) if i % 2 == 0 else bar(p0 + c1, p1 + c0, lace, sw))
    return parts


def lamp(loc, tilt, lens="led_white", body="metal_gun", size=(0.46, 0.3, 0.38)):
    """A lamp box whose lens faces +Y, tilted down by `tilt` degrees."""
    sx, sy, sz = size
    parts = [K.box((sx, sy, sz), (0, 0, 0), swatch=body, bevel=0.02),
             K.box((sx * 0.86, 0.03, sz * 0.8), (0, sy / 2 + 0.01, 0), swatch=lens),
             K.box((sx * 1.04, 0.1, 0.03), (0, sy / 2 + 0.04, sz / 2 + 0.005), swatch=body),  # barn-door visor
             K.box((0.04, 0.12, sz * 0.5), (-sx / 2 - 0.02, 0, 0), swatch="metal_dark"),
             K.box((0.04, 0.12, sz * 0.5), (sx / 2 + 0.02, 0, 0), swatch="metal_dark")]
    return L.move(parts, xf(loc, (-tilt, 0, 0)))


def tower():
    parts = [K.box((1.6, 1.6, 0.45), (0, 0, 0.225), swatch="concrete_light", bevel=0.03),
             K.box((1.63, 1.63, 0.09), (0, 0, 0.31), swatch="cyan_paint"),
             K.box((0.7, 0.7, 0.06), (0, 0, 0.48), swatch="metal_dark")]
    # red and white corner marks on the ballast (seen from above)
    for sx in (-1, 1):
        for sy in (-1, 1):
            parts.append(K.box((0.3, 0.3, 0.012), (sx * 0.62, sy * 0.62, 0.455), swatch="red_danger"))
    parts += truss((0, 0, 0.5), (0, 0, 7.6), s=0.42, step=0.6)
    # the head: a service platform, a frame, 2 x 4 lamps aimed down at the stage
    parts += [K.box((2.6, 0.9, 0.05), (0, 0.15, 7.45), swatch="metal_dark"),
              K.box((2.9, 0.1, 0.1), (0, 0.0, 7.75), swatch="metal_gun"),
              K.box((2.9, 0.1, 0.1), (0, 0.0, 8.35), swatch="metal_gun"),
              K.box((0.1, 0.1, 0.7), (-1.45, 0.0, 8.05), swatch="metal_gun"),
              K.box((0.1, 0.1, 0.7), (1.45, 0.0, 8.05), swatch="metal_gun"),
              K.box((0.5, 0.5, 0.12), (0, -0.05, 7.66), swatch="metal_gun")]
    for row, z in enumerate((7.88, 8.32)):
        for x in (-1.05, -0.35, 0.35, 1.05):
            parts += lamp((x, 0.2, z), 38 + row * 6)
    # railing of the platform
    parts += [bar((-1.3, 0.6, 7.5), (1.3, 0.6, 7.5), 0.03, "steel"), bar((-1.3, 0.6, 7.95), (1.3, 0.6, 7.95), 0.03, "steel")]
    return L.finish("Tower", parts, origin="bottom", ao=0.35, grime=0.12, grime_height=0.6, seed=21)


def pedestal_camera(scale=1.0):
    parts = []
    for k in range(3):
        a = math.radians(90 + k * 120)
        tip = V((math.cos(a) * 0.48, math.sin(a) * 0.48, 0.1))
        parts += [bar((0, 0, 0.16), tip, 0.07, "metal_gun", 0.05), K.cyl(0.06, 0.05, tuple(tip + V((0, 0, -0.04))), rot=(0, 90, 0), swatch="rubber_black")]
    parts += [K.cyl(0.09, 0.1, (0, 0, 0.16), swatch="metal_dark"),
              K.cyl(0.065, 1.1, (0, 0, 0.75), swatch="metal_gun", segments=8),
              K.cyl(0.11, 0.1, (0, 0, 1.3), swatch="metal_dark"),
              K.box((0.22, 0.24, 0.12), (0, 0, 1.4), swatch="metal_gun"),
              # body: white REGEN shell, a cyan stripe along each side
              K.box((0.28, 0.62, 0.32), (0, 0.02, 1.62), swatch="regen_white", bevel=0.03),
              K.box((0.29, 0.5, 0.045), (0, 0.02, 1.6), swatch="cyan"),
              K.box((0.2, 0.4, 0.03), (0, 0.04, 1.795), swatch="regen_grey"),
              # lens toward the stage (-Y in Blender = +Z in Unity)
              K.cyl(0.1, 0.36, (0, -0.42, 1.6), rot=(90, 0, 0), swatch="metal_gun", segments=10),
              K.cyl(0.085, 0.02, (0, -0.61, 1.6), rot=(90, 0, 0), swatch="glass_dark", segments=10),
              K.box((0.26, 0.12, 0.2), (0, -0.62, 1.6), swatch="rubber_black"),
              # viewfinder and its hood at the back
              K.box((0.22, 0.16, 0.15), (0, 0.32, 1.86), swatch="g15"),
              K.box((0.18, 0.02, 0.12), (0, 0.405, 1.86), swatch="led_white"),
              # tally light on top, at the front
              K.box((0.09, 0.05, 0.05), (0, -0.2, 1.81), swatch="led_red")]
    for sx in (-1, 1):
        parts.append(bar((sx * 0.12, 0.15, 1.42), (sx * 0.2, 0.75, 1.22), 0.035, "rubber_black"))
    return parts


def tv_cam():
    return L.finish("TVCam", pedestal_camera(), origin="bottom", ao=0.4, grime=0.1, seed=22)


def jib():
    parts = []
    for k in range(3):
        a = math.radians(90 + k * 120)
        parts.append(bar((0, 0, 1.35), (math.cos(a) * 0.85, math.sin(a) * 0.85, 0.0), 0.06, "metal_gun"))
    parts += [K.cyl(0.12, 0.25, (0, 0, 1.45), swatch="metal_dark"),
              K.box((0.3, 0.4, 0.2), (0, 0, 1.65), swatch="metal_gun")]
    # the arm: back end with weights, front end over the stage (-Y)
    back, front = V((0, 1.7, 1.55)), V((0, -4.4, 2.45))
    parts += truss(back, front, s=0.22, step=0.5, chord=0.03, lace=0.016, up=(1, 0, 0))
    for i in range(3):
        parts.append(K.box((0.42, 0.22, 0.42), (0, 1.75 + i * 0.24, 1.35), swatch="metal_gun", bevel=0.02))
    tip = front + V((0, -0.1, -0.35))
    parts += [bar(front, tip, 0.05, "metal_dark"),
              K.box((0.2, 0.42, 0.24), tuple(tip + V((0, -0.05, -0.12))), swatch="regen_white", bevel=0.02),
              K.box((0.21, 0.34, 0.04), tuple(tip + V((0, -0.05, -0.13))), swatch="cyan"),
              K.cyl(0.075, 0.24, tuple(tip + V((0, -0.36, -0.14))), rot=(90, 0, 0), swatch="metal_gun", segments=8),
              K.box((0.07, 0.04, 0.04), tuple(tip + V((0, -0.12, 0.02))), swatch="led_red")]
    return L.finish("Jib", parts, origin="bottom", ao=0.35, grime=0.1, seed=23)


def rail():
    parts = []
    for x in (-0.32, 0.32):
        parts.append(K.box((0.05, 4.0, 0.06), (x, 0, 0.09), swatch="metal_worn"))
    for i in range(8):
        y = -1.75 + i * 0.5
        parts.append(K.box((0.86, 0.12, 0.06), (0, y, 0.03), swatch="rubber_black"))
    return L.finish("Rail", parts, origin="bottom", ao=0.3, grime=0.1, seed=24)


def barrier():
    parts = [K.box((2.0, 0.06, 1.0), (0, -0.05, 0.6), rot=(-7, 0, 0), swatch="regen_white", bevel=0.01),
             K.box((2.02, 0.07, 0.13), (0, -0.02, 0.86), rot=(-7, 0, 0), swatch="cyan_paint"),
             K.box((0.56, 0.075, 0.16), (0, -0.04, 0.55), rot=(-7, 0, 0), swatch="g15"),
             rod((-1.0, -0.12, 1.14), (1.0, -0.12, 1.14), 0.04, "regen_grey", seg=6),
             K.box((2.0, 0.85, 0.04), (0, 0.42, 0.02), swatch="metal_dark"),
             K.box((2.0, 0.06, 0.12), (0, 0.0, 0.08), swatch="regen_grey")]
    for sx in (-0.95, 0.95):
        parts += [bar((sx, -0.1, 1.12), (sx, 0.8, 0.04), 0.05, "regen_grey"),
                  bar((sx, -0.02, 0.1), (sx, -0.12, 1.12), 0.05, "regen_grey")]
    return L.finish("Barrier", parts, origin="bottom", ao=0.4, grime=0.2, seed=25)


def case(name, size, seed):
    sx, sy, sz = size
    parts = [K.box((sx, sy, sz), (0, 0, sz / 2 + 0.06), swatch="case_black", bevel=0.015),
             K.box((sx + 0.012, sy + 0.012, 0.035), (0, 0, sz * 0.78 + 0.06), swatch="truss_alu"),
             K.box((sx * 0.55, 0.1, 0.006), (0, 0, sz + 0.063), swatch="cyan_paint"),
             K.box((sx * 0.3, 0.06, 0.006), (-sx * 0.12, 0.13, sz + 0.063), swatch="regen_white")]
    for cx in (-1, 1):
        for cy in (-1, 1):
            for cz in (0.06, sz + 0.06):
                parts.append(K.box((0.08, 0.08, 0.08), (cx * (sx / 2 - 0.03), cy * (sy / 2 - 0.03), cz + (0.03 if cz < 0.1 else -0.03)), swatch="truss_alu"))
            parts.append(K.cyl(0.035, 0.06, (cx * (sx / 2 - 0.12), cy * (sy / 2 - 0.12), 0.03), swatch="rubber_black", segments=6))
    for cx in (-1, 1):
        parts.append(K.box((0.03, 0.2, 0.05), (cx * (sx / 2 + 0.015), 0, sz * 0.55 + 0.06), swatch="metal_gun"))
    return L.finish(name, parts, origin="bottom", ao=0.4, grime=0.12, seed=seed)


def par():
    d = V((0, -math.cos(math.radians(32)), math.sin(math.radians(32))))
    c = V((0, 0, 0.3))
    e = d.to_track_quat("Z", "Y").to_euler()
    rot = tuple(math.degrees(x) for x in e)
    parts = [K.box((0.36, 0.2, 0.04), (0, 0.02, 0.02), swatch="metal_dark"),
             K.box((0.03, 0.06, 0.3), (-0.17, 0, 0.17), swatch="metal_gun"),
             K.box((0.03, 0.06, 0.3), (0.17, 0, 0.17), swatch="metal_gun"),
             K.cyl(0.14, 0.34, tuple(c), rot=rot, swatch="metal_gun", segments=10),
             K.cyl(0.12, 0.02, tuple(c + d * 0.175), rot=rot, swatch="led_white", segments=10)]
    return L.finish("Par", parts, origin="bottom", ao=0.3, grime=0.05, seed=26)


def screen():
    parts = []
    for x in (-3.85, 3.85):
        parts += [K.box((1.0, 1.0, 0.12), (x, 0, 0.06), swatch="metal_dark")]
        parts += truss((x, 0, 0.12), (x, 0, 5.4), s=0.32, step=0.5)
    parts += truss((-4.05, 0, 5.4), (4.05, 0, 5.4), s=0.32, step=0.55)
    # the LED panel, its bezel, the rigging that holds it
    parts += [K.box((7.3, 0.18, 4.1), (0, 0.02, 3.05), swatch="g15"),
              K.box((7.1, 0.02, 3.9), (0, 0.12, 3.05), swatch="screen_black"),
              K.box((7.3, 0.2, 0.08), (0, 0.02, 0.98), swatch="cyan"),
              bar((-2.5, 0, 5.22), (-2.5, 0, 5.1), 0.05, "steel"),
              bar((2.5, 0, 5.22), (2.5, 0, 5.1), 0.05, "steel")]
    return L.finish("Screen", parts, origin="bottom", ao=0.3, grime=0.08, seed=27)


def speaker():
    parts = []
    for i in range(2):
        parts += [K.box((0.9, 0.72, 0.58), (0, 0, 0.29 + i * 0.59), swatch="case_black", bevel=0.015),
                  K.box((0.8, 0.02, 0.48), (0, 0.365, 0.29 + i * 0.59), swatch="g25")]
    parts += [K.box((0.86, 0.5, 0.36), (0, 0.04, 1.36), swatch="case_black", bevel=0.015),
              K.box((0.76, 0.02, 0.28), (0, 0.295, 1.36), swatch="g25"),
              K.box((0.1, 0.03, 0.03), (0.32, 0.31, 1.18), swatch="led_cyan")]
    return L.finish("Speaker", parts, origin="bottom", ao=0.45, grime=0.1, seed=28)


def gate():
    parts = []
    for y in (-1.7, 1.7):
        parts.append(K.box((0.7, 0.7, 0.25), (0, y, 0.125), swatch="concrete_light", bevel=0.02))
        # red and white bands up the post
        for i in range(7):
            parts.append(K.box((0.26, 0.26, 0.44), (0, y, 0.47 + i * 0.44), swatch="red_danger" if i % 2 == 0 else "regen_white"))
    parts += [K.box((0.34, 3.8, 0.3), (0, 0, 3.4), swatch="regen_grey", bevel=0.02),
              K.box((0.36, 3.6, 0.08), (0, 0, 3.25), swatch="cyan_paint")]
    for y in (-1.1, -0.37, 0.37, 1.1):
        parts += [K.box((0.3, 0.3, 0.14), (0, y, 3.62), swatch="metal_gun"),
                  K.box((0.24, 0.24, 0.03), (0, y, 3.7), swatch="led_red")]
    return L.finish("Gate", parts, origin="bottom", ao=0.35, grime=0.2, grime_height=0.8, seed=29)


objs = [tower(), tv_cam(), jib(), rail(), barrier(), case("Case", (0.9, 0.6, 0.62), 30), case("Case_Tall", (0.62, 0.62, 1.05), 31),
        par(), screen(), speaker(), gate()]
budgets = {"Tower": 4000, "TVCam": 900, "Jib": 2500, "Rail": 300, "Barrier": 500, "Case": 900, "Case_Tall": 900, "Par": 300,
           "Screen": 6000, "Speaker": 300, "Gate": 600}
for o in objs:
    L.report(o, budgets.get(o.name, 1500))
K.export_fbx(objs, "Props/LiveSet", animated=False)
L.sheet("live_set_close", objs, cols=4, views=((20, 58), (200, 58)))
L.game_view("live_set_game", objs[1:8], spacing=2.2, cols=7)
