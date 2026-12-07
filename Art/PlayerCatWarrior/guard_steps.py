"""貓戰士的鎖定移動動畫（照艾爾登法環的單手持劍鎖定姿勢）：CW_GuardStepF（警戒前進）、CW_GuardStepL / CW_GuardStepR（側走，原地循環）、CW_GuardStepB（倒退走，原地循環）、CW_GuardIdle（警戒站姿）。
姿勢：微蹲、上身微微前傾、臉朝敵人；右手握刀垂在身體右側、刀尖朝前下；左手放鬆在身側。
用法：python3.11 guard_steps.py -- tripo.fbx outdir [只做某一段]   → outdir 裡每段一個 FBX 和預覽圖；
再用 clip_merge.py 一段一段加進 PlayerCatWarrior_AirClimb.fbx（同名的會被取代），最後 recenter_clips.py。
（工具函式跟 charge_pose.py 一樣）"""
import bpy, sys, math, json, os
from mathutils import Vector, Matrix, Quaternion
a=sys.argv[sys.argv.index('--')+1:]; src,outdir=a[0],a[1]; only=a[2] if len(a)>2 else None
M2U=1/1.72   # 公尺 → 模型單位（模型 1 單位 ≈ 172 cm）
# 艾爾登法環「單手持劍」的鎖定姿勢：微蹲、上身微微前傾；右手握刀垂在身體右側（手在腰旁，刀尖朝前下）；左手放鬆在身側稍微往前
P=dict(baseAction='slash', baseFrame=1, crouch=.040, lean=10, stanceWide=.11, stagger=.06,
       hipTurn=13, spineTurn=17, footTurn=20,   # 半側身（左前右後）：上身共轉 30 度（髖部 13 + 上身 17）、腳尖轉 20 度；頭轉回來看敵人；左腳在前、右腳在後
       # 有威嚇感的備戰姿勢：手肘彎起來，右手握刀抬到腰前、刀尖指著敵人；左手抬到胸口前方護著（只彎手肘，肩膀不動，才不會變形）
       rHandMove=(.0,-.075,.10),    # 右手：從基本姿勢的位置往前、往上（模型單位；角色面向 -Y、右邊是 -X）
       lHandMove=(-.03,-.05,.17),   # 左手：往前、往上到胸口前
       blade=(.03,-1,.08),                      # 刀身方向：朝前（稍微往上，刀尖指著敵人）
       curl=72, lCurl=30, armSwing=.025,
       # 步伐照法環的鎖定走路：左右是側走（兩腳輪流，後面那隻腳從前面交叉過去），往後是一般的倒退走；
       # 謹慎移動：一秒約 1.5 步，踩地時間長（兩腳同時著地的時間多），腳抬得低、放得慢
       # 動畫原速播放時的移動速度 = 遊戲裡鎖定時的速度：每步 0.55 m、一個循環 32 格（1.33 秒）、踩地 65% → 0.64 m/s
       sideStride=.55*M2U, sideFrames=32, backStride=.55*M2U, backFrames=32,
       # 警戒前進（照法環鎖定時往前推搖桿）：持刀小跑步，3.15 m/s（一般走路 4.5 的 0.7 倍）
       # 一秒 2.7 步（一個循環 18 格 0.75 秒）、腳著地 40%（中間有騰空）、每隻腳踩地時滑 0.945 m → 0.945 ÷ (0.4 × 0.75) = 3.15 m/s
       fwdStride=.945*M2U, fwdFrames=18, fwdContact=.40,
       walkCrouch=.030, walkHipTurn=6, walkFootTurn=6, walkWide=.045, walkLift=.090, walkBob=.020, walkYaw=6, walkLean=5,
       heelStrike=8, toeOff=30, footLen=.075,
       lift=.032, contact=.65, cross=.035,
       bob=.008,
       breathFrames=60, breathBob=.016, breathChest=5.0, breathHand=.014)   # 呼吸：2.5 秒一次；吐氣時身體往下沉約 2.8 cm、吸氣時胸口挺起、手抬約 2.4 cm
