"""Le Patron: Konrad Vell, CEO of REGEN, the live mode's boss (Docs/ModeLive.md 3, 14-16).

A rich, powerful, slightly megalomaniac TV villain: a tailored midnight-blue suit, white shirt and GOLD tie (gold = the
show), slicked-back dark hair with silver temples, gold-rimmed smoked glasses, a gold watch and a gold-plated pistol in
the left hand. Over the suit, the REGEN prototype exoskeleton (white plates like his army REGEN-SEC, gold trims because
he is the boss, cyan REGEN lights): a power pack between the shoulder blades, two big shoulder plates, a spine column, a
belt with hip actuators, leg and arm struts, and a heavy power gauntlet on the right fist.
Read from the top-down live camera (he is big on screen): two white-and-gold shoulder plates around a dark head, the
white pack with its cyan slot between them, the white gauntlet on the right, the gold pistol on the left.

Surfaces: one swatch per surface (no per-face patterns), and every face of a swatch samples the SAME window of it (no
random window per face): the variety comes from the shapes and the baked AO.

Built at human scale (1.95 m + exo); the Unity builder scales the model (PrototypeBuilder.Patron.cs).
Clips (same names as the Boucher, the solo boss, so the boss AI drives him unchanged): Walk (confident exo stride, loop),
Idle (surveys his show), Attack (gauntlet slam into the floor), Windup (0.75 s: neck crack, crouch, pack flares), Charge
(loop: shoulder-first rush behind the right shoulder plate), Special (0.6 s: fires the gold pistol in the air, the pack
pulses). Feet are planted by IK (no sliding).
Extra bone: Pack (child of Chest) carries the power pack, so it can flare (scale) in Windup / Special.
"""
import math
import os
import random
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, ".."))
sys.path.insert(0, HERE)
import _souche_lib as S  # noqa: E402
import _passeur_lib as L  # noqa: E402

K = S.K
V = K.Vector
Matrix = K.Matrix

# One window per swatch (deterministic), never a random window per face: no patchwork on the big model.
_cell_uv = K.cell_uv
K.cell_uv = lambda index, rnd: _cell_uv(index, random.Random(index * 7919 + 13))

K.reset()
H = 1.95
skel = K.humanoid(height=H, bulk=1.2, hunch=0.0, arm=1.02, leg=1.0, head=0.92, shoulders=1.18, belly=0.12,
                  hips=1.0, arms_out=18, limb=1.06)
J = {n: p for n, (p, r) in skel.joints.items()}
SC = H / 1.75


def rad(name, rx, ry=None):
    skel.joints[name][1] = (rx, rx if ry is None else ry)


def radius(name):
    return skel.joints[name][1]


# a tailored V: broad chest, a narrower waist; strong neck; big fists (readability)
rx, ry = radius("chest")
rad("chest", rx * 1.04, ry * 1.02)
rx, ry = radius("waist")
rad("waist", rx * 0.92, ry * 0.92)
rx, ry = radius("neck")
rad("neck", rx * 1.15, ry * 1.1)
for sd in ("L", "R"):
    rx, ry = radius("hand." + sd)
    rad("hand." + sd, rx * 1.12, ry * 1.25)
    rx, ry = radius("fingers." + sd)
    rad("fingers." + sd, rx * 1.1, ry * 1.25)

# the Pack: an aux bone at the base of the power pack (disconnected segment, reparented to Chest)
BACK_Y = J["uchest"].y + radius("uchest")[1]
pack_a = V((0, BACK_Y + 0.02, J["chest"].z - 0.02))
skel.joint("pack_a", pack_a, 0.03).joint("pack_b", pack_a + V((0, 0.04, 0.3)), 0.03)
skel.seg("pack_a", "pack_b", "Pack")
AUX = ("Pack",)

TRUNK = ["pelvis", "waist", "spine", "chest", "uchest"]


def trunk_axis_y(z):
    pts = sorted((J[n].z, J[n].y) for n in TRUNK)
    if z <= pts[0][0]:
        return pts[0][1]
    for (z0, y0), (z1, y1) in zip(pts, pts[1:]):
        if z <= z1:
            return y0 + (y1 - y0) * (z - z0) / (z1 - z0)
    return pts[-1][1]


def side_x(s):
    return 1.0 if s == "L" else -1.0


def frame_on(a, b, side):
    """(x, y, z): z along a->b, x as close as possible to `side`."""
    z = (V(b) - V(a)).normalized()
    sd = V(side)
    x = sd - z * sd.dot(z)
    if x.length < 1e-6:
        x = z.orthogonal()
    x.normalize()
    return x, z.cross(x), z


def placed(part, origin, x, y, z):
    return L.xform(part, L.frame_matrix(V(origin), x, y, z))


def bar(a, b, w, d, swatch, bone, side=(1, 0, 0), bevel=0.0, taper=None):
    """A box from a to b (w along `side`, d across)."""
    a, b = V(a), V(b)
    x, y, z = frame_on(a, b, side)
    p = K.box((w, d, (b - a).length), swatch=swatch, bone=bone, bevel=bevel, taper=taper)
    return placed(p, (a + b) / 2, x, y, z)


def disc(center, axis, r, depth, swatch, bone, segments=12, r2=None, smooth=True):
    x, y, z = L.basis(axis)
    p = K.cyl(r, depth, swatch=swatch, bone=bone, segments=segments, radius2=r2, smooth=smooth)
    return placed(p, center, x, y, z)


SEGS_ALL = None  # set inside the build (aux bones excluded)


# =============================================================================================
# Body: skin, suit, shirt and tie (painted), our own neck and head
# =============================================================================================
V_TOP = J["uchest"].z + 0.07          # the jacket's V opens at the collar...
V_BOT = J["spine"].z - 0.02           # ...and closes above the belt
BELT_Z = (J["waist"].z + J["pelvis"].z) / 2 + 0.03


def v_half(z):
    """Half width of the jacket's opening (shirt + tie) at height z, on the front."""
    if z < V_BOT or z > V_TOP + 0.05:
        return -1.0
    k = (z - V_BOT) / (V_TOP - V_BOT)
    return 0.012 + 0.105 * SC * min(1.0, k) ** 1.15


def tie_half(z):
    if z < V_BOT + 0.02:
        return -1.0
    k = (z - V_BOT) / (V_TOP - V_BOT)
    return 0.026 * SC - 0.008 * SC * min(1.0, k)


def front_y(TB, x, z, push=0.0):
    """Front surface of the trunk at (x, z), pushed out toward -Y; averaged over a small cross so the body's
    facets don't make the garment jagged."""
    ys = []
    for dx, dz in ((0, 0), (0.018, 0), (-0.018, 0), (0, 0.018), (0, -0.018)):
        ys.append(surface(TB, V((x + dx, trunk_axis_y(z + dz), z + dz)), (0, -1, 0), 0.0).y)
    return V((x, sum(ys) / len(ys) - push, z))


def sheet(fn, nu, nv, thick, swatch, nd=(0, -1, 0), bone=None):
    """A thin plate: fn(u, v) -> point, extruded +/- thick/2 along ONE direction `nd` (clean, unlike slab's
    finite-difference normals on a raycast surface). Closed by walls."""
    nd = V(nd).normalized()
    P = [[V(fn(i / nu, j / nv)) for j in range(nv + 1)] for i in range(nu + 1)]
    verts, F, B = [], {}, {}
    for i in range(nu + 1):
        for j in range(nv + 1):
            F[i, j] = len(verts)
            verts.append(P[i][j] + nd * thick * 0.5)
            B[i, j] = len(verts)
            verts.append(P[i][j] - nd * thick * 0.5)
    faces = []
    for i in range(nu):
        for j in range(nv):
            faces.append([F[i, j], F[i + 1, j], F[i + 1, j + 1], F[i, j + 1]])
            faces.append([B[i, j + 1], B[i + 1, j + 1], B[i + 1, j], B[i, j]])
        for j in (0, nv):
            faces.append([F[i, j], B[i, j], B[i + 1, j], F[i + 1, j]])
    for i in (0, nu):
        for j in range(nv):
            faces.append([F[i, j], F[i, j + 1], B[i, j + 1], B[i, j]])
    return L.recalc(K.Part(verts, faces, swatch, bone, True))


