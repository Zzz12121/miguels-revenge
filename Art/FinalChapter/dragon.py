"""Cloud carp. Bones follow the length of the river, each skin section shares
two weights with its neighbours. Blender +Y is the dragon's gaze direction."""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *
R=random.uniform
bone=c("d8d2c3",.27)
washed=c("41494a",.3)
slate=c("2a3235",.29)
coal=c("111618",.24)
pale=c("94978e",.27)
snow=c("faf3d9",.83)
cloud=c("a8b9b7",.43)
brow=c("687470",.35)

def tapered(g,points,radius,dye,n=9,m=7,aspect=1.0):
    path=bez(points,n)
    g.pipe(path,lambda u:radius*(.02+.98*(1-u)**.85)*(.78+.38*sin(u*pi)),dye,m,True,True,aspect)
    return path

def skull():
    g=Form()
    loft=[(-.66,.239,.225,-.025),(-.45,.38,.32,.04),(-.16,.465,.416,.059),
          (.078,.442,.384,.063),(.207,.392,.31,.071),(.353,.286,.205,.014),
          (.552,.24,.161,-.038),(.73,.28,.213,-.014),(.808,.245,.176,-.007),(.866,.083,.068,-.023)]
    rings=[]
    for y,w,h,z in loft:
        rings.append([V((w*cos(a)*(1+.106*cos(a*2)),y,z+h*sin(a))) for a in (tau*i/20 for i in range(20))])
    g.sweep(rings,lambda i,j:shade(slate,1.06+.34*cos(i*3)),flip=True)
    g.oval((0,.225,-.149),(.329,.492,.124),coal,13,7)
    for s in (-1,1):
        def p(x,y,z):return V((s*x,y,z))
        def hair(path,r,dye,aspect=.72):
            return tapered(g,[p(*pt) for pt in path],r,dye,12,7,aspect)
        # An oblique almond set under the brow. Surface and iris are separate
        # to keep the slit and the wet catch light readable against a white sky.
        socket=p(.389,.276,.162)
        slant=Matrix.Rotation(-s*.697,3,'Z')@Matrix.Rotation(-s*.301,3,'Y')
        def eye(x,y,z):return socket+slant@p(x,y,z)
        g.oval(eye(0,-.016,.004),(.161,.087,.079),coal,16,7,slant)
        g.oval(eye(0,.026,0),(.124,.056,.046),c("527472",.34),14,7,slant)
        g.oval(eye(-.017,.04,.001),(.079,.053,.042),c("aee8d5",.79),14,7,slant)
        g.oval(eye(-.022,.089,.003),(.012,.008,.044),c("080c10",.21),11,6,slant)
        g.oval(eye(-.01,.096,.018),(.012,.006,.01),snow,8,4,slant)
        for z,col,r in ((.044,coal,.039),(-.044,slate,.031)):
            tapered(g,[eye(-.151,.009,z*.31),eye(-.05,.111,z*1.26),
                eye(.103,.068,z),eye(.215,-.022,.018+z*.56)],r,col,13,6,.83)
        hair([(.18,.446,.15),(.314,.481,.205),(.54,.339,.228),(.67,-.166,.388)],.098,washed)
        hair([(.23,.432,.178),(.363,.457,.293),(.557,.282,.34),(.721,-.251,.433)],.066,pale,.48)
        hair([(.244,.398,.197),(.336,.344,.416),(.536,.31,.358),(.714,.104,.449)],.052,bone)
        hair([(.331,.362,.067),(.554,.271,.013),(.628,-.046,.116),(.626,-.367,.226)],.067,brow)
        for j in range(4):
            k=j*.033
            hair([(.167+k,.452,.183+k*.27),(.32+k,.418,.315+k),
                  (.461+k,.227,.346+.85*k),(.609+k,-.11-k*1.1,.358+1.27*k)],
                 .018 if j==1 else .012,slate if j%2==0 else pale,.52)
        # Hollowed nostrils and curling lip
        g.oval(p(.188,.761,.044),(.104,.123,.117),washed,13,7)
        g.oval(p(.199,.854,.084),(.056,.023,.045),coal,9,6)
        hair([(.032,.871,.021),(.072,.681,.243),(.046,.46,.067),(.171,.312,.268)],.042,brow,.52)
        hair([(.112,.818,.149),(.119,.903,.225),(.267,.883,.146),(.313,.712,.063)],.024,pale)
        for k in range(3):
            off=k*.027
            hair([(.203,.696,.076-off),(.271,.617,.025-off),(.242,.529,.047-off),
                  (.329,.414,.089-off)],.014,coal if k!=1 else pale,.61)
        hair([(.031,.828,-.135),(.389,.816,-.109),(.228,.369,-.157),(.439,.126,-.123)],.053,pale)
        for k in range(5):
            y=.681-k*.103;x=.18+.029*k
            length=.191 if k in (0,4) else .083
            hair([(x,y,-.103),(x+.015,y+.06,-.184),(x+.011,y,-.14-length*.86),(x,y-.05,-.14-length)],.043 if k==0 else .028,bone)
        # Cascading cheek plates under the ear, with a thin pale lower border.
        for j in range(4):
            h=.157-j*.096
            y=-j*.041
            a=p(.397,.193+y,h)
            b=p(.508,.159+y,h+.043)
            e=p(.607,-.242+y,h-.048)
            f=p(.537,-.432+y,h+.069)
            d=p(.527,.086+y,h-.073)
            g.panel([a,b,f,e,d],[coal,washed,brow,slate,washed])
            tapered(g,[a,d+p(.062,0,-.022),e+p(.024,0,-.023),f],.019,pale,11,6)
        # Two antlers sweep back, with forked bone tips.
        horn=hair([(.264,-.103,.325),(.534,-.18,.68),(.345,-.81,.712),(.679,-1.32,.99)],.102,bone,.96)
        for scale,dye in ((.99,brow),(.745,pale)):
            g.pipe([q+p(scale*.054,.024,.027-k*.002) for k,q in enumerate(horn[:9])],
                lambda t:.012*(1-.87*t),dye,5)
        for k in (3,6,8):
            b=horn[k]
            tapered(g,[b,b+p(.055,.02,.143),b+p(.076,-.14,.291),b+p(.091,-.32,.371)],
                    .059*(1.21-.072*k),bone,9,6)
        for k in range(7):
            b=horn[k]
            axis=unit(horn[k+1]-b)
            r=(1-k/11)*.103
            g.spin(b,[(-.011,r*.79),(.001,r),(.017,r*.84)],cloud if k==2 else pale,9,axis)
        hair([(.309,-.29,.17),(.674,-.281,.21),(.851,-.63,.48),(.937,-.821,.372)],.17,washed,.59)
        hair([(.433,-.32,.214),(.672,-.428,.167),(.642,-.496,.33),(.804,-.65,.315)],.063,bone,.46)
        for k in range(18):
            a=(k-9)/9
            z=.05+.346*a
            path=[(.333,.147,z),(.634,-.079,z-R(.13,.28)),(R(.48,.93),-R(.57,.97),z+R(-.24,.29)),(R(.38,.97),-R(1.1,1.73),z+.345*a)]
            hair(path,R(.047,.128),random.choice((coal,washed,slate,brow)),.47)
        # Raised scale marks flow into the nose bridge.
        for i in range(5):
            dy=i*.073
            hair([(.025,.094+dy,.435-.047*i),(.145,.009+dy,.459-.046*i),
                  (.185,-.123+dy,.492-.045*i),(.244,-.149+dy,.356-.041*i)],.031,pale,.43)
    for h in range(9):
        t=(h-4)/4
        tapered(g,[(t*.165,.17,.32),(.14*t,.08,.48),(.36*t,-.41,.795),(.195*t,-1.25,.53+R(-.12,.11))],
                R(.045,.103),random.choice((coal,washed,brow)),11,7,.53)
    g.finish("Crown")
    g=Form()
    g.oval((0,.361,-.311),(.295,.456,.091),slate,17,7)
    g.oval((0,.388,-.269),(.246,.383,.057),coal,17,7)
    for s in (-1,1):
        tapered(g,[(0,.795,-.301),(.276*s,.689,-.241),(.351*s,.232,-.288),(.39*s,.134,-.203)],.047,pale)
        for i in range(4):
            y=.65-.125*i;x=s*(.171+i*.024)
            tapered(g,[(x,y,-.295),(x,y+.047,-.221),(x,y,-.19),(x,y-.051,-.142)],.029,bone,7,6)
    for j in range(15):
        h=R(-1,1)
        tapered(g,[(h*.168,.657,-.343),(h*.29,.435,-.514),(h*.38,.077,-.79),(h*.421,-R(.397,.87),-.42-R(.07,.373))],
                R(.038,.078),random.choice((pale,slate,washed)),10,6,.55)
    g.finish("Jaw")
    for s in (-1,1):
        guide("BeardL" if s<0 else "BeardR",[(.222*s,.736,-.064,1.37),(.487*s,.726,-.21,1.24),
              (.783*s,.603,-.284,1.11),(1.31*s,.304,-.152,.86),(1.423*s,-.187,.032,.64),
              (1.104*s,-.871,.088,.41),(1.599*s,-1.366,.149,.06)],bone,.027)