pj=os.path.join(outdir,'params.json')
if os.path.exists(pj): P.update(json.load(open(pj)))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
rig=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]
sc=bpy.context.scene
# 基本姿勢：Tripo 動作庫 slash（揮砍）第 1 格的備戰站姿——上身、肩膀、頭都是自然的（之前誤用了 FBX 預設的 cheer 第 1 格，舉著手，肩膀和頭才會歪）
srcact=next(x for x in bpy.data.actions if x.name.startswith('Armature|'+P['baseAction']))
rig.animation_data.action=srcact
print('FPS',sc.render.fps)
sc.frame_set(P['baseFrame']); bpy.context.view_layer.update()
pb=rig.pose.bones; W=rig.matrix_world; inv=W.inverted()
base={b.name:b.matrix_basis.copy() for b in pb}
rig.animation_data.action=None
for b in pb: b.rotation_mode='QUATERNION'
def upd(): bpy.context.view_layer.update()
def wm(b): return W@b.matrix
def setw(b,M): b.matrix=inv@M; upd()
def rotw(b,axis,deg,pivot=None):
    M=wm(b); p=M.translation if pivot is None else pivot
    R=Matrix.Translation(p)@Matrix.Rotation(math.radians(deg),4,Vector(axis).normalized())@Matrix.Translation(-p)
    setw(b,R@M)
def rotq(b,q,pivot):
    M=wm(b); R=Matrix.Translation(pivot)@q.to_matrix().to_4x4()@Matrix.Translation(-pivot); setw(b,R@M)
def head(b): return wm(b).translation.copy()
def tailw(b): return W@b.tail
def setworldrot(b,q):
    M=wm(b); setw(b,Matrix.LocRotScale(M.translation,q,M.to_scale()))
def ik(upper,lower,end,target,pole):
    A=head(upper); L1=(head(lower)-A).length; L2=(head(end)-head(lower)).length
    T=Vector(target); d=T-A; dist=min(d.length,L1+L2-1e-4); dn=d.normalized()
    cosA=(L1*L1+dist*dist-L2*L2)/(2*L1*dist); ang=math.acos(max(-1,min(1,cosA)))
    pl=Vector(pole); pl=(pl-dn*pl.dot(dn)).normalized()
    knee=A+(dn*math.cos(ang)+pl*math.sin(ang))*L1
    cur=(head(lower)-A).normalized(); rotq(upper,cur.rotation_difference((knee-A).normalized()),A)
    B=head(lower); cur2=(head(end)-B).normalized(); want=(T-B).normalized()
    rotq(lower,cur2.rotation_difference(want),B)
FING=('Index','Middle','Ring','Pinky')
def hand_basis(side):
    hd=head(pb[side+'_Hand']); ip=head(pb[side+'_IndexProximal']); pp=head(pb[side+'_PinkyProximal']); mp=head(pb[side+'_MiddleProximal'])
    across=(pp-ip).normalized(); fdir=(mp-hd).normalized(); n=fdir.cross(across).normalized()
    if (head(pb[side+'_ThumbIntermediate'])-hd).dot(n)<0: n=-n
    return across,n,fdir
def basis(a,p):
    a=Vector(a).normalized(); p=(Vector(p)-a*Vector(p).dot(a)).normalized(); return Matrix((a,p,a.cross(p))).transposed()
def orient_hand(side,across_w,palm_w):
    ac,pn,_=hand_basis(side); R=basis(across_w,palm_w)@basis(ac,pn).transposed()
    rotq(pb[side+'_Hand'],R.to_quaternion(),head(pb[side+'_Hand']))
def curl(side,deg,thumb=.6):
    ac,pn,_=hand_basis(side)
    for f in FING:
        b0=pb[side+'_'+f+'Proximal']; d0=(tailw(b0)-head(b0)).normalized(); ax=d0.cross(pn).normalized()
        for seg,k in (('Proximal',1),('Intermediate',1.1),('Distal',.8)): rotw(pb[side+'_'+f+seg],ax,deg*k,head(pb[side+'_'+f+seg]))
    t0=pb[side+'_ThumbProximal']; d0=(tailw(t0)-head(t0)).normalized(); ax=d0.cross(pn).normalized()
    for seg,k in (('Proximal',.35),('Intermediate',.45),('Distal',.45)): rotw(pb[side+'_Thumb'+seg],ax,deg*k*thumb,head(pb[side+'_Thumb'+seg]))
