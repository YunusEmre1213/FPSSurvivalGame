"""
Bozulma - birinci sahis kol animasyon araclari (Blender).

HeldItem_Animations.blend acikken Blender'da calistir:
    exec(open(r'.../Source~/bozulma_fp_tools.py').read())
Fonksiyonlar bpy.app.driver_namespace['fp'] icine konur.

Kurallar (Unity tarafiyla ayni):
- FP_Cam: goz (x=-0.003, y=0.181, z=1.565), +Y'ye bakar, dikey FOV 65.
- Kamera uzayi koordinatlari: (sag, yukari, ileri) metre.
- Esya cercevesi: GripPoint (kavrama merkezi), GripAxis (bas parmak yonu), GripForward (parmak eklemleri yonu).
"""
import bpy, math, itertools
from mathutils import Vector, Matrix, Quaternion, Euler

RIG_NAME = 'Bozulma_Rig'
FING = ['Index', 'Middle', 'Ring', 'Little']
SEGS = ['Proximal', 'Intermediate', 'Distal']


def rig():
    return bpy.data.objects[RIG_NAME]


def W():
    return rig().matrix_world


# ---------------------------------------------------------------- kamera
def cam_frame():
    cam = bpy.data.objects['FP_Cam']
    bpy.context.view_layer.update()
    R3 = cam.matrix_world.to_3x3()
    return {'pos': cam.matrix_world.translation.copy(), 'right': R3 @ Vector((1, 0, 0)),
            'up': R3 @ Vector((0, 1, 0)), 'fwd': R3 @ Vector((0, 0, -1))}


CAM = None


def cam_pt(v):
    return CAM['pos'] + CAM['right'] * v[0] + CAM['up'] * v[1] + CAM['fwd'] * v[2]


def cam_dir(v):
    return (CAM['right'] * v[0] + CAM['up'] * v[1] + CAM['fwd'] * v[2]).normalized()


def to_cam(v):
    return (v.dot(CAM['right']), v.dot(CAM['up']), v.dot(CAM['fwd']))


def basis(yv, zv):
    """Kemik/obje matrisi: Y ekseni = yv (tam), Z = zv'nin dik bileseni."""
    yv = yv.normalized(); zv = (zv - yv * zv.dot(yv)).normalized(); xv = yv.cross(zv)
    return Matrix((xv, yv, zv)).transposed()


# ---------------------------------------------------------------- IK
def mute(v):
    r = rig()
    for s in ('Right', 'Left'):
        r.pose.bones[f'{s}LowerArm'].constraints['HP_IK'].mute = v
        r.pose.bones[f'{s}Hand'].constraints['HP_ROT'].mute = v


def reset_pose():
    for pb in rig().pose.bones:
        pb.rotation_mode = 'QUATERNION'
        pb.rotation_quaternion = (1, 0, 0, 0); pb.location = (0, 0, 0); pb.scale = (1, 1, 1)
    bpy.context.view_layer.update()


def set_hand_target(side, M, pole_cam):
    bpy.data.objects[f'IK_{side}'].matrix_world = M
    bpy.data.objects[f'Pole_{side}'].location = cam_pt(pole_cam)


def rest_hand(side):
    r = rig(); w = W()
    sh = w @ r.pose.bones[f'{side}UpperArm'].head
    sx = -1 if side == 'Left' else 1
    bpy.data.objects[f'IK_{side}'].matrix_world = Matrix.Translation(sh + Vector((0.06 * sx, 0.06, -0.50))) @ \
        basis(Vector((0, 0.15, -1)), Vector((sx, 0, 0))).to_4x4()
    bpy.data.objects[f'Pole_{side}'].location = sh + Vector((0.2 * sx, -0.4, -0.3))


def set_fingers(side, curls, splay=None):
    """curls: [index, middle, ring, little] derece (negatif = avuca dogru). splay: Z ekseni etrafinda acilma."""
    r = rig()
    for i, (f, c) in enumerate(zip(FING, curls)):
        for k, g in enumerate(SEGS):
            q = Quaternion(Vector((1, 0, 0)), math.radians(c * (1.0 if k == 0 else 1.1)))
            if splay and k == 0:
                q = Quaternion(Vector((0, 0, 1)), math.radians(splay[i])) @ q
            r.pose.bones[f'{side}{f}{g}'].rotation_quaternion = q


def set_thumb(side, qs):
    r = rig()
    for g, q in zip(SEGS, qs or [(1, 0, 0, 0)] * 3):
        r.pose.bones[f'{side}Thumb{g}'].rotation_quaternion = Quaternion(q)


def hand_axes(side):
    m = (W() @ rig().pose.bones[f'{side}Hand'].matrix).to_3x3()
    return m.col[0].normalized(), m.col[1].normalized(), m.col[2].normalized()


def reach_error(side):
    return (bpy.data.objects[f'IK_{side}'].matrix_world.translation - W() @ rig().pose.bones[f'{side}Hand'].head).length


