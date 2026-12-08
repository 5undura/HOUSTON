"""도트 그림 느낌 텍스처 → PS1 느낌 (2026-12-09 시험).
PS1 텍스처는 '깨끗한 도트'가 아니라 사진·그림을 작게 줄여 넣은 것: 경계가 뭉개지고, 얼룩·잡티가 많고, 색 단계가 적어 디더 무늬가 보인다.
1) 4배로 부드럽게 키워 도트 계단을 없애고  2) 얼룩·녹물 흐름·긁힘·사진 잡티를 얹고
3) 256 해상도로 다시 줄인 뒤  4) 15비트 색(채널당 32단계) + 4x4 디더.  필터는 계속 Point.
Run: python3 psxify_textures.py --batch   (원본은 ArtSource/Common/_build/tex_pixel_orig/ 에 보관, 다시 돌리면 원본에서 새로 만듦)
     python3 psxify_textures.py <in.png> <out.png>
"""
import sys, math, os, re, glob, shutil
import numpy as np
from PIL import Image, ImageFilter

BAYER = (np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], float) / 16.0 - 0.47)


def fbm(h, w, seed, octaves=5, base=4):
    rng = np.random.default_rng(seed); out = np.zeros((h, w)); amp = 1; tot = 0
    for o in range(octaves):
        n = base * 2 ** o
        g = rng.standard_normal((n + 1, n + 1))
        img = Image.fromarray(((g - g.min()) / (np.ptp(g) + 1e-9) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC)
        out += amp * (np.asarray(img, float) / 255 - 0.5); tot += amp; amp *= 0.55
    return out / tot


def warp(rgb, seed, amount):
    """얼룩 경계가 네모 칸으로 남지 않게 좌표를 잔잔한 노이즈로 비튼다 (amount = 픽셀)."""
    h, w = rgb.shape[:2]
    dx = fbm(h, w, seed + 11, 4, 6) * amount * 2; dy = fbm(h, w, seed + 12, 4, 6) * amount * 2
    yy, xx = np.mgrid[0:h, 0:w]
    sx = np.clip((xx + dx).round().astype(int), 0, w - 1); sy = np.clip((yy + dy).round().astype(int), 0, h - 1)
    return rgb[sy, sx]


def psxify(src, size=None, seed=1, grime=1.0, soft=0.0, detail=1.0, wobble=0.0):
    """size = (가로, 세로) 결과 크기. 없으면 원본의 2배(64 이하면 4배), 최대 512."""
    im = src.convert("RGBA")
    w0, h0 = im.size
    if size is None:
        k = 4 if max(w0, h0) <= 64 else 2
        sw, sh = min(512, w0 * k), min(512, h0 * k)
    else:
        sw, sh = size
    alpha = im.getchannel("A")
    w, h = sw * 2, sh * 2
    k = w / w0
    # soft: 원본 한 칸(texel) 대비 흐림 정도. 0이면 예전 방식, 0.5 정도면 도트 계단이 사라지고 선·리벳은 남는다.
    rgb = np.asarray(im.convert("RGB").resize((w, h), Image.LANCZOS).filter(ImageFilter.GaussianBlur(max(1.0 + 0.2 * (k > 6), soft * k))), float)
    if wobble: rgb = warp(rgb, seed, wobble * k)
    rng = np.random.default_rng(seed)
    lum = rgb.mean(axis=2, keepdims=True)
    blot = fbm(h, w, seed, 5, 3)[..., None]
    fine = fbm(h, w, seed + 1, 4, int(24 * detail))[..., None]
    grain = rng.standard_normal((h, w, 1))
    micro = fbm(h, w, seed + 2, 3, int(96 * detail))[..., None] if detail > 1 else 0
    rgb = rgb * (1 + 0.32 * grime * blot) + 16 * grime * fine + 10 * grime * (detail - 1) * micro + 6 * grime * grain
    streak = np.asarray(Image.fromarray((rng.random((8, w)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), float)[..., None] / 255
    rgb *= 1 - 0.12 * grime * np.clip(streak - 0.55, 0, 1) * 2
    for _ in range(int(40 * grime * (w * h) / (512 * 512))):
        x0, y0 = rng.integers(0, w), rng.integers(0, h); ang = rng.uniform(0, math.pi); L = rng.integers(6, 40)
        for t in range(L):
            x, y = int(x0 + t * math.cos(ang)), int(y0 + t * math.sin(ang))
            if 0 <= x < w and 0 <= y < h: rgb[y, x] = rgb[y, x] * 0.8 + lum[y, x] * 0.2 + 22
    g = rgb.mean(axis=2, keepdims=True); rgb = g + (rgb - g) * 0.85
    rgb = (rgb - 128) * 0.94 + 125
    small = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8)).resize((sw, sh), Image.BILINEAR)
    a = np.asarray(small, float)
    yy, xx = np.mgrid[0:sh, 0:sw]
    a = a + BAYER[yy % 4, xx % 4][..., None] * 8           # 15비트(8단계 간격) 디더
    a = np.floor(np.clip(a, 0, 255) / 8) * 8 + 4
    out = Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert("RGBA")
    out.putalpha(alpha.resize((sw, sh), Image.NEAREST))
    return out


EXCLUDE = re.compile(r"Clue|Manual|VesselPlan|Whiteboard|Memo|Papers|CrewManifest|MedicalRecord|Blueprint|Screen|Wreck|Test|KnobDial|Glass|PaperSheet|Photo|RecordFolder|WarningPoster|Quarantine|IDBadge|StickyNote")


def grime_for(name):
    if name.startswith("T_P1_"): return 1.0                  # 고장 난 탐사선: 녹·때 많이
    if re.search(r"Decal|CRT|Monitor|Keyboard|Lamp|Mug|MedBottle", name): return 0.5
    return 0.75


def batch(tex_root, backup_root):
    """Textures 아래 모델 텍스처(256 이하, 단서·화면·사진 제외)를 모두 변환. 원본은 backup_root에 (이미 있으면 그걸 원본으로 다시 씀)."""
    done = []
    for path in sorted(glob.glob(os.path.join(tex_root, "**", "*.png"), recursive=True)):
        name = os.path.basename(path)
        rel = os.path.relpath(path, tex_root)
        bak = os.path.join(backup_root, rel)
        src_path = bak if os.path.exists(bak) else path
        src = Image.open(src_path)
        if EXCLUDE.search(name) or max(src.size) > 256: continue
        if not os.path.exists(bak):
            os.makedirs(os.path.dirname(bak), exist_ok=True); shutil.copy2(path, bak)
        if name.startswith("T_P1_"):
            # P1 원본은 128 아틀라스라 3m 벽에 32칸 정도만 깔려 도트가 크게 보임 → 512로 4배, 계단 흐리고 잔 무늬 추가
            out = psxify(src, size=(512, 512), seed=abs(hash(name)) % 10000, grime=grime_for(name), soft=0.45, detail=1.8, wobble=1.2)
        else:
            out = psxify(src, seed=abs(hash(name)) % 10000, grime=grime_for(name))
        out.save(path); done.append((rel, src.size, out.size))
    return done


if __name__ == "__main__":
    if sys.argv[1] == "--batch":
        here = os.path.dirname(os.path.abspath(__file__))
        repo = os.path.normpath(os.path.join(here, "../../.."))
        for rel, a, b in batch(os.path.join(repo, "Assets/_Project/Textures"), os.path.join(repo, "ArtSource/Common/_build/tex_pixel_orig")):
            print(rel, a, "->", b)
    else:
        src, dst = sys.argv[1], sys.argv[2]
        psxify(Image.open(src)).save(dst)
