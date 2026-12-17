"""
村民模型的衣服遮罩（VillagerLooks 換衣服顏色用）。

用法：
    python villager_clothes_masks.py

輸出 Assets/_Project/Resources/VillagerLooks/<模型>_Clothes.png（1024 × 1024 灰階，白 = 衣服、黑 = 不換）。
做法（只讀模型和貼圖，不改它們）：
- 從 FBX 讀網格的 UV 和骨架權重：頭、脖子、手指、腳、腳趾的權重多的地方不是衣服，身體、手臂、腿上的是
- 一塊 UV 島（共用 UV 點的多邊形）整塊一起決定，一塊布不會換一半留斑點：
  - 皮膚的島不換：皮膚的顏色從臉（頭的骨頭、亮的像素）取樣；大部分像素跟它很像、整塊平均也接近臉的算皮膚
    （只看像素的話，跟皮膚同色系但暗一截的棕色布會被當成有陰影的皮膚，留下一塊塊沒換到的）
  - 白布、米色（圍裙、內衣領）、很淺的布不換
  - 男村民（四種配色的貼圖）：四張貼圖幾乎一樣的島（腰帶、草鞋的繩子）不換
- 島外面的空白照最近的島補（mipmap 時邊緣才不會混到別的顏色）
需要 numpy、Pillow、scipy。
"""
import os
import struct
import zlib

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Project", "Models", "JapaneseVillage"))
OUT = os.path.normpath(os.path.join(HERE, "..", "..", "Assets", "_Project", "Resources", "VillagerLooks"))
N = 1024
SS = 2  # 畫多邊形時超取樣
SKIN_NEAR = 0.15  # 島的平均顏色離臉的平均顏色多近才算皮膚（RGB 0–1 的距離）
KEEP_BONES = ("Head", "Neck", "Hand", "Thumb", "Index", "Middle", "Ring", "Pinky", "Foot", "Toe", "Eye", "Jaw")


# ---------------------------------------------------------------- 二進位 FBX

class Node:
    def __init__(self, name, props, children):
        self.name, self.props, self.children = name, props, children

    def find(self, name):
        return [c for c in self.children if c.name == name]


def parse_fbx(path):
    data = open(path, "rb").read()
    assert data.startswith(b"Kaydara FBX Binary"), "只支援二進位 FBX"
    wide = struct.unpack_from("<I", data, 23)[0] >= 7500

    def read_node(off):
        if wide:
            end, nprops, _ = struct.unpack_from("<QQQ", data, off); off += 24
        else:
            end, nprops, _ = struct.unpack_from("<III", data, off); off += 12
        nlen = data[off]; off += 1
        if end == 0:
            return None, off
        name = data[off:off + nlen].decode("ascii", "replace"); off += nlen
        props = []
        for _ in range(nprops):
            t = chr(data[off]); off += 1
            if t == "Y": props.append(struct.unpack_from("<h", data, off)[0]); off += 2
            elif t == "C": props.append(data[off]); off += 1
            elif t == "I": props.append(struct.unpack_from("<i", data, off)[0]); off += 4
            elif t == "F": props.append(struct.unpack_from("<f", data, off)[0]); off += 4
            elif t == "D": props.append(struct.unpack_from("<d", data, off)[0]); off += 8
            elif t == "L": props.append(struct.unpack_from("<q", data, off)[0]); off += 8
            elif t in "fdlib":
                n, enc, clen = struct.unpack_from("<III", data, off); off += 12
                raw = data[off:off + clen]; off += clen
                if enc == 1: raw = zlib.decompress(raw)
                dt = {"f": "<f4", "d": "<f8", "l": "<i8", "i": "<i4", "b": "u1"}[t]
                props.append(np.frombuffer(raw, dtype=dt, count=n))
            elif t in "SR":
                n = struct.unpack_from("<I", data, off)[0]; off += 4
                b = data[off:off + n]; off += n
                props.append(b.decode("utf-8", "replace") if t == "S" else b)
            else:
                raise ValueError(f"bad prop type {t!r}")
        children = []
        while off < end:
            c, off = read_node(off)
            if c is None: break
            children.append(c)
        return Node(name, props, children), end

    off, top = 27, []
    while off < len(data) - 200:
        n, off2 = read_node(off)
        if n is None: break
        top.append(n); off = off2
    return Node("root", [], top)


def skinned_mesh(path):
    """第一個網格：頂點的「衣服權重」（衣服骨頭的權重 / 全部）、「頭的權重」、多邊形、UV"""
    root = parse_fbx(path)
    objs = root.find("Objects")[0]
    links = [(c.props[1], c.props[2]) for c in root.find("Connections")[0].children if c.props and c.props[0] == "OO"]
    names = {m.props[0]: str(m.props[1]).split("\x00")[0] for m in objs.find("Model")}
    g = objs.find("Geometry")[0]
    nv = len(g.find("Vertices")[0].props[0]) // 3
    pvi = np.array(g.find("PolygonVertexIndex")[0].props[0])
    uvl = g.find("LayerElementUV")[0]
    uv = np.array(uvl.find("UV")[0].props[0]).reshape(-1, 2)
    uvi = np.array(uvl.find("UVIndex")[0].props[0])
    clusters = {d.props[0]: d for d in objs.find("Deformer") if d.find("Indexes") and d.find("Weights")}
    parent = {}
    bone_of = {}
    for ch, pa in links:
        parent.setdefault(ch, []).append(pa)
        if pa in clusters and ch in names: bone_of[pa] = names[ch].split(":")[-1]
    clothes = np.zeros(nv); head = np.zeros(nv); total = np.zeros(nv)
    for cid, d in clusters.items():
        if not any(geo == g.props[0] for skin in parent.get(cid, []) for geo in parent.get(skin, [])): continue
        idx = np.array(d.find("Indexes")[0].props[0]); w = np.array(d.find("Weights")[0].props[0])
        bone = bone_of.get(cid, "")
        total[idx] += w
        if not any(k in bone for k in KEEP_BONES): clothes[idx] += w
        if "Head" in bone: head[idx] += w
    clothes = np.where(total > 0, clothes / np.maximum(total, 1e-6), 0.0)
    head = np.where(total > 0, head / np.maximum(total, 1e-6), 0.0)
    polys, start = [], 0
    for k in range(len(pvi)):
        if pvi[k] < 0:
            polys.append((start, k + 1)); start = k + 1
    verts = [np.array([v if v >= 0 else ~v for v in pvi[a:b]]) for a, b in polys]
    return clothes, head, polys, verts, uv, uvi


