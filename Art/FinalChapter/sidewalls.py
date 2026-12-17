"""Rear streets, workshops and the roof line. The local wall is Y=0, front -Y.
These parts are fitted to existing walls. Outer hamlets go beyond the playable banks."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *
from market import ash,pine,umber,slate,chalk,parchment,coal,jet,rattan,stone,wash
from canopy import rand,ray,leaf,moss,sun,haze,bark,brown,newleaf,ivory,blade
R=random.uniform

def grate(g,x,z,w,h,mode=0,lite=False):
    def bar(a,d,s,t,depth,col=umber,y=-.081):
        g.block((x+a,y,z+d),(s,depth,t),col)
    # Inset pale grey paper, darker boards above the sill.
    bar(0,0,w+.178,h+.172,.051,jet,-.032)
    bar(0,0,w,h,.03,parchment if mode==0 else ash if mode==1 else wash,-.065)
    for i in (-1,1):
        bar(i*w*.5,0,.058,h+.138,.094,pine)
        bar(0,i*h*.5,w+.118,.069,.086,pine)
    if lite:
        for j in (-1,0,1):bar(j*w*.237,0,.04,h,.036)
    elif mode==2:
        for q in range(3):
            cx=(q-1)*w*.323
            for i in (-1,1):
                dx=w*.139*i
                g.beam((x+cx,-.107,z+h*.367),(x+cx+dx,-.107,z),.028,.035,jet)
                g.beam((x+cx,-.107,z-h*.367),(x+cx+dx,-.107,z),.028,.035,jet)
        for i in (-1,1):bar(0,i*h*.367,w,.05,.057)
    elif mode==0:
        for q in (-2,-1,0,1,2):
            bar(q*w*.174,0,.03,h,.038,umber,-.1)
        for j in (-1,1):
            bar(0,j*h*.278,w,.042,.047,jet,-.112)
            for q in (-2,-1,0,1,2,3):
                bar(w*(q-.5)*.174,j*h*.39,.027,h*.17,.046)
    else:
        for i in range(8):
            t=(i+.5)/8-.5
            bar(0,h*t,w,h*.111,.047,shade(pine,.86+.34*R(0,1)),-.092)
        for s in (-1,1):bar(s*w*.301,0,.043,h,.06,umber,-.121)
    bar(0,-h*.5-.051,w+.334,.08,.191,umber,-.084)
    if lite:return
    # Little flared canopy, round tile caps and a white stripe along the gutter.
    ww=w*.5+.243
    for k in range(8):
        x0=x+ww*(k/4-1);x1=x0+ww*.25
        zz=z+h*.5+.247
        def pt(u,y):return (u,-.029-.403*y,zz-.147*y+.064*((u-x)/ww)**4)
        g.panel([pt(x0,0),pt(x0,1),pt(x1,1),pt(x1,0)],slate if k%3 else coal)
        g.beam(pt(x0,0),pt(x0,1),.054,.043,stone if k%3==1 else slate)
    bar(0,h*.5+.088,w+.506,.073,.083,coal,-.41)

def plinth(g,width=7.2):
    x=-width*.5
    while x<width*.5-.01:
        w=min(width*.5-x,R(.38,1.135))
        h=R(.256,.344)
        g.block((x+.5*w,-.034,.021+h*.5),(max(.021,w-.008),R(.08,.127),h),shade(stone,R(.69,1.23)),.016)
        x+=w
    g.block((0,-.054,.382),(width+.053,.145,.119),coal,.014)
    for x in (-3.51,3.51):g.block((x,-.045,1.843),(.189,.141,3.56),umber,.016)
    g.block((0,-.048,3.291),(7.22,.097,.187),umber,.017)

def flank(style):
    g=Form()
    plinth(g)
    if style==0:
        for x in (-1.114,1.114):grate(g,x,1.931,1.847,1.234,0)
        for i in range(-10,11):
            g.block((i*.32,-.041,.654),(.303,.074,.472),shade(pine,R(.76,1.14)))
        g.block((0,-.057,.935),(6.92,.122,.099),umber)
    elif style==1:
        grate(g,-1.32,1.879,2.16,1.31,1)
        grate(g,1.449,2.352,1.65,.616,2)
        # Filled and shuttered. It must read as closed where the wall is solid.
        for j in range(6):
            g.block((1.449+(j-2.5)*.269,-.051,1.143),(.259,.092,1.337),shade(umber,R(.65,1.18)))
        for z in (.62,1.642):g.block((1.449,-.096,z),(1.72,.072,.09),pine)
    elif style==2:
        for i in (-1,0,1):grate(g,i*2.095,2.083,1.53,1.366,2)
        for h in (.643,.833,.989):g.block((0,-.026,h),(6.91,.075,.036),stone)
    elif style==3:
        # Preserve the original tea-house openings from sill to transom.
        for i in range(-2,3):
            g.block((i*1.766,-.041,1.826),(.131,.128,3.24),umber)
            for dx in (-.053,.053):g.block((i*1.766+dx,-.107,1.912),(.023,.034,2.02),ash)
        for z in (.74,1.196,2.678,2.779):
            g.block((0,-.048,z),(7.18,.144,.091 if z<2 else .054),pine)
        for x in (-2.646,-.882,.882,2.646):
            g.block((x,-.026,1.493),(.055,.043,.447),umber)
            for s in (-1,1):
                g.beam((x,-.077,1.299),(x+s*.326,-.07,1.554),.041,.035,umber)
                g.beam((x+s*.709,-.04,2.694),(x+s*.802,-.04,2.329),.043,.049,pine)
    else:
        # Interior rails and movable screens are separate from passable furnishing.
        for x in (-1.207,1.207):grate(g,x,1.974,1.88,1.496,0,True)
        for x in (-3.16,0,3.16):g.block((x,-.067,1.698),(.13,.127,3.23),pine)
    g.finish("Alcove"+str(style),(0,style*3.8,0))

def gallery():
    g=Form()
    for j in range(4):
        grate(g,(j-1.5)*1.57,1.379,1.194,1.471,j%2,True)
    for j in (-1,0,1):g.block((j*3.529,-.056,1.462),(.152,.156,2.978),umber)
    for h in (.03,.198,2.671,2.866):
        g.block((0,-.037,h),(7.233,.129,.137),pine if h==.198 else umber)
    for k in range(16):
        x=(k-7.5)*.423
        g.beam((x,-.018,2.721),(x,-.44,3.056),.073,.079,umber)
    g.finish("HighWindows",(0,19,0))

def hamlet(i):
    # Secondary homes behind the town. The gables and end walls follow the
    # actual pitch and raised corners of each roof, including underneath.
    g=Form()
    length=2 if i%2==0 else 3
    for a in range(length):
        w=R(3.16,3.779)
        d=R(2.246,3.196)
        upstairs=(2*i+a)%4 not in (0,3)
        h=R(6.46,7.4) if upstairs else R(3.62,4.126)
        cx=(a-(length-1)*.5)*8.415
        cy=R(-1.74,1.75)
        def p(x,y,z):return V((x+cx,y+cy,z))
        wall=shade(chalk,R(.843,1.121))
        g.block(p(0,0,h*.5), (w*2,d*2,h+.17),wall)
        g.block(p(0,0,.126),(2*w+.183,d*2+.189,1.06),slate)
        g.block(p(0,0,.74),(2*w+.293,d*2+.272,.218),ash)
        pitch=R(1.57,2.581)
        for side in (-1,1):
            for x in (-w,-w*.337,w*.337,w):
                g.block(p(x,side*d,h*.5),(.142,.173,h),umber)
                g.beam(p(x,side*d,h-.616),p(x,side*(d+.647),h),.137,.125,umber)
            for y in (-d,0,d):
                g.block(p(w*side,y,h*.5),(.175,.114,h),umber)
            for z in ((.817,h-.135,h*.5) if upstairs else (.786,h-.098)):
                g.block(p(0,d*side,z),(2*w+.215,.174,.17),umber)
                g.block(p(w*side,0,z),(.195,2*d+.169,.19),pine)
            for floor,z in enumerate([2.014,h*.727] if upstairs else [1.973]):
                door=(a+i+(1 if side==1 else 0))%3-1
                for u in (-1,0,1):
                    x=u*w*.67
                    if not floor and u==door:
                        g.block(p(x,d*side,1.84),(w*.53,.156,2.813),jet)
                        for b in (-1,1):
                            g.block(p(x+w*.116*b,(d+.076)*side,1.796),(w*.215,.064,2.57),shade(pine,.711))
                            g.block(p(x+w*.116*b,(d+.122)*side,2.707),(w*.159,.048,.548),wash)
                            g.block(p(x+b*.148,(d+.155)*side,1.769),(.077,.104,.234),ash)
                        for b in range(3):
                            g.block(p(x,(d+.25+b*.34)*side,.575-.18*b),(w*.62,.565,.268),ash if b%2 else slate)
                        continue
                    width=w*R(.428,.513)
                    g.block(p(x,d*side,z),(width,.104,1.54),coal)
                    g.block(p(x,(d+.066)*side,z+.138),(width-.128,.05,1.058),random.choice((parchment,ash,wash)))
                    count=4+(i+a)%3
                    for v in seq(-.36,.36,count):
                        g.block(p(x+width*v,(d+.102)*side,z+.139),(.043,.052,1.122),umber)
                    for up in (-.47,.341):
                        g.block(p(x,(d+.113)*side,z+up),(width+.055,.085,.066),umber)
                g.block(p(w*side,0,z),(.14,1.917,1.29),umber)
                g.block(p((w+.075)*side,0,z),(.056,1.638,.964),parchment)
                for v in (-.57,-.21,.21,.57):
                    g.block(p((w+.11)*side,v,z),(.055,.06,1.098),pine)
            def roof(x,t):
                flare=abs(x/w)**4*(.075+.348*t)
                return p(x*(.999+t*.158),side*(d+.815)*t,h+(1-t)**1.765*pitch+.156+flare)
            steps=(0,.26,.62,.856,1)
            g.loft([[roof(x,t) for t in steps]for x in seq(-w,w,11)],
                lambda k,j:shade(slate,(.62+.203*(j%3))*(1.17 if side==1 else .886)),flip=side<0)
            eave=[roof(x,1) for x in seq(-w,w,11)]
            g.loft([[v,v-Z*.193] for v in eave],coal,False,flip=side==1)
            for x in seq(-w,w,19):
                g.pipe([roof(x,t)+Z*.035 for t in steps],.045,shade(ash,.67),4,False)
            for j in (-1,1):
                edge=[roof(j*w,t) for t in steps]
                g.loft([[v,p(j*w,side*d*t,h)]for t,v in zip(steps,edge)],wall,False,flip=side*j==1)
                g.pipe(edge,.108,slate,5)
            if side==1:continue
            height=h*.512 if upstairs else 3.314
            for k in (-1,1):
                g.block(p(k*w*.93,-d-1.137,height*.467),(.161,.157,height*.936),umber)
                g.block(p(k*w*.93,-d-1.137,.449),(.334,.329,.904),ash)
            g.block(p(0,-d-1.137,height-.433),(w*2,.158,.19),umber)
            g.loft([[p(x,-d+.07-t*1.647,height+.073-.572*t+.206*(x/w)**4)
                for t in (0,.64,1)] for x in seq(-w,w,9)],coal,flip=True)
            if upstairs and i%2==1:
                g.block(p(0,-d-1.144,height+.59),(w*1.955,.128,.11),pine)
                for k in range(13):
                    g.block(p((k-6)*w*.158,-d-1.144,height+.11),(.078,.084,1.109),umber)
            else:
                for k in (-1,1):
                    g.pipe([p(k*w*.824,-d-1.284,height-.412),p(k*w*.824,-d-1.284,height-.768)],.041,jet,4)
                    g.oval(p(k*w*.824,-d-1.284,height-1.08),V((.184,.183,.314)),parchment,7,4)
        g.block(p(0,0,h+pitch+.248),(w*2.09,.301,.289),coal)
        for j in (-1,1):
            g.beam(p(w*j*.916,0,h+pitch+.22),p(w*j*1.071,0,h+pitch+.623),.247,.196,slate)
    g.finish('Neighbour'+str(i),(-25,11*i,0))

def pine_tree(i):
    g=Form()
    ht=R(6.42,8.32)
    # A single unbroken cambium, bough to branchlet, even across the river.
    trunk=bez([(0,0,-.122),(-1.04,.21,ht*.46),(1.443,-1.17,ht*.684),(.687 if i else -.382,.55,ht)],14)
    g.pipe(trunk,lambda u:(.35-.292*u)*(1+.079*cos(u*19)),bark,10)
    for j in range(6):
        u=ray(j*2.337)
        g.pipe([trunk[1],trunk[0]+u*.392+Z*.204,trunk[0]+u*R(.91,1.27)],[.159,.121,.031],bark,6)
    for k in range(10):
        p=trunk[4+k]
        direction=ray(k*2.4+i*4.77)
        lateral=Z.cross(direction)
        a=1-k/12
        path=bez([p,p+direction*.847-Z*.221,p+direction*2.774*a+Z*.41+lateral*.271,
            p+direction*(2.673*a)+Z*R(.497,.881)],7)
        g.pipe(path,lambda t:(.076+.102*a)*(1-.754*t),bark,7)
        for j in range(3):
            base=path[3+j]
            sprig=unit(direction+lateral*(j-1)*1.92)
            tip=base+Z*R(.376,.608)+sprig*R(.53,.871)
            g.pipe([base,base+Z*.214+sprig*.253,tip],[.065,.049,.034],bark,5)
            tone=random.choice((leaf,leaf,moss,haze))
            r=R(.81,1.24)*(.715+.36*a)
            # Flat interrupted sprays, darker in the shade, with distinct folded tips.
            for q in range(2):
                centre=tip+(sprig*.24+Z*.105)*q
                ring=[]
                n=18
                for y in range(n):
                    rr=r*(R(.435,.652) if y%2 else R(.786,1.119))*(1-.22*q)
                    v=ray(tau*y/n+q*.914)*rr
                    v.y*=.752
                    ring.append(v+Z*R(-.136,.119))
                layers=[[centre+v*t+Z*(z*r+R(-.026,.026)) for v in ring]for t,z in ((.2,-.157),(.718,-.05),(1,0),(.626,.126),(.164,.182))]
                g.sweep(layers,lambda e,m:shade(tone,.454+.233*m+.192*q+R(-.106,.106)))
                for z,v in enumerate(ring):
                    if z%2==1:continue
                    a0=centre+v*.57
                    out=unit(v+Z*.105)
                    across=unit(Z.cross(v))
                    hue=shade(tone,R(.74,1.31)+q*.09)
                    for b in (-1,0,1):
                        end=a0+(out+across*b*.17+Z*R(-.216,.33))*(R(.331,.617)*r)
                        g.panel([a0-across*.055,end,a0+across*.055+Z*.066],hue)
    g.finish('LayeredPine'+str(i),(15,10*i,0))

def baskets():
    g=Form()
    for a in (-1,1):
        for j in range(14):
            theta=tau*j/14
            base=ray(theta)*.277+X*a*.351
            pos=base+Z*.239
            g.block(pos,(.036,.119,.452),shade(ash,R(.649,1.14)),.008,Matrix.Rotation(theta,3,'Z'))
        for z in (.064,.378,.434):
            g.spin((a*.351,0,z),[(0,.294),(.012,.306),(.036,.298),(.036,.283)],umber,14)
        g.spin((a*.351,0,.389),[(0,.26),(.018,.257)],wash,14)
        loop=bez([(-.282,-.05,.448),(-.34,0,.934),(.37,0,.999),(.275,.05,.453)],17)
        g.pipe([v+X*(a*.351) for v in loop],.021,rattan,7)
    g.finish("Pails",(20,8,0))

def make():
    for i in range(5):flank(i)
    gallery()
    for i in range(4):hamlet(i)
    for i in range(2):pine_tree(i)
    baskets()

if __name__=="__main__":book("Lanes",make)
