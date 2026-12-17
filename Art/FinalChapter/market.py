"""Architecture and daily goods of the old river market. All dimensions in metres.
The local front looks down -Y. A 7.2 m module is stretched to the receiving house in Unity.
"""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).parent))
from inktool import *

umber=c('45372c',.12)
pine=c('675747',.12)
ash=c('90806a',.12)
chalk=c('ede7d7',.04)
parchment=c('dfceb0',.19)
jet=c('191a1c',.13)
coal=c('323337',.31)
slate=c('49494d',.34)
stone=c('858377',.29)
cloud=c("d7c59b",.19)
milk=c('f6f1df',.28)
wash=c('5c6770',.15)
rattan=c('b59e74',.14)
soil=c('39342d',.08)

def timber(g,x,y,z,w,d,h,dye=umber,b=.009):
    g.block((x,y,z),(w,d,h),dye,b)
def spindle(g,p,h,dye):
    g.spin(p,[(0,.052),(.065,.055),(.075,.039),(h*.65,.026),(h*.85,.04),(h*.87,.054),(h,.054)],dye,8)
def lattice(g,x,y,z,w,h,variant):
    for s in (-1,1):
        timber(g,x+s*w*.5,y,z,.085,.116,h+.14,umber)
        timber(g,x,y,z+s*h*.5,w+.11,.146,.095,pine)
    g.block((x,y+.052,z),(w,.031,h),c('a0947d',.19),.007)
    panels=[3,4,3][variant]
    for l in range(panels):
        centre=x+(l-(panels-1)*.5)*(w/panels)
        a=w/(2*panels)
        for s in (-1,1):
            timber(g,centre+s*(a-.012),y-.05,z,.032,.058,h-.04,umber,.0)
            timber(g,centre,y-.045,z+s*(h*.42),2*a,.06,.053,pine,.0)
        if variant==0:
            for j in (-1,0,1):
                timber(g,centre+j*a*.46,y-.028,z,.023,.047,h*.83,umber,.0)
                timber(g,centre,y-.048,z+j*h*.275,a*1.87,.052,.033,pine,.0)
        elif variant==1:
            for j in (-1,0,1):
                height=z+j*h*.265
                for s in (-1,1):
                    for e in (-1,1):
                        g.beam((centre,y-.04,height+h*.124*e),(centre+a*.9*s,y-.04,height),.029,.033,umber)
        else:
            timber(g,centre,y-.05,z,.028,.05,h*.86,umber,.0)
            for k in (-1,1):
                for j in (.13,.25,.29):
                    timber(g,centre,y-.042,z+k*j*h,a*1.88,.06,.033,umber,.0)
    timber(g,x,y-.048,z-h*.5-.062,w+.35,.33,.105,umber,.016)
def bracket(g,x,y,z,v):
    for j,(dx,dy,w) in enumerate([(.23,.16,.23),(.52,.3,.124),(.78,.41,.122)]):
        timber(g,x,y-.12*j,z+j*.132,dx,dy,w,umber if j!=1 else pine,.017)
    for s in (-1,1):
        path=bez([(x,y,z-.46),(x,y-.16,z-.08),(x+s*.44,y-.32,z-.25),(x+s*.51,y-.28,z+.24)],9)
        g.pipe(path,lambda u:.056+.04*u,umber,7)
        g.oval(path[-2],(.071,.11,.091),pine,7,4)
def tile_band(g,z,y,w,raiseBy):
    # Glazed half round eave ends with projecting noses and uneven broken highlights.
    for a in range(3):
        curve=[]
        for x in seq(-w*.52,w*.52,19):
            rise=raiseBy*(abs(2*x/w)**4)
            curve.append((x,y+a*.043,z+a*.059+rise))
        g.pipe(curve,.057-a*.005,[umber,coal,ash][a],7)
    for j in range(35):
        u=(j+.5)/35-.5
        x=u*w
        h=z+raiseBy*(abs(2*u)**4)
        a=random.uniform(.055,.075)
        g.spin((x,y,h+.147),[(-.035,.048),(0,a),(.023,a*.77),(.21,.062)],slate,9,Y)
        if j%3==0:g.oval((x,y-.037,h+.147),(.023,.013,.025),ash,6,4)

