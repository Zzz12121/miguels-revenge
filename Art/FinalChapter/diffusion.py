"""Brew four independent drops in water, 64 frames/channel. Run in Blender background.
A spectral velocity projection, midpoint advection and a bounded reverse correction
keep the thin folds under the moving surface. Linear density atlas, bottom left first.
"""
from pathlib import Path
import time
import traceback
import bpy
import numpy as np

root = Path(__file__).resolve().parents[2]
log = root / 'output/final-update/logs/diffusion.txt'
log.parent.mkdir(exist_ok=True, parents=True)
target = root / 'Assets/_Project/Resources/FinalChapter/Ink/Suspension.png'
target.parent.mkdir(exist_ok=True, parents=True)
start = time.perf_counter()
log.write_text("four-jet study\n", encoding="utf-8")
def note(*args):
    with log.open("a",encoding="utf-8") as f:
        print(round(time.perf_counter()-start,2),*args,file=f)

# Supersample the transport twofold before integration on the final pixel grid.
size=384
tile=size//2
N=tile*8
data=np.zeros((N,N,4),np.float32)
x,y=np.meshgrid(np.arange(size,dtype='f'),np.arange(size,dtype='f'))
u,v=(x+.5)/size-.5,(y+.5)/size-.5
kx,ky=np.meshgrid(np.fft.rfftfreq(size),np.fft.fftfreq(size))
inv=1/np.maximum(kx*kx+ky*ky,1e-10)
sponge=np.clip((.479-np.sqrt(u*u+v*v))*12,0,1).astype('f')

def project(a,b):
    i,j=np.fft.rfft2(a), np.fft.rfft2(b)
    normal=(kx*i+ky*j)*inv
    return (np.fft.irfft2(i-kx*normal).astype('f'),
            np.fft.irfft2(j-ky*normal).astype('f'))

def samples(dx,dy):
    xx=np.clip(x+dx,0,size-1.01)
    yy=np.clip(y+dy,0,size-1.01)
    ix=xx.astype('i')
    iy=yy.astype('i')
    base=iy*size+ix
    tx=xx-ix.astype('f')
    ty=yy-iy.astype('f')
    def interp(field, bound=False):
        f=field.ravel()
        a,b,c,d=f[base],f[base+1],f[base+size],f[base+size+1]
        out=(a+(b-a)*tx)*(1-ty)+(c+(d-c)*tx)*ty
        if not bound: return out
        return out, np.maximum(np.maximum(a,b),np.maximum(c,d))
    return interp

def study(k):
    rng=np.random.default_rng(906119+k*841)
    a,b,dye=(np.zeros_like(x) for _ in range(3))
    def dab(x0,y0,r):
        return np.exp(-((u-x0)**2+(v-y0)**2)/(r*r))
    # A bifurcated jet, a granular tongue, a lateral eddy and diverging shot.
    style=[(.0,.056,2.32),(.28,.043,2.09),(-.57,.064,1.88),(.18,.032,2.42)][k]
    tilt,width,force=style
    for i in range(38):
        centre=rng.uniform(-.126,.126)
        sx=centre*.71+tilt*(centre+.04)
        sy=-.154+centre*centre*2+rng.normal(0,.031)
        radius=rng.uniform(.008,width)
        peak=rng.uniform(.2,1.16)
        dye+=dab(sx,sy,radius)*peak
        if i%5==0:
            p=dab(-sx,sy-.012,radius*1.21)
            a+=p*rng.uniform(-2,2)
            b+=p*rng.uniform(.63,1.61)
    dye=1.55*(1-np.exp(-dye*.58))
    for i in range(24):
        dx,dy=rng.uniform(-.24,.24,2)
        r=rng.uniform(.014,.104)
        w=dab(dx,dy,r)*rng.uniform(-2.23,2.23)/r
        a+=(v-dy)*w
        b-=(u-dx)*w
    core=dab(.0,-.126,.124)
    a+=core*(tilt+u*6)*force
    b+=core*force
    for step in range(128):
        t=step/128
        # Lift, lateral shear and vorticity confinement.
        spin=(np.roll(b,-1,1)-np.roll(b,1,1)-np.roll(a,-1,0)+np.roll(a,1,0))*.5
        dy,dx=np.gradient(np.abs(spin))
        f=.227*spin/np.sqrt(dx*dx+dy*dy+.00012)
        a+=f*dy+dye*(np.sin(v*27+u*9+t*8)*.022)
        b-=f*dx-dye*(.024-.014*t)
        if step<34:
            p=dab(np.sin(t*31)*.056,-.183+t*.38,width*.87)
            dye=np.maximum(dye,p*(1.18-t*3.2))
            a+=p*(.23*np.cos(t*53)+.11*tilt)
            b+=p*.22
        a,b=project(a,b)
        half=samples(-a*.5,-b*.5)
        look=samples(-half(a),-half(b))
        next_dye,limit=look(dye,True)
        old=samples(a,b)(next_dye)
        dye=np.clip(next_dye+.456*(dye-old),0,limit)*sponge*.9985
        a,b=look(a)*.9962,look(b)*.9962
        if step%2==1:
            j=step//2
            xx,yy=tile*(j%8),tile*(j//8)
            deposit=1-np.exp(-dye*2.17)
            grain=deposit.reshape(tile,2,tile,2).mean(axis=(1,3))
            data[yy:yy+tile,xx:xx+tile,k]=grain
            if j in [0,16,32,48,63]: note(k,j,float(grain.max()),float(grain.mean()))

try:
    for channel in range(4): study(channel)
    image=bpy.data.images.new("Suspension",width=N,height=N,alpha=True,float_buffer=False,is_data=True)
    image.colorspace_settings.name="Non-Color"
    image.alpha_mode="CHANNEL_PACKED"
    image.file_format="PNG"
    image.filepath_raw=str(target)
    image.pixels.foreach_set(data.ravel())
    image.update()
    image.save()
    note("finished",target.stat().st_size)
except Exception:
    note(traceback.format_exc())
    raise
