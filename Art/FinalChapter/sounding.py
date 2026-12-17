"""A brush moving through water. Run python Art/FinalChapter/sounding.py to rebuild the spot sounds.
Separate low water displacement, short bubble trains, spray, breaking paper and brush bristles.
The dry mono files feed moving 3D sources; the studio adds only short early reflections.
"""
import numpy as np
from scipy import signal
import resonance as r
from resonance import U, place, band, time, ramp, env, osc, sine, drum, sample

def flutter(t,slow,fast,amount=.56):
    x=band(t,slow,fast)
    return np.clip(1+amount*x,.033,2.1)

def fizz(t,freq,number,fast=False):
    # Each impact excites a fresh bank of small damped resonators. Many short-lived
    # pockets of air with different radii sound like a spray, not a tuned glissando.
    wave=t*0
    for _ in range(number):
        f=freq*np.exp(U(-1.56,1.89))
        tau=U(2.63,9.2)/(f+93)
        a=time(max(.002,min(.107,6*tau)))
        v=osc(f*(1+U(.031,.189)*ramp(0,2.4*tau,a)))
        p=U(0,1)
        q=int(len(t)*(.961*p**(1.82 if fast else 1.07)))
        k=min(len(a),len(t)-q)
        wave[q:q+k]+=v[:k]*np.exp(-a[:k]/tau)*ramp(0,tau*.14,a[:k])*U(.26,1.21)
    return wave/max(.01,np.std(wave))

def liquid(at,d,g,density=1,weight=1,spread=.59,lift=False):
    t=time(d)
    # A dense edge of displaced fluid first, followed by many softer splashlets.
    front=band(t,76/weight,349/weight)*flutter(t,21,67)*np.exp(-t*(11/d))
    spit=fizz(t,1160/weight,int(1090*d*density),True)
    mist=band(t,1397,9270)*flutter(t,22,213,.32)
    body=band(t,227/weight,1715/weight)*flutter(t,15,71,.39)
    force=np.exp(-t*(1.47/d))*(1+.741*np.exp(-t*16/d))
    y=front*.94+force*(spit*.68+mist*(.153+.337*spread)+.42*body)
    # Break up the crest and drop the low end quickly. Keep the spray alive after contact.
    y*=env(t,min(.009,.051*d),.391*d)*flutter(t,3.7,24,.28)
    place(at,y[::-1] if lift else y,g)
    for _ in range(int(79*d*density)+4):
        decay=U(.008,.038)*weight
        ts=time(decay)
        y=fizz(ts,1885/weight,6,True)*.44+band(ts,1080,8810)*.23
        pos=U(.04,.953)
        place(at+(1-pos if lift else pos)*d,y*env(ts,.00045,.89*decay),g*U(.18,1.1)*(1-.55*pos))

def gust(at,d,g,h=1,crest=.44,harsh=.2):
    t=time(d); p=t/d
    k=np.where(p<crest,2.692,3.91)
    fast=np.exp(-((p-crest)*k)**2)
    a=(band(t,49*h,233*h)+.27*band(t,211*h,701*h))*flutter(t,7,20,.13)
    gravel=.27*band(t,820*h,3070*h)*flutter(t,7,61,.19)+.16*band(t,2606,9847)
    air=(a+gravel*harsh)*fast
    bristle=band(t,1101*h,3860*h)*flutter(t,38,841,.51)*fast**4
    place(at,(air+.273*bristle*harsh)*env(t,.076*d,.28*d),g)

def crack(at,d,g,leaf=False):
    # Separate split fibres and a low percussive snap. Leaves flutter without a woody knock.
    for j in range(31 if leaf else 83):
        s=(j+U(.003,.91))/83
        t=time(U(.004,.033))
        p=U(770,2600)
        a=band(t,p,p*3.65)
        b=band(t,517,8506)
        place(at+d*s**1.43,(a*.58+b*.37)*env(t,.0005,t[-1]*.77),g*U(.26,1.33)*(1-.7*s))
    if not leaf:place(at,drum(141,d*1.01),g*1.86)

