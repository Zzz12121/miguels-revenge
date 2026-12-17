"""Folding hills viewed from the river, long-distance storefronts and a hilltop watch pavilion."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *
from market import ash,pine,umber,slate,chalk,parchment,coal,jet,rattan,stone,wash
from canopy import fork,ray,rand,blade,brown,leaf,moss,sun,haze,bark,newleaf,ivory
R=random.uniform

def ridges(i):
    # Smooth periodic summits with several disjoint shoulder peaks. No conic primitives.
    g=Form()
    scale=[.94,1,1.07][i]
    n=[804,688,614][i]
    lo=[96.5,144,201][i]
    hi=[148,222,312][i]
    hill=R(0,tau)
    def belt(count,amplitude):
        return [(R(0,tau),R(.041,.168),R(.16,.85)*amplitude,R(.23,.69)) for _ in range(count)]
    stoneHill=belt([34,46,39][i],[19.2,41.7,76.5][i])
    lowHill=belt(21,[13.35,21.3,36.2][i])
    def peak(t,cones):
        value=0
        for a,w,h,crown in cones:
            x=abs((t-a+pi)%tau-pi)/w
            if x>=2.8:continue
            smoothTop=max(0,1-(x**(1.7+2*crown))*.91)
            core=exp(-1.75*x*x)
            value=max(value,h*(core*(1-crown)+smoothTop*crown))
        return value
    def ridge(t):
        horizon=peak(t,stoneHill)
        foothills=peak(t*.99999+.18,lowHill)
        return (horizon+foothills*.71+7.4+i*4.43)*(1+.047*sin(23*t)+.074*sin(54*t+hill)+.019*cos(114*t))
    data=[]
    for a in range(n+1):
        t=a*tau/n
        bottom=lo+7*sin(8*t+i)+2.3*sin(17*t)
        cap=hi+8*sin(19*t+hill)+11*cos(7*t)+4.9*cos(46*t)
        top=ridge(t)
        row=[]
        for f in seq(0,1,12 if i==0 else 10):
            bend=t+.033*(1-f)**2*cos(t*14+i)+.032*sin(pi*f)*sin(t*11+hill)
            wind=sin(f*4+t*47)*2.217+cos(f*7+t*88)*.793
            hillock=sin(16*t+i+f*3.4)+.52*cos(31*t-f*8)
            d=bottom+(cap-bottom)*f+wind+hillock*4.3
            h=-4+top*(f**1.41)+sin(f*pi)*(hillock+wind*.13)*3.8+R(-.36,.34)
            row.append((d*sin(bend),d*1.095*cos(bend)+8,h))
        if a==n:row=data[0]
        data.append(row)
    g.loft(data,stone)
    g.finish('Fold'+str(i),(0,0,0))

def distant(tall):
    g=Form()
    h=6.5 if tall else 3.7
    # Additional dark planes over the low-poly silhouette, with shutters, drips and a tiled gallery.
    for s in (-1,1):
        y=3.426*s
        for z in ([.28,3.08,3.31,h-.18] if tall else [.28,3.23]):
            g.block((0,y,z),(7.36,.17,.19),pine)
            g.block((s*3.64,0,z),(.174,6.86,.174),pine)
        for k in range(-2,3):
            x=k*1.743
            g.block((x,y,h*.5),(.148,.163,h),umber)
            if abs(k)<2:
                for z in ([1.72,4.89] if tall else [1.72]):
                    x=k*2.241
                    g.block((x,y+s*.094,z),(1.414,.054,1.86),umber)
                    g.block((x,y+s*.126,z),(1.156,.044,1.552),ash if s==1 else stone)
                    if s<0:
                        for q in (-1,0,1):g.block((x+.28*q,y-.178,z),(.046,.038,1.55),jet)
                        g.block((x,y-.179,z+.21),(1.28,.061,.081),umber)
        for k in (-1,1):
            g.block((3.62*s,2.69*k,h*.5),(.14,.145,h),umber)
            g.block((3.69*s,1.18*k,1.88),(.106,1.649,1.44),pine)
            if tall:g.block((3.69*s,1.18*k,4.73),(.08,1.457,1.46),pine)
    for j in (-1,0,1):g.block((j*2.48,-4.64,1.55),(.17,.184,3.12),umber)
    g.block((0,-4.63,2.89),(7.38,.213,.23),umber)
    g.loft([[(x,-3.31-1.94*f,3.58-.674*f+.22*abs(x/4)**4) for f in (0,.62,1)]for x in seq(-4,4,12)],slate)
    g.block((0,-5.11,2.92),(7.93,.26,.16),coal)
    g.block((1.38,-4.85,1.91),(.99,.64,1.83),pine)
    for j in (-1,1):g.spin((2*j,-4.83,2.35),[(0,.089),(.124,.31),(.56,.28),(.672,.15)],parchment,7)
    g.finish('Gallery'+str(int(tall)),(tall*11,0,0))

def corner(g,j,tier,base,step):
    a=tau*j/4
    radial=ray(a)
    tangent=ray(a+pi/2)
    w=step
    top=base+3.128*w
    roofRadius=6.293*w
    def xyz(x,y,h):return tangent*x+radial*y+Z*h
    def eave(u,t):
        r=roofRadius*(.32+.68*t)
        return xyz(u*r,r,top+w*(2.39*(1-t)**2+abs(u)**3*(.08+1.012*t**2)))
    g.loft([[eave(u,t)for t in seq(0,1,8)]for u in seq(-1,1,28)],lambda i,j:shade(slate,.704+.217*cos(j*tau/5)))
    for t in (.94,1):
        g.pipe([eave(u,t)for u in seq(-1,1,21)],.129*w,umber,6)
    for u in seq(-1,1,14):
        g.pipe([eave(u,t)+Z*.069*w for t in seq(.12,1,6)],(.178 if abs(u)>.95 else .045)*w,coal,5)
    for f,z in ((.41,.232),(.51,2.82),(.69,3.09),(.66,.14)):
        p=roofRadius*f
        g.beam(xyz(-p,p,base+z*w),xyz(p,p,base+z*w),.193*w,.231*w,umber)
    for k in (-2,-1,0,1,2):
        p=xyz(k*1.52*w,3.04*w,base)
        g.spin(p,[(0,.155*w),(.23*w,.225*w),(.29*w,.15*w),(3.552*w,.121*w)],pine,7)
        if abs(k)<2:
            g.beam(p+Z*.51*w,p+Z*2.56*w,1.29*w,.106*w,workpane)
            g.beam(p+radial*.065*w+Z*.84*w,p+radial*.065*w+Z*2.256*w,.066*w,.054*w,umber)
    for k in range(-6,7):
        p=xyz(k*.648*w,4.1*w,base)
        g.pipe([p,p+Z*.92*w],.052*w,pine,5)
    g.beam(xyz(-4.2*w,4.1*w,base+.89*w),xyz(4.2*w,4.1*w,base+.89*w),.134*w,.134*w,pine)
    g.pipe([eave(1,1),eave(1,1)+xyz(.24,.24,.51)*w,eave(1,1)+xyz(.37,.37,.856)*w],lambda t:(.184-.153*t)*w,coal,7)
    bell=eave(1,1)-Z*(.88*w)
    g.pipe([bell,eave(1,1)],.027,umber,5)
    g.spin(bell,[(0,.178),(.18,.133),(.322,.06)],pine,7)
workpane=c("a19270",.13)
def tower():
    g=Form()
    g.block((0,0,1.1),(9.06,9.062,2.2),stone,.11)
    base=2.2
    for i,w in enumerate((1.127,.956,.783,.66)):
        for j in range(4):corner(g,j,i,base,w)
        g.block((0,0,base+2*w),(5.79*w,5.79*w,4*w),chalk)
        g.block((0,0,base),(8.46*w,8.46*w,.21*w),pine)
        base+=4.25*w
    g.spin((0,0,base-.64),[(0,2.05),(.75,1.26),(1.05,.59),(2.16,.32),(4,.006)],slate,12)
    for i in range(4):g.oval((0,0,base+1.2+i*.4),(.57-.083*i,.57-.083*i,.153),ash,12,5)
    g.finish('BellTower',(30,3,0))

def willow():
    g=Form()
    root=V((0,0,-.12))
    # A hollow crown held to one side, laced with hanging, kinked fronds.
    main=fork(g,root,Z+.18*X,3.65,.314,bark,11,.044,.21,.31)
    for k in range(8):
        a=ray(k*2.41)
        fork(g,main[1],a-.51*Z,R(.748,1.21),.136,brown,6,.09,.12,.13)
    for j in range(8):
        p=main[5+j%5]
        v=ray(2.41*j)
        shoot=fork(g,p,v*.69+Z*R(.49,.84),R(2.039,3.22),.142,brown,8,.16,.21,.11)
        for k in range(4):
            p=shoot[k+4]
            a=ray(2.41*j+R(-.98,.98))
            twig=fork(g,p,a*1.24+Z*R(.15,.478),R(.67,1.462),.041,bark,6,.34,.21,.06)
            for m in range(4):
                origin=twig[2+m]
                length=R(1.12,3.186)*(1.0 if m<3 else .734)
                axis=rand()
                line=bez([origin,origin+a*.47+Z*.072,origin+axis*.46-Z*(length*.72),origin+axis*.27-Z*length+rand()*.354],14)
                g.pipe(line,lambda t:.0091*(1-t*.91),brown,3,False)
                for u in range(14):
                    a2=.82*a+(-1 if u%2 else 1)*axis*.81+rand()*.374
                    b=unit(a2-Z*(.484+.152*u))
                    p=line[u]
                    # Alternate their tilt to catch light on opposite sides of each frond.
                    wide=unit(b.cross(Z)+.19*Z)*R(.023,.049)
                    tip=p+b*R(.21,.397)
                    edge=(p+tip)*.5+a*.057
                    dye=random.choice((leaf,moss,sun,haze))
                    g.panel([p,p*.43+edge*.57-wide*.79,edge-wide,tip,edge+wide*.82,edge*.52+p*.48+wide*.62+Z*.018],
                            [shade(dye,.61),dye,dye,shade(dye,1.31),dye,dye])
                    if u%3==1:
                        blade(g,p,unit(a2+rand()*.5-Z*R(.43,1.71)),.32,.035,dye,.21,3)
            # Spring tufts, darkest around the secondary fork
            for h in range(23):
                v=rand()
                blade(g,twig[h%5]+v*R(0,.17),v+Z*R(-.42,.86),R(.21,.564),R(.033,.078),random.choice((leaf,sun,newleaf,moss)),.61,3,.21)
    g.finish('SilkWillow',(0,23,0))

def hackberry():
    g=Form()
    p=V((0,0,-.172))
    main=fork(g,p,Z-.167*Y,3.251,.373,bark,10,.047,.386,.256)
    for i in range(7):
        a=ray(i*2.46)
        seg=fork(g,main[1],a-Z*.328,R(.78,1.53),.186,brown,6,.054,.07,.071)
    for j in range(11):
        v=ray(j*2.39996)
        start=main[4+j%6]
        limb=fork(g,start,unit(v+Z*R(.25,1.87)),R(2.491,4.059),.153,brown,8,.08,.28,.129)
        for k in range(4):
            axis=ray(2.39*j+R(-1.16,1.16))
            twig=fork(g,limb[4+k],axis+.44*Z,R(.84,1.93),.048,bark,6,.33,.15,.09)
            for i in range(4):
                origin=twig[2+i]+rand()*.21
                width=R(.344,.891)
                for h in range(10):
                    direction=rand()
                    p=origin+direction*width*R(.11,.86)+Z*R(-.12,.25)
                    blade(g,p,unit(direction+.13*Z),R(.203,.528),R(.079,.139),random.choice((moss,leaf,brown if j==5 else sun,newleaf)),.28,3,.16)
    g.finish('OldScholarTree',(11,21,0))
def potted():
    g=Form()
    for j in range(27):
        a=ray(2.39996*j)
        p=rand()*.122
        twig=fork(g,p,unit(a*.55+Z),R(.294,.907),.011,brown,4,.22,.056)
        for k in range(3):
            blade(g,twig[k],unit(rand()+Z*.47),.31,.057,leaf if k<1 else sun,.274,3)
        for _ in range(3):
            p=twig[-1]+rand()*.053+Z*R(.0,.057)
            for j in range(5):
                normal=ray(1.2567*j)
                g.panel([p,p+normal*.062+Z*.037,p+normal*.08+Z*.084,p+normal*.04+Z*.091+ray(1.2567*j+.75)*.032],ivory)
    g.finish('WhitePeony',(17,21,0))
def make():
    for i in range(3):ridges(i)
    for tall in range(2):distant(tall)
    tower();willow();hackberry();potted()
if __name__=='__main__':book('Landscape',make)
