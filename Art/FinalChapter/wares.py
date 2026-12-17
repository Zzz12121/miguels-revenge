"""Close shop goods, a tea-service, joinery and river furnishings. Shared origins are metres at floor level."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *
R=random.uniform
pine=c('5a4435',.128);work=c("332c24",.129);ash=c('978367',.13);straw=c('ad9167',.153)
glaze=c("eee6d6",.34);soot=c("3f4246",.35);cobalt=c('454e57',.36)
biscuit=c("ae8263",.33);teal=c("739288",.33);leaf=c("515c47",.95)
grain=c("ada08c",.061);silk=c("e7d7af",.18);petal=c("c8a694",.16)
coin=c('917950',.64)
def ray(angle):return V((cos(angle),sin(angle),0))
def ring(g,p,r,wire,dye,n=16):
    g.pipe([V(p)+r*ray(tau*i/n) for i in range(n+1)],wire,dye,5,False)
def urn(g,p,r,h,dye,shape=0):
    profile=[[(0,.57),(.043,.59),(.081,.57),(.19,.77),(.41,.96),(.56,1),(.72,.938),(.84,.801),(.93,.67),(.95,.728),(1,.71),(1,.59),(.92,.58),(.8,.54)],
             [(0,.52),(.044,.58),(.066,.54),(.14,.67),(.31,.92),(.53,1),(.68,.91),(.77,.65),(.83,.42),(.94,.38),(.984,.51),(1,.49),(1,.39),(.96,.32),(.88,.31)],
             [(0,.56),(.08,.52),(.21,.68),(.48,.85),(.97,1),(1,.98),(1,.91),(.84,.86),(.26,.56),(.25,.21)]][shape]
    g.spin(p,[(a*h,b*r) for a,b in profile],dye,18 if r>.1 else 12)
    if shape==0:
        for i in (.05,.94):ring(g,V(p)+Z*h*i,r*(.58 if i<.5 else .71),r*.019,cobalt)
        for j in range(7):
            s=ray(j*tau/7)
            b=V(p)+s*r*.987+Z*h*.5
            t=ray(j*tau/7+pi/2)
            g.pipe([b*.0+V(p)+s*r*.91+Z*h*.69-t*r*.14,b+s*r*.034,b+Z*.052*h+t*r*.154],r*.018,cobalt,4)
    elif shape==1:
        ring(g,V(p)+Z*h*.94,r*.386,r*.033,cobalt)
    else:
        ring(g,V(p)+Z*h*.916,r*.99,r*.031,soot,12)
def tea():
    g=Form()
    g.block((0,0,.009),(.58,.38,.019),pine,.007)
    for s in (-1,1):
        g.block((s*.285,0,.021),(.012,.38,.026),ash,.004)
        g.block((0,s*.187,.021),(.578,.012,.026),ash,.004)
    p=V((-.077,.019,.021))
    urn(g,p,.102,.148,glaze)
    g.spin(p,[(.14,.058),(.149,.081),(.161,.05),(.173,.009),(.181,.018),(.197,.013)],glaze,16)
    g.pipe(bez([p+X*.087+Z*.072,p+X*.142+Z*.047,p+X*.137+Z*.132,p+X*.182+Z*.143],11),lambda u:.032-.019*u,glaze,9)
    g.pipe(bez([p-X*.075+Z*.054,p-X*.178+Z*.015,p-X*.18+Z*.194,p-X*.047+Z*.12],15),.012,glaze,8)
    for s in (-1,1):
        centre=V((.151,.089*s,.021))
        g.spin(centre,[(0,.033),(.004,.048),(.011,.076),(.017,.082)],glaze,14)
        urn(g,centre+Z*.011,.052,.062,glaze,2)
        g.spin(centre,[(.055,.042),(.057,.043)],pine,12)
    g.finish("Tea",(0,0,0))
def basket(g,p,w,h):
    g.spin(p,[(0,w*.74),(.017,w*.82),(h*.8,w*.97),(h,w),(h,w*.91),(h*.56,w*.82)],straw,18)
    for k in range(14):
        a=ray(tau*k/14)
        g.pipe([p+a*w*.74,p+a*w*.9+Z*h*.48,p+a*w+Z*h],.008,shade(ash,R(.69,1.03)),4)
    for i in (.09,.45,.88,1.0):ring(g,p+Z*h*i,w*(.783+.234*i),.009,work if i<.9 else ash)
def fruit(g,p,w,tone):
    basket(g,p,w,w*.69)
    for j in range(18):
        a=j*2.399
        r=.68*sqrt(j/18)
        d=w*R(.178,.274)
        loc=p+ray(a)*w*r+Z*w*(1.19-r*r*1.32)
        g.oval(loc,(d,d,d*1.04),shade(tone,R(.64,1.38)),8,4)
        if j%2==0:
            g.pipe([loc+Z*d*.81,loc+Z*d*1.25+X*.017],.005,work,4)
            q=loc+Z*d
            g.panel([q,q+V((.04,-.012,.009)),q+V((.07,.02,.02)),q+V((.03,.023,.007))],leaf)
def counter(g):
    for s in (-1,1):
        for k in (-1,1):
            g.block((s*.67,k*.237,.374),(.073,.072,.73),pine,.007)
            for z in (.158,.625):g.block((s*.67,0,z),(.066,.54,.087),work,.005)
        g.block((0,s*.237,.61),(1.44,.073,.132),pine,.008)
        for i in range(5):
            x=i*.268-.536
            g.block((x,s*.274,.606),(.197,.024,.077),ash,.008)
    for j in range(4):
        g.block((0,(j-1.5)*.192,.735),(1.651,.188,.073),shade(pine,R(.79,1.33)),.007)
    for j in range(3):g.block((0,(j-1)*.168,.181),(1.37,.159,.037),work,.004)
def display(kind):
    g=Form();counter(g)
    if kind in (0,7):
        for row in range(3):
            for i in range(6):
                x=(i-2.5)*.242
                p=V((x,-.345+row*.068,.879+row*.198))
                tone=[glaze,soot,straw,silk,teal,cobalt,petal][(i+row*3)%7]
                g.spin(p,[(0,.102),(.022,.113),(.578,.108),(.584,.066)],tone,14,Y)
                for a in (.007,.04,.419,.452):
                    g.spin(p,[(a,.114),(a+.012,.116)],work if i%2==0 else silk,14,Y)
                for a in range(3):
                    r=.077-a*.021
                    g.spin(p,[(-.001,r),(0,r*.8)],shade(tone,.54),13,Y)
                g.spin(p,[(-.022,.024),(.04,.027)],ash,9,Y)
        for j in range(3):
            cloth=[]
            for i in range(9):
                a=i/8
                cloth.append([((j-1)*.454+.181*(q/5-.5),-.424-.033*sin(q*2.1+.49*i),.77-a*.512+.021*sin(q)) for q in range(6)])
            g.loft(cloth,[petal,teal,silk][j])
    if kind==1:
        g.block((0,0,.811),(1.6,.614,.12),pine,.012)
        for j in range(7):
            x=-.62+j*.207
            top=V((x,.128,.88))
            h=R(.13,.34)
            urn(g,top,.092,h,shade([glaze,biscuit,cobalt][j%3],R(.72,1.11)),1)
            for k in range(2):
                urn(g,V((x,-.16,.889+k*.045)),.083,.091,glaze,2)
    if kind in (2,6):
        for j in range(5):
            r=.16 if j%2 else .139
            p=V(((j-2)*.299,(j%2-.5)*.275,.774))
            h=R(.276,.415)
            urn(g,p,r,h,[teal,cobalt,glaze,biscuit,soot][j],j%2)
            if kind==2:
                g.spin(p,[(h-.025,.095),(h+.008,.11),(h+.051,.064)],petal,11)
                ring(g,p+Z*h,.112,.009,work,13)
    if kind==3:
        g.block((0,.187,1.174),(1.52,.29,.84),work,.021)
        for j in range(7):
            for k in range(4):
                p=V(((j-3)*.207,.046,.884+.193*k))
                g.block(p,(.198,.074,.178),shade(pine,R(.7,1.49)),.009)
                g.block(p-Y*.039+Z*.035,(.069,.004,.046),silk,.001)
                g.oval(p-Y*.051-Z*.028,(.016,.025,.018),coin,6,3)
        for j in range(3):
            g.spin((j*.361-.376,-.195,.828),[(-.1,.061),(.104,.073)],straw,11,Y)
    if kind==4:
        fruit(g,V((-.406,-.01,.77)),.317,c("9e844f",.14))
        fruit(g,V((.346,.012,.77)),.324,c("bac293",.12))
    if kind==5:
        for j in range(6):
            x=(j-2.5)*.238
            g.spin((x,-.08,.866),[(-.269,.011),(-.189,.032),(-.047,.081),(.114,.091),(.184,.065),(.255,.012)],
                   lambda i,j:cobalt if i<3 else ash,10,Y, .73)
            g.panel([(x,-.272,.87),(x-.086,-.402,.849),(x,-.369,.864),(x+.094,-.414,.845)],cobalt)
            for s in (-1,1):g.oval((x+s*.048,.107,.889),(.011,.013,.011),ink,6,3)
    g.finish("Counter"+str(kind),(kind*2,-3,0))

def extras():
    for k in range(3):
        g=Form()
        if k<2:
            fruit(g,V((0,0,0)),.326,straw if k==0 else petal)
        else:
            for j in range(3):urn(g,V(((j-1)*.336,.16 if j!=1 else -.161,0)),R(.165,.274),R(.33,.63),[soot,glaze,teal][j])
        g.finish("Basket"+str(k),(k*1.4,2,0))
    g=Form()
    urn(g,V((0,0,0)),.31,.58,glaze)
    g.spin((0,0,.499),[(0,.204),(.012,.204)],work,18)
    g.finish("Planter",(5,2,0))
    g=Form()
    g.beam((0,0,.01),(0,-1.94,.01),.075,.089,pine,.011)
    g.beam((0,0,-.362),(0,-1.29,.012),.076,.081,pine,.009)
    g.pipe(bez([(0,0,-.71),(0,-.19,-.13),(0,-1.39,-.24),(0,-1.66,0)],12),.028,ash,7)
    g.spin((0,-1.88,0),[(-.062,.044),(-.02,.065),(.121,.064)],work,8,Y)
    g.pipe([(0,-1.693,0),(0,-1.693,-.224)],.022,work,5)
    g.finish("SignHook",(6,2,0))
    g=Form()
    for s in (-1,1):
        for x in (-1,1):g.block((x*.39,s*.173,.23),(.064,.062,.46),pine,.009)
        g.block((0,s*.171,.31),(.898,.063,.092),pine,.008)
    g.block((0,0,.461),(1.05,.52,.09),ash,.021)
    g.finish("Seat",(7.6,2,0))
    g=Form()
    for i in range(22):
        p=V((R(-.39,.39),R(-.23,.23),.012))
        size=R(.028,.097)
        g.oval(p,(size*.93,size*.68,size*.58),shade(ash,R(.64,1.36)),6,3)
    g.finish("Pebbles",(9.1,2,0))

def gate():
    g=Form()
    for s in (-1,1):
        p=X*3.7*s
        for z in (.06,.38,4.54,5.62):
            g.spin(p+Z*z,[(0,.257),(.042,.289),(.139,.237),(.192,.214)],ash,12)
        for d in (-1,1):
            a=p+Z*4.229
            b=p+Z*5.56+X*d*1.086
            for side in (-1,1):
                g.pipe(bez([a,p+X*d*.15+Z*5.28,b-X*d*.076-Z*.66,b],13),.082,pine,8)
                g.pipe(bez([a,p+X*d*.63+Z*5.16,b-X*d*.48-Z*.29,b],12),.047,ash,7)
        for n in range(4):
            g.block(p+Z*(5.638+n*.137),(.461+n*.32,.57+n*.21,.152),ash if n%2 else work,.018)
    for z in (4.69,5.018,5.35,5.86):
        g.block((0,0,z),(8.85,.291,.123),pine,.013)
    for j in range(-18,19):
        x=.211*j
        if abs(x)<1.294:continue
        g.block((x,0,5.19),(.063,.312,.92),work,.01)
        g.beam((x,0,4.74),(x+.19,0,4.976),.041,.106,ash)
    for j in range(3):
        u=j/2
        w=2.55-1.06*u
        z=6.52+u*.734
        g.block((0,0,z),(w,1.443,.546),work,.014)
        for s in (-1,1):
            grid=[]
            for t in seq(0,1,9):
                grid.append([(x*w*(1.39-.56*t),s*(1.11-.67*t),z+.22*t+.396*t*t+.34*abs(x)**4) for x in seq(-1,1,19)])
            g.loft(grid,soot)
            g.pipe(grid[0],.067,ash,7)
    g.spin((0,0,7.77),[(0,.31),(.159,.13),(.209,.15),(.272,.082),(.53,.012)],soot,12)
    g.finish("Paifang",(0,7,0))

def make():
    tea()
    for i in range(8):display(i)
    extras();gate()
if __name__=='__main__':book("Wares",make)