def frame(kind):
    g=Form()
    y=0
    height=6.48 if kind!=3 else 3.64
    # Carved posts, continuous running mouldings and brackets.
    for x in (-2.448,0,2.448):
        g.spin((x,-1.25,.1),[(0,.155),(.16,.17),(.18,.132),(.28,.13),(.31,.117),(.34,.111)],stone,12)
        for h in (.49,2.35,2.44,2.79):g.spin((x,-1.25,h),[(0,.106),(.032,.12),(.06,.104)],ash,10)
        bracket(g,x,-1.21,2.62,kind)
    for h,y,d in [(2.79,-1.27,.14),(2.96,-1.56,.11),(3.22,-.21,.12)]:
        timber(g,0,y,h,7.33,d,.16,umber,.022)
    # Stone facing and doorway reveal.
    for s in (-1,1):
        x=s*3.52
        timber(g,x,0,height*.5,.17,.24,height,pine)
        for h in (.25,.43,.63):timber(g,x,-.025,h,.313,.34,.155,stone,.021)
        for m in range(3):
            timber(g,s*(3.25-.26*m),-.118,2.89,.195,.09,.35,ash)
    # Separate permeable lower panels from the solid lintel and real uprights.
    # Split the two wings so brushing one opening cannot disturb the opposite frame.
    left,right=Form(),Form()
    for x in (-3.42,3.42):
        timber(g,x,-.045,1.66,.117,.196,2.98,umber,.015)
    timber(left,-.81,-.045,1.659,.117,.196,2.98,umber,.015)
    timber(right,1.08,-.045,1.659,.117,.196,2.98,umber,.015)
    lattice(left,-2.294,-.085,1.663,1.45,1.47,kind%3)
    for i in range(6):
        timber(left,-2.907+i*.245,-.038,.573,.232,.131,.819,shade(pine,.66+(i*23%7)*.097),.006)
    timber(left,-2.294,-.044,.935,1.652,.237,.118,umber,.014)
    timber(left,-2.294,-.044,.21,1.653,.19,.105,umber,.012)
    # Repeat the wooden muntins on the room side. Panels are visible from both directions.
    for x in seq(-2.971,-1.612,5):
        timber(left,x,.014,1.663,.042,.051,1.424,umber,.005)
    for z in (.978,1.659,2.349):
        timber(left,-2.294,.016,z,1.391,.063,.042,umber,.004)
    for i in range(7):
        timber(right,1.31+i*.305,-.062,.62,.294,.134,.92,shade(pine,.67+random.random()*.71))
    for x in seq(1.27,3.19,6):
        timber(right,x,-.035,2.61,.036,.065,.41,ash,0)
    for h in (1.1,2.39):
        timber(right,2.25,-.14,h,2.45,.315,.097,umber,.02)
    left.finish('WindowWing'+str(kind),(kind*9,0,0))
    right.finish('CounterWing'+str(kind),(kind*9,0,0))
    tile_band(g,2.993,-1.88,7.64,.35)
    if kind!=3:
        for x in seq(-3.46,3.46,4):
            timber(g,x,-.12,4.927,.137,.18,3.13,umber)
            bracket(g,x,-.123,6.12,kind)
        for h in (3.62,3.79,6.08,6.28):timber(g,0,-.14,h,7.17,.168,.104,pine if h<4 else umber,.02)
        for i,x in enumerate((-2.16,0,2.16)):
            lattice(g,x,-.226,4.95,1.56,1.76,(i+kind)%3)
        if kind in (0,1):
            # Painted balcony, traditional fretwork.
            for z in (3.52,3.64,4.12,4.31):
                timber(g,0,-1.39,z,7.245,.109,.073 if z!=4.31 else .124,umber,.015)
            for i,x in enumerate(seq(-3.52,3.52,19)):
                spindle(g,(x,-1.39,3.6),.56,ash if i%3==0 else pine)
                if i%3==0:
                    timber(g,x,-1.39,3.96,.11,.125,.923,umber)
                    g.spin((x,-1.39,4.433),[(0,.105),(.08,.074),(.124,.009)],stone,8)
                if i<18:
                    for s in (0,1):
                        g.beam((x,-1.392,3.69+s*.39),(x+.38,-1.392,4.08-s*.39),.026,.031,pine)
        else:
            for i in (-1,1):
                g.beam((i*3.44,-.14,4.18),(i*2.94,-.32,3.65),.089,.098,umber,.012)
    tile_band(g,height-.02,-.716,8.24,.39)
    # Sidewall pilasters, eave corbels, bargeboards and swept gable ends.
    for s in (-1,1):
        x=s*3.66
        for z in (.65,height-.43):
            timber(g,x,3.4,z,.146,6.82,.137,umber)
        for side in (-1,1):
            curve=bez([(x,-.62 if side<0 else 7.42,height+.25),(x,1.56 if side<0 else 5.24,height+.09),(x,2.67 if side<0 else 4.13,height+1.17),(x,3.4,height+1.54)],14)
            g.pipe(curve,.111,slate,9)
        for y in (0,1.67,3.4,5.11,6.78):
            timber(g,x,y,height-.26,.16,.119,.71,umber)
        g.beam((x,3.4,height-.29),(x,3.4,height+1.44),.152,.153,pine,.012)
    g.finish('Facade'+str(kind),(kind*9,0,0))

