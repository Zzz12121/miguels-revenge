"""Indigo dyer's house, blinds, stall & private gardens for the existing shore village.
Front of model faces Blender -Y. One cut (3.5 m) spans the existing six-door header.
"""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *
from canopy import rand,ray,blade,flower
R=random.uniform
lacquer=c("422620",.12); cedar=c("985832",.12); reed=c("c89954",.12)
weft=c("d1b78b",.18); twine=c("846144",.18); brass=c("bc844b",.59)
shale=c("273239",.47); linen=c("fff2cb",.19); clay=c("a75134",.36)
leaf=c("547841",.94); green=c("799946",.94); sky=c("5c92c0",.91)
indigo=c("1c3652",.21);dusk=c("863323",.21); plum=c("603247",.21);pine=c("285851",.21)

def ripple(g,point,x,y,r,dye):
    for v in (.56,.9):
        g.loft([[point(x+cos(a)*(v+q)*r,y-sin(a)*(v+q)*r,.004) for a in seq(.08,pi-.08,10)] for q in (-.054,.054)],dye)

def crest(g,pt,x,y,r,dye,kind):
    def spot(a,r):return pt(x+r*cos(a),y+r*sin(a),.0045)
    g.loft([[spot(t,r*u) for t in seq(0,tau,29)] for u in (.932,1.02)],dye)
    for i in range(kind):
        theta=tau*i/kind+.257
        z=.826 if kind==5 else .76
        h=pi*.81/kind
        g.loft([[spot(theta+a*h*u,b*r) for a in (-1,0,1)] for b,u in ((.124,.04),(.48,.91),(.684,1),(z,.065))],dye)
    g.panel([spot(t,r*.103) for t in seq(0,tau-.57,11)],brass)

def noren(name,x,dye,n):
    g=Form()
    g.pipe([(-1.923,0,.014),(1.923,0,.014)],.034,cedar,11)
    for sign in (-1,1):
        g.pipe([(sign*1.775,.128,.31),(sign*1.775,0,.054)],.021,twine)
        g.spin((sign*1.819,0,.014),[(-.028,.043),(.028,.043)],brass,10,X)
    for k in range(n):
        w=3.52/n-.013
        xc=3.52*((k+.5)/n-.5)
        h=.772+R(-.04,.05)
        for i in (-1,1):
            g.block((xc+i*w*.34,0,-.04),(w*.16,.069,.186),dye,.004)
        def pt(a,b,d=0):
            p=b/h
            return (xc+a+.008*p*sin(k+1.7),-.052-.054*p*p+.024*sin(a*19.5+k+p*.76)+.012*cos(34*a-p*1.8)-d,
                    -.083-b+.009*sin(18*a+k)*p)
        g.loft([[pt(a,b) for a in seq(-w/2,w/2,16)] for b in seq(0,h,9)],lambda i,j:shade(dye,1.03+.133*cos(i*.91+k)))
        for t in (.063,.099,.913,.938):
            g.loft([[pt(a,b,.004) for a in seq(-w/2,w/2,16)] for b in (t*h,t*h+.008)],weft)
        crest(g,pt,0,h*.423,min(.205,w*.295),linen,5+k%2)
        for i in (-1,0,1):ripple(g,pt,i*w*.313,h*.838,w*.144,weft)
    g.finish(name,(x,0,2.36))

def shadeScreen(g,long):
    # Each course has a curved edge and dark gap through to the shoji behind it.
    n=27 if long else 13
    for z in (.075,.42):
        g.beam((-.78,0,z),(.78,0,z),.064,.058,cedar,.004)
    g.pipe([(-.953,-.18,0),(.953,-.18,0)],.046,lacquer,9)
    for x in (-.77,.77):
        g.block((x,.015,.227),(.068,.061,.594),cedar,.008)
        g.beam((x,0,.482),(x,-.185,.014),.056,.06,cedar,.005)
    for i in range(n):
        v=i/n
        x=.91+.008*sin(i*2.77)
        g.block((0,-.154-.17*v,-i*.044), (x*2,.024,.042),shade(reed,R(.64,1.07)),.004)
    for x in (-.842,-.583,.583,.842):
        g.pipe([(x,-.18,.035),(x,-.356,-n*.044),(x,-.351,-n*.044-.061)],.009,twine,5)
        g.pipe([(x,-.349,-n*.044),(x,-.296,-n*.044-.176)],.014,twine,5)
    g.spin((0,-.337,-n*.044),[(-.936,.049),(-.909,.064),(.909,.064),(.936,.048)],reed,10,X)
    for x in (-.844,-.586,.586,.844):
        g.spin((x,-.337,-n*.044),[(-.022,.068),(.022,.068)],lacquer,10,X)

