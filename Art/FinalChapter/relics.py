"""The eight winds and the returning seal. Guard at the origin, point at local Y=1.
Colour, silhouette, relief and cloud tracery are authored for the Inkbound game.
Run: blender -b --factory-startup -P Art/FinalChapter/relics.py
"""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from inktool import *

styles=[
    # spine tint / cutting light / enamel / half width / depth / crossguard / grip
    ('Reed','44747b','e1ffef','65cebf',.036,.012,.105,.215),
    ('Rime','8598b0','edfaff','badfff',.041,.015,.136,.243),
    ('Dawn','74383b','ffd2ae','ae493c',.051,.014,.107,.204),
    ('Oracle','634136','ffe5a4','dda84e',.058,.019,.126,.227),
    ('Obsidian','222136','bbbfcf','66596d',.081,.025,.133,.27),
    ('Bamboo','3c6655','e0f5db','82a665',.043,.016,.076,.305),
    ('Violet','534269','ebdeff','9779d6',.046,.013,.135,.209),
    ('River','455f89','d9f3fc','74a8bc',.04,.013,.146,.238),
    ('Union','242136','fffae1','ffca76',.072,.023,.162,.255)]
dark=c("1c1b24",.36)
amber=c("f0b766",.76)
gold=c("ffda8f",.628)
rose=c("965333",.606)
edge=c("fffae7",.445)
bright=c("ffffff",.8)

def contour(i,t):
    bell=sin(pi*t)
    if i==0:return -.047*bell*(.48+t),(.63+.52*bell)*(1-.28*t)
    if i==1:return 0,1-.22*t+.27*exp(-((t-.074)/.047)**2)
    if i==2:return .107*bell*(.5+t*.6),.747+.54*t+.13*sin(4*pi*t)*bell
    if i==3:return 0,.94-.139*t+.23*exp(-((t-.11)/.12)**2)+.169*exp(-((t-.801)/.093)**2)
    if i==4:return 0,1.09-.27*t+.083*sin(tau*t)+.083*smooth((t-.65)*18)
    if i==5:return -.029*sin(t*t*tau)*bell,.844-.247*t+.39*exp(-((t-.672)/.21)**2)
    if i==6:return 0,.646+.26*sin(pi*t*2)**2
    if i==7:return .018*sin(5*pi*t)*bell,.96+.19*sin(t*tau*3-.7)
    return 0,.964+.43*exp(-((t-.123)/.096)**2)-.403*t+.152*exp(-((t-.813)/.142)**2)

def etch(m,line,size,metal,steps=4):
    m.pipe(line,lambda t:size*(.13+.87*sin(pi*t)**.43),metal,steps,True,False)

