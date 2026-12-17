# 龍戰配樂：日本「都節」五聲音階（D E♭ G A B♭），尺八 / 篠笛風的笛聲 + 古箏（琴）撥弦 + 太鼓
#   render(times, path)：times = {'hit': 進入戰鬥的重擊, 'faces': 每個人的特寫, 'revenge': 「這就是我們的復仇！」,
#                                  'blow': 最後一擊, 'end': 樂曲結束}（都以樂曲開頭起算的秒數）
#   python -P wafu.py → out/wafu_preview.wav（假的時間點，用來檢查）
import sys, os, wave
import numpy as np
from scipy import signal

SR = 44100
rng = np.random.default_rng(7)

# ---------------------------------------------------------------- 音高
NAMES = {'C': -9, 'D': -7, 'Eb': -6, 'E': -5, 'F': -4, 'G': -2, 'Ab': -1, 'A': 0, 'Bb': 1, 'B': 2}
_TR = 0   # 整段移調（半音）：render_battle 每一幕升一個調
def hz(n):
    """'A4' / 'Bb5' / 'Eb3' → Hz"""
    name, octv = n[:-1], int(n[-1])
    return 440.0 * 2 ** ((NAMES[name] + 12 * (octv - 4) + _TR) / 12)

# ---------------------------------------------------------------- 樂器
def ks_pluck(freq, dur, bright=0.55, decay=0.9965, pos=0.18):
    """Karplus-Strong 撥弦（古箏）：整數週期算完再重新取樣到準確音高"""
    P = max(2, int(SR / freq))
    f0 = SR / P
    n = int(dur * SR * freq / f0) + P + 2
    y = np.zeros(n, np.float64)
    burst = rng.uniform(-1, 1, P)
    b, a = signal.butter(1, min(0.99, 0.15 + bright * 0.8))
    burst = signal.lfilter(b, a, burst)
    sh = max(1, int(P * pos))                    # 撥的位置：梳狀濾波，聲音比較「鼻音」
    burst = burst - np.roll(burst, sh) * 0.85
    y[:P] = burst
    g = decay ** (110.0 / max(freq, 60.0)) ** 0.3
    for i in range(P, n, P):
        seg = y[i - P:i]
        prev = np.concatenate(([y[i - P - 1] if i - P - 1 >= 0 else 0.0], seg[:-1]))
        m = min(P, n - i)
        y[i:i + m] = (g * 0.5 * (seg + prev))[:m]
    # 重新取樣 → 準確音高
    m = int(dur * SR)
    x = np.arange(m) * (freq / f0)
    out = np.interp(x, np.arange(n), y)
    return out

def koto(note, dur=1.8, vel=1.0, bend=0.0, bend_at=0.25, bright=0.6):
    """古箏的一個音；bend = 押手（撥完往上推幾個半音）"""
    f = hz(note) if isinstance(note, str) else note
    s = ks_pluck(f, dur + 0.1, bright=bright)
    if bend:
        m = len(s)
        t = np.arange(m) / SR
        k = np.clip((t - bend_at) / 0.18, 0, 1)
        ratio = 2 ** (bend * (k * k * (3 - 2 * k)) / 12)
        pos = np.cumsum(ratio)
        pos = pos[pos < m - 1]
        s = np.interp(pos, np.arange(m), s)
    s = s[:int(dur * SR)]
    n = len(s)
    e = np.ones(n)
    fo = min(n, int(0.08 * SR))
    e[-fo:] = np.linspace(1, 0, fo)
    # 琴身共鳴
    out = s * e
    for fc, q, gdb in ((280, 1.2, 4), (900, 1.5, 3), (2600, 2.0, 2)):
        b, a = peak(fc, q, gdb)
        out = signal.lfilter(b, a, out)
    return out * vel * 0.55

def peak(fc, q, gain_db):
    A = 10 ** (gain_db / 40)
    w = 2 * np.pi * fc / SR
    al = np.sin(w) / (2 * q)
    b = np.array([1 + al * A, -2 * np.cos(w), 1 - al * A])
    a = np.array([1 + al / A, -2 * np.cos(w), 1 - al / A])
    return b / a[0], a / a[0]

