"""Bake sixteen irregular water flecks. R core G atomisation B deposit A paper.
+X is the direction of flight. The very small masks are antialiased before mip generation.
"""
import bpy
from pathlib import Path
import numpy as np
root=Path(__file__).resolve().parents[2]
target=root/'Assets/_Project/Resources/FinalChapter/Ink/Spatter.png'
rng=np.random.default_rng(897823)
U=rng.uniform
scale=3
cell=128
n=cell*scale
sheet=np.zeros((cell*4,cell*4,4),dtype=np.float32)
s=(np.arange(n,dtype=np.float32)+.5)*2/n-1
x,y=np.meshgrid(s,s)
def sat(v):return np.clip(v,0,1)

def turbulence(size):
    # Periodic C1 interpolation at several scales.
    r=rng.normal(0,.61,(size+2,size+2)).astype(np.float32)
    u=(s+1)*size*.5
    i=np.floor(u).astype(int)
    q=u-i
    q=q*q*(3-2*q)
    h=(1-q)*r[:,i]+q*r[:,i+1]
    return ((1-q[:,None])*h[i]+q[:,None]*h[i+1]).astype(np.float32)

for index in range(16):
    k=index%4
    rough=[.28,.42,.76,1.02][k]
    fib=turbulence(48)*.038+turbulence(97)*.018
    w=turbulence(7)*.226+turbulence(15)*.136+turbulence(27)*.057
    v=turbulence(9)*.27+turbulence(18)*.11+fib
    fx=x+rough*(w+fib)
    fy=y+rough*v+.13*np.sin(x*U(2,6)+index)
    field=np.zeros_like(x)
    for j in range([5,7,10,15][k]):
        u=U(-.53,.49) if j else .23
        a=U(.176,.33) if j else .37
        b=a*U(.74,1.1) if j else .41-.057*k
        offset=U(-.12,.12)*(1.11+k*.563)
        d=((fx-u)/a)**2+((fy-offset)*(1.18-.39*fx)/b)**2
        field+=np.exp(-1.69*d)
    spray=np.zeros_like(field)
    for j in range(43):
        a=U(.018,.139)*(1-j/66)
        i=U(-.85,.658)
        v=U(-.77,.79)
        d=((x-i+fib)/a)**2+((y-v+fib)/(a*U(.53,1.4)))**2
        spray+=np.exp(-1.93*d)
    edge=sat((.944-np.maximum(abs(x),abs(y)))*13)
    density=field+.061*spray+fib*.212
    layer=np.stack((sat((density-.152)*9)*edge,sat(spray*2.41)*edge,
        sat(1.75*density)*edge,sat(.57+w+fib*2.41)*edge),axis=-1)
    u=index%4*cell
    v=index//4*cell
    sheet[v:v+cell,u:u+cell]=layer.reshape(cell,scale,cell,scale,4).mean(axis=(1,3))

img=bpy.data.images.new("Spatter",width=cell*4,height=cell*4,alpha=True,float_buffer=False,is_data=True)
img.colorspace_settings.name="Non-Color"
img.alpha_mode="CHANNEL_PACKED"
img.file_format="PNG"
img.filepath_raw=str(target)
img.pixels.foreach_set(sheet.ravel())
img.update()
img.save()