X,Z=Vector((1,0,0)),Vector((0,0,1))
for b in pb: b.matrix_basis=base[b.name]
upd()
foot0={n:wm(pb[n]).to_quaternion() for n in ('Left_Foot','Right_Foot')}
ank0={n:head(pb[n]) for n in ('Left_Foot','Right_Foot')}

for b in pb: b.matrix_basis=base[b.name]
upd()
foot0={n:wm(pb[n]).to_quaternion() for n in ('Left_Foot','Right_Foot')}
ank0={n:head(pb[n]) for n in ('Left_Foot','Right_Foot')}
hp0=head(pb['Hips'])
stanceL=Vector((hp0.x+P['stanceWide'],hp0.y-P['stagger'],ank0['Left_Foot'].z))
stanceR=Vector((hp0.x-P['stanceWide'],hp0.y+P['stagger'],ank0['Right_Foot'].z))

def make_upright(extra):
    v=head(pb['Head'])-head(pb['Hips'])
    rotw(pb['Spine'],X,math.degrees(math.atan2(v.y,v.z))+extra)

def arm_len(side):
    return (head(pb[side+'_LowerArm'])-head(pb[side+'_UpperArm'])).length+(head(pb[side+'_Hand'])-head(pb[side+'_LowerArm'])).length

def guard(hipsOffset, footL, footR, swing=0., breath=0., walk=None):
    """警戒姿勢（法環單手持劍）。swing = 手臂跟著步伐輕微擺動（-1～1）。
    walk = 往前走的時候（法環的鎖定前進）：dict(yaw=骨盆跟著步伐轉的角度)，蹲得淺一點、側身轉少一點"""
    for b in pb: b.matrix_basis=base[b.name]
    upd()
    crouch=P['walkCrouch'] if walk else P['crouch']
    hipTurn=P['walkHipTurn'] if walk else P['hipTurn']
    h=pb['Hips']; M=wm(h); M.translation+=Vector((0,0,-crouch))+hipsOffset; setw(h,M)
    # 半側身：左邊在前、右邊在後（從上面看順時針轉；角色面向 -Y、左邊是 +X）；走路時骨盆再跟著跨出去的腳輕微轉動
    rotw(h,Z,-hipTurn+(walk['yaw'] if walk else 0.))
    ik(pb['Left_UpperLeg'],pb['Left_LowerLeg'],pb['Left_Foot'],footL[0],(.2,-1,0))
    ik(pb['Right_UpperLeg'],pb['Right_LowerLeg'],pb['Right_Foot'],footR[0],(-.2,-1,0))
    ft=Quaternion(Z,math.radians(-(P['walkFootTurn'] if walk else P['footTurn'])))
    setworldrot(pb['Left_Foot'],ft@footL[1]); setworldrot(pb['Right_Foot'],ft@footR[1])
    make_upright(P['lean']+(P['walkLean'] if walk else 0.))
    rotw(pb['Spine'],Z,-P['spineTurn']-(P['hipTurn']-hipTurn)-(walk['yaw'] if walk else 0.))   # 上身再多轉一點：左肩在前（走路時上身轉回來，骨盆怎麼轉上身都一樣朝向）

    # 呼吸：吸氣時胸口往上挺、微微往後收，肩膀和手跟著抬一點（breath 0 = 吐完、1 = 吸滿）
    rotw(pb['Chest'],X,-P['breathChest']*breath); rotw(pb['UpperChest'],X,-P['breathChest']*.6*breath)
    rotw(pb['Head'],X,-P['lean']*.7)   # 頭抬回來看前面（敵人）
    rotw(pb['Head'],Z,(P['hipTurn']+P['spineTurn'])*.8)   # 頭轉回來對著敵人
    # 手：從基本姿勢（已經跟著上身前傾）的位置只移一點點，加上跟著步伐的小擺動
    sw=Vector((0,P['armSwing'],0))*swing+Vector((0,0,P['breathHand']*breath))
    rh=head(pb['Right_Hand']); lh=head(pb['Left_Hand'])
    ik(pb['Right_UpperArm'],pb['Right_LowerArm'],pb['Right_Hand'],rh+Vector(P['rHandMove'])+sw,(-.5,.8,0))
    ik(pb['Left_UpperArm'],pb['Left_LowerArm'],pb['Left_Hand'],lh+Vector(P['lHandMove'])-sw,(.5,.8,0))
    # 握刀：遊戲裡刀身方向 =（食指 → 小指）×（掌心方向）（從上一版的遊戲截圖對出來的：食指 → 小指朝前上、掌心朝內 → 刀朝上）。
    # 掌心朝身體內側（+X），要刀身朝 blade，食指 → 小指 = 掌心 × 刀身
    palm=Vector((1,0,0)); bl=Vector(P['blade']); bl=(bl-palm*bl.dot(palm)).normalized()
    orient_hand('Right',palm.cross(bl),palm); curl('Right',P['curl'])
    # 左手：掌心朝前下、手指微彎（像在擋、也像要抓）
    orient_hand('Left',(0,.3,-1),(-.3,-1,-.4)); curl('Left',P['lCurl'],.4)