def flute_line(notes, start_bend=-1.0, breath=0.3, harm=(1.0, 0.28, 0.12, 0.05), vib_rate=5.2, vib_depth=0.22,
               glide=0.06, noise_bw=0.35, hiss=0.05):
    """笛聲的一段旋律：notes = [(開始秒, 長度秒, 音名或 None, 音量)]，回傳 (起點樣本, 訊號)
    每個音開頭從低一點滑上來（尺八的メリ→カリ），長音後段加顫音，音跟音之間連過去。"""
    t_end = max(s + d for s, d, _, _ in notes) + 0.6
    t0 = min(s for s, _, _, _ in notes)
    n = int((t_end - t0) * SR)
    t = np.arange(n) / SR + t0
    f = np.zeros(n); amp = np.zeros(n); vib = np.zeros(n)
    last_f = None
    for (s, d, note, vol) in notes:
        a, b = int((s - t0) * SR), min(n, int((s + d - t0) * SR))
        if note is None or b <= a: continue
        fz = hz(note)
        seg_t = np.arange(b - a) / SR
        # 音高：從前一個音（或低半音）滑過來
        src = last_f if last_f is not None else fz * 2 ** (start_bend / 12)
        k = np.clip(seg_t / max(glide, 1e-3), 0, 1)
        k = k * k * (3 - 2 * k)
        bend_in = fz * 2 ** (start_bend * (1 - np.clip(seg_t / 0.12, 0, 1)) / 12) if last_f is None else None
        f[a:b] = (src + (fz - src) * k) if bend_in is None else bend_in
        last_f = fz
        # 音量：氣送進去（快）、長音慢慢漲、尾巴收
        att = np.clip(seg_t / 0.05, 0, 1)
        swell = 1 + 0.25 * np.clip((seg_t - 0.3) / max(d, 0.4), 0, 1)
        rel = np.clip((d - seg_t) / 0.07, 0, 1)
        amp[a:b] = np.maximum(amp[a:b], vol * att * swell * rel)
        vib[a:b] = np.clip((seg_t - 0.35) / 0.5, 0, 1) * vib_depth * min(1.0, d / 0.8)
    # 沒聲音的地方保持前一個音高（避免相位亂跳）
    fz_fill = f.copy()
    nz = np.nonzero(fz_fill)[0]
    if len(nz):
        fz_fill = np.interp(np.arange(n), nz, fz_fill[nz])
    ff = fz_fill * 2 ** (vib * np.sin(2 * np.pi * vib_rate * t + 0.3 * np.sin(2 * np.pi * 0.7 * t)) / 12)
    ph = 2 * np.pi * np.cumsum(ff) / SR
    tone = sum(h * np.sin((i + 1) * ph) for i, h in enumerate(harm))
    # 氣音：跟著音高走的窄帶雜音 = 白雜音 × 基頻正弦（調變）再低通
    wn = rng.standard_normal(n)
    bl, al = signal.butter(2, 260 / (SR / 2))   # 窄帶：乘上基頻後只在音高附近
    nb = signal.lfilter(bl, al, wn)
    nb = nb / (np.abs(nb).max() + 1e-9)
    breath_sig = nb * np.sin(ph) * 0.9
    bh, ah = signal.butter(2, 3500 / (SR / 2), 'high')
    hs = signal.lfilter(bh, ah, wn) * 0.25
    sm = signal.lfilter(*signal.butter(1, 30 / (SR / 2)), amp)   # 音量平滑
    # 吹進去的瞬間氣比較多（ムラ息）
    onset = np.zeros(n)
    for (s, d, note, vol) in notes:
        if note is None: continue
        a = int((s - t0) * SR)
        L = min(n - a, int(0.18 * SR))
        if L > 0: onset[a:a + L] += np.exp(-np.arange(L) / (0.05 * SR)) * vol
    out = sm * (tone * (1 - breath) + breath_sig * breath * 1.6) + (sm * hiss + onset * 0.35) * hs
    return int(t0 * SR), out * 0.32

def taiko(kind='o', vel=1.0):
    """太鼓：o = 大太鼓（低、長）、c = 長胴（中）、s = 締太鼓（高、短）、k = 打鼓框（カッ）"""
    if kind == 'k':
        L = int(0.06 * SR); t = np.arange(L) / SR
        nz = rng.standard_normal(L)
        b, a = signal.butter(2, [1500 / (SR / 2), 5000 / (SR / 2)], 'band')
        s = signal.lfilter(b, a, nz) * np.exp(-t / 0.012) * 1.2 + np.sin(2 * np.pi * 1850 * t) * np.exp(-t / 0.01) * 0.5
        return s * vel * 0.5
    f0, dec, L = {'o': (48, 0.55, 1.8), 'c': (92, 0.28, 0.9), 's': (230, 0.09, 0.35)}[kind]
    n = int(L * SR); t = np.arange(n) / SR
    f = f0 * (1 + 0.9 * np.exp(-t / 0.025))
    ph = 2 * np.pi * np.cumsum(f) / SR
    body = np.sin(ph) * np.exp(-t / dec) + 0.35 * np.sin(1.59 * ph + 0.5) * np.exp(-t / (dec * 0.45))
    nz = rng.standard_normal(n)
    b, a = signal.butter(2, (1400 if kind != 's' else 4000) / (SR / 2))
    skin = signal.lfilter(b, a, nz) * np.exp(-t / (0.018 if kind != 'o' else 0.03)) * (0.5 if kind != 's' else 0.7)
    s = np.tanh((body + skin) * 1.4)
    return s * vel * (0.9 if kind == 'o' else 0.6 if kind == 'c' else 0.38)