# ---------------------------------------------------------------- UV 島

def rasterize(path):
    clothes, head, polys, verts, uv, uvi = skinned_mesh(path)
    par = list(range(len(uv)))

    def find(x):
        while par[x] != x:
            par[x] = par[par[x]]; x = par[x]
        return x
    for a, b in polys:
        r0 = find(int(uvi[a]))
        for i in uvi[a + 1:b]:
            ri = find(int(i))
            if ri != r0: par[ri] = r0
    _, island = np.unique([find(int(uvi[a])) for a, b in polys], return_inverse=True)
    labels = Image.new("I", (N, N), -1)
    cl = Image.new("L", (N * SS, N * SS), 0)
    hd = Image.new("L", (N * SS, N * SS), 0)
    dl, dc, dh = ImageDraw.Draw(labels), ImageDraw.Draw(cl), ImageDraw.Draw(hd)
    for pi, (a, b) in enumerate(polys):
        pts = uv[uvi[a:b]]
        dl.polygon([(float(u) * N, (1 - float(v)) * N) for u, v in pts], fill=int(island[pi]))
        big = [(float(u) * N * SS, (1 - float(v)) * N * SS) for u, v in pts]
        dc.polygon(big, fill=int(round(255 * clothes[verts[pi]].mean())))
        dh.polygon(big, fill=int(round(255 * head[verts[pi]].mean())))
    f = lambda im: np.asarray(im.resize((N, N), Image.BOX), np.float32) / 255
    return np.asarray(labels, np.int64), int(island.max()) + 1, f(cl), f(hd)


def texture(name):
    return np.asarray(Image.open(os.path.join(MODELS, name)).convert("RGB").resize((N, N), Image.LANCZOS), np.float32) / 255


def per_island(x, labels, n):
    sel = labels >= 0
    return np.bincount(labels[sel], weights=x[sel], minlength=n) / np.maximum(np.bincount(labels[sel], minlength=n), 1)


def make(out_name, fbx, tex, variants=()):
    labels, n, clothes, head = rasterize(os.path.join(MODELS, fbx))
    t = texture(tex)
    mx, mn = t.max(-1), t.min(-1)
    sat = (mx - mn) / np.maximum(mx, 1e-6)
    lum = t @ np.array([0.299, 0.587, 0.114], np.float32)
    # 皮膚的顏色：臉（頭的骨頭）裡亮的像素（暗的是頭髮、眉毛）
    face = (head > 0.9) & (labels >= 0) & (mx > 0.45)
    mu = t[face].mean(0)
    ci = np.linalg.inv(np.cov(t[face].T) + np.eye(3) * 1e-4)
    d = t - mu
    skin = (np.sqrt(np.einsum("...i,ij,...j->...", d, ci, d)) < 2.5).astype(np.float32)
    white = ((mx > 0.66) & (sat < 0.24)).astype(np.float32)
    # 皮膚的島：大部分像素像皮膚，而且整塊平均的顏色也接近臉（棕色的布暗一截，像素一顆一顆比會被當成有陰影的皮膚）
    mean = np.stack([per_island(t[..., c], labels, n) for c in range(3)], -1)
    is_skin = (per_island(skin, labels, n) >= 0.45) & (np.linalg.norm(mean - mu, axis=-1) < SKIN_NEAR)
    keep = (per_island(clothes, labels, n) > 0.5) & ~is_skin \
        & (per_island(white, labels, n) < 0.45) & (per_island(lum, labels, n) < 0.5)
    if variants:
        vt = [texture(v) for v in variants]
        diff = np.min([np.abs(vt[0] - o).sum(-1) for o in vt[1:]], axis=0)
        keep &= per_island(diff, labels, n) > 0.035
    mask = np.where(labels >= 0, keep[np.maximum(labels, 0)], False).astype(np.float32)
    _, (iy, ix) = ndimage.distance_transform_edt(labels < 0, return_indices=True)
    mask = mask[iy, ix]
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, out_name + "_Clothes.png")
    Image.fromarray((mask * 255).astype(np.uint8)).save(path, optimize=True)
    print(f"{path}: {n} islands, {keep.sum()} clothes, {mask.mean() * 100:.0f}% of the texture")


def main():
    make("T_JV_VillagerWoman", "VillagerWoman/VillagerWoman.fbx", "VillagerWoman/T_JV_VillagerWoman_Base.png")
    make("T_JV_ErrandBoy", "ErrandBoy/ErrandBoy.fbx", "ErrandBoy/T_JV_ErrandBoy_Base.png")
    make("T_JV_Villager", "Villager/Villager_Peasant.fbx", "Villager/T_JV_Villager_Base_Brown.png",
         [f"Villager/T_JV_Villager_Base_{c}.png" for c in ("Brown", "Grey", "Indigo", "Olive")])


if __name__ == "__main__":
    main()
