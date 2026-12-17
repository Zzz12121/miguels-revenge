"""Blender source for 無名卷軸. Bake the opened brocade, cord and spindle transforms at 30 Hz.
The gameplay icon is a transparent orthographic portrait of the actual closed model.
"""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from inktool import *

ash=c("594432",.12)
ivory=c("e8dac1",.02)
pale=c("efe5c9",.024)
honey=c("bda37b",.014)
muted=c("a6a18b",.02)
weft=c("695938",.13)
glaze=c("364e48",.74)
cord=c("6a3030",.189)
twine=c("b06d43",.174)
trim=c("cfa765",.603)
patina=c("8a653b",.63)
acorn=c("463425",.134)
turns=2.26
span=.419
roll=.038

def bob(t):
    return .029*sin(t*3.98)*smooth(t*6)
def spread(t):
    return smooth((t-.591)/1.1)*(.989+.021*sin(t*8))

def rollers(s):
    m=Form()
    # The roll spirals are readable at the ends, with a slightly irregular unglazed paper edge.
    section=[(-.175,roll-.001),(-.17,roll+.0004),(-.15,roll),(-.102,roll-.00041),(-.03,roll),
             (.084,roll+.00039),(.16,roll-.00006),(.171,roll+.00033),(.175,roll-.001)]
    def tone(i,j):
        f=i/46.
        uneven=.941+.063*sin(i*17+j*.381)+.043*cos(f*33)
        return shade(mix(ivory,honey,abs(j-4)*.067),uneven)
    m.spin((0,0,0),section,tone,46,Y)
    for k in range(8):
        # Almost illegible cloud tracery on the old outer layer.
        pts=[]
        u=k*1.94
        for t in seq(0,1,35):
            q=t*5.9+u
            a=.468*sin(q)+u*.836
            y=(k-3.5)*.034+.019*sin(q*.83)+.0037*sin(t*14)
            r=roll+.00068
            pts.append((r*cos(a),y,r*sin(a)))
        m.pipe(pts,lambda t:.00024+.00061*sin(t*pi),c("bdb59c",.08),4)
    for end in [-1,1]:
        axis=Y*end
        spiral=[]
        for t in seq(0,1,146):
            a=t*tau*5.19
            r=.016+t*.021
            spiral.append((cos(a)*r,.17516*end,sin(a)*r))
        m.pipe(spiral,.0007,honey,4)
        m.spin((0,0,0),[(.13,.011),(.173,.012),(.178,.018),(.183,.018),(.184,.014),
                          (.208,.012),(.21,.017),(.213,.017),(.221,.009),(.222,.002)],
               lambda i,j:[acorn,ash,patina,trim,glaze,patina,trim,glaze,jade][j],23,axis)
        for h,r,d,col in [(.131,.0381,.0028,honey),(.138,.0384,.0029,trim),(.148,.0384,.013,weft),
                          (.154,.0381,.0016,patina),(.178,.019,.0024,trim),(.2,.0142,.002,brass)]:
            m.spin((0,0,0),[(h-d/2,r-.00073),(h-.446*d,r+.00054),(h+.422*d,r+.00052),(h+d/2,r-.0007)],col,31,axis)
        m.oval((0,end*.221,0),(.0077,.0031,.0077),jade,15,6)
    o=m.finish("EastRoll" if s>0 else "WestRoll")
    for k in range(21):
        t=k/10
        d=spread(t)
        pose(o,t,(s*(.039+(span-.039)*d),0,bob(t)),(0,-s*turns*360*d,0), (1-.162*d,1,1-.162*d))

def page_z(u,v):
    return -.032+.0123*cos(pi*u)*sin(pi*(v+.51))+.0072*sin(u*pi*2)*cos(v*4)*sin(pi*u)
def brocade():
    m=Form()
    def sheet(u,v,e=0):
        return (u*span,v*.173,page_z(u,v)+e)
    def panel(x,y,l,h,n,k,dy,raiseBy=.0002):
        grid=[[sheet(u,v,raiseBy) for v in seq(y,h,k)] for u in seq(x,l,n)]
        m.loft(grid,dy,True,True)
    panel(-1,-1,1,1,45,14,lambda i,j:shade(pale,.976+.012*sin(i+j*.927)),0)
    for s in [-1,1]:
        panel(-1,.824*s,1,.981*s,46,4,honey)
        panel(-1,.861*s,1,.941*s,46,3,weft,.00064)
        panel(-1,.812*s,1,.826*s,47,2,patina,.00068)
        panel(.912*s,-1,.971*s,1,4,12,ash,.001)
        panel(.881*s,-1,.895*s,1,2,12,brass,.0011)
        for j in range(41):
            x=-.87+j*.0434
            g=[sheet(x+dx,s*v,.0011) for dx,v in [(0,.866),(.017,.901),(0,.936),(-.017,.901)]]
            m.panel(g,brass)
    # A tiny drifting ink landscape, not a prophecy or weapon graphic.
    for k in range(3):
        grid=[]
        for u in seq(-.878,.877,116):
            v=-.06-.234*k+.13*sin(u*14+k*3)+.178*cos(7.19*u+k*1.76)+.032*sin(u*57)
            grid.append([sheet(u,max(-.814,v),.00142+k*.00053),sheet(u,min(-.81,v-.055),.00142+k*.00053)])
        m.loft(grid,lambda i,j:[mix(muted,glaze,k*.237),pale,pale,mix(muted,glaze,k*.237)])
    for i in range(16):
        x=.627-.076*i
        y=.12+.238*cos(i*2.33)
        line=[sheet(x+u,y+.261*abs(u)*12+.051*sin(u*139),.00391) for u in seq(-.024,.022,9)]
        m.pipe(line,lambda t:.0014*(.16+sin(pi*t)),acorn,4)
    for j in range(3):
        panel(.73+j*.032,.39,.757+j*.032,.46+j*.092,3,3,cord,.0045)
    p=m.finish("SilkLeaf")
    for k in range(21):
        t=k/10;w=spread(t)
        pose(p,t,(0,0,bob(t)),scale=((.039+(span-.039)*w)/span,1,.986+.37*sin(w*tau)*sin(w*pi)))