def plastron(TB):
    """The jacket's opening: the white shirt V, the gold tie on it, and the two navy lapels rolled along its edges
    (geometry, not paint: painting the coarse body made a chevron mosaic). They follow the body weights."""
    parts = []

    def shirt(u, v):
        z = V_BOT + (V_TOP - V_BOT) * v
        x = (2 * u - 1) * v_half(z)
        return front_y(TB, x, z, 0.013)
    parts.append(sheet(shirt, 6, 10, 0.004, "g85"))

    def tie(u, v):
        z = V_BOT + 0.005 + (V_TOP - 0.035 - V_BOT - 0.005) * v
        w = tie_half(z) * (0.35 + 0.65 * min(1.0, v * 5))     # a point at the bottom
        return front_y(TB, (2 * u - 1) * w, z, 0.02)
    parts.append(sheet(tie, 2, 10, 0.005, "gold"))
    for sd in (1, -1):
        def lapel(u, v, sd=sd):
            z = V_BOT - 0.01 + (V_TOP + 0.03 - V_BOT + 0.01) * v
            w = (0.026 + 0.03 * v) * SC
            x = sd * (max(0.0, v_half(z)) + u * w)
            return front_y(TB, x, z, 0.024 - 0.01 * u)
        parts.append(sheet(lapel, 3, 10, 0.008, "coat_navy"))
    return parts


def jacket_skirt(HB, side):
    """Half of the jacket's skirt (below the belt to the crotch): open at the front, a vent at the back, it
    follows its thigh more and more toward the hem (Hips -> UpperLeg weights), so the legs never cut through."""
    sx = side_x(side)
    z_top, z_bot = BELT_Z - 0.02, J["hip.L"].z - 0.12
    cy = trunk_axis_y(z_top)

    def fn(u, v):
        a = math.radians(24 + (176 - 24) * u)
        z = z_top + (z_bot - z_top) * v
        d = V((sx * math.sin(a), -math.cos(a), 0))
        axis = V((0, cy, z))
        rx_, ry_ = 0.215 * SC + 0.05 * v, 0.165 * SC + 0.035 * v
        ell = axis + V((d.x * rx_, d.y * ry_, 0))
        hit = surface(HB, axis, d, 0.0)
        if (hit - axis).length > (ell - axis).length - 0.012:
            ell = hit + d * 0.012
        return ell + d * (0.01 + 0.035 * v ** 1.4)
    p = L.slab(fn, 9, 4, 0.012, swatch="coat_navy")

    def w(co):
        v = max(0.0, min(1.0, (z_top - co.z) / (z_top - z_bot)))
        wl = 0.85 * L.ease(min(1.0, v * 1.2))
        return {"Hips": 1 - wl, "UpperLeg." + side: wl}
    return L.weighted(p, w)


def paint(c, s, bone, t):
    return None


OUTFIT = {"Chest": "coat_navy", "Spine": "coat_navy", "Shoulder": "coat_navy", "Hips": "coat_navy",
          "UpperArm": "coat_navy", "LowerArm": [(0.84, "coat_navy"), (1.0, "g85")], "Hand": "skin_light",
          "UpperLeg": "coat_navy", "LowerLeg": [(0.8, "coat_navy"), (1.0, "leather_black")], "Foot": "leather_black",
          "Neck": "skin_light", "Head": "skin_light"}

HC = J["skull"] + V((0, 0.004, 0.004))   # cranium center
KH = 1.01                                # head scale vs the Passeur's head (same kit proportions here)


def head_shape(i, n_up, n_down, th):
    """Loft: a cranium dome above the equator, a strong square jaw below. th = 0 front (-Y)."""
    st, ct = math.sin(th), math.cos(th)
    if i <= n_up:
        phi = (math.pi / 2) * i / n_up
        r = math.sin(phi)
        z = HC.z + 0.104 * KH * math.cos(phi)
        ry = (0.103 if ct > 0 else 0.1) * KH
        return V((0.087 * KH * r * st, HC.y - ry * r * ct, z))
    h = (i - n_up) / n_down
    yc = HC.y - 0.032 * KH * h
    z = HC.z - 0.122 * KH * h ** 1.05
    rx = 0.087 * KH * (1 - 0.3 * h ** 3)
    ryf = (0.103 - 0.03 * h ** 1.6) * KH
    ryb = 0.1 * KH * (1 - 0.72 * h ** 1.3)
    return V((rx * st, yc - (ryf if ct > 0 else ryb) * ct, z))


def head_mesh(segs=18, n_up=6, n_down=6):
    verts = [V((HC.x, HC.y, HC.z + 0.104 * KH))]
    rows = [[0]]
    for i in range(1, n_up + n_down + 1):
        row = []
        for j in range(segs):
            row.append(len(verts))
            verts.append(head_shape(i, n_up, n_down, math.tau * j / segs))
        rows.append(row)
    chin = sum((verts[k] for k in rows[-1]), V()) / segs
    verts.append(chin + V((0, 0, -0.004)))
    rows.append([len(verts) - 1])
    faces = []
    for i in range(len(rows) - 1):
        a, b = rows[i], rows[i + 1]
        if len(a) == 1:
            for j in range(segs):
                faces.append([a[0], b[j], b[(j + 1) % segs]])
        elif len(b) == 1:
            for j in range(segs):
                faces.append([a[j], b[0], a[(j + 1) % segs]])
        else:
            for j in range(segs):
                j2 = (j + 1) % segs
                faces.append([a[j], b[j], b[j2], a[j2]])
    p = L.recalc(K.Part(verts, faces, "skin_light", "Head", smooth=True))
    cs = [sum((p.verts[i] for i in f), V()) / len(f) for f in p.faces]
    return L.drop_faces(p, lambda i: not (cs[i].z < HC.z - 0.06 * KH and cs[i].y > HC.y - 0.01 * KH))


def hz(dz):
    return HC.z + dz * KH


def hairline_z(c):
    """Slicked back, a mature hairline (a little higher at the front than the Passeur's)."""
    th = math.atan2(c.x, -(c.y - HC.y))
    f = (1 - math.cos(th)) / 2
    xs = [0, 0.22, 0.45, 0.7, 1.0]
    zs = [0.05, 0.036, 0.008, -0.04, -0.078]
    for k in range(len(xs) - 1):
        if f <= xs[k + 1]:
            u = (f - xs[k]) / (xs[k + 1] - xs[k])
            return hz(zs[k] + (zs[k + 1] - zs[k]) * u)
    return hz(zs[-1])


