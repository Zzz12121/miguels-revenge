"""Shoreline at returning tide. Pile centres 4 m apart. Z up, +Y along keels.
Use Blender factory settings. All sheets, hulls, ropes and shoals are procedural.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *
from canopy import rand,ray,blade
from wharf import coil
R=random.uniform
cedar=c("84472c",.126)
dark=c("37271f",.126)
sap=c("b57848",.124)
rope=c("b08b59",.18)
strand=c("dfc279",.18)
cloth=c("dfca9a",.22)
blood=c("a63523",.18)
navy=c("244655",.18)
moss=c("4b603b",.94)
slate=c("435554",.25)
foam=c("d5d8cd",.34)
flotsam=c("86765e",.12)
slip=c("302827",.14)
bamboo=c("bc8d47",.12)

def lashing(g,p,r,n=4):
    # Soft square, to fit the four sides of a squared post
    points=[]
    for a in seq(0,n*tau,n*12+1):
        d=ray(a)
        points.append(p+d*r/max(abs(d.x),abs(d.y))**.79+Z*(.026*a/tau))
    g.pipe(points,.0163,rope,5)
    for i in (-1,1):
        q=p-Y*(r+.018)+X*(.034*i)
        g.pipe([q+Z*.121,q+Z*.105-Y*.017,q-Y*.024,q-Z*R(.02,.16)+X*.041],.014,strand,5)

def pier():
    g=Form()
    lashing(g,V((0,0,-.17)),.153,5)
    # Dark metal cap; hammer heads, grain and knots.
    g.block((0,0,.01),(.339,.339,.072),dark,.013)
    g.block((0,0,.047),(.25,.25,.018),sap,.01)
    for i in (-1,1):
        for j in (-1,1):
            g.spin((i*.1,j*.1,.042),[(0,.018),(.018,.018),(.022,.006)],iron,7)
    g.finish("Knots",(0,0,2.18))
    g=Form()
    def sag(u):
        return V((.037*sin(pi*u),-4*u,-.089-1.096*u*(1-u)))
    pts=[sag(t) for t in seq(0,1,19)]
    g.pipe(pts,.026,rope,7)
    for k in range(2):
        g.pipe([sag(t)+.022*(X*cos(a+k*pi)+Z*sin(a+k*pi))
                for t,a in zip(seq(0,1,109),seq(0,23*tau,109))],.006,
                [strand,c("513725",.19)][k],4,False)
    g.finish("Bight",(0,0,2.18))
    g=Form()
    for i,t in enumerate([.2,.43,.51,.73,.79]):
        p=sag(t)
        drop=R(.14,.324)
        g.pipe([p,p-X*.039-Z*.042,p-Z*drop],.008,dark,4)
        p-=Z*drop
        g.spin(p,[(-.128,.015),(-.102,.057),(-.043,.074),(.009,.062),(.03,.024)],
               blood if i%3 else cloth,11)
        coil(g,p-Z*.069,.074,.008,2,navy)
    g.finish("Floats",(0,0,2.18))
    g=Form()
    for k in range(7):
        v=.195+k*.029
        coil(g,(.021*sin(k),.018*cos(k),.024+.018*sin(2*k)),v,.021,1.16,rope if k%2 else strand,.21,24)
    g.pipe([(.31,0,.016),(.58,-.04,.016),(.69,-.36,.016),(.89,-.43,.02)],.013,rope)
    g.finish("Hank",(-2,0,1.6))

def canopy():
    # Existing boats use Y in -3.2..3.2. Catch the gunwales at both half-ribs.
    g=Form()
    def point(t,s,d=0):
        a=s*1.47
        y=-.78+t*.952
        w=.775*max(0,1-(y/3.2)**2)**.55
        return V(((w+d)*sin(a),y,.589+(.783+d)*cos(a)+.078*t*t))
    g.loft([[point(t,u) for u in seq(-1,1,21)] for t in seq(-1,1,19)],
            lambda i,j:shade(rope,(.83+.187*sin(11.7*j))*(.79+.25*sin((i+.5)*.157))))
    for t in (-1,-.84,-.056,.834,1):
        g.pipe([point(t,u,.014) for u in seq(-1,1,17)],.028,dark if abs(t)>.9 else cedar,6)
    for s in (-1,1):
        g.pipe([point(t,s) for t in seq(-1,1,9)],.037,cedar,7)
        g.pipe([point(t,s*.35,.012) for t in seq(-1,1,9)],.014,navy,5)
        p=V((s*.789,.51,.58))
        g.pipe([p-Y*.038,p+Z*.14,p+Y*.038],.029,sap,7)
        a=p-X*(s*.154)-Y*.794+Z*.239
        b=p+X*(s*.463)+Y*1.444-Z*.27
        g.pipe([a,b],.027,sap,7)
        g.pipe([b,b+(b-a).normalized()*.23,b+(b-a).normalized()*.77],[.034,.128,.101],cedar,7,True,True,.243)
    g.pipe([(0,.86,.38),(.028,.9,1.863)],.037,bamboo)
    for i in range(4):coil(g,(.009,.89,1.581+i*.061),.047,.007,2,rope)
    pennant=c("b84a32",.93)
    g.loft([[V((.03+t*.577,.91+.088*sin(7*t),1.82-.12*t+v*(.198-.097*t)+.029*sin(t*8))) for t in seq(0,1,14)]
            for v in [-1,-.66,.3]],pennant)
    g.oval((0,2.31,.71),(.179,.182,.167),navy)
    coil(g,(0,2.31,.682),.182,.011,3)
    g.finish("Stern",(-5,0,0))

def junk():
    g=Form()
    def profile(v,l):
        w=max(.017,(1-v*v)**.68)
        return V((l*1.416*w,5.89*v,.819+.931*v*v+.39*v**3))
    for k in (-1,1):
        hull=[]
        for t in seq(-1,1,19):
            a=profile(t,k)
            hull.append([V((0,a.y,-.81)),V((a.x*.79,a.y,-.06)),a-Z*.17,a])
        g.loft(hull,lambda i,j:[dark,cedar,rope][i])
        g.pipe([profile(t,k) for t in seq(-1,1,19)],.068,dark)
    g.loft([[profile(t,i) for t in seq(-1,1,19)] for i in (-1,1)],sap)
    for k in (-1,1):
        g.pipe([(k,1.4,.92),(0,1.28,8.94)],.021,dark,4)
    for yp,ht,r in [(1.32,8.7,1),(-3.04,5.8,.524)]:
        g.pipe([(0,yp,.88),(0,yp-.39,ht+.34)],[.139*r,.075*r],dark)
        def sail(u,v):
            return V(((.527*u+v*.044+.807*sin(pi*v)*sin(pi*u*.92))*r,yp+(u-.48)*(4.48-1.05*v)*r-.39*v,
                      1.69+v*(ht-1.85)+(u-.36)*(1.35-.4*v)*r))
        # Battens and belly are built on the same continuous curve.
        g.loft([[sail(u,v) for u in seq(0,1,14)] for v in seq(0,1,17)],
            lambda i,j:shade(cloth if j<14 else blood,.94+.077*sin(i*.77+j)))
        for v in seq(0,1,9):
            g.pipe([sail(u,v) for u in seq(0,1,7)],.037,cedar,5)
        for u in [0,1]:
            g.pipe([sail(u,v) for v in seq(0,1,10)],.032,bamboo,5)
    g.pipe([(0,-4.36,1.61),(0,-3.39,6),(0,.93,9.11),(0,5.74,2.1)],.03,slip,5)
    g.finish("FairWind",(7,-3,0))

def islet(k):
    # Off-shore rock stacks with wind-shaped pines and uneven sheets of bedrock.
    g=Form()
    points=[]
    for i in range(31):
        a,b=rand()*R(0,1),rand()
        x,y=a.x*43,a.y*18
        z=max(.03,1-abs(a.x)**1.2-abs(a.y)**2*.65)
        h=(7+z*R(11,27))*(1+.25*sin(x*.324+k))
        if i<3:x,y,h=13*(i-1),0,21+8*sin(i*4+k*2)
        p=V((x,y,0)); r=R(4.2,10.9)
        points.append((h,p,b))
        n=random.randint(7,11)
        base=[ray(t)*R(.83,1.19)*r for t in seq(.0,tau,n+1)[:-1]]
        rings=[]
        for f,sc in [(-.41,1.05),(.03,1.25),(.18,1.1),(.65,.954),(.931,.724),(1,.5)]:
            rings.append([p+b*(f*h*.19)+q*R(.91,1.09)*sc+Z*(f*h+R(-.65,.67)+.212*q.x) for q in base])
        g.sweep(rings,lambda i,j:shade(moss if j==4 else slate,.74+.077*j+.17*sin(i*8.741)),True,False)
    for h,p,b in points:
        for j in range(3):
            q=p+b*(h*.19)+rand()*R(.184,3)
            tip=q+Z*(h+R(1.21,5.99))-X
            g.pipe([q+Z*(h-3.1),tip-X*.31,tip+X*1.7],[.64,.36,.1],dark,5)
            for n in range(4):
                at=tip+rand()*R(.2,2.6)-Z*(.452*n)
                size=R(1.1,3)
                g.oval(at,(size,.73*size,R(.73,1.2)),shade(moss,R(.28,.96)),6,3)
    g.finish("Headland"+str(k),(-50-k*105,44,-2))

def tide():
    g=Form()
    for j in range(25):
        a=rand()
        d=rand()*R(.091,.69)
        p=d-Z*.032
        for i in range(random.randint(3,6)):
            width=R(.009,.031)
            blade(g,p+rand()*.049,Z*.66+rand(),R(.25,.63),width,c(random.choice(["607448","a39d60","69803a","e7c985"]),.9),R(.12,.56),5)
        if j%3:continue
        top=p+Z*R(.32,.58)+a*.346
        g.pipe([p,top-a*.085-Z*.156,top],.005,moss,4)
        g.spin(top,[(-.036,.003),(.092,.018),(.124,.011),(.157,.002)],strand,6,Z+a*.512)
    g.finish("Spinifex",(0,3,0))
    g=Form()
    for j in range(18):
        d=rand()
        p=V((R(-1.68,1.68),R(-.243,.243),-.014))
        if j%3==0:
            # ribbed clam with a fragment of its lip in the sand
            r=R(.044,.093)
            g.loft([[p+r*u*(ray(a)+Z*(sin(a)*.17+.47*(1-u)+.105)) for a in seq(0,pi,11)]
                    for u in [.02,.46,.911,1]],lambda i,j:shade(foam,.72+.32*(i%2)))
        else:
            v=R(.035,.104)
            g.oval(p,(v,.64*v,.632*v),shade(slate,R(.75,2.384)),7,4)
    for j in range(4):
        t=rand()
        p=V((R(-1.12,1.12),R(-.228,.228),.017))
        q=p+t*R(.14,.78)
        g.pipe([p,p*.6+q*.4+Z*.024,q],[.011,.021,.009],flotsam,5)
    g.finish("Shells",(0,5,0))

def gull():
    g=Form()
    g.oval((0,0,0),(.088,.346,.095),foam,8,5)
    g.oval((0,.231,.061),(.074,.099,.073),paper,7,4)
    g.spin((0,.31,.061),[(0,.034),(.108,.01)],brass,5,Y)
    g.panel([(-.057,-.19,0),(-.114,-.45,.035),(.114,-.45,.035),(.057,-.19,0)],paper)
    g.finish("Gull",(1,7,1))
    g=Form()
    # Shoulder origin. The two sides articulate around the actual wing root.
    grid=[]
    for j,(l,a,b,z) in enumerate([(0,-.114,.162,0),(.27,-.195,.246,.057),(.48,-.189,.219,.046),
                                    (.687,-.234,.014,-.019),(.961,-.32,-.24,-.092)]):
        grid.append([V((l,a+(b-a)*u,z+.035*sin(u*pi))) for u in seq(0,1,6)])
    g.loft(grid,lambda i,j:slate if j==3 else shade(foam,.76+.056*i))
    for j in range(4):
        p=grid[3][j]
        g.panel([p,p+X*(.179+.02*j)-Y*.212-Z*.074,grid[3][j+1]],slate)
    g.finish("GullWing",(1,7,1))

def make():
    pier();canopy();junk();islet(0);islet(1);tide();gull()

if __name__=="__main__":book("Estuary",make)
