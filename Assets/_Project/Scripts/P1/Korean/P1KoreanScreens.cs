using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;

namespace Houston.P1
{
    /// <summary>
    /// P1 조종실 화면 글자를 한글 + 갈무리 모노11 폰트로 보여 준다.
    /// - 퍼즐 코드(P1MissionState 등)의 영어 원문은 그대로 둔다. 자동 점검(P1CockpitPlayCheck)이 영어 문구로 판정하기 때문.
    /// - 매 프레임 마지막(LateUpdate, 실행 순서 32000)에 화면에 표시된 글자만 한글로 바꾼다.
    /// - 좌표(C-2), 코드(SX6543, KE-447C), 숫자·단위, LIFE/NAV/COMM/ENG, SCAN/COMMIT 같은 버튼 이름은 P2 자료와 맞추려고 그대로 둔다.
    /// - 입력칸에 실제로 입력되는 글자는 바꾸지 않는다 (폰트만 바꿈).
    /// P1 씬(P1BasicControls가 있는 씬)이 열리면 스스로 붙는다. 다른 파일은 수정하지 않는다.
    /// 폰트: Resources/P1/Fonts/GalmuriMono11.ttf (SIL OFL 1.1, Lee Minseo)
    /// </summary>
    [DefaultExecutionOrder(32000)]
    public sealed class P1KoreanScreens : MonoBehaviour
    {
        const string FontPath = "P1/Fonts/GalmuriMono11";

        static TMP_FontAsset korean;

        readonly List<TMP_Text> texts = new List<TMP_Text>();
        readonly HashSet<TMP_Text> known = new HashSet<TMP_Text>();
        readonly HashSet<TMP_Text> inputTexts = new HashSet<TMP_Text>();
        readonly Dictionary<TMP_Text, string> lastWritten = new Dictionary<TMP_Text, string>();
        readonly Dictionary<string, string> cache = new Dictionary<string, string>();
        readonly Dictionary<TMP_Text, string> screens = new Dictionary<TMP_Text, string>();   // 실제 모니터 글자 → 모니터 이름
        float rescan;

        // ---------- 자동 부착 ----------

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Attach();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Attach();

        static void Attach()
        {
            var controls = FindAnyObjectByType<P1BasicControls>();
            if (!controls || controls.GetComponent<P1KoreanScreens>()) return;
            controls.gameObject.AddComponent<P1KoreanScreens>();
        }

        // ---------- 폰트 ----------

        internal static TMP_FontAsset KoreanFont()
        {
            if (korean) return korean;
            var src = Resources.Load<Font>(FontPath);
            if (!src)
            {
                Debug.LogWarning("[HOUSTON P1] 한글 폰트를 찾지 못했습니다: Resources/" + FontPath + ".ttf");
                return null;
            }
            korean = TMP_FontAsset.CreateFontAsset(src, 48, 6, GlyphRenderMode.SDFAA, 2048, 2048,
                                                   AtlasPopulationMode.Dynamic, true);
            if (korean) korean.name = "GalmuriMono11 (Runtime)";
            return korean;
        }

        // 한글은 획이 많아서 PSX 저해상도 화면에서 뭉개진다.
        // → 글자 번짐(underlay) 끄기, 획을 살짝 두껍게, 글자 크게.
        const float SizeBoost = 1.35f;
        const float FaceDilate = 0.12f;

        void SetFont(TMP_Text t)
        {
            var f = KoreanFont();
            if (!f || t.font == f) return;

            t.font = f;

            var m = t.fontMaterial;   // 이 글자 전용 재질
            if (m)
            {
                m.DisableKeyword(ShaderUtilities.Keyword_Underlay);
                if (m.HasProperty(ShaderUtilities.ID_FaceDilate)) m.SetFloat(ShaderUtilities.ID_FaceDilate, FaceDilate);
            }

            if (t.enableAutoSizing)
            {
                t.fontSizeMax *= SizeBoost;
                t.fontSizeMin = Mathf.Max(t.fontSizeMin, t.fontSizeMax * 0.45f);
            }
            else
            {
                // 칸을 넘치지 않게 자동 크기로 바꾸되, 원래보다 크게
                float baseSize = t.fontSize;
                t.enableAutoSizing = true;
                t.fontSizeMax = baseSize * SizeBoost;
                t.fontSizeMin = baseSize * 0.6f;
            }
            t.characterSpacing = 0f;
            t.lineSpacing = Mathf.Max(t.lineSpacing, 0f);

            // 카메라·항법 모니터 아래 안내 한 줄: 칸이 넓어서 더 키운다 (넘치면 자동으로 줄어듦)
            if (t.name == "FeedbackText") t.fontSizeMax *= 1.55f;

            string screen = P1KoreanLayout.ScreenOf(t);
            if (screen != null) { screens[t] = screen; P1KoreanLayout.Fit(t, screen); }
        }

