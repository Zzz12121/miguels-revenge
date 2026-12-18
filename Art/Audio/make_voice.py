"""繁中對白 → 日語音檔。執行 python -P Art/Audio/make_voice.py，遊戲端不需連網。
需要 edge-tts、NumPy 與 PATH 內的 ffmpeg。--check 只用標準庫離線核對。
--cache DIR 可重用上次合成的片段。預設暫存於系統暫存目錄，離開時清理。
"""
import argparse
import asyncio
import hashlib
from pathlib import Path
import re
import subprocess
import tempfile
import uuid
import wave

HERE = Path(__file__).resolve().parent
OUT = HERE.parents[1] / 'Assets/_Project/Resources/Audio/Voice'
SR = 24000
# 聲線、語速 %、音高 Hz、音色微調倍率。同一角色不因章節、任務改變。
PROFILES = {
    'player':    ('Nanami', -4,   3, 1.025),
    'master':    ('Keita',  -9, -12, 1.075),
    'chief':     ('Keita',  -3,  -4, 1.055),
    'keeper':    ('Keita',  -6,   2, 1.038),
    'monk':      ('Keita',  -2, -10, 1.025),
    'fisher':    ('Keita',   5,  -7, 1.095),
    'merchant':  ('Keita',   7,   7, 0.989),
    'herbalist': ('Keita',  -1,   4, 1.010),
    'guard':     ('Keita',   3,  -4, 0.992),
    'man':       ('Keita',   1,   3, 1.005),
    'youngman':  ('Keita',   4,   5, 0.951),
    'fishseller': ('Keita',   9,   6, 1.042),
    'smith':     ('Nanami',  5, -12, 1.061),
    'scholar':   ('Nanami', -3,  -3, 0.991),
    'florist':   ('Nanami',  2,   9, 0.955),
    'woman':     ('Nanami',  3,  -4, 1.043),
    'teahouse':  ('Nanami', -2,   6, 1.056),
    'oldwoman':  ('Nanami', -9, -14, 1.095),
    'child':     ('Nanami',  8,  19, 0.906),
    'boy':       ('Nanami', 10,   6, 0.925),
}


# 同一段繁中閒談可能由不同 NPC 說。每種聲線只存一份，產生索引時才展開姓名。
CAST = {
    'chief': ('村長', '老農夫', '種菜的阿伯'),
    'keeper': ('守祠的師父',), 'monk': ('僧侶',), 'scholar': ('女書生',),
    'herbalist': ('藥師',), 'smith': ('女鐵匠',), 'merchant': ('行商',),
    'teahouse': ('茶屋老闆娘',), 'fisher': ('老漁夫', '串門子的阿伯'),
    'man': ('宅院的家僕', '收網的漁夫', '休漁的漁夫'), 'fishseller': ('賣魚的阿伯',),
    'youngman': ('年輕漁夫',), 'guard': ('巡邏的村丁', '砍竹人'),
    'florist': ('賣花的姑娘', '回娘家的姑娘'), 'oldwoman': ('散步的老奶奶', '掃門口的大嬸'),
    'woman': ('挑水的婦人', '插秧的農婦', '提菜籃的婦人'),
    'child': ('村裡的小孩', '跑來跑去的孩子'), 'boy': ('跑腿的男孩', '拔草的農家少年'),
}
GROUPS = {
    'villagers': tuple(CAST),
    'shops': ('herbalist', 'merchant', 'teahouse', 'youngman'),
    'neighbors': ('woman', 'oldwoman', 'florist', 'man'),
    'fishermen': ('man', 'youngman', 'fisher', 'fishseller'),
    'farmers': ('man', 'chief', 'woman', 'boy'),
    'children': ('child', 'boy'),
    'shore': ('man', 'youngman', 'fisher', 'fishseller', 'woman', 'oldwoman', 'florist'),
}


def key(zh):
    """與 DialogueVoice.Key 相同。{} 內的動態欄位比對任意字串。"""
    zh = re.sub(r'(\{[^}]*\})+', '*', zh)
    return re.sub('[0-9]+', '#', ''.join(zh.removeprefix('@').split()))


def rows(path):
    seen = set()
    for n, line in enumerate(path.read_text(encoding='utf-8-sig').splitlines(), 1):
        if not line or line.startswith('#'):
            continue
        profile, zh, ja = line.split('\t')
        k = key(zh)
        if not k or k in seen or not re.search('[ぁ-ヿ]', ja):
            raise ValueError(f'{path}:{n} 重複或缺少日文台詞 {k} {ja}')
        seen.add(k)
        clip = 'v_' + hashlib.md5(k.encode()).hexdigest()[:10]
        if k == '可……可惡！':
            clip = 'dojo_elder_stagger'
        roles = GROUPS.get(profile, (profile,))
        yield roles[0], k, ja, clip
        for variant in roles[1:]:
            yield variant, variant + '|' + k, ja, clip + '_' + variant


