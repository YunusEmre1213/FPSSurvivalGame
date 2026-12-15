# Bozulma - dusman modelleri icin Blender yardimcilari.
# Kullanim (Blender Python):  exec(open(PATH).read()); T = bpy.app.driver_namespace['enemy']
import bpy, math, os
from mathutils import Quaternion, Vector

X, Y, Z = (1, 0, 0), (0, 1, 0), (0, 0, 1)
TAU = 2 * math.pi
SCRATCH = r'C:\Users\HP\AppData\Local\Temp\claude\6a960d9066c24399\70a7e42c-47ec-4ab5-afde-debe0549a621\scratchpad'
MESHES = ['BP_Harness_LOD0', 'CH_Body_LOD0', 'CL_Boots_LOD0', 'CL_Gloves_LOD0', 'CL_Jacket_LOD0',
          'CL_Sweater_Scarf_LOD0', 'CL_Trousers_LOD0', 'Oncu_Maw', 'Oncu_Teeth', 'Oncu_Fibers']


def rig():
    return bpy.data.objects['Bozulma_Rig']


def seg(t, a, b):
    v = max(0.0, min(1.0, (t - a) / (b - a)))
    return v * v * (3 - 2 * v)


def reset_pose():
    r = rig()
    if r.animation_data: r.animation_data.action = None
    for b in r.pose.bones:
        b.rotation_mode = 'QUATERNION'
        b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0); b.scale = (1, 1, 1)
    bpy.context.view_layer.update()


def apply(spec, hips=(0, 0, 0), fingers=1.0, curl=(-18, -8)):
    """spec: [(bone, world_axis, degrees)] in order. Rotations are about world axes measured in rest space."""
    r = rig(); pb = r.pose.bones
    for b in pb:
        b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
    for bone, ax, deg in spec:
        b = pb[bone]
        M = (r.matrix_world @ b.bone.matrix_local).to_3x3()
        a = (M.inverted() @ Vector(ax)).normalized()
        b.rotation_quaternion = Quaternion(a, math.radians(deg)) @ b.rotation_quaternion
    hb = pb['Hips']
    M = (r.matrix_world @ hb.bone.matrix_local).to_3x3()
    hb.location = M.inverted() @ Vector(hips)
    for s in ('Right', 'Left'):
        for f in ('Index', 'Middle', 'Ring', 'Little'):
            for k, g in enumerate(('Proximal', 'Intermediate', 'Distal')):
                n = f'{s}{f}{g}'
                if n in pb:
                    pb[n].rotation_quaternion = Quaternion(Vector((1, 0, 0)), math.radians((curl[0] + curl[1] * k) * fingers))
    bpy.context.view_layer.update()


def make(name, frames, fn, loop):
    r = rig(); pb = r.pose.bones
    act = bpy.data.actions.get(name)
    if act: bpy.data.actions.remove(act)
    act = bpy.data.actions.new(name); act.use_fake_user = True
    r.animation_data_create(); r.animation_data.action = act
    for f in range(frames + 1):
        spec, hips, fing = fn(f / frames, f)
        apply(spec, hips, fing)
        for b in pb: b.keyframe_insert('rotation_quaternion', frame=f)
        pb['Hips'].keyframe_insert('location', frame=f)
    act.frame_range = (0, frames); act.use_frame_range = True
    return act


def shot(path, target, offset, lens=50, res=(400, 560)):
    scene = bpy.context.scene; cam = bpy.data.objects['Preview_Cam']
    c = Vector(target); cam.location = c + Vector(offset)
    cam.rotation_euler = (c - cam.location).to_track_quat('-Z', 'Y').to_euler(); cam.data.lens = lens
    cam.data.clip_start = 0.001
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = res
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def night_lights(on=True, _saved={}):
    L = {o.name: o for o in bpy.data.objects if o.type == 'LIGHT'}
    if on:
        for n, o in L.items(): _saved[n] = (o.data.energy, tuple(o.data.color))
        if 'Key' in L: L['Key'].data.energy = 60; L['Key'].data.color = (0.75, 0.85, 1.0)
        if 'Fill' in L: L['Fill'].data.energy = 6
        if 'Rim' in L: L['Rim'].data.energy = 260; L['Rim'].data.color = (0.7, 0.9, 1.0)
        bpy.context.scene.view_settings.exposure = -1.0
    else:
        for n, (e, c) in _saved.items():
            if n in L: L[n].data.energy = e; L[n].data.color = c