def head_parts():
    parts = []
    head = head_mesh()
    parts.append(head)
    hb = L.Body(head, skel)

    def sel(c, n, bone):
        return c.z > hairline_z(c) + 0.004

    def off(pv):
        # combed back: volume at the front top, flat on the sides and the nape
        front = max(0.0, -(pv.y - HC.y) / (0.1 * KH))
        top = max(0.0, (pv.z - hz(0.03)) / (0.08 * KH))
        return 0.005 + 0.026 * min(1.0, front) * min(1.0, top) + 0.006 * min(1.0, top)
    hair = hb.shell(sel, off, "hair_dark", bone="Head", sink=0.003, smooth=True)

    def silver(c, s):
        # silver temples: the sides under the part line, one region per side
        if abs(c.x) > 0.062 * KH and c.z < hz(0.05):
            return "hair_grey"
        return None
    L.recolor(hair, silver)
    parts.append(hair)
    # nose, brows (frowning), the mouth (a thin smirk), ears
    n = [(0, -0.087, 0.012), (0, -0.12, -0.03), (0.018, -0.1, -0.038), (-0.018, -0.1, -0.038), (0, -0.106, -0.043),
         (0.012, -0.084, -0.01), (-0.012, -0.084, -0.01), (0, -0.082, -0.04), (0.008, -0.095, 0.002), (-0.008, -0.095, 0.002)]
    parts.append(L.hull([V((x * KH, HC.y + y * KH, hz(z))) for x, y, z in n], swatch="skin_light", bone="Head"))
    for s in (1, -1):
        parts.append(K.box((0.036 * KH, 0.012 * KH, 0.01 * KH), loc=(0.034 * s * KH, HC.y - 0.1 * KH, hz(0.024)),
                           rot=(0, 12 * s, 0), swatch="hair_dark", bone="Head", bevel=0.002))
        parts.append(K.ball(0.021 * KH, (0.087 * s * KH, HC.y + 0.006 * KH, hz(-0.02)), scale=(0.55, 1.05, 1.5),
                            swatch="skin_light", bone="Head", segments=8, rings=5))
    parts.append(K.box((0.034 * KH, 0.008 * KH, 0.006 * KH), loc=(0.004 * KH, HC.y - 0.104 * KH, hz(-0.064)),
                       rot=(0, -6, 0), swatch="lips", bone="Head", bevel=0.002))
    # gold-rimmed smoked glasses: two lenses, a gold brow bar, gold temples back to the ears
    for s in (1, -1):
        parts.append(K.box((0.04 * KH, 0.008 * KH, 0.025 * KH), loc=(0.033 * s * KH, HC.y - 0.105 * KH, hz(0.002)),
                           rot=(0, 0, -9 * s), swatch="screen_black", bone="Head", bevel=0.004))
        parts.append(K.box((0.006 * KH, 0.1 * KH, 0.006 * KH), loc=(0.091 * s * KH, HC.y - 0.05 * KH, hz(0.012)),
                           rot=(0, 0, 4 * s), swatch="gold", bone="Head"))
    parts.append(K.box((0.112 * KH, 0.009 * KH, 0.007 * KH), loc=(0, HC.y - 0.109 * KH, hz(0.016)),
                       swatch="gold", bone="Head", bevel=0.002))
    # the earpiece (right ear) with its cyan diode
    parts.append(K.ball(0.011 * KH, (-0.094 * KH, HC.y - 0.002 * KH, hz(-0.02)), swatch="rubber_black", bone="Head",
                        segments=8, rings=4))
    parts.append(K.ball(0.004 * KH, (-0.103 * KH, HC.y - 0.002 * KH, hz(-0.018)), swatch="cyan", bone="Head",
                        segments=6, rings=3))
    return parts


def neck_parts():
    """Our neck (Chest -> Neck -> Head weights by height), the shirt collar, the jacket collar, the tie knot."""
    parts = []
    base = V((0, trunk_axis_y(J["uchest"].z) + 0.01, J["uchest"].z))
    top = V((0, HC.y + 0.02 * KH, hz(-0.07)))
    pts = [base, base.lerp(top, 0.35), base.lerp(top, 0.7), top]
    r = radius("neck")[0] * 1.02
    nk = L.tube(pts, [r * 1.3, r, r * 0.98, r * 0.95], sides=12, swatch="skin_light")
    z0, z1 = J["neck"].z - 0.02, J["head"].z

    def w(co):
        if co.z < z0:
            return {"Chest": 1.0}
        if co.z < z1:
            k = (co.z - z0) / (z1 - z0)
            return {"Chest": 1 - k, "Neck": k}
        return {"Neck": 0.4, "Head": 0.6}
    parts.append(L.weighted(nk, w))
    # collars: the shirt's (white, standing) and the jacket's (navy, folded, open at the front)
    cz = J["neck"].z - 0.025
    ccen = V((0, trunk_axis_y(cz) + 0.006, cz))
    axis = V((0, -0.12, 1)).normalized()
    parts.append(L.ring(ccen, axis, r * 1.12, (0.012, 0.03), segs=16, sides=4, arc=(-150, 150), ref=V((0, 1, 0)),
                        swatch="g85", bone="Chest"))
    parts.append(L.ring(ccen + V((0, 0.012, -0.03)), V((0, -0.3, 1)).normalized(), r * 1.5, (0.02, 0.035), segs=16,
                        sides=4, arc=(-125, 125), ref=V((0, 1, 0)), swatch="coat_navy", bone="Chest"))
    front_y = trunk_axis_y(cz) - r * 1.12
    parts.append(K.box((0.034 * SC, 0.024, 0.032 * SC), loc=(0, front_y - 0.004, cz - 0.016), rot=(-10, 0, 0),
                       swatch="gold", bone="Chest", bevel=0.006, taper=(1.25, 1.0)))
    return parts


# =============================================================================================
# Exoskeleton (REGEN prototype) + the suit's extras
# =============================================================================================

def surface(body, target, outward, push=0.0):
    loc, nrm = body.hit(target, outward, far=0.7)
    return loc + V(outward).normalized() * push


def band(body, a, b, t, height, push, swatch, bone, n=20, thick=0.02):
    """A band hugging the body around the a->b axis at parameter t (belts, straps around a limb)."""
    a, b = V(a), V(b)
    ax = (b - a).normalized()
    c = a.lerp(b, t)
    e1 = (V((1, 0, 0)) - ax * ax.x).normalized() if abs(ax.x) < 0.9 else (V((0, 1, 0)) - ax * ax.y).normalized()
    e2 = ax.cross(e1)
    ring_pts = []
    for i in range(n):
        th = math.tau * i / n
        d = e1 * math.cos(th) + e2 * math.sin(th)
        ring_pts.append(surface(body, c, d, push) - c)
    verts, faces = [], []
    for i in range(n):
        p = ring_pts[i]
        d = p.normalized()
        for sh, so in ((-height / 2, 0.0), (height / 2, 0.0), (height / 2, thick), (-height / 2, thick)):
            verts.append(c + p + d * so + ax * sh)
    for i in range(n):
        i2 = (i + 1) % n
        for k in range(4):
            k2 = (k + 1) % 4
            faces.append([i * 4 + k, i2 * 4 + k, i2 * 4 + k2, i * 4 + k2])
    return L.recalc(K.Part(verts, faces, swatch, bone, False))