async def synth(ja, role, cache):
    import edge_tts
    voice, rate, pitch, stretch = PROFILES[role]
    config = f'{voice}/{rate}/{pitch}/{ja}'
    path = cache / (hashlib.sha256(config.encode()).hexdigest() + '.mp3')
    if not path.exists():
        for attempt in range(5):
            try:
                tts = edge_tts.Communicate(ja, voice=f'ja-JP-{voice}Neural',
                                           rate=f'{rate:+d}%', pitch=f'{pitch:+d}Hz')
                data = b''.join([c['data'] async for c in tts.stream() if c['type'] == 'audio'])
                if len(data) < 900:
                    raise ValueError('empty audio')
                path.write_bytes(data)
                break
            except Exception as exc:
                if attempt == 4:
                    raise
                print(f'{type(exc).__name__}, retry {attempt + 1}', flush=True)
                await asyncio.sleep(2 ** (attempt + 1))
    return path, stretch


def decode(path, stretch):
    import numpy as np
    buf = subprocess.check_output(['ffmpeg', '-nostdin', '-v', 'error', '-threads', '1',
                                   '-i', str(path), '-ac', '1', '-ar', str(round(SR * stretch)),
                                   '-af', 'highpass=f=68', '-f', 'f32le', '-'])
    x = np.frombuffer(buf, '<f4').copy()
    active = np.flatnonzero(np.abs(x) > max(0.001, np.max(np.abs(x)) * .009))
    if not len(active):
        raise ValueError(f'Silent clip {path}')
    return x[max(0, active[0]-int(.05*SR)):active[-1]+int(.108*SR)]


def level(x):
    """以有聲片段的均方根平衡各句響度，保留語尾與換氣。"""
    import numpy as np
    block = SR // 50
    rms = np.sqrt(np.mean(np.pad(x, (0, -len(x) % block)).reshape(-1, block)**2, axis=1))
    spoken = rms[rms > rms.max() * .08]
    if not len(spoken):
        raise ValueError('No speech')
    x = .91 * np.tanh(x * (.138 / np.sqrt(np.mean(spoken**2))))
    fade = np.linspace(0, 1, int(.006*SR))
    x[:len(fade)] *= fade
    x[-len(fade):] *= fade[::-1]
    return x

# 只有拍點固定的台詞才壓縮時長。其餘對話由玩家翻頁或等配音結束。
CUE_LIMITS = {
    '不好……這一筆，收不住了！': 1.77,
    '這就是我們的復仇！': 2.83,
    **dict.fromkeys(('這一叉，替海裡的兄弟們！', '嘗嘗我親手打的箭！', '最後一帖藥——送你上路！',
                     '這一拳，寫下故事的結局！', '阿彌陀佛……定！', '三十年的帳，今天了結！',
                     '結束了——讓天亮起來吧！'), 1.92)
}


def fit(x, seconds):
    import numpy as np
    if len(x) <= SR * seconds:
        return x
    speed = len(x) / (SR * seconds - 650)
    if speed > 1.38:
        raise ValueError(f'Too long for this shot ({speed:.2f}x), shorten the Japanese line')
    data = subprocess.check_output(['ffmpeg', '-v', 'error', '-f', 'f32le', '-ar', str(SR),
                                    '-ac', '1', '-i', '-', '-af', f'atempo={speed:.6f}',
                                    '-f', 'f32le', '-'], input=x.astype('<f4').tobytes())
    return np.frombuffer(data, '<f4')