def blade(m,i,lod,spine,lit,jewel,w,h,branch=0):
    long=i==8
    stop=[.631,.823,.734,.827,.893,.718,.764,.756,.782][i]
    def sample(t):
        x,wide=contour(i,t)
        if branch:
            # Twin watercourses share a pommel but separate in flight.
            x+=branch*(.027+.052*sin(t*pi)**.67)*(1-.81*smooth((t-.67)*3.03))
            wide*=.713
        k=sat((t-stop)/(1-stop))
        breadth=max(.002,(1-k**1.152)**.82)
        width=wide*w*breadth
        height=h*(1-.242*t)*max(.003,breadth)
        return x,t,width,height
    if lod:
        points=[0,.43,.72,.91,1] if i in (2,0,5,6,7) else [0,.55,stop,1]
        section=[(1,0),(0,-1),(-1,0),(0,1)]
        bands=[lit,spine,lit,spine]
    else:
        points=sorted(set(seq(0,1,61 if long else 45 if i==7 else 32)+[stop]))
        section=[(1,0),(.869,-.368),(.334,-.716),(.132,-.659),(.069,-.86),(0,-1),
                 (-.069,-.86),(-.132,-.659),(-.334,-.716),(-.869,-.368),(-1,0),
                 (-.869,.368),(-.334,.716),(-.132,.659),(-.069,.86),(0,1),
                 (.069,.86),(.132,.659),(.334,.716),(.869,.368)]
        broad=mix(lit,spine,[.51,.29,.301,.409,.83,.357,.38,.274,.154][i])
        thread=gold if i in (3,8) else lit if i!=4 else silver
        half=[lit,broad,shade(spine,.714),thread,spine,shade(spine,.656),thread,shade(spine,.471),shade(broad,.786),lit]
        bands=half+half
    rings=[]
    for t in points:
        x,y,a,b=sample(t)
        rings.append([(x+a*j,y,b*k) for j,k in section])
    def faces(j,k):
        tone=bands[j]
        def cast(f):
            g=points[f]
            v=.09+.43*g*g*g*g
            if lod:return mix(tone,lit,v)
            if j%10 in [1,8]:
                return mix(tone,lit,v*.57) if i!=4 else tone
            return mix(tone,lit,v*.31)
        return [cast(k),cast(k),cast(k+1),cast(k+1)]
    m.sweep(rings,faces,True,False)
    if lod:return
    for z in [-1,1]:
        for s in [-1,1]:
            def point(t,f):
                x,y,a,b=sample(t)
                return (x+a*f*s,y,z*(b*(.945-.62*abs(f))+.00023))
            if i!=5:
                mark=[point(t,.492+.149*sin(t*22+i)) for t in seq(.037,.39 if not long else .873,25)]
                etch(m,mark,.00137 if long else .00089,rose if i==4 else gold if i in (2,3,8) else jewel)
            if i in [3,4,8]:
                for k in range(9 if long else 4):
                    t=.14+k*(.063 if not long else .067)
                    q=[point(t,.14),point(t+.016,.44),point(t+.031,.68),point(t+.044,.36),point(t+.033,.264)]
                    etch(m,q,.0021,gold if long else jewel)
            if i==5:
                for k in range(3):
                    t=.133+.127*k
                    etch(m,[point(t,.742),point(t+.011,.39),point(t+.003,.13)],.00227,brass)
            if i==7:
                for k in range(5):
                    t=.113+.14*k
                    etch(m,[point(t,.31),point(t+.019,.754),point(t+.083,.419)],.002,jewel)

def wing(m,pts,width,depth,lit,base,lod=False):
    # Diamond sectioned filigree, raised crown and swept tips.
    strand=bez(pts,4 if lod else 17)
    rings=[]
    for n,p in enumerate(strand):
        t=n/(len(strand)-1)
        axis=unit(strand[min(n+1,len(strand)-1)]-strand[max(n-1,0)])
        side=unit(axis.cross(Z))
        f=(1-t**1.14)*(.792+.63*sin(4*t))+.016
        a=width*f
        b=depth*sqrt(f)
        rings.append([p+side*a,p-Z*b,p-side*a,p+Z*b])
    m.sweep(rings,lambda j,k:[base,lit,base,lit][j],True,False)

def jewel_ring(m,centre,a,b,z,gem,sc=1):
    x,y=centre
    loop=[(x+a*cos(t),y+b*sin(t),z) for t in seq(0,tau,25)]
    m.pipe(loop,.0033*sc,gold,6)
    m.oval((x,y,z),(a*.82,b*.86,.0077*sc),gem,9,6)
    m.oval((x-a*.28,y+b*.29,z+(.0067 if z>0 else -.0067)*sc),(.0026*sc,.0031*sc,.0021*sc),bright,6,4)

