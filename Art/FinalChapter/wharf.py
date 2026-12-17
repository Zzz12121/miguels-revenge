"""Late spring at the waterside. Decks, net rope, sampans and a carved moon bridge.
Z up, -Y faces the viewer. The landing's dry side is +X, water plane is Z=0."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *
from wares import pine,work,ash,straw,glaze,soot,teal,grain,silk,leaf,ring,basket,urn
from market import slate,umber,coal,stone,jet,spindle,bracket
R=random.uniform
hemp=c('bca87b',.17)
netDye=c('705d48',.15)
oiled=c('533826',.12)
luster=c('d8d2be',.16)
pewter=c('757e80',.35)
moss=c('545640',.93)
slab=c('afb0a2',.33)
ceramic=c('c8bda1',.35)

def coil(g,p,r,thick,turns,col=hemp,pitch=1.8,n=12):
    steps=max(6,int(n*turns))
    g.pipe([V(p)+V((r*cos(a),r*sin(a),a/tau*thick*pitch)) for a in seq(0,tau*turns,steps+1)],thick,col,5,False)

def pier(g,p,height):
    a=R(.084,.105);p=V(p)
    g.spin(p,[(-.56,a*.85),(-.02,a),(.28,a*.91),(height-.08,a),(height,a*.86)],oiled,9)
    g.spin(p+Z*height,[(.0,a*.71),(.012,a*.66)],ash,8)
    coil(g,p+Z*(height-.24),a+.009,.016,4)

def dock():
    g=Form()
    for j in range(15):
        q=(j-7)*.315
        g.block((.02,q,.41+R(-.017,.007)),(2.68+R(-.12,.12),.303,.16),
                shade(ash,R(.58,1.1)),.021,Matrix.Rotation(R(-.017,.017),3,'Y'))
        for k in (-1,1):
            g.spin((k*1.044,q,.465),[(0,.014),(.031,.019),(.041,.01)],iron,6)
        g.pipe([(1.27,q-.086,.493),(R(.13,.55),q-.062,.493),(R(-.6,-.15),q-.12,.492)],.005,work,4)
    for x in (-1.03,1.02):
        g.block((x,0,.28),(.16,4.85,.22),pine,.02)
        for j in (-2.15,0,2.15):
            pier(g,(x,j,0),1.29 if j<0 else 1.09)
    g.beam((-1.065,-2.15,.285),(-1.065,-1.74,0),.14,.16,pine,.012)
    for x in (-1.03,1.02):
        g.pipe(bez([(x,-2.18,1.14),(x,-1.33,.68),(x,-.76,.87),(x,0,.952)],13),.021,netDye,5)
    coil(g,(.12,-1.57,.54),.255,.027,3,netDye,1.44)
    g.finish('Pontoon',(0,0,0))
    g=Form()
    for j in range(5):
        g.block((.18*j,0,.164*j),(.315,1.63,.234),shade(slab,1-.08*j),.023)
        if j<4:
            g.block((.18*j-.061,-.54,.121+.164*j),(.14,.26,.023),stone,.008)
    g.finish('LandingSteps',(2,0,.33))

def castnet():
    g=Form()
    def knot(x,y):
        slump=.486*sin(pi*x)**.75
        return V(((x-.5)*2.085,-.092*sin(y*pi)*cos(16*x)-.135*sin(x*pi*y),
                  1.67-.81*y-slump*(1-y*.39)+.057*y*sin(22*x)))
    for s in (-1,1):
        g.pipe([(s*1.056,0,0),(s*1.049,.006,1.91)],lambda t:.044-.012*t,pine,7)
        coil(g,(s*1.049,0,1.62),.038,.009,4)
    g.pipe([knot(t,0) for t in seq(0,1,22)],.015,netDye,5)
    g.pipe([knot(t,1) for t in seq(0,1,22)],.009,pine,5)
    for i in range(15):
        p=knot(i/14,0)
        g.oval(p,(.04,.033,.06),straw if i%2==0 else ash,7,4)
    for sign in (-1,1):
        for j in range(-5,23):
            q=[knot((j+sign*t*5)/17,t) for t in seq(0,1,12) if 0<=(j+sign*t*5)<=17]
            if len(q)>1:g.pipe(q,.0046,shade(netDye,R(.56,1.34)),3,False)
    g.finish('CreelNet',(0,3,0))
    g=Form()
    for dx,dy,r,h in ((0,0,.28,.54),(.53,.27,.314,.625)):
        p=V((dx,dy,0))
        for j in range(16):
            theta=tau*j/16
            along=V((cos(theta),sin(theta),0))
            g.pipe([p+along*r*(1-.45*u**2)-along*.047*sin(pi*u)+Z*h*u for u in seq(0,1,8)],.012,netDye if j%2==0 else ash,4)
        for u in (0,.1,.27,.37,.47,.77,.86,.98,1):
            ring(g,p+Z*h*u,r*(1-.45*u**2)-.047*sin(pi*u),.012,straw)
    g.finish("FishTrap",(2,3,0))

def boat():
    g=Form()
    # One warped gunwale per side, inner slats and seats, a crescent of woven reed matting.
    def hull(t,r):
        y=(t-.5)*5.48
        x=.887*(1-abs(2*t-1)**2.48*.672)
        z=abs(2*t-1)**2.57*.359+.074*sin(t*pi*2)
        return V((x*r,y,z))
    seqs=seq(0,1,28)
    rings=[]
    for t in seqs:
        rings.append([hull(t,x)+Z*z for x,z in [(-1,.442),(-.85,.05),(-.64,-.139),(.64,-.139),(.85,.05),
              (1,.442),(.92,.442),(.72,.095),(-.72,.095),(-.92,.442)]])
    g.sweep(rings,lambda i,j:shade([oiled,jet,work,jet,oiled,pine,work,work,work,pine][i],.94+sin(j*.76)*.083),True,False)
    for s in (-1,1):
        for dx,z,r in ((1.01,.363,.025),(.96,.451,.041),(.935,.18,.014)):
            g.pipe([hull(t,dx*s)+Z*z for t in seqs],r,ash if z<.42 else work,7)
    for i,t in enumerate(seq(.023,.977,32)):
        q=hull(t,.84)
        g.block((0,q.y,.244+q.z),(q.x*2,.165,.067),shade(ash,R(.54,.91)),.006)
    for t in (.164,.696,.89):
        a=hull(t,.889);g.block((0,a.y,a.z+.433),(a.x*2.13,.296,.071),pine,.014)
    for i in (-1,1):
        g.pipe([(i*.656,-1.32,.45),(i*.656,.62,.45)],.052,work,7)
    def roof(t,u):
        a=pi*t
        return V((.78*cos(a),-1.45+2.13*u,.4+.95*sin(a)+.093*sin(2.2*u-.76)))
    g.loft([[roof(t,u) for t in seq(0,1,19)] for u in seq(0,1,24)],
           lambda i,j:shade(straw,.87+.133*sin(3*j)+.185*sin(i*4)),False,True)
    for j in range(9):
        g.pipe([roof(t,j/8)+Z*.018 for t in seq(0,1,22)],.029 if j%4==0 else .016,work,6)
    for j in range(11):
        g.pipe([roof(j/10,u)+Z*.013 for u in seq(0,1,9)],.014,oiled,5)
    for k in (0,1):
        for j in range(13):
            a=V((.0,-1.45+2.13*k,1.32))+(j-6)*X*.044
            g.pipe([a,a+Z*.055],.022,work,5)
    basket(g,V((.19,1.48,.333)),.234,.35)
    urn(g,V((-.248,.98,.317)),.116,.274,jet)
    g.pipe([(-.393,1.14,.537),(-1.18,2.86,.015)],.034,ash,8)
    g.beam((-1.18,2.86,.015),(-1.32,3.2,-.085),.145,.049,work,.018)
    coil(g,(-.15,-2.07,.47),.221,.02,3.3)
    g.finish('ReedCabin',(6,0,0))

def fish(g,p,scale):
    # Side-on silver bream suspended by the tail. Compressed across Y with a dark back.
    p=V(p);s=scale
    def at(x,y,z):return p+s*V((x,y,z))
    profile=[(0,-.026,.007),(.013,-.018,.025),(.049,-.011,.048),(.079,-.007,.063),
             (.114,.003,.072),(.151,.009,.069),(.193,.012,.056),(.26,.009,.033),
             (.299,.005,.016),(.315,.003,.014),(.338,.003,.018)]
    rings=[[at(x+r*cos(t),.52*r*sin(t),z) for t in (tau*j/12 for j in range(12))] for z,x,r in profile]
    back=mix(pewter,work,.53)
    def tone(i,j):
        f=.5-.48*cos(tau*(i+.5)/12)
        return mix(back,luster,f*(.71 if j<2 else .99))
    g.sweep(rings,tone)
    for sign in (-1,1):
        g.panel([at(.001,0,.301),at(.025*sign,0,.333),at(.071*sign,0,.404),
                 at(.017*sign,0,.386),at(0,0,.367)], [back,pewter,back,pewter,pewter])
        eye=at(-.031,sign*.023,.046)
        g.oval(eye,V((.013,.005,.013))*s,luster,8,4)
        g.oval(eye+Y*sign*.004*s,V((.009,.004,.009))*s,jet,8,4)
        g.oval(eye+Y*sign*.008*s+Z*.002*s,V((.002,.001,.002))*s,luster,5,3)
        g.pipe([at(x,y*sign,z) for x,y,z in ((-.066,.009,.073),(-.037,.028,.09),(.001,.036,.087),(.046,.021,.065))],.0029*s,back,4)
        g.panel([at(-.014,.031*sign,.094),at(.041,.035*sign,.136),at(.044,.039*sign,.174),
                 at(.011,.038*sign,.149)], [pewter,luster,back,pewter])
        g.pipe([at(-.011,.031*sign,.093),at(.027,.041*sign,.136),at(.043,.039*sign,.173)],.0018*s,back,3)
        g.pipe([at(x,y*sign,z) for x,y,z in ((-.032,.035,.09),(-.017,.036,.16),(.012,.031,.194),(.012,.016,.259),(.007,.008,.305))],.0016*s,luster,3)
    g.panel([at(.063,0,.096),at(.104,0,.133),at(.105,0,.198),at(.064,0,.182)],back)
    g.panel([at(-.049,0,.194),at(-.057,0,.264),at(-.017,0,.249)],pewter)
    g.pipe([at(0,0,.301),at(0,.002,.464)],.004,netDye,4)
    coil(g,at(.004,0,.306),.019*s,.004*s,2,netDye,n=6)

def rack():
    g=Form()
    for j in (-1,1):
        g.spin((j*1.16,0,0),[(0,.072),(.14,.077),(.18,.057),(2.52,.048)],pine,8)
        g.beam((j*1.16,0,.616),(j*1.16,-.34,.043),.063,.073,ash)
        g.beam((j*1.16,0,.42),(j*1.16,.34,.043),.062,.072,ash)
        coil(g,(j*1.16,0,1.93),.052,.014,3.8)
    for z in (1.39,2.04):
        g.pipe([(-1.35,.048,z),(1.39,.048,z-.027)],.033,ash,9)
        for j in range(10):
            s=R(.73,1.32)
            p=V((-1.04+j*.231,R(-.028,.057),z-.442*s-.02*j/10))
            fish(g,p,s)
    g.finish("SaltFish",(8,3,0))
    g=Form()
    for i in range(7):
        a=pi*(i-3)/21
        # Oyster baskets with open rims and diagonal woven ribs.
        p=V(((i%3)*.41-.41,i//3*.39-.32,0))
        basket(g,p,.193,.18)
        for k in range(6):
            aa=k*tau/5
            q=p+X*.112*cos(aa)+Y*.122*sin(aa)+Z*(.18+.012*k)
            g.oval(q,(.067,.052,.033),slab if i%2==0 else pewter,6,3,Matrix.Rotation(aa,3,'Z'))
    g.finish('Catch',(10,3,0))

def parasol():
    g=Form()
    g.block((0,0,.087),(.48,.46,.175),stone,.025)
    g.spin((0,0,.135),[(0,.078),(.26,.057),(2.75,.042),(2.87,.09),(2.97,.042)],ash,9)
    def at(u,v):
        x=cos(u*tau);y=sin(u*tau)
        rib=cos(tau*18*u)
        r=(1.69+rib*.062)*v
        h=2.99-.32*v-.324*v**3+.064*v*rib
        return V((x*r,y*r,h))
    g.loft([[at(t,v) for v in seq(.021,1,11)] for t in seq(0,1,73)],
           lambda i,j:shade(silk if i not in (1,8) else pine,.82+.29*cos(j*pi/2)),False)
    for i in range(18):
        a=i/18
        g.pipe([at(a,t)-Z*.019 for t in seq(.03,1,7)],.022,work,5)
        g.pipe([(0,0,2.29),at(a,.646)-Z*.046],.015,ash,5)
    g.pipe([at(t,1) for t in seq(0,1,73)],.029,work,5)
    g.finish('Oilpaper',(12,0,0))

def bridge():
    # Only ornament on the sides of an existing walkable and collidable stone arch.
    g=Form()
    def height(x):return 2.5*cos(pi*.05*x)
    for s in (-1,1):
        y=s*2.798
        for j in range(28):
            x=-9.75+j*.706
            t=-math.atan(-.392*sin(x*pi*.05))
            g.block((x,y,height(x)-.531),(.68,.153,.849),shade(slab,R(.63,1.1)),.023,Matrix.Rotation(t,3,'Y'))
        # Interlocking masonry from a rounded extrados to the inner arch.
        for j in range(37):
            a,b=(j+.025)/37,(j+.975)/37
            def pt(u,outer,d):
                x=16*u-8
                z=-1.23+2.516*sqrt(max(.01,1-(x/8)**2))
                if outer:z+=.53+.062*sin(6*u)
                return (x*(1.035 if outer else 1),y+s*d,z)
            rings=[[pt(t,0,-.21),pt(t,1,-.21),pt(t,1,.18),pt(t,0,.18)]for t in (a,b)]
            g.sweep(rings,shade(stone,R(.62,1.27)),True,False)
            g.panel([(x,y-s*.165,height(x)-.08) for x in (16*a-8,16*b-8)]+[pt(t,0,-.185) for t in (b,a)],stone)
        for j in range(10):
            x=-9.4+j*18.8/9; z=height(x)
            p=V((x,s*2.45,z+1.078))
            g.block(p+Z*.025,(.378,.382,.119),stone,.028)
            g.spin(p,[(.07,.15),(.1,.117),(.132,.103),(.21,.134),(.29,.092),(.33,.043),(.369,.004)],slab,9)
            g.spin((x,y+s*.114,z-.563),[(0,.157),(.041,.173),(.077,.13),(.084,.106)],stone,12,Y*s)
            if not j%3:
                g.spin((x,y+s*.182,z-.563),[(0,.116),(.035,.108),(.056,.064)],ash,8,Y*s)
            if j==9:continue
            r=x+18.8/9
            for k in (1,2,3,4):
                f=k*.2; q=x+(r-x)*f
                spindle(g,(q,s*2.45,z+(height(r)-z)*f),.73,slab)
            g.beam((x,s*2.45,z+.17),(r,s*2.45,height(r)+.17),.162,.139,stone,.015)
    g.finish('CarvedParapet',(0,12,0))
    g=Form()
    for k in (-1,1):
        g.beam((0,0,1.49),(0,k*.384,2.03),.068,.065,work)
    g.spin((0,0,0),[(0,.165),(.31,.14),(.39,.079),(1.95,.059),(2.16,.114),(2.32,.05),(2.43,.01)],work,8)
    g.beam((0,-.538,2.01),(0,.53,2.01),.07,.07,pine,.008)
    coil(g,(0,0,.414),.084,.011,4)
    g.finish('WatchLight',(12,3,0))

def make():
    dock();castnet();boat();rack();parasol();bridge()
if __name__=='__main__':book('Quays',make)
