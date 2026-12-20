"""종이 단서 18장을 낡은 활자·손글씨로 다시 굽는다 (clue_fonts.py 참고, 2026-12-20부터). Run: python3 build_p2_papers_pixel.py [outdir]"""
import os, sys, runpy
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import clue_fonts
clue_fonts.install()
out = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2"))
# 매뉴얼 R·SX·PR-20은 build_p2_clues_v3.py가 최신이라 마지막에 굽는다
for s in ("build_p2_papers.py", "build_p2_manual_e07.py", "build_p2_clues_v3.py"):
    sys.argv = [s, out]
    runpy.run_path(os.path.join(HERE, s), run_name="__main__")
