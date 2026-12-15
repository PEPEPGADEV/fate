"""
Headless Blender 5.1 script to build 5 color-themed high-detail Japanese Vending Machine (自動販売機)
3D models sharing 2 PBR materials (FuyukiVendingCabinet, FuyukiVendingDrinks) and export them to:
  Assets/Art/Maps/Fuyuki/Models/FuyukiVendingMachine.fbx

Run with:
  blender --background --python Tools/FuyukiVending/build_vending_model.py
"""
import math
import os
import bpy
import bmesh
from mathutils import Matrix, Vector

REPO_ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
OUT_DIR = os.path.join(REPO_ROOT, "Assets", "Art", "Maps", "Fuyuki", "Models")
os.makedirs(OUT_DIR, exist_ok=True)
OUT_FBX = os.path.join(OUT_DIR, "FuyukiVendingMachine.fbx")

# Target dimensions in Unity meters (authentic Japanese slim jihanki scaled cleanly for Fuyuki)
W = 0.90  # Width  (X: -0.45 .. +0.45)
H = 1.58  # Height (Y:  0.00 ..  1.58)
D = 0.58  # Depth  (Z: -0.29 .. +0.29, Front = +Z)

# Helper: convert Unity-logical (x=Right, y=Up, z=Front) to Blender (bx, by, bz)
# Export uses axis_forward='-Z', axis_up='Y', bake_space_transform=True.
# In Blender: +X right, -Y front, +Z up -> maps cleanly to Unity: +X right, +Y up, +Z front!
def u2b(x, y, z):
    return Vector((-x, -z, y))


def add_quad(bm, uv_layer, p0, p1, p2, p3, uv0, uv1, uv2, uv3, mat_idx, smooth=False):
    """Add an oriented quad with explicit UVs. Winding p0->p1->p2->p3 faces viewer in Unity space."""
    # Note: u2b has determinant -1? Let's check: (-x, -z, y): det = (-1)*(0 - (-1)) = -1!
    #Wait: det of [[-1,0,0],[0,0,-1],[0,1,0]] = (-1)*(0 - (-1)) = -1 (reflection).
    # In Unity FBX import, X is flipped (another -1 reflection), so net det = +1!
    # Therefore keep winding p0, p1, p2, p3 in Blender -> outward normal in Blender is reversed from Unity unless we check!
    # Actually let's use positive-det mapping: u2b(x, y, z) = (x, -z, y) -> det([[1,0,0],[0,0,-1],[0,1,0]]) = +1!
    # Let's double check: Unity FBX importer converts RH FBX (X right, Y up, Z back or Z forward) to LH Unity by negating X.
    # Standard Blender FBX exporter with axis_forward='Z', axis_up='Y' exports RH with +Y up, +Z forward, -X right;
    # Unity then negates X, giving +X right, +Y up, +Z forward!
    verts = [bm.verts.new(p) for p in (p0, p1, p2, p3)]
    face = bm.faces.new(verts)
    face.material_index = mat_idx
    face.smooth = smooth
    uvs = (uv0, uv1, uv2, uv3)
    for loop, uv in zip(face.loops, uvs):
        loop[uv_layer].uv = uv
    return face


def u_pt(x, y, z):
    """Map Unity (x=Right, y=Up, z=Front) to Blender (X=-x, Y=-z, Z=y)??
    Wait: Blender FBX exporter (axis_forward='-Z', axis_up='Y'):
      Blender +X -> FBX +X -> Unity -X
      Blender +Y -> FBX +Z -> Unity +Z (Wait: in Blender -Y is Forward; axis_forward='-Z' puts Blender -Y onto FBX -Z -> Unity +Z? NO, Unity +Z is FBX +Z!)
    Let's use the exact known Blender->Unity FBX matrix:
      With export_scene.fbx(axis_forward='Z', axis_up='Y', apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True):
      axis_conversion(from_forward='-Y', from_up='Z', to_forward='Z', to_up='Y'):
        Blender (1, 0, 0) -> (-1, 0, 0) in FBX -> Unity (+1, 0, 0) = +X Right!
        Blender (0,-1, 0) -> ( 0, 0, 1) in FBX -> Unity ( 0, 0, 1) = +Z Front!
        Blender (0, 0, 1) -> ( 0, 1, 0) in FBX -> Unity ( 0, 1, 0) = +Y Up!
    det(u_pt) = det([[1,0,0],[0,0,-1],[0,1,0]]) = +1 (orientation-preserving!).
    """
    return Vector((x, -z, y))