        // ---------- 대상 찾기 ----------

        void Rescan()
        {
            foreach (var input in FindObjectsByType<TMP_InputField>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (input && input.textComponent) inputTexts.Add(input.textComponent);

            var scene = gameObject.scene;
            foreach (var t in FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!t || known.Contains(t)) continue;
                // P1 씬 오브젝트 + 실행 중 만든 화면(씬 밖으로 나간 오버레이 포함)
                if (t.gameObject.scene != scene && t.gameObject.scene.name != "DontDestroyOnLoad") continue;
                known.Add(t);
                if (t.GetComponentInParent<P1StationDisplay>(true)) continue;   // 안 보이는 보조 패널: 모니터가 이 영어 원문을 읽어 간다
                texts.Add(t);
                SetFont(t);
            }
        }

        void OnDestroy() => P1KoreanLayout.Clear();

        void LateUpdate()
        {
            rescan -= Time.unscaledDeltaTime;
            if (rescan <= 0f) { rescan = 0.5f; Rescan(); }

            for (int i = texts.Count - 1; i >= 0; i--)
            {
                var t = texts[i];
                if (!t) { texts.RemoveAt(i); continue; }
                if (inputTexts.Contains(t)) continue;           // 입력 중인 글자는 그대로

                string cur = t.text;
                if (string.IsNullOrEmpty(cur)) continue;
                if (lastWritten.TryGetValue(t, out var mine) && mine == cur) continue;   // 이미 바꾼 글자

                string ko = screens.TryGetValue(t, out var screen) ? P1KoreanLayout.Build(t, screen, cur, Translate) : Translate(cur);
                lastWritten[t] = ko;
                if (ko != cur) t.text = ko;
            }
        }

        // ---------- 번역 ----------

        static readonly Regex TagSplit = new Regex(@"(<[^>]+>)", RegexOptions.Compiled);

        string Translate(string s)
        {
            if (cache.TryGetValue(s, out var hit)) return hit;

            var sb = new StringBuilder(s.Length + 16);
            foreach (var part in TagSplit.Split(s))
            {
                if (part.Length == 0) continue;
                if (part[0] == '<' && part[part.Length - 1] == '>') { sb.Append(part); continue; }   // <size=160%> 같은 꾸밈 태그
                var lines = part.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                {
                    if (i > 0) sb.Append('\n');
                    sb.Append(Line(lines[i]));
                }
            }
            string result = sb.ToString().Replace("[DATA PENDING]", "[데이터 대기]");

            if (cache.Count > 3000) cache.Clear();   // 좌표처럼 계속 바뀌는 글자가 쌓이지 않게
            cache[s] = result;
            return result;
        }

        static string Line(string line)
        {
            if (line.Trim().Length == 0) return line;
            string lead = line.Substring(0, line.Length - line.TrimStart().Length);
            string body = line.Trim();
            string tail = line.Substring(lead.Length + body.Length);

            if (Exact.TryGetValue(body, out var ko)) return lead + ko + tail;
            foreach (var r in Rules)
            {
                var m = r.re.Match(body);
                if (m.Success) return lead + r.fn(m) + tail;
            }
            return line;   // 모르는 문구는 영어 그대로 (퍼즐 코드·좌표 등)
        }

        static string Dir(string d)
        {
            switch (d)
            {
                case "NORTH": return "북"; case "EAST": return "동";
                case "SOUTH": return "남"; case "WEST": return "서";
                case "UP": return "위"; case "DOWN": return "아래";
                case "LEFT": return "왼쪽"; case "RIGHT": return "오른쪽";
                default: return d;
            }
        }

