"""종이 단서 18장을 도트 화풍으로 다시 굽는다 (pixel_style.py 참고). Run: python3 build_p2_papers_pixel.py [outdir]"""
import os, sys, runpy
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import pixel_style
pixel_style.install()
out = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/Textures/P2"))
for s in ("build_p2_papers.py", "build_p2_manuals.py", "build_p2_manual_e07.py"):
    sys.argv = [s, out]
    runpy.run_path(os.path.join(HERE, s), run_name="__main__")