def keyall(f):
    for b in pb: b.keyframe_insert('rotation_quaternion',frame=f); b.keyframe_insert('location',frame=f)
def smooth(t): t=max(0.,min(1.,t)); return t*t*(3-2*t)

def gait(ph, d, crossFoot, S):
    """原地循環的走路：d = 移動方向（模型空間，水平單位向量），兩腳輪流；踩地時腳往後滑（相對身體），抬起來往前跨。
    crossFoot = 側走時會從另一隻腳前面交叉過去的那隻腳（'L' / 'R' / None）"""
    st=P['contact']; out={}; hpx=head(pb['Hips']).x
    for k,phase in (('L',ph%1),('R',(ph+.5)%1)):
        if phase<st: u=phase/st; off=S*(.5-u); up=0.
        else: u=(phase-st)/(1-st); off=S*(-.5+smooth(u)); up=P['lift']*math.sin(math.pi*u)
        stance=stanceL if k=='L' else stanceR
        pos=stance+d*off+Vector((0,0,up))
        if k==crossFoot:
            # 越過身體中線（跑到另一隻腳那側）時往前偏，從前面交叉過去，不會踢到另一隻腳
            past=(pos.x-hpx)*(1 if k=='R' else -1)
            pos+=Vector((0,-P['cross']*smooth(past/(.06)),0))
        q=foot0['Left_Foot' if k=='L' else 'Right_Foot']
        out[k]=(pos,q)
    bob=Vector((0,0,-P['bob']*(.5+.5*math.cos(4*math.pi*ph))))
    return out,bob

def walk_gait(ph, S):
    """往前（法環鎖定時的前進）：持刀小跑步——兩腳踩在身體下方接近一直線，前腳掌著地、腳尖推離地面，中間有短暫騰空；
    骨盆跟著跨出去的腳輕微轉動（上身不跟著轉）"""
    st=P['fwdContact']; out={}; d=Vector((0,-1,0)); hp=head(pb['Hips'])
    for k,phase in (('L',ph%1),('R',(ph+.5)%1)):
        if phase<st:
            u=phase/st; off=S*(.5-u); up=0.
            # 踩地：剛著地時腳尖翹起（腳跟先著地）→ 很快放平 → 最後腳跟抬起、腳尖推地
            pitch=-P['heelStrike']*(1-smooth(u/.18)) + P['toeOff']*smooth((u-.72)/.28)
        else:
            u=(phase-st)/(1-st); off=S*(-.5+smooth(u)); up=P['walkLift']*math.sin(math.pi*u)
            pitch=P['toeOff']*(1-smooth(u/.5)) - P['heelStrike']*smooth((u-.5)/.5)
        side=1 if k=='L' else -1
        pos=Vector((hp0.x+side*P['walkWide'], hp0.y, ank0['Left_Foot' if k=='L' else 'Right_Foot'].z))+d*off+Vector((0,0,up))
        if pitch>0: pos+=Vector((0,0,P['footLen']*math.sin(math.radians(pitch))))   # 腳尖推地：繞著腳尖轉，腳踝抬起來
        q=Quaternion(X,math.radians(pitch))@foot0['Left_Foot' if k=='L' else 'Right_Foot']
        out[k]=(pos,q)
    # 小跑：踩地的中間身體最低，騰空時最高
    bob=Vector((0,0,-P['walkBob']*(.5+.5*math.cos(4*math.pi*(ph-st/2)))))
    return out,bob,P['walkYaw']*math.sin(2*math.pi*ph)