def growl(at,d,g,open=False):
    t=time(d);p=t/d
    pitch=51+18*np.sin(p*4.813)+6.7*band(t,2,12)
    breath=band(t,42,342)*flutter(t,11,44,.34)+.52*band(t,205,1623)*flutter(t,18,47)
    rough=osc(pitch)*.43+osc(2.41*pitch)*.29+breath*.81
    rough+=osc(pitch*(6+.54*np.sin(t*8)))*.18
    curve=ramp(0,.51,p) if open else np.exp(-1.49*p)
    place(at,np.tanh(rough)*curve*env(t,.059*d,.337*d),g)

def slap(at,d,g,h=1):
    t=time(d)
    tap=(band(t,253*h,924*h)*.56+band(t,1176,5721)*.34)*np.exp(-40*t)
    y=osc(118*h*(1.15+np.exp(-t*52)))*.56+band(t,124*h,442*h)*.62
    place(at,(tap+np.exp(-18*t)*y)*env(t,.00083,.41*d),g)

def tone(at,f,sustain,gain,ratio):
    t=time(sustain)
    # A transient in a hollow handle, each overtone reaching a different damping point.
    s=t*0
    for i,k in enumerate((1,1.008,ratio,ratio*1.419,3.816,4.716)):
        s+=sine(f*k*t+.061*sine(t*6.9))*np.exp(-(4.4+i*.76)*t/sustain)/(1+i)
    place(at,s*env(t,.0037,.3*sustain),gain)

def take(name,d,parts,wet=.138):
    r.studio(d)
    for proc,args in parts:proc(*args)
    highpass={'Rain':510,'Leaves':814,'Paper':309,'Spout':246,'Sigh':237,'Loaded':172,
              'Run':192,'Bristle':128,'Spit':383,'Touch':189,'Drag':85,'Surge':106}
    hp=highpass.get(name.rstrip("012"),38)
    r.bus=signal.sosfilt(signal.butter(2,hp,fs=sample,btype="high",output="sos"),r.bus,axis=0)
    if name.startswith(('Touch','Spit','Leaves','Rain')):
        ts=time(d)
        r.bus*=ramp(0,.017,ts)[:,None]
    r.output(name,wet,True,target=.797)

