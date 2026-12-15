# Kontrol noktasi modelleme yardimcilari (Blender). exec(open(...).read()) ile yuklenir.
import bpy, bmesh, math, random
from mathutils import Vector as V, Matrix


def mat(name, color, rough=0.6, metal=0.0, emit=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True
    b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*color, 1)
    b.inputs['Roughness'].default_value = rough
    b.inputs['Metallic'].default_value = metal
    if emit:
        b.inputs['Emission Color'].default_value = (*emit, 1)
        b.inputs['Emission Strength'].default_value = 5
    return m


class MB:
    """Kucuk bmesh kurucu: yuz, tup, kutu; UV ve malzeme indeksiyle."""

    def __init__(s, name, mats):
        s.name = name; s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap'); s.mats = mats

    def face(s, vs, uvs, mi):
        f = s.bm.faces.new([s.bm.verts.new(V(v)) for v in vs]); f.material_index = mi
        for l, u in zip(f.loops, uvs): l[s.uv].uv = u
        return f

    def tube(s, pts, r, sides, mi, cap=False, uscale=1.0):
        pts = [V(p) for p in pts]; rings = []; acc = 0
        for i, p in enumerate(pts):
            t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
            up = V((0, 0, 1)) if abs(t.z) < 0.9 else V((1, 0, 0))
            a = t.cross(up).normalized(); b = t.cross(a)
            if i: acc += (p - pts[i - 1]).length
            rr = r(i / max(1, len(pts) - 1)) if callable(r) else r
            rings.append(([s.bm.verts.new(p + (a * math.cos(k / sides * 6.2832) + b * math.sin(k / sides * 6.2832)) * rr) for k in range(sides)], acc))
        for i in range(len(rings) - 1):
            (r0, a0), (r1, a1) = rings[i], rings[i + 1]
            for k in range(sides):
                k2 = (k + 1) % sides
                f = s.bm.faces.new((r0[k], r0[k2], r1[k2], r1[k])); f.material_index = mi
                for l, u in zip(f.loops, ((k / sides * uscale, a0), ((k + 1) / sides * uscale, a0), ((k + 1) / sides * uscale, a1), (k / sides * uscale, a1))):
                    l[s.uv].uv = u
        if cap:
            for rr, rev in ((rings[0][0], True), (rings[-1][0], False)):
                f = s.bm.faces.new(rr[::-1] if rev else rr); f.material_index = mi
                for l in f.loops: l[s.uv].uv = (0.5, 0.5)

    def box(s, c, size, mi, uvs=1.0, faces='all', rot=None):
        c = V(c); hx, hy, hz = (x / 2 for x in size)
        R = rot or Matrix.Identity(3)
        F = {
            '+z': [(-hx, -hy, hz), (hx, -hy, hz), (hx, hy, hz), (-hx, hy, hz)],
            '-z': [(-hx, hy, -hz), (hx, hy, -hz), (hx, -hy, -hz), (-hx, -hy, -hz)],
            '-y': [(-hx, -hy, -hz), (hx, -hy, -hz), (hx, -hy, hz), (-hx, -hy, hz)],
            '+y': [(hx, hy, -hz), (-hx, hy, -hz), (-hx, hy, hz), (hx, hy, hz)],
            '+x': [(hx, -hy, -hz), (hx, hy, -hz), (hx, hy, hz), (hx, -hy, hz)],
            '-x': [(-hx, hy, -hz), (-hx, -hy, -hz), (-hx, -hy, hz), (-hx, hy, hz)],
        }
        AX = {'+z': (0, 1), '-z': (0, 1), '-y': (0, 2), '+y': (0, 2), '+x': (1, 2), '-x': (1, 2)}
        out = []
        for k, p in F.items():
            if faces != 'all' and k not in faces: continue
            mi_ = mi.get(k, mi.get('*', 0)) if isinstance(mi, dict) else mi
            ax = AX[k]
            out.append(s.face([c + R @ V(q) for q in p], [((q[ax[0]] + hx * (ax[0] == 0) + hy * (ax[0] == 1)) * uvs, (q[ax[1]] + (hy if ax[1] == 1 else hz)) * uvs) for q in p], mi_))
        return out

    def done(s, smooth=False):
        bmesh.ops.remove_doubles(s.bm, verts=s.bm.verts, dist=1e-5)
        old = bpy.data.objects.get(s.name)
        if old: bpy.data.objects.remove(old)
        me = bpy.data.meshes.get(s.name)
        if me: bpy.data.meshes.remove(me)
        me = bpy.data.meshes.new(s.name); s.bm.to_mesh(me); s.bm.free()
        for m in s.mats: me.materials.append(m)
        for p in me.polygons: p.use_smooth = smooth
        ob = bpy.data.objects.new(s.name, me); bpy.context.scene.collection.objects.link(ob)
        return ob
