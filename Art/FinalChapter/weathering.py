"""Bake seamless height slopes in Blender. RG = normal variation, B = height, A = pores."""
from pathlib import Path
import traceback
import time

project = Path(__file__).resolve().parents[2]
out = project / "Assets/_Project/Resources/FinalChapter/Ink"
log = project / "output/final-update/logs/weathering.txt"
log.parent.mkdir(parents=True,exist_ok=True)
out.mkdir(parents=True,exist_ok=True)
log.write_text("Starting\n", encoding="utf-8")
def report(message):
    with log.open("a",encoding="utf-8") as handle:
        print(message, file=handle, flush=True)

try:
    import bpy
    import numpy as np
    from numpy import sin, cos, exp, sqrt
    rng = np.random.default_rng(98207)
    tau = 2 * np.pi

    def save(name, data):
        h,w = data.shape[:2]
        image = bpy.data.images.new(name, width=w, height=h, alpha=True, float_buffer=False, is_data=True)
        image.colorspace_settings.name = "Non-Color"
        image.alpha_mode = "CHANNEL_PACKED"
        image.file_format = "PNG"
        image.filepath_raw = str(out / (name+".png"))
        image.pixels.foreach_set(np.ascontiguousarray(data.clip(0,1), dtype=np.float32).ravel())
        image.update()
        image.save()
        report((name, w, h, [round(float(x),3) for x in np.mean(data,axis=(0,1))]))
        bpy.data.images.remove(image)

    def grid(w,h=None):
        h=h or w
        return np.meshgrid((np.arange(w,dtype='f')+0.5)/w,(np.arange(h,dtype='f')+0.5)/h)

    def tex(grid,x,y):
        h,w=grid.shape
        x=x*w; y=y*h
        i=np.floor(x).astype('i'); j=np.floor(y).astype('i')
        u=(x-i).astype('f'); v=(y-j).astype('f')
        u=u*u*(3-2*u);v=v*v*(3-2*v)
        x0=i%w;x1=(i+1)%w;y0=j%h;y1=(j+1)%h
        return (grid[y0,x0]*(1-u)+grid[y0,x1]*u)*(1-v)+(grid[y1,x0]*(1-u)+grid[y1,x1]*u)*v

    def f(x,y,w,h,octaves=5,decay=.56):
        a=1.; result=0.
        for k in range(octaves):
            result+=a*tex(rng.standard_normal((h,w),dtype=np.float32),x,y)
            a*=decay
            w*=2;h*=2
        return unit(result)

    def unit(z):
        return (z-z.mean())/max(.00001,z.std())
    def norm(z,gain=.169):
        return (.5+unit(z)*gain).clip(0,1)
    def pack(key,h,stain,relief):
        dx=np.roll(h,1,1)-np.roll(h,-1,1)
        dy=np.roll(h,1,0)-np.roll(h,-1,0)
        z=1/np.sqrt((dx*dx+dy*dy)*relief*relief+1)
        save(key,np.stack((.5+.5*dx*relief*z,.5+.5*dy*relief*z,norm(h,.179),norm(stain,.2)),axis=2))

    def stone():
        x,y=grid(1024)
        v=f(x,y,8,9,6,.66)
        u=x+.011*v
        w=y+.009*f(y,x,4,5,5,.64)
        cell=f(u,w,19,27,5,.58)
        veins=exp(-abs(cell-.16)*8)**2
        fine=f(x,y,205,169,3,.74)
        quartz=f(x,y,64,55,4,.51)
        cavity=np.minimum(quartz+.55*fine+1.27,0)
        h=unit(.53*v+.33*quartz+.14*cell-.7*veins+.38*cavity+.125*fine)
        pack("Porphyry",h,-.19*cell-.3*quartz+.5*v+1.23*cavity-.51*veins,.53)

    def bark():
        x,y=grid(1024)
        warp=f(x,y,3,9,4,.59)
        u=x+.007*warp+.018*sin(tau*y)
        v=y+.011*f(x,y,3,4,4,.42)
        for a,b,r in [( .34, .12, .048),(.61,.68,.052),(.75,.33,.092),(.24,.51,.063)]:
            p=u-a;q=v-b
            rr=(p*p+q*q*.26)/(r*r)
            u+=p*.67*exp(-rr*.84)
        g=f(u,v,98,10,4,.58)
        rings=sin(u*tau*43+1.39*f(u,v,13,6,4,.46))*.22
        fine=f(u,v,356,37,2,.5)
        dark=(g+.9).clip(-2,0)
        h=unit(.3*g+.21*dark+.19*fine+rings+.27*f(u,v,38,4,4,.49))
        pack("Cypress",h,.56*g+.43*dark+.23*warp+.18*rings,.34)
    def slate():
        # Periodic tilting joints, deformed along the direction of bedding.
        x,y=grid(1024)
        fold=f(x,y,7,4,5,.54)
        split=f(x,y,6,11,6,.631)
        u=(x+fold*.016+.004*split)*5
        v=(y+.012*split+.005*fold)*9
        a=np.floor(u).astype('i')
        b=np.floor(v).astype('i')
        nodes=rng.uniform(.085,.915,(9,5,3)).astype('f')
        near=np.full_like(x,5)
        far=np.full_like(x,5)
        value=np.zeros_like(x)
        for j in range(-1,2):
            for i in range(-1,2):
                point=nodes[(b+j)%9,(a+i)%5]
                dx=(a+i-u+point[:,:,0]).astype('f')
                dy=(b+j-v+point[:,:,1]).astype('f')
                d=np.maximum(abs(dx),abs(dy))+.32*np.minimum(abs(dx),abs(dy))
                value=np.where(d<near,point[:,:,2]+(dx*.22-dy*.29),value)
                far=np.minimum(far,np.maximum(near,d))
                near=np.minimum(near,d)
        gap=far-near
        fracture=exp(-gap*39)
        bevel=exp(-gap*6.5)
        silt=f(x,y,47,69,5,.61)
        h=.75*value-.38*bevel-.55*fracture+.097*silt+.054*split+.083*fold
        pack("Slate",h,.19*fold+.31*silt-.75*bevel+.76*value-1.14*fracture,2.38)

    tick=time.time()
    stone();bark();slate()
    report("Blender "+bpy.app.version_string+" done in %.1f s"%(time.time()-tick))
except Exception:
    report(traceback.format_exc())
    raise