def exo_trunk(body):
    parts = []
    # belt: a metal band with a gold buckle plate
    bz = BELT_Z
    a = V((0, trunk_axis_y(bz), bz - 0.1))
    b = V((0, trunk_axis_y(bz), bz + 0.1))
    parts.append(band(body, a, b, 0.5, 0.075, 0.006, "metal_dark", "Hips", n=24, thick=0.026))
    front = surface(body, V((0, trunk_axis_y(bz), bz)), (0, -1, 0), 0.03)
    parts.append(K.box((0.12 * SC, 0.022, 0.07), loc=front, swatch="gold", bone="Hips", bevel=0.008))
    parts.append(K.box((0.05 * SC, 0.012, 0.02), loc=front + V((0, -0.012, 0)), swatch="cyan", bone="Hips"))
    # hip actuators (on the belt, over each hip joint)
    for sd in ("L", "R"):
        s = side_x(sd)
        hp = J["hip." + sd]
        o = surface(body, V((hp.x * 0.5, hp.y, hp.z + 0.02)), (s, 0, 0), 0.035)
        parts.append(disc(o, (s, 0, 0), 0.085 * SC, 0.06, "metal_gun", "Hips", segments=14))
        parts.append(disc(o + V((s * 0.033, 0, 0)), (s, 0, 0), 0.05 * SC, 0.02, "gold", "Hips", segments=14))
        parts.append(disc(o + V((s * 0.045, 0, 0)), (s, 0, 0), 0.018 * SC, 0.012, "cyan", "Hips", segments=8))
    # spine column: vertebra blocks on the back, rods on both sides
    zs = [J["pelvis"].z + 0.04 + (J["uchest"].z + 0.02 - J["pelvis"].z - 0.04) * k / 6 for k in range(7)]
    rods = {1: [], -1: []}
    for i, z in enumerate(zs):
        p = surface(body, V((0, trunk_axis_y(z), z)), (0, 1, 0), 0.03)
        bone = "Hips" if z < J["waist"].z else ("Spine" if z < J["chest"].z else "Chest")
        parts.append(K.box((0.085 * SC, 0.045, 0.055), loc=p, swatch="metal_dark", bone=bone, bevel=0.01))
        for s in (1, -1):
            rods[s].append(surface(body, V((0.07 * s * SC, trunk_axis_y(z), z)), (0.25 * s, 1, 0), 0.022))
    for s in (1, -1):
        parts.append(L.tube(rods[s], 0.014 * SC, sides=6, swatch="metal_gun", bone=None))
    # harness: two black straps down the front, framing the shirt (the "gilet pare-balles" of the bible)
    for s in (1, -1):
        pts = []
        for k in range(7):
            z = V_TOP + 0.02 - (V_TOP + 0.02 - bz - 0.03) * k / 6
            x = s * (0.172 * SC - 0.02 * k / 6)
            pts.append(surface(body, V((x, trunk_axis_y(z), z)), (0, -1, 0), 0.012))
        # over the shoulder, toward the pack
        top = surface(body, V((0.14 * s * SC, trunk_axis_y(J["uchest"].z), J["uchest"].z + 0.06)), (0, 0, 1), 0.012)
        pts.insert(0, top)
        parts.append(L.tube(pts, 0.032 * SC, sides=4, swatch="strap_black", bone=None, squash=0.3, ref=V((1, 0, 0))))
    # gold pocket square on the left breast
    pk = surface(body, V((0.12 * SC, trunk_axis_y(J["chest"].z + 0.06), J["chest"].z + 0.06)), (0.35, -1, 0), 0.006)
    parts.append(K.box((0.055 * SC, 0.014, 0.026), loc=pk, rot=(0, 0, -18), swatch="gold", bone="Chest", bevel=0.004,
                       taper=(1.0, 1.0)))
    return parts


def pack_parts():
    """The power pack (rigid on Pack): white shell, grey side panels, a cyan core at the back, a cyan slot on top,
    two exhaust stacks with gold rings, and the yoke over the shoulders."""
    parts = []
    c = pack_a + V((0, 0.085, 0.16))
    w, d, h = 0.36 * SC, 0.16, 0.42
    parts.append(K.box((w, d, h), loc=c, swatch="regen_white", bone="Pack", bevel=0.045, taper=(0.86, 0.9)))
    for s in (1, -1):
        parts.append(K.box((0.03, d * 0.78, h * 0.72), loc=c + V((s * w * 0.48, 0.0, -0.02)), swatch="regen_plate",
                           bone="Pack", bevel=0.01))
    # the core: a cyan disc framed in dark metal, on the back face
    back = c + V((0, d / 2 + 0.004, -0.02))
    parts.append(disc(back, (0, 1, 0), 0.085 * SC, 0.02, "metal_dark", "Pack", segments=16))
    parts.append(disc(back + V((0, 0.012, 0)), (0, 1, 0), 0.06 * SC, 0.012, "cyan", "Pack", segments=16))
    # the slot on top (the read from the camera) and the stacks
    topc = c + V((0, 0.0, h / 2 + 0.002))
    parts.append(K.box((w * 0.55, 0.035, 0.014), loc=topc, swatch="cyan", bone="Pack"))
    for s in (1, -1):
        sc_ = topc + V((s * w * 0.33, 0.04, -0.01))
        parts.append(disc(sc_ + V((0, 0.01, 0.03)), (0, 0.6, 1), 0.03, 0.07, "metal_gun", "Pack", segments=10))
        parts.append(disc(sc_ + V((0, 0.025, 0.062)), (0, 0.6, 1), 0.035, 0.014, "gold", "Pack", segments=10))
    # the gold REGEN crest under the slot
    parts.append(disc(c + V((0, d / 2 + 0.004, h * 0.32)), (0, 1, 0), 0.03, 0.01, "gold", "Pack", segments=6))
    return parts


def yoke_parts(body):
    """Bars from the pack over the shoulders to the shoulder plates (rigid on Chest)."""
    parts = []
    top = pack_a + V((0, 0.08, 0.34))
    for sd in ("L", "R"):
        s = side_x(sd)
        sh = J["shoulder." + sd]
        over = surface(body, V((sh.x * 0.55, sh.y, sh.z)), (0, 0, 1), 0.035)
        end = sh + V((0.0, 0.0, 0.11))
        pts = [top + V((s * 0.1, 0, 0)), over + V((0, 0.05, 0)), end]
        parts.append(L.tube(pts, 0.019 * SC, sides=6, swatch="metal_dark", bone="Chest"))
    return parts


def pauldron(sd):
    """A big shoulder plate: white shell, gold rim, a cyan strip along the top, a grey lame under it.
    Half on the Shoulder bone, half on the upper arm (follows an arm raise like real armor)."""
    s = side_x(sd)
    sh = J["shoulder." + sd]
    c = sh + V((0.045 * s, 0.0, 0.055))
    R = 0.152 * SC
    tilt = Matrix.Rotation(math.radians(24 * s), 4, "Y")
    M = Matrix.Translation(c) @ tilt @ Matrix.Diagonal((R * 1.0, R * 1.16, R * 0.55, 1.0))
    parts = []

    def dome(swatch, cut=-0.06):
        b = K.ball(1.0, swatch=swatch, segments=18, rings=12)
        cz = [sum(b.verts[i].z for i in f) / len(f) for f in b.faces]
        return L.drop_faces(b, lambda i: cz[i] > cut)
    parts.append(L.xform(dome("regen_white"), M))
    parts.append(L.xform(L.ring(V((0, 0, -0.06)), V((0, 0, 1)), 1.0, (0.075, 0.13), segs=22, sides=4, swatch="gold"), M))
    # cyan strip along the top (a meridian band offset to the outside)
    strip = L.ring(V((0.38, 0, 0)), V((1, 0, 0)), math.sqrt(1 - 0.38 ** 2) + 0.02, (0.03, 0.09), segs=10, sides=4,
                   arc=(35, 145), ref=V((0, 1, 0)), swatch="cyan")
    parts.append(L.xform(strip, M))
    lame_M = Matrix.Translation(c + V((0.065 * s, 0.0, -0.085))) @ Matrix.Rotation(math.radians(48 * s), 4, "Y") \
        @ Matrix.Diagonal((R * 0.8, R * 1.05, R * 0.4, 1.0))
    parts.append(L.xform(dome("regen_plate"), lame_M))
    parts.append(L.xform(L.ring(V((0, 0, -0.06)), V((0, 0, 1)), 1.0, (0.07, 0.13), segs=20, sides=4,
                                swatch="metal_dark"), lame_M))
    w = {"Shoulder." + sd: 0.55, "UpperArm." + sd: 0.45}
    return [L.weighted(p, lambda co, w=w: dict(w)) for p in parts]


