"""Four original brush seals and a split-bamboo ink label. Lower four squares are masks."""
from pathlib import Path
import traceback
import time

project = Path(__file__).resolve().parents[2]
out = project / "Assets/_Project/Resources/FinalChapter"
log = project / "output/final-update/logs/seals.txt"
log.parent.mkdir(parents=True,exist_ok=True)
out.mkdir(parents=True,exist_ok=True)
log.write_text("Starting\n", encoding="utf-8")
def report(message):
    with log.open("a",encoding="utf-8") as handle:
        print(message, file=handle, flush=True)

try:
    import bpy
    import numpy as np
    from numpy import sin, cos, exp, sqrt
    rng = np.random.default_rng(98207)
    tau = 2 * np.pi

    def save(name, data):
        h,w = data.shape[:2]
        image = bpy.data.images.new(name, width=w, height=h, alpha=True, float_buffer=False, is_data=True)
        image.colorspace_settings.name = "Non-Color"
        image.alpha_mode = "CHANNEL_PACKED"
        image.file_format = "PNG"
        image.filepath_raw = str(out / (name+".png"))
        image.pixels.foreach_set(np.ascontiguousarray(data.clip(0,1), dtype=np.float32).ravel())
        image.update()
        image.save()
        report((name, w, h, [round(float(x),3) for x in np.mean(data,axis=(0,1))]))
        bpy.data.images.remove(image)


    sheet=np.ones((256,512,4),np.float32)
    sheet[:,:,3]=0
    u,v=np.meshgrid((np.arange(128)+.5)/128,(np.arange(128)+.5)/128)
    # Each brush curve is (start, handle, end, widest diameter). Local Y goes up.
    def seal(index, curves):
        wet=np.zeros_like(u)
        for ax,ay,bx,by,cx,cy,w in curves:
            for t in np.linspace(0,1,71):
                s=1-t
                a=ax*s*s+2*bx*s*t+cx*t*t
                b=ay*s*s+2*by*s*t+cy*t*t
                r=w*(.092+.5*sin(np.pi*t)**.71)*(.76+s*.43)
                edge=sqrt((u-a)**2+(v-b)**2)-r
                wet=np.maximum(wet,np.clip(.49-edge*128,0,1))
        m=np.sqrt((u-.5)**2+(v-.5)**2)
        ring=(1-abs(m-.462)*60).clip(0,1)
        sheet[:128,index*128:index*128+128,3]=np.maximum(wet,ring*.74)
    # Wind, lotus, cleave and return
    seal(0,[(.087,.34,.32,.84,.91,.68,.113),(.18,.23,.36,.56,.736,.51,.052),
            (.32,.14,.39,.36,.61,.36,.048),(.24,.72,.45,.85,.63,.819,.041),
            (.59,.24,.86,.255,.87,.54,.057)])
    blades=[(.5,.19,.36,.56,.5,.872,.079),(.5,.19,.64,.56,.5,.872,.079)]
    for p in [(.52,.19,.228,.299,.161,.63,.11),(.5,.19,.382,.53,.16,.632,.061),
              (.51,.17,.252,.13,.09,.352,.081)]:
        blades.extend([p,tuple(1-x if k in (0,2,4) else x for k,x in enumerate(p))])
    seal(1,blades)
    seal(2,[(.158,.27,.22,.37,.362,.619,.097),(.36,.619,.396,.447,.416,.32,.072),
            (.495,.29,.626,.46,.744,.686,.091),(.752,.678,.774,.36,.874,.256,.071),
            (.57,.927,.47,.436,.441,.109,.106),(.676,.883,.593,.619,.539,.51,.027),
            (.128,.201,.312,.233,.345,.226,.029),(.546,.222,.72,.25,.87,.191,.044)])
    seal(3,[(.17,.54,.31,.84,.658,.785,.062),(.642,.79,.961,.642,.693,.319,.097),
            (.71,.32,.45,.1,.13,.396,.118),(.134,.4,.248,.497,.458,.569,.058),
            (.113,.4,.258,.209,.312,.109,.048)])
    # Upper half, feathered ink tablet with bronze double rules. 3.4:1 at normal size.
    x,y=np.meshgrid((np.arange(512)+.5)/512,(np.arange(128)+.5)/128)
    x=x-.04*(y-.5)
    fibre=sin(y*172.11+.59*sin(x*14))+sin(y*376.56+x*6)
    n=rng.normal(size=x.shape)
    d=np.minimum(np.minimum(x,.995-x)*3.52+.024*fibre+.008*n,np.minimum(y,1-y)+.008*n+.004*sin(x*26))
    band=np.clip(1-abs(d-.119)*75,0,1)*.56+np.clip(1-abs(d-.074)*49,0,1)
    a=((d-.051)*44).clip(0,1)*(.916+.026*fibre)
    t=(.83+.104*fibre+.11*n+.18*sin(x*5.8))*np.clip(.4+(1-y),.52,1)
    for i,(base,gilt) in enumerate(zip([.128,.117,.133],[.91,.704,.426])):
        sheet[128:,:,i]=base*t+gilt*band
    sheet[128:,:,3]=a
    save("Seals",sheet)
except Exception:
    report(traceback.format_exc())
    raise