def produce():
    r.root.mkdir(exist_ok=True,parents=True)
    for n in range(3):
        take('Spit'+str(n),.426,[(gust,(0,.177,.31,1.631,.4,1.04)),
            (tone,(.031,832+97*n,.334,.19,1.36)),(liquid,(.022,.323,.34,1.1,.743,.97))])
        take('Touch'+str(n),.55,[(slap,(.001,.177,.52,1.31)),
            (liquid,(.003,.351,.58,1.11,.819,.931)),(liquid,(.096,.38,.14,.37,.594,.99))],.06)
    take('Loaded',.634,[(tone,(0,326,.59,.16,2.117)),(gust,(0,.393,.491,1.29,.716,.47)),(liquid,(.03,.44,.343,.76,1.06,.41,True))])
    take('Bristle',.774,[(tone,(.082,432,.48,.222,4.227)),(gust,(0,.415,.77,1.08,.294,.94)),(liquid,(.089,.56,.157,1.16,.91,.31))])
    take('Drag',1.174,[(tone,(.149,196,.87,.36,2.93)),(gust,(0,.571,.721,.716,.28,.93)),
        (liquid,(.136,.792,.39,1.61,1.69,.65)),(slap,(.172,.212,.441,.73))])
    take('Divide',1.4,[(tone,(.089,329,1.197,.636,3.12)),(gust,(0,.62,.86,.71,.168,1.19)),
        (crack,(.065,.122,.137)),(liquid,(.076,.997,.526,1.174,1.424,.87)),(liquid,(.38,.834,.34,1.19,.84,.91))])
    take('Spout',1.11,[(tone,(.024,711,.847,.516,2.717)),(gust,(0,.24,.763,1.81,.371,1.34)),
        (liquid,(.018,.749,.53,1.91,.806,.84)),(liquid,(.472,.443,.277,1.73,.623,.98))])
    take('Pool',1.204,[(liquid,(.004,.49,.441,1.81,1.563,.32)),
        (slap,(.004,.18,.47,.71)),(liquid,(.128,.86,.18,1.51,.94,.91))])
    take('Flood',1.72,[(gust,(0,.82,.57,.86,.31,.816)),(liquid,(0,1.263,.41,1.61,1.36,.54)),
        (liquid,(.366,1.122,.397,1.74,.982,1)),(growl,(0,1.21,.395))],.193)
    take('Surge',.826,[(tone,(.02,174.7,.78,.29,1.19)),(liquid,(0,.752,.44,1.76,1.49,.32,True)),(gust,(.061,.678,.49,.57,.82,.41))])
    take('Run',.935,[(gust,(0,.437,.65,1.38,.278,.91)),(liquid,(0,.637,.284,2.42,.89,.28,True)),
        (liquid,(.47,.343,.147,.842,.797,.99))])
    take('Thump',1.809,[(place,(0,drum(52,1.212),1.173)),(slap,(.005,.39,.713,.656)),
        (liquid,(.006,.76,.37,2.36,1.44,.64)),(liquid,(.211,1.38,.258,1.631,1.17,.94))],.191)
    take('Breaker',1.927,[(growl,(.003,1.24,1.15)),(gust,(0,1.16,.62,.54,.27,.893)),
        (liquid,(.039,1.525,.479,1.92,1.613,.881)),(crack,(.016,.09,.14))],.26)
    take('Coil',1.791,[(growl,(.024,1.659,1.121,True)),(liquid,(.081,1.404,.382,2.41,1.139,.36,True))],.22)
    take('Wake',1.243,[(growl,(.013,1.116,1.083)),(gust,(0,.49,.783,1.26,.43,.77)),
        (liquid,(.041,.943,.411,2.54,.89,.7))],.167)
    take('Paper',.515,[(crack,(.004,.109,.57)),(liquid,(.013,.362,.326,1.12,.831,.791)),
        (gust,(0,.244,.42,1.45,.116,.8))],.089)
    take('Leaves',.39,[(crack,(0,.31,.078,True)),(liquid,(.011,.274,.096,1.37,.611,.66)),
        (gust,(0,.32,.507,1.71,.362,1.46))],.071)
    take('Sigh',.483,[(gust,(0,.402,.418,1.18,.84,.94)),(liquid,(.067,.278,.321,1,.928,.72,True))])
    take('Storm',2.104,[(growl,(0,1.96,1.43,True)),(liquid,(.19,1.422,.353,2.19,1.4,.27,True)),
        (gust,(.716,1.08,.32,.51,.764,.54))],.232)
    take('Gale',1.567,[(gust,(0,1.239,.512,.692,.473,.537)),(liquid,(.183,1.197,.496,2.26,1.58,.644)),
        (place,(.271,drum(59,1.16),.777))],.18)
    take('Seal',2.522,[(place,(0,drum(43,1.852),1.818)),(place,(.064,drum(67,1.07),.78)),
        (crack,(.008,.306,.336)),(slap,(.012,.37,.583,.643)),(liquid,(.028,1.232,.603,2.2,1.63,.794)),
        (liquid,(.341,1.958,.414,1.976,1.18,.832))],.317)
    take('Rain',.62,[(gust,(0,.261,.212,1.824,.562,.749)),
        (liquid,(.019,.408,.224,.96,.89,.94)),(tone,(.072,1019,.227,.28,1.63))],.092)

if __name__=='__main__':
    r.root=r.root/'Brush'
    produce()