def bake_textures(jobs, out_dir, emission_obj=None, emission_name=None):
    """jobs: [(object, texture_base_name, size)] -> <name>_BaseMap.png (diffuse colour)."""
    os.makedirs(out_dir, exist_ok=True)
    reset_pose()
    scene = bpy.context.scene
    prev = scene.render.engine
    scene.render.engine = 'CYCLES'; scene.cycles.samples = 4; scene.cycles.device = 'CPU'
    scene.render.bake.use_selected_to_active = False; scene.render.bake.margin = 8

    def one(obj, img, kind):
        nodes = []
        for slot in obj.material_slots:
            nt = slot.material.node_tree
            n = nt.nodes.new('ShaderNodeTexImage'); n.image = img; nt.nodes.active = n; nodes.append((nt, n))
        for o in bpy.data.objects: o.select_set(o == obj)
        bpy.context.view_layer.objects.active = obj
        if kind == 'DIFFUSE': bpy.ops.object.bake(type='DIFFUSE', pass_filter={'COLOR'}, margin=8)
        else: bpy.ops.object.bake(type='EMIT', margin=8)
        for nt, n in nodes: nt.nodes.remove(n)

    for objname, tname, size in jobs:
        img = bpy.data.images.new(tname + '_BaseMap', size, size, alpha=False)
        one(bpy.data.objects[objname], img, 'DIFFUSE')
        img.filepath_raw = os.path.join(out_dir, tname + '_BaseMap.png'); img.file_format = 'PNG'; img.save()
    if emission_obj:
        img = bpy.data.images.new(emission_name, 2048, 2048, alpha=False)
        one(bpy.data.objects[emission_obj], img, 'EMIT')
        img.filepath_raw = os.path.join(out_dir, emission_name + '.png'); img.file_format = 'PNG'; img.save()
    scene.render.engine = prev


def export_fbx(path, objects, idle_action):
    reset_pose()
    r = rig(); r.animation_data_create(); r.animation_data.action = bpy.data.actions[idle_action]
    bpy.context.scene.frame_set(0)
    for o in bpy.data.objects: o.select_set(o.name in objects or o == r)
    bpy.context.view_layer.objects.active = r
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={'ARMATURE', 'MESH'}, apply_unit_scale=True,
                             apply_scale_options='FBX_SCALE_ALL', add_leaf_bones=False, use_armature_deform_only=False,
                             bake_anim=True, bake_anim_use_all_actions=True, bake_anim_use_nla_strips=False,
                             bake_anim_use_all_bones=True, bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
                             mesh_smooth_type='FACE', use_mesh_modifiers=True, path_mode='STRIP')


def scale_rest(scales):
    """Bakes per-bone pose scale into the rest pose and the skinned meshes (keeps weights)."""
    r = rig(); arm = r.data
    reset_pose()
    saved = {b.name: b.inherit_scale for b in arm.bones}
    for b in arm.bones: b.inherit_scale = 'NONE'
    for pbone in r.pose.bones: pbone.scale = scales.get(pbone.name, (1, 1, 1))
    bpy.context.view_layer.update()
    for o in [o for o in bpy.data.objects if o.type == 'MESH' and any(m.type == 'ARMATURE' for m in o.modifiers)]:
        mod = next(m for m in o.modifiers if m.type == 'ARMATURE')
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o], selected_editable_objects=[o]):
            bpy.ops.object.modifier_apply(modifier=mod.name)
        o.modifiers.new('Armature', 'ARMATURE').object = r
    for o in bpy.data.objects: o.select_set(o == r)
    bpy.context.view_layer.objects.active = r
    with bpy.context.temp_override(active_object=r, object=r, selected_objects=[r]):
        bpy.ops.object.mode_set(mode='POSE')
        bpy.ops.pose.select_all(action='SELECT')
        bpy.ops.pose.armature_apply(selected=False)
        bpy.ops.object.mode_set(mode='OBJECT')
    for b in arm.bones: b.inherit_scale = saved[b.name]
    for pbone in r.pose.bones: pbone.scale = (1, 1, 1)
    bpy.context.view_layer.update()


def skin_to_nearest(obj, sources):
    """Copies bone weights to obj's vertices from the nearest skinned vertices of the source meshes."""
    import mathutils
    r = rig()
    src = []
    for nm in sources:
        o = bpy.data.objects[nm]; W = o.matrix_world; gn = {g.index: g.name for g in o.vertex_groups}
        for v in o.data.vertices:
            w = [(gn[g.group], g.weight) for g in v.groups if g.weight > 0.01 and gn[g.group] in r.data.bones]
            if w: src.append((W @ v.co, w))
    kd = mathutils.kdtree.KDTree(len(src))
    for i, (p, _) in enumerate(src): kd.insert(p, i)
    kd.balance()
    obj.vertex_groups.clear(); groups = {}
    for v in obj.data.vertices:
        acc = {}
        for _, i, d in kd.find_n(obj.matrix_world @ v.co, 4):
            for name, w in src[i][1]: acc[name] = acc.get(name, 0) + w / (d + 1e-4)
        tot = sum(acc.values())
        for name, w in acc.items():
            if w / tot < 0.02: continue
            g = groups.get(name) or obj.vertex_groups.new(name=name); groups[name] = g
            g.add([v.index], w / tot, 'REPLACE')
    for m in [m for m in obj.modifiers if m.type == 'ARMATURE']: obj.modifiers.remove(m)
    obj.modifiers.new('Armature', 'ARMATURE').object = r
    obj.parent = r; obj.matrix_parent_inverse = r.matrix_world.inverted()


bpy.app.driver_namespace['enemy'] = dict(
    X=X, Y=Y, Z=Z, TAU=TAU, SCRATCH=SCRATCH, MESHES=MESHES, rig=rig, seg=seg, reset_pose=reset_pose, apply=apply,
    make=make, shot=shot, night_lights=night_lights, bake_textures=bake_textures, export_fbx=export_fbx,
    scale_rest=scale_rest, skin_to_nearest=skin_to_nearest)
