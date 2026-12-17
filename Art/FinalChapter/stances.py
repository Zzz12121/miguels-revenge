"""Four reusable gesture clips for the player's humanoid, spirit petals and a falling curtain.
Scrub 1-61 in Blender. Each gesture has a separate set of retargetable handles.
Coordinates are right, forward, elevation in metres. Pose angles are pitch, bank, heading.
The root offset is not baked into the skeleton. Only the controller consumes Advance.
"""
import sys,os
sys.path.insert(0,os.path.dirname(__file__))
from inktool import *

# t, root travel, centre (offset), pelvis turn, thorax (world pitch, bank, yaw),
# grip relative to the animated thorax, sword elevation + heading, free palm, foot travel & lift.
# Negative x = left. The arcs in relics.py are laid out for a left-to-right first cut.
guard=(0,0,(0,0,0),0,(2,0,0),(.38,.26,-.26),-38,43,(-.39,.13,-.31),(0,0,0,0))
def settle(d):return (60,d,*guard[2:])
dash=[
guard,
(6,0,(-.06,-.07,-.14),-18,(19,10,-38),(-.12,.38,-.18),-21,-97,(-.44,.38,.04),(.15,.04,-.16,0)),
(11,.09,(-.095,.105,-.23),-39,(24,14,-66),(-.31,.40,-.227),-16,-104,(-.30,.37,.09),(.32,0,-.28,.09)),
(19,1.63,(-.07,.17,-.181),-34,(29,12,-58),(-.25,.47,-.21),-18,-97,(-.28,.32,.15),(.25,.12,-.39,.208)),
(24,3.02,(-.04,.23,-.15),-11,(21,5,-22),(.051,.59,-.138),-9,-52,(-.423,.05,.044),(.27,.14,-.12,.173)),
(28,3.87,(.054,.22,-.09),13,(13,-7,17),(.31,.56,.017),2,5,(-.47,-.18,-.012),(.123,.12,.22,.081)),
(33,4.44,(.089,.14,-.14),26,(9,-12,51),(.533,.24,.15),18,78,(-.38,-.36,-.088),(-.321,.015,.395,0)),
(38,4.58,(.075,.14,-.18),23,(11,-6,60),(.512,.043,.19),21,111,(-.354,-.35,-.11),(-.38,0,.366,0)),
(47,4.58,(.062,.061,-.11),14,(8,-5,36),(.437,.13,.02),7,83,(-.405,-.24,-.165),(-.18,.085,.201,0)),
settle(4.58)]
ferry=[
(0,0,(.083,.142,-.181),25,(11,-8,56),(.527,.111,.181),19,102,(-.341,-.32,-.094),(-.34,0,.38,0)),
(9,0,(.069,-.03,-.144),21,(5,-14,65),(.49,.061,.242),26,123,(-.325,-.28,-.12),(-.4,.043,.36,0)),
(17,.23,(.032,.056,-.158),13,(15,-6,28),(.49,.32,.09),15,80,(-.48,.01,.15),(-.09,.085,.21,0)),
(22,.62,(-.024,.126,-.188),-6,(19,0,-9),(.181,.588,-.019),2,18,(-.51,.12,.228),(.23,.054,-.15,.085)),
(26,.92,(-.082,.173,-.224),-21,(26,11,-32),(-.185,.566,-.128),-8,-36,(-.42,.085,.268),(.38,0,-.292,.058)),
(32,1.08,(-.096,.113,-.25),-32,(24,16,-67),(-.412,.366,-.226),-18,-112,(-.33,-.161,.261),(.393,0,-.36,0)),
(41,1.08,(-.068,.061,-.127),-21,(14,10,-45),(-.24,.44,-.186),-18,-78,(-.351,.004,.162),(.32,0,-.28,.009)),
(53,1.08,(-.02,.016,-.04),-6,(6,6,-17),(.148,.42,-.15),-22,-7,(-.37,.22,-.084),(.142,.046,-.08,0)),
settle(1.08)]
lotus=[
guard,
(5,0,(-.012,-.072,-.142),-13,(11,0,-22),(.21,.412,-.269),-35,49,(-.24,.35,-.204),(.11,.09,-.09,0)),
(12,.053,(-.08,.028,-.169),-26,(14,8,-41),(-.193,.485,-.09),-9,-69,(-.361,.03,.161),(.28,0,-.183,0)),
(16,.129,(-.074,.104,-.121),-15,(9,4,-21),(-.037,.547,.047),-4,-31,(-.393,.121,.214),(.28,0,-.18,.04)),
(21,.235,(.014,.11,-.068),11,(4,-3,19),(.336,.512,.141),8,14,(-.426,.272,.136),(.155,.06,.098,.052)),
(27,.376,(.07,.066,-.042),30,(-7,-14,55),(.491,.142,.25),13,85,(-.402,.336,-.04),(-.24,0,.29,0)),
(32,.412,(.041,.026,-.031),36,(-9,-14,76),(.494,-.135,.202),18,145,(-.184,.452,-.089),(-.277,0,.29,0)),
(36,.416,(.065,.037,-.066),26,(-3,-6,44),(.53,.062,.13),13,87,(-.131,.395,-.124),(-.266,0,.28,0)),
(42,.553,(.031,.165,-.151),-12,(13,4,-28),(.145,.574,.056),2,0,(-.293,.387,-.142),(.211,.049,-.155,.09)),
(47,.596,(-.014,.094,-.174),-21,(16,12,-45),(-.158,.454,.021),-5,-47,(-.334,.251,-.217),(.35,0,-.234,0)),
(52,.596,(-.041,.052,-.112),-12,(9,6,-21),(.041,.436,-.102),-12,-14,(-.379,.213,-.223),(.241,0,-.21,.058)),
settle(.596)]
cascade=[
guard,
(6,0,(.061,-.054,-.16),16,(12,-4,25),(.34,.361,-.354),-46,37,(.095,.338,-.31),(.191,.078,-.16,0)),
(14,0,(.039,-.061,-.131),23,(7,-8,39),(.341,.437,-.152),16,23,(.159,.357,-.139),(.32,0,-.265,0)),
(19,0,(.063,-.071,-.057),19,(-9,-8,23),(.206,.472,.254),67,11,(.103,.38,.191),(.29,0,-.26,0)),
(25,0,(.049,-.096,-.018),14,(-16,-7,11),(.108,.215,.501),118,4,(.026,.188,.384),(.283,.024,-.241,0)),
(31,0,(.047,-.078,-.026),12,(-19,-5,8),(.091,.068,.578),144,1,(.038,.16,.45),(.243,.084,-.273,0)),
(34,.112,(.036,.031,-.054),2,(-9,-3,4),(.065,.168,.587),136,1,(.018,.178,.409),(.283,.115,-.321,0)),
(37,.476,(.009,.157,-.118),-12,(8,1,0),(.046,.472,.39),78,0,(-.006,.432,.256),(.45,.022,-.305,.093)),
(39,.817,(-.038,.187,-.195),-21,(21,3,-11),(.013,.619,.064),19,-2,(-.043,.502,.016),(.438,0,-.366,.102)),
(41,1.003,(-.042,.22,-.256),-27,(33,6,-20),(-.035,.499,-.239),-24,-4,(-.116,.451,-.109),(.45,0,-.423,.025)),
(45,1.056,(-.073,.205,-.323),-28,(42,6,-21),(-.043,.421,-.287),-32,-5,(-.123,.317,-.181),(.45,0,-.477,0)),
(49,1.056,(-.054,.14,-.288),-28,(33,8,-21),(-.038,.489,-.249),-26,-4,(-.09,.353,-.166),(.45,0,-.438,0)),
(55,1.056,(-.046,.061,-.114),-18,(19,9,-14),(.082,.44,-.177),-11,10,(-.073,.419,-.164),(.311,0,-.202,.043)),
settle(1.056)]

