"""Roofed perimeter, trial hall, gate lights and practice props.
The walking surface stays at zero. Wall face starts at Y=0 looking down -Y.
Repeated wall segment is 6m. Gate pylons flank the 11.5m working doors at the real dojo.
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *
from canopy import rand,ray,fork,blade
import market

R=random.uniform
bark=c("503428",.13)
red=c("ac4333",.12)
pale=c("efdbad",.25)
dark=c("392928",.12)
cedar=c("774033",.12)
slate=c("354454",.28)
tile=c("687883",.26)
wet=c("59615c",.26)
cream=c("ffe4af",.72)
hemp=c("c49257",.18)
verdigris=c("547568",.43)
rope=c("e6c486",.18)
rich=c("e8bb67",.63)
indigo=c("2f4456",.18)

def note(g,label,p,w,h):
    start=len(g.dyes)
    market.lettermesh(g,label,p,w,h,-1,True)
    for j in range(start,len(g.dyes)):g.dyes[j]=rich

def roof(g,z,w,d,h,upsweep,ends=True,lite=False):
    n=max(9,int(w*3.2))
    def at(x,u,dz=0):
        v=(abs(2*x/w)**4)*upsweep
        return V((x,d*u,z+dz+h*(1-abs(u))**1.8+v*(.64+.36*u*u)))
    xs=seq(-w*.5,w*.5,n+1)
    rows=seq(-1,1,9)
    g.loft([[at(x,u) for x in xs] for u in rows],lambda i,j:shade(slate,.81+.015*j+.13*cos(i*4.4)))
    g.loft([[at(x,u,-.095) for x in xs] for u in rows],dark,False,True)
    g.pipe([at(x,0,.052) for x in xs],.146,slate,8)
    for side in (-1,1):
        path=[at(x,side,-.06) for x in xs]
        g.pipe(path,.104,cedar,6,soft=False,aspect=1.1)
        g.pipe([p-Z*.023-Y*(side*.075) for p in path],.052,rich,5)
        if ends:
            g.pipe([at(w*side*.5,u,-.03) for u in rows],.143,tile,8)
            fin=at(w*side*.5,0,.044)
            g.pipe([fin-X*(side*.64),fin,fin+X*(side*.27)+Z*.085,fin+X*(side*.49)+Z*.39],
                   [.143,.187,.102,.009],slate,7)
            g.spin(fin,[(0,.183),(.06,.188),(.076,.139),(.129,.056)],brass,10,X*side)
    if lite:return
    for i,x in enumerate(xs):
        mat=shade(tile,.62+R(0,.32))
        g.pipe([at(x,u,.007) for u in rows],.064,mat,6,cap=False)
        for side in (-1,1):
            a=at(x,side,.007)
            g.spin(a,[(-.081,.071),(.032,.085),(.06,.074),(.061,.055),(.045,.051)],mat,7,Y*side)
            if i%2==0:
                g.beam(at(x,side*.16,-.18),at(x,side*.87,-.174),.097,.127,dark)

def rail(g,x,y,z,h,dye):
    g.spin((x,y,z),[(.0,.262),(.15,.262),(.205,.211),(.314,.20),(.331,.17)],wet,8,soft=False)
    g.spin((x,y,z),[(.305,.155),(h-.43,.165),(h-.283,.19),(h-.245,.19)],dye,11)
    for i in (0,1):
        g.block((x,y,z+h-.194+i*.122),(.57+i*.32,.47+i*.35,.15),cedar if i else dark,.02)
        g.spin((x,y,z+.47+i*(h-.983)),[(0,.164),(.036,.168),(.09,.164)],brass,11)

def wall():
    g=Form()
    # Bevelled coping, lower granite, narrow openwork window with staggered muntins.
    for j in range(4):
        count=5 if j%2==0 else 6
        for k in range(count):
            w=6/count
            g.block(((k+.5)*w-3,-.069,.165+j*.33),(w-.014,.226,.319),shade(wet,R(.83,1.32)),.023)
    for z in (1.4,4.13,4.73):
        g.block((0,-.126,z),(6,.227,.133),cedar,.013)
    for i in (-1,1):
        x=i*2.62
        g.block((x,-.09,2.8),(.193,.195,2.73),cedar,.016)
        g.block((x,-.25,4.469),(.467,.89,.147),red,.015)
        g.block((x,-.195,4.64),(.69,.74,.182),dark,.019)
        g.block((i*1.19,-.082,2.94),(.13,.177,1.53),dark,.009)
    g.block((0,-.065,2.94),(2.34,.102,1.33),indigo)
    for z in (2.262,3.618):
        g.block((0,-.15,z),(2.67,.21,.118),dark,.013)
        g.block((0,-.215,z+.016),(2.5,.114,.024),brass)
    for i in range(13):
        g.block(((i-6)*.182,-.158,2.947),(.037,.042,1.3),cedar)
    for z in (2.499,3.404):g.block((0,-.154,z),(2.387,.059,.035),cedar)
    roof(g,4.952,6,1.195,.604,0,False)
    g.finish("GardenWall",(-8,0,0))

def lamp(g,p,size):
    def q(z):return p+Z*size*z
    g.pipe([q(.319),q(.911)],.018*size,dark,5)
    def stack(profile,col,s=14):
        g.spin(p,[(z*size,r*size) for z,r in profile],col,s)
    stack([(-.389,.132),(-.313,.205),(-.237,.241),(0,.274),(.247,.237),(.314,.19),(.382,.135)],cream)
    for a in seq(-.32,.32,11):
        r=.278-.812*a*a
        stack([(a-.005,r),(a+.006,r)],hemp)
    for side in (-1,1):
        stack([(side*.306,.2),(side*.352,.204),(side*.39,.145),(side*.43,.155)],dark)
        stack([(side*.369,.177),(side*.389,.157)],brass)
    stack([(-.78,.062),(-.69,.052),(-.57,.035),(-.55,.012),(-.525,.039),(-.481,.023),(-.43,.017)],red,8)

def gate():
    g=Form()
    for x in (-6.086,6.086):
        rail(g,x,-.04,0,6.767,red)
        for side in (-1,1):
            y=side*.61
            g.beam((x,.0,5.207),(x,y*2.728,6.8),.242,.28,cedar,.021)
            g.block((x,side*.045,6.83),(.48,4.08,.237),cedar,.024)
            g.block((x,side*.47,6.544),(1.43,.73,.162),dark,.029)
        lamp(g,V((x*.878,-1.02,5.107)),1.59)
    for j in (0,1):
        g.block((0,.0,6.524+j*.472),(13.49+j*.68,1.268,.39),cedar if j else red,.036)
        for h in (-1,1):
            g.block((0,.68*h,6.55+j*.475),(13.57,.14,.075),rich,.009)
    for i in range(-7,8):
        if abs(i)<3:continue
        g.block((i*.75,-.416,6.852),(.209,1.724,.254),dark,.026)
    roof(g,7.4,15.51,2.343,1.56,.93)
    g.block((0,-1.113,6.675),(4.14,.215,1.44),dark,.074)
    g.block((0,-1.232,6.675),(3.94,.062,1.28),brass,.02)
    g.block((0,-1.283,6.675),(3.8,.054,1.14),indigo,.02)
    note(g,"松風堂",(0,-1.319,6.675),3.29,1.09)
    for s in (-1,1):
        for z in (6.212,7.134):g.oval((s*1.778,-1.307,z),(.069,.039,.069),rich,9,5)
    g.finish("HallCrown",(8,0,0))

def maple():
    g=Form()
    t=[V(a) for a in ((0,0,-.15),(-.05,.06,.2),(-.13,.1,.8),(-.11,.15,1.34),(.21,.16,2),(.39,.32,2.35),(.49,.39,2.81),(.72,.41,3.14),(.86,.5,3.66))]
    g.pipe(t,[.69,.48,.405,.375,.36,.309,.294,.272,.238],bark,11)
    for i in range(6):
        a=ray((i+R(0,.51))*tau/6)
        g.pipe([t[3],a*.27+Z*.5,a*.62+Z*.15,a*R(1.275,1.563)-Z*.025],[.154,.21,.176,.013],bark,7)
    autumn=[c(k,.91) for k in ("792c19","a23a14","c23e14","dd611e","f6a828","ec8626")]
    for i in range(8):
        b=rand()
        p=t[5+i//3]
        a=unit(b*R(.41,1.26)+Z*(.34+i*.25))
        arm=fork(g,p,a,R(2.55,4.09),R(.103,.169),shade(bark,R(.76,1.076)),6,last=.265)
        for j in range(5):
            stem=arm[min(2+j,5)]
            subt=unit(b*R(.31,.92)+Z*R(.08,.88)+rand()*.94)
            branch=fork(g,stem,subt,R(.55,1.53),.061,bark,4,.066,.18,.136)
            for k in range(3):
                base=branch[2+k%2]
                q=base+rand()*R(.53,1.12)+Z*R(.02,.61)
                g.pipe([base,q],[.025,.007],bark,4)
                colour=autumn[random.randrange(0,len(autumn))]
                for n in range(26):
                    r=q+rand()*sqrt(R(0,1))*1.23+Z*R(-.371,.271)
                    a=rand()
                    l=R(.217,.507)
                    axis=(a+Z*R(-.64,.44))*l
                    right=a.cross(Z)*R(.164,.338)+Z*R(-.126,.146)
                    tint=shade(colour,R(.59,1.42))
                    m=r+axis*.45
                    g.panel([r,m-right,r+axis+Z*.045,m+right],[shade(tint,.52),tint,shade(tint,1.25),tint])
                    if n%2==0:
                        for side in [-1,1]:
                            g.panel([m,r+axis*.97+right*side*.84,m+right*side*.55],shade(tint,R(.75,1.22)))
    g.finish("AmberMaple",(14,12,0))

def signal():
    g=Form()
    g.pipe([(0,0,.0),(0,0,5.264)],.049,dark,8)
    g.pipe([(0,0,4.966),(1.46,0,4.966)],.045,brass,7)
    g.spin((0,0,5.09),[(0,.106),(.162,.107),(.495,.017)],brass,8)
    for k in range(4):
        z=4.852-k*.958
        g.pipe([(0,0,z),(.232,0,z)],.023,rope,5)
    def at(u,v):return V((.123+u*(1.13+.093*v)+.078*v*v,.11*v*sin(v*6.13+u*9)+.131*u*v,4.91-3.16*v+v**6*(u*.302+.206*cos(u*tau))))
    def dye(i,j):
        if j==16 or j==1:return brass
        return shade(indigo, .63+.28*(i%2)+.13*sin(j+i))
    g.loft([[at(x,u) for x in seq(0,1,11)] for u in seq(0,1,19)],dye)
    for side in (-1,1):
        p=at(.52,.4)+Y*side*.082
        g.pipe([p+V((cos(a),0,sin(a)))*.399 for a in seq(0,tau,31)],.021,rich,5)
        for a in range(3):
            u=V((cos(tau*a/3),0,sin(tau*a/3)))
            w=u.cross(Y)
            g.panel([p+u*.031,p+u*.131+w*.115,p+u*.347,p+u*.226-w*.053],rope)
    g.finish("SilkPennant",(-6,-7,0))

def scenery():
    g=Form()
    for i in range(13):
        p=rand()*R(.066,.57)
        for k in range(9):
            t=rand()
            blade(g,p+t*R(.014,.117)-Z*.032,Z*R(.44,1)+t*R(.4,1.1),R(.17,.49),R(.009,.032),c(random.choice(["979837","72783e","454f1e","797846"]),.95),.93,3)
    g.finish("Sedge",(-3,-4,0))
    g=Form()
    for r in range(28):
        p=rand()*R(.067,1.84)
        g.oval(p+Z*.008,(R(.033,.25),R(.053,.136),R(.022,.149)),shade(wet,R(.53,1.44)),6,3,Matrix.Rotation(R(.0,1),3,rand()))
    g.finish("Shale",(0,-3,0))

def threshold():
    g=Form()
    g.panel([(-5,-4.9,0),(5,-4.9,0),(5,0,0),(-5,0,0)],wet)
    g.finish("Apron",(12,-13,0))

def make():
    wall();gate();maple();signal();scenery();threshold()

if __name__=="__main__":book("Courtyard",make)
