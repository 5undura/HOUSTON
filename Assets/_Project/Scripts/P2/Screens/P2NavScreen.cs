using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// 남서쪽 큰 CRT: 항로 내비게이션. 노션 SEQ03(P1 좌표 입력 → 경로·목적지 좌표), SEQ05(충돌 경고 → 경로 새로고침 → 새 좌표).
    /// SEQ05(행성 A 탐사 결과): 터미널에서 결과를 보면 목적지가 행성 B 좌표로 바뀐다.
    /// 충돌 경고는 TriggerCollisionAlert()로 켠다 (나중에 진행 코드가 부를 자리. 개발 중에는 화면을 보고 F9).
    /// </summary>
    public sealed class P2NavScreen : P2ScreenSurface
    {
        public enum Mode { Input, Route, Alert }

        [Tooltip("UI_P2_Screen_NavInput_01")] public Texture inputFrame;
        [Tooltip("UI_P2_Screen_StarMap_01")] public Texture routeFrame;
        [Tooltip("UI_P2_Screen_NavAlert_01")] public Texture alertFrame;

        public Mode Current { get; private set; } = Mode.Input;
        RawImage bg;
        Text inputText, message, routeText, alertText, hint;
        string input = "", pilot = "";
        bool revised, awaitingPos;   // awaitingPos: 경로 새로고침에 P1 현재 좌표가 필요 (퍼즐: P1에게 물어봐야 함)
        float focusTime;
        int blinkPhase;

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
            hint = AddText("", 8, 218, 432, 12, 7, Dim);
            SetMode(Mode.Input);
        }

        void OnEnable()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput += OnChar;
            P2TerminalScreen.SurveyCompleted += OnSurvey;
        }
        void OnDisable()
        {
            if (Keyboard.current != null) Keyboard.current.onTextInput -= OnChar;
            P2TerminalScreen.SurveyCompleted -= OnSurvey;
        }

        void OnSurvey()
        {
            Refresh();
            if (message) message.text = "NEW SURVEY TARGET: PLANET B";
        }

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
            string want = data ? data.pilotCoordinate : "";
            if (!string.IsNullOrWhiteSpace(want) && P2ScreenData.Normalize(v) != P2ScreenData.Normalize(want))
            {
                message.text = "POSITION MISMATCH - CHECK PILOT COORDINATES"; P2Sfx.Play(P2Sfx.Kind.Error, 0.6f);
                input = ""; Refresh();
                return;
            }
            pilot = v; input = ""; revised = false;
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
            bg.texture = m == Mode.Input ? inputFrame : m == Mode.Route ? routeFrame : alertFrame;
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
        }
    }
}