def wind(i,lod):
    name,shadeHex,litHex,enamel,w,h,l,grip=styles[i]
    m=Form();deep=c(shadeHex,.43);lit=c(litHex,.435);gem=c(enamel,.767)
    long=i==8
    for s in ([-1,1] if i==6 else [0]):
        blade(m,i,lod,deep,lit,gem,w,h,s)
    metal=gold if i in [2,3,5,8] else silver
    # Eight winds: pinions, stepped frost, trailing flame, cloud key,
    # paired shoulders, bamboo nodes, double crescent, crashing wave.
    controls=[
        [(.31,.04),(.7,.49),(.89,.9),(1,1.31)],
        [(.03,.18),(.51,-.31),(.74,-.39),(1,.21)],
        [(.08,.1),(.54,.67),(.937,.68),(1,-.44)],
        [(0,.11),(.47,.77),(.68,.75),(1,.08)],
        [(.11,.23),(.62,.34),(.94,.39),(.966,-.57)],
        [(.07,0),(.32,.37),(.97,.4),(1.02,.17)],
        [(.03,-.12),(.8,-.54),(1.14,.18),(.96,.79)],
        [(.067,.1),(.38,-.73),(.61,.78),(1,.42)],
        [(.01,-.11),(.49,.32),(.83,.17),(1.112,.877)]][i]
    thickness=.016 if i==5 else .044 if long else .031
    for s in [-1,1]:
        side=s*l
        def line(points,z=0):return [(side*x,y*l,z) for x,y in points]
        pts=line(controls)
        wing(m,pts,thickness,h*1.03,metal,deep,lod)
        if lod:continue
        for k in [-1,1]:
            z=h*k
            fillet=[V(a)+Z*(z*max(0,1-t)**.52) for t,a in zip(seq(0,1,19),bez(pts,19))]
            etch(m,fillet,.0039 if long else .00265,lit)
        if i==3 or long:
            # A lozenge and two cloud hooks enclose a void on each side.
            wing(m,line([(.04,-.269),(.421,-.176),(.788,-.446),(.896,-.696)]),thickness*.55,h*.7,gold,deep)
            pts=[(side*(.66+.194*cos(t)),l*(.014+.182*sin(t)),0) for t in seq(.21,5.828,17)]
            m.pipe(pts,lambda t:.0023+.0045*sin(t*pi),metal,6)
        if i in [0,2,7,8]:
            for j in range(4 if long else 2):
                y=(1.32-j*.27) if s>0 or i!=2 else (-.62+j*.16)
                pts=line([(.09,.028),(.44+j*.127,.531),(.617+j*.115,.779),(.546+j*.154,y)])
                wing(m,pts,thickness*.51,h*.42,lit,deep)
        if i==1:
            wing(m,line([(.07,.081),(.24,.481),(.64,.637),(.86,.488)]),.018,h*.82,lit,deep)
            wing(m,line([(.271,-.052),(.563,-.034),(.59,-.427),(.789,-.541)]),.015,h*.78,silver,gem)
        if i==4:
            m.block((s*.082,.011,0),(.078,.048,.041),dark,.007)
            for z in [-1,1]:m.block((s*.079,.011,.021*z),(.062,.009,.003),metal,.001)
        if i==6:
            for k in [1,-1]:
                z=h*k
                etch(m,bez(line([(.331,-.24),(.122,-.92),(.68,-.97),(.65,-.651)],z),19),.0044,gem)
        if long:
            # Distinctive open outer tines of the final blade. Negative space opens around the long centre.
            slender=[(.239,-.031),(.747,.278),(.667,1.638),(.468,2.403)]
            wing(m,line(slender),.016,.013,gold,dark)
            for k in [-1,1]:
                path=bez(line(slender,.008*k),29)
                etch(m,path,.0033,bright)
                sub=bez(line([(.113,.266),(.45,.417),(.767,.363),(.549,.81)],.025*k),15)
                etch(m,sub,.0044,gold)
                jewel_ring(m,(s*.094,.004),.011,.014,.011*k,amber,.639)
    rad=.022 if long else .018 if i==4 else .015
    res=5 if lod else 13
    handle=c("251f25",.13) if i in [2,3,4,8] else c("27323c",.14)
    pom=[(-grip,rad*.89),(-grip+.043,rad*1.22),(-.019,rad*1.16),(.018,rad)]
    m.spin((0,0,0),pom,handle,res,Y,1.09)
    if not lod:
        n=14 if long else 9
        for k in range(n):
            t=k/(n-1)
            p=-.051-t*(grip-.09)
            r=rad*(1.446+.071*cos(t*pi*4))
            m.spin((0,p,0),[(-.006,r*.74),(-.004,r),(.003,r*.993),(.005,r*.74)],
                   metal if k in (0,n-1) else mix(deep,handle,.529),8,Y,1.03,False)
        for z in [-1,1]:
            plate=[(.0,-.041,z*h),(.061,.019,z*h),(.024,.066,z*h),(.0,.157,z*h)]
            wing(m,plate,.021 if long else .014,.007,metal,deep)
            wing(m,[(-x,y,k) for x,y,k in plate],.021 if long else .014,.007,metal,deep)
            jewel_ring(m,(0,.012),.026 if long else .017,.041 if long else .025,z*h*1.416,gem,1.31 if long else 1)
        boss=[(-.054,rad),(-.035,rad*1.913),(-.011,rad*2.17),(.024,rad*2.54),(.057,.01)]
        m.spin((0,0,0),boss,lambda k,j:metal if j in (0,2) else deep,11,Y,1.31,False)
    cap=[(-.048,rad*.24),(-.025,rad*1.641),(0,rad*1.37),(.008,rad*.831)]
    m.spin((0,-grip,0),cap,metal,4 if lod else 10,Y,1.13,False)
    if not lod and i in [0,1,3,5,7,8]:
        hoop=[(rad*.99*cos(t),-grip-.045+rad*1.1*sin(t),0) for t in seq(0,tau,14)]
        m.pipe(hoop,.0034,metal,6)
        if long:
            for s in [-1,1]:
                wing(m,[(0,-.241,0),(s*.042,-.262,0),(s*.063,-.298,0),(s*.058,-.338,0)],.013,.013,gold,dark)
    m.finish(name+("Air" if lod else ""),(i*.49,-1.56*int(lod),0))

