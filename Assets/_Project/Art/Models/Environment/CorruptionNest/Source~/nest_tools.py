# Bozulma - Bozulma Yuvasi parcalari icin Blender ureticileri.
# Kullanim (Blender MCP):
#   exec(open(r'D:\Unitty\FPSSurvivalGame\Assets\_Project\Art\Models\Environment\CorruptionNest\Source~\nest_tools.py').read())
#   N = bpy.app.driver_namespace['nest']
import bpy, bmesh, math, random, os
from mathutils import Vector, Quaternion, noise

TAU = math.tau
MAT_FIBER, MAT_GLOW, MAT_FLESH, MAT_MEMBRANE = 0, 1, 2, 3
MAT_NAMES = ['M_Nest_Fiber', 'M_Nest_Glow', 'M_Nest_Flesh', 'M_Nest_Membrane']


def frames(pts):
    """Paralel tasima ile egri boyunca (T, N, B) cerceveleri - halkalar burulmaz."""
    T = []
    for i in range(len(pts)):
        d = pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]
        T.append(d.normalized() if d.length > 1e-6 else Vector((0, 0, 1)))
    N = [T[0].orthogonal().normalized()]
    for i in range(1, len(pts)):
        q = T[i - 1].rotation_difference(T[i])
        N.append((q @ N[-1]).normalized())
    B = [T[i].cross(N[i]) for i in range(len(pts))]
    return T, N, B


def tube(bm, uv, pts, rads, seg=6, vscale=0.6, mat=MAT_FIBER, cap=True):
    T, N, B = frames(pts)
    L = [0.0]
    for i in range(1, len(pts)): L.append(L[-1] + (pts[i] - pts[i - 1]).length)
    rings = []
    for i, p in enumerate(pts):
        rings.append([bm.verts.new(p + (N[i] * math.cos(TAU * j / seg) + B[i] * math.sin(TAU * j / seg)) * rads[i]) for j in range(seg)])
    for i in range(len(pts) - 1):
        for j in range(seg):
            j2 = (j + 1) % seg
            f = bm.faces.new((rings[i][j], rings[i][j2], rings[i + 1][j2], rings[i + 1][j]))
            f.material_index = mat; f.smooth = True
            for loop, (u, v) in zip(f.loops, ((j / seg, L[i]), ((j + 1) / seg, L[i]), ((j + 1) / seg, L[i + 1]), (j / seg, L[i + 1]))):
                loop[uv].uv = (u, v * vscale)
    if cap:
        for ring, end, i in ((rings[0], pts[0] - T[0] * rads[0] * 0.8, 0), (rings[-1], pts[-1] + T[-1] * rads[-1] * 0.8, len(pts) - 1)):
            c = bm.verts.new(end)
            for j in range(seg):
                f = bm.faces.new((ring[j], ring[(j + 1) % seg], c) if i else (ring[(j + 1) % seg], ring[j], c))
                f.material_index = mat; f.smooth = True
                for loop in f.loops: loop[uv].uv = (0.5, L[i] * vscale)
    return rings


def blob(bm, uv, center, radius, squash=(1, 1, 1), rough=0.25, freq=1.6, seed=0, mat=MAT_FLESH, subdiv=3):
    vs = bmesh.ops.create_icosphere(bm, subdivisions=subdiv, radius=1.0)['verts']
    faces = {f for v in vs for f in v.link_faces}
    off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
    for v in vs:
        d = v.co.normalized()
        k = 1 + rough * noise.noise(d * freq + off) + rough * 0.4 * noise.noise(d * freq * 3 + off)
        v.co = center + Vector((d.x * squash[0], d.y * squash[1], d.z * squash[2])) * radius * k
    for f in faces:
        f.material_index = mat; f.smooth = True
        for loop in f.loops:
            d = (loop.vert.co - center).normalized()
            loop[uv].uv = (0.5 + math.atan2(d.y, d.x) / TAU, d.z * 0.5 + 0.5)
    return vs


