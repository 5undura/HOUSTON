using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// 남서쪽 큰 CRT: 항로 내비게이션. 노션 SEQ03(P1 좌표 입력 → 경로·목적지 좌표), SEQ05(충돌 경고 → 경로 새로고침 → 새 좌표).
    /// SEQ05(행성 A 탐사 결과): 터미널에서 결과를 보면 목적지가 행성 B 좌표로 바뀐다.
    /// 충돌 경고는 TriggerCollisionAlert()로 켠다 (나중에 진행 코드가 부를 자리. 개발 중에는 화면을 보고 F9).
    /// 확정안 v3.0 단계 (10×10 지도): 0 = B-2 입력 → 행성 A C-6 + 탐사 후보 / 1 = 행성 A 탐사 뒤 이탈 좌표 F-6 입력 → 우회 경로·행성 B H-7
    /// / 2 = SX3852 조회 뒤 탐사 식별 코드 A44202·B447D1 입력 → 비상 귀환 경유지 C-6 (그 뒤 지구 A-1까지 자동)
    /// </summary>
    public sealed class P2NavScreen : P2ScreenSurface
    {
        public enum Mode { Input, Route, Alert }

        [Tooltip("UI_P2_Screen_NavInput_01")] public Texture inputFrame;
        [Tooltip("UI_P2_Screen_NavInput_02 - E-07 탐사 코드 입력 단계 틀")] public Texture codesFrame;
        [Tooltip("UI_P2_Screen_StarMap_01")] public Texture routeFrame;
        [Tooltip("UI_P2_Screen_NavAlert_01")] public Texture alertFrame;
        [Tooltip("UI_P2_Screen_AsteroidChart_01 — 확정안 SEQ03: B-2 입력 뒤 소행성대 지도(10×10, 33칸)로 조종사 안내")] public Texture asteroidFrame;

        public Mode Current { get; private set; } = Mode.Input;
        // 지도 그림(build_p2_nav_map_v3.py)의 OX, OY, CS와 같은 값
        const int MapX = 30, MapY = 14, MapCell = 20, MapSize = 10;
        RawImage bg, hintCover, pilotMark;
        P2NavIdle idle;   // 좌표 입력 대기 화면의 움직이는 부분
        Text inputText, message, routeText, alertText, hint;
        string input = "", pilot = "";
        bool revised, awaitingPos;   // awaitingPos: 경로 새로고침에 P1 현재 좌표가 필요 (퍼즐: P1에게 물어봐야 함)
        float focusTime;
        int blinkPhase;
        int phase;                                   // 위 확정안 단계
        readonly System.Collections.Generic.HashSet<string> codesIn = new System.Collections.Generic.HashSet<string>();

        public override bool WantsKeyboard => true;

        protected override void Awake()
        {
            frameSize = new Vector2Int(448, 232);
            base.Awake();
        }

        protected override void BuildContent()
        {
            bg = AddBackground(inputFrame);
            idle = P2NavIdle.Create(Root, UIFont);
            inputText = AddText("", 146, 111, 200, 12, 8, Green);
            message = AddText("", 8, 200, 432, 12, 7, Amber);
            routeText = AddText("", 247, 98, 196, 128, 7, Green);   // 지도 범례 아래 칸
            routeText.lineSpacing = 0.85f; routeText.verticalOverflow = VerticalWrapMode.Overflow;
            alertText = AddText("", 140, 126, 292, 24, 7, White);
            // 틀 그림 아래쪽에 이미 글자가 있어 겹쳐 뭉개졌음 (2026-12-18 QA) → 안내가 있을 때만 바탕색 띠로 덮는다
            hintCover = AddImage(Texture2D.whiteTexture, 4, 213, 440, 17);
            hint = AddText("", 8, 218, 432, 12, 7, Dim);
            pilotMark = AddImage(Texture2D.whiteTexture, 0, 0, 10, 10);
            pilotMark.color = Amber; pilotMark.enabled = false;
            SetMode(Mode.Input);
        }

        // 이탈 뒤 지도에 조종사 구역을 깜빡이는 점으로 (출발·행성은 지도 그림에 이미 있음)
        void ShowPilotMark()
        {
            if (!pilotMark) return;
            string n = P2ScreenData.Normalize(pilot);
            int col = n.Length > 1 ? n[0] - 'A' : -1;
            bool ok = int.TryParse(n.Length > 1 ? n.Substring(1) : "", out int row) && col >= 0 && col < MapSize && row >= 1 && row <= MapSize;
            pilotMark.enabled = ok && blinkPhase == 0 && Current == Mode.Route && phase == 1;
            if (pilotMark.enabled) Place(pilotMark.rectTransform, MapX + col * MapCell + 6, MapY + (MapSize - row) * MapCell + 6, 10, 10);
        }

        void OnEnable()
        {
            P2Progress.Changed += OnProgress;
        }
        void OnDisable()
        {
            P2Progress.Changed -= OnProgress;
        }

        int WantedPhase => P2Progress.FuelFaultSeen ? 2 : (P2Progress.Surveys & 1) != 0 ? 1 : 0;

        void OnProgress()
        {
            int want = WantedPhase;
            if (want <= phase || !bg) { Refresh(); return; }
            phase = want; input = ""; codesIn.Clear(); revised = false; awaitingPos = false;
            SetMode(Mode.Input);
            message.text = Prompt();
        }

        // 아래 안내 줄과 같은 말을 두 번 하지 않게 단계 이름만 (2026-12-20 플레이테스트: 두 줄이 겹쳐 보임)
        string Prompt() => phase == 1 ? "행성 B 항로"
                         : phase == 2 ? "E-07 비상 항로"
                         : "";

        protected override void OnFocusChanged(bool focused) { focusTime = Time.unscaledTime; Refresh(); }

        void OnChar(char c)
        {
            if (!Focused || !(Current == Mode.Input || (Current == Mode.Alert && awaitingPos)) || Time.unscaledTime - focusTime < 0.2f) return;
            if (c < ' ' || c > '~' || input.Length >= 16) return;
            input += char.ToUpperInvariant(c);
            P2Sfx.Play(P2Sfx.Kind.Key, 0.5f);
            Refresh();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (Focused && kb != null)
            {
                foreach (var ch in TypedKeys(kb)) OnChar(ch);
                bool enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame;
                if (Current == Mode.Input)
                {
                    if (kb.backspaceKey.wasPressedThisFrame && input.Length > 0) { input = input.Substring(0, input.Length - 1); Refresh(); }
                    if (enter) SubmitCoordinate();
                }
                else if (Current == Mode.Alert)
                {
                    if (!awaitingPos && enter) { awaitingPos = true; input = ""; Refresh(); }
                    else if (awaitingPos)
                    {
                        if (kb.backspaceKey.wasPressedThisFrame && input.Length > 0) { input = input.Substring(0, input.Length - 1); Refresh(); }
                        if (enter) SubmitDrifted();
                    }
                }
                if (Debug.isDebugBuild && kb.f9Key.wasPressedThisFrame && Current == Mode.Route) TriggerCollisionAlert();
            }
            if ((int)(Time.unscaledTime * 2f) % 2 != blinkPhase) { blinkPhase ^= 1; Refresh(); }
        }

        void SubmitCoordinate()
        {
            string v = input.Trim();
            if (v.Length == 0) return;
            // 2026-12-20 사용자: 내비·터미널 입력이 헷갈림 → 터미널용 코드를 넣으면 바로 알려 준다
            string nv = P2ScreenData.Normalize(v);
            if (nv.StartsWith("HX") || nv.StartsWith("SX") || nv.StartsWith("RT") || nv.StartsWith("KE") || (phase != 2 && nv.Length >= 5))
            {
                message.text = "코드는 왼쪽 터미널에 입력"; P2Sfx.Play(P2Sfx.Kind.Error, 0.6f);
                input = ""; Refresh();
                return;
            }
            if (phase == 2) { SubmitCodes(v); return; }
            string want = data ? (phase == 1 ? data.driftedCoordinate : data.pilotCoordinate) : "";
            if (!IsSector(v))
            {
                message.text = "구역 이름으로 입력 (예: A-7)"; P2Sfx.Play(P2Sfx.Kind.Error, 0.6f);
                input = ""; Refresh();
                return;
            }
            if (!string.IsNullOrWhiteSpace(want) && P2ScreenData.Normalize(v) != P2ScreenData.Normalize(want))
            {
                message.text = "좌표 불일치 - 조종사 좌표 다시 확인"; P2Sfx.Play(P2Sfx.Kind.Error, 0.6f);
                input = ""; Refresh();
                return;
            }
            pilot = v.ToUpperInvariant(); input = ""; revised = phase == 1;
            SetMode(Mode.Route);
        }

        // 확정안 SEQ08: 두 행성 탐사 식별 코드를 넣으면 경유지가 나온다 (한 줄에 둘 다, 또는 하나씩)
        void SubmitCodes(string v)
        {
            var codes = data ? data.emergencyCodes : null;
            input = "";
            bool any = false, bad = false;
            foreach (var tok in v.Split(new[] { ' ', ',', '/' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                string n = P2ScreenData.Normalize(tok); bool hit = false;
                if (codes != null) foreach (var c in codes) if (P2ScreenData.Normalize(c) == n) { codesIn.Add(n); hit = true; any = true; }
                if (!hit) bad = true;
            }
            int need = codes != null ? codes.Length : 0;
            if (bad || !any)
            {
                message.text = "없는 탐사 코드 - 터미널 탐사 기록 확인"; P2Sfx.Play(P2Sfx.Kind.Error, 0.6f); Refresh();
                return;
            }
            if (codesIn.Count < need)
            {
                message.text = "코드 확인 (" + codesIn.Count + "/" + need + ") - 다음 코드 입력"; P2Sfx.Play(P2Sfx.Kind.Enter, 0.6f); Refresh();
                return;
            }
            SetMode(Mode.Route);
        }

        [ContextMenu("Trigger Collision Alert")]
        public void TriggerCollisionAlert()
        {
            if (Current == Mode.Input) return;
            awaitingPos = false; input = "";
            SetMode(Mode.Alert);
        }

        // 조종사 화면엔 구역(B-2)과 X/Y 숫자가 같이 떠서 숫자를 넣는 일이 있었음 (2026-12-20 플레이테스트)
        static bool IsSector(string v) => System.Text.RegularExpressions.Regex.IsMatch(v.Trim().ToUpperInvariant(), @"^[A-Z]\s*-?\s*\d{1,2}$");

        void SubmitDrifted()
        {
            string v = input.Trim();
            if (v.Length == 0) return;
            if (!IsSector(v)) { message.text = "구역 이름으로 입력 (예: A-7)"; P2Sfx.Play(P2Sfx.Kind.Error, 0.6f); input = ""; Refresh(); return; }
            string want = data ? data.driftedCoordinate : "";
            if (!string.IsNullOrWhiteSpace(want) && P2ScreenData.Normalize(v) != P2ScreenData.Normalize(want))
            {
                message.text = "좌표 불일치 - 조종사에게 현재 좌표 묻기"; P2Sfx.Play(P2Sfx.Kind.Error, 0.6f);
                input = ""; Refresh();
                return;
            }
            pilot = v; input = "";
            RefreshRoute();
        }

        void RefreshRoute()
        {
            revised = true; awaitingPos = false;
            SetMode(Mode.Route);
        }

        void SetMode(Mode m)
        {
            Current = m;
            if (Application.isPlaying && m == Mode.Route)
            {
                bool changed = phase == 2 ? !P2Progress.EmergencyRoute : !P2Progress.RouteSet;
                if (phase == 2) P2Progress.EmergencyRoute = true; else P2Progress.RouteSet = true;
                if (changed) P2Progress.Notify();
            }
            if (Application.isPlaying && Focused) P2Sfx.Play(m == Mode.Alert ? P2Sfx.Kind.Error : P2Sfx.Kind.Enter, 0.6f);
            bg.texture = m == Mode.Input ? (phase == 2 && codesFrame ? codesFrame : inputFrame) : m == Mode.Route ? (phase == 0 && asteroidFrame ? asteroidFrame : routeFrame) : alertFrame;
            idle.gameObject.SetActive(m == Mode.Input && phase != 2);
            message.text = "";
            Refresh();
        }

        void Refresh()
        {
            if (!bg) return;
            bool cursor = blinkPhase == 0;   // 2026-12-20 앉기 전에도 깜빡여야 살아 있는 화면으로 보임
            inputText.text = Current == Mode.Input ? input + (cursor ? "_" : "") : "";
            routeText.text = "";
            alertText.text = "";
            ShowPilotMark();
            switch (Current)
            {
                case Mode.Input:
                    hint.text = phase == 2 ? "행성 A · B 탐사 코드 두 개 (띄어서)"
                              : "조종사 현재 구역 입력 (예: A-7)   코드는 왼쪽 터미널";
                    break;
                case Mode.Route when phase == 2:
                    routeText.text = data ? data.emergencyRoute : "";
                    hint.text = "";
                    break;
                case Mode.Route when phase == 1 && revised && data && !string.IsNullOrWhiteSpace(data.detourRoute):
                    routeText.text = "<color=#FFB84D>수정 항로</color>\n조종사  " + pilot + "\n" + data.detourRoute;
                    hint.text = "";
                    break;
                case Mode.Route when phase == 0 && data && !string.IsNullOrWhiteSpace(data.planetASites):
                    routeText.text = "조종사  " + pilot + "\n행성 A  " + P2ScreenData.OrPending(data.destinationCoordinate) + "\n" + data.planetASites;
                    hint.text = "";
                    break;
                case Mode.Route:
                    bool planetB = P2TerminalScreen.SurveyDone;
                    string dest = data ? (planetB ? data.nextDestinationCoordinate : data.destinationCoordinate) : "";
                    string destLabel = planetB ? "목적지  행성 B" : "목적지";
                    routeText.text = revised
                        ? "<color=#FFB84D>수정 항로</color>\n조종사  " + pilot + "\n새 경유지\n  " + P2ScreenData.OrPending(data ? data.revisedCoordinate : "")
                          + "\n" + destLabel + "\n  " + P2ScreenData.OrPending(dest)
                        : "조종사  " + pilot + "\n" + destLabel + "\n  " + P2ScreenData.OrPending(dest) + "\n\n" + (data ? data.routeNote : "");
                    hint.text = "";
                    break;
                case Mode.Alert:
                    alertText.text = awaitingPos
                        ? "갱신하려면 조종사 현재 좌표 필요\n> " + input + (cursor ? "_" : "")
                        : (data ? data.collisionDetail : "");
                    hint.text = awaitingPos ? "좌표 입력 + ENTER" : "ENTER = 항로 갱신";
                    break;
            }
            hintCover.enabled = hint.text.Length > 0;
            hintCover.color = Current == Mode.Alert ? new Color(0.012f, 0.075f, 0.03f) : new Color(0.02f, 0.13f, 0.05f);
        }
    }
}