def arc(i):
    # Raised camber and worn edges. U runs heel to toe, V inside to outside.
    name,pts,extent,rise,reach=[
        ('Veil',[(-1,.026,-.29),(-.792,1.31,-.347),(.84,1.202,.446),(1.04,-.073,.347)],.341,.04,.16),
        ('Lift',[(-.78,-.11,-.71),(-.38,1.638,-.66),(.27,1.232,.38),(.32,.376,.93)],.241,.17,.18),
        ('Deluge',[(0,-.435,.737),(-.038,.393,1.413),(.037,1.146,.641),(0,1.16,-.336)],.481,.327,.098)
    ][i]
    m=Form()
    steps=66 if i!=2 else 85
    chain=bez(pts,steps)
    for strand in range(4):
        grid=[]
        for j,p in enumerate(chain):
            t=j/(steps-1)
            tangent=unit(chain[min(j+1,steps-1)]-chain[max(j-1,0)])
            n=unit(p-tangent.dot(p)*tangent)
            binorm=unit(tangent.cross(n))
            envelope=sin(pi*t)**.74
            thickness=extent*(.032+envelope*(.44+.9*t))
            row=[]
            for k in range(8):
                v=k/7
                flutter=1+.061*sin(v*4+51*t)+.086*sin(t*22+v*1.6+1.92)
                if k==0:flutter+=.119*sin(117*t)+.042*sin(t*257)
                if strand:
                    x=(strand*.259+.043*v-.99)+.203*sin(t*7+strand*.7)
                    y=(.353*sin(t*6+strand*7)+strand*.134)*thickness
                else:x=v-.88;y=rise*(v*(1-v)*.6+.2*sin(3*pi*t))*envelope
                row.append(p+n*(thickness*x*flutter)+binorm*y)
            grid.append(row)
        def tint(k,j):
            def vertex(y,x):
                u=y/(steps-1);v=x/7
                return u,v,strand/3,(.1+sin(pi*u)**.656)*(.41+.59*v)
            return [vertex(j,k),vertex(j,k+1),vertex(j+1,k+1),vertex(j+1,k)]
        m.loft(grid,tint)
    m.finish(name,(i*2.3,2,0))

def build():
    for lod in [False,True]:
        for i in range(len(styles)):wind(i,lod)
    for i in range(3):arc(i)

book("Blades",build)
