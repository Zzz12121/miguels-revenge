"""Double-sided river arch and garden wall fitted around the stone posts of the existing town.
X is the cross-street direction. The lintel, title and roof follow the original clearances.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *
from market import ash,pine,umber,slate,chalk,parchment,coal,jet,rattan,stone,wash,timber,lettermesh
R=random.uniform

def swept_roof():
    tile=Form()
    width=5.57
    for face in (-1,1):
        def p(a,t):
            # The corners leave the roof plane as the rows approach the eaves.
            curve=abs(a)**4
            return V((a*width*(.894+.106*t),face*t*(1.48+.168*curve),
                 5.245+.819*max(0,1-t)**1.78+curve*(.18+.352*t)))
        tile.loft([[p(a,t) for t in seq(0,1,8)] for a in seq(-1,1,39)],
            lambda i,j:shade(slate,.747+.12*sin(i+3.15*j)),flip=face>0)
        tile.loft([[p(a,t)-Z*.091 for t in seq(0,1,5)] for a in seq(-1,1,25)],
            umber,flip=face<0)
        for j,a in enumerate(seq(-1,1,49)):
            path=[p(a,t) for t in seq(0,1.021,6)]
            tile.pipe(path,.056 if j%2 else .069,shade(slate,R(.75,1.18)),6)
            tile.spin(path[-1],[(0,.083),(.045,.084),(.052,.056)],coal,8,Y*face)
            if j%2==0:
                tile.spin(path[-1]+Y*face*.053,[(0,.044),(.012,.035)],stone,7,Y*face)
        for t,r,dye in ((1,.071,jet),(.956,.055,pine),(.91,.042,ash)):
            tile.pipe([p(a,t)-Z*(.089+(1-t)*1.52) for a in seq(-1,1,28)],r,dye,7)
        for side in (-1,1):
            tile.pipe([p(side,t)+Z*.075 for t in seq(0,1,7)],.118,coal,8)
            a=p(side,1)
            tip=bez([a,a+X*.29*side+Z*.083,a+X*.452*side+Z*.39,a+X*.59*side+Z*.55],9)
            tile.pipe(tip,lambda u:.169*(1-u**1.27)+.006,slate,8,aspect=.72)
            tile.panel([p(side,0),p(side,.56),p(side,1),p(side,1)-Z*.242,p(side,.42)-Z*.282,p(side,0)-Z*.46],coal)
    def ridge(a):
        return V((a*width*.914,0,6.088+.208*abs(a)**4))
    for z,s,dye in ((0,.133,jet),(.114,.101,stone),(.236,.116,coal)):
        tile.pipe([ridge(x)+Z*z for x in seq(-1,1,19)],s,dye,8)
    for side in (-1,1):
        pos=ridge(side)+Z*.115
        hook=bez([pos,pos+X*side*.584,pos+X*side*.346+Z*.836,pos+X*side*.165+Z*.903],12)
        tile.pipe(hook,lambda t:.212*(1-t)+.047,coal,9)
        tile.pipe([v+X*side*.223+Z*.05 for v in hook[:-2]],lambda t:.102*(1-t)+.018,slate,6)
        tile.oval(pos-X*.133*side+Z*.319,(.134,.127,.134),stone,9,5)
    tile.finish("Gable")

def console():
    g=Form()
    for height,w,d,h,dye in ((4.46,9.5,.32,.132,jet),(4.742,9.413,.759,.509,umber),
                             (5.044,10.387,.952,.113,ash),(5.19,10.81,1.416,.201,coal)):
        timber(g,0,0,height,w,d,h,dye,.021)
    for side in (-1,1):
        x=side*4.2
        for h,w,sz,color in ((.161,1.158,.145,slate),(.766,1.204,.103,stone),
                              (.882,.871,.146,coal),(.983,.784,.084,ash),
                              (3.947,.767,.111,pine),(4.154,.834,.274,umber),
                              (4.322,.983,.086,ash)):
            timber(g,x,0,h,w,w,sz,color,.026)
        for f in (-1,1):
            # Lapped brackets, upright, braces, and crescent cut-outs, set in from the stone arris.
            for k in (-1,1):
                timber(g,x+k*.291,f*.327,2.508,.08,.081,2.966,pine,.008)
            for j in range(4):
                timber(g,x,f*(.414+j*.179),4.369+.159*j,.556+.346*j,.249,.164,
                    ash if j==1 else umber,.012)
                for jx in (-1,1):
                    a=x+jx*(.171+.156*j)
                    timber(g,a,f*(.452+j*.186),4.498+.158*j,.169,.282,.16,coal,.014)
            for offset in (-.187,.083):
                a=V((x-side*.272,.29*f,3.346+offset))
                d=V((x-side*1.916,.29*f,4.462))
                path=bez([a,a-X*side*.05+Z*.171,d+X*side*1.17-Z*.176,d],13)
                g.pipe(path,lambda t:.097-.041*t,pine,7)
            for j in range(5):
                a=x-side*(.45+j*.197)
                b=4.48+.171*abs(2-j)
                g.beam((a,.376*f,4.124+.069*j),(a,.376*f,b),.047,.042,umber)
            # Centred wind-cloud scroll sawn into the face of the beam.
            for i in range(3):
                a=(i*.599+2.207)*side
                p=V((a,f*.398,4.748))
                path=[p+X*(.154*t*side*cos(t*8.8))+Z*(.143*t*sin(t*8.8)) for t in seq(.23,1.12,18)]
                g.pipe(path,lambda t:.011+.022*t,ash,5)
    for x in seq(-4.98,4.98,23):
        curve=.476*(abs(x)/5.5)**4
        g.beam((x,-1.436,5.071+curve),(x,1.436,5.071+curve),.093,.127,pine)
        for side in (-1,1):
            g.beam((x,.04*side,5.352+curve),(x,1.408*side,5.134+curve),.122,.107,umber)
    g.finish("BracketHall")
    g=Form()
    for side in (-1,1):
        x=side*4.2
        g.block((x,-.347,2.443),(.492,.031,2.506),parchment,.014)
        for k in (-1,1):
            g.block((x+.248*k,-.366,2.443),(.039,.064,2.592),umber,.007)
            g.block((x,-.365,2.443+k*1.278),(.54,.079,.043),umber,.01)
        lettermesh(g,"一水藏千巷" if side>0 else "輕舟載舊年",(x,-.369,2.443),.427,2.265)
    g.finish("Distich")

def moonwall():
    g=Form()
    # Wall has a single material and collision in the level. No real passage at these roundels.
    for z,d,h,dye in ((.148,.53,.309,slate),(.353,.576,.119,stone),
                          (2.811,.54,.091,umber),(3.117,.776,.138,coal)):
        timber(g,0,0,z,11.039,d,h,dye,.009)
    for face in (-1,1):
        for k in range(5):
            x=(k-2)*2.685
            g.block((x,.22*face,1.51),(.145,.109,2.835),shade(stone,1.36),.012)
        for k in (-1,1):
            x=2.669*k
            o=V((x,face*.222,1.641))
            g.spin(o,[(0,.789),(.038,.819),(.067,.759)],slate,32,Y*face)
            g.spin(o+Y*(face*.07),[(0,.671),(.019,.666)],shade(stone,1.54),26,Y*face)
            for r,dye,diam in ((.786,ash,.027),(.654,umber,.045),(.339,slate,.033)):
                line=[o+Y*(face*.096)+r*(X*cos(a)+Z*sin(a)) for a in seq(0,tau,29)]
                g.pipe(line,diam,dye,6,False)
            for j in range(12):
                a=tau*j/12
                b=tau*(j+1)/12
                k0=o+Y*(face*.094)
                g.beam(k0+.351*(X*cos(a)+Z*sin(a)),k0+.675*(X*cos(b)+Z*sin(b)),.04,.067,pine)
                if j%2:continue
                m=k0+.16*(X*cos(a)+Z*sin(a))
                g.oval(m,(.084,.037,.148),ash,7,4,Matrix.Rotation(pi*.5-a,3,'Y'))
            g.oval(o+Y*(face*.134),(.093,.053,.093),jet,9,4)
    for j,x in enumerate(seq(-5.43,5.43,46)):
        g.pipe([(x,-.451,3.163),(x,.01,3.336),(x,.453,3.172)],.082,shade(slate,R(.83,1.219)),6)
    g.finish("MoonPanels",(-10,0,0))

def threshold():
    swept_roof()
    console()
    moonwall()
if __name__=="__main__":book("Threshold",threshold)