def arm_parts(body, sd):
    s = side_x(sd)
    parts = []
    sh, el, wr, fg = J["shoulder." + sd], J["elbow." + sd], J["wrist." + sd], J["fingers." + sd]
    out = V((s, 0, 0))
    # upper arm rail (outer side) and the elbow actuator
    a = surface(body, sh.lerp(el, 0.25), out, 0.02)
    b = surface(body, sh.lerp(el, 0.92), out, 0.02)
    parts.append(bar(a, b, 0.05, 0.03, "metal_dark", "UpperArm." + sd, side=(0, 1, 0), bevel=0.008))
    e = surface(body, el, out, 0.03)
    parts.append(disc(e, (s, 0, 0), 0.06 * SC, 0.045, "metal_gun", "LowerArm." + sd, segments=12))
    parts.append(disc(e + V((s * 0.025, 0, 0)), (s, 0, 0), 0.035 * SC, 0.016, "gold", "LowerArm." + sd, segments=12))
    fa = (wr - el).normalized()
    if sd == "R":
        # the power gauntlet: a white housing growing toward the wrist, a cyan ring, a dark armored fist
        pts = []
        for t, r in ((0.3, 1.25), (0.62, 1.42), (0.95, 1.55)):
            cc = el.lerp(wr, t)
            rr = (radius("forearm.R")[0] * 1.35) * r
            x, y, z = frame_on(cc, cc + fa, (1, 0, 0))
            for k in range(8):
                th = math.tau * (k + 0.5) / 8
                pts.append(cc + x * (math.cos(th) * rr) + y * (math.sin(th) * rr * 0.9))
        parts.append(L.hull(pts, swatch="regen_white", bone="LowerArm.R"))
        rc = el.lerp(wr, 0.98)
        parts.append(L.ring(rc, fa, radius("forearm.R")[0] * 1.35 * 1.5, (0.018, 0.026), segs=14, sides=4,
                            swatch="cyan", bone="LowerArm.R"))
        # pistons along the top of the forearm
        for k in (-1, 1):
            p0 = surface(body, el.lerp(wr, 0.08), V((0.4 * k, -0.2, 1)), 0.03)
            p1 = el.lerp(wr, 0.4) + V((0.04 * k, -0.02, 0.07))
            parts.append(L.tube([p0, p1], 0.016, sides=6, swatch="metal_gun", bone="LowerArm.R"))
        parts += fist_parts()
    else:
        # forearm brace (white plate on the outer side), the gold watch on the wrist
        a = surface(body, el.lerp(wr, 0.22), V((s, -0.1, 0.35)), 0.018)
        b = surface(body, el.lerp(wr, 0.76), V((s, -0.1, 0.35)), 0.018)
        parts.append(bar(a, b, 0.075, 0.03, "regen_white", "LowerArm.L", side=(0, -1, 0.3), bevel=0.012,
                         taper=(0.85, 1.0)))
        parts.append(bar(a.lerp(b, 0.3), a.lerp(b, 0.7), 0.012, 0.034, "cyan", "LowerArm.L", side=(0, -1, 0.3)))
        wc = el.lerp(wr, 0.9)
        parts.append(L.ring(wc, fa, radius("wrist.L")[0] * 1.4, (0.008, 0.018), segs=14, sides=4, swatch="gold",
                            bone="LowerArm.L"))
        face = surface(body, wc, V((s * 0.3, -0.6, 0.5)), 0.012)
        parts.append(disc(face, V((s * 0.3, -0.6, 0.5)), 0.026, 0.014, "gold", "LowerArm.L", segments=12))
        parts.append(disc(face + V((s * 0.3, -0.6, 0.5)).normalized() * 0.008, V((s * 0.3, -0.6, 0.5)), 0.019, 0.004,
                          "screen_black", "LowerArm.L", segments=12))
        # gold cufflink on the shirt cuff
        cf = surface(body, el.lerp(wr, 0.95), V((0, -1, 0)), 0.006)
        parts.append(K.box((0.018, 0.01, 0.018), loc=cf, swatch="gold", bone="LowerArm.L", bevel=0.003))
    return parts


FIST_PTS = []
SHIN_PTS = {}


def fist_parts():
    """The armored fist over the right hand (rigid on Hand.R): knuckle block, four knuckle ridges, a thumb guard."""
    wr, fg = J["wrist.R"], J["fingers.R"]
    d = (fg - wr).normalized()
    x, y, z = frame_on(wr, fg, (0, -1, 0))   # x = front of the fist (knuckles face forward at rest)
    parts = []
    c = wr.lerp(fg, 0.55)
    blk = K.box((0.15 * SC, 0.13 * SC, 0.17 * SC), swatch="metal_gun", bevel=0.025)
    parts.append(placed(blk, c, x, y, z))
    for k in range(4):
        off = (k - 1.5) * 0.034 * SC
        rid = K.box((0.026, 0.03 * SC, 0.05 * SC), swatch="metal_dark", bevel=0.006)
        parts.append(placed(rid, c + x * (0.08 * SC) + y * off + d * (0.04 * SC), x, y, z))
    parts.append(placed(K.box((0.04 * SC, 0.05 * SC, 0.09 * SC), swatch="regen_white", bevel=0.012),
                        c + y * (-0.075 * SC) - d * (0.02 * SC), x, y, z))
    parts.append(placed(K.box((0.012, 0.11 * SC, 0.016), swatch="gold"), c + x * (0.1 * SC) + d * (0.06 * SC), x, y, z))
    for p in parts:
        p.bone = "Hand.R"
        FIST_PTS.extend(p.verts)
    return parts


def pistol():
    """The gold-plated automatic in the left hand (rigid on Hand.L). Barrel forward when the arm hangs."""
    a = (J["fingers.L"] - J["wrist.L"]).normalized()   # along the hand (down at rest)
    f = V((0, -1, 0))
    f = (f - a * f.dot(a)).normalized()                 # forward, across the hand
    th = math.radians(68)
    barrel = a * math.cos(th) + f * math.sin(th)          # forward and a little down
    up = -a * math.sin(th) + f * math.cos(th)             # the top of the slide
    yv = up.cross(barrel)
    o = J["wrist.L"] + a * 0.075 * SC
    M = L.frame_matrix(o, barrel, yv, up)                # local X = barrel, Z = gun up
    k = 1.15 * SC
    P = []
    bz = 0.075 * k
    P.append(K.box((0.2 * k, 0.03 * k, 0.034 * k), loc=(0.07 * k, 0, bz), swatch="gold", bevel=0.006))         # slide
    P.append(K.box((0.17 * k, 0.026 * k, 0.026 * k), loc=(0.055 * k, 0, bz - 0.028 * k), swatch="gold_dark",
                   bevel=0.004))                                                                              # frame
    P.append(K.cyl(0.008 * k, 0.02 * k, loc=(0.172 * k, 0, bz + 0.002 * k), rot=(0, 90, 0), swatch="metal_gun",
                   segments=8))                                                                               # muzzle
    P.append(K.box((0.048 * k, 0.03 * k, 0.11 * k), loc=(-0.012 * k, 0, bz - 0.07 * k), rot=(0, 14, 0),
                   swatch="gold_dark", bevel=0.008))                                                          # grip
    P.append(L.ring(V((0.032 * k, 0, bz - 0.05 * k)), V((0, 1, 0)), 0.018 * k, 0.004 * k, segs=8, sides=4,
                    arc=(-10, 190), ref=V((1, 0, 0)), swatch="gold_dark"))                                     # guard
    for p in P:
        L.xform(p, M)
        p.bone = "Hand.L"
    return P