def spine():
    g=Form()
    def radius(u):return (.309+.034*sin(4*u)**2+.04*exp(-95*(u-.113)**2))*(1.014-u**1.573)
    def at(t,a,r=1):
        d=radius(t)*r
        return V((d*sin(a),-.23-t*10,d*cos(a)))
    rows=[[at(u,j*tau/16) for j in range(16)] for u in seq(0,1,69)]
    g.sweep(rows,lambda i,j:mix(coal,pale,.72*max(0,-cos((i+.5)*tau/16))**4),flip=True)
    for j in range(33):
        u=j/34
        # Shingles overlap from the neck towards the tail. Dark crescent, thin silver rim.
        for k in range(11):
            base=(k-5+.5*(j%2))*tau/13
            a=at(u,base,.937)
            b=at(u+.013,base-.27,1.056)
            c1=at(u+.039,base-.226,1.127)
            d=at(u+.047,base,1.184)
            e=at(u+.039,base+.226,1.127)
            f=at(u+.013,base+.27,1.056)
            col=random.choice((slate,slate,coal,washed))
            # A raised centre catches the travelling highlight, dark bevels on two sides.
            h=at(u+.025,base,1.169)
            g.panel([a,b,c1,h],[coal,col,col,washed])
            g.panel([h,c1,d,e],[washed,col,brow,col])
            g.panel([a,h,e,f],[coal,washed,col,col])
            g.panel([c1,d,e,at(u+.034,base+.209,1.18),at(u+.043,base,1.218),at(u+.034,base-.209,1.18)],shade(pale,R(.52,.99)))
        for side in (-1,1):
            root=at(u,.31*side)
            d=radius(u)*R(.81,1.246)
            tapered(g,[root,root+V((.1*side,-.068,.25))*d,root+V((.27*side,-.67,1.17))*d,
                       root+V((.38*side,-2.26,.68))*d],.176*d,random.choice((slate,brow,pale)),7,4,.63)
    for j in range(17):
        t=j/16
        a=t*tau
        b=at(.856,a)
        tapered(g,[b,b+.6*V((.217*cos(a),-.79,.281*sin(a))),b+V((.044*cos(a),-1.52,.48*sin(a))),
                   b+V((.502*cos(a),-R(1.96,2.44),.589*sin(a)))],.066,washed if j%2==0 else slate,9,5,.57)
    g.finish("Spine")
    g=Form()
    g.pipe([(0,0,0),(.28,-.17,-.12),(.5,-.371,-.316),(.73,-.137,-.419),(.862,.079,-.527)],
           [.147,.122,.119,.078,.097],washed,9)
    g.oval((.902,.078,-.529),(.155,.168,.067),slate,11,5)
    for i in range(4):
        y=.162*(i-1.5)
        v=V((1.164,.153+y,-.527))
        g.pipe([(.905,.071,-.52),(1.016,.119+y*.57,-.49),v],[.066,.052,.029],brow,6)
        tapered(g,[v,v+X*.064,v+X*.14-Z*.044,v+X*.123-Z*.136],.033,bone,6,5)
    g.finish('Claw',(.3,-1.77,0))

def make():
    skull()
    spine()
if __name__=='__main__':book('Dragon',make)