def cordwork():
    seal=Form()
    # Doubled binding around both rollers.
    for n in range(3):
        knot=[]
        y=n*.008-.008
        for a in seq(-pi/2,pi/2,23):
            knot.append((.039+.041*cos(a),y,.041*sin(a)))
        for a in seq(pi/2,pi*1.5,23):
            knot.append((-.039+.041*cos(a),y,.041*sin(a)))
        knot.append(knot[0])
        seal.pipe(knot,.0048,cord if n!=1 else twine,8)
    seal.spin((0,0,.043),[(0,.021),(.003,.024),(.01,.022),(.012,.021)],brass,20)
    seal.spin((0,0,.055),[(0,.018),(.0042,.0171),(.0071,.015),(.0075,.008)],glaze,16)
    for k in range(3):
        a=tau*k/3
        path=[]
        for t in seq(0,1,16):
            r=.001+t*.014
            path.append((r*cos(a+t*2.9),r*sin(a+t*2.9),.06296))
        seal.pipe(path,.00093,gilt,6)
    o=seal.finish("Seal")
    for k in range(12):
        t=k/10
        w=smooth((t-.233)/.49)
        g=max(.0002,1-smooth((t-.478)/.261))
        pose(o,t,(0,.084*w,.221*w+bob(t)),(0,90*w,118*w),(g*(1+.24*sin(w*pi)),g,g))
    for s in [-1,1]:
        tail=Form()
        # Two original Bézier cord loops with tapered loose ends.
        q=guide("LeftBow" if s<0 else "RightBow",[
             (0,0,.041,1),(.027*s,.026,.054,1),(.051*s,.05,.046,.83),
             (.06*s,.028,.043,.85),(.022*s,.001,.041,.93),
             (0,-.006,.046,1.1),(.036*s,-.037,.043,.95),(.044*s,-.059,.043,.68)
             ],cord,.0047)
        for j in range(12):
            a=j*tau/12
            x=s*.044; y=-.056; z=.043
            strand=bez([(x,y,z),(x+.012*cos(a),y-.023,z+.011*sin(a)),
                (x+.006*cos(a),y-.034,z+.006*sin(a)),
                (x-.009*s+.009*cos(a),y-.05-.004*cos(a*3),z+.01*sin(a))],8)
            tail.pipe(strand,lambda t:.00142*(1-t*.72),twine if j%4==0 else cord,5)
        tail.spin((s*.044,-.057,.043),[(-.002,.007),(0,.008),(.007,.007),(.011,.006)],trim,12,Y)
        tail.oval((s*.044,-.046,.043),(.006,.008,.006),jade,12,6)
        tassel=tail.finish("RedTassel" if s>0 else "GoldTassel")
        for k in range(13):
            t=k/10
            w=smooth((t-.163-.041*s)/.641)
            g=max(.00023,1-smooth((t-.46)/.38))
            for part in (q,tassel):
                pose(part,t,(w*.243*s,.195*w,.126*sin(w*2.35)+bob(t)),
                     (w*46,73*s*w,w*174*s),(g*(1+.58*sin(w*pi)),g,g))

def make():
    rollers(-1)
    rollers(1)
    brocade()
    cordwork()

def icon():
    scene=bpy.context.scene
    scene.frame_set(1)
    scene.world=bpy.data.worlds.new("Cotton")
    scene.world.color=(.42,.46,.51)
    scene.render.engine='CYCLES'
    scene.cycles.samples=24
    scene.cycles.use_denoising=True
    scene.view_settings.view_transform='AgX'
    scene.view_settings.exposure=.27
    for xyz,power,width,tint in [((.293,.39,1.16),19,.66,(1,.917,.78)),((-.42,.0,.3),6,.673,(.79,.887,1)),((0,-.9,.29),14,.32,(1,.8,.52))]:
        l=bpy.data.lights.new("Inkbox","AREA")
        l.energy=power;l.shape='DISK';l.size=width;l.color=tint
        o=bpy.data.objects.new("Light",l);bpy.context.collection.objects.link(o)
        o.location=xyz;o.rotation_euler=(-V(xyz)).to_track_quat('-Z','Y').to_euler()
    cam=bpy.data.cameras.new("Scroll silhouette")
    cam.type='ORTHO';cam.ortho_scale=.452;cam.clip_start=.04
    eye=bpy.data.objects.new("Scroll portrait",cam)
    bpy.context.collection.objects.link(eye)
    eye.location=(.22,-.4,.94)
    eye.rotation_euler=((-eye.location).to_track_quat('-Z','Y')@Quaternion(Z,radians(12))).to_euler()
    scene.camera=eye
    scene.render.resolution_x=scene.render.resolution_y=384
    scene.render.resolution_percentage=100
    scene.render.film_transparent=True
    scene.render.image_settings.file_format="PNG"
    scene.render.image_settings.color_mode="RGBA"
    scene.render.filepath=str(out/"ScrollIcon.png")
    bpy.ops.render.render(write_still=True)
    report("ScrollIcon rendered")

book("Manuscript",make)
try:icon()
except Exception:
    report(traceback.format_exc());raise