def animate(action,keys,display):
    group=bpy.data.objects.new(action+" Guides",None)
    bpy.context.collection.objects.link(group)
    group.location=display
    nodes=[]
    for label in ['Advance','Pelvis','Torso','Grip','Palm','Left','Right']:
        node=bpy.data.objects.new(action+label,None)
        bpy.context.collection.objects.link(node)
        node.empty_display_type='ARROWS' if label!='Grip' else 'SINGLE_ARROW'
        node.empty_display_size=.14
        node.parent=group
        nodes.append(node)
    for f,d,offset,yaw,r,hand,elev,heading,left,step in keys:
        # Y is forward. Empty handles share the same neutral reference frame.
        t=f/30
        def push(i,p,rot=(0,0,0)):pose(nodes[i],t,p,rot,action=action)
        push(0,(0,d,0))
        push(1,offset,(0,0,-yaw))
        push(2,(0,0,0),(-r[0],r[1],-r[2]))
        push(3,hand,(elev,0,-heading))
        push(4,left)
        push(5,(0,step[0],step[1]))
        push(6,(0,step[2],step[3]))
    # Non-exported local blade, tangent to +Y, for viewing in the source file.
    v=bpy.data.curves.new(action+" • edge","CURVE");v.dimensions="3D";v.bevel_depth=.014;v.bevel_resolution=2
    line=v.splines.new("POLY");line.points.add(1)
    line.points[0].co=(0,-.125,0,1);line.points[1].co=(0,1.36,0,1)
    obj=bpy.data.objects.new(action+" • motion guide",v)
    bpy.context.collection.objects.link(obj);obj.parent=nodes[3]
    for i in range(1,7):nodes[i].parent=nodes[0]
    # Restore local matrices in export without the parent displacement.

