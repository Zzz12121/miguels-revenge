"""Shared Blender atelier. +Y in Blender becomes +Z in Unity. Sizes in metres.
Run the books (relics.py, market.py, canopy.py) in factory startup.
Evaluates original Bézier splines and bevels and writes stable Unity subassets (InkFolioImporter).
"""
import bpy, os, math, random, struct, traceback, sys, time, shutil
from mathutils import Vector as V, Quaternion, Matrix
from mathutils.geometry import interpolate_bezier
from math import sin, cos, exp, sqrt, pi, tau, radians
from pathlib import Path

project=Path(__file__).resolve().parents[2]
out=project/"Assets/_Project/Resources/FinalChapter"
source=project/"Art/FinalChapter"
logs=project/"output/final-update/logs"
out.mkdir(parents=True,exist_ok=True)
logs.mkdir(parents=True,exist_ok=True)
stamp=logs/"mill.txt"
parts=[]
strokes=[]
actions={}
sequence=0

def report(*args):
    with stamp.open("a",encoding="utf-8") as f:print(*args,file=f,flush=True)

def init(title):
    global stamp,preview,objects
    stamp=logs/(title+".txt")
    stamp.write_text("Blender "+bpy.app.version_string+"\n")
    random.seed(8827)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version=0
    sc=bpy.context.scene
    sc.unit_settings.system="METRIC"
    sc.render.fps=30
    sc.frame_start=1;sc.frame_end=61
    preview=bpy.data.materials.new("Pigment • corner colour")
    preview.use_nodes=True
    n=preview.node_tree
    colour=n.nodes.new("ShaderNodeVertexColor");colour.layer_name='Pigment'
    bs=n.nodes.get('Principled BSDF')
    n.links.new(colour.outputs["Color"],bs.inputs['Base Color'])
    bs.inputs["Roughness"].default_value=.46
    parts.clear();strokes.clear();actions.clear()

def book(title,fn):
    init(title)
    start=time.time()
    try:
        fn()
        export(title)
        report("Done %.2fs"%(time.time()-start))
    except Exception:
        report(traceback.format_exc())
        raise

def c(code,finish=.0):
    h=code.lstrip("#")
    return tuple((int(h[i:i+2],16)/255)**2.2 for i in (0,2,4))+(finish,)

def mix(a,b,t):return tuple(x*(1-t)+y*t for x,y in zip(a,b))
def shade(a,v):return tuple(max(0,min(1,b*v)) for b in a[:3])+(a[3],)
def sat(v):return min(1,max(0,v))
def smooth(v):return sat(v)**2*(3-2*sat(v))
def bez(points,n=16):return list(interpolate_bezier(*[V(p) for p in points],n))
def unit(a):return V(a).normalized()
def seq(a,b,count):return [a+(b-a)*i/(count-1) for i in range(count)]
Z=V((0,0,1)); X=V((1,0,0)); Y=V((0,1,0))
black=c("241e19",.12)
wood=c("633f28",.12)
ink=c("202329",.02)
paper=c("ede1be",.03)
brass=c("c7964b",.63)
gilt=c("ecc481",.64)
silver=c("e6edf0",.43)
iron=c("41424b",.42)
jade=c("688a79",.77)
clay=c("857760",.23)
linen=c("d3c6a1",.19)
S=Matrix.Identity(4)

