# HOUSTON · P1 조종실 플레이 가이드

Unity Hub에서 `Assets`, `Packages`, `ProjectSettings`가 함께 있는 **HOUSTON** 폴더를 연다. Unity **6000.6.0f1**에서 `Assets/_Project/Scenes/P1_Cockpit.unity`를 열고 **Play**를 누르면 잔해 조사부터 시작한다. 모델의 색과 재질을 받으려면 Git LFS 파일까지 내려받은 프로젝트가 필요하다. 공용 기준은 [main 3b6027f](https://github.com/5undura/HOUSTON/tree/3b6027f8135550fe055468ac6afffc6092457580)이다.

1. **마우스**로 조종석을 둘러본다. 커서가 보이면 Game 탭을 클릭한다. **Esc**로 일시정지 메뉴를 열면 마우스 감도를 조절할 수 있다.
2. 화면 중앙의 점을 항법, 외부 카메라, 시스템 PC, 수리 패널 중 하나에 맞춘다. 하단에 장치 이름이 뜨면 **E 또는 좌클릭**으로 시점을 고정한다. 이때는 버튼이 눌리지 않는다.
3. 시점이 고정되면 커서로 버튼이나 입력칸을 **좌클릭**한다. 정밀 탐사 때는 SCAN을 길게 누른다. **우클릭**하면 그 방향에서 다시 자유롭게 둘러볼 수 있다. 숫자 키로는 시점이 바뀌지 않는다.

첫 관측은 외부 카메라 패널에서 잔해를 촬영한 뒤, 항법 패널로 돌아가 관제가 알려 준 구역을 좌표 입력칸에 입력한다. 초록 항법등은 이동 가능, 노랑은 이동 중, 빨강은 조종 잠금을 뜻한다.

`Assets/_Project/Data/P1/P1_Demo.asset`을 선택하면 시연 설정을 바꿀 수 있다. 변경은 다음 Play부터 적용된다. 완성 씬의 `P1 Mission > Profile`에 이 에셋이 연결되어 있다.

| 팀에서 결정할 내용 | 프로필 항목과 기본 동작 |
|---|---|
| R3 분기 | Yellow Starts Open, Black Starts In B, Red Fault Lamp. 기본은 노랑 연결·검정 F·주황등이다. |
| 8×8 위험·실수 처리 | 기본 배치는 (6,2) → (5,2)다. Shift Upper Belt Rock을 켜면 (7,7) → (8,7) 배치로 바뀌어 다른 경로로 통과한다. Reset Belt On Collision을 켜면 진입점에서 재시도한다. |
| A 정전·표류 | Outage After First Scan의 기본값은 켜짐이다. Drift To D5 Instead Of D4로 등급 제출 후 도착점을 바꾼다. |
| 행성 DB·궤도 | 세 행성의 센서값, Visit Ke447d, Approach Kms, Boundary Gravity Uses Class II, Use Planet A For Refuel을 P2 표와 함께 정한다. |
| PR-20·엔딩 | Initial Life/Nav/Comm, Countdown Seconds, Restart Window Seconds로 초기 부하와 동기화 시간을 조정한다. ENG는 PR-20에 따라 6으로 고정한다. Restrict Contact Loss To Final Burn을 켜면 엔딩 03 접수가 SEQ 07부터 열린다. |

**두 사람의 확인 절차**. P2가 레버 준비를 음성으로 알리면 P1이 PC의 **P2 LEVER READY**를 누르고 카운트다운을 소리 내어 읽는다. GO에 P1은 재시작, P2는 레버를 누른다. P1의 GO를 놓치면 다시 준비 확인을 누른다. P2 사망을 음성으로 확인했으면 P1은 **SIGNAL LOST? → END MISSION**을 누른다. 첫 번째로 성립한 엔딩이 유지된다. 두 프로그램은 각각 로컬에서 판정하므로 사람 둘의 실제 타이밍은 팀 플레이테스트에서 확인한다.

**기본 회차 자동 점검**은 기본 프로필로 `HOUSTON > P1 > Run cockpit play check`를 실행한다. 이 메뉴는 플레이 씬을 열어 실제 모델 버튼과 화면 이벤트로 SEQ 01부터 귀환하고, 새 회차에서 과부하와 관제 신호 상실도 재현한다. 성공하면 Console에 `P1 COCKPIT PLAY CHECK PASSED`가 표시된다.

## 다른 씬에 직접 연결할 때

1. 이 폴더의 런타임 C# 파일 **7개**를 Unity 프로젝트의 `Assets/_Project/Scripts/P1/Seq02_07/`에 넣는다. 기존 버전을 가져온 적이 있다면 같은 위치에서 갱신해 컴포넌트 참조를 유지한다. SEQ 01 스크립트는 공용 프로젝트에 있는 것을 사용한다.
2. 포함된 `T_P1_WreckObservation_01.png`를 텍스처로 가져와 기존 `P1ExternalCamera > Up Photo`에 연결한다. 주황 띠 두 줄, 삼각 패널 세 장, 고리 안테나를 확인할 수 있는 관측용 이미지다. 다른 방향의 사진과 `Expected Sector = C-2`는 기존 설정을 사용한다.
3. 항상 활성인 오브젝트에 `P1Mission`과 `P1SurveyCamera`를 붙인다. `P1Mission.Location`에는 기존 `P1LocationConfirm`을 연결한다. 위치 확인 완료를 자동으로 감지한다. `P1MissionState`와 `P1Scenario`는 코드에서 생성한다.
4. `P1SurveyCamera`의 **Mission**, **Original Camera**, **Photo Display**, **Direction Text**, **Feedback Text**를 연결한다. 마지막 세 슬롯은 기존 외부 카메라와 동일한 UI를 사용한다. 여섯 카메라 버튼의 기존 이벤트 대상을 이 컴포넌트의 같은 이름 함수로 교체한다. 위치 확인 컴포넌트의 **External Camera**는 기존 카메라를 가리킨다.
5. 조작할 부품과 World Space Canvas는 해당 패널 루트 아래에 둔다. 루트 이름과 시점 연결은 [SEQ 01 설정](../Seq01/README.md)을 참고한다. 3D 버튼은 비트리거 Collider와 `P1WorldButton.On Pressed`, uGUI 버튼은 `On Click()`에 아래 함수를 연결한다. World Space Canvas의 Event Camera는 플레이어 카메라로 지정하고 표시 전용 그래픽의 Raycast Target을 끈다.

### 화면과 조작

| 공용 모델 또는 UI | 슬롯 / 함수 |
|---|---|
| 항법 `Screen_Coord`, `Screen_Radar`, `Light_Status` | `Position Text`(기존 좌표 텍스트 공유), `Flight Text`, `Flight Lamp`. 이동 중 노랑, 조종 가능 초록, 잠금 빨강. SEQ 03에는 은하 구역과 소행성대 내부 좌표가 함께 나온다. |
| `Button_N/E/S/W` | `P1Mission.MoveNorth/East/South/West()` |
| `Button_Up/Right/Down/Left`, `Button_Shoot`, `Button_Delete` | `P1SurveyCamera.AimUp/Right/Down/Left()`, `CapturePhoto()`, `DeletePhoto()` |
| `Button_Scan`, `Screen_ScanData` | `P1Mission.ScanPlanet()`, `Sample Text`. 행성 촬영은 A 오른쪽, B 아래에서 한다. 촬영 방향별 사용자 텍스처가 없으면 코드가 관측 영상을 만든다. 공용 `UI_P2_Planet_KE442b_01`, `UI_P2_Planet_KE447c_01`도 해당 슬롯에 지정할 수 있다. B의 두 후보는 외형이 같다. |
| PC 오류 모니터·키패드·재시작 | `System Text`, SEQ 01과 **별도의** 단일 행 `Code Input`, 숫자 키 `TypeKey(string)`, C는 `ClearInput()`, E는 `SubmitCode()`, `Button_Restart`는 `RestartSystem()`. 오류·상태 터치 영역은 `ReadError()`, `CheckStatus()`. 키보드 Enter는 자동 연결된다. 행성 ID 전체를 받을 수 있도록 최소 7자를 허용한다. |
| 수리판 `Screen_Power`, 표시등 | `Repair Text`, `Repair Lamp`(Renderer). MCU 화면에 전선 색과 단자 문자·번호, MAIN 상태, 퓨즈 상태가 함께 나온다. 다른 패널에서도 마지막 결과를 보려면 `Feedback Text`를 연결한다. |
| 수리판 왼쪽과 오른쪽 단자 | 왼쪽 `Terminal_L_01~06` → `SelectWire(1~6)`. CUT 영역 → `CutWire()`. 오른쪽 `Terminal_1~6` → `ConnectTerminal(1~6)`. 역할 순서는 **빨강·파랑·노랑·주황·흰색·검정**, 오른쪽 표기는 **1=A, 2=B, 3=C, 4=D, 5=E, 6=F**다. |
| `Switch_01~03`, `Fuse_01~02` | `ToggleSwitch(번호)`, `ReplaceFuse(번호)`. 1번 스위치가 SW-MAIN, 2번은 SEQ 07에서 부하 조정 방향(OFF 내림 / ON 올림)이다. |
| `Slider_01~04`, `Knob_01~03` | 클릭식은 `StepSlider(번호)`와 `TurnKnob(번호)`. 슬라이더 순서는 LIFE, NAV, COMM, ENG. 노브는 앞 세 회로의 값을 한 칸씩 조절한다. 두 조작은 같은 회로 값을 공유한다. |
| COMMIT와 관제 준비 확인 | `CommitPower()`, `ConfirmUplink()`. 별도 버튼을 추가하지 않아도 SEQ 07에는 빈 PC 입력칸에서 E를 한 번 누르면 COMMIT, 다시 누르면 관제 준비 확인이 된다. 관제 레버는 P2가 조작한다. |

**실제 부품을 움직이려면** `P1RepairPart`에서 Mission, Kind, Number를 설정한다. 스위치·노브는 Moving Mesh와 로컬 회전축, 슬라이더는 Moving Mesh와 로컬 이동축·Travel을 지정한다. UI Slider를 연결하면 정수 0~10 범위로 드래그할 수 있고 마우스를 놓을 때 한 번 판정한다. 동일 손잡이에 클릭식 입력을 중복 등록하지 않는다.

**R3에 필요한 두 추가 전선**은 왼쪽 4번 단자를 5·6번 행에 복제해 사용한다. 완성 씬에는 여섯 케이블이 연결되어 있다. 다른 씬에서는 흰색·검은색 LineRenderer를 하나씩 만들어 각각 Kind=Wire, Number=5/6, Cable, Wire Start, Terminals 여섯 개(A~F 순서)를 연결한다. 노란 전선도 단자가 바뀌므로 같은 방식으로 연결하고 원래 몸통 Renderer는 Indicator에 넣는다. 선을 끊어도 왼쪽 선택 단자와 Collider는 유지한다. 기존 씬에서 Terminals가 4칸으로 직렬화되어 있으면 Inspector에서 6칸으로 늘린다. 오른쪽 숫자 라벨 옆에 A~F를 병기하면 P2 매뉴얼을 그대로 읽어 줄 수 있다.

## 두 사람이 함께 확인할 기본 회차

| 단계 | P1에서 일어나는 일 | P2가 보고 안내할 내용 |
|---|---|---|
| 01 · 잔해 | 위쪽 관측 사진에서 선체 외형을 설명한다. | 도면 HX-04 MARLOW, 마지막 수신 2051년 A-2. 2071년까지 10년당 동쪽 한 칸을 적용하면 **C-2**다. |
| 02 · 수리 | PC 오류 확인 → NAV BUS에 대응하는 매뉴얼 번호 **3** 입력 → SW-MAIN OFF. 기본값은 노랑 B에 연결, 검정 F, 빨강 D, 표시등 주황이다. | R3에 따라 **흰색 절단 → 검정 건너뜀 → 노랑을 E(5)에 연결 → F2 교체 → SW-MAIN ON → PC 재시작**. 노랑이 처음부터 끊겼으면 파랑을 절단하고, 검정이 B에 있으면 추가 절단한다. 빨간 표시등이면 F1이다. 잘못된 조작은 배선을 바꾸지 않는다. |
| 03 · A 항로 | 은하 구역 C-2에서 8×8 소행성대 내부 (1,1)에 진입한다. (8,8)에 닿으면 은하 지도 **E-4**의 KE-442에 도착한다. | 2051년 지도에서 S→G를 읽고 현재 레이더와 대조한다. 시연에서는 불안정했던 (6,2)의 암석이 (5,2)로 이동했다. 기본 통과 예시는 **동 7회 → 북 7회**다. |
| 04 · A 탐사 | 오른쪽 사진·센서 스캔. 첫 스캔에서 자료를 저장한 뒤 POWER LOST가 발생한다. PC에서 오류 확인 → 재시작으로 복구한다. | A의 시연 측정값은 **0.72 g / −38 °C / 0.30 atm**. 화이트보드의 세 거주 조건 중 중력만 충족해 **C**다. PC에 C 또는 숫자 **3** 입력. 등급 승인 후 D-4로 이탈한다. |
| 05 · 항로 보정 | D-4에서 E-4로 바로 가면 잔해 경고와 함께 정지한다. 두 구역 사이의 통로 양방향이 막혀 있다. | **북 D-5 → 동 E-5 → 동 F-5**. B는 F-5의 KE-447이다. |
| 06 · B 식별과 귀환 궤도 | 아래쪽 사진에서 녹청색 행성·고리·위성 둘을 확인하고, 스캔 수치와 접근 속도를 전한다. PC에서 **행성 ID → 고도(km) → 분사 시간(초) → 방위(도)** 순서로 한 항목씩 확인한다. 오답은 해당 항목에서 다시 입력한다. | 기본 관측은 **2.10 g / 12 °C / 2.40 atm / 12 km/s**. 아래 시연 DB에서 **KE-447C**를 식별한다. 질량 III·속도 10~14의 표 값은 **3200 km / 18초**. 거주 등급 C의 무보급 보정 +2초, F-5 → 지구 B-1 방위 225°. 숫자 키패드 입력은 **4473 → 3200 → 20 → 225**다. |
| 07 · 전력·동시 재시작 | 오류 확인 후 시작 부하는 **LIFE 8 / NAV 7 / COMM 3 / ENG 6**, 합계 24다. SW2 OFF로 LIFE와 NAV를 각각 두 칸 내린다. | PR-20의 목표는 **LIFE 6 / NAV 5 / COMM 3 / ENG 6**, 합계 20. P1이 COMMIT하고 P2와 레버 준비를 음성 확인한다. 준비 확인 버튼으로 3·2·1 시작 → GO 중 P1 재시작과 P2 레버 조작 → P1은 지구 B-1 도착. |

### 전력 규칙과 엔딩

- 버스 용량은 20, 회로별 범위는 0~10이다. 합계가 **이미 20을 넘을 때 부하를 올리는 행위**, 또는 **분사 중 ENG 변경 시도**가 PR-20 위반이다. 위반한 값은 반영되지 않고 세 번째 위반에서 엔딩 02가 발생한다. 불완전 배분의 COMMIT은 거절된다.
- 최종 조건은 합계 20, LIFE ≥ 6, ENG = 6, COMM ≥ 3, NAV ≥ COMM + 2다. COMMIT 후에는 배분이 잠긴다. 3초 전 재시작하거나 2초의 GO 구간을 놓치면 준비를 다시 확인할 수 있다. 성공하면 엔딩 01이다.
- P2의 공용 감염 코드는 P2 로컬에서 수치를 관리한다. P2 담당자가 관제 중단을 확정했을 때 P1의 **관제 신호 상실 확인** 버튼에서 `ReportControlLost()`를 호출하면 SEQ 02 이후 엔딩 03이 된다. 두 빌드 사이의 레버·감염 결과 전달은 팀의 음성 규칙을 따른다. 엔딩 연출은 `On Returned / On Overload / On Contact Lost`에 연결한다.

## 시연용 결정과 P2에 전달할 값

- **시연 DB**. 공용 그래픽은 행성 후보·거주 조건·궤도 계산표를 제공한다. 각 후보의 수치가 그려질 상세 칸은 비어 있다. 따라서 KE-442B는 위의 A 수치, KE-447C는 위의 B 기본 수치, **KE-447D는 1.24 g / −12 °C / 1.10 atm**로 설정했다. 이 세 행을 P2가 조회할 자료에도 넣어야 한다. `P1_Demo.asset > Settings`에서 수치와 접근 속도, B 후보를 바꿀 수 있다. 속도는 양수, B 중력은 궤도표 범위인 0.5 g 이상을 사용한다.
- **궤도 경계와 보급**. 시연에서는 1.5 g 경계는 질량 III, 3.0 g은 III로 판정한다. 무보급 +2초는 마지막 보급 기회인 B의 등급 C/D에 적용한다. D 시나리오에서는 같은 사진에 **4474 → 1400 → 11 → 225**가 된다. PC는 행성 ID 원문도 받는다. 4473·4474는 숫자 키패드용 표기다.
- **장치 연결 가정**. C-07 오류 → R3 조회, 흰색·검정의 추가 위치, 소행성 한 칸 이동, 첫 A 스캔 시 정전 및 로컬 복구, 시작 부하 24의 세부 배분, GO 2초와 수동 관제 중단 확인은 팀 검토용 기본 동작이다. Inspector에서 수리 초기 조건(노랑 단선·검정 B·경고등 빨강)을 바꾸면 R3 분기와 퓨즈 판정이 함께 바뀐다. 검정이 B인데 노랑도 연결 상태면 노랑은 F에서 시작한다.

[관제 차트·행성·궤도·전력 화면](https://github.com/5undura/HOUSTON/blob/3b6027f/ArtSource/P2/_tools/build_p2_screens.py) · [R3 매뉴얼](https://github.com/5undura/HOUSTON/blob/3b6027f/ArtSource/P2/_tools/build_p2_manuals.py) · [화이트보드](https://github.com/5undura/HOUSTON/blob/3b6027f/ArtSource/P2/_tools/build_p2_whiteboard_memo.py) · [PR-20 및 잔해 도면](https://github.com/5undura/HOUSTON/blob/3b6027f/ArtSource/P2/_tools/build_p2_papers.py) · [P1 수리판 모델](https://github.com/5undura/HOUSTON/blob/3b6027f/ArtSource/P1/_tools/build_p1_repair.py)