def shadecloth(style):
    g=Form()
    width=(4.08,3.43,3.24,2.78)[style]
    extension=(1.86,1.24,1.56,1.24)[style]
    cols=35
    fabric=[chalk,parchment,cloud,c('908276',.19)][style]
    def at(u,v):
        x=(u-.5)*width
        sag=sin(u*pi)*(.15+.064*style)
        folds=.05*sin(24*u+.76*sin(5*v+u))+.024*cos(67*u-.72*v)
        return V((x,-v*extension,.13-v*.44-.275*sin(pi*v)-sag*(.4+.6*v)+folds*(.7+.3*v)))
    grid=[[at(u,v) for u in seq(0,1,cols)] for v in seq(0,1,13)]
    def band(i,j):
        if i in (0,cols-2) or j in (0,11):return shade(fabric,.61)
        if style==1 and i%7 in (1,2):return wash
        if style==2 and i%10==4:return rattan
        return shade(fabric,.69+.31*cos(.71*i)**2)
    g.loft(grid,band,True,True)
    for j in (0,1):
        curve=[at(u,j)-Z*.018 for u in seq(0,1,cols)]
        g.pipe(curve,.028,wood,7)
    for s in (-1,1):
        g.beam((s*width*.5,.08,-.43),(s*width*.51,-extension-.07,-.27),.058,.067,pine,.012)
        g.pipe([at((s+1)*.5,v)-Z*.038 for v in seq(0,1,14)],.018,rattan,6)
    for j in range(9):
        lip=[]
        for v in seq(0,1,4):
            row=[]
            for s in seq(.005,.995,7):
                p=at((j+s)/9,1)
                drop=.23 if style<2 else .47
                row.append(p+V((.012*sin(7*j)*v,-.011-v*.069+.024*sin(s*6+v),( -.038-v*(drop+.062*sin(pi*s)+.029*cos(j))))))
            lip.append(row)
        g.loft(lip,lambda i,k:shade(fabric,.58 if k==2 else .97),True,False)
    g.finish('Awning'+str(style),(style*5,10,3))

def lettermesh(g,word,at,width,height,sign=-1,horizontal=False):
    # Stamped inscription. The system typeface stays on this PC, only final decorative marks travel.
    key='DFKai'
    font=bpy.data.fonts.get(key)
    if not font:
        font=bpy.data.fonts.load("C:/Windows/Fonts/kaiu.ttf");font.name=key
    for k,char in enumerate(word):
        curve=bpy.data.curves.new("seal","FONT");curve.body=char;curve.font=font
        curve.resolution_u=3;curve.fill_mode='BOTH'
        obj=bpy.data.objects.new("ink",curve)
        bpy.context.collection.objects.link(obj)
        graph=bpy.context.evaluated_depsgraph_get()
        evaluated=obj.evaluated_get(graph);me=evaluated.to_mesh();me.calc_loop_triangles()
        pts=[v.co.copy() for v in me.vertices]
        if not pts:raise RuntimeError("Missing "+char)
        mx=(min(v.x for v in pts)+max(v.x for v in pts))/2
        my=(min(v.y for v in pts)+max(v.y for v in pts))/2
        size=max(max(abs(v.x-mx) for v in pts),max(abs(v.y-my) for v in pts)) * 2
        s=min(width/(len(word) if horizontal else 1),height/(1 if horizontal else len(word)))/size*.84
        gap=(k+.5)/len(word)-.5
        dx=width*gap if horizontal else 0
        dz=0 if horizontal else -height*gap
        keys=[g.pt((at[0]-(dx+s*(v.x-mx))*sign,at[1],at[2]+dz+s*(v.y-my))) for v in pts]
        for tri in me.loop_triangles:g.face([keys[i] for i in tri.vertices],jet)
        evaluated.to_mesh_clear()
        bpy.data.objects.remove(obj,do_unlink=True);bpy.data.curves.remove(curve)
    if font and not font.users:bpy.data.fonts.remove(font)

