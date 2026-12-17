"""Cast guardian knockers, tension lashings and offerings. +Y into the gate and along the span."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *

oxide=c("406056",.43)
iron=c("3b3833",.41)
bronze=c("935b34",.53)
brass=c("ce9650",.59)
worn=c("bea271",.55)
straw=c("b18c53",.18)
sisal=c("816036",.18)
sunken=c("53392b",.18)
R=random.uniform

def hoop(g,p,r,thick,dye,n=32):
    g.pipe([V(p)+r*V((cos(a),0,sin(a))) for a in seq(0,tau,n+1)],thick,dye,8,False)

def faceplate():
    # Remain within the 125 mm depth of the actual pull with the old handle as pivot.
    g=Form()
    g.spin((0,0,.10),[(-.003,.326),(.008,.341),(.02,.332),(.027,.306),(.025,.284),(.039,.268),(.056,.233)],oxide,24,axis=-Y)
    for r,w in [(.316,.007),(.281,.01),(.235,.011)]:
        hoop(g,(0,-.029,.1),r,w,worn if r>.25 else bronze,40)
    for i in range(12):
        a=i*tau/12
        p=V((.297*cos(a),-.031,.1+.297*sin(a)))
        g.oval(p,(.018,.013,.018),brass,7,4)
    for side in [-1,1]:
        def curl(pts,w,dye):
            g.pipe(bez([(side*x,y,z) for x,y,z in pts],14),w,dye,7,aspect=.59)
        # The brow sweeps up into a flame. Offset the pupils to look toward the entrance.
        g.oval((side*.096,-.064,.127),(.079,.031,.056),iron,12,6)
        g.oval((side*.089,-.09,.123),(.039,.016,.035),brass,11,6)
        g.oval((side*.085,-.103,.12),(.016,.006,.021),iron,9,5)
        curl([(.012,-.073,.154),(.076,-.127,.153),(.144,-.076,.211),(.199,-.047,.266)],
             lambda t:.011+.036*sin(pi*t),brass)
        curl([(.019,-.061,.169),(.112,-.087,.218),(.13,-.051,.325),(.081,-.042,.363)],
             lambda t:.007+.029*sin(pi*t),bronze)
        for i in range(3):
            z=.022+i*.055
            curl([(.127,-.08,z),(.168,-.083,z-.061),(.24,-.063,z-.013),(.234,-.039,z+.047)],
                 lambda t:.042*(1-t)+.008,bronze if i!=1 else brass)
        curl([(.002,-.089,.063),(.04,-.117,.103),(.093,-.104,-.037),(.177,-.05,-.028)],
             lambda t:.028*(1-t)+.009,worn)
        g.oval((side*.044,-.086,.045),(.037,.024,.025),iron,9,5)
        g.spin((side*.078,-.081,-.015),[(0,.019),(.057,.005)],brass,7,axis=-Z)
    g.oval((0,-.069,.139),(.041,.033,.115),bronze)
    g.oval((0,-.079,.023),(.078,.03,.042),brass)
    g.spin((0,-.07,-.026),[(-.047,.052),(-.033,.055),(.033,.055),(.047,.052)],oxide,12,axis=X)
    hoop(g,(0,-.091,-.245),.214,.032,bronze,48)
    hoop(g,(0,-.12,-.245),.212,.004,worn,48)
    for i in range(7):
        a=(i-3)*.109
        g.oval((.214*sin(a),-.092,-.245-.214*cos(a)),(.036,.033,.036),
               brass if i%3==0 else bronze,9,5)
    g.finish("Guardian",(-1.2,-1,1))

def studs():
    g=Form()
    for k in range(11):
        p=V(((k-5)*.513,0,0))
        g.spin(p,[(-.005,.067),(.01,.067),(.019,.051),(.029,.046),(.045,.021)],brass if k%5==0 else bronze,10,-Y)
    for side in [-1,1]:
        p=X*side*2.56
        g.block(p+V((0,.008,0)),(.39,.012,.196),iron,.005)
        for sign in [-1,1]:
            g.pipe([p+V((side*t,-.004,.078*sign*cos(12*t))) for t in seq(-.17,.17,11)],.009,worn,5)
    g.finish("Rivets",(1,1,.3))

def lash():
    # Two coils around the hand rope, then a frapping turn tied around the dropper.
    g=Form()
    for side in [-1,1]:
        g.pipe([(.042*cos(a),side*(.016+.009*a/pi),.042*sin(a)) for a in seq(0,4*tau,35)],.0108,straw,5)
    g.pipe([(.029*cos(a),.026*sin(a),-.044-.011*a/pi) for a in seq(0,tau*3,25)],.0126,sisal,6)
    g.pipe([(-.04,-.054,-.033),(-.044,.028,.017),(-.018,.039,.047),(.029,.056,.028),(.053,.037,-.015),(.036,-.024,-.06),(.024,-.039,-.133)],.014,sunken,6)
    g.finish("Binding",(1,0,1.5))
    # Span is one metre long in the export. The transform shears it to both measured heights.
    g=Form()
    for k in range(2):
        g.pipe([(.032*sin(t*pi),t,-.03-1.049*(t if k==0 else 1-t)-.091*sin(t*pi)) for t in seq(0,1,10)],.0104,sisal if k==0 else straw,5)
    g.pipe([(.032+.024*cos(a),.5+.013*sin(a),-.65+.009*a/pi) for a in seq(0,4*pi,15)],.0088,sunken,5)
    g.finish("CrossTie",(1,0,1.5))

def blessing(k):
    g=Form()
    base=c(["9e3625","3b626d","cc8933"][k],.92)
    thread=c("e8bf70",.92)
    def point(u,v):
        return V((.021+u*u*.074+.046*sin(7*u)+.009*sin(4*u+v*5),.114*v+.044*u+.042*u*sin(11*u+.48*k),-.048-u*(.532+.071*k)+.082*u**6*abs(v)))
    def dye(i,j):
        if i in [0,7] or j in [2,16,18]:return thread
        return shade(base,.87+.16*sin(i*pi*.378)+.056*cos(j*.713))
    g.loft([[point(u,v) for v in seq(-.5,.5,9)] for u in seq(0,1,21)],dye)
    def line(path,r):
        for side in (-1,1):g.pipe([point(u,v)+X*.003*side for u,v in path],r,thread,5)
    line([(.479+.062*sin(a),.321*cos(a)) for a in seq(0,tau,25)],.004)
    for s in [-1,1]:line([(.443,0),(.475,.206*s),(.509,0)],.005)
    for a in [-.42,.11,.35]:
        g.pipe([point(1,a)+V((.012*sin(5*u),.041*a*u,-u*.147)) for u in seq(0,1,6)],lambda u:.009*(1.12-u),base,5)
    g.pipe([(-.041,-.056,-.011),(-.015,-.064,.049),(.05,-.051,.031),(.061,0,-.054),(.029,.037,-.068),(-.022,.032,-.048)],.026,base,6)
    g.finish("Votive"+str(k),(1.4+.275*k,0,1.5))

def gangway():
    # Walkable cap from the hanging span to the stone shelf. Origin is at
    # the bottom of the incline. The two deck heights are also the collider tops.
    g=Form()
    for start,h,run,rise,boards in ((0,0,3.88,1.23,10),(3.88,1.23,3.56,0,9)):
        pitch=math.atan2(rise,run)
        rot=Matrix.Rotation(pitch,3,'X')
        length=(run*run+rise*rise)**.5
        def local(x,y,z): return V((0,start,h))+rot@V((x,y,z))
        for x in (-1.084,0,1.084):
            g.block(local(x,length*.5,-.188),(.152,length,.197),sunken,.012,rot)
        for j in range(boards):
            y=(j+.5)*length/boards
            colour=shade(c("925931",.116),R(.76,1.09))
            g.block(local(R(-.014,.014),y,-.049),(R(2.498,2.58),length/boards-R(.016,.033),.097),colour,.013,rot)
            for s in (-1,1):
                g.spin(local(1.07*s,y,.0007),[(0,.035),(.008,.034),(.013,.017)],iron,7,axis=rot@Z)
                if j%3==0:
                    g.block(local(1.226*s,y,.009),(.088,length/boards+.028,.032),bronze,.006,rot)
        for s in (-1,1):
            g.block(local(1.24*s,length*.5,.031),(.093,length,.099),sunken,.014,rot)
    g.finish("Gangway",(-3,0,0))

def mooring():
    # Height 4.8 m, with four low wraps and one high, centred on the rail.
    # Unity fits the foot to the actual stone and shears each hawser along the span.
    g=Form()
    count=18
    def at(x,a,r):return V((cos(a)*r,sin(a)*r,x))
    grain=[R(.934,1.048) for k in range(count)]
    timber=c("825332",.12)
    grey=c("615d51",.21)
    levels=[(-2.16,.203),(-1.08,.203),(-.474,.196),(.007,.186),(.96,.181),(1.935,.177),(2.73,.17),(2.9,.166)]
    faces=[shade(timber,R(.71,1.12)) for i in range(count)]
    g.sweep([[at(z+.021*sin(j*4+a),a+.045*sin(z*2),b*grain[k]) for k,a in enumerate(seq(0,tau,count+1)[:-1])]
         for j,(z,b) in enumerate(levels)],lambda i,j:faces[i],soft=False)
    for i in range(count):
        a=i*tau/count
        x=R(-.89,1.824)
        g.pipe([at(x+.791*f,a+.051*sin(f*4+x*2)+.025,.19-(x+.791*f)*.007) for f in seq(0,1,8)],
            lambda f:.0052*sin(.2+f*2.84),shade(timber,.366),4)
    # Riveted bronze binding plates protect the split end grain.
    for z,r in [(-.832,.211),(.285,.198),(2.43,.194),(2.742,.194)]:
        g.spin((0,0,z),[(-.071,r-.024),(-.068,r),(-.061,r+.005),(-.038,r+.005),(-.035,r),(.043,r),(.047,r+.006),(.065,r+.006),(.07,r-.014)],bronze,20)
        for i in range(9):
            a=tau*i/9
            g.spin(at(z,a,r),[(-.01,.023),(.006,.024),(.016,.014)],worn,7,axis=at(0,a,1))
    g.spin((0,0,2.86),[(-.118,.211),(-.096,.229),(-.08,.229),(-.069,.17),(.023,.154),(.051,.107),(.133,.047)],oxide,12,soft=False)
    g.spin((0,0,2.949),[(-.013,.084),(.026,.103),(.043,.096),(.064,.034)],brass,12)
    for z,w,loops,r in [(0,.213,5,.029),(-1.096,.217,3,.018),(2.09,.194,5,.02)]:
        def coil(a):return at(z+r*1.87*(a/tau-loops*.5)+.011*cos(a+.3),a,w)
        g.pipe([coil(a) for a in seq(0,tau*loops,loops*18+1)],r,sisal,8)
        for k in range(2):
            g.pipe([coil(a)+at(r*.87*cos(12*a+k*pi),a,r*.87*sin(12*a+k*pi))
                for a in seq(0,tau*loops,loops*68+1)],r*.251,straw,4)
    for a in (.216,pi+.412):
        g.pipe([at(z,a+x,w) for z,x,w in [(.021,0,.074),(.184,.028,.226),(.072,.124,.237),(-.174,-.173,.24),(-.079,-.267,.261),(.127,.135,.259),(.062,.231,.263),(-.011,.068,.247),(-.22,.25,.271),(-.407,.186,.263)]],.021,straw,6)
    g.finish("Mooring",(-4.5,0,0))
    g=Form()
    for edge in [-.994,.106]:
        g.spin((0,0,edge),[(-.023,.33),(.001,.359),(.056,.343),(.079,.311)],grey,7,soft=False)
    g.spin((0,0,0),[(-.91,.314),(.11,.301),(.18,.223)],shade(grey,.84),7,soft=False)
    g.spin((0,0,.146),[(-.014,.275),(.022,.282),(.03,.245),(.121,.211)],bronze,12)
    g.finish("StoneShoe",(-4.5,1,0))
    g=Form()
    for k in range(3):
        a=k*tau/3
        g.pipe([(.016*cos(a+t*tau*4),t,.016*sin(a+t*tau*4)-.024*sin(t*pi)) for t in seq(0,1,43)],.021,straw if k==1 else sisal,6)
    g.finish("Splice",(-4.5,2,0))

def headland():
    # The authored TerrainData at z=-63 has an asymmetric, nearly vertical
    # lip. Use fractured slate faces rather than stretching the topsoil down it.
    random.seed(470596)
    rock,grass=Form(),Form()
    roots=c("483126",.12)
    def fissure(x,y,top,w,d,depth):
        count=random.randint(6,10)
        phase=R(-.6,.6)
        rim=[(a+phase+R(-.146,.146),R(.82,1.12)) for a in seq(0,tau,count+1)[:-1]]
        slope=R(-.186,.134)
        rings=[]
        for h,size in [(-depth,1.1),(-depth*.43,.93),(-depth*.19,1.12),(-.52,.979),(-.15,.93),(-.041,.81),(0,.62)]:
            level=[]
            for a,v in rim:
                u=w*cos(a)*v*size
                b=d*sin(a)*v*size
                X=x+u+w*h/depth*.221
                if top>-.16:X=(1 if x>0 else -1)*max(1.587,abs(X))
                level.append((X,y+b+.119*h,top+h+u*slope+b*.087+R(-.031,.034)))
            rings.append(level)
        rock.sweep(rings,c("676863"),soft=False)
    def tuft(p,s):
        ink=random.choice(["92894a","969352","6f773f","575d31","687145","a69560"])
        for i in range(random.randint(11,19)):
            a=R(0,tau)
            ray=V((cos(a),sin(a),0))
            side=V((-sin(a),cos(a),R(-.18,.18)))
            h=R(.114,.41)*s
            w=R(.008,.023)*s
            base=p+ray*R(.001,.123)*s-Z*.049
            curve=R(.36,1.01)
            def point(t):
                return base+Z*h*(t-.33*t*t*curve)+ray*(t*t*curve*h)+X*.043*t*t
            q=[(point(t),w*(1.014-t*t)) for t in (0,.57,1)]
            for k in (0,1):
                a0,w0=q[k]; a1,w1=q[k+1]
                grass.panel([a0-side*w0,a0+side*w0,a1+side*w1,a1-side*w1],
                   [shade(c(ink,.953),v) for v in ([.226,.226,.87,.87] if not k else [.87,.87,1.34,1.34])])
    for sign,profiles in [
        (-1,[(2.82,-.2,2.817,1.02,1.045),(4.256,.18,2.56,1.228,1.107),(5.436,.72,1.72,1.51,1.16),(7.66,.365,1.422,2.17,1.57)]),
        ( 1,[(2.649,-.37,.08,.893,.966),(3.627,.592,.94,.796,1.21),(4.65,.425,1.572,1.30,1.09),(5.8,.949,2.74,1.41,1.17),(7.39,.774,2.08,1.67,1.68)])]:
        for i,(x,y,z,w,d) in enumerate(profiles):
            x*=sign
            fissure(x,y,z,w,d,R(9,17))
            for j in range(3):
                fissure(x+R(-.57,.57),y-d*.8-j*.31,z-.69-j*1.98-R(.28,.714),w*R(.36,.91),d*.72,R(11,18))
            for j in range(6):
                tuft(V((x+R(-.36,.36)*w,y+R(-.43,.372)*d,z-.033)),R(.65,1.41))
            if i%2:continue
            for j in range(4):
                x0=x+R(-.47,.47)
                a=V((x0,y+d*.86,z-.38))
                b=V((x0+R(-.25,.25),y+.1,z+.226))
                e=V((x0+R(-.18,.18),y-d*.44,z+.163))
                f=V((x0+R(-.52,.35),y-d*1.15,z-.18))
                end=f+V((R(-.31,.31),-R(.05,.26),-R(.87,2.93)))
                path=bez([a,b,e,f],13)+bez([f,f+(f-e)*.57,end-Z*.09,end],13)[1:]
                grass.pipe(path,lambda t:.059*(1.024-t)**1.381,shade(roots,R(.83,1.29)),6)
                for k in (12,14,17):
                    tip=path[k]+V((R(-.21,.17),-.064,-R(.21,.63)))
                    grass.pipe(bez([path[k],path[k+1],tip+X*.081,tip],7),lambda t:.014*(1.061-t),roots,5)
        for x in (.67,1.66,2.145):
            fissure(x*sign,.226,-.316,R(.817,1.32),1.318,12)
    rock.finish("Escarpment",(-8,15,0))
    grass.finish("CliffGrass",(-8,15,0))

def make():
    faceplate();studs();lash()
    for k in range(3):blessing(k)
    gangway()
    mooring()
    headland()

if __name__=="__main__":book("Summit",make)