        static string Wire(string c)
        {
            switch (c)
            {
                case "RED": return "빨강"; case "BLUE": return "파랑"; case "YELLOW": return "노랑";
                case "ORANGE": return "주황"; case "WHITE": return "흰색"; case "BLACK": return "검정";
                default: return c;
            }
        }

        static string OnOff(string v) => v == "ON" ? "켜짐" : v == "OFF" ? "꺼짐" : v;

        static string Plot(string p)
        {
            switch (p)
            {
                case "PLANET ID": return "행성 ID";
                case "ALTITUDE KM": return "고도(km)";
                case "BURN SEC": return "분사 시간(초)";
                case "BEARING DEG": return "방위(도)";
                default: return p;
            }
        }

        static string Stage(string s)
        {
            switch (s)
            {
                case "Location": return "위치 확인";
                case "Diagnosis": return "고장 진단";
                case "FlightToA": return "행성 A로 비행";
                case "SurveyA": return "행성 A 탐사";
                case "CourseCorrection": return "항로 보정";
                case "SurveyB": return "행성 B 탐사";
                case "Emergency": return "비상 귀환";
                case "ReturnFault": return "귀환 연료 부족";
                case "EmergencyRoute": return "비상 귀환";
                case "AutoReturn": return "자동 귀환";
                case "Ending": return "엔딩";
                default: return s;
            }
        }

        static string Site(string label)
        {
            return label.Replace("CRATERS", "충돌구 지역").Replace("FLAT PLAIN", "평탄한 지역").Replace("FISSURES", "균열 지역");
        }

        static string Sub(string v)
        {
            if (Exact.TryGetValue(v, out var ko)) return ko;
            foreach (var r in Rules) { var m = r.re.Match(v); if (m.Success) return r.fn(m); }
            return v;
        }