def perfume(g,p,h):
    g.spin(p,[(u*h,v*h) for u,v in [(0,.171),(.051,.19),(.114,.18),(.33,.352),(.49,.369),(.72,.274),
        (.793,.133),(.95,.134),(.974,.164),(1,.16),(1,.119),(.94,.115),(.884,.123)]],
        lambda a,b: [shale,brass,shale,pine,pine,c("cfa678",.31),indigo,shale,brass,shale,lacquer,lacquer][b],17)
def tub(g,p,r,h):
    g.spin(p,[(0,r*.87),(.89*h,r),(.99*h,r),(h,.93*r),(.81*h,.92*r)],lambda a,b:shade(cedar,.7+.167*(a%3)) if not b else lacquer,18,soft=False)
    for z in (.16,.77):
        rad=r*(.898+.137*z)
        g.spin(p,[(h*z-.011,rad),(h*z+.016,rad)],twine,18)
def blossom(g,p,h,r,dye):
    tub(g,p,r,h)
    start=p+Z*(h*.862)
    for k in range(20):
        a=rand()
        z=start+a*r*.54
        blade(g,z,a+Z*R(.37,1.21),r*R(.99,1.91),r*R(.12,.226),shade(leaf,R(.63,1.22)),R(.174,.48))
    for i in range(8):
        a=rand()
        b=start+a*R(.16,.55)*r
        end=b+Z*r*R(1.7,3.21)+a*r*.76
        twig=bez((b,b+Z*r*.81,end-a*.18,end),7)
        g.pipe(twig,.0065,leaf,4)
        for k in range(1,6):
            blade(g,twig[k],rand()+Z*.6,r*.667,.044,shade(green,R(.54,1.2)),.33,3)
        for j in range(5):
            v=rand()
            at=end+v*.045+Z*R(-.036,.024)
            g.oval(at,(.044,.044,.032),shade(dye,R(.81,1.22)),5,3)
            for s in range(3):
                pos=at+ray(tau*s/3)*.021+Z*.016
                g.oval(pos,(.028,.026,.026),mix(dye,linen,R(.21,.68)),4,2)

def lantern(g,p,r):
    g.spin(p,[(k*r,m*r) for k,m in [(-1.43,.49),(-1.23,.48),(-1.21,.69),(-.94,.88),(-.6,.985),(0,1),(.6,.985),(.94,.88),(1.21,.69),(1.23,.48),(1.43,.49)]],
           lambda i,j:lacquer if j in (0,9) else c("faac64",.719),15)
    for v in seq(-1.225,1.225,14):
        m=min(1.013,1.07-.26*abs(v)**3)
        if abs(v)<1.2:g.spin(p,[(v*r-.005,r*m),(v*r+.005,r*m)],clay,15)
    g.pipe([p-Z*(r*1.4),p-Z*(r*1.94)],.014,dusk)
    g.spin(p,[(-2.5*r,.048),(-2.28*r,.043),(-1.92*r,.019),(-1.87*r,.04)],dusk,9)
    g.oval(p-Z*1.894*r,(.041,.041,.056),brass,8,4)