def leg_parts(body, sd):
    s = side_x(sd)
    parts = []
    hp, kn, an, toe = J["hip." + sd], J["knee." + sd], J["ankle." + sd], J["toe." + sd]
    out = V((s, 0, 0))
    # thigh rail (outer side) with a strap
    a = surface(body, hp.lerp(kn, 0.15), out, 0.018)
    b = surface(body, hp.lerp(kn, 0.9), out, 0.018)
    parts.append(bar(a, b, 0.055, 0.03, "metal_dark", "UpperLeg." + sd, side=(0, 1, 0), bevel=0.008))
    parts.append(band(body, hp, kn, 0.55, 0.05, 0.006, "strap_black", "UpperLeg." + sd, n=16, thick=0.014))
    # knee actuator
    k = surface(body, kn, out, 0.03)
    parts.append(disc(k, (s, 0, 0), 0.07 * SC, 0.05, "metal_gun", "LowerLeg." + sd, segments=12))
    parts.append(disc(k + V((s * 0.028, 0, 0)), (s, 0, 0), 0.04 * SC, 0.016, "gold", "LowerLeg." + sd, segments=12))
    # shin plate (white, cyan strip), shin rail (outer side)
    a = surface(body, kn.lerp(an, 0.12), V((0, -1, 0)), 0.02)
    b = surface(body, kn.lerp(an, 0.78), V((0, -1, 0)), 0.02)
    shin = bar(a, b, 0.105 * SC, 0.03, "regen_white", "LowerLeg." + sd, side=(1, 0, 0), bevel=0.012, taper=(0.8, 1.0))
    SHIN_PTS[sd] = [v.copy() for v in shin.verts] + [v.copy() for v in body.part.verts
                                                       if v.z > an.z + 0.05 and (v - kn).length < 0.35]
    parts.append(shin)
    parts.append(bar(a.lerp(b, 0.15) + V((0, -0.016, 0)), a.lerp(b, 0.75) + V((0, -0.016, 0)), 0.014, 0.012, "cyan",
                     "LowerLeg." + sd, side=(1, 0, 0)))
    a = surface(body, kn.lerp(an, 0.1), out, 0.016)
    b = surface(body, kn.lerp(an, 0.92), out, 0.016)
    parts.append(bar(a, b, 0.045, 0.026, "metal_dark", "LowerLeg." + sd, side=(0, 1, 0), bevel=0.006))
    # the exo boot: a sole plate under the shoe, an ankle disc
    heel_y = an.y + 0.07
    toe_y = toe.y - 0.03
    sole = K.box((0.13 * SC, heel_y - toe_y, 0.04), loc=(an.x, (heel_y + toe_y) / 2, 0.02), swatch="metal_dark",
                 bone="Foot." + sd, bevel=0.01)
    parts.append(sole)
    parts.append(K.box((0.11 * SC, 0.04, 0.03), loc=(an.x, toe_y + 0.015, 0.035), swatch="regen_plate",
                       bone="Foot." + sd, bevel=0.008))
    ad = surface(body, an + V((0, 0, 0.01)), out, 0.02)
    parts.append(disc(ad, (s, 0, 0), 0.04 * SC, 0.03, "metal_gun", "LowerLeg." + sd, segments=10))
    return parts


# =============================================================================================
# Build
# =============================================================================================
with S.aux_excluded(AUX):
    raw = K.skin_body(skel, subsurf=2)
    full = L.Body(raw, skel)
    keep = [bn not in ("Neck", "Head") for bn in full.fbone]
    body_part = L.drop_faces(raw, lambda i: keep[i])
    K.outfit_faces(body_part, skel, OUTFIT, seed=7, extra=paint)
    body = L.Body(body_part, skel)

    def sub_body(bones):
        """Raycast target made of some bones' faces only (a belt ray must not land on the hanging arm)."""
        keep_ = [bn in bones for bn in body.fbone]
        return L.Body(L.drop_faces(body_part, lambda i: keep_[i]), skel)
    TB = sub_body({"Hips", "Spine", "Chest", "Shoulder.L", "Shoulder.R"})
    ARM = {sd: sub_body({"UpperArm." + sd, "LowerArm." + sd, "Hand." + sd}) for sd in ("L", "R")}
    LEG = {sd: sub_body({"UpperLeg." + sd, "LowerLeg." + sd, "Foot." + sd}) for sd in ("L", "R")}

    HB = sub_body({"Hips", "Spine", "UpperLeg.L", "UpperLeg.R"})
    parts = [body_part] + neck_parts() + head_parts() + plastron(TB) + exo_trunk(TB) + pack_parts() + yoke_parts(TB)
    parts += [jacket_skirt(HB, "L"), jacket_skirt(HB, "R")]
    for sd in ("L", "R"):
        parts += pauldron(sd) + arm_parts(ARM[sd], sd) + leg_parts(LEG[sd], sd)
    parts += pistol()
    c = K.Character("Patron", skel)
    c.parts = parts
    c.build(ao=0.5, grime=0.08, mud_height=0.0, seed=7)
    L.apply_weights(c.mesh_obj, parts, skel)
S.reparent(c, "Pack", "Chest")
obj = c.mesh_obj
fk = S.FK(c)
FEET = [S.Foot(c, "L", heel_back=0.1), S.Foot(c, "R", heel_back=0.1)]

# =============================================================================================
# Animation
# =============================================================================================
IK_LOG = {}


def plant(pose, clip, targets):
    for f, a, pitch in targets:
        r = S.leg_ik(c, fk, pose, f.upper, f.lower, f.foot, a, foot_pitch=pitch)
        IK_LOG[clip] = max(IK_LOG.get(clip, 0.0), r)
    return pose


def gait(ph, duty, stride, lift, roll_off, roll_land, hip_base, bob, bob_phase=0.0):
    tg, stance = [], []
    for f, off in ((FEET[0], 0.0), (FEET[1], 0.5)):
        dy, dz, pitch, st = S.foot_track(ph + off, duty, stride, lift, roll_off, roll_land)
        a = f.ankle_for(dy, dz, pitch)
        tg.append((f, a, pitch))
        if st:
            stance.append((f, a))
    want = hip_base - bob * 0.5 * (1 + math.cos(4 * math.pi * (ph - bob_phase)))
    return tg, S.max_hip_drop_for(stance, want)


def stand(clip, pose, hz_, dyL=0.0, dyR=0.0, dzL=0.0, dzR=0.0, pL=0.0, pR=0.0, dxL=0.0, dxR=0.0):
    h = pose.get("Hips", K.Quaternion())
    pose["Hips"] = (h, (0, 0, hz_)) if not isinstance(h, tuple) else h
    fL, fR = FEET
    plant(pose, clip, [(fL, fL.ankle_for(dyL, dzL, pL, dxL), pL), (fR, fR.ankle_for(dyR, dzR, pR, dxR), pR)])
    return pose


def ease(a, b, x):
    return a + (b - a) * S.smooth(x)


def keys(ph, pts):
    if ph <= pts[0][0]:
        return pts[0][1]
    for (p0, v0), (p1, v1) in zip(pts, pts[1:]):
        if ph <= p1:
            return ease(v0, v1, (ph - p0) / (p1 - p0))
    return pts[-1][1]


def q(bone, **kw):
    return c.q(bone, **kw)


WALK_F, WALK_DUTY, WALK_STRIDE = 34, 0.6, 0.98
CHARGE_F, CHARGE_DUTY, CHARGE_STRIDE = 16, 0.4, 1.2


def walk(ph):
    # the confident exo stride: chest out, chin up, shoulders counter-rotating, the gauntlet swinging heavy
    t = ph * math.tau
    tg, h = gait(ph, WALK_DUTY, WALK_STRIDE, 0.13, 16, 8, -0.025, 0.035, bob_phase=0.08)
    sway = math.sin(t)
    pose = {"Hips": (q("Hips", x=2, y=-3 * sway, z=-7 * math.cos(t)), (0.022 * sway, 0, h)),
            "Spine": q("Spine", x=-1, y=1.5 * sway, z=3 * math.cos(t)),
            "Chest": q("Chest", x=-3 + 1.2 * math.cos(2 * t), z=7 * math.cos(t)),
            "Neck": q("Neck", x=-2),
            "Head": q("Head", x=-4 + 1.5 * math.cos(2 * t + 0.6), z=-5 * math.cos(t)),
            "Pack": q("Pack", x=-1.5 * math.cos(2 * t - 1.0))}
    plant(pose, "Walk", tg)
    sw_ = math.cos(t)  # left leg forward at ph 0 -> right arm forward
    pose.update(K.arm(c, "L", forward=-12 * sw_ + 6, raise_=-3, elbow=24 + 6 * max(0, -sw_), wrist=-8))
    pose.update(K.arm(c, "R", forward=16 * sw_ + 6, raise_=5, elbow=22 + 10 * max(0, sw_), wrist=-4))
    return pose


