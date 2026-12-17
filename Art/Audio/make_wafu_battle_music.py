# 遊戲裡的日式戰鬥曲（預告片那幾首的循環版）：都節五聲音階（D E♭ G A B♭），篠笛 / 尺八 + 古箏 + 太鼓
#   wafu_battle_dojo    道場（玄清道人）    150 bpm，原調，         變奏 0（古箏八分音符、篠笛主旋律）
#   wafu_battle_island  霧海孤島（百足駭骨）156 bpm，升 2 個半音，  變奏 1（古箏回聲、低音的尺八）
#   wafu_battle_ink     畫中河鎮（遊墨行者）162 bpm，升 3 個半音，  變奏 2（古箏輪指、高音的篠笛）
#   wafu_battle_dragon  海邊最後一戰（黑龍）152 bpm，原調，三種變奏輪流
# 每首 40 小節，頭尾接得起來（可以無縫循環）：
#   A（重擊 → 節奏 + 主旋律）→ A2（主旋律再一次，古箏回聲）→ B（收：古箏分解和弦、尺八長音）
#   → C（太鼓十六分音符漸強、笛子往上爬）→ D（全部一起、最熱鬧）→ 過門 → 回到 A
# 用法：python -P make_wafu_battle_music.py [輸出資料夾]（預設 ../../Assets/_Project/Resources/Audio/Music）
import os, sys
import numpy as np
from scipy import signal

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import wafu_synth as W

SR = W.SR
BARS = 40


def bar_len(bpm): return 240.0 / bpm


