"""Generate the score, foley and echo library for the last painting.
Run python Art/FinalChapter/resonance.py from the project. Requires NumPy, SciPy and FFmpeg.
All oscillators, acoustic responses and percussion originate here. No sampled songs or voices.
"""
from pathlib import Path
import subprocess
import numpy as np
from scipy import signal
from scipy.io.wavfile import write

root=Path(__file__).resolve().parents[2]/"Assets/_Project/Resources/FinalChapter/Sound"
sample=44100
rng=np.random.default_rng(19730129)
U=rng.uniform
TAU=np.pi*2
def time(d): return np.arange(int(sample*d))/sample
def hz(n): return 146.8324*2**(n/12)
def sine(phase): return np.sin(TAU*phase)
def osc(f): return sine(np.cumsum(f)/sample)
def ramp(a,b,x):
    q=np.clip((x-a)/(b-a),0,1)
    return q*q*(3-2*q)
def env(t,a,r):return ramp(0,a,t)*ramp(t[-1],t[-1]-r,t)
def band(t,lo=90,hi=1800):
    h=signal.butter(3,[lo,hi],fs=sample,btype='bandpass',output='sos')
    x=signal.sosfilt(h,rng.normal(size=t.size))
    return x/max(.00002,np.std(x))

# Staging seconds match InkboundFinale.FilmSeconds. Retain the pitches, attack
# transients and room decay, and re-score each onset to follow the brush.
bursts=((10.18,11.64),(16.257,30.67))
tempo=2.2
def played(t):
    return t-sum(max(0,min(t-begin,end-begin))*(1-1/tempo) for begin,end in bursts)

def studio(d):
    global bus,scene
    scene=d>=55
    bus=np.zeros((int((played(d) if scene else d)*sample),2))