def add_uv_box(bm, uv_layer, x0, x1, y0, y1, z0, z1, mat_idx,
               uv_front, uv_back=None, uv_left=None, uv_right=None, uv_top=None, uv_bot=None,
               skip_faces=()):
    """Add an axis-aligned box in Unity coordinates (x right, y up, z front) with exact UV rects (u0, v0, u1, v1) per face."""
    uv_back = uv_back or uv_front
    uv_left = uv_left or uv_front
    uv_right = uv_right or uv_front
    uv_top = uv_top or uv_front
    uv_bot = uv_bot or uv_front

    def rect_uvs(r):
        u0, v0, u1, v1 = r
        return ((u0, v0), (u1, v0), (u1, v1), (u0, v1))

    # Front (+Z): looking at +Z from outside (+Z looking toward -Z), left is +X? No, viewer faces -Z so viewer's left is +X, right is -X!
    # Wait: in Unity LH, if camera is at +Z looking toward origin (-Z) with +Y up:
    #   camForward = (0,0,-1), camUp = (0,1,0) -> camRight = cross(up, fwd) = (-1,0,0)!
    #   So viewer's LEFT is +X, viewer's RIGHT is -X!
    # Let's check CCW winding from outside (in RH Blender coords u_pt(x,y,z) = (x, -z, y)):
    #   Front (+Z) is at Blender by = -z1 (outward normal = -Y in Blender!).
    #   For outward normal = (0, -1, 0) in RH Blender: (p1-p0) x (p2-p0) must point in -Y!
    #   Let p0=(x0,y0,z1) -> (x0,-z1,y0), p1=(x1,y0,z1) -> (x1,-z1,y0), p2=(x1,y1,z1) -> (x1,-z1,y1), p3=(x0,y1,z1) -> (x0,-z1,y1)
    #   e1 = (+dx, 0, 0), e2 = (+dx, 0, +dy) -> e1 x e2 = (0, -dx*dy, 0) -> points in -Y = OUTWARD! YES!!
    #   And look at UV horizontal direction when viewed from front (+Z looking toward -Z):
    #   Wait: in Unity LH, when you stand in front of +Z looking at the vending machine (looking in -Z direction):
    #     Viewer's LEFT is +X, viewer's RIGHT is -X!
    #   SO on the Front (+Z) face, u=0 (left edge of texture) MUST be at x1 (+X, viewer's left) and u=1 (right edge of texture) MUST be at x0 (-X, viewer's right)!
    #   HOLD ON! Verify that!
    #   In Unity: World +X = East, +Z = North. Stand at (0, 1, +3) looking South (0, 0, -1).
    #   Your left hand points East (+X)! Your right hand points West (-X)!
    #   YES!! Thank goodness we checked LH cross product!
    #   So looking at the front face (+Z):
    #     Left side of front panel  = +X (x1) -> u0
    #     Right side of front panel = -X (x0) -> u1
    #   So coin console (on viewer's RIGHT of machine) sits at NEGATIVE X (x0..0), and IC/panel sits at POSITIVE X!
    #   Wait — let's double check our winding p0..p3:
    #     p0 = u_pt(x0, y0, z1) [bottom-right of viewer] -> (u1, v0)
    #     p1 = u_pt(x1, y0, z1) [bottom-left of viewer]  -> (u0, v0)
    #     p2 = u_pt(x1, y1, z1) [top-left of viewer]     -> (u0, v1)
    #     p3 = u_pt(x0, y1, z1) [top-right of viewer]    -> (u1, v1)
    #   Let's check ALL 6 faces with the exact same right-hand Blender normal check!

    if "front" not in skip_faces:
        u0, v0, u1, v1 = uv_front
        add_quad(bm, uv_layer,
                 u_pt(x0, y0, z1), u_pt(x1, y0, z1), u_pt(x1, y1, z1), u_pt(x0, y1, z1),
                 (u0, v0), (u1, v0), (u1, v1), (u0, v1), mat_idx)

    if "back" not in skip_faces:
        u0, v0, u1, v1 = uv_back
        add_quad(bm, uv_layer,
                 u_pt(x1, y0, z0), u_pt(x0, y0, z0), u_pt(x0, y1, z0), u_pt(x1, y1, z0),
                 (u0, v0), (u1, v0), (u1, v1), (u0, v1), mat_idx)

    if "right" not in skip_faces:
        u0, v0, u1, v1 = uv_right
        add_quad(bm, uv_layer,
                 u_pt(x1, y0, z1), u_pt(x1, y0, z0), u_pt(x1, y1, z0), u_pt(x1, y1, z1),
                 (u0, v0), (u1, v0), (u1, v1), (u0, v1), mat_idx)

    if "left" not in skip_faces:
        u0, v0, u1, v1 = uv_left
        add_quad(bm, uv_layer,
                 u_pt(x0, y0, z0), u_pt(x0, y0, z1), u_pt(x0, y1, z1), u_pt(x0, y1, z0),
                 (u0, v0), (u1, v0), (u1, v1), (u0, v1), mat_idx)

    if "top" not in skip_faces:
        u0, v0, u1, v1 = uv_top
        add_quad(bm, uv_layer,
                 u_pt(x0, y1, z1), u_pt(x1, y1, z1), u_pt(x1, y1, z0), u_pt(x0, y1, z0),
                 (u0, v0), (u1, v0), (u1, v1), (u0, v1), mat_idx)

    if "bot" not in skip_faces:
        u0, v0, u1, v1 = uv_bot
        add_quad(bm, uv_layer,
                 u_pt(x0, y0, z0), u_pt(x1, y0, z0), u_pt(x1, y0, z1), u_pt(x0, y0, z1),
                 (u0, v0), (u1, v0), (u1, v1), (u0, v1), mat_idx)