clips={'CW_GuardStepF':((0,-1,0),None),'CW_GuardStepL':((1,0,0),'R'),'CW_GuardStepR':((-1,0,0),'L'),'CW_GuardStepB':((0,1,0),None),'CW_GuardIdle':(None,None)}
cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co
sc.render.engine='BLENDER_WORKBENCH'; sc.display.shading.light='STUDIO'; sc.render.resolution_x=300; sc.render.resolution_y=300
bpy.ops.mesh.primitive_plane_add(size=4,location=(0,0,0)); plane=bpy.context.active_object
objs=[o for o in bpy.data.objects if o.type in ('ARMATURE','MESH') and o is not plane]
# 預覽用的刀（不匯出）：細長方塊，從右手往刀身方向伸出去 0.45 單位
bpy.ops.mesh.primitive_cube_add(size=1); sword=bpy.context.active_object; sword.scale=(.006,.006,.22)
def place_sword():
    upd(); ac,pn,fd=hand_basis('Right'); bl=ac.cross(pn).normalized(); hp=head(pb['Right_Hand'])+fd*.02
    sword.location=hp+bl*.23; sword.rotation_euler=bl.to_track_quat('Z','Y').to_euler()
def render(name,views,frame):
    sc.frame_set(frame); place_sword(); c=Vector((-.05,-.05,.45))
    for k,v in views.items():
        cam.ortho_scale=1.1; co.location=c+v; co.rotation_euler=(c-co.location).to_track_quat('-Z','Y').to_euler()
        sc.render.filepath=os.path.join(outdir,f'{name}_{k}_{frame:02d}.png'); bpy.ops.render.render(write_still=True)
for name,(dvec,crossFoot) in clips.items():
    if only and name!=only: continue
    act=bpy.data.actions.new(name); rig.animation_data.action=act
    kind='idle' if dvec is None else 'move'
    if kind=='idle':
        # 警戒站姿：呼吸循環（一次 2.5 秒），身體跟著上下浮動
        N=P['breathFrames']
        for f in range(N+1):
            br=.5-.5*math.cos(2*math.pi*f/N)
            guard(Vector((0,0,-P['breathBob']*(1-br))),(stanceL,foot0['Left_Foot']),(stanceR,foot0['Right_Foot']),breath=br)
            keyall(f+1)
    else:
        key='side' if abs(dvec[0])>.5 else ('fwd' if dvec[1]<0 else 'back')
        N=P[key+'Frames']; S=P[key+'Stride']; d=Vector(dvec)
        for f in range(N+1):
            ph=f/N
            if key=='fwd':
                feet,off,yaw=walk_gait(ph,S)
                guard(off,feet['L'],feet['R'],swing=math.sin(2*math.pi*ph),walk=dict(yaw=yaw))
            else:
                feet,off=gait(ph,d,crossFoot,S)
                guard(off,feet['L'],feet['R'],swing=math.sin(2*math.pi*ph))
            keyall(f+1)
    sc.frame_start,sc.frame_end=1,N+1
    views={'front':Vector((0,-3,.35)),'front34':Vector((-1.6,-2.2,.6)),'side':Vector((-3,0,.3))}
    for fr in (range(1,N+1,3) if kind=='idle' else range(1,N+1)): render(name,views,fr)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active=rig
    bpy.ops.export_scene.fbx(filepath=os.path.join(outdir,name+'.fbx'),use_selection=True,object_types={'ARMATURE','MESH'},add_leaf_bones=False,
        bake_anim=True,bake_anim_use_all_actions=False,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True)
    print('DONE',name,N)