def build():
    for i,(name,keys) in enumerate([("Dash",dash),("Return",ferry),("Lotus",lotus),("Cascade",cascade)]):
        animate(name,keys,(i*3.55-5.33,0,1.36))
    for frame,label in [(11,'lift'),(24,'out'),(33,'through'),(41,'ground'),(54,'recover')]:
        bpy.context.scene.timeline_markers.new(label,frame=frame+1)
    petals()

def petals():
    # Curled silver bracts, dark enamel ribs, translucent-violet inset and forked guard.
    m=Form()
    edge=c('b3a0ac',.41);steel=c('4b3a48',.33);inset=c('8b4f72',.76);deep=c('201827',.26)
    for k in [0,-1,1]:
        rings=[]
        for t in seq(0,1,24):
            scale=.12+.85*sin(pi*(t**1.45))**.76+.22*(1-t)
            width=(.072 if k==0 else .043)*scale*(1-smooth((t-.92)/.08))+.0008
            length=t*(1 if k==0 else .57)
            h=.028*scale
            x=k*(.139*sin(t*pi*.8)-.021*sin(t*6))+.019*sin(pi*t)
            z=.04*sin(pi*t)+.05*t**3+.067*abs(k)*sin(t*3.7)
            rings.append([(x+width*a,length,z+h*b) for a,b in [(-1,0),(-.859,.36),(-.14,.76),(0,1),(.14,.76),(.859,.36),(1,0),(.859,-.36),(0,-1),(-.859,-.36)]])
        m.sweep(rings,lambda i,j:[edge,steel,inset,edge,steel,edge,edge,steel,deep,edge][i],True,False)
        m.pipe([p[3] for p in rings],lambda t:.0037*sin(pi*t)+.0003,c('d4b697',.61),4)
    m.oval((0,.024,0),(.065,.122,.064),deep,14,9)
    m.oval((0,.049,.041),(.043,.071,.032),inset)
    m.spin((0,0,0),[(-.166,.004),(-.151,.026),(-.112,.036),(-.081,.016),(-.061,.031),(0,.037)],steel,12,Y)
    for k in [-1,1]:
        pts=bez([(0,-.067,0),(.176*k,-.183,.02),(.231*k,.139,.023),(.092*k,.237,.07)],18)
        m.pipe(pts,lambda t:.001+.024*sin(pi*t)**1.42,edge,7,aspect=.58)
    # Inlaid seed head and two short copper filaments along the guard.
    for s in (-1,1):
        pts=bez([(0,-.073,.034),(.119*s,-.132,.02),(.191*s,.08,.054),(.048*s,.271,.046)],15)
        m.pipe(pts,lambda t:.001+.006*sin(t*pi),c("c28568",.58),5)
        m.oval(pts[6],(.011,.017,.015),c("dcac88",.57),7,5)
    m.spin((0,.047,.069),[(-.019,.04),(.0,.036),(.003,.024),(.009,.019)],c('c29a70',.61),11,Z)
    m.oval((0,.047,.08),(.018,.03,.014),c('b04862',.76),10,5)
    m.finish('Sepal',(-1.2,-2.3,.17))
    # A succession of rippled, split silk-like sheets rising behind the shoulder.
    m=Form()
    for j in range(11):
        grid=[]
        ph=j*.75
        x=(j-5)*.172
        h=.51+random.random()*.29+.196*(1-abs(x))
        for a in seq(0,1,33):
            row=[]
            for v in seq(0,1,5):
                s=x+(.021+.145*a+.075*sin(pi*a))*(v-.5)
                y=-.29*a+.14*sin(ph*.92+3*a)+.051*cos(ph+v*.79+a*13)
                row.append((s*(.475+a*.695)+a*.063*sin(ph+6*a),y,h*a*(1+.043*v)))
            grid.append(row)
        def colour(i,p):
            def q(a,b):return a/32,b/4,j/12,.18+.66*(1-abs(x)*.52)
            return [q(p,i),q(p,i+1),q(p+1,i+1),q(p+1,i)]
        m.loft(grid,colour)
    m.finish('Chenille',(1,-2.3,.17))

book("Stances",build)