def nodules(bm, uv, surface_pts, n, rmin, rmax, rnd):
    for _ in range(n):
        p, nrm = rnd.choice(surface_pts)
        r = rnd.uniform(rmin, rmax)
        vs = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=r)['verts']
        for v in vs: v.co = v.co + p + nrm * r * 0.25
        for f in {f for v in vs for f in v.link_faces}:
            f.material_index = MAT_GLOW; f.smooth = True
            for loop in f.loops: loop[uv].uv = (0.5, 0.5)


def bundle(bm, uv, center, radius, strands, strand_r, twist=1.2, jitter=0.15, rnd=None, seg=6, core=0.55, surf=None, glow_veins=0):
    """Merkez egri etrafinda burulmus lif demeti. radius/strand_r: t (0..1) -> deger fonksiyonlari."""
    rnd = rnd or random.Random(1)
    T, N, B = frames(center)
    n = len(center)
    if core > 0:
        tube(bm, uv, center, [radius(i / (n - 1)) * core for i in range(n)], seg=8, mat=MAT_FLESH)
    for k in range(strands):
        a0 = rnd.uniform(0, TAU); rf = rnd.uniform(0.55, 1.0); tw = twist * rnd.uniform(0.7, 1.3) * (1 if rnd.random() < 0.8 else -1)
        t0 = rnd.uniform(0, 0.12); t1 = rnd.uniform(0.82, 1.0); sr = strand_r * rnd.uniform(0.6, 1.25)
        pts, rads = [], []
        for i in range(n):
            t = i / (n - 1)
            if t < t0 or t > t1: continue
            a = a0 + tw * TAU * t + 0.5 * noise.noise(Vector((k * 1.3, t * 4, 0.5)))
            R = radius(t) * rf * (1 + jitter * noise.noise(Vector((k * 0.7, t * 6, 2.0))))
            p = center[i] + (N[i] * math.cos(a) + B[i] * math.sin(a)) * R
            pts.append(p); rads.append(sr * strand_r_profile(t, t0, t1) * (radius(t) / max(radius(0), 1e-3)) ** 0.35)
            if surf is not None and rnd.random() < 0.3:
                surf.append((p + (p - center[i]).normalized() * sr, (p - center[i]).normalized()))
        if len(pts) >= 3:
            tube(bm, uv, pts, rads, seg=seg, mat=MAT_FIBER)
    for k in range(glow_veins):
        a0 = rnd.uniform(0, TAU); tw = twist * rnd.uniform(0.8, 1.2)
        pts, rads = [], []
        for i in range(n):
            t = i / (n - 1)
            if t > 0.9: continue
            a = a0 + tw * TAU * t
            p = center[i] + (N[i] * math.cos(a) + B[i] * math.sin(a)) * radius(t) * 1.02
            pts.append(p); rads.append(strand_r * 0.28)
        if len(pts) >= 3: tube(bm, uv, pts, rads, seg=4, mat=MAT_GLOW)


def strand_r_profile(t, t0, t1):
    u = (t - t0) / max(t1 - t0, 1e-3)
    return 0.35 + 0.65 * math.sin(min(1.0, u * 1.15) * math.pi * 0.5) ** 0.6 * (1 - 0.6 * max(0.0, u - 0.75) / 0.25)


def curve(p0, p1, bend=Vector((0, 0, 0)), n=24, wobble=0.0, seed=0):
    pts = []
    for i in range(n):
        t = i / (n - 1)
        p = p0.lerp(p1, t) + bend * math.sin(math.pi * t)
        if wobble:
            p += Vector((noise.noise(Vector((t * 3, seed, 0))), noise.noise(Vector((t * 3, seed, 5))), noise.noise(Vector((t * 3, seed, 9))))) * wobble
        pts.append(p)
    return pts