def charge(ph):
    # head down behind the right shoulder plate, gauntlet up as a guard, long bounding strides
    t = ph * math.tau
    tg, h = gait(ph, CHARGE_DUTY, CHARGE_STRIDE, 0.22, 24, 8, -0.12, 0.05, bob_phase=0.18)
    sw_ = math.cos(t)
    pose = {"Hips": (q("Hips", x=16, y=-3 * math.sin(t), z=-6 * sw_), (0, -0.05, h)),
            "Spine": q("Spine", x=10, z=6 + 3 * sw_),
            "Chest": q("Chest", x=12 + 2 * math.cos(2 * t), z=12 + 4 * sw_),
            "Neck": q("Neck", x=12, z=-8),
            "Head": q("Head", x=6, z=-6),
            "Pack": q("Pack", x=-4 * math.cos(2 * t - 1.0))}
    plant(pose, "Charge", tg)
    pose.update(K.arm(c, "L", forward=-34 * sw_ - 12, raise_=6, elbow=55 + 15 * max(0, -sw_), wrist=-10))
    pose.update(K.arm(c, "R", forward=46 + 6 * sw_, raise_=16, elbow=92, twist=-10, wrist=10))
    return pose


def idle(ph):
    # the host surveys his show: weight on one leg, chest out, the head turning left and right
    t = ph * math.tau
    br = math.sin(t)
    h = -0.03 + 0.006 * br
    pose = {"Hips": (q("Hips", x=-1, y=2 * math.sin(t)), (0.015 * math.sin(t), 0, h)),
            "Spine": q("Spine", x=-1 - 0.8 * br),
            "Chest": {"rot": q("Chest", x=-3 - 1.2 * br, z=3 * math.sin(t)), "scale": 1.0 + 0.012 * (br * 0.5 + 0.5)},
            "Neck": q("Neck", x=-2, z=11 * math.sin(t + 1.0)),
            "Head": q("Head", x=-5 + 1.5 * br, y=2 * math.sin(2 * t)),
            "Pack": {"rot": q("Pack"), "scale": 1.0 + 0.025 * (math.sin(2 * t) * 0.5 + 0.5)}}
    stand("Idle", pose, h, dyL=-0.1, dyR=0.08, dxL=0.05, dxR=-0.05)
    pose.update(K.arm(c, "L", forward=8 + 2 * br, raise_=-2, elbow=30 + 3 * br, wrist=-8))
    pose.update(K.arm(c, "R", forward=8 + 2 * br, raise_=7, elbow=26 + 3 * br, wrist=-4 + 5 * math.sin(3 * t)))
    return pose


def shin_min(pose):
    mats = fk.mats(pose)
    return min(fk.point(mats, "LowerLeg." + sd, p).z for sd in ("L", "R") for p in SHIN_PTS[sd])


def fist_min(pose):
    mats = fk.mats(pose)
    return min(fk.point(mats, "Hand.R", p).z for p in FIST_PTS)


def arm_on_floor(pose, torso_x, elbow, raise_, pitch=0.0, target=0.0, lo=0.0, hi=150.0, twist=0.0):
    """Right arm angles putting the fist's lowest point at `target` height (bisection on the arm swing)."""
    def setp(f):
        w = torso_x - f - elbow + pitch
        pose.update(K.arm(c, "R", forward=f, raise_=raise_, elbow=elbow, wrist=w, twist=twist))
    lo = max(lo, torso_x - 0.5 * elbow)
    for _ in range(16):
        mid = (lo + hi) / 2
        setp(mid)
        if fist_min(pose) > target:
            hi = mid
        else:
            lo = mid
    f = (lo + hi) / 2
    return f, torso_x - f - elbow + pitch


def arm_blend(pose, side, free, solved, w):
    v = [a + (b - a) * w for a, b in zip(free, solved)]
    pose.update(K.arm(c, side, forward=v[0], raise_=v[1], elbow=v[2], wrist=v[3]))


def attack(ph):
    # 0-0.38 the gauntlet goes up, the torso twists back; 0.38-0.52 a hammer blow into the floor in front, the whole
    # weight behind it; 0.52-0.72 the fist stays planted; 0.72-1 he straightens up and fixes his cuff
    up = keys(ph, [(0, 0), (0.38, 1), (0.48, 0), (1.0, 0)])
    hit = keys(ph, [(0, 0), (0.38, 0), (0.52, 1), (0.72, 1), (1.0, 0)])
    h = -0.03 - 0.52 * hit + 0.02 * up
    hx, sx, cx = -1 + 26 * hit - 3 * up, 16 * hit - 2 * up, -3 + 28 * hit - 8 * up
    hy = -0.16 * hit
    pose = {"Hips": (q("Hips", x=hx, z=-6 * up + 8 * hit), (0, hy, h)),
            "Spine": q("Spine", x=sx, z=-6 * up + 6 * hit),
            "Chest": q("Chest", x=cx, z=-18 * up + 12 * hit),
            "Neck": q("Neck", x=-2 - 6 * up + 6 * hit),
            "Head": q("Head", x=-5 + 6 * hit, z=6 * up),
            "Pack": {"rot": q("Pack", x=-3 * hit), "scale": 1.0 + 0.08 * hit}}
    feet = dict(dyL=-0.5 * (0.3 + 0.7 * hit), dyR=0.78 * (0.25 + 0.75 * hit), dxL=0.1, dxR=-0.1, pR=-30 * hit)
    stand("Attack", pose, h, **feet)
    if shin_min(pose) < 0.012:   # the kneeling right shin must not sink: raise the hips just enough
        lo_h, hi_h = h, -0.03
        for _ in range(14):
            mid = (lo_h + hi_h) / 2
            pose["Hips"] = (pose["Hips"][0], (0, hy, mid))
            stand("Attack", pose, mid, **feet)
            if shin_min(pose) < 0.012:
                lo_h = mid
            else:
                hi_h = mid
        h = hi_h
        pose["Hips"] = (pose["Hips"][0], (0, hy, h))
        stand("Attack", pose, h, **feet)
    pose.update(K.arm(c, "L", forward=keys(ph, [(0, 8), (0.38, 30), (0.52, -24), (0.72, -20), (1.0, 8)]),
                      raise_=keys(ph, [(0, -2), (0.38, 26), (0.52, 14), (1.0, -2)]),
                      elbow=keys(ph, [(0, 30), (0.38, 50), (0.52, 30), (1.0, 30)]), wrist=-8))
    free = (keys(ph, [(0, 8), (0.38, 150), (0.46, 120), (0.52, 70), (1.0, 8)]),
            keys(ph, [(0, 7), (0.38, 26), (0.52, 4), (1.0, 7)]),
            keys(ph, [(0, 26), (0.38, 95), (0.46, 45), (0.52, 8), (1.0, 26)]),
            keys(ph, [(0, -4), (0.38, 30), (0.46, 10), (0.52, -10), (1.0, -4)]))
    w = keys(ph, [(0, 0), (0.46, 0), (0.52, 1), (0.72, 1), (0.9, 0)])
    if w > 0:
        f, wr = arm_on_floor(pose, hx + sx + cx, 8, 4, pitch=0, target=0.0, lo=0, hi=140)
        arm_blend(pose, "R", free, (f, 4, 8, wr), w)
    else:
        pose.update(K.arm(c, "R", forward=free[0], raise_=free[1], elbow=free[2], wrist=free[3]))
    return pose