def wrist_bend(side):
    r = rig(); w = W()
    la = w @ r.pose.bones[f'{side}LowerArm'].matrix; hb = w @ r.pose.bones[f'{side}Hand'].matrix
    y = (la.to_3x3().inverted() @ hb.to_3x3()) @ Vector((0, 1, 0))
    return math.degrees(math.acos(max(-1, min(1, y.y))))


def opt_thumb(side, target):
    r = rig(); w = W()
    tp, ti, td = (r.pose.bones[f'{side}Thumb{g}'] for g in SEGS)
    best = None
    for ax, ay, az in itertools.product(range(-60, 61, 15), range(-45, 46, 15), range(-90, 91, 15)):
        q = Euler((math.radians(ax), math.radians(ay), math.radians(az))).to_quaternion()
        tp.rotation_quaternion = q; ti.rotation_quaternion = (1, 0, 0, 0); td.rotation_quaternion = (1, 0, 0, 0)
        bpy.context.view_layer.update()
        d = ((w @ td.tail) - target).length
        if best is None or d < best[0]: best = (d, q.copy())
    tp.rotation_quaternion = best[1]
    best2 = (best[0], Quaternion())
    for bx, bz in itertools.product(range(-50, 51, 10), range(-50, 51, 10)):
        q2 = Euler((math.radians(bx), 0, math.radians(bz))).to_quaternion()
        ti.rotation_quaternion = q2; td.rotation_quaternion = q2.slerp(Quaternion(), 0.5)
        bpy.context.view_layer.update()
        d = ((w @ td.tail) - target).length
        if d < best2[0]: best2 = (d, q2.copy())
    q2 = best2[1]
    return [tuple(best[1]), tuple(q2), tuple(q2.slerp(Quaternion(), 0.5))], round(best2[0], 4)


ARM = []
for _s in ('Left', 'Right'):
    ARM += [f'{_s}Shoulder', f'{_s}UpperArm', f'{_s}LowerArm', f'{_s}Hand']
    for _f in ['Thumb'] + FING:
        for _g in SEGS:
            ARM.append(f'{_s}{_f}{_g}')


def key_current(frame):
    """IK ile cozulmus mevcut pozu FK anahtar kare olarak isler."""
    r = rig()
    bpy.context.view_layer.update()
    vis = {n: r.pose.bones[n].matrix.copy() for n in ARM}
    mute(True)
    for n in ARM:
        r.pose.bones[n].matrix = vis[n]; bpy.context.view_layer.update()
    for n in ARM:
        r.pose.bones[n].keyframe_insert('rotation_quaternion', frame=frame, group=n)
    mute(False)


def new_action(name, length):
    a = bpy.data.actions.get(name)
    if a: bpy.data.actions.remove(a)
    a = bpy.data.actions.new(name); a.use_fake_user = True
    r = rig()
    if not r.animation_data: r.animation_data_create()
    r.animation_data.action = a
    a.frame_range = (0, length); a.use_frame_range = True
    return a


# ---------------------------------------------------------------- render
def fp_meshes():
    return [o for o in bpy.data.collections['FP_Arms'].objects if o.type == 'MESH']


def render_fp(path, res=(400, 225), angle=None, rot=None, visible_extra=()):
    scene = bpy.context.scene; cam = bpy.data.objects['FP_Cam']; r = rig()
    fps = fp_meshes()
    body = [o for o in bpy.data.objects if o.type == 'MESH' and o.parent == r and o not in fps]
    old = (scene.camera, scene.render.resolution_x, scene.render.resolution_y, scene.render.filepath,
           cam.data.angle_y, cam.rotation_euler.copy())
    saved = [(o, o.hide_render) for o in body + fps]
    for o in body: o.hide_render = True
    for o in fps: o.hide_render = False
    if angle: cam.data.angle_y = math.radians(angle)
    if rot: cam.rotation_euler = rot
    scene.camera = cam; scene.render.resolution_x, scene.render.resolution_y = res; scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    for o, h in saved: o.hide_render = h
    scene.camera, scene.render.resolution_x, scene.render.resolution_y, scene.render.filepath, cam.data.angle_y, cam.rotation_euler = old


def show_only_roots(names):
    """HeldProps ve Smoke koleksiyonlarindaki kok objelerden sadece verilenleri gorunur yapar."""
    for cname in ('HeldProps', 'SmokeProps'):
        c = bpy.data.collections.get(cname)
        if not c: continue
        for o in c.objects:
            top = o
            while top.parent and top.parent.name != RIG_NAME: top = top.parent
            vis = top.name in names
            o.hide_render = not vis; o.hide_viewport = not vis


def init():
    global CAM
    CAM = cam_frame()
    mute(False)
    return CAM


ns = dict((k, v) for k, v in globals().items() if not k.startswith('__'))
bpy.app.driver_namespace['fp'] = ns