def place(at,wave,gain,angle=0):
    if scene:
        if 16.257<=at<30.67:gain*=.81
        at=played(at)
    start=round(at*sample)
    n=min(len(wave),len(bus)-start)
    if n<1:return
    src=wave[:n]
    az=np.clip(angle,-1,1)*.91 if np.isscalar(angle) else np.clip(angle[:n],-1,1)*.91
    for side in (-1,1):
        bus[start:start+n,(side+1)//2]+=src*(gain*np.sqrt(.5+.5*side*az))

def room(d,decay):
    t=time(d)
    tap=band(t,146,5260)*ramp(.023,.14,t)*np.exp(-decay*t)
    tap/=np.linalg.norm(tap)
    for n in range(7):
        tap[int(U(.017,.164)*sample)]+=U(.1,.37)*(-1)**n
    return tap
def output(name,wet=.18,mono=False,ogg=False,dip=(),target=.86):
    global bus
    out=bus
    if wet:
        for ch in range(2):
            ir=room(2.5 if ogg else .55,2.97 if ogg else 11)
            wet_channel=signal.oaconvolve(bus[:,ch]*.75+bus[:,1-ch]*.25,ir)[:len(bus)]
            out[:,ch]+=wet*wet_channel
    t=np.arange(len(out))/sample
    h=signal.butter(2,35,fs=sample,btype='highpass',output='sos')
    out=signal.sosfilt(h,out,axis=0)
    out*=env(t,.001,.126 if ogg else .03)[:,None]
    for a,b in dip:
        if scene:a,b=played(a),played(b)
        out*= (1-.965*ramp(a,a+.16,t)*ramp(b,b-.032,t))[:,None]
    if mono:out=out.mean(axis=1)
    # Round only the top of the sharpest transients. Preserve negative space.
    out=np.tanh(out*1.7/(.15+np.max(np.abs(out))))*target
    print(name,'seconds',len(out)/sample,'peak',np.max(abs(out)),'rms',np.sqrt(np.mean(out**2)))
    pcm=(32760*out).astype('<i2')
    if ogg:
        subprocess.run(['ffmpeg','-nostdin','-loglevel','error','-y','-f','s16le','-ar',str(sample),
                        '-ac','2','-i','pipe:0','-c:a','libvorbis','-q:a','5',
                        str(root/(name+'.ogg'))],input=pcm.tobytes(),check=True)
    else:write(root/(name+'.wav'),sample,pcm)
    bus=None

def bronze(f,d,mode=1):
    t=time(d)
    y=t*0
    ratios=[1,1.004,2.014,2.76,3.96,5.41,7.29,9.53] if mode else [1,2.027,3.09,4.24,6.79]
    for k,harm in enumerate(ratios):
        gain=(1/(k+1))**.88
        y+=gain*sine(harm*f*t+.016*sine(t*(2+k*.28)))*np.exp(-t*(2.7+k*.61)/d)
    return env(t,.0021,d*.21)*y

def string(f,d,air=.6):
    t=time(d)
    bend=.0028*sine(U(3.9,5.2)*t+U(0,1))+.005*sine(t*.27)
    width=band(t,1.2,6)
    y=0
    for i,h in enumerate([1,1.999,3.004,4.011,5.021]):
        y+=osc(h*f*(1+bend+.00068*width+U(-.003,.003)))*(.83**i)/(1+i)**.96
    y+=(.2*band(t,270,3060)+.15*band(t,66,433))*air
    return env(t,d*.37,d*.442)*y*(1+.07*sine(t*5.049)+.036*width)

def silk(f,d):
    t=time(d)
    glide=1+.009*np.exp(-t*20)+.022*ramp(.14,.35,t)*ramp(.69,.45,t)+.002*sine(t*5.51)
    y=np.zeros_like(t)
    for k in range(1,12):
        y+=osc(f*k*(1+.00071*k*k)*glide)*np.exp(-t*(1.63/d+k*.517))*(np.sin(k*.721)/k**.8)
    return (y+.12*band(t,620,4900)*np.exp(-t*65))*env(t,.002,d*.3)

def drum(f,d,power=2):
    t=time(d)
    vibration=osc(f*(.864+power*np.exp(-t*21)+.513*np.exp(-t*4.5)))
    y=vibration+.39*osc(f*1.801*(1+.81*np.exp(-t*13)))+.16*band(t,63,291)
    return (y*np.exp(-3.9*t/d)+.37*band(t,181,1120)*np.exp(-t*47))*env(t,.0015,.28*d)

def wind(at,d,gain,pan=0,bite=1,high=1):
    if scene:d=played(at+d)-played(at)
    t=time(d);q=t/d
    force=np.exp(-((q-.61)/.213)**2)
    y=band(t,90*high,369*high)+.5*band(t,341*high,1247*high)*bite
    y+=.17*band(t,1620*high,5458*high)*bite*force
    y+=.52*osc((470+260*sine(q*.73)+120*(1-q))*high)*force
    place(at,y*force*env(t,.06*d,.16*d),gain,np.asarray(pan)*ramp(.38,.84,q)*2-pan)

def pour(at,d,volume,pan):
    t=time(d)
    f=band(t,1.3,12)
    wet=band(t,140,1130)*.62+band(t,859,5900)*.29
    y=wet*(.32+.54*f*f)*env(t,.05*d,.712*d)
    place(at,y,volume,pan)
    for _ in range(int(d*48)):
        life=U(.009,.068);drop=time(life)
        g=U(479,2281)
        tau=U(2.1,6.4)/g
        y=osc(g*(1+.117*ramp(0,tau,drop)))*env(drop,.00053,life*.91)*np.exp(-drop/tau)
        place(at+U(0,d)*.82,y,volume*U(.037,.61),np.clip(pan+U(-.21,.21),-1,1))

def score():
    studio(66.9)
    # First breath. Faint paired bowed tones grow out of the paper.
    for start,n,d,vol in [(.24,-12,9,.13),(1.92,-5,7.88,.107),(3.83,0,6,.093),(5.71,7,4.1,.126),
                          (8.01,14,1.88,.08),(9.82,-12,7.66,.19),(9.82,7,6.97,.08),(10.64,12,5.28,.078)]:
        for side in [-.47,.42]:place(start,string(hz(n),d),vol,side)
    for i,(a,n) in enumerate([(1.72,17),(2.81,12),(5.65,7),(6.51,10),(7.43,12),(10.21,24),
                   (10.76,19),(11.36,22),(12.74,17),(13.66,15),(14.48,7),(14.79,10),(15.63,12)]):
        place(a,silk(hz(n),3.9),.28+.12*(i%3==0),(-1)**i*.36)
    # Three unequal phrases interlock with the elder's footwork.
    for i,(at,n,d) in enumerate([(15.78,0,3.4),(18.88,-2,3.06),(21.83,-5,2.67),(24.1,-9,2.91),
                                 (26.84,-5,1.69),(28.32,-2,1.93),(30.13,0,3.21)]):
        place(at,string(hz(n-12),d,.32),.222,-.29)
        place(at,string(hz(n+7),d,.27),.091,.35)
        for j in range(5):
            note=n+[12,19,12,24,19][j]
            pulse=at+d*[0,.227,.393,.536,.77][j]
            place(pulse,silk(hz(note),1.6),.219*(1 if j==0 else .81),(-1)**j*.47)
            if j in [0,2,3]:place(pulse,drum(91 if j==0 else 126,.47,1.13),.175 if j==0 else .089,(-1)**i*.14)
    # Final casting. A widening octave, then breath leaving the room.
    for i,n in enumerate([-12,-5,0,7,12,14,19]):
        a=30.71+.773*i
        place(a,string(hz(n),39.06-a,.28),.194-.012*i,(-1)**i*.39)
    for i,n in enumerate([0,7,12,14,19,24]):
        a=31.067+i*1.139
        place(a,bronze(hz(n),4.602),.117,(-1)**i*.51)
    place(39.50,drum(50,3.34),.48)
    place(39.63,string(hz(-12),5.92),.26)
    place(39.58,bronze(hz(7),7.95),.168)
    for i,(at,n) in enumerate([(47.23,19),(50.87,17),(53.61,12),(59.22,7),(60.56,14),(63.11,12)]):
        place(at,silk(hz(n),4.361),.178,(-1)**i*.436)
    for a,n,d in [(49.72,-5,12.9),(53.72,7,9.2),(55.7,14,10.17),(59.92,12,6.2)]:
        place(a,string(hz(n),d,.53),.066,U(-.5,.5))
    output('PaperSong',.213,ogg=True,dip=[(9.28,9.817),(38.646,39.50)])

def crossing(at,duration,pan,n,power=1.0):
    # Blade passing a travelling listener. Receding whistle, scrape, air and a
    # pressure thump have separate envelopes and move together across the stereo field.
    t=time(duration)
    x=(t/duration-.5)*2
    near=1/np.sqrt(.021+x*x)
    motion=x*near
    tone=hz(n)*(1-.24*motion+.009*sine(15*t))
    air=.088*band(t,370,1238)+.038*band(t,3100,7550)*ramp(-.65,-.04,x)
    edge=osc(tone)+.39*osc(tone*2.035)+.22*osc(tone*3.714)
    cut=env(t,.17*duration,.32*duration)*(near**.93)*(air+.077*edge)
    place(at-duration*.5,cut,.493*power,pan*motion)
    place(at-.033,drum(87,1.113),.269*power,-pan*.48)
    place(at+.006,bronze(hz(n+12),1.437),.132*power,pan*.82)

def relay():
    # Keep the contact timings and seeds of the final battle independent of this cue.
    state=rng.bit_generator.state
    try:
        wind(10.449,.561,.23,-.72,.86,.73)
        pour(10.648,.43,.081,-.211)
        place(11.092,drum(81,.633),.359,-.23)
        place(11.115,drum(97,.813),.153,.43)
        t=time(1.068)
        place(11.934,env(t,.94,.111)*osc(hz(26)*(1+.097*t*t)),.071,-.128)
        place(12.04,bronze(hz(36),1.617),.148,-.32)
        wind(12.773,.534,.31,.56,1.276,.957)
        place(13.108,drum(73,1.03),.491)
        place(13.107,string(hz(7),1.31),.153)
        for pan in (-.86,.86):
            t=time(3.125)
            body=band(t,78,236)*.18+band(t,420,1230)*.061+band(t,2920,5450)*.017
            shape=.37+.72*ramp(.1,.37,t)*ramp(1.12,.53,t)+.59*ramp(1.07,1.57,t)
            place(13.12,env(t,.31,.29)*body*shape,.493,pan)
        crossing(14.242,.739,-.96,26,.91)
        crossing(15.314,.68,.98,19,1.034)
        wind(15.581,.738,.231,-.66,.931,.62)
    finally:
        rng.bit_generator.state=state

def foley():
    studio(55.4)
    for side in [-.74,.74]:
        t=time(9.76)
        breath=(band(t,65,218)*.52+band(t,358,1274)*.137+band(t,3016,6347)*.057)
        place(0,breath*env(t,7.6,.66)*(.94+.28*sine(.896*t)),.19,side)
    for i in range(12):
        at=U(.29,1.42)
        t=time(.28)
        place(at,env(t,.011,.222)*band(t,780,5930),U(.013,.041),U(-.4,.4))
    for at,n in [(.37,21),(1.54,17),(1.611,12),(7.92,0),(8.54,0),(9.04,0)]:
        place(at,drum(hz(n)*.66,.33 if n else .73),.29 if n else .38)
    for i in range(15):
        start=U(1.56,8.91)
        wind(start,U(.42,1.65),.019+start*.008,(-1)**i*.813,high=U(.53,1.73))
    pour(2.14,2.21,.034,-.51)
    pour(6.01,2.47,.052,.35)
    wind(8.67,.921,.23,-.19,.64,.51)
    place(9.817,drum(56,2.28),.951)
    place(9.824,bronze(hz(22),5.373),.291)
    for a in (9.85,10.12,10.46,11.3,12.74,13.57,14.3,15.18):
        wind(a-.274,.941,.141 if a<11 else .076,U(-.84,.84),U(.66,1.33),U(.97,1.92))
        place(a,bronze(hz(int(rng.choice([17,24,31,36]))),2.3),.112,U(-.73,.73))
    relay()
    # These offsets also drive the brush and shield events in InkSwordRiver.Duel.
    for at,count,step,style in [(16.836,4,.112,1),(17.938,4,.113,1),(19.651,9,.216,2),
                          (22.871,5,.154,0),(24.329,4,.136,0),(27.313,6,.116,1),(28.946,9,.141,2)]:
        for i in range(count):
            a=at+i*step
            pan=(-1)**i*U(.19,.919)
            wind(a-.372,U(.465,.613),U(.043,.085),pan,U(.62,1.8),U(.83,1.63))
            if not style: continue
            f=hz(int(rng.choice([19,24,26,29,31,34,36])))
            place(a,bronze(f,1.27 if style==1 else .626,style-1),.166 if style==1 else .092,pan*.64)
            place(a,drum(U(123,161) if style==1 else U(68,104),.354),.246,pan*.64)
            if style==2:pour(a,.27,.091,pan)
    pour(22.35,1.62,.082,-.46)
    wind(25.28,1.417,.137,.7,1.11,.63)
    place(26.42,drum(89,1.42),.55)
    wind(26.43,.94,.184,.68,.56,.77)
    place(30.08,drum(61,1.54),.692)
    pour(30.13,1.56,.116,.06)
    for i in range(19):
        a=30.097+i*.103
        place(a,bronze(U(1173,3301),.722),U(.017,.048),U(-.91,.91))
    for i in range(17):
        a=31.012+.37*i
        wind(a,1.026,.097+.016*(i%3),(-1)**i*.94,high=.62+i*.073)
        if i%3==1:place(a+.734,drum(67-i,.84),.34)
    wind(38.797,.976,.351,.3,1.25,.64)
    # The local 72 ms impact hold lengthens the tail and offsets the cough.
    place(39.5,drum(57,2.74),1.18)
    place(39.503,bronze(hz(17),6.66),.364,-.12)
    place(39.514,bronze(hz(24),3.5),.18,.24)
    place(39.577,drum(79,1.89),.55,-.1)
    pour(39.58,.24,.22,.23)
    for i in range(44):
        place(39.63+U(0,1.16),drum(U(265,676),U(.061,.33)),U(.026,.101),U(-.9,.9))
    t=time(.791)
    place(41.76,band(t,277,1708)*env(t,.53,.41),.052,.06)
    place(42.58,drum(193,.34),.192)
    pour(42.616,.524,.19,.11)
    pour(43.012,.748,.082,-.12)
    # Original elder VFX and clip own the explosion. Leave its decay clear.
    for p in (-.32,.32):
        t=time(6.3)
        place(48.7,env(t,2.71,2.91)*band(t,163,661),.017,p)
    output("PineWind",.147,ogg=True,target=.765,dip=[(9.36,9.817),(38.66,39.263)])

def small():
    for i in range(8):
        studio(.612)
        # Palm slap, small cavity and fingertips reach the other palm a little later.
        f=U(712,1641)
        for j in range(4):
            t=time(U(.049,.11))
            c=band(t,f*.63,f*1.383)*.822+band(t,1480,8499)*U(.36,1.14)+U(.19,.66)*band(t,318,746)
            place(j*U(.001,.005),c*env(t,.00092,.031)*np.exp(-t*U(49,127)),1/(1+.66*j))
        # Two soft returns in the eaves, then a longer diffuse tail.
        for j in range(3):
            t=time(.296)
            place(U(.021,.092),env(t,.011,.172)*band(t,411,3497)*np.exp(-t*18),U(.056,.146))
        output("Clap"+str(i),.296,True)

def arts():
    """World-space one-shots for the three forms. Times match the authored hand contacts."""
    global rng
    rng=np.random.default_rng(20971423)

    def edge(at,pitch,length,gain):
        # A set of thin, inharmonic flexural modes. Fade the high ones first.
        t=time(length)
        for j,(ratio,a) in enumerate(zip([1,1.042,2.793,4.738,6.16,8.02,10.217],[.75,.69,.381,.253,.158,.102,.041])):
            if pitch*ratio>17200:continue
            f=pitch*ratio*(1+.057*np.exp(-t*122)-.031*ramp(.0,length,t)+.0041*sine(t*8.72))
            y=osc(f)*np.exp(-t*(3.41+j*.714)/length)
            place(at+U(.0,.005),y*env(t,.001,length*.23),a*gain)
        t=time(length*.59)
        place(at,band(t,2260,9280)*np.exp(-46*t)*env(t,.001,.023),gain*.59)

    def cloth(at,life,n,gain,low=2180):
        for k in range(n):
            when=U(0,1)
            t=time(U(.008,.052))
            a=.51+.64*sine(.33*when)
            y=env(t,.001,t[-1]*.7)*band(t,U(low*.58,low),U(low*1.4,10291))
            place(at+when*life,y,gain*U(.16,1.08)*a*(1-when*.631))

    def crack(at,hz,depth,gain):
        # Dry initial shear, then the sound of the blow travelling through a larger body.
        for j in range(4):
            t=time(.21)
            y=band(t,hz*(1.36+j*.44),hz*(5.4+j*1.18))*env(t,.00042,.115)*np.exp(-t*(34+6*j))
            place(at+j*.0041,y,gain*.33)
        t=time(depth)
        y=osc(hz*(.89+1.06*np.exp(-t*57)+.417*np.exp(-t*9.8)))
        y+=.44*band(t,max(36,hz*.642),1.282*hz)
        place(at+.008,y*env(t,.0031,depth*.68)*np.exp(-3.64*t/depth),gain*.97)

    studio(.919)
    wind(0,.262,.34,0,1.074,1.73)
    cloth(.063,.43,28,.047)
    edge(.178,1997,.597,.049)
    output("Windstep",.132,True,target=.719)

    studio(1.107)
    wind(0,.324,.384,0,1.02,1.56)
    wind(.101,.461,.15,0,.84,.931)
    cloth(.068,.568,54,.083)
    for j in range(4):
        edge(.09+j*.069,1474*U(.77,1.514),.64,.082/(1+.42*j))
    output("Petal",.173,True,target=.696)

    studio(1.637)
    wind(0,.238,.417,0,1.27,.669)
    wind(.027,.236,.144,0,1.443,1.39)
    cloth(.061,.289,27,.086,937)
    t=time(1.167)
    place(.148,band(t,41,142)*env(t,.032,.942)*np.exp(-t*3.63),.219)
    output("Fall",.151,True,target=.76)

    studio(.887)
    crack(0,129,.39,.766)
    edge(.004,1433,.75,.252)
    cloth(.017,.216,19,.102,1489)
    pour(.019,.227,.128,-.14)
    output("Hit",.083,True,target=.873)

    studio(1.176)
    edge(0,1410,1.145,.291)
    edge(.021,1737,.748,.068)
    wind(.017,.32,.063,0,1.52,2.24)
    output("Chime",.246,True,target=.651)

    studio(.583)
    wind(0,.142,.451,0,1.56,1.119)
    cloth(.064,.209,12,.093,3480)
    pour(.082,.259,.109,.079)
    output("Tear",.114,True,target=.723)

    studio(1.398)
    t=time(1.329)
    tension=.524*band(t,101,451)+.94*osc((63+63*ramp(0,1.19,t))*(1+.029*sine(3.86*t)))
    y=env(t,.68,.439)*tension
    place(0,y,.377)
    place(.011,bronze(hz(9),1.166)[::-1],.137)
    cloth(.161,.842,51,.067,472)
    wind(.319,.731,.16,0,.73,1.41)
    output("Gather",.113,True,target=.632)

    studio(.794)
    crack(.002,198,.284,.576)
    edge(.0,1829,.64,.24)
    cloth(.008,.335,29,.077,2518)
    pour(.023,.336,.145,-.19)
    output("Silk",.138,True,target=.853)

    studio(1.547)
    crack(.0,71,.981,.919)
    crack(.031,166,.37,.424)
    edge(.013,737,1.448,.14)
    t=time(.594)
    place(.0,band(t,439,6481)*np.exp(-t*34.72)*env(t,.0008,.22),.507)
    cloth(.036,.364,41,.089,1425)
    output("Boulder",.097,True,target=.91)

    studio(1.384)
    for i in range(31):
        t=time(U(.061,.317))
        f=U(227,2298)
        y=.17*osc(f*(1+np.exp(-t*217)*.274))+.31*band(t,f*.69,f*1.73)
        at=(i/31)**1.204
        place(at*.873,y*env(t,.001,.048)*np.exp(-t*28),U(.11,.586)*(1-.823*at))
    crack(.0,96,.451,.26)
    cloth(0,.524,47,.044,937)
    output("Aftershock",.17,True,target=.767)

if __name__=='__main__':
    root.mkdir(parents=True,exist_ok=True)
    score()
    foley()
    small()
    arts()
