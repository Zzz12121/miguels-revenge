"""Lightweight vessels for wet paint, a dished brush shield and returning paper slivers."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from inktool import *

def build():
    m=Form()
    m.oval((0,0,0),(1,1,1),paper,42,24)
    m.finish("Confluence")
    m=Form()
    # Rounded dome; the concave side faces the defender. Normal axis is +Y (Unity +Z).
    for strand in range(3):
        lines=[]
        for k in range(163):
            u=k/162
            a=u*tau
            rows=[]
            for i in range(19):
                v=i/18
                r=.004+.996*v if strand==0 else .69+.18*strand+v*.061
                r+=v*v*(.022*sin(a*7+1)+.018*cos(a*11))
                y=.41*(1-r*r)+.026*strand+.017*sin(a*13+r)*v
                rows.append((r*cos(a),y,r*sin(a)))
            lines.append(rows)
        def dye(i,j):
            return (.127,.173,.192,.09) if strand==0 else (.883,.821,.662,.237)
        m.loft(lines,dye,True,True)
    m.finish("BrushWard",(2.4,0,0))
    for i in range(4):
        m=Form()
        angle=pi*(.51+.097*i)
        points=bez([(-.47,0,0),(-.162,-.24,.51*sin(angle)),(.248,.085,-.31*cos(angle)),(.47,.036,-.067)],16)
        grid=[]
        for k,p in enumerate(points):
            t=k/15
            width=.24*(1 if i==0 else .014+sin(pi*t)**.72)
            grid.append([p+V((.051*(v-.5)*cos(t*15),v*width,.131*abs(v)*sin(5*t+i))) for v in seq(-1,1,5)])
        m.loft(grid,paper if i==0 else [jade,ink,brass][i-1])
        m.finish(["TurningLeaf","WillowSlip","FlyingInk","Petal"][i],(i*1.2,0,1.94))

book("Currents",build)