        // 고정 문구 (화면에 한 줄로 나오는 것)
        static readonly Dictionary<string, string> Exact = new Dictionary<string, string>
        {
            // SEQ 01 위치 확인
            { "CURRENT SECTOR: --", "현재 구역: --" },
            { "ENTER SECTOR FROM CONTROL", "현재 위치 미확인" },
            { "COORDINATE INPUT NOT CONNECTED", "좌표 입력칸 연결 안 됨" },
            { "NAV CONFIG INCOMPLETE", "항법 설정 미완료" },
            { "TAKE AN OBSERVATION PHOTO FIRST", "관측 사진 먼저" },
            { "ENTER A SECTOR CODE", "구역 코드 입력" },
            { "SECTOR NOT VERIFIED - CHECK WITH CONTROL", "틀린 구역 · 관제 확인" },
            { "LOCATION CONFIRMED", "위치 확인 완료" },
            { "TYPE SECTOR ON KEYBOARD + ENTER", "키보드로 구역 입력 후 Enter" },
            { "WAITING FOR POSITION FIX", "위치 확인 대기 중" },
            { "NAV OFFLINE", "항법 꺼짐" },
            { "AWAITING POSITION FIX", "위치 확인 대기 중" },
            { "SYSTEM STANDBY", "시스템 대기" },
            { "WAITING FOR", "위치 확인" },
            { "POSITION FIX", "대기 중" },
            { "STANDBY", "대기" },
            { "SYSTEM OK", "시스템 정상" },
            { "SURVEY LOG", "탐사 기록" },

            // 외부 카메라
            { "PRESS CAPTURE", "촬영 대기" },
            { "NO PHOTO - PRESS CAPTURE", "사진 없음" },
            { "NO PHOTO", "사진 없음" },
            { "PHOTO SAVED", "사진 저장됨" },
            { "PHOTO DELETED", "사진 삭제됨" },
            { "NO PHOTO TO DELETE", "삭제할 사진 없음" },
            { "CAPTURE TO REPLACE PHOTO", "다시 촬영 가능" },
            { "NO IMAGE FOR THIS DIRECTION", "보이는 것 없음" },
            { "POWER LOST - SERVICE SYSTEM PC", "전력 손실 · PC 점검" },
            { "PHOTO DISPLAY OFFLINE", "사진 화면 꺼짐" },
            { "HOLD STILL TO CAPTURE", "멈춘 뒤 촬영" },
            { "PLANET A - FLY TO A SURVEY SITE", "탐사 지점으로 이동" },
            { "LANDMARK RECORDED - DESCRIBE TO CONTROL", "지형 기록 · 관제에 설명" },
            { "NOTHING IN VIEW", "보이는 것 없음" },

            // 상태
            { "POWER CUT", "전력 차단" },
            { "TURNING", "회전 중" },
            { "MOVING", "이동 중" },
            { "READY", "조종 가능" },
            { "LOCKED", "조종 잠김" },
            { "SEE PANEL R-3", "R-3 패널 이상" },
            { "POWER LOST", "전력 손실" },
            { "CLEAR", "장애물 없음" },

            // 행성 스캔
            { "PRECISION SCAN COMPLETE", "정밀 스캔 완료" },
            { "PLANET A FINAL DATA", "행성 A 최종 데이터" },
            { "RELAY TO CONTROL", "관제 전달" },
            { "PRECISION SCAN", "정밀 스캔" },
            { "HOLD SCAN", "SCAN 길게" },
            { "PLANET SURFACE SCAN", "행성 표면 스캔" },
            { "NO DATA", "데이터 없음" },
            { "SCAN COMPLETE.", "스캔 완료." },

            // 안내 (Prompt)
            { "KNOB STEP 2 - RESTART TO CONFIRM", "노브 2단계 - 재시작으로 확인" },
            { "KNOB STEP 1 - RESTART TO CONFIRM", "노브 1단계 - 재시작으로 확인" },
            { "PHOTO, SCAN, HOLD SCAN 10 S FOR PRECISION", "촬영·스캔 후 SCAN 10초" },
            { "FLY TO A SURVEY SITE", "탐사 지점 이동" },
            { "CONFIRM P2 LEVER READY", "P2 레버 확인" },
            { "COMMIT LOADS", "부하 COMMIT" },

            // 메시지
            { "FLIGHT CONTROLS OFFLINE - SEE PANEL R-3", "조종 꺼짐 · R-3 이상" },
            { "NO ACTIVE FAULT", "현재 오류 없음" },
            { "READ FAULT FIRST", "오류 먼저 확인" },
            { "MANUAL ID REJECTED", "매뉴얼 번호 불일치" },
            { "NAV BUS MAINTENANCE ENABLED", "NAV 버스 정비 모드" },
            { "PHOTO AND SCAN REQUIRED", "촬영·스캔 필요" },
            { "POWER LOST - DIAGNOSE AND RESTART", "전력 손실 · 확인 후 재시작" },
            { "NO INPUT NEEDED - HOLD SCAN AT THE SITE CONTROL SELECTED", "입력 불필요 · 지점에서 SCAN 길게" },
            { "GRADE REJECTED", "등급 불일치" },
            { "DRIFT - CHECK DEBRIS AND REQUEST REVISED ROUTE", "표류 중 · 새 항로 요청" },
            { "CLEAR INPUT - USE COMMIT / UPLINK", "입력 지우기 · COMMIT/UPLINK" },
            { "RETURN BURN ACTIVE - READ POWER FAULT", "귀환 분사 중 · 오류 확인" },
            { "PANEL R-3 POWER ON", "R-3 패널 전원 켜짐" },
            { "PANEL R-3 ALREADY POWERED", "R-3 패널 이미 켜져 있음" },
            { "PANEL R-3 POWERED - REWIRE PER MANUAL", "R-3 전원 켜짐 · 매뉴얼대로 배선" },
            { "WIRING LOCKED", "배선 잠김" },
            { "PANEL R-3 UNPOWERED", "R-3 패널 전원 꺼짐" },
            { "INVALID TERMINAL", "잘못된 단자" },
            { "WIRING UNCHANGED", "배선 변화 없음" },
            { "NAV BUS RESTORED - FLIGHT CONTROLS ONLINE", "NAV 복구 · 조종 가능" },
            { "SX6543 - SEQUENCE REJECTED, START OVER", "SX6543 · 순서 틀림, 처음부터" },
            { "STEP 1 ACCEPTED", "1단계 확인" },
            { "MAIN POWER RESTORED - RESUME COURSE", "주전원 복구 · 항로 계속" },
            { "SERVICE INCOMPLETE - MAIN HELD OFF", "정비 미완료 · 주전원 대기" },
            { "SWITCH LOCKED", "스위치 잠김" },
            { "LOAD ADJUST: UP", "부하 조정: 올림" },
            { "LOAD ADJUST: DOWN", "부하 조정: 내림" },
            { "ISOLATE BUS AND COMPLETE WIRING FIRST", "버스 분리 후 배선 먼저" },
            { "CHECK FAULT LAMP", "경고등 색 확인" },
            { "POWER ADJUSTMENT LOCKED", "전력 조정 잠김" },
            { "ENGINE LOCKED DURING BURN", "분사 중 ENG 변경 불가" },
            { "REDUCE LOAD FIRST", "부하 먼저 낮추기" },
            { "COMMIT REJECTED - CHECK BUS MODEL", "COMMIT 거부 · 배분 확인" },
            { "COMMITTED - CONFIRM UPLINK WHEN CONTROL IS READY", "확정 완료 · 준비되면 UPLINK" },
            { "COUNT WITH CONTROL - RESTART ON GO", "관제와 카운트 · GO에 재시작" },
            { "READ POWER FAULT FIRST", "전력 오류 먼저 확인" },
            { "POWER RESTORED - REPORT SURVEY", "전력 복구" },
            { "COMMIT LOADS AND CONFIRM UPLINK", "부하 확정 후 UPLINK" },
            { "EARLY - CONFIRM UPLINK AGAIN", "너무 빠름 · UPLINK 다시" },
            { "MISSED - CONFIRM UPLINK AGAIN", "타이밍 놓침 · UPLINK 다시" },
            { "CONTACT LOSS REPORT UNAVAILABLE", "통신 두절 신고 불가" },
            { "FLIGHT CONTROLS LOCKED", "조종 장치 잠김" },
            { "MAIN POWER CUTOFF - FAULT SX6543", "주전원 차단 · SX6543" },
            { "MAIN POWER CUTOFF", "주전원 차단" },
            { "PROXIMITY ALERT - RETURNED TO BELT ENTRANCE", "충돌 경고 · 입구로 복귀" },
            { "PROXIMITY ALERT - HOLD POSITION", "충돌 경고 · 위치 유지" },
            { "IN TRANSIT", "이동 중" },
            { "SITE IMAGE RECORDED", "지점 이미지 기록됨" },
            { "NO SURVEY SITE - FLY TO SITE COORDINATES", "탐사 지점 아님 · 좌표로 이동" },
            { "SURFACE SCAN COMPLETE - REPORT IMAGE AND DATA", "스캔 완료" },
            { "REPORT SAMPLE AND APPROACH SPEED", "측정값 · 속도" },
            { "TAKE A SITE PHOTO FIRST", "지점 사진 먼저" },
            { "PRECISION SCAN FAILED - SITE NOT SUITABLE", "정밀 스캔 실패 · 부적합" },
            { "PRECISION SCAN COMPLETE - RELAY ID CODE TO CONTROL", "정밀 스캔 완료 · 코드 전달" },
            { "PLANET A IN RANGE - FLY TO SURVEY SITES", "행성 A 접근 · 지점으로 이동" },
            { "ORBIT ACQUIRED - PHOTO AND SCAN", "궤도 진입 - 촬영과 스캔" },
            { "THRUST COMPLETE", "추진 완료" },

            // 확정안 SEQ06 행성 B
            { "PLANET B FINAL DATA", "행성 B 최종 데이터" },
            { "HOLD SCAN 10 S FOR PLANET SCAN", "SCAN 10초" },
            { "PLANET SCAN COMPLETE - RELAY DATA AND ID CODE", "스캔 완료 · 수치와 코드 전달" },
            { "PHOTO, THEN HOLD SCAN 10 S", "촬영 후 SCAN 10초" },
            { "RELAY CODE, THEN MOVE TO START RETURN", "코드 전달 후 MOVE로 귀환" },
            { "NO INPUT NEEDED", "입력 불필요" },

            // 확정안 SEQ07 귀환 연료 부족 · SEQ08 중력 도움 비상 귀환
            { "DIRECT RETURN UNAVAILABLE - MANUAL NAVIGATION", "직접 귀환 불가 · 수동 비행" },
            { "FOLLOW CONTROL WAYPOINTS", "관제 경유지대로 비행" },
            { "WAYPOINT 02 NEXT", "다음 경유지 02" },
            { "PRESS REBOOT", "REBOOT 대기" },
            { "EDGE OF CHART - HOLD POSITION", "항로 밖 · 위치 유지" },
            { "WAYPOINT 01 COMPLETE", "경유지 01 통과" },
            { "WAYPOINT 02 COMPLETE - REBOOT AVAILABLE", "경유지 02 통과 · 재부팅 가능" },
            { "WAYPOINT ORDER - PASS WAYPOINT 01 FIRST", "순서 틀림 · 경유지 01 먼저" },
            { "HOLD AT E-4 - REBOOT SYSTEM", "E-4 대기 · 재부팅" },
            { "EMERGENCY ROUTE COMPLETE", "비상 항로 완료" },
            { "AWAITING CONTROL APPROVAL", "관제 승인 대기" },
            { "CONTROL APPROVED", "관제 승인 확인" },
            { "NO RETURN CODE ISSUED", "귀환 코드 없음" },
            { "CONTROL APPROVED - AUTO RETURN TO A-1", "관제 승인 · A-1 자동 귀환" },
            { "AUTO RETURN TO A-1", "A-1 자동 귀환" },
            { "EARTH ORBIT A-1", "지구 궤도 A-1" },
            { "EARTH ORBIT A-1 - ENGINE SHUTDOWN", "지구 궤도 A-1 · 엔진 정지" },
            { "GRAVITY ASSIST COMPLETE - REBOOT AVAILABLE", "중력 도움 완료 · 재부팅 가능" },
            { "CONTROL APPROVED - AUTO RETURN TO B-1", "관제 승인 · B-1 자동 귀환" },
            { "RETURN AUTHORIZED", "귀환 승인됨" },
            { "AUTO RETURN TO B-1", "B-1 자동 귀환" },
            { "AUTO RETURN IN TRANSIT", "자동 귀환 중" },
            { "AUTO", "자동 비행" },
            { "EARTH ORBIT B-1", "지구 궤도 B-1" },
            { "ENGINE SHUTDOWN", "엔진 정지" },
            { "EARTH ORBIT B-1 - ENGINE SHUTDOWN", "지구 궤도 B-1 · 엔진 정지" },
            { "MISSION HOUSTON - MISSION SUCCESS", "MISSION HOUSTON · 임무 성공" },
            { "PILOT SIGNAL LOST", "조종사 신호 두절" },
            { "CONTROL SIGNAL LOST", "관제 신호 두절" },

            // 수리판·PC 화면
            { "PANEL R-3  POWER ON", "R-3 패널  전원 켜짐" },
            { "PANEL R-3  POWER OFF", "R-3 패널  전원 꺼짐" },
            { "PANEL R-3  OK", "R-3 패널  정상" },
            { "PANEL R-3", "R-3 패널" },
            { "GO - REBOOT", "GO - 재부팅" },
            { "GO - RESTART", "GO - 재시작" },
            { "SIGNAL LOST?", "신호 두절" },
            { "CONTROL SIGNAL LOST?", "관제 신호 두절?" },
            { "END MISSION", "임무 종료" },
            { "END", "종료" },
            { "CANCEL", "취소" },
            { "MISSION REPORT", "임무 보고" },

            // 화면 아래 안내
            { "1 NAV   2 CAMERA   3 SYSTEM PC   4 REPAIR      ·      CLICK THE CONTROLS IN FRONT OF YOU",
              "1 항법   2 카메라   3 시스템 PC   4 수리" },
            { "1 NAV   2 CAM   3 PC   4 REPAIR", "1 항법   2 카메라   3 PC   4 수리" },
        };