def banner(kind,label):
    g=Form()
    w=.52 if len(label)>1 else .57
    h=1.41 if len(label)>1 else 1.14
    for dz in (-.5*h,.5*h):
        g.spin((0,0,dz),[(-w*.74,.039),(-w*.66,.038),(-w*.58,.025),(w*.58,.025),(w*.66,.038),(w*.74,.039)],umber,9,X)
    timber(g,0,0,0,w,.018,h,parchment if kind%2 else chalk,.006)
    for sign in (-1,1):
        for x in (-w*.44,w*.44):
            timber(g,x,sign*.011,0,.013,.006,h,ash,0)
            p=[(x,0,h*.5),(x*.45,0,h*.5+.15),(0,0,h*.5+.21)]
            g.pipe(p,.012,wood,5)
            g.pipe([(x,0,-h*.5),(x,.008,-h*.5-.098),(x+.013,.008,-h*.5-.193)],lambda u:.009+.014*u,ash,6)
        lettermesh(g,label,(0,.016*sign,0),w*.85,h*.83,sign)
    g.finish("Sign"+str(kind),(kind*.92,-6,2.7))

def plaque():
    g=Form()
    timber(g,0,0,0,3.39,.141,.873,jet,.032)
    timber(g,0,-.081,0,3.19,.045,.753,parchment,.017)
    for x in (-1.7,1.7):
        timber(g,x,-.025,0,.131,.27,1.09,pine,.02)
        for z in (-.294,.294):g.oval((x,-.174,z),(.053,.037,.053),ash,9,4)
    for z in (-.431,.431):timber(g,0,-.082,z,3.612,.155,.06,ash,.014)
    for s in (-1,1):
        lettermesh(g,"墨中故城",(0,s*.111,0),2.74,.717,s,True)
    g.finish("PaifangTitle",(12,-6,3))

def lantern():
    g=Form()
    g.spin((0,0,0),[(-.43,.134),(-.38,.164),(-.317,.219),(-.15,.267),(.11,.271),(.28,.238),(.37,.19),(.412,.149)],chalk,24)
    for j in range(13):
        z=-.375+j*.064
        r=.267-.076*(abs(z)/.376)**2
        g.spin((0,0,z),[(-.004,r),(.004,r+.009)],ash,16)
    for a in range(9):
        path=[]
        for i in range(11):
            z=-.41+i*.082;r=.272-.11*(abs(z)/.41)**2.65
            path.append((cos(tau*a/9)*r,sin(tau*a/9)*r,z))
        g.pipe(path,.006,rattan,4)
    for z in (-.422,.422):
        g.spin((0,0,z),[(-.034,.185),(-.022,.193),(.027,.192),(.044,.163)],umber,18)
    g.pipe([(0,0,.411),(0,0,.73)],.021,pine,6)
    for i in range(10):
        g.pipe([(.026*cos(i),.027*sin(i),-.448),(.04*cos(i),.04*sin(i),-.529),(.082*cos(i)+.017,.081*sin(i),-.77+.04*sin(i))],lambda u:.015-u*.012,ash,4)
    g.finish('SilkLantern',(13,-6,3))

def blinds():
    g=Form()
    for j in range(37):
        h=.5-j*.025
        g.beam((-.697,0,h),(.697,0,h),.021,.014,shade(rattan,.78+.23*random.random()))
    for x in (-.61,-.49,-.106,.104,.49,.61):
        g.pipe([(x,-.01,.546),(x,-.012,-.42)],.011,umber,4)
    for h in (.5,-.43):
        g.pipe([(-.75,0,h),(.75,0,h)],.028,pine,8)
    g.spin((0,-.014,-.43),[(-.69,.052),(-.65,.091),(.65,.091),(.69,.054)],rattan,12,X)
    g.finish("Blind",(15,-6,2))
def make():
    for k in range(4):
        frame(k);shadecloth(k)
    for k,label in enumerate(["布莊","茶","酒肆","藥鋪","點心","鮮魚","瓷坊","春居","墨香","渡口","聽泉","對弈"]):
        banner(k,label)
    plaque();lantern();blinds()
if __name__=='__main__':book('Riverfront',make)