def stall():
    g=Form()
    # The footprint and counter are contained by the original shop trigger.
    for s in (-1,1):
        x=1.116*s
        for y in (-.39,.39):
            g.block((x,y,.216),(.092,.092,.72),lacquer,.01)
        g.block((x,0,.168),(.081,.895,.082),cedar,.01)
        g.pipe([(x,.388,-.16),(x,.388,2.664)],.051,cedar,9)
        g.beam((x,.451,2.523),(x,-.758,2.227),.054,.074,reed,.006)
        g.beam((x,.386,1.714),(x,-.396,2.3),.057,.061,cedar,.007)
        g.spin((x,.388,2.608),[(0,.064),(.042,.065),(.066,.033),(.093,.004)],brass,9)
        g.block((0,s*.396,.505),(2.39,.078,.143),lacquer,.012)
    for j in range(6):g.block((0,(j-2.5)*.163,.608),(2.446,.162,.072),shade(cedar,R(.86,1.12)),.009)
    g.pipe([(-1.283,-.656,2.277),(1.281,-.656,2.277)],.037,lacquer,9)
    g.pipe([(-1.28,.417,2.558),(1.28,.417,2.558)],.044,lacquer,9)
    for i in range(5):
        gap=R(-.031,.01)
        def canopy(x,t):
            w=sin(13*x+t)*.009*cos(5*x)
            return x,t*1.119-.681,2.287+.295*t-.12*sin(pi*t)+w-.015*cos(x*10)
        a,b=(i-2)*.504-.253,(i-2)*.504+.253
        g.loft([[canopy(x,t) for x in seq(a,b,8)] for t in seq(0,1,9)],
            lambda k,j:shade(indigo,.933+i*.058))
        def pendant(x,y,d=0):
            u,v,w=canopy((i-2)*.504+x,0)
            return u,v-.007-.054*y-d+.019*y*sin(x*26+i),w-y
        h=.328+gap
        g.loft([[pendant(x,t) for x in seq(-.245,.245,8)] for t in seq(0,h,4)],shade(indigo,.964+i*.05))
        if i%2==0:crest(g,pendant,0,.145,.092,linen,6)
        else:
            for a in (-1,0,1):ripple(g,pendant,a*.139,.19,.072,weft)
        g.loft([[pendant(x,t,.005) for x in seq(-.245,.245,8)] for t in (h-.047,h-.032)],weft)
    for x,r in [(-.926,.181),(-.569,.118)]:
        p=V((x,-.41,1.847))
        lantern(g,p,r)
        g.pipe([p+Z*(r*1.381),p+Z*.504],.009,lacquer,4)
    # Keep the view under the valance open when the player walks behind the stall.
    g.v=[(x,y,z+.69 if z>1.12 else z) for x,y,z in g.v]
    # Textile down the front and over the top, with double-woven hems.
    def edge(x,y,d=0):
        return x-.18,-.5-.028*y*sin(x*19)-d,.655-y+.017*y*cos(x*12)
    g.loft([[(x,y,.651+.003*cos(x*27)) for x in seq(-.879,.52,32)] for y in (.451,-.503)],pine)
    g.loft([[edge(x,y) for x in seq(-.7,.7,36)] for y in seq(0,.357,6)],pine)
    for a in seq(-.58,.58,7):ripple(g,edge,a,.245,.092,weft)
    for a in (.263,.296):
        g.loft([[edge(x,y,.003) for x in seq(-.7,.7,36)] for y in (a,a+.012)],weft)
    for i,dye in enumerate((dusk,linen,plum,pine,indigo)):
        t=V((-.47,.027,.738))+Z*(i//3)*.162+Y*((i%3-.86)*.18+.06*(i//3))
        g.spin(t,[(-.336,.084),(.334,.084)],dye,14,X)
        for sign in (-1,1):
            g.spin(t+X*sign*.31,[(-.008,.085),(.008,.085)],weft,14,X)
            g.spin(t+X*sign*.177,[(-.013,.087),(.013,.087)],twine,14,X)
            g.spin(t+X*sign*.351,[(-.024,.024),(.024,.024)],reed,10,X)
    perfume(g,V((.83,.242,.644)),.526)
    perfume(g,V((1.024,-.12,.644)),.327)
    tub(g,V((.296,-.117,.651)),.281,.188)
    for i in range(21):
        u=i*.871
        a=ray(i*2.399)*(.04+.041*sqrt(i))
        p=V((.296,-.117,.969-.0086*i))+a
        g.oval(p,(.067,.068,.058),shade(c("f08b2e",.34),R(.757,1.3)),8,5)
        if i%3==1:blade(g,p+Z*.062,rand()+Z*.36,.112,.022,leaf,.37,3)
    g.finish("Dyer",(0,-3,0))

def make():
    random.seed(216712)
    for k,(name,dye) in enumerate([("ReedDye",indigo),("BeanDye",dusk),("IrisDye",plum),("PineDye",pine)]):
        noren(name,(k-1)*4.7,dye,6 if k%2 else 5)
    stall()
    # Transom sash, dark paper in the recess behind a repeating diamond joint.
    g=Form()
    for z in (-.282,.282):
        g.block((0,0,z),(3.893,.054,.046),lacquer,.005)
    for x in (-1,1):
        for u in seq(-.861,.861,9):
            g.block((x+u,0,0),(.027,.029,.54),cedar)
        for j in range(4):
            x0=x-.646+j*.431
            for i in (-1,1):
                g.beam((x0-.209,-.017,0),(x0,-.017,.246*i),.015,.017,reed)
                g.beam((x0+.209,-.017,0),(x0,-.017,.246*i),.015,.017,reed)
    g.finish("Ranma",(0,0,3.31))
    for k,long in enumerate((True,False)):
        g=Form()
        shadeScreen(g,long)
        g.finish("Sudare" if long else "Rolled",(k*2.3-4,3,2.82))
    for k,dye in enumerate((sky,c("c04a62",.937))):
        g=Form()
        blossom(g,V((-.187,0,0)),.387,.267,dye)
        perfume(g,V((.281,0,0)),.529)
        g.finish("Hortensia" if not k else "Camellia",(1+2*k,3,0))
    g=Form()
    g.beam((0,0,.014),(0,-.546,.014),.053,.078,cedar,.004)
    g.beam((0,0,.317),(0,-.363,0),.042,.042,cedar,.004)
    g.pipe([(0,-.405,0),(0,-.405,-.285)],.012,lacquer,6)
    lantern(g,V((0,-.405,-.529)),.198)
    g.finish("Votive",(4,-3,2.985))
if __name__=="__main__":book("Weavers",make)
