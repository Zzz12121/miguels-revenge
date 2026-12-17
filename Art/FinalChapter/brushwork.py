"""Elder's three connecting strokes. Scrub 1..61. Each gives the actual brush,
feet, shoulder, gaze and accumulated step. Root travel only applies on a clear path.
All coordinates are right, forward, up, relative to a two-handed neutral guard.
"""
import sys,os
sys.path.insert(0,os.path.dirname(__file__))
from inktool import *

# frame, travel, pivot yaw, shoulder pitch/bank/yaw, weight, grip delta,
# brush elevation/roll/azimuth, lead thigh, rear thigh, gaze pitch/yaw
rest=(0,0,0,(0,0,0),0,(0,0,0),(22,0,64),0,0,(0,0))
def land(d,p=0):return (60,d,p,*rest[3:])
sweep=[
rest,
(8,0,0,(4,-6,17),.044,(.084,.04,.08),(13,8,83),.08,.04,(0,-16)),
(17,.01,0,(9,-11,38),.162,(.216,-.034,-.089),(-9,6,119),.23,.10,(2,-32)),
(23,.074,0,(11,-12,49),.173,(.264,-.042,-.104),(-13,14,124),.31,.072,(-5,-37)),
(28,.193,0,(7,-9,26),.131,(.213,.017,-.13),(-8,13,92),.27,.06,(-4,-18)),
(33,.401,0,(10,4,-17),.14,(-.028,.113,-.154),(-5,-8,3),.14,.17,(-5,12)),
(39,.568,0,(9,11,-51),.092,(-.23,.014,-.102),(1,-31,-78),.077,.22,(-3,37)),
(44,.584,0,(5,14,-57),.07,(-.237,-.082,-.04),(14,-35,-98),.066,.141,(0,39)),
(53,.59,0,(3,8,-27),.029,(-.103,.09,.061),(34,-12,-31),.09,.04,(2,22)),land(.59)]
needle=[
rest,
(10,0,0,(7,4,13),.087,(.083,-.11,-.14),(6,-27,27),.035,.118,(-2,-8)),
(21,.03,0,(16,11,27),.218,(.168,-.218,-.213),(-2,-54,8),.242,.211,(-6,-21)),
(26,.084,0,(19,12,24),.222,(.146,-.217,-.196),(-1,-58,4),.331,.147,(-7,-15)),
(30,.472,0,(23,9,6),.158,(.037,-.046,-.107),(-2,-48,-1),.424,.038,(-8,-6)),
(35,1.497,0,(29,-5,-14),.178,(-.054,.237,-.109),(-1,-27,-1),.126,.172,(-15,8)),
(39,1.741,0,(27,-3,-18),.207,(-.061,.267,-.133),(-3,-17,-2),.193,.223,(-12,16)),
(43,1.756,0,(22,1,-15),.173,(-.023,.243,-.105),(1,-25,2),.129,.213,(-12,11)),
(51,1.758,0,(11,7,13),.126,(.163,-.092,-.149),(9,12,38),.076,.11,(-4,-11)),land(1.758)]
wheel=[
rest,
(7,0,0,(9,5,-9),.073,(-.12,.03,.088),(46,-29,12),.11,.047,(-7,13)),
(14,0,-16,(13,8,-19),.153,(-.19,.008,.021),(25,-36,-25),.251,.013,(-12,28)),
(21,.039,-51,(17,12,-32),.197,(-.235,-.06,-.073),(-8,-28,-49),.226,.191,(-16,64)),
(25,.153,-34,(16,9,-6),.163,(-.061,.113,-.111),(-8,-8,-19),.267,.064,(-14,32)),
(28,.278,13,(12,4,18),.194,(.114,.113,-.174),(-7,19,21),.078,.168,(-8,-18)),
(32,.423,97,(9,-4,25),.14,(.169,-.025,-.067),(4,26,44),.038,.351,(-8,17)),
(36,.488,196,(7,-11,21),.105,(.127,.009,-.116),(0,14,27),.221,.179,(-7,40)),
(40,.52,278,(15,-7,21),.144,(.218,-.033,-.109),(4,6,35),.329,.05,(-11,34)),
(46,.52,342,(13,-9,43),.193,(.153,-.034,-.119),(11,-27,86),.173,.24,(-12,-23)),
(52,.52,366,(8,-5,21),.099,(.139,.021,.026),(27,-38,97),.111,.13,(-8,-23)),land(.52,360)]

def motion(name,keys,x):
    root=bpy.data.objects.new(name+' • guide',None)
    bpy.context.collection.objects.link(root)
    root.location=(x,0,1.46)
    handles=[]
    for key in ('Stride','Core','Brush','Step','Gaze'):
        node=bpy.data.objects.new(name+key,None)
        bpy.context.collection.objects.link(node)
        node.parent=root if key=='Stride' else handles[0]
        node.empty_display_size=.18
        node.empty_display_type='ARROWS'
        handles.append(node)
    for frame,advance,spin,chest,low,centre,shaft,left,right,look in keys:
        def put(i,p,angles=(0,0,0)):
            pose(handles[i],frame/30,p,angles,action=name)
        put(0,(0,advance,0),(0,0,-spin))
        put(1,(0,0,-low),(-chest[0],chest[1],-chest[2]))
        put(2,centre,(shaft[0],shaft[1],-shaft[2]))
        put(3,(left,right,0))
        put(4,(0,0,.39),(-look[0],0,-look[1]))
    curve=bpy.data.curves.new(name+' • length guide','CURVE')
    curve.dimensions='3D';curve.bevel_depth=.045;curve.bevel_resolution=3
    line=curve.splines.new('POLY');line.points.add(1)
    line.points[0].co=(0,-.516,0,1);line.points[1].co=(0,1.69,0,1)
    obj=bpy.data.objects.new(name+' • axis',curve)
    bpy.context.collection.objects.link(obj)
    obj.parent=handles[2]

def build():
    for i,(label,keys) in enumerate([('Crosswind',sweep),('Needle',needle),('Wheel',wheel)]):
        motion(label,keys,5*(i-1))
    for t,text in [(21,'load'),(26,'lunge'),(33,'contact'),(41,'recover')]:
        bpy.context.scene.timeline_markers.new(text,frame=t+1)

book('Brushwork',build)