        // 숫자·코드가 섞인 문구
        static readonly (Regex re, System.Func<Match, string> fn)[] Rules =
        {
            (R(@"^CURRENT SECTOR: (.+)$"),                      m => "현재 구역: " + m.Groups[1].Value),
            (R(@"^SECTOR (\S+) / BELT (\(.+\))$"),              m => $"구역 {m.Groups[1].Value} / 소행성대 {m.Groups[2].Value}"),
            (R(@"^SECTOR (\S+)$"),                              m => "구역 " + m.Groups[1].Value),
            (R(@"^SECTOR : (.+)$"),                             m => "구역 : " + m.Groups[1].Value),
            (R(@"^GRAVITY : (.+)$"),                            m => "중력 : " + m.Groups[1].Value),
            (R(@"^TEMPERATURE : (.+)$"),                        m => "온도 : " + m.Groups[1].Value),
            (R(@"^RADIATION : (.+)$"),                          m => "방사선 : " + m.Groups[1].Value.Replace("LOW", "낮음").Replace("HIGH", "높음")),
            (R(@"^SURFACE : (.+)$"),                            m => "지표 : " + m.Groups[1].Value.Replace("UNKNOWN", "미확인")),
            (R(@"^ID CODE : (.+)$"),                            m => "식별 코드 : " + m.Groups[1].Value),
            (R(@"^PRESSURE : (.+)$"),                           m => "기압 : " + m.Groups[1].Value),
            (R(@"^RETURN CODE: (.+)$"),                         m => "귀환 코드: " + m.Groups[1].Value),
            (R(@"^RETURN CODE (\S+) - RELAY TO CONTROL$"),     m => $"귀환 코드 {m.Groups[1].Value} · 관제에 전달"),
            (R(@"^RETURN ENGINE ENGAGED - FAULT (\S+)$"),      m => $"귀환 엔진 가동 · {m.Groups[1].Value}"),
            (R(@"^REBOOT DISABLED - FAULT (\S+)$"),            m => $"재부팅 불가 · {m.Groups[1].Value}"),
            (R(@"^HAZARD (\d+)/(\d+) - PROXIMITY ALERT - HOLD POSITION$"), m => $"위험 진입 {m.Groups[1].Value}/{m.Groups[2].Value} · 위치 유지"),
            (R(@"^(\d+) / (\d+) s$"),                           m => $"{m.Groups[1].Value} / {m.Groups[2].Value} 초"),
            (R(@"^RADAR: (.+)$"),                               m => RadarKo(m.Groups[1].Value)),
            (R(@"^FLIGHT: (.+)$"),                              m => "비행: " + Sub(m.Groups[1].Value)),
            (R(@"^ACTIVE FAULT: (.+)$"),                        m => "현재 오류: " + Sub(m.Groups[1].Value)),
            (R(@"^FAULT: (.+)$"),                               m => "오류: " + Sub(m.Groups[1].Value)),
            (R(@"^FAULT (.+) - REPORT TO CONTROL$"),            m => $"오류 {Sub(m.Groups[1].Value)}"),
            (R(@"^FAULT (.+)$"),                                m => "오류 " + Sub(m.Groups[1].Value)),
            (R(@"^SEQ (\d+) / (\w+)$"),                         m => $"SEQ {m.Groups[1].Value} / {Stage(m.Groups[2].Value)}"),
            (R(@"^ENDING (\d+)  EARTH RETURN$"),                m => $"엔딩 {m.Groups[1].Value}  지구 귀환"),
            (R(@"^ENDING (\d+)  SHIP LOST$"),                   m => $"엔딩 {m.Groups[1].Value}  우주선 상실"),
            (R(@"^ENDING (\d+)  CONTROL LOST$"),                m => $"엔딩 {m.Groups[1].Value}  관제 두절"),
            (R(@"^ENDING (\d+)$"),                              m => "엔딩 " + m.Groups[1].Value),
            (R(@"^SYNC (\d+)$"),                                m => "동기화 " + m.Groups[1].Value),
            (R(@"^TOTAL (\d+) / 20   VIOLATIONS (.+)$"),        m => $"합계 {m.Groups[1].Value} / 20   위반 {m.Groups[2].Value}"),
            (R(@"^TOTAL (\d+)/20  X(\d+)$"),                    m => $"합계 {m.Groups[1].Value}/20  위반 {m.Groups[2].Value}"),
            (R(@"^KNOB (\d+)(°?)$"),                            m => $"노브 {m.Groups[1].Value}{m.Groups[2].Value}"),
            (R(@"^(RED|BLUE|YELLOW|ORANGE|WHITE|BLACK) DISCONNECTED$"), m => Wire(m.Groups[1].Value) + " 전선 분리"),
            (R(@"^(RED|BLUE|YELLOW|ORANGE|WHITE|BLACK) -> (\d)$"),       m => $"{Wire(m.Groups[1].Value)} → {m.Groups[2].Value}"),
            (R(@"^(>?)(RED|BLUE|YELLOW|ORANGE|WHITE|BLACK): (LOOSE|\d+)$"),
                                                                m => m.Groups[1].Value + Wire(m.Groups[2].Value) + ": " + (m.Groups[3].Value == "LOOSE" ? "빠짐" : m.Groups[3].Value)),
            (R(@"^SWITCH (\d): (ON|OFF)$"),                     m => $"스위치 {m.Groups[1].Value}: {OnOff(m.Groups[2].Value)}"),
            (R(@"^SW2 (ON|OFF)   SW3 (ON|OFF)$"),               m => $"SW2 {OnOff(m.Groups[1].Value)}   SW3 {OnOff(m.Groups[2].Value)}"),
            (R(@"^SLIDE: (.+)$"),                               m => "슬라이더: " + m.Groups[1].Value),
            (R(@"^F(\d) READY$"),                               m => $"F{m.Groups[1].Value} 교체 완료"),
            (R(@"^PR-20 VIOLATION (\S+) - (.+)$"),              m => $"PR-20 위반 {m.Groups[1].Value} - {Sub(m.Groups[2].Value)}"),
            (R(@"^(LIFE|NAV|COMM|ENG) LOAD (\d+)$"),            m => $"{m.Groups[1].Value} 부하 {m.Groups[2].Value}"),
            (R(@"^(PLANET ID|ALTITUDE KM|BURN SEC|BEARING DEG) REJECTED$"), m => Plot(m.Groups[1].Value) + " 오답 - 다시 입력"),
            (R(@"^ENTER (PLANET ID|ALTITUDE KM|BURN SEC|BEARING DEG)$"),    m => Plot(m.Groups[1].Value) + " 입력"),
            (R(@"^(PLANET ID|ALTITUDE KM|BURN SEC|BEARING DEG)$"),          m => Plot(m.Groups[1].Value) + " 입력"),
            (R(@"^HEADING (NORTH|EAST|SOUTH|WEST)$"),           m => "방향: " + Dir(m.Groups[1].Value)),
            (R(@"^TURNING (NORTH|EAST|SOUTH|WEST)$"),           m => Dir(m.Groups[1].Value) + "쪽으로 회전 중"),
            (R(@"^SURVEY SITE (\d+) - PHOTO AND SCAN$"),        m => $"탐사 지점 {m.Groups[1].Value} · 촬영·스캔"),
            (R(@"^SITE (.+) - DESCRIBE TO CONTROL$"),           m => Site(m.Groups[1].Value)),
            (R(@"^PHOTO SAVED: (UP|RIGHT|DOWN|LEFT)$"),         m => "사진 저장됨"),
            (R(@"^POS (.+)$"),                                  m => "위치 " + m.Groups[1].Value),
            (R(@"^PHOTO: (.+)$"),                               m => "사진: " + (m.Groups[1].Value == "--" ? "없음" : m.Groups[1].Value == "SAVED" ? "저장됨" : m.Groups[1].Value)),
            (R(@"^AIM: (UP|RIGHT|DOWN|LEFT)$"),                 m => "방향: " + Dir(m.Groups[1].Value)),
        };

        static Regex R(string p) => new Regex(p, RegexOptions.Compiled | RegexOptions.CultureInvariant);

        static string RadarKo(string v)
        {
            if (v == "CLEAR") return "장애물 없음";
            if (v == "--") return "레이더: --";
            var parts = v.Split(new[] { " / " }, System.StringSplitOptions.None);
            for (int i = 0; i < parts.Length; i++) parts[i] = Dir(parts[i]);
            return "막힘: " + string.Join("·", parts);
        }
    }
}