class Form:
    def __init__(self):
        self.v=[];self.polys=[];self.dyes=[];self.tex=[];self.smooth=[]
    def pt(self,p):
        self.v.append(tuple(p));return len(self.v)-1
    def face(self,indices,dye,uv=None,soft=False):
        self.polys.append(tuple(indices))
        if type(dye[0]) in (tuple,list): self.dyes.extend(dye)
        else:self.dyes.extend([dye]*len(indices))
        if uv is None:
            uv=[(self.v[i][0]+.3*self.v[i][1],self.v[i][2]+.7*self.v[i][1]) for i in indices]
        self.tex.extend(uv)
        self.smooth.append(soft)
    def panel(self,pts,dye,uv=None):
        self.face([self.pt(p) for p in pts],dye,uv)
    def sweep(self,rings,dye,cap=True,soft=True,flip=False):
        m=len(rings);n=len(rings[0])
        table=[[self.pt(p) for p in row] for row in rings]
        for j in range(m-1):
            for i in range(n):
                k=(i+1)%n
                vs=[table[j][i],table[j][k],table[j+1][k],table[j+1][i]]
                a=i/n;b=(i+1)/n;v=j/(m-1);w=(j+1)/(m-1)
                uv=[(a,v),(b,v),(b,w),(a,w)]
                colour=dye(i,j) if callable(dye) else dye
                self.face(vs[::-1] if flip else vs,colour,uv[::-1] if flip else uv,soft)
        if cap:
            for j in (0,m-1):
                colour=dye(0,min(j,m-2)) if callable(dye) else dye
                if type(colour[0]) in (list,tuple):colour=colour[0]
                if (j==0)!=flip:self.face(table[j][::-1],colour)
                else:self.face(table[j],colour)
    def pipe(self,pts,radius,dye,res=7,cap=True,soft=True,aspect=1):
        path=[V(p) for p in pts];rings=[]
        last=None
        for i,p in enumerate(path):
            t=i/max(len(path)-1,1)
            w=radius(t) if callable(radius) else radius
            if isinstance(w,(list,tuple)):w=radius[i]
            axis=unit(path[min(i+1,len(path)-1)]-path[max(0,i-1)])
            a=unit(axis.cross(Z if abs(axis.z)<.8 else Y)) if last is None else unit(last-axis*axis.dot(last))
            if a.length<.05:a=unit(axis.cross(X if abs(axis.x)<.8 else Y))
            last=a;b=unit(axis.cross(a))
            rings.append([p+max(.00001,w)*(a*cos(tau*k/res)+aspect*b*sin(tau*k/res)) for k in range(res)])
        self.sweep(rings,dye,cap,soft)
    def spin(self,p,profile,dye,res=16,axis=Z,aspect=1,soft=True):
        axis=unit(axis)
        a=unit(axis.cross(X if abs(axis.x)<.72 else Y))
        b=axis.cross(a)
        r=[]
        for length,radius in profile:
            r.append([V(p)+axis*length+max(.000015,radius)*(a*cos(tau*k/res)+b*sin(tau*k/res)*aspect) for k in range(res)])
        self.sweep(r,dye,True,soft)
    def oval(self,p,size,dye,res=13,bands=7,rot=S):
        a,b,d=size
        rings=[]
        for theta in seq(-pi/2+.016,pi/2-.016,bands+1):
            rings.append([V(p)+rot@V((a*cos(theta)*cos(tau*i/res),b*cos(theta)*sin(tau*i/res),d*sin(theta))) for i in range(res)])
        self.sweep(rings,dye,True,True)
    def block(self,p,size,dye,bevel=.0,rot=S):
        a,b,d=[v*.5 for v in size];z=min(bevel,a*.73,b*.73,d*.9)
        def section(a,b,c,t):
            loop=[(a,-b),(a,b),(-a,b),(-a,-b)] if z==0 else [(a,-b+c),(a,b-c),(a-c,b),(-a+c,b),(-a,b-c),(-a,-b+c),(-a+c,-b),(a-c,-b)]
            return [V(p)+rot@V((x,y,t)) for x,y in loop]
        if z:
            rings=[section(a-z*.8,b-z*.8,z*.2,-d),section(a,b,z,-d+z),section(a,b,z,d-z),section(a-z*.8,b-z*.8,z*.2,d)]
        else:rings=[section(a,b,0,-d),section(a,b,0,d)]
        self.sweep(rings,dye,True,False)
    def beam(self,a,b,w,h,dye,bevel=.0):
        a,b=V(a),V(b)
        self.block((a+b)*.5,(w,h,(b-a).length),dye,bevel,(b-a).to_track_quat('Z','Y').to_matrix())
    def loft(self,grid,dye,soft=True,flip=False):
        m=len(grid);n=len(grid[0])
        table=[[self.pt(p) for p in row] for row in grid]
        for j in range(m-1):
            for i in range(n-1):
                vs=[table[j][i],table[j][i+1],table[j+1][i+1],table[j+1][i]]
                u=j/(m-1);v=(j+1)/(m-1);b=i/(n-1);d=(i+1)/(n-1)
                uv=[(u,b),(u,d),(v,d),(v,b)]
                col=dye(i,j) if callable(dye) else dye
                self.face(vs[::-1] if flip else vs,col,uv[::-1] if flip else uv,soft)
    def finish(self,name,display=(0,0,0),bevel=0):
        me=bpy.data.meshes.new(name)
        me.from_pydata(self.v,[],self.polys)
        me.update()
        uv=me.uv_layers.new(name="Inkgrain")
        for i,t in enumerate(self.tex):uv.data[i].uv=t
        attr=me.color_attributes.new(name='Pigment',type='FLOAT_COLOR',domain='CORNER')
        for i,col in enumerate(self.dyes):attr.data[i].color=col
        for f,sm in zip(me.polygons,self.smooth):f.use_smooth=sm
        obj=bpy.data.objects.new(name,me)
        bpy.context.collection.objects.link(obj)
        obj.location=display
        me.materials.append(preview)
        if bevel:
            modifier=obj.modifiers.new("Rounded arris","BEVEL")
            modifier.segments=2
            modifier.limit_method='ANGLE'
            modifier.angle_limit=.71
            modifier.width=bevel
        parts.append(obj)
        return obj