def reverb_ir(sec=2.6, tau=0.42, seed=3):
    r = np.random.default_rng(seed)
    n = int(sec * SR); t = np.arange(n) / SR
    ir = r.standard_normal((n, 2)) * np.exp(-t / tau)[:, None]
    b, a = signal.butter(1, 4200 / (SR / 2))
    ir = signal.lfilter(b, a, ir, axis=0)
    ir[: int(0.012 * SR)] = 0
    for d, g in ((0.017, 0.5), (0.029, 0.4), (0.041, 0.3)):
        ir[int(d * SR), 0] += g; ir[int((d + 0.004) * SR), 1] += g
    return ir / np.sqrt((ir ** 2).sum(0)).max() * 0.9

def conv_st(x, ir):
    """x: (n,2)"""
    return np.stack([signal.fftconvolve(x[:, c], ir[:, c])[: len(x)] for c in range(2)], 1)

# ---------------------------------------------------------------- 編曲
class Track:
    def __init__(self, n): self.dry = np.zeros((n, 2)); self.wet = np.zeros((n, 2))
    def add(self, at_sec, sig, gain=1.0, pan=0.0, send=0.3):
        a = int(at_sec * SR)
        if a >= len(self.dry): return
        if a < 0: sig = sig[-a:]; a = 0
        b = min(len(self.dry), a + len(sig))
        s = sig[: b - a] * gain
        l, r = np.cos((pan + 1) * np.pi / 4), np.sin((pan + 1) * np.pi / 4)
        st = np.stack([s * l, s * r], 1) * 1.41
        self.dry[a:b] += st
        self.wet[a:b] += st * send

SCALE = ['D', 'Eb', 'G', 'A', 'Bb']
def deg(i, base_oct):
    """音階第 i 級（可以超過 5，會跨八度）"""
    o, k = divmod(i, 5)
    return f'{SCALE[k]}{base_oct + o}'