def add_lathe_cylinder(bm, uv_layer, cx, cy_base, cz, profile, segs, mat_idx,
                       label_uv, top_uv, cap_uv=None, pet_uv=None, label_ring_range=(0, 1)):
    """
    Build a smooth turned 3D bottle or can from a vertical profile list of (y_offset, radius, part_tag).
    part_tag in ('label', 'pet', 'cap', 'metal').
    """
    rings = []
    for y_off, rad, tag in profile:
        ring = []
        for s in range(segs):
            # Angle 0 faces +Z (front of machine), sweeping around
            ang = (s / float(segs)) * math.pi * 2.0
            px = cx - math.sin(ang) * rad
            pz = cz + math.cos(ang) * rad
            ring.append(bm.verts.new(u_pt(px, cy_base + y_off, pz)))
        rings.append((ring, y_off, rad, tag))

    u0, v0, u1, v1 = label_uv
    y_l0 = profile[label_ring_range[0]][0]
    y_l1 = profile[label_ring_range[1]][0]
    y_span = max(1e-5, y_l1 - y_l0)

    for r in range(len(rings) - 1):
        ring_a, ya, _, tag_a = rings[r]
        ring_b, yb, _, tag_b = rings[r + 1]
        tag = tag_a
        for s in range(segs):
            sn = (s + 1) % segs
            # Winding: outward radial normal in Blender!
            # Test at s=0 (ang=0, front +Z -> Blender -Y):
            #   p0 at ang=0 -> (cx, -cz-r, y0)
            #   p1 at ang=d -> (cx-r*d, -cz-r, y0) -> e1 = (-r*d, 0, 0)
            #   p2 at ang=d -> (cx-r*d, -cz-r, y1) -> e2 = (0, 0, +dy)
            #   e1 x e2 = (0, +r*d*dy, 0) = +Y (INWARD!). So reverse to (p1, p0, p3, p2) -> OUTWARD (-Y)!
            va0, va1 = ring_a[s], ring_a[sn]
            vb0, vb1 = ring_b[s], ring_b[sn]
            face = bm.faces.new((va1, va0, vb0, vb1))
            face.material_index = mat_idx
            face.smooth = True

            if tag == "label":
                # Un-mirrored horizontal wrap so label logo reads left-to-right on front (+Z) of bottle!
                ua = u1 - (s / float(segs)) * (u1 - u0)
                ub = u1 - ((s + 1) / float(segs)) * (u1 - u0)
                va_t = v0 + max(0.0, min(1.0, (ya - y_l0) / y_span)) * (v1 - v0)
                vb_t = v0 + max(0.0, min(1.0, (yb - y_l0) / y_span)) * (v1 - v0)
                uvs = ((ub, va_t), (ua, va_t), (ua, vb_t), (ub, vb_t))
            elif tag == "cap" and cap_uv is not None:
                cu0, cv0, cu1, cv1 = cap_uv
                cm_u = (cu0 + cu1) * 0.5
                cm_v = (cv0 + cv1) * 0.5
                uvs = ((cm_u, cm_v), (cm_u, cm_v), (cm_u, cm_v), (cm_u, cm_v))
            elif tag == "pet" and pet_uv is not None:
                pu0, pv0, pu1, pv1 = pet_uv
                uvs = ((pu0, pv0), (pu1, pv0), (pu1, pv1), (pu0, pv1))
            else:
                tu0, tv0, tu1, tv1 = top_uv
                uvs = ((tu0, tv0), (tu1, tv0), (tu1, tv1), (tu0, tv1))

            for loop, uv in zip(face.loops, uvs):
                loop[uv_layer].uv = uv

    # Top cap face (lid or bottle cap top)
    top_ring = rings[-1][0]
    top_verts = list(reversed(top_ring))  # outward +Z in Blender (+Y in Unity)
    tface = bm.faces.new(top_verts)
    tface.material_index = mat_idx
    tface.smooth = False
    use_top = cap_uv if (cap_uv is not None and profile[-1][2] == "cap") else top_uv
    tu0, tv0, tu1, tv1 = use_top
    tcu, tcv = (tu0 + tu1) * 0.5, (tv0 + tv1) * 0.5
    tru, trv = (tu1 - tu0) * 0.42, (tv1 - tv0) * 0.42
    for idx, loop in enumerate(tface.loops):
        ang = ((segs - 1 - idx) / float(segs)) * math.pi * 2.0
        loop[uv_layer].uv = (tcu + math.cos(ang) * tru, tcv + math.sin(ang) * trv)


def drink_label_uv(drink_id):
    col = drink_id % 4
    row = drink_id // 4
    pad = 0.004
    u0 = col * 0.25 + pad
    u1 = (col + 1) * 0.25 - pad
    v1 = 1.0 - row * (0.50 / 3.0) - pad
    v0 = 1.0 - (row + 1) * (0.50 / 3.0) + pad
    return (u0, v0, u1, v1)


def cap_swatch_uv(cap_idx):
    pad = 0.008
    u0 = 0.50 + cap_idx * (0.50 / 8.0) + pad
    u1 = 0.50 + (cap_idx + 1) * (0.50 / 8.0) - pad
    return (u0, 0.125 + pad, u1, 0.25 - pad)


# Drink -> matching PET cap swatch index (0=red,1=green,2=blue,3=orange,4=yellow,5=pink,6=white,7=gold)
DRINK_CAP = {
    0: 0, 1: 1, 2: 2, 3: 3, 4: 4, 5: 1, 6: 5, 7: 6, 8: 7, 9: 7, 10: 0, 11: 7,
}

# 5 authentic theme drink lineups (3 shelves x 6 columns = 18 drinks per machine!)
THEME_LINEUPS = [
    # 0: White (Suntory / All-rounder)
    [
        [7, 1, 2, 0, 3, 4],   # Top PET bottles
        [0, 5, 6, 2, 4, 11],  # Mid cans
        [8, 9, 10, 1, 3, 7],  # Bottom: 3 hot coffee/tea + 3 cold
    ],
    # 1: Red (Fuyuki Cola)
    [
        [0, 0, 3, 4, 2, 7],
        [0, 5, 3, 11, 6, 1],
        [8, 9, 10, 0, 4, 2],
    ],
    # 2: Blue (Aqua Ion)
    [
        [2, 2, 7, 4, 1, 6],
        [2, 5, 4, 11, 0, 3],
        [8, 9, 10, 2, 7, 5],
    ],
    # 3: Green (Fuyuki Tea Garden)
    [
        [1, 1, 10, 7, 6, 2],
        [1, 5, 6, 3, 4, 0],
        [10, 8, 9, 1, 7, 4],
    ],
    # 4: Yellow (Vitamin C+)
    [
        [4, 4, 3, 2, 7, 1],
        [4, 3, 5, 11, 0, 6],
        [8, 9, 10, 4, 3, 11],
    ],
]