def koto_bar(tr, b0, bpm, variant, bi, gain=1.0):
    beat = 60.0 / bpm; s16 = beat / 4
    pat = W.PAT_A if (bi // 2) % 2 == 0 else W.PAT_B
    if variant == 0:
        for j, nm in enumerate(pat):
            tr.add(b0 + j * beat / 2, W.koto(nm, 0.9, (0.62 if j % 2 == 0 else 0.48) * gain,
                                              bend=(1 if (bi % 4 == 3 and j == 7) else 0), bright=0.6), pan=-0.35, send=0.25)
    elif variant == 1:
        for j, nm in enumerate(pat):
            tt = b0 + j * beat / 2
            tr.add(tt, W.koto(nm, 0.75, (0.6 if j % 2 == 0 else 0.46) * gain, bright=0.55), pan=-0.35, send=0.25)
            tr.add(tt + s16, W.koto(W._up(nm), 0.5, 0.3 * gain, bright=0.7), pan=0.35, send=0.28)
    else:
        for j in range(16):
            nm = pat[j // 2] if j % 2 == 0 else W._up(pat[j // 2])
            tr.add(b0 + j * s16, W.koto(nm, 0.45, (0.58 if j % 4 == 0 else 0.34) * gain, bright=0.7),
                   pan=-0.35 if j % 2 == 0 else 0.3, send=0.25)


TAIKO = {
    0: ((0, 'o', 1.0), (8, 'o', 0.85), (3, 'c', 0.6), (6, 'c', 0.7), (10, 'c', 0.6), (11, 'c', 0.5), (14, 'c', 0.75),
        (4, 'k', 0.7), (12, 'k', 0.8), (2, 's', 0.35), (7, 's', 0.3), (13, 's', 0.35), (15, 's', 0.4)),
    1: ((0, 'o', 1.0), (6, 'o', 0.7), (8, 'o', 0.9), (3, 'c', 0.6), (5, 'c', 0.45), (10, 'c', 0.65), (11, 'c', 0.5), (13, 'c', 0.55), (14, 'c', 0.8),
        (4, 'k', 0.75), (12, 'k', 0.85), (1, 's', 0.3), (2, 's', 0.35), (7, 's', 0.35), (9, 's', 0.3), (15, 's', 0.45)),
    2: tuple((p, 'c', 0.55 + (0.2 if p % 4 == 0 else 0)) for p in range(0, 16, 2)) +
       ((0, 'o', 1.05), (6, 'o', 0.8), (8, 'o', 0.95), (11, 'o', 0.7), (4, 'k', 0.8), (12, 'k', 0.9),
        (1, 's', 0.3), (3, 's', 0.35), (5, 's', 0.3), (7, 's', 0.4), (9, 's', 0.3), (13, 's', 0.35), (15, 's', 0.5)),
}
PAN = {'o': 0, 'c': -0.12, 's': 0.25, 'k': 0.18}


def taiko_bar(tr, b0, bpm, variant, gain=1.0, last=False):
    s16 = 15.0 / bpm
    for p, kind, v in TAIKO[variant]:
        if last and p >= 12: continue          # 最後一拍留給過門
        tr.add(b0 + p * s16, W.taiko(kind, v * gain), pan=PAN[kind], send=0.18)


def fill(tr, end, bpm, big=False):
    """換段前一拍的過門：四個（big = 八個）十六分音符漸強"""
    s16 = 15.0 / bpm
    n = 8 if big else 4
    for i in range(n):
        tr.add(end - (n - i) * s16, W.taiko('c', 0.4 + 0.6 * i / (n - 1)), pan=W.rng.uniform(-0.2, 0.2), send=0.2)


def melody(tr, a, b, bpm, mel, lead_in, style, gain=1.0, octave_down_double=False):
    """主旋律從 a + lead_in 開始，到 b 之前收掉（每一段從頭吹，段落自己完整，循環才接得起來）"""
    beat = 60.0 / bpm
    notes, tt, i = [], a + lead_in, 0
    while tt < b - 0.3:
        nm, bb = mel[i % len(mel)]
        d = min(bb * beat, b - 0.2 - tt)
        notes.append((tt, d * 0.96, nm, 0.85 if bb < 1.5 else 0.95))
        tt += bb * beat; i += 1
    if not notes: return
    if style == 1:   # 尺八：氣聲多、顫音深
        a_, sig = W.flute_line(notes, start_bend=-1.0, breath=0.34, vib_depth=0.26, glide=0.07, harm=(1.0, 0.24, 0.1, 0.03), hiss=0.04)
        tr.add(a_ / SR, sig, gain=1.05 * gain, pan=0.18, send=0.42)
    else:            # 篠笛
        a_, sig = W.flute_line(notes, start_bend=-0.8 if style == 0 else -0.6, breath=0.22, vib_depth=0.2,
                               glide=0.045 if style == 0 else 0.03,
                               harm=(1.0, 0.35, 0.18, 0.08) if style == 0 else (1.0, 0.38, 0.2, 0.1), hiss=0.03)
        tr.add(a_ / SR, sig, gain=(0.95 if style == 0 else 0.85) * gain, pan=0.2, send=0.35)
    if octave_down_double:
        low = [(s, d, nm[:-1] + str(int(nm[-1]) - 1), v * 0.8) for s, d, nm, v in notes]
        a_, sig = W.flute_line(low, start_bend=-1.0, breath=0.36, vib_depth=0.24, glide=0.07, harm=(1.0, 0.22, 0.1, 0.03), hiss=0.04)
        tr.add(a_ / SR, sig, gain=0.55 * gain, pan=-0.2, send=0.45)


def hit(tr, t, big=1.0):
    W._hit(tr, t, big)


def groove(tr, a, nbars, bpm, variant, bi0=0, gain=1.0):
    bar = bar_len(bpm)
    for k in range(nbars):
        b0 = a + k * bar
        koto_bar(tr, b0, bpm, variant, bi0 + k, gain)
        taiko_bar(tr, b0, bpm, variant, gain, last=(k == nbars - 1))


def breakdown(tr, a, nbars, bpm):
    """B：節奏收一點，古箏分解和弦，尺八長音（龍戰配樂的 B 段）"""
    beat = 60.0 / bpm; bar = beat * 4; s16 = beat / 4
    for bi in range(nbars):
        b0 = a + bi * bar
        root = ['D3', 'A3', 'D4', 'Eb4'] if bi % 2 == 0 else ['G2', 'D3', 'G3', 'Bb3']
        for j in range(8):
            tr.add(b0 + j * beat / 2, W.koto(root[j % 4] if j < 4 else root[3 - (j - 4)], 1.2, 0.5, bright=0.5), pan=-0.3, send=0.35)
        for p, kind, v in ((0, 'o', 0.9), (8, 'c', 0.55), (12, 'k', 0.5), (14, 'c', 0.45)):
            if bi == nbars - 1 and p >= 12: continue
            tr.add(b0 + p * s16, W.taiko(kind, v), send=0.22)
    melB = [('D5', 3), ('Eb5', 1), ('D5', 2), ('A4', 2), ('Bb4', 3), ('A4', 1), ('G4', 2), ('A4', 2)]
    melody(tr, a, a + nbars * bar, bpm, melB, 0.0, 1, gain=1.0)


def build(tr, a, nbars, bpm):
    """C：太鼓十六分音符漸強、古箏高音輪指、笛子一小節一個音往上爬"""
    beat = 60.0 / bpm; bar = beat * 4; s16 = beat / 4
    b = a + nbars * bar
    tt, i = a, 0
    while tt < b - 1e-6:
        k = (tt - a) / (b - a)
        tr.add(tt, W.taiko('c' if i % 2 == 0 else 's', 0.3 + 0.6 * k), pan=W.rng.uniform(-0.15, 0.15), send=0.2)
        tt += s16; i += 1
    for bi in range(nbars):
        tr.add(a + bi * bar, W.taiko('o', 0.8 + 0.2 * bi / nbars), send=0.3)
    tt, i = a, 0
    while tt < b - 1e-6:
        k = (tt - a) / (b - a)
        tr.add(tt, W.koto('D5' if i % 2 == 0 else 'A4', 0.4, 0.25 + 0.35 * k, bright=0.75), pan=-0.4, send=0.3)
        tt += s16; i += 1
    climb = ['A4', 'Bb4', 'D5', 'Eb5', 'G5', 'A5', 'Bb5', 'D6']
    L = b - a
    notes = [(a + L * j / len(climb), L / len(climb) * 0.97, nm, 0.72 + 0.28 * j / len(climb)) for j, nm in enumerate(climb)]
    a_, sig = W.flute_line(notes, start_bend=-0.6, breath=0.25, vib_depth=0.15, glide=0.05, harm=(1.0, 0.35, 0.18, 0.08))
    tr.add(a_ / SR, sig, gain=0.95, pan=0.2, send=0.4)


def render_loop(path, bpm, transpose, variants, mel, style, gains=(1.0, 1.0, 1.0)):
    """variants = (A 段, A2 段, D 段) 的古箏 / 太鼓變奏"""
    W._TR = transpose
    bar = bar_len(bpm)
    L = BARS * bar
    tail = 4.0
    tr = W.Track(int((L + tail) * SR))
    ga, ga2, gd = gains
    # A（0~7）：重擊 → 節奏一小節 → 主旋律
    hit(tr, 0.0, 1.0)
    groove(W._Gain(tr, ga), 0.0, 8, bpm, variants[0], 0)
    melody(W._Gain(tr, ga), 0.0, 8 * bar, bpm, mel, bar if style != 1 else bar / 2, style)
    fill(tr, 8 * bar, bpm)
    # A2（8~15）：古箏從高刮下來，主旋律再一次（換一種古箏 / 太鼓）
    W._gliss_down(tr, 8 * bar + 0.02, 0.55)
    groove(W._Gain(tr, ga2), 8 * bar, 8, bpm, variants[1], 0)
    melody(W._Gain(tr, ga2), 8 * bar, 16 * bar, bpm, mel, 0.0, style)
    fill(tr, 16 * bar, bpm)
    # B（16~23）：收
    breakdown(tr, 16 * bar, 8, bpm)
    # C（24~31）：漸強
    build(tr, 24 * bar, 8, bpm)
    # D（32~39）：重擊 + 最熱鬧（主旋律加低八度的尺八）
    hit(tr, 32 * bar, 1.1)
    W._gliss_down(tr, 32 * bar + 0.02, 0.6)
    groove(W._Gain(tr, gd), 32 * bar, 8, bpm, variants[2], 0)
    melody(W._Gain(tr, gd), 32 * bar, 40 * bar, bpm, mel, bar / 2, style, octave_down_double=True)
    fill(tr, 40 * bar, bpm, big=True)
    W._TR = 0

    # 混音：殘響（尾巴會繞回開頭，循環接起來才自然）
    ir = W.reverb_ir()
    mix = tr.dry + W.conv_st(tr.wet, ir) * 0.55
    n = int(round(L * SR))
    loop = mix[:n].copy()
    over = mix[n:]
    loop[:len(over)] += over[: min(len(over), n)]
    # 低頻收一點：濾兩圈、取第二圈（濾波器的起頭不會在接縫留下痕跡）
    b, a_ = signal.butter(2, 32 / (SR / 2), 'high')
    loop = signal.lfilter(b, a_, np.concatenate([loop, loop]), axis=0)[n:]
    loop = loop / np.abs(loop).max()
    loop = master(loop)
    W.write(path, loop)
    return loop


TARGET_RMS = 0.2   # 跟遊戲原本的戰鬥曲差不多大聲（bgm_battle_clock、boss_fight_music 正規化之後約 0.19 ~ 0.21）


def master(x):
    """柔和的限幅（tanh），找一個推的量讓正規化後的平均音量 = TARGET_RMS；最後峰值 0.95"""
    def shaped(d):
        y = np.tanh(x * d) / np.tanh(d)
        return y / np.abs(y).max()
    lo, hi = 1.0, 8.0
    for _ in range(30):
        d = (lo + hi) / 2
        if np.sqrt((shaped(d).mean(1) ** 2).mean()) < TARGET_RMS: lo = d
        else: hi = d
    return shaped(lo) * 0.95


TRACKS = [
    # 名字, bpm, 移調, (A, A2, D 的變奏), 旋律, 笛子（0 篠笛 / 1 尺八 / 2 高音篠笛）, 各段音量
    ('wafu_battle_dojo', 150, 0, (0, 0, 0), W.MEL_A, 0, (1.35, 1.2, 1.25)),
    ('wafu_battle_island', 156, 2, (1, 1, 1), W.MEL_ISLAND, 1, (1.12, 1.05, 1.1)),
    ('wafu_battle_ink', 162, 3, (2, 2, 2), W.MEL_INK, 2, (1.0, 1.0, 1.0)),
    ('wafu_battle_dragon', 152, 0, (0, 1, 2), W.MEL_A, 0, (1.35, 1.12, 1.0)),
]

if __name__ == '__main__':
    here = os.path.dirname(os.path.abspath(__file__))
    out = sys.argv[1] if len(sys.argv) > 1 else os.path.join(here, '..', '..', 'Assets', '_Project', 'Resources', 'Audio', 'Music')
    os.makedirs(out, exist_ok=True)
    only = set(sys.argv[2:])
    for name, bpm, trn, var, mel, style, gains in TRACKS:
        if only and name not in only: continue
        p = os.path.join(out, name + '.wav')
        m = render_loop(p, bpm, trn, var, mel, style, gains)
        rms = [np.sqrt((m[i:i + SR * 4] ** 2).mean()) for i in range(0, len(m) - SR * 4, SR * 4)]
        seam = np.abs(m[0] - m[-1]).max()
        full = np.sqrt((m.mean(1) ** 2).mean()) / np.abs(m).max()
        print(f'{name}: {len(m) / SR:.1f} s, peak {np.abs(m).max():.2f}, rms(normalized) {full:.3f}, 4 s rms {min(rms):.3f}~{max(rms):.3f}, seam jump {seam:.4f}')
