"""Bakes two continuous sets of fibres, sediment and vortices plus 16 ink-in-water frames.
Run with Blender --background --factory-startup --python papermill.py
Packed data are linear masks. Red/green/blue/alpha layouts are documented in WetPaper.hlsl.
"""
from pathlib import Path
import traceback
import time

project = Path(__file__).resolve().parents[2]
out = project / "Assets/_Project/Resources/FinalChapter/Ink"
log = project / "output/final-update/logs/papermill.txt"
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
    rng = np.random.default_rng(126702)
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
    def rot(x,y,cx,cy,r,s):
        dx=x-cx;dy=y-cy
        angle=s*exp(-(dx*dx+dy*dy)/(r*r))
        ca=cos(angle);sa=sin(angle)
        return cx+ca*dx-sa*dy,cy+sa*dx+ca*dy

    def paper():
        x,y=grid(1024)
        # Fibres laid by alternating strokes of the screen, with a thin cross weave.
        g=f(x,y,105,37,4,.71)
        h=f(x+.002*g,y-.001*g,13,170,3,.64)
        thread=f(x,y+.00085*h,30,299,2,.6)
        fibres=norm(g*.52+h*.24+thread*.36+rng.standard_normal(g.shape,dtype=np.float32)*.48+
                    .62*(thread>1.35)+.2*(g<-1.4),.171)
        j=f(x,y,5,4,6,.52);k=f(x,y,4,6,6,.58)
        a=x+j*.019+k*.006;b=y+k*.019-j*.008
        wash=f(a,b,6,5,8,.66)
        # Rings deposited as a wash dries at multiple nested fronts.
        lake=f(a+.007*wash,b-.009*j,9,11,7,.57)
        rim=0.
        for iso,width,dark in [(-.48,.115,.4),(-.21,.07,.5),(.31,.092,1.1),(.56,.078,.54),(1.04,.065,.62)]:
            rim+=dark*exp(-((lake-iso)/width)**2)
        salt=norm(lake*.65+rim*1.05+wash*.36+g*.16,.208)
        u=x+f(x,y,4,2,6,.42)*.015+g*.00075
        striae=f(u,y,84,3,4,.57)*.69+f(u,y,286,5,2)*.44
        # Broken capillaries separate along the grain of a stave.
        bristle=norm(striae+.34*g+.29*wash+.28*rim,.211)
        save("Xuan",np.stack((norm(wash),salt,bristle,fibres),axis=2))

    def flow():
        x,y=grid(1024)
        a=f(x,y,5,6,7,.5);b=f(x,y,5,6,7,.5)
        u=x+.041*b;v=y-.041*a
        c=f(u,v,5,8,6,.52);d=f(u,v,7,6,6,.52)
        u+=.022*c;v+=.022*d
        cell=f(u,v,11,13,5,.58)
        strands=exp(-((cell-.28)*4.5)**2)+.56*exp(-((cell+.13)*7)**2)
        stream=y+.021*f(x,y,3,6,6,.46)+.0017*c
        lines=f(x,stream,2,94,4,.57)
        flake=f(x,stream,9,62,4,.61)
        white=norm(.8*lines+.56*flake+.35*c,.22)
        save("Swirls",np.stack((norm(.71*a+c),norm(.71*b+d),norm(cell*.7+.67*strands+.38*c,.22),white),axis=2))

    def billow():
        size=256
        result=np.zeros((size*4,size*4,4),dtype=np.float32)
        x,y=grid(size)
        key=rng.standard_normal((33,33),dtype=np.float32)
        fringe=rng.standard_normal((89,89),dtype=np.float32)
        for index in range(16):
            t=index/15
            u=x-.5;v=y-.5
            # Backtrace through an expanding asymmetric vortex pair, then the braids it sheds.
            u=u/(.76+.34*t);v=(v+.13-.23*t)/(.72+.31*t)
            for cx,cy,r,spin in [(-.235,.16,.105,3.8),(.198,.24,.088,-4.3),(.075,-.12,.102,5.4),
                                 (-.113,-.196,.094,-4),(.024,.315,.123,-3),(-.22,-.04,.15,-5.1),
                                 (.176,.052,.163,-6.1),(-.128,.102,.186,6.35)]:
                u,v=rot(u,v,cx,cy,r,spin*(.15+.92*t))
            n=tex(key,.5+u,.5+v+.06*t)
            g=tex(fringe,.5+u,.5+v-.025*t)
            u+=n*.009+.003*g
            v+=.015*tex(key,u+.26,v+.15)+.003*g
            m=exp(-((u+.04)**2/.019+(v-.057)**2/.014))*1.3
            m+=exp(-((u-.086)**2/.023+(v-.027)**2/.008))*1.13
            m+=exp(-((u+.012*sin(v*11))**2/.0031+(v+.145)**2/.023))
            m+=.36*exp(-((u+.12)**2/.008+(v+.056)**2/.029))
            edge=exp(-((m-.29)*7.)**2)+.43*exp(-((m-.095)*19)**2)
            cut=(np.minimum(.5-abs(x-.5),.5-abs(y-.5))*14).clip(0,1)
            m*=cut
            rgba=np.stack((m*.76,1-exp(-m*1.72),edge*.69*cut,(1-exp(-m*3.1))*cut),axis=2)
            i,j=index%4,index//4
            result[j*size:(j+1)*size,i*size:(i+1)*size]=rgba
        save("Billow",result)

    tick=time.time()
    paper();flow();billow()
    report("Blender "+bpy.app.version_string+" done in %.1f s"%(time.time()-tick))
except Exception:
    report(traceback.format_exc())
    raise
