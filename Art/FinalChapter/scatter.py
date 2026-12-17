"""Original airborne fragments. Unity scales these unit silhouettes in metres, never stretches a sprite into a blade."""
import sys,os
sys.path.insert(0,os.path.dirname(__file__))
from inktool import *

def blossom(name,place,light,base,lip,weight):
    # Shallow cup, moving crease and curled point. Pigment in the vein, paler underside.
    cup=Form()
    w=7
    n=12
    grid=[]
    for t in seq(0,1,n):
        reflex=.18*sin(pi*t)-.113*t**4
        vane=sin(t*pi)**.71*(.238+.114*t)+.018*(1-t)
        row=[]
        for s in seq(-1,1,w):
            x=vane*s+.052*sin(t*2.92)
            y=t-.51-.064*s*s*t*t
            z=reflex+vane*(.53*abs(s)**1.51-.23*s*t+.103*sin(s*6+7*t))
            row.append((x,y,z))
        grid.append(row)
    def dye(s,t):
        def tint(i,j):
            u=i/(n-1);v=abs(2*j/(w-1)-1)
            pigment=mix(c(base),c(light),smooth(u+.136*v))
            washed=mix(pigment,c(lip),smooth((v-.72)*3.18)*(.31+.37*u))
            return shade(washed,1-.19*exp(-v*12)+.073*sin(j*8.7+u*3))[:3]+(weight,)
        return [tint(t,s),tint(t,s+1),tint(t+1,s+1),tint(t+1,s)]
    cup.loft(grid,dye)
    cup.finish(name,place)

def reed():
    m=Form()
    rows=[]
    for t in seq(0,1,11):
        v=.117*(sin(pi*t**.784)**.72)+.0015
        row=[]
        for x in [-1,0,1]:
            row.append((x*v+.174*sin(t*pi),t-.5,.071*sin(t*4.1)+v*(.27-.467*abs(x)+x*.605*sin(t*pi*1.87))))
        rows.append(row)
    def tint(i,j):
        def colour(x,y):
            q=mix(c("113139"),c("86c9b8"),smooth(x/10))
            return shade(q, [.32,1.05,.74][y])[:3]+(.46,)
        return [colour(j,i),colour(j,i+1),colour(j+1,i+1),colour(j+1,i)]
    m.loft(rows,tint)
    m.finish("Willow",(-1,0,0))

def splinter(name,x,scale,seed):
    m=Form()
    rand=random.Random(seed)
    n=7
    rim=[]
    for j in range(n):
        a=j*tau/n+rand.uniform(-.17,.17)
        r=rand.uniform(.37,.594)
        rim.append((r*cos(a)*scale,r*sin(a),rand.uniform(-.066,.066)))
    rings=[]
    for z,r,dx in [(-.226,.612,-.133),(-.052,1,0),(.02,1.008,.004),(.137,.78,.077)]:
        rings.append([(dx+s*r,t*r,z+k-s*.194) for s,t,k in rim])
    top=[c("62534a"),c("392e2d"),c("342f2e"),c("866652"),c("53443b"),c("241f20")]
    def tone(i,j):
        if j==1 and (i+seed)%3!=1:return c("dc903b",.86)
        return shade(top[(i+seed)%len(top)],(.27,.47,1)[j])
    m.sweep(rings,tone,True,False)
    m.finish(name,(x,-1.27,0))

def build():
    reed()
    blossom("Snow",(.1,0,0),"fff0f3","69264c","fffdf9",.61)
    blossom("Rouge",(1.2,0,0),"e786a8","330f2d","ffbcbb",.42)
    blossom("Aubergine",(2.34,0,0),"73487f","201127","ad759c",.31)
    splinter("Shale",0,1.03,36)
    splinter("Flint",1.22,.52,13)

book("Scatter",build)