def render(times, path=None):
    global _TR
    _TR = 0
    hit, faces, revenge, blow, end = (times[k] for k in ('hit', 'faces', 'revenge', 'blow', 'end'))
    bpm = float(times.get('bpm', 144.0))
    beat = 60.0 / bpm
    bar = beat * 4
    N = int((end + 3.0) * SR)
    tr = Track(N)
    s16 = beat / 4

    # ---- 前奏（自由節拍）：低音的氣聲、尺八獨奏、太鼓慢慢滾起來，古箏往上刮到重擊
    drone_len = hit + 0.2
    nn = int(drone_len * SR); t = np.arange(nn) / SR
    drone = (np.sin(2 * np.pi * hz('D2') * t) * 0.5 + np.sin(2 * np.pi * hz('A2') * t) * 0.25) * np.clip(t / 3, 0, 1) * np.clip((drone_len - t) / 0.4, 0, 1)
    tr.add(0, drone * 0.18, pan=0, send=0.5)
    intro = [(0.6, 2.2, 'A4', 0.8), (2.8, 0.45, 'Bb4', 0.75), (3.25, 0.5, 'A4', 0.7), (3.75, 2.3, 'D5', 0.95),
             (6.05, 0.35, 'Eb5', 0.85), (6.4, 1.6, 'D5', 0.9)]
    intro = [(s * hit / 9.0, d * hit / 9.0, n, v) for s, d, n, v in intro]   # 前奏長度跟著 hit 縮放
    a, sig = flute_line(intro, start_bend=-1.2, breath=0.42, vib_depth=0.28, glide=0.12, harm=(1.0, 0.22, 0.1, 0.03))
    tr.add(a / SR, sig, gain=1.7, pan=0.15, send=0.55)
    # 太鼓：前奏後半從稀到密、從小聲到大聲
    roll_start = max(1.0, hit - 3.2)
    tt = roll_start
    while tt < hit - 0.05:
        k = (tt - roll_start) / (hit - roll_start)
        tr.add(tt, taiko('c', 0.25 + 0.75 * k ** 1.5), pan=rng.uniform(-0.2, 0.2), send=0.25)
        tt += 0.42 * (1 - k) + 0.07
    for i, nm in enumerate(['D3', 'Eb3', 'G3', 'A3', 'Bb3', 'D4', 'Eb4', 'G4', 'A4', 'Bb4', 'D5']):
        tr.add(hit - 0.42 + i * 0.035, koto(nm, 1.6, 0.55 + i * 0.03, bright=0.7), pan=-0.35 + i * 0.05, send=0.35)

    # ---- 重擊
    tr.add(hit, taiko('o', 1.25), send=0.35)
    tr.add(hit, taiko('c', 1.0), pan=-0.1, send=0.25)
    for nm in ['D3', 'A3', 'D4', 'Eb4', 'A4']:
        tr.add(hit + 0.01, koto(nm, 2.4, 0.9, bright=0.8), pan=-0.3, send=0.35)

    # ---- A 段（重擊 → 特寫）：太鼓節奏 + 古箏八分音符 + 篠笛主旋律
    def bars_between(a, b):
        out, x = [], a
        while x < b - 1e-6: out.append(x); x += bar
        return out
    patA = ['D3', 'A3', 'D4', 'Eb4', 'D4', 'A3', 'Bb3', 'A3']
    patB = ['G2', 'D3', 'G3', 'A3', 'Bb3', 'A3', 'G3', 'D3']
    for bi, b0 in enumerate(bars_between(hit, faces)):
        pat = patA if (bi // 2) % 2 == 0 else patB
        for j, nm in enumerate(pat):
            tt = b0 + j * beat / 2
            if tt >= faces: break
            tr.add(tt, koto(nm, 0.9, 0.62 if j % 2 == 0 else 0.48, bend=(1 if (bi % 4 == 3 and j == 7) else 0), bright=0.6), pan=-0.35, send=0.25)
        # 太鼓：大太鼓 1、3 拍，長胴切分，鼓框打 2、4 拍
        for p, kind, v in ((0, 'o', 1.0), (8, 'o', 0.85), (3, 'c', 0.6), (6, 'c', 0.7), (10, 'c', 0.6), (11, 'c', 0.5), (14, 'c', 0.75),
                           (4, 'k', 0.7), (12, 'k', 0.8), (2, 's', 0.35), (7, 's', 0.3), (13, 's', 0.35), (15, 's', 0.4)):
            tt = b0 + p * s16
            if tt < faces: tr.add(tt, taiko(kind, v), pan={'o': 0, 'c': -0.12, 's': 0.25, 'k': 0.18}[kind], send=0.18)
    melA = [('A5', 1.5), ('Bb5', 0.5), ('A5', 1), ('G5', 1), ('D5', 2), ('Eb5', 1), ('D5', 1),
            ('G5', 1), ('A5', 1), ('Bb5', 1), ('D6', 1), ('Eb6', 1.5), ('D6', 0.5), ('Bb5', 2),
            ('A5', 1), ('G5', 0.5), ('A5', 0.5), ('Bb5', 1), ('A5', 1), ('G5', 1), ('Eb5', 1), ('D5', 2),
            ('D5', 0.5), ('Eb5', 0.5), ('G5', 1), ('A5', 1), ('Bb5', 1), ('A5', 4)]
    notes, tt, i = [], hit + bar, 0          # 第一小節讓節奏先出來，第二小節笛子才進
    while tt < faces - 0.2:
        nm, b = melA[i % len(melA)]
        d = min(b * beat, faces - 0.15 - tt)
        notes.append((tt, d * 0.96, nm, 0.85 if b < 1.5 else 0.95))
        tt += b * beat; i += 1
    if notes:
        a, sig = flute_line(notes, start_bend=-0.8, breath=0.22, vib_depth=0.2, glide=0.045, harm=(1.0, 0.35, 0.18, 0.08), hiss=0.03)
        tr.add(a / SR, sig, gain=0.95, pan=0.2, send=0.35)

    # ---- B 段（每個人的特寫 → 復仇）：節奏收一點，古箏分解和弦，尺八長音
    for bi, b0 in enumerate(bars_between(faces, revenge)):
        root = ['D3', 'A3', 'D4', 'Eb4'] if bi % 2 == 0 else ['G2', 'D3', 'G3', 'Bb3']
        for j in range(8):
            tt = b0 + j * beat / 2
            if tt >= revenge: break
            tr.add(tt, koto(root[j % 4] if j < 4 else root[3 - (j - 4)], 1.2, 0.5, bright=0.5), pan=-0.3, send=0.35)
        for p, kind, v in ((0, 'o', 0.9), (8, 'c', 0.55), (12, 'k', 0.5), (14, 'c', 0.45)):
            tt = b0 + p * s16
            if tt < revenge: tr.add(tt, taiko(kind, v), send=0.22)
    melB = [('D5', 3), ('Eb5', 1), ('D5', 2), ('A4', 2), ('Bb4', 3), ('A4', 1), ('G4', 2), ('A4', 2)]
    notes, tt, i = [], faces, 0
    while tt < revenge - 0.3:
        nm, b = melB[i % len(melB)]
        d = min(b * beat, revenge - 0.2 - tt)
        notes.append((tt, d * 0.97, nm, 0.9))
        tt += b * beat; i += 1
    if notes:
        a, sig = flute_line(notes, start_bend=-1.0, breath=0.38, vib_depth=0.3, glide=0.1, harm=(1.0, 0.22, 0.1, 0.03))
        tr.add(a / SR, sig, gain=1.0, pan=0.15, send=0.5)

    # ---- C 段（復仇 → 最後一擊）：太鼓十六分音符漸強、古箏高音輪指、笛子往上爬
    tt = revenge
    while tt < blow - 0.04:
        k = (tt - revenge) / max(0.5, blow - revenge)
        step = s16 if k < 0.75 else s16 / 2
        tr.add(tt, taiko('c' if int((tt - revenge) / step) % 2 == 0 else 's', 0.35 + 0.65 * k), pan=rng.uniform(-0.15, 0.15), send=0.2)
        tt += step
    for b0 in bars_between(revenge, blow):
        tr.add(b0, taiko('o', 0.95), send=0.3)
    tt = revenge
    while tt < blow - 0.05:
        k = (tt - revenge) / max(0.5, blow - revenge)
        tr.add(tt, koto('D5' if int((tt - revenge) / (beat / 4)) % 2 == 0 else 'A4', 0.4, 0.3 + 0.35 * k, bright=0.75), pan=-0.4, send=0.3)
        tt += beat / 4
    climb = ['A4', 'Bb4', 'D5', 'Eb5', 'G5', 'A5', 'Bb5', 'D6']
    L = blow - revenge
    notes = [(revenge + L * i / len(climb), L / len(climb) * 0.98, nm, 0.75 + 0.25 * i / len(climb)) for i, nm in enumerate(climb)]
    a, sig = flute_line(notes, start_bend=-0.6, breath=0.25, vib_depth=0.15, glide=0.05, harm=(1.0, 0.35, 0.18, 0.08))
    tr.add(a / SR, sig, gain=0.95, pan=0.2, send=0.4)

    # ---- D 最後一擊：大太鼓 + 古箏從高刮到低 + 笛子吹最高音、慢慢散掉
    tr.add(blow, taiko('o', 1.4), send=0.5)
    tr.add(blow + 0.01, taiko('o', 1.0), pan=0.2, send=0.5)
    tr.add(blow, taiko('c', 1.0), pan=-0.2, send=0.3)
    for i, nm in enumerate(['D6', 'Bb5', 'A5', 'G5', 'Eb5', 'D5', 'Bb4', 'A4', 'G4', 'Eb4', 'D4', 'A3', 'D3']):
        tr.add(blow + i * 0.03, koto(nm, 3.0, 0.75, bright=0.75), pan=0.3 - i * 0.05, send=0.45)
    tail = max(1.5, end - blow - 0.3)
    a, sig = flute_line([(blow + 0.05, tail, 'D6', 1.0)], start_bend=-1.0, breath=0.3, vib_depth=0.32, harm=(1.0, 0.3, 0.12, 0.05))
    fade = np.clip((tail + 0.6 - np.arange(len(sig)) / SR) / tail, 0, 1) ** 1.6
    tr.add(a / SR, sig * fade, gain=0.85, pan=0.15, send=0.65)

    # ---- 混音
    ir = reverb_ir()
    mix = tr.dry + conv_st(tr.wet, ir) * 0.55
    # 低頻收一點（太鼓）、整體亮一點
    b, a_ = signal.butter(2, 32 / (SR / 2), 'high')
    mix = signal.lfilter(b, a_, mix, axis=0)
    e = np.ones(len(mix))
    fo = int(1.2 * SR); st = int(end * SR)
    e[st:] = 0
    e[max(0, st - fo):st] = np.linspace(1, 0, min(fo, st))
    mix *= e[:, None]
    pk = np.abs(mix).max()
    mix = mix / pk * 0.85
    mix = np.tanh(mix * 1.15) / np.tanh(1.15) * 0.85
    if path:
        write(path, mix)
    return mix.astype(np.float32)

# ================================================================ 變奏：道場 → 孤島 → 畫中的戰鬥（越打越快、每一幕升一個調）
PAT_A = ['D3', 'A3', 'D4', 'Eb4', 'D4', 'A3', 'Bb3', 'A3']
PAT_B = ['G2', 'D3', 'G3', 'A3', 'Bb3', 'A3', 'G3', 'D3']
MEL_A = [('A5', 1.5), ('Bb5', 0.5), ('A5', 1), ('G5', 1), ('D5', 2), ('Eb5', 1), ('D5', 1),
         ('G5', 1), ('A5', 1), ('Bb5', 1), ('D6', 1), ('Eb6', 1.5), ('D6', 0.5), ('Bb5', 2),
         ('A5', 1), ('G5', 0.5), ('A5', 0.5), ('Bb5', 1), ('A5', 1), ('G5', 1), ('Eb5', 1), ('D5', 2),
         ('D5', 0.5), ('Eb5', 0.5), ('G5', 1), ('A5', 1), ('Bb5', 1), ('A5', 4)]
# 孤島：低一點的尺八，旋律往下走（霧、陰森）
MEL_ISLAND = [('D5', 1), ('Eb5', 0.5), ('D5', 0.5), ('A4', 1), ('Bb4', 1), ('A4', 2), ('G4', 1), ('A4', 1),
              ('Bb4', 1.5), ('A4', 0.5), ('G4', 1), ('Eb4', 1), ('D4', 2), ('G4', 1), ('A4', 1),
              ('Bb4', 1), ('D5', 1), ('Eb5', 1), ('G5', 1), ('A5', 2), ('G5', 1), ('Eb5', 1), ('D5', 4)]
# 畫中：高音的篠笛，短的音多、往上衝
MEL_INK = [('D6', 0.5), ('Eb6', 0.5), ('D6', 1), ('Bb5', 1), ('A5', 1), ('G5', 0.5), ('A5', 0.5), ('Bb5', 1), ('A5', 2),
           ('Eb6', 1), ('D6', 1), ('Bb5', 0.5), ('A5', 0.5), ('G5', 1), ('A5', 1), ('D5', 3),
           ('G5', 0.5), ('A5', 0.5), ('Bb5', 1), ('D6', 1), ('Eb6', 1), ('D6', 1), ('Bb5', 1), ('A5', 1), ('D6', 4)]

def _bars(a, b, bar):
    out, x = [], a
    while x < b - 1e-6: out.append(x); x += bar
    return out

def _up(nm):
    return nm[:-1] + str(int(nm[-1]) + 1)

def _intro(tr, hit):
    """自由節拍的前奏：低音氣聲、尺八獨奏（長度跟著 hit 縮放）、太鼓滾起來、古箏往上刮到重擊"""
    drone_len = hit + 0.2
    nn = int(drone_len * SR); t = np.arange(nn) / SR
    drone = (np.sin(2 * np.pi * hz('D2') * t) * 0.5 + np.sin(2 * np.pi * hz('A2') * t) * 0.25) * np.clip(t / 3, 0, 1) * np.clip((drone_len - t) / 0.4, 0, 1)
    tr.add(0, drone * 0.18, pan=0, send=0.5)
    intro = [(0.6, 2.2, 'A4', 0.8), (2.8, 0.45, 'Bb4', 0.75), (3.25, 0.5, 'A4', 0.7), (3.75, 2.3, 'D5', 0.95),
             (6.05, 0.35, 'Eb5', 0.85), (6.4, 1.6, 'D5', 0.9)]
    k = min(hit / 9.0, 1.6)
    intro = [(s * k, d * k, n, v) for s, d, n, v in intro]
    a, sig = flute_line(intro, start_bend=-1.2, breath=0.42, vib_depth=0.28, glide=0.12, harm=(1.0, 0.22, 0.1, 0.03))
    tr.add(a / SR, sig, gain=1.5, pan=0.15, send=0.55)
    roll_start = max(1.0, hit - 3.2)
    tt = roll_start
    while tt < hit - 0.05:
        q = (tt - roll_start) / (hit - roll_start)
        tr.add(tt, taiko('c', 0.25 + 0.75 * q ** 1.5), pan=rng.uniform(-0.2, 0.2), send=0.25)
        tt += 0.42 * (1 - q) + 0.07
    for i, nm in enumerate(['D3', 'Eb3', 'G3', 'A3', 'Bb3', 'D4', 'Eb4', 'G4', 'A4', 'Bb4', 'D5']):
        tr.add(hit - 0.42 + i * 0.035, koto(nm, 1.6, 0.55 + i * 0.03, bright=0.7), pan=-0.35 + i * 0.05, send=0.35)

def _hit(tr, t, big=1.0):
    tr.add(t, taiko('o', 1.25 * big), send=0.35)
    tr.add(t, taiko('c', 1.0 * big), pan=-0.1, send=0.25)
    for nm in ['D3', 'A3', 'D4', 'Eb4', 'A4']:
        tr.add(t + 0.01, koto(nm, 2.4, 0.9, bright=0.8), pan=-0.3, send=0.35)

def _gliss_down(tr, t, vel=0.7):
    for i, nm in enumerate(['D6', 'Bb5', 'A5', 'G5', 'Eb5', 'D5', 'Bb4', 'A4', 'G4', 'Eb4', 'D4']):
        tr.add(t + i * 0.022, koto(nm, 1.8, vel, bright=0.75), pan=0.3 - i * 0.05, send=0.4)

def _fill(tr, t, s16):
    """換幕前一拍的過門：四個十六分音符漸強"""
    for i in range(4):
        tr.add(t - (4 - i) * s16, taiko('c', 0.45 + 0.17 * i), pan=rng.uniform(-0.2, 0.2), send=0.2)

class _Gain:
    """每一幕的音量（第一幕的編制比較少，聽起來比較小聲：補一點）"""
    def __init__(self, tr, g): self.tr, self.g = tr, g
    def add(self, at, sig, gain=1.0, **kw): self.tr.add(at, sig, gain=gain * self.g, **kw)

def _groove(tr, a, b, bpm, variant):
    beat = 60.0 / bpm; bar = beat * 4; s16 = beat / 4
    for bi, b0 in enumerate(_bars(a, b, bar)):
        pat = PAT_A if (bi // 2) % 2 == 0 else PAT_B
        if variant == 0:
            for j, nm in enumerate(pat):
                tt = b0 + j * beat / 2
                if tt >= b: break
                tr.add(tt, koto(nm, 0.9, 0.62 if j % 2 == 0 else 0.48, bend=(1 if (bi % 4 == 3 and j == 7) else 0), bright=0.6), pan=-0.35, send=0.25)
            hits = ((0, 'o', 1.0), (8, 'o', 0.85), (3, 'c', 0.6), (6, 'c', 0.7), (10, 'c', 0.6), (11, 'c', 0.5), (14, 'c', 0.75),
                    (4, 'k', 0.7), (12, 'k', 0.8), (2, 's', 0.35), (7, 's', 0.3), (13, 's', 0.35), (15, 's', 0.4))
        elif variant == 1:
            # 古箏：每個八分音符後面跟一個高八度的回聲（左右分開）
            for j, nm in enumerate(pat):
                tt = b0 + j * beat / 2
                if tt >= b: break
                tr.add(tt, koto(nm, 0.75, 0.6 if j % 2 == 0 else 0.46, bright=0.55), pan=-0.35, send=0.25)
                if tt + s16 < b: tr.add(tt + s16, koto(_up(nm), 0.5, 0.3, bright=0.7), pan=0.35, send=0.28)
            hits = ((0, 'o', 1.0), (6, 'o', 0.7), (8, 'o', 0.9), (3, 'c', 0.6), (5, 'c', 0.45), (10, 'c', 0.65), (11, 'c', 0.5), (13, 'c', 0.55), (14, 'c', 0.8),
                    (4, 'k', 0.75), (12, 'k', 0.85), (1, 's', 0.3), (2, 's', 0.35), (7, 's', 0.35), (9, 's', 0.3), (15, 's', 0.45))
        else:
            # 古箏輪指（十六分音符，拍點重音）
            for j in range(16):
                tt = b0 + j * s16
                if tt >= b: break
                nm = pat[j // 2] if j % 2 == 0 else _up(pat[j // 2])
                tr.add(tt, koto(nm, 0.45, 0.58 if j % 4 == 0 else 0.34, bright=0.7), pan=-0.35 if j % 2 == 0 else 0.3, send=0.25)
            hits = tuple((p, 'c', 0.55 + (0.2 if p % 4 == 0 else 0)) for p in range(0, 16, 2)) + \
                   ((0, 'o', 1.05), (6, 'o', 0.8), (8, 'o', 0.95), (11, 'o', 0.7), (4, 'k', 0.8), (12, 'k', 0.9),
                    (1, 's', 0.3), (3, 's', 0.35), (5, 's', 0.3), (7, 's', 0.4), (9, 's', 0.3), (13, 's', 0.35), (15, 's', 0.5))
        for p, kind, v in hits:
            tt = b0 + p * s16
            if tt < b: tr.add(tt, taiko(kind, v), pan={'o': 0, 'c': -0.12, 's': 0.25, 'k': 0.18}[kind], send=0.18)
    mel = (MEL_A, MEL_ISLAND, MEL_INK)[variant]
    notes, tt, i = [], a + (bar if variant == 0 else bar / 2), 0
    while tt < b - 0.25:
        nm, bb = mel[i % len(mel)]
        d = min(bb * beat, b - 0.18 - tt)
        notes.append((tt, d * 0.96, nm, 0.85 if bb < 1.5 else 0.95))
        tt += bb * beat; i += 1
    if notes:
        if variant == 1:
            a_, sig = flute_line(notes, start_bend=-1.0, breath=0.34, vib_depth=0.26, glide=0.07, harm=(1.0, 0.24, 0.1, 0.03), hiss=0.04)
            tr.add(a_ / SR, sig, gain=1.05, pan=0.18, send=0.42)
        else:
            a_, sig = flute_line(notes, start_bend=-0.8 if variant == 0 else -0.6, breath=0.22, vib_depth=0.2, glide=0.045 if variant == 0 else 0.03,
                                 harm=(1.0, 0.35, 0.18, 0.08) if variant == 0 else (1.0, 0.38, 0.2, 0.1), hiss=0.03)
            tr.add(a_ / SR, sig, gain=0.95 if variant == 0 else 0.85, pan=0.2, send=0.35)
    return s16

def _finish(tr, end, path):
    ir = reverb_ir()
    mix = tr.dry + conv_st(tr.wet, ir) * 0.55
    b, a_ = signal.butter(2, 32 / (SR / 2), 'high')
    mix = signal.lfilter(b, a_, mix, axis=0)
    e = np.ones(len(mix))
    fo = int(1.2 * SR); st = int(end * SR)
    e[st:] = 0
    e[max(0, st - fo):st] = np.linspace(1, 0, min(fo, st))
    mix *= e[:, None]
    mix = mix / np.abs(mix).max() * 0.85
    mix = np.tanh(mix * 1.15) / np.tanh(1.15) * 0.85
    if path: write(path, mix)
    return mix.astype(np.float32)

def render_battle(times, path=None):
    """times = {'hit': 第一刀, 'sections': [(開始秒數, bpm, 移調半音, 變奏 0/1/2), ...]（第一段 = hit）, 'end': 最後一下, 'tail': 收尾的長音秒數}"""
    global _TR
    _TR = 0
    hit, secs, T, tail = times['hit'], times['sections'], times['end'], times.get('tail', 3.0)
    tr = Track(int((T + tail + 3.0) * SR))
    _intro(tr, hit)
    _hit(tr, hit)
    s16 = 0.1
    for i, (a, bpm, trn, var) in enumerate(secs):
        b = secs[i + 1][0] if i + 1 < len(secs) else T
        _TR = trn
        if i > 0:
            _hit(tr, a, 1.05)
            _gliss_down(tr, a + 0.02, 0.65)
        s16 = _groove(_Gain(tr, (1.4, 1.12, 1.0)[min(var, 2)]), a, b - (60.0 / bpm), bpm, var)
        _fill(tr, b, s16)          # 換幕（或結尾）前一拍的過門
    # 結尾：大太鼓、古箏和弦、笛子的長音慢慢散掉
    tr.add(T, taiko('o', 1.3), send=0.5)
    tr.add(T + 0.01, taiko('o', 0.9), pan=0.2, send=0.5)
    tr.add(T, taiko('c', 0.9), pan=-0.2, send=0.3)
    for i, nm in enumerate(['D3', 'A3', 'D4', 'Eb4', 'A4', 'D5']):
        tr.add(T + i * 0.03, koto(nm, 3.2, 0.7, bright=0.7), pan=-0.3 + i * 0.1, send=0.5)
    a_, sig = flute_line([(T + 0.05, tail, 'A5', 0.9)], start_bend=-1.0, breath=0.3, vib_depth=0.3, harm=(1.0, 0.3, 0.12, 0.05))
    fade = np.clip((tail + 0.4 - np.arange(len(sig)) / SR) / tail, 0, 1) ** 1.6
    tr.add(a_ / SR, sig * fade, gain=0.8, pan=0.15, send=0.65)
    mix = _finish(tr, T + tail + 0.4, path)
    _TR = 0
    return mix

def write(path, mix):
    a = (np.clip(mix, -1, 1) * 32767).astype(np.int16)
    w = wave.open(path, 'wb'); w.setnchannels(2); w.setsampwidth(2); w.setframerate(SR)
    w.writeframes(a.tobytes()); w.close()

if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    os.makedirs(os.path.join(here, 'out'), exist_ok=True)
    p = os.path.join(here, 'out', 'wafu_preview.wav')
    m = render({'hit': 9.0, 'faces': 27.0, 'revenge': 38.0, 'blow': 45.0, 'end': 50.0}, p)
    print('len', len(m) / SR, 'peak', np.abs(m).max())
    for k in range(0, int(len(m) / SR), 3):
        seg = m[k * SR:(k + 3) * SR]
        print(f'{k:3d}s rms {np.sqrt((seg ** 2).mean()):.3f}')
