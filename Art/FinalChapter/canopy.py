"""Organic ink silhouettes and seasonal canopies. Deterministic branching, serration and venation."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *

R=random.uniform
bark=c("443b34",.11);brown=c("67554b",.12)
leaf=c("485249",.94);moss=c("626d50",.92);sun=c("92946f",.89)
newleaf=c("b9b994",.91);haze=c("898678",.91)
bud=c("ebd2c6",.81);ivory=c("fff7ec",.84)
flax=c("b39e75",.87)
stone=c("807a74",.26)
def ray(a):
    return V((cos(a),sin(a),0))
def rand():
    return ray(R(0,tau))
def fork(g,p,axis,length,thick,dye,steps,drop=0,rake=.1,last=.08):
    tip=p+axis*length-Z*(length*drop)
    curve=bez([p,p+(axis*.32+rand()*rake+Z*.16)*length,p+(axis*.74+rand()*rake+Z*(.14-drop*.34))*length,tip],steps)
    g.pipe(curve,lambda t:thick*(1-(1-last)*t)*(1+.12*sin(14*t)),dye,8 if thick>.04 else 5)
    return curve
def blade(g,p,direction,length,width,dye,down=.27,steps=4,rake=.14,thick=.34):
    axis=unit(direction)
    cross=unit(axis.cross(Z))
    if cross.length<.08:cross=rand()
    lateral=unit(cross+Z*R(-.76,.76))
    bend=rake*R(-1,1)*length
    grid=[]
    for u in seq(0,1,steps+1):
        local=p+axis*(length*u)+cross*(bend*sin(u*pi))-Z*down*u*u*length
        h=width*(.002+sin(u*pi)**.81)*(.76+.55*u)
        grid.append([local-h*lateral,local+Z*(h*thick),local+h*lateral])
    g.loft(grid,lambda i,j:shade(dye,1.1 if i else .77))
def flower(g,p,size,normal,variant=False):
    side=normal.cross(X if abs(normal.x)<.85 else Y).normalized()
    q=normal.cross(side)
    g.oval(p,V((1,1,1))*size*.287,brass,5,3)
    for k in range(5):
        a=tau*k/5
        tip=side*cos(a)+q*sin(a)
        second=side*sin(a)-q*cos(a)
        s=size*R(.81,1.23)
        edge=p+s*(tip*.68+normal*.16)
        centre=p+s*(tip*.48+normal*.038)
        g.panel([p+tip*.057*s,edge+second*.31*s,p+tip*s+normal*.28*s,edge-second*.33*s,centre],
                [bud,bud if variant else ivory,ivory,ivory,bud])
def plum(index,pot=False):
    g=Form()
    growth=.56 if index==0 else -.55
    # Lingering horizontal stem, then split upward. Knot scars and root flare.
    for k in range(0 if pot else 7):
        a=ray(tau*k/7)
        g.pipe([Z*.29,a*.17+Z*.17,a*.324+Z*.067,a*R(.44,.78)-Z*.015],[.118,.092,.057,.009],bark,7)
    trunk=[V((x*growth,y,z)) for x,y,z in [(0,0,-.08),(.31,.065,.36),(.21,.08,.65),(.08,.09,.77),(.086,.21,1.15),
        (.36,.12,1.49),(.59,.06,1.64),(.55,.031,1.86),(.662,-.076,2.14),(.84,.05,2.35),(1.03,.046,2.61),(1.58,.16,2.71)]]
    g.pipe(trunk,lambda t:.168*(1-.89*t)*(1+.18*sin(t*24)),bark,11)
    for k in range(5):
        axis=ray(k*2.4)
        g.pipe([p+axis*(.143*(1-i*.078))+rand()*.019 for i,p in enumerate(trunk[:-2])],lambda u:.027*(1-.96*u),brown,5)
    for j in range(9):
        loc=trunk[4+(j%7)]
        a=ray(j*2.4+index*.52)
        dr=(a*R(.65,1.04)+Z*R(.04,.83))
        path=fork(g,loc,dr,R(1.2,2.16),R(.04,.092),shade(bark,R(.7,1.34)),8,.12,.19)
        for k in range(6):
            start=path[2+k]
            d=unit(a*.31+rand()*.73+Z*R(.16,.86))
            spray=fork(g,start,d,R(.31,.86),.022,bark,5,.011,.13)
            for s in range(3):
                t=spray[s+2];n=unit(d+rand()*.73+Z*R(-.31,.37))
                branch=fork(g,t,n,R(.104,.39),.009,brown,4,.06,.13)
                for h in (1,3):
                    point=branch[h]
                    if random.random()<.78:flower(g,point,R(.042,.081),unit(rand()+Z*R(-.61,1.75)),index==1)
                    else:g.oval(point,(.027,.025,.03),bud,5,3)
                    if random.random()<.25:blade(g,point,rand()+Z*.12,.132,.029,moss,.22,3)
    g.finish(("PottedPlum" if pot else "Plum")+str(index),(index*5,7 if pot else 0,0))

def pine():
    g=Form()
    trunk=[V((x,y,z)) for x,y,z in [(0,0,-.08),(.03,.06,.45),(.39,.12,.86),(.58,.23,1.09),(.54,.31,1.56),(.49,.23,1.61),
        (.25,.28,1.88),(.11,.21,2.32),(.27,.18,2.66),(.83,0,2.81),(1.08,.07,3.09),(1.24,.04,3.34)]]
    g.pipe(trunk,lambda t:.252*(1-.89*t)*(1+.17*sin(t*28)),bark,13)
    for j in range(7):
        k=ray(2.399*j)
        g.pipe([Z*.32,k*.25+Z*.15,k*.51+Z*.06,k*R(.69,1.05)-Z*.04],[.16,.12,.073,.014],bark,8)
    for j in range(11):
        start=trunk[j%9+3];dir=ray(j*2.293)
        path=fork(g,start,dir+Z*R(.086,.42),R(.63,2.45),.083,bark,8,.18,.193)
        for k in range(5):
            p=path[k+3]
            bunch=fork(g,p,unit(dir*.34+rand()*.47+Z*.6),R(.33,.68),.034,bark,5,.064,.17)
            for m in range(3):
                c=bunch[2+m]+rand()*.073
                # Overlapping sprays of tapered needles, rough umbrella profile.
                for q in range(9):
                    a=ray(q*2.399)
                    t=c+a*R(.023,.27)+Z*R(-.054,.19)
                    hue=shade(leaf,R(.45,1.52))
                    for l in range(4):
                        spike=rand()*R(.085,.215)+Z*R(.08,.19)
                        w=rand()*.028
                        g.panel([t,t+spike*.27+w,t+spike,t+spike*.27-w],hue)
    g.finish("CloudPine",(10,0,0))

def banana():
    g=Form()
    for j in range(9):
        az=2.399*j
        d=ray(az);side=ray(az+pi*.5)
        h=R(.83,1.96)
        pivot=d*R(.09,.31)+Z*h
        stem=bez([V((0,0,0)),Z*(.36*h),pivot*.91,pivot+d*.12],7)
        g.pipe(stem,lambda t:.085-.051*t,shade(moss,R(.65,1.25)),7)
        length=R(.8,1.85)
        rise=R(.94,1.51)
        fall=R(.56,1.5)
        def mid(t):
            return stem[-1]+d*t*length+Z*(rise*t-fall*t*t)
        path=[mid(v) for v in seq(0,1,16)]
        g.pipe(path,lambda t:.024-.022*t,sun,6)
        for s in (-1,1):
            dye=shade(moss,R(.72,1.36))
            for m in range(13):
                a=m/13;b=(m+1)/13
                def point(q):
                    return mid(q)+side*(s*.284*sin(pi*q)**.72)+d*(.24*sin(pi*q))-Z*(.06+.034*sin(q*7))
                g.panel([mid(a),mid(b),point(max(a,b-R(0,.026))),point(a)],shade(dye,R(.73,1.22)))
                if m%3==1:g.pipe([mid(a),point(a)],.0037,sun,4)
    g.finish("Plantain",(15,0,0))

def bamboo():
    g=Form()
    for j in range(9):
        direct=rand();p=direct*R(.08,.49)
        tip=p+direct*R(.15,1.236)+Z*R(1.86,4.82)
        radius=R(.023,.057)
        tone=shade(moss,R(.48,1.32))
        for k in range(12):
            a=p.lerp(tip,k/12);b=p.lerp(tip,(k+1)/12)
            r=radius*(1-k*.059)
            g.pipe([a,a.lerp(b,.61),b],[r,r*.77,r],tone,7)
            g.pipe([b-Z*.018,b+Z*.018],r*1.24,sun,7)
            if k<3 or random.random()<.34:continue
            sprig=fork(g,b,rand()+Z*.49,R(.21,.64),.009,leaf,4)
            for q in range(6):
                blade(g,sprig[1+q%3],rand()+Z*R(-.51,.21),R(.18,.42),R(.021,.043),shade(leaf,R(.36,2.45)),R(.31,.78),4)
    g.finish('Bamboo',(20,0,0))

def weeds():
    g=Form()
    for j in range(31):
        a=rand();p=a*R(.03,.31)
        high=R(.19,.66);stem=V((0,0,0))
        colour=shade(moss,R(.51,1.79))
        blade(g,p,Z+a*R(.25,1.51),high,.023,colour,R(.17,.63),4)
        if j%3==2:
            path=fork(g,p,Z+a*.34,high*1.23,.009,colour,5,.16)
            b=path[-1]
            for i in range(9):
                axis=unit(Z*1.43+ray(2.4*i))
                blade(g,b+Z*(i*.012),axis,.08,.009,flax,.11,2)
    g.finish("Reed",(25,0,0))
    g=Form()
    for j in range(18):
        a=rand()
        blade(g,rand()*.11,a*R(.21,1.31)+Z*1.15,R(.09,.31),.017,shade(moss,R(.71,1.71)),.54,3)
    g.finish('Sedge',(26,0,0))

def ivy():
    g=Form()
    for i in range(9):
        p=X*(i-4)*.12+rand()*.06
        t=R(.29,1.82)
        stem=bez([p,p-Y*.16+Z*.12,p-Y*.31-Z*(t*.57)+rand()*.12,p+rand()*.16-Y*.25-Z*t],14)
        g.pipe(stem,lambda u:.012-u*.009,brown,5)
        for j in range(13):
            axis=rand()-Y*.64+Z*R(-.37,.38)
            blade(g,stem[j],axis,R(.084,.24),R(.029,.078),shade(leaf,R(.71,2.17)),.36,5)
            if random.random()<.15:flower(g,stem[j]-Y*.115,R(.042,.067),unit(-Y+rand()*.32))
    g.finish("Ivy",(1,9,2))

def lotus():
    g=Form()
    for i in range(16):
        p=rand()*R(.08,.93)+Z*R(.011,.08)
        r=R(.11,.27)
        h=R(.012,.048)
        pigment=shade(moss,R(.81,1.83))
        g.pipe([p-Z*.23,p],.008,moss,5)
        q=R(0,tau)
        for k in range(17):
            g.panel([p,p+ray(q+k*.355)*r+Z*(h+.012*cos(k*2.1)),
                     p+ray(q+(k+1)*.355)*r+Z*(h+.012*cos((k+1)*2.1))],shade(pigment,R(.89,1.04)))
    for k in range(3):
        p=rand()*.48
        q=p+Z*R(.18,.45)
        g.pipe([p-Z*.19,q],.012,moss,6)
        for j in range(16):
            axis=ray(j*2.39)+Z*R(.46,1.56)
            blade(g,q,axis,.17,.056,ivory if j%2 else bud,.06,4)
    g.finish("Lotus",(4,9,0))
def make():
    plum(0);plum(1);pine();banana();bamboo();weeds();ivy();lotus()
    plum(0,True);plum(1,True)
if __name__=='__main__':book("Canopy",make)