def path(ctrl, n=28):
    """Catmull-Rom ile kontrol noktalarindan yumusak egri."""
    P = [Vector(c) for c in ctrl]
    P = [P[0] * 2 - P[1]] + P + [P[-1] * 2 - P[-2]]
    out = []
    segs = len(P) - 3
    for s in range(segs):
        p0, p1, p2, p3 = P[s:s + 4]
        steps = max(2, n // segs)
        for k in range(steps):
            t = k / steps
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(P[-2])
    return out


def ensure_materials():
    mats = []
    defs = {
        'M_Nest_Fiber': ((0.06, 0.035, 0.032), 0.3, None),
        'M_Nest_Glow': ((0.2, 0.55, 0.42), 0.4, ((0.42, 1.0, 0.78), 5.0)),
        'M_Nest_Flesh': ((0.11, 0.045, 0.04), 0.22, None),
        'M_Nest_Membrane': ((0.36, 0.33, 0.26), 0.15, ((0.42, 1.0, 0.78), 0.6)),
    }
    for name in MAT_NAMES:
        m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
        m.use_nodes = True
        b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
        col, rough, em = defs[name]
        b.inputs['Base Color'].default_value = (*col, 1); b.inputs['Roughness'].default_value = rough
        if em:
            b.inputs['Emission Color'].default_value = (*em[0], 1); b.inputs['Emission Strength'].default_value = em[1]
        mats.append(m)
    return mats


def build(name, fn, seed=1):
    """fn(bm, uv, rnd) geometriyi uretir -> obje (orijin: zemin merkezi)."""
    old = bpy.data.objects.get(name)
    if old: bpy.data.objects.remove(old)
    bm = bmesh.new(); uv = bm.loops.layers.uv.new('UVMap')
    fn(bm, uv, random.Random(seed))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in ensure_materials(): me.materials.append(m)
    ob = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(ob)
    return ob


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def preview_setup():
    sc = bpy.context.scene
    if 'Prev_Cam' not in bpy.data.objects:
        cam = bpy.data.objects.new('Prev_Cam', bpy.data.cameras.new('Prev_Cam')); sc.collection.objects.link(cam)
        for nm, typ, loc, energy, col in (('Moon', 'SUN', (5, -8, 12), 1.2, (0.6, 0.7, 1.0)), ('Rim', 'SUN', (-6, 10, 4), 0.8, (0.5, 0.8, 1.0))):
            L = bpy.data.objects.new(nm, bpy.data.lights.new(nm, typ)); L.data.energy = energy; L.data.color = col
            L.location = loc; L.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat('-Z', 'Y').to_euler(); sc.collection.objects.link(L)
        g = bpy.data.objects.new('NestGlow', bpy.data.lights.new('NestGlow', 'POINT')); g.data.energy = 900; g.data.color = (0.42, 1, 0.78)
        g.location = (0, 0, 2.5); sc.collection.objects.link(g)
        gr = bpy.data.objects.new('Ground', bpy.data.meshes.new('Ground')); sc.collection.objects.link(gr)
        bm = bmesh.new(); bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=40); bm.to_mesh(gr.data); bm.free()
        gm = bpy.data.materials.new('Prev_Ground'); gm.use_nodes = True
        next(n for n in gm.node_tree.nodes if n.type == 'BSDF_PRINCIPLED').inputs['Base Color'].default_value = (0.05, 0.05, 0.045, 1)
        gr.data.materials.append(gm)
    w = sc.world or bpy.data.worlds.new('World'); sc.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs['Color'].default_value = (0.01, 0.012, 0.02, 1)
    sc.render.engine = 'BLENDER_EEVEE_NEXT' if 'BLENDER_EEVEE_NEXT' in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items] else 'BLENDER_EEVEE'
    sc.view_settings.view_transform = 'AgX'; sc.view_settings.exposure = 0.0


def shot(path, target, offset, lens=35, res=(640, 420)):
    sc = bpy.context.scene; cam = bpy.data.objects['Prev_Cam']
    c = Vector(target); cam.location = c + Vector(offset)
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens
    sc.camera = cam; sc.render.resolution_x, sc.render.resolution_y = res; sc.render.filepath = path
    bpy.ops.render.render(write_still=True)


bpy.app.driver_namespace['nest'] = {k: v for k, v in globals().items() if not k.startswith('__')}