def guide(name,pts,dye,radius=.009):
    curve=bpy.data.curves.new(name,"CURVE")
    curve.dimensions="3D";curve.resolution_u=10
    spline=curve.splines.new("BEZIER");spline.bezier_points.add(len(pts)-1)
    for v,p in zip(spline.bezier_points,pts):
        v.co=p[:3];v.radius=p[3] if len(p)>3 else 1.
        v.handle_left_type='AUTO';v.handle_right_type='AUTO'
    curve.bevel_depth=radius;curve.bevel_resolution=2;curve.use_fill_caps=True
    obj=bpy.data.objects.new(name,curve);bpy.context.collection.objects.link(obj)
    obj["dye"]=dye
    parts.append(obj)
    return obj
def pose(obj,t,xyz=(0,0,0),angles=(0,0,0),scale=(1,1,1),action='Unfurl'):
    obj.location=xyz;obj.scale=scale;obj.rotation_euler=tuple(radians(a) for a in angles)
    for key in ("location","rotation_euler","scale"):obj.keyframe_insert(data_path=key,frame=round(t*30)+1)
    actions.setdefault(action,{})[obj.name]=obj

def export(title):
    scene=bpy.context.scene
    scene.frame_set(1)
    bpy.context.view_layer.update()
    graph=bpy.context.evaluated_depsgraph_get()
    filename=out/(title+".inkfolio")
    temp=logs/(title+".partial")
    with temp.open("wb") as f:
        def put(fmt,*v):f.write(struct.pack("<"+fmt,*v))
        def label(name):
            data=name.encode("utf-8");put("I",len(data));f.write(data)
        put("II",0x464B4E49,len(parts))
        total=0;count=0
        for obj in parts:
            ob=obj.evaluated_get(graph)
            me=ob.to_mesh(preserve_all_data_layers=True,depsgraph=graph)
            me.calc_loop_triangles()
            col=me.color_attributes.get("Pigment")
            default=tuple(obj.get('dye',(.19,.17,.14,.05)))
            uv=me.uv_layers.active
            cn=me.corner_normals
            data=bytearray();lookup={};indices=[];corners={}
            for tri in me.loop_triangles:
                for i in reversed(tri.loops):
                    if i in corners:
                        indices.append(corners[i]);continue
                    v=me.vertices[me.loops[i].vertex_index]
                    x,y,z=v.co
                    a,b,d=cn[i].vector
                    s,t=uv.data[i].uv if uv else (x+z,y)
                    dye=tuple(col.data[i].color) if col else default
                    packed=struct.pack("<8f4B",x,z,y,a,d,b,s,t,*[round(sat(val)*255) for val in dye])
                    key=lookup.get(packed,-1)
                    if key==-1:
                        key=len(lookup);lookup[packed]=key
                        data.extend(packed)
                    corners[i]=key;indices.append(key)
            assert len(indices)>0,obj.name
            label(obj.name);put("II",len(lookup),len(indices))
            f.write(data)
            put(str(len(indices))+"I",*indices)
            report(obj.name,len(lookup),len(indices)//3)
            total+=len(indices)//3;count+=len(lookup)
            ob.to_mesh_clear()
        put('I',len(actions))
        for name,tracks in actions.items():
            label(name);put('III',len(tracks),scene.frame_end,30)
            for key in tracks:label(key)
            for frame in range(1,scene.frame_end+1):
                scene.frame_set(frame)
                for obj in tracks.values():
                    p,r,s=obj.matrix_local.decompose()
                    put('10f',p.x,p.z,p.y,-r.x,-r.z,-r.y,r.w,s.x,s.z,s.y)
        scene.frame_set(1)
    shutil.copyfile(temp,filename);temp.unlink()
    report("Total",len(parts),"meshes",count,"vertices",total,"triangles",filename.stat().st_size,"bytes")
    bpy.ops.wm.save_as_mainfile(filepath=str(source/(title+".blend")),compress=True)
