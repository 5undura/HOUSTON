using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// 남서쪽 큰 CRT: 항로 내비게이션. 노션 SEQ03(P1 좌표 입력 → 경로·목적지 좌표), SEQ05(충돌 경고 → 경로 새로고침 → 새 좌표).
    /// SEQ05(행성 A 탐사 결과): 터미널에서 결과를 보면 목적지가 행성 B 좌표로 바뀐다.
    /// 충돌 경고는 TriggerCollisionAlert()로 켠다 (나중에 진행 코드가 부를 자리. 개발 중에는 화면을 보고 F9).
    /// 확정안(12/13) 단계: 0 = C-2 입력 → 행성 A E-4 + 탐사 후보 / 1 = 행성 A 탐사 뒤 이탈 좌표 D-4 입력 → 우회 경로·행성 B F-5
    /// / 2 = SX3852 조회 뒤 탐사 식별 코드 A44202·B447D1 입력 → 비상 귀환 경유지 G-5·E-4·B-1
    /// </summary>
    public sealed class P2NavScreen : P2ScreenSurface
    {
        public enum Mode { Input, Route, Alert }

        [Tooltip("UI_P2_Screen_NavInput_01")] public Texture inputFrame;
        [Tooltip("UI_P2_Screen_StarMap_01")] public Texture routeFrame;
        [Tooltip("UI_P2_Screen_NavAlert_01")] public Texture alertFrame;
        [Tooltip("UI_P2_Screen_AsteroidChart_01 — 확정안 SEQ03: C-2 입력 뒤 소행성대 지도(18칸)로 조종사 안내")] public Texture asteroidFrame;

        public Mode Current { get; private set; } = Mode.Input;
        RawImage bg, hintCover;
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
            inputText = AddText("", 146, 111, 200, 12, 8, Green);
            message = AddText("", 8, 200, 432, 12, 7, Amber);
            routeText = AddText("", 270, 132, 166, 90, 7, Green);
            alertText = AddText("", 140, 126, 292, 24, 7, White);
            // 틀 그림 아래쪽에 이미 글자가 있어 겹쳐 뭉개졌음 (2026-12-18 QA) → 안내가 있을 때만 바탕색 띠로 덮는다
            hintCover = AddImage(Texture2D.whiteTexture, 4, 213, 440, 17);
            hint = AddText("", 8, 218, 432, 12, 7, Dim);
            SetMode(Mode.Input);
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

        string Prompt() => phase == 1 ? "PLANET B ROUTE: ENTER PILOT CURRENT POSITION"
                         : phase == 2 ? "E-07 EMERGENCY ROUTE: ENTER BOTH SURVEY ID CODES"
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
            if (Focused && (int)(Time.unscaledTime * 2f) % 2 != blinkPhase) { blinkPhase ^= 1; Refresh(); }
        }

        void SubmitCoordinate()
        {
            string v = input.Trim();
            if (v.Length == 0) return;
            if (phase == 2) { SubmitCodes(v); return; }
            string want = data ? (phase == 1 ? data.driftedCoordinate : data.pilotCoordinate) : "";
            if (!string.IsNullOrWhiteSpace(want) && P2ScreenData.Normalize(v) != P2ScreenData.Normalize(want))
            {
                message.text = "POSITION MISMATCH - CHECK PILOT COORDINATES"; P2Sfx.Play(P2Sfx.Kind.Error, 0.6f);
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
                message.text = "UNKNOWN SURVEY CODE - CHECK PLANET SURVEY RECORDS"; P2Sfx.Play(P2Sfx.Kind.Error, 0.6f); Refresh();
                return;
            }
            if (codesIn.Count < need)
            {
                message.text = "CODE ACCEPTED (" + codesIn.Count + "/" + need + ") - ENTER NEXT CODE"; P2Sfx.Play(P2Sfx.Kind.Enter, 0.6f); Refresh();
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

        void SubmitDrifted()
        {
            string v = input.Trim();
            if (v.Length == 0) return;
            string want = data ? data.driftedCoordinate : "";
            if (!string.IsNullOrWhiteSpace(want) && P2ScreenData.Normalize(v) != P2ScreenData.Normalize(want))
            {
                message.text = "POSITION MISMATCH - ASK PILOT FOR CURRENT POSITION"; P2Sfx.Play(P2Sfx.Kind.Error, 0.6f);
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
            if (Application.isPlaying && Focused) P2Sfx.Play(m == Mode.Alert ? P2Sfx.Kind.Error : P2Sfx.Kind.Enter, 0.6f);
            bg.texture = m == Mode.Input ? inputFrame : m == Mode.Route ? (phase == 0 && asteroidFrame ? asteroidFrame : routeFrame) : alertFrame;
            message.text = "";
            Refresh();
        }

        void Refresh()
        {
            if (!bg) return;
            bool cursor = Focused && blinkPhase == 0;
            inputText.text = Current == Mode.Input ? input + (cursor ? "_" : "") : "";
            routeText.text = "";
            alertText.text = "";
            switch (Current)
            {
                case Mode.Input:
                    hint.text = phase == 2 ? "TYPE BOTH PLANET SURVEY ID CODES + ENTER" : "";
                    break;
                case Mode.Route when phase == 2:
                    routeText.text = data ? data.emergencyRoute : "";
                    hint.text = "";
                    break;
                case Mode.Route when phase == 1 && revised && data && !string.IsNullOrWhiteSpace(data.detourRoute):
                    routeText.text = "<color=#FFB84D>REVISED ROUTE</color>\nPILOT  " + pilot + "\n" + data.detourRoute;
                    hint.text = "";
                    break;
                case Mode.Route when phase == 0 && data && !string.IsNullOrWhiteSpace(data.planetASites):
                    routeText.text = "PILOT  " + pilot + "\nDESTINATION PLANET A\n  " + P2ScreenData.OrPending(data.destinationCoordinate) + "\n" + data.planetASites;
                    hint.text = "";
                    break;
                case Mode.Route:
                    bool planetB = P2TerminalScreen.SurveyDone;
                    string dest = data ? (planetB ? data.nextDestinationCoordinate : data.destinationCoordinate) : "";
                    string destLabel = planetB ? "DESTINATION  PLANET B" : "DESTINATION";
                    routeText.text = revised
                        ? "<color=#FFB84D>REVISED ROUTE</color>\nPILOT  " + pilot + "\nNEW WAYPOINT\n  " + P2ScreenData.OrPending(data ? data.revisedCoordinate : "")
                          + "\n" + destLabel + "\n  " + P2ScreenData.OrPending(dest)
                        : "PILOT  " + pilot + "\n" + destLabel + "\n  " + P2ScreenData.OrPending(dest) + "\n\n" + (data ? data.routeNote : "");
                    hint.text = "";
                    break;
                case Mode.Alert:
                    alertText.text = awaitingPos
                        ? "REFRESH NEEDS PILOT CURRENT POSITION\n> " + input + (cursor ? "_" : "")
                        : (data ? data.collisionDetail : "");
                    hint.text = awaitingPos ? "TYPE POSITION + ENTER" : "PRESS ENTER TO REFRESH ROUTE";
                    break;
            }
            hintCover.enabled = hint.text.Length > 0;
            hintCover.color = Current == Mode.Alert ? new Color(0.012f, 0.075f, 0.03f) : new Color(0.02f, 0.13f, 0.05f);
        }
    }
}