WINDUP_F = 22


def windup(ph):
    # cracks his neck (0-0.32), drops into a rush stance behind the right shoulder (0.3-0.65), the pack flares (0.45-)
    crack = keys(ph, [(0, 0), (0.1, 1), (0.2, -1), (0.32, 0)])
    crouch = keys(ph, [(0, 0), (0.28, 0), (0.62, 1), (1.0, 1)])
    flare = keys(ph, [(0, 0), (0.42, 0), (0.7, 1), (1.0, 0.65)])
    h = -0.03 - 0.24 * crouch
    lean = 2 + 26 * crouch
    pose = {"Hips": (q("Hips", x=0.45 * lean, z=-4 * crouch), (0, 0.02 * crouch, h)),
            "Spine": q("Spine", x=0.3 * lean, z=5 * crouch),
            "Chest": {"rot": q("Chest", x=0.35 * lean - 3 * (1 - crouch), z=12 * crouch), "scale": 1.0 + 0.02 * flare},
            "Neck": q("Neck", x=-2 + 10 * crouch, y=10 * crack, z=-6 * crouch),
            "Head": q("Head", x=-5 + 2 * crouch, y=12 * crack, z=-4 * crouch),
            "Pack": {"rot": q("Pack", x=-7 * flare), "scale": 1.0 + 0.2 * flare}}
    stand("Windup", pose, h, dyL=-0.32 * crouch, dyR=0.26 * crouch, dxL=0.07 * crouch, dxR=-0.06 * crouch,
          pR=-8 * crouch)
    pose.update(K.arm(c, "L", forward=keys(ph, [(0, 8), (0.3, 4), (0.65, -26), (1.0, -22)]),
                      raise_=keys(ph, [(0, -2), (0.65, 8), (1.0, 6)]),
                      elbow=keys(ph, [(0, 30), (0.65, 38), (1.0, 40)]), wrist=-10))
    pose.update(K.arm(c, "R", forward=keys(ph, [(0, 8), (0.3, 20), (0.65, 46), (1.0, 48)]),
                      raise_=keys(ph, [(0, 7), (0.65, 16), (1.0, 16)]),
                      elbow=keys(ph, [(0, 26), (0.3, 60), (0.65, 92), (1.0, 92)]),
                      twist=keys(ph, [(0, 0), (0.65, -10), (1.0, -10)]),
                      wrist=keys(ph, [(0, -4), (0.65, 10), (1.0, 10)])))
    return pose


SPECIAL_F = 18


def special(ph):
    # raises the gold pistol (0-0.4), fires into the sky (0.44: recoil), the right arm flung wide, the pack pulses
    lift = keys(ph, [(0, 0), (0.36, 1), (0.82, 1), (1.0, 0)])
    shot = keys(ph, [(0, 0), (0.42, 0), (0.46, 1), (0.62, 0)])
    burst = keys(ph, [(0, 0), (0.42, 0), (0.5, 1), (0.7, 1), (1.0, 0)])
    h = -0.03 - 0.05 * burst
    pose = {"Hips": (q("Hips", x=-1 - 3 * lift), (0, 0.02 * lift, h)),
            "Spine": q("Spine", x=-1 - 4 * lift),
            "Chest": {"rot": q("Chest", x=-3 - 8 * lift + 4 * shot, z=-6 * lift), "scale": 1.0 + 0.03 * burst},
            "Neck": q("Neck", x=-2 - 10 * lift),
            "Head": q("Head", x=-5 - 14 * lift + 4 * shot, z=8 * lift),
            "Pack": {"rot": q("Pack", x=-6 * burst), "scale": 1.0 + 0.24 * burst}}
    stand("Special", pose, h, dyL=-0.12, dyR=0.12, dxL=0.06, dxR=-0.07)
    pose.update(K.arm(c, "L", forward=keys(ph, [(0, 8), (0.36, 160), (0.82, 160), (1.0, 8)]),
                      raise_=keys(ph, [(0, -2), (0.36, 14), (0.82, 14), (1.0, -2)]),
                      elbow=keys(ph, [(0, 30), (0.36, 8), (0.82, 8), (1.0, 30)]) + 26 * shot,
                      wrist=-8 - 26 * shot))
    pose.update(K.arm(c, "R", forward=keys(ph, [(0, 8), (0.36, 14), (0.82, 14), (1.0, 8)]),
                      raise_=keys(ph, [(0, 7), (0.36, 30), (0.5, 58), (0.82, 52), (1.0, 7)]),
                      elbow=keys(ph, [(0, 26), (0.36, 40), (0.5, 22), (0.82, 26), (1.0, 26)]),
                      wrist=-4))
    return pose


CLIPS = [("Walk", WALK_F, walk, True), ("Charge", CHARGE_F, charge, True), ("Idle", 60, idle, True),
         ("Attack", 21, attack, False), ("Windup", WINDUP_F, windup, False), ("Special", SPECIAL_F, special, False)]
ACTS = {}
for name, frames, fn, loop in CLIPS:
    ACTS[name] = c.action(name, frames, fn, loop=loop)
c.rig.animation_data.action = ACTS["Walk"]

# =============================================================================================
# Checks, export, previews
# =============================================================================================
eff = [(f.lower, f.ankle) for f in FEET]
for name, frames, fn, loop in CLIPS:
    low = S.lowest_per_frame(obj, ACTS[name], frames)
    extra = ""
    if name in ("Walk", "Charge"):
        v, sd = S.contact_speed(fk, fn, frames, eff)
        extra = "speed=%.2f slip_sd=%.2f" % (v, sd)
    K.report(clip=name, frames=frames, loop=loop, ik_reach=round(IK_LOG.get(name, 0), 3),
             lowest_min=round(min(low), 3), lowest_max=round(max(low), 3), info=extra)
    if name == "Attack":
        K.report(clip=name, fist=" ".join("%.2f" % fist_min(fn(f / frames)) for f in range(frames + 1)))
K.report(fk_err=round(S.check_fk(c, fk, ACTS["Walk"], walk, 0.3, WALK_F), 5))

c.rig.animation_data.action = ACTS["Walk"]
K.export_fbx([c.rig, obj], "Characters/Patron")
bpy = K.bpy
bpy.context.scene.frame_set(1)
pts = [obj.matrix_world @ v.co for v in obj.data.vertices]
K.report(asset=obj.name, tris=K.tri_count(obj), bones=len(c.rig.data.bones),
         size="%.2f x %.2f x %.2f" % (max(p.x for p in pts) - min(p.x for p in pts), max(p.y for p in pts) - min(p.y for p in pts),
                                      max(p.z for p in pts)))
if os.environ.get("PATRON_PREVIEWS", "1") != "0":
    S.preview("patron", [obj], frame=1, action=ACTS["Idle"])
    S.preview("patron_front", [obj], frame=1, action=ACTS["Idle"], views=((0, 15), (180, 15), (0, 89)))
    S.preview("patron_walk", [obj], action=ACTS["Walk"], views=((90, 10),), extra_frames=[1, 9, 18, 26])
    S.preview("patron_charge", [obj], action=ACTS["Charge"], views=((90, 10),), extra_frames=[1, 5, 9, 13])
    S.preview("patron_attack", [obj], action=ACTS["Attack"], views=((70, 12),), extra_frames=[1, 8, 11, 13, 17])
    S.preview("patron_windup", [obj], action=ACTS["Windup"], views=((70, 12),), extra_frames=[1, 4, 7, 14, 18, 23])
    S.preview("patron_special", [obj], action=ACTS["Special"], views=((20, 30),), extra_frames=[1, 6, 9, 12, 19])