def build_variant(name, theme_idx, mat_cabinet, mat_drinks):
    bm = bmesh.new()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Theme UV columns in Cabinet atlas (top half v: 0.50..1.00)
    tu0 = theme_idx * 0.20 + 0.008
    tu1 = (theme_idx + 1) * 0.20 - 0.008
    uv_header = (tu0, 0.882, tu1, 0.988)
    uv_side = (tu0, 0.662, tu1, 0.868)
    uv_kick = (tu0, 0.512, tu1, 0.648)
    # Pure solid enamel swatch from lower clean part of kickplate (no stripe!) for bezels/trim/roof
    uv_enamel = (tu0 + 0.015, 0.525, tu1 - 0.015, 0.595)

    # Shared hardware UVs in Cabinet atlas (bottom half v: 0.00..0.50)
    uv_console = (0.012, 0.022, 0.338, 0.478)
    uv_flap = (0.362, 0.242, 0.678, 0.478)
    uv_dark = (0.375, 0.035, 0.665, 0.205)
    uv_rear = (0.702, 0.022, 0.988, 0.478)

    # Shared Drinks atlas UVs (Mat 1)
    uv_backwall = (0.004, 0.004, 0.496, 0.496)
    uv_chrome = (0.51, 0.01, 0.57, 0.11)  # clean brushed aluminum region away from pull-tab
    uv_cantop = (0.54, 0.015, 0.71, 0.110)
    uv_shelf = (0.76, 0.01, 0.865, 0.115)
    uv_pet = (0.885, 0.01, 0.99, 0.115)

    hw = W * 0.5  # 0.45
    hd = D * 0.5  # 0.29

    # -------------------------------------------------------------------------
    # 1. LEVELING FEET & RECESSED BASE PLINTH (y = 0.00 .. 0.075)
    # -------------------------------------------------------------------------
    foot_r = 0.028
    for fx in (-hw + 0.075, hw - 0.075):
        for fz in (-hd + 0.075, hd - 0.075):
            add_uv_box(bm, uv_layer, fx - foot_r, fx + foot_r, 0.0, 0.034, fz - foot_r, fz + foot_r,
                       0, uv_dark, skip_faces=("top",))
    add_uv_box(bm, uv_layer, -hw + 0.032, hw - 0.032, 0.026, 0.078, -hd + 0.030, hd - 0.022,
               0, uv_dark, skip_faces=("top",))

    # -------------------------------------------------------------------------
    # 2. MAIN CABINET REAR/SIDE SHELL + BEVELED FRONT CORNERS (y = 0.075 .. 1.560)
    # -------------------------------------------------------------------------
    # Core back block (from z = -hd to z = +hd - 0.115) so front showcase & chute recesses never collide!
    z_core_front = hd - 0.115  # +0.175
    add_uv_box(bm, uv_layer, -hw, hw, 0.075, 1.560, -hd, z_core_front, 0,
               uv_front=uv_dark, uv_back=uv_rear, uv_left=uv_side, uv_right=uv_side,
               uv_top=uv_enamel, uv_bot=uv_dark, skip_faces=("front", "top"))

    # Left & Right front side pillars (z = z_core_front .. hd - 0.016, full height)
    # With chamfered front corner strips at x = +/- hw to +/- (hw - 0.016)
    bev = 0.016
    side_rail_w = 0.044  # outer vertical rails flanking showcase & chute

    # Left pillar (-X side) & Right pillar (+X side) outer sides + chamfered front edge
    for sign in (-1.0, 1.0):
        x_out = sign * hw
        x_bev = sign * (hw - bev)
        x_in = sign * (hw - side_rail_w)
        xa, xb = (x_out, x_in) if sign < 0 else (x_in, x_out)
        # Main side wall extension from z_core_front to hd - bev (maps front strip of side texture seamlessly!)
        # Actually map entire side cleanly in one continuous quad per side!
        # Let's skip outer left/right on the small pieces and draw 1 clean full-depth side panel + bevels!
    # Wait: redraw core box skipping left & right, then draw ONE continuous full-depth side face per side + clean front chamfer!
    bm.clear()
    uv_layer = bm.loops.layers.uv.new("UVMap")

    # Re-add feet & plinth
    for fx in (-hw + 0.075, hw - 0.075):
        for fz in (-hd + 0.075, hd - 0.075):
            add_uv_box(bm, uv_layer, fx - foot_r, fx + foot_r, 0.0, 0.034, fz - foot_r, fz + foot_r,
                       0, uv_dark, skip_faces=("top",))
    add_uv_box(bm, uv_layer, -hw + 0.032, hw - 0.032, 0.026, 0.078, -hd + 0.030, hd - 0.022,
               0, uv_dark, skip_faces=("top",))

    # Full-depth outer shell: Back, Left, Right, Bottom, Top roof + Chamfered front vertical edges!
    y_bot = 0.075
    y_top = 1.558
    z_back = -hd
    z_front = hd
    z_fbev = hd - bev
    x_l = -hw
    x_r = hw
    x_lb = -hw + bev
    x_rb = hw - bev

    # Back face (-Z)
    u0, v0, u1, v1 = uv_rear
    add_quad(bm, uv_layer,
             u_pt(x_r, y_bot, z_back), u_pt(x_l, y_bot, z_back), u_pt(x_l, y_top, z_back), u_pt(x_r, y_top, z_back),
             (u0, v0), (u1, v0), (u1, v1), (u0, v1), 0)

    # Bottom face (-Y)
    u0, v0, u1, v1 = uv_dark
    add_quad(bm, uv_layer,
             u_pt(x_l, y_bot, z_back), u_pt(x_r, y_bot, z_back), u_pt(x_r, y_bot, z_fbev), u_pt(x_l, y_bot, z_fbev),
             (u0, v0), (u1, v0), (u1, v1), (u0, v1), 0)

    # Full-depth Left (-X) & Right (+X) side panels (continuous seamless UV!)
    u0, v0, u1, v1 = uv_side
    add_quad(bm, uv_layer,
             u_pt(x_r, y_bot, z_fbev), u_pt(x_r, y_bot, z_back), u_pt(x_r, y_top, z_back), u_pt(x_r, y_top, z_fbev),
             (u0, v0), (u1, v0), (u1, v1), (u0, v1), 0)
    add_quad(bm, uv_layer,
             u_pt(x_l, y_bot, z_back), u_pt(x_l, y_bot, z_fbev), u_pt(x_l, y_top, z_fbev), u_pt(x_l, y_top, z_back),
             (u0, v0), (u1, v0), (u1, v1), (u0, v1), 0)

    # Front vertical 45-deg beveled corner chamfers (smooth glossy edge highlights!)
    eu0, ev0, eu1, ev1 = uv_enamel
    add_quad(bm, uv_layer,
             u_pt(x_rb, y_bot, z_front), u_pt(x_r, y_bot, z_fbev), u_pt(x_r, y_top, z_fbev), u_pt(x_rb, y_top, z_front),
             (eu0, ev0), (eu1, ev0), (eu1, ev1), (eu0, ev1), 0, smooth=True)
    add_quad(bm, uv_layer,
             u_pt(x_l, y_bot, z_fbev), u_pt(x_lb, y_bot, z_front), u_pt(x_lb, y_top, z_front), u_pt(x_l, y_top, z_fbev),
             (eu0, ev0), (eu1, ev0), (eu1, ev1), (eu0, ev1), 0, smooth=True)

    # Top Canopy Cap & Visor Overhang (y = 1.558 .. 1.580) — looks sleek from top-down MOBA camera!
    add_uv_box(bm, uv_layer, x_lb, x_rb, y_top, H, z_back + 0.008, z_front + 0.018, 0,
               uv_front=uv_enamel, uv_back=uv_enamel, uv_left=uv_enamel, uv_right=uv_enamel,
               uv_top=uv_enamel, uv_bot=uv_dark)
    # Rooftop dark technical cooling cap plate (adds crisp visual contrast from top-down camera!)
    add_uv_box(bm, uv_layer, x_lb + 0.055, x_rb - 0.055, H - 0.002, H + 0.012, z_back + 0.055, 0.06, 0,
               uv_front=uv_dark, uv_back=uv_dark, uv_left=uv_dark, uv_right=uv_dark,
               uv_top=uv_dark, skip_faces=("bot",))

    # -------------------------------------------------------------------------
    # 3. FRONT FACE ARCHITECTURE (z = z_front = +0.29)
    #    Remember: Viewer looking at +Z sees +X on LEFT and -X on RIGHT!
    # -------------------------------------------------------------------------
    # Vertical layout:
    #   Top visor bezel:       y = 1.534 .. 1.558
    #   Illuminated Header:    y = 1.384 .. 1.534  (recessed 0.014m)
    #   Upper mullion bar:     y = 1.352 .. 1.384
    #   Showcase Cavity:       y = 0.720 .. 1.352  (recessed 0.095m!)
    #   Middle Console Band:   y = 0.410 .. 0.720  (left painted stripe + right 3D coin/IC console!)
    #   Chute Top Mullion:     y = 0.372 .. 0.410
    #   Pickup Chute Cavity:   y = 0.135 .. 0.372  (recessed 0.105m with angled push flap!)
    #   Bottom Kick Rail:      y = 0.075 .. 0.135

    x_sh_l = -hw + 0.044  # -0.406 (viewer's right edge of showcase)
    x_sh_r =  hw - 0.044  # +0.406 (viewer's left edge of showcase)

    # Outer front painted rails & horizontal mullions (flush at z_front)
    # Left (-X, viewer's right) & Right (+X, viewer's left) vertical side frame strips
    add_uv_box(bm, uv_layer, x_lb, x_sh_l, y_bot, y_top, z_front - 0.018, z_front, 0, uv_enamel, skip_faces=("back", "left", "top", "bot"))
    add_uv_box(bm, uv_layer, x_sh_r, x_rb, y_bot, y_top, z_front - 0.018, z_front, 0, uv_enamel, skip_faces=("back", "right", "top", "bot"))
    # Horizontal frame bars
    add_uv_box(bm, uv_layer, x_sh_l, x_sh_r, 1.534, y_top, z_front - 0.018, z_front, 0, uv_enamel, skip_faces=("back", "left", "right", "top"))
    add_uv_box(bm, uv_layer, x_sh_l, x_sh_r, 1.352, 1.384, z_front - 0.020, z_front, 0, uv_enamel, skip_faces=("back", "left", "right"))
    add_uv_box(bm, uv_layer, x_sh_l, x_sh_r, 0.372, 0.410, z_front - 0.020, z_front, 0, uv_enamel, skip_faces=("back", "left", "right"))
    add_uv_box(bm, uv_layer, x_sh_l, x_sh_r, y_bot, 0.135, z_front - 0.020, z_front, 0, uv_enamel, skip_faces=("back", "left", "right", "bot"))

    # --- 3A. ILLUMINATED TOP BRAND HEADER SIGN (y = 1.384 .. 1.534) ---
    z_hdr = z_front - 0.014
    u0, v0, u1, v1 = uv_header
    add_quad(bm, uv_layer,
             u_pt(x_sh_l, 1.384, z_hdr), u_pt(x_sh_r, 1.384, z_hdr),
             u_pt(x_sh_r, 1.534, z_hdr), u_pt(x_sh_l, 1.534, z_hdr),
             (u0, v0), (u1, v0), (u1, v1), (u0, v1), 0)

    # --- 3B. MIDDLE SERVICE BAND (y = 0.410 .. 0.720) ---
    u0, v0, u1, v1 = uv_kick
    add_quad(bm, uv_layer,
             u_pt(x_sh_l, 0.410, z_front), u_pt(x_sh_r, 0.410, z_front),
             u_pt(x_sh_r, 0.720, z_front), u_pt(x_sh_l, 0.720, z_front),
             (u0, v0), (u1, v0), (u1, v1), (u0, v1), 0)

    # 3D Sculpted Payment & Control Console Box on VIEWER'S RIGHT side (x in [+0.055, +0.392], y in [0.428, 0.706])
    con_x0, con_x1 = 0.055, 0.392
    con_y0, con_y1 = 0.428, 0.706
    add_uv_box(bm, uv_layer, con_x0, con_x1, con_y0, con_y1, z_front - 0.002, z_front + 0.016, 0,
               uv_front=uv_console, uv_left=uv_dark, uv_right=uv_dark, uv_top=uv_dark, uv_bot=uv_dark,
               skip_faces=("back",))
    # Subtle 3D projecting bill-validator snout on the left-mid of the console
    add_uv_box(bm, uv_layer, con_x0 + 0.025, con_x1 - 0.145, con_y0 + 0.118, con_y0 + 0.142,
               z_front + 0.014, z_front + 0.028, 0, uv_dark, skip_faces=("back",))

    # --- 3C. DEEPLY RECESSED PICKUP CHUTE (y = 0.135 .. 0.372, x in [-0.365, +0.365]) ---
    ch_x0, ch_x1 = -0.365, 0.365
    ch_y0, ch_y1 = 0.135, 0.372
    ch_z_back = z_front - 0.110
    # Painted side fillers between x_sh_l..ch_x0 and ch_x1..x_sh_r
    add_uv_box(bm, uv_layer, x_sh_l, ch_x0, ch_y0, ch_y1, z_front - 0.020, z_front, 0, uv_enamel, skip_faces=("back", "left", "top", "bot"))
    add_uv_box(bm, uv_layer, ch_x1, x_sh_r, ch_y0, ch_y1, z_front - 0.020, z_front, 0, uv_enamel, skip_faces=("back", "right", "top", "bot"))
    # Brushed steel thin outer chute frame lip
    add_uv_box(bm, uv_layer, ch_x0 - 0.010, ch_x1 + 0.010, ch_y0 - 0.008, ch_y0 + 0.006, z_front - 0.012, z_front + 0.008, 1, uv_chrome, skip_faces=("back",))
    # Recessed dark interior cavity (inward-facing walls: back, floor, ceiling, left, right)
    du0, dv0, du1, dv1 = uv_dark
    # Chute backwall (faces +Z)
    add_quad(bm, uv_layer,
             u_pt(ch_x0, ch_y0, ch_z_back), u_pt(ch_x1, ch_y0, ch_z_back),
             u_pt(ch_x1, ch_y1, ch_z_back), u_pt(ch_x0, ch_y1, ch_z_back),
             (du1, dv0), (du0, dv0), (du0, dv1), (du1, dv1), 0)
    # Chute floor (faces +Y)
    add_quad(bm, uv_layer,
             u_pt(ch_x0, ch_y0, z_front), u_pt(ch_x1, ch_y0, z_front),
             u_pt(ch_x1, ch_y0, ch_z_back), u_pt(ch_x0, ch_y0, ch_z_back),
             (du0, dv0), (du1, dv0), (du1, dv1), (du0, dv1), 0)
    # Chute ceiling (faces -Y)
    add_quad(bm, uv_layer,
             u_pt(ch_x0, ch_y1, ch_z_back), u_pt(ch_x1, ch_y1, ch_z_back),
             u_pt(ch_x1, ch_y1, z_front), u_pt(ch_x0, ch_y1, z_front),
             (du0, dv0), (du1, dv0), (du1, dv1), (du0, dv1), 0)
    # Chute inner right wall at ch_x0 (faces +X)
    add_quad(bm, uv_layer,
             u_pt(ch_x0, ch_y0, z_front), u_pt(ch_x0, ch_y0, ch_z_back),
             u_pt(ch_x0, ch_y1, ch_z_back), u_pt(ch_x0, ch_y1, z_front),
             (du0, dv0), (du1, dv0), (du1, dv1), (du0, dv1), 0)
    # Chute inner left wall at ch_x1 (faces -X)
    add_quad(bm, uv_layer,
             u_pt(ch_x1, ch_y0, ch_z_back), u_pt(ch_x1, ch_y0, z_front),
             u_pt(ch_x1, ch_y1, z_front), u_pt(ch_x1, ch_y1, ch_z_back),
             (du0, dv0), (du1, dv0), (du1, dv1), (du0, dv1), 0)

    # Angled Smoked Acrylic Push-Flap Door ("とりだし口 / PUSH") slightly inset & tilted inward
    fu0, fv0, fu1, fv1 = uv_flap
    z_flap_top = z_front - 0.016
    z_flap_bot = z_front - 0.048
    add_quad(bm, uv_layer,
             u_pt(ch_x0 + 0.012, ch_y0 + 0.022, z_flap_bot), u_pt(ch_x1 - 0.012, ch_y0 + 0.022, z_flap_bot),
             u_pt(ch_x1 - 0.012, ch_y1 - 0.012, z_flap_top), u_pt(ch_x0 + 0.012, ch_y1 - 0.012, z_flap_top),
             (fu0, fv0), (fu1, fv0), (fu1, fv1), (fu0, fv1), 0)

    # -------------------------------------------------------------------------
    # 4. DEEPLY RECESSED ILLUMINATED DISPLAY SHOWCASE (y = 0.720 .. 1.352)
    #    Material 1 (Drinks/Showcase Atlas)
    # -------------------------------------------------------------------------
    sh_y0, sh_y1 = 0.720, 1.352
    sh_z_back = z_front - 0.095  # +0.195

    # Brushed Aluminum Inner Surround Frame around the showcase perimeter (protrudes +0.006m!)
    fw = 0.014
    add_uv_box(bm, uv_layer, x_sh_l, x_sh_r, sh_y1 - fw, sh_y1 + 0.004, z_front - 0.014, z_front + 0.006, 1, uv_chrome, skip_faces=("back",))
    add_uv_box(bm, uv_layer, x_sh_l, x_sh_r, sh_y0 - 0.004, sh_y0 + fw, z_front - 0.014, z_front + 0.006, 1, uv_chrome, skip_faces=("back",))
    add_uv_box(bm, uv_layer, x_sh_l - 0.004, x_sh_l + fw, sh_y0, sh_y1, z_front - 0.014, z_front + 0.006, 1, uv_chrome, skip_faces=("back",))
    add_uv_box(bm, uv_layer, x_sh_r - fw, x_sh_r + 0.004, sh_y0, sh_y1, z_front - 0.014, z_front + 0.006, 1, uv_chrome, skip_faces=("back",))

    # Illuminated Backwall (faces +Z)
    bu0, bv0, bu1, bv1 = uv_backwall
    ix0, ix1 = x_sh_l + fw * 0.8, x_sh_r - fw * 0.8
    iy0, iy1 = sh_y0 + fw * 0.8, sh_y1 - fw * 0.8
    add_quad(bm, uv_layer,
             u_pt(ix0, iy0, sh_z_back), u_pt(ix1, iy0, sh_z_back),
             u_pt(ix1, iy1, sh_z_back), u_pt(ix0, iy1, sh_z_back),
             (bu0, bv0), (bu1, bv0), (bu1, bv1), (bu0, bv1), 1)

    # Illuminated Inner Side Walls, Floor, Ceiling of Showcase Cavity
    su0, sv0, su1, sv1 = uv_shelf
    # Floor (+Y)
    add_quad(bm, uv_layer,
             u_pt(ix0, iy0, z_front), u_pt(ix1, iy0, z_front),
             u_pt(ix1, iy0, sh_z_back), u_pt(ix0, iy0, sh_z_back),
             (su0, sv0), (su1, sv0), (su1, sv1), (su0, sv1), 1)
    # Ceiling (-Y)
    add_quad(bm, uv_layer,
             u_pt(ix0, iy1, sh_z_back), u_pt(ix1, iy1, sh_z_back),
             u_pt(ix1, iy1, z_front), u_pt(ix0, iy1, z_front),
             (su0, sv0), (su1, sv0), (su1, sv1), (su0, sv1), 1)
    # Inner right wall at ix0 (+X)
    add_quad(bm, uv_layer,
             u_pt(ix0, iy0, z_front), u_pt(ix0, iy0, sh_z_back),
             u_pt(ix0, iy1, sh_z_back), u_pt(ix0, iy1, z_front),
             (su0, sv0), (su1, sv0), (su1, sv1), (su0, sv1), 1)
    # Inner left wall at ix1 (-X)
    add_quad(bm, uv_layer,
             u_pt(ix1, iy0, sh_z_back), u_pt(ix1, iy0, z_front),
             u_pt(ix1, iy1, z_front), u_pt(ix1, iy1, sh_z_back),
             (su0, sv0), (su1, sv0), (su1, sv1), (su0, sv1), 1)

    # -------------------------------------------------------------------------
    # 5. THREE TIERED 3D SHELVES, PRICE/BUTTON RAILS, AND 18 REAL 3D DRINKS!
    # -------------------------------------------------------------------------
    shelf_y_decks = [1.202, 0.996, 0.790]  # Top, Middle, Bottom shelf deck heights
    rail_h = 0.056
    z_rail_front = z_front - 0.012
    z_drink = (sh_z_back + z_rail_front) * 0.5 + 0.002
    lineup = THEME_LINEUPS[theme_idx]

    # 6 column centers from VIEWER'S LEFT (x0 = ix0) to VIEWER'S RIGHT (x1 = ix1)
    col_span = (ix1 - ix0) - 0.044
    col_xs = [ix0 + 0.022 + (c + 0.5) * (col_span / 6.0) for c in range(6)]

    # Rich, readable 3D bottle & can profiles: (y_off, radius, tag)
    pet_profile = [
        (0.000, 0.026, "label"),
        (0.012, 0.029, "label"),
        (0.084, 0.029, "label"),
        (0.090, 0.027, "pet"),
        (0.114, 0.017, "pet"),
        (0.124, 0.012, "cap"),
        (0.138, 0.012, "cap"),
    ]
    tall_can_profile = [
        (0.000, 0.027, "label"),
        (0.008, 0.030, "label"),
        (0.114, 0.030, "label"),
        (0.122, 0.026, "metal"),
        (0.126, 0.026, "metal"),
    ]
    short_can_profile = [
        (0.000, 0.025, "label"),
        (0.006, 0.027, "label"),
        (0.090, 0.027, "label"),
        (0.096, 0.024, "metal"),
        (0.100, 0.024, "metal"),
    ]

    for row_idx, y_deck in enumerate(shelf_y_decks):
        # Strip UV rect for this shelf row (in Drinks atlas bottom-right top: u 0.50..1.00, v 0.25..0.50)
        sv1 = 0.50 - row_idx * (0.25 / 3.0) - 0.002
        sv0 = 0.50 - (row_idx + 1) * (0.25 / 3.0) + 0.002
        uv_strip = (0.502, sv0, 0.998, sv1)

        # Horizontal shelf deck plate + front price/button fascia bar!
        add_uv_box(bm, uv_layer, ix0, ix1, y_deck - rail_h, y_deck, sh_z_back + 0.002, z_rail_front, 1,
                   uv_front=uv_strip, uv_top=uv_shelf, uv_bot=uv_shelf, uv_left=uv_shelf, uv_right=uv_shelf,
                   skip_faces=("back", "left", "right"))

        # 6 Real 3D Drinks + 6 Raised 3D Selection Buttons along this shelf!
        for c in range(6):
            cx = col_xs[c]
            drink_id = lineup[row_idx][c]
            lbl_uv = drink_label_uv(drink_id)
            cap_uv = cap_swatch_uv(DRINK_CAP.get(drink_id, 6))

            if row_idx == 0:
                # Top shelf: 500ml PET bottles
                add_lathe_cylinder(bm, uv_layer, cx, y_deck, z_drink, pet_profile, segs=10, mat_idx=1,
                                   label_uv=lbl_uv, top_uv=uv_cantop, cap_uv=cap_uv, pet_uv=uv_pet,
                                   label_ring_range=(0, 3))
            elif row_idx == 1:
                # Mid shelf: tall 350/500ml cans
                add_lathe_cylinder(bm, uv_layer, cx, y_deck, z_drink, tall_can_profile, segs=10, mat_idx=1,
                                   label_uv=lbl_uv, top_uv=uv_cantop, label_ring_range=(0, 3))
            else:
                # Bottom shelf: 3 hot coffee short cans (left) + 3 cold bottles/cans (right)
                if c < 3:
                    add_lathe_cylinder(bm, uv_layer, cx, y_deck, z_drink, short_can_profile, segs=10, mat_idx=1,
                                       label_uv=lbl_uv, top_uv=uv_cantop, label_ring_range=(0, 3))
                else:
                    add_lathe_cylinder(bm, uv_layer, cx, y_deck, z_drink, pet_profile, segs=10, mat_idx=1,
                                       label_uv=lbl_uv, top_uv=uv_cantop, cap_uv=cap_uv, pet_uv=uv_pet,
                                       label_ring_range=(0, 3))

            # Subtle raised 3D push-button cap on right half of each column's fascia strip!
            bx0 = cx + (col_span / 6.0) * 0.02
            bx1 = cx + (col_span / 6.0) * 0.42
            by0 = y_deck - rail_h + 0.006
            by1 = y_deck - rail_h * 0.50
            # Sample exact matching UV sub-rect of the button from the strip!
            bu0_btn = 0.502 + ((c + 0.52) / 6.0) * 0.496
            bu1_btn = 0.502 + ((c + 0.94) / 6.0) * 0.496
            bv0_btn = sv0 + (sv1 - sv0) * 0.08
            bv1_btn = sv0 + (sv1 - sv0) * 0.48
            add_uv_box(bm, uv_layer, bx0, bx1, by0, by1, z_rail_front - 0.002, z_rail_front + 0.007, 1,
                       uv_front=(bu0_btn, bv0_btn, bu1_btn, bv1_btn), uv_left=uv_shelf, uv_right=uv_shelf,
                       uv_top=uv_shelf, uv_bot=uv_shelf, skip_faces=("back",))

    # Triangulate cleanly (preserving exact explicit face winding for open recessed cavities!)
    bmesh.ops.triangulate(bm, faces=bm.faces)

    mesh = bpy.data.meshes.new(name)
    bm.to_mesh(mesh)
    bm.free()

    mesh.materials.append(mat_cabinet)
    mesh.materials.append(mat_drinks)

    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    return obj


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)

    mat_cab = bpy.data.materials.new("FuyukiVendingCabinet")
    mat_cab.use_nodes = True
    mat_drk = bpy.data.materials.new("FuyukiVendingDrinks")
    mat_drk.use_nodes = True

    variant_names = [
        "Vending_White",
        "Vending_Red",
        "Vending_Blue",
        "Vending_Green",
        "Vending_Yellow",
    ]
    objs = []
    for idx, vname in enumerate(variant_names):
        obj = build_variant(vname, idx, mat_cab, mat_drk)
        # Keep each variant at origin (each is its own named sub-mesh inside the FBX!)
        obj.location = (0.0, 0.0, 0.0)
        objs.append(obj)
        print(f"Built {vname}: verts={len(obj.data.vertices)}, tris={len(obj.data.polygons)}")

    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.fbx(
        filepath=OUT_FBX,
        use_selection=True,
        apply_scale_options="FBX_SCALE_ALL",
        axis_forward="-Z",
        axis_up="Y",
        bake_space_transform=True,
        use_mesh_modifiers=True,
        mesh_smooth_type="FACE",
        use_tspace=True,
        path_mode="AUTO",
        embed_textures=False,
    )
    print(f"Exported {OUT_FBX}")


if __name__ == "__main__":
    main()
