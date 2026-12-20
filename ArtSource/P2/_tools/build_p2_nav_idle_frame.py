"""가운데 CRT 첫 화면 틀 UI_P2_Screen_NavInput_01 (448x232). 움직이는 것(탐지 원·별·파형·글자)은 P2NavIdle.cs가 그린다.
주의: build_p2_screens.py의 nav_input()은 옛 그림을 같은 이름으로 저장하므로, 그걸 돌렸으면 이 스크립트를 다시 돌린다.
build_p2_nav_codes_frame.py(NavInput_02)는 옛 그림에서 글자를 잘라 쓰므로 새 틀로는 다시 만들 수 없다 (02 PNG는 그대로 사용).
Run: python3 build_p2_nav_idle_frame.py [outdir]"""
import os, sys
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
from build_p2_screens import C, _header, GREEN, CYAN
out = sys.argv[1] if len(sys.argv) > 1 else os.path.normpath(os.path.join(HERE, "../../../Assets/_Project/UI/Screens"))
LN = (40, 120, 60)
s = C(448, 232, (5, 16, 9))
_header(s, "NAV ROUTE PLANNER", "B-07")
s.rect(133, 17, 441, 99, (2, 6, 3)); s.frame(132, 16, 442, 100, LN)        # 별
s.rect(132, 108, 352, 126, (2, 8, 4)); s.frame(132, 108, 352, 126, CYAN)   # 입력칸 (글자 146,111 그대로)
s.text(138, 114, ">", CYAN)
s.frame(358, 108, 442, 126, LN); s.text(400 - s.tw("ENTER") // 2, 115, "ENTER", GREEN)
s.rect(8, 152, 440, 194, (2, 6, 3)); s.frame(7, 151, 441, 195, LN)         # 신호 파형
s.crt(scan=0.86, vign=0.3); s.save(os.path.join(out, "UI_P2_Screen_NavInput_01.png")); print("saved")
