"""실제 녹음 효과음으로 교체 (2026-12-09). Kenney CC0 팩(kenney.nl: Interface / Sci-fi / Impact Sounds)에서 골라
Assets/_Project/Resources/Audio/SFX_<이름>.wav 로 변환 (44.1kHz 모노, 음량 맞춤). 반복음은 끝과 처음을 겹쳐 이음매 없앰.
경보·알아들을 수 없는 방송·심박 삐 소리는 build_sfx.py(합성) 그대로.
Run: python3 build_sfx_kenney.py <압축 푼 kenney 폴더(interface-sounds, sci-fi-sounds, impact-sounds 가 들어 있는)>
"""
import os, sys, subprocess, wave
import numpy as np
SRC = sys.argv[1]
OUT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../../Assets/_Project/Resources/Audio"))
SR = 44100
MAP = {   # 게임 소리 → (팩, 파일들, 겹치는 시간(초), 크기, 반복)
    "Key":     [("interface-sounds", "tick_002", 0)],
    "Enter":   [("interface-sounds", "confirmation_001", 0)],
    "Error":   [("interface-sounds", "error_006", 0)],
    "Lever":   [("interface-sounds", "switch_006", 0), ("impact-sounds", "impactMetal_heavy_001", 0.12)],
    "Pill":    [("impact-sounds", "impactGlass_light_001", 0)],
    "Paper":   [("interface-sounds", "scratch_002", 0)],
    "Focus":   [("interface-sounds", "maximize_003", 0)],
    "Click":   [("interface-sounds", "click_002", 0)],
    "Press":   [("interface-sounds", "switch_002", 0)],
    "Swivel":  [("impact-sounds", "footstep_carpet_000", 0)],
    "Hum":     [("sci-fi-sounds", "computerNoise_000", 0)],
    "P1_Engine_Loop": [("sci-fi-sounds", "spaceEngineLow_000", 0)],
}
LOOPS = {"Hum", "P1_Engine_Loop"}
PEAK = {"Hum": 0.6, "P1_Engine_Loop": 0.75, "Focus": 0.5, "Swivel": 0.6}


def load(pack, name):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", os.path.join(SRC, pack, "Audio", name + ".ogg"),
                          "-f", "s16le", "-ac", "1", "-ar", str(SR), "-"], capture_output=True, check=True).stdout
    return np.frombuffer(raw, "<i2").astype(float) / 32768


for key, parts in MAP.items():
    y = np.zeros(1)
    for pack, name, at in parts:
        x = load(pack, name); o = int(at * SR)
        if len(y) < o + len(x): y = np.concatenate([y, np.zeros(o + len(x) - len(y))])
        y[o:o + len(x)] += x
    y -= y.mean()
    if key in LOOPS:
        c = int(SR * 0.5); w = np.linspace(0, 1, c)
        head, tail = y[:c].copy(), y[-c:]
        y = y[:-c]; y[:c] = head * w + tail * (1 - w)
    y = y / (np.abs(y).max() + 1e-9) * PEAK.get(key, 0.85)
    name = "SFX_" + key
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
        f.setnchannels(1); f.setsampwidth(2); f.setframerate(SR)
        f.writeframes((np.clip(y, -1, 1) * 32767).astype("<i2").tobytes())
    print(name, f"{len(y) / SR:.2f}s")