async def render(role, k, ja, cache):
    import numpy as np

    async def take(text, speaker):
        return level(decode(*await synth(text, speaker, cache)))

    if role in ('crowd', 'party'):
        # 兩位居民先後鞠躬。海邊則是所有人同時喊，保留些許時間差。
        if role == 'crowd':
            cast = [('teahouse', 0), ('man', 1.64), ('child', 2.65), ('woman', 2.78), ('youngman', 2.86)]
        else:
            cast = [('player', 0), ('guard', .036), ('smith', .082), ('monk', .055), ('youngman', .114)]
        tracks = [(await take(ja, speaker), int(delay*SR)) for speaker, delay in cast]
        x = np.zeros(max(len(part)+start for part, start in tracks))
        for part, start in tracks:
            x[start:start+len(part)] += part * (.62 if start > 2*SR else 1)
        x = level(x)
    elif k == '可……可惡！':
        # DojoElderEscape.Stagger 的第二段字幕在 1.26 秒出現。
        first, last = ja.split('｜')
        lead = await take(first, role)
        x = np.concatenate((np.pad(lead, (0, int(1.26*SR)-len(lead))), await take(last, role)))
    else:
        x = await take(ja, role)
    if k in CUE_LIMITS:
        x = fit(x, CUE_LIMITS[k])
    return (np.clip(x, -.94, .94) * 32767).astype('<i2')


def audio_path(clip):
    # 原配音保留 .wav 與 GUID。新台詞使用 Ogg Vorbis，不將原始音或暫存放進 Assets。
    path = OUT / (clip + '.wav')
    return path if path.exists() or Path(str(path)+'.meta').exists() else path.with_suffix('.ogg')


def save_audio(path, x):
    if path.suffix == '.wav':
        with wave.open(str(path), 'wb') as f:
            f.setparams((1, 2, SR, 0, 'NONE', 'not compressed'))
            f.writeframes(x.tobytes())
        return
    data = subprocess.check_output(['ffmpeg', '-v', 'error', '-f', 's16le', '-ar', str(SR),
                                    '-ac', '1', '-i', '-', '-c:a', 'libvorbis', '-q:a', '6',
                                    '-bitexact', '-f', 'ogg', '-'], input=x.tobytes())
    path.write_bytes(data)
    meta = Path(str(path) + '.meta')
    if not meta.exists():
        template = (OUT / 'dojo_elder_stagger.wav.meta').read_text(encoding='utf-8')
        template = re.sub('guid: [0-9a-f]+', 'guid: ' + uuid.uuid4().hex, template)
        template = template.replace('loadType: 0', 'loadType: 1')
        meta.write_text(''.join(line.rstrip()+'\n' for line in template.splitlines()), encoding='utf-8')


def index_text(entries):
    header = '# 日文配音對照表（Art/Audio/make_voice.py 產生） [說話者|]繁中台詞 key ⇥ 語音檔 ⇥ 日本語\n'
    lines = [header]
    for role, k, ja, clip in entries:
        _, sep, subtitle = k.partition('|')
        keys = [speaker + '|' + subtitle for speaker in CAST[role]] if sep else [k]
        for name in keys:
            lines.append(f"{name}\t{clip}\t{ja.replace('｜', '……')}\n")
    return ''.join(lines)


def check(entries):
    if (OUT / 'voice_index.txt').read_text(encoding='utf-8') != index_text(entries):
        raise ValueError('voice_index.txt does not match voice_lines.tsv')
    for role, k, _, clip in entries:
        if role not in PROFILES and role not in ('party', 'crowd'):
            raise ValueError(f'Unknown role: {role}')
        path = audio_path(clip)
        if not Path(str(path)+'.meta').exists() or path.stat().st_size < 1000:
            raise ValueError(f'Missing audio or meta: {path}')
        if path.suffix == '.wav':
            with wave.open(str(path), 'rb') as f:
                if (f.getframerate(), f.getnchannels(), f.getsampwidth()) != (SR, 1, 2):
                    raise ValueError(f'Expected Japanese mono PCM: {k}')
        else:
            with path.open('rb') as f:
                if f.read(4) != b'OggS':
                    raise ValueError(f'Expected Ogg: {k}')
    print(f'OK: {len(entries)} Japanese lines')


async def build(entries, cache):
    cache.mkdir(parents=True, exist_ok=True)
    pending = iter(entries)

    async def worker():
        for role, k, ja, clip in pending:
            x = await render(role, k, ja, cache)
            save_audio(audio_path(clip), x)
            print(f'{clip}\t{len(x)/SR:.3f}', flush=True)
    await asyncio.gather(worker(), worker())
    (OUT / 'voice_index.txt').write_text(index_text(entries), encoding='utf-8', newline='\n')


if __name__ == '__main__':
    p = argparse.ArgumentParser(description=__doc__)
    p.add_argument('--cache', type=Path)
    p.add_argument('--check', action='store_true')
    args = p.parse_args()
    entries = list(rows(HERE / 'voice_lines.tsv'))
    if not args.check:
        with tempfile.TemporaryDirectory() as tmp:
            asyncio.run(build(entries, args.cache or Path(tmp)))
    check(entries)
