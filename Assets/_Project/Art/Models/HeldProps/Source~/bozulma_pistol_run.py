# Pistol_Run: iki kol donusumlu pompalar, sag el tabancayi tasir. Kare 0 = sol ayak yere basti, sag kol onde.
# Kullanim: once bozulma_fp_tools.py calistirilir, sonra bu dosya: init(); build_pistol_run()
import bpy, math
from mathutils import Vector, Matrix, Euler
def build_pistol_run():
    r=rig(); w=W(); N=20
    if not r.animation_data: r.animation_data_create()
    mute(True); idle=bpy.data.actions['Pistol_Idle']; r.animation_data.action=idle; r.animation_data.action_slot=idle.slots[0]
    bpy.context.scene.frame_set(0); bpy.context.view_layer.update()
    HR=(w@r.pose.bones['RightHand'].matrix).to_3x3()
    grip={n:r.pose.bones[n].rotation_quaternion.copy() for n in ARM if n.startswith('Right') and any(f in n for f in ['Thumb']+FING)}
    r.animation_data.action=None; reset_pose()
    C=Matrix((CAM['right'],CAM['up'],CAM['fwd'])).transposed()     # kamera -> dunya
    def rot(p,y,ro):   # derece: p yukari, y saga, ro saat yonu
        m=Matrix.Rotation(math.radians(y),3,'Y')@Matrix.Rotation(math.radians(-p),3,'X')@Matrix.Rotation(math.radians(-ro),3,'Z')
        return C@m@C.inverted()
    # kamera uzayi solak oldugu icin C yansima icerir; donusler bu yuzden sag/yukari/ileri tanimiyla birebir calisir
    lerp=lambda a,b,k:[x+(y-x)*k for x,y in zip(a,b)]
    mute(False)
    # Sol bas parmak yumrugun uzerine kapanir (bir kez cozulur, butun karelerde ayni)
    M=basis(cam_dir(LFy),cam_dir(LFz)).to_4x4(); M.translation=cam_pt(LF); set_hand_target('Left',M,(-0.42,-0.75,-0.25)); set_fingers('Left',LCURL); bpy.context.view_layer.update()
    target=(w@r.pose.bones['LeftIndexIntermediate'].tail)*0.5+(w@r.pose.bones['LeftMiddleIntermediate'].tail)*0.5
    target+=(w@r.pose.bones['LeftIndexProximal'].tail-target)*0.15
    thumb,err=opt_thumb('Left',target); print('F basparmak hata',err)
    act=new_action('Pistol_Run',N)
    for f in range(N+1):
        t=2*math.pi*(f%N)/N
        def swing(ph): c=math.cos(t-ph); return 0.5+0.5*(c+0.10*math.cos(2*(t-ph))-0.10)
        bounce=-0.010*math.cos(2*t)
        k=swing(0); kr=swing(0.45)          # bilek kolun biraz gerisinden gelir
        pos=lerp(RB,RF,k); pos[1]+=bounce - 0.03*math.sin(math.pi*k)   # yay cizer: ortada alcak
        p,y,ro=lerp(RBr,RFr,kr)
        M=(rot(p,y,ro)@HR).to_4x4(); M.translation=cam_pt(pos); set_hand_target('Right',M,(0.42,-0.75,-0.25))
        k=swing(math.pi); kr=swing(math.pi+0.45)
        pos=lerp(LB,LF,k); pos[1]+=bounce - 0.03*math.sin(math.pi*k)
        yv=cam_dir(lerp(LBy,LFy,kr)); zv=cam_dir(lerp(LBz,LFz,kr))
        M=basis(yv,zv).to_4x4(); M.translation=cam_pt(pos); set_hand_target('Left',M,(-0.42,-0.75,-0.25))
        for n,q in grip.items(): r.pose.bones[n].rotation_quaternion=q
        set_fingers('Left',LCURL); set_thumb('Left',thumb)
        for n in ('LeftShoulder','RightShoulder'): r.pose.bones[n].rotation_quaternion=(1,0,0,0)
        bpy.context.view_layer.update()
        if f%5==0: print('F',f,'erisim',round(reach_error('Right'),3),round(reach_error('Left'),3),'bilek',round(wrist_bend('Right')),round(wrist_bend('Left')))
        key_current(f)
    return act
# (sag, yukari, ileri) metre; donus (yukari, saga, yatis)
RF=(0.120,-0.128,0.240); RB=(0.190,-0.205,0.115)
RFr=(24,-9,-10);         RBr=(-6,-3,-4)
LF=(-0.120,-0.150,0.230); LB=(-0.215,-0.300,-0.02)
LFy=(0.25,0.55,0.80); LBy=(0.05,-0.35,0.90)
LFz=(-0.95,0.10,0.15); LBz=(-1.0,0.0,0.0)
LCURL=[-48,-55,-60,-62]
