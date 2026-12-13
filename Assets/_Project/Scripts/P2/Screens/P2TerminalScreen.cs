using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// 남쪽 벽 CRT: 관리자 터미널. 노션 SEQ01(탐사선 검색 → 좌표), SEQ04(오류 코드 → 기체 모델 입력 → 해결 방법),
    /// SEQ05(행성 A 최종 탐사 식별 코드 → 결과, 내비에 행성 B).
    /// 명령: HELP, SEARCH &lt;ID&gt; &lt;NAME&gt;, ERROR &lt;CODE&gt;, SURVEY &lt;CODE&gt;, RETURN &lt;CODE&gt;, PILOT LOST, CLEAR. 명령어 없이 "HX-12 WREN"이나 "SX6543"만 쳐도 찾는다.
    /// </summary>
    public sealed class P2TerminalScreen : P2ScreenSurface
    {
        [Tooltip("배경 틀 그림 (UI_P2_Screen_Terminal_01)")]
        public Texture frame;
        const int MaxLines = 16;
        const int MaxInput = 40;

        readonly List<string> lines = new List<string>();
        string input = "";
        Text outText, inText;
        float focusTime;

        public override bool WantsKeyboard => true;

        /// <summary>SEQ05 탐사 결과를 확인했을 때 (항로 내비가 행성 B 좌표를 띄운다)</summary>
        public static event Action SurveyCompleted;
        public static bool SurveyDone => (P2Progress.Surveys & 1) != 0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { SurveyCompleted = null; }

        P2ScreenData.Entry awaiting;   // 두 번째 입력(기체 모델)을 기다리는 오류 코드

        protected override void BuildContent()
        {
            if (frame) AddBackground(frame);
            var bar = AddImage(Texture2D.whiteTexture, 3, 222, 314, 12);         // 틀에 그려진 프롬프트를 덮는다
            bar.color = new Color(0.04f, 0.12f, 0.07f);
            outText = AddText("", 8, 17, 306, 203, 9, Green);
            inText = AddText("", 6, 222, 310, 12, 9, Green);
            Print("B-07 ADMIN TERMINAL  READY");
            Print("UPLINK: SEARCHING...");
            Print("");
            Print("TYPE HELP FOR COMMANDS");
            Refresh();
        }

        void OnEnable() { if (Keyboard.current != null) Keyboard.current.onTextInput += OnChar; }
        void OnDisable() { if (Keyboard.current != null) Keyboard.current.onTextInput -= OnChar; }

        protected override void OnFocusChanged(bool focused)
        {
            focusTime = Time.unscaledTime;   // 화면에 들어올 때 누른 E가 입력되지 않게
            Refresh();
        }

        void OnChar(char c)
        {
            if (!Focused || Time.unscaledTime - focusTime < 0.2f) return;
            if (c < ' ' || c > '~' || input.Length >= MaxInput) return;
            input += char.ToUpperInvariant(c);
            P2Sfx.Play(P2Sfx.Kind.Key, 0.5f);
            Refresh();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (Focused && kb != null)
            {
                if (kb.backspaceKey.wasPressedThisFrame && input.Length > 0) { input = input.Substring(0, input.Length - 1); Refresh(); }
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Submit();
            }
            if (Focused && (int)(Time.unscaledTime * 2f) % 2 != blinkPhase) { blinkPhase ^= 1; Refresh(); }
        }
        int blinkPhase;
        bool lastError;
        // 확정안 ENDING 02: P1·P2는 음성으로만 이어져 있어 조종사가 "기체 잃었다"고 하면 관제가 직접 신호 상실을 기록한다 (P1 SIGNAL LOST? 버튼과 짝)
        bool confirmLost;

        void Pilot(string q)
        {
            if (P2ScreenData.Normalize(q) != P2ScreenData.Normalize("LOST")) { Print("USAGE: PILOT LOST"); lastError = true; return; }
            if (P2Progress.PilotLost) { Print("PILOT SIGNAL ALREADY LOST."); return; }
            if (P2Progress.ReturnSignalSent) { Print("PILOT LINK ACTIVE - AUTO RETURN IN PROGRESS."); lastError = true; return; }
            Print("CONFIRM PILOT SIGNAL LOST?");
            Print("THIS ENDS THE MISSION.  Y / N");
            confirmLost = true;
        }

        void ConfirmLost(string a)
        {
            confirmLost = false;
            if (a == "Y" || a == "YES")
            {
                Print("PILOT LINK TERMINATED.");
                Print("PILOT SIGNAL LOST.");
                P2Progress.PilotLost = true; P2Progress.Notify();
            }
            else Print("CANCELLED.");
        }

        void Submit()
        {
            string cmd = input.Trim();
            input = "";
            if (cmd.Length > 0) { Print("> " + cmd); Execute(cmd); P2Sfx.Play(lastError ? P2Sfx.Kind.Error : P2Sfx.Kind.Enter, 0.6f); lastError = false; }
            Refresh();
        }

        void Execute(string cmd)
        {
            var parts = cmd.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            string head = parts[0], rest = parts.Length > 1 ? parts[1] : "";
            switch (head)
            {
                case "HELP":
                    Print("COMMANDS");
                    Print("  SEARCH <ID> <NAME>   VESSEL RECORD");
                    Print("  ERROR <CODE>         FAULT LOOKUP");
                    Print("  SURVEY <CODE>        PLANET SURVEY RESULT");
                    Print("  RETURN <CODE>        RETURN APPROVAL");
                    Print("  PILOT LOST           REPORT PILOT SIGNAL LOST");
                    Print("  CLEAR                CLEAR SCREEN");
                    return;
                case "CLEAR": lines.Clear(); return;
                case "SEARCH": Search(rest); return;
                case "ERROR": Error(rest); return;
                case "SURVEY": Survey(rest); return;
                case "RETURN": Return(rest); return;
                case "PILOT": Pilot(rest); return;
            }
            if (confirmLost) { ConfirmLost(cmd); return; }
            if (awaiting != null) { FollowUp(cmd); return; }
            // 노션: "터미널에 HX-12 WREN 입력하면 좌표 출력" → 명령어 없이도 받는다
            if (data && P2ScreenData.Find(data.vessels, cmd) != null) { Search(cmd); return; }
            if (data && P2ScreenData.Find(data.errors, cmd) != null) { Error(cmd); return; }
            if (data && !string.IsNullOrWhiteSpace(data.surveyCode) && P2ScreenData.Normalize(cmd) == P2ScreenData.Normalize(data.surveyCode)) { Survey(cmd); return; }
            if (data && P2ScreenData.Find(data.surveys, cmd) != null) { Survey(cmd); return; }
            if (data && P2ScreenData.Find(data.planets, cmd) != null) { Search(cmd); return; }
            if (cmd.StartsWith("HX")) { Search(cmd); return; }        // "HX-12"만 쳐도 이름이 필요하다고 안내
            Print("UNKNOWN COMMAND. TYPE HELP."); lastError = true;
        }

        void Search(string q)
        {
            if (q.Length == 0) { Print("USAGE: SEARCH <ID> <NAME>"); return; }
            var e = data ? P2ScreenData.Find(data.vessels, q) ?? P2ScreenData.Find(data.planets, q) : null;
            if (e != null) { Print(e.response); return; }
            // ID만 쳤을 때: 이름까지 필요하다고 알려 준다 (이름은 복도 현황판에 있음)
            string n = P2ScreenData.Normalize(q);
            if (data && data.vessels != null)
                foreach (var v in data.vessels)
                    if (v != null && P2ScreenData.Normalize(v.key).StartsWith(n) && n.Length >= 3)
                    { Print("ID AND VESSEL NAME REQUIRED."); lastError = true; return; }
            // "KE-447"처럼 행성 이름 앞부분: 비슷한 행성들을 알려 준다 (확정안 SEQ06: C/D 구분)
            if (data && data.planets != null && n.Length >= 3)
            {
                var hits = new List<string>();
                foreach (var pl in data.planets)
                    if (pl != null && P2ScreenData.Normalize(pl.key).StartsWith(n)) hits.Add(pl.key);
                if (hits.Count > 0) { Print("MULTIPLE MATCHES: " + string.Join(", ", hits)); Print("SEARCH <FULL NAME>"); return; }
            }
            Print("NO RECORD: " + q); lastError = true;
        }

        void Error(string q)
        {
            if (q.Length == 0) { Print("USAGE: ERROR <CODE>"); return; }
            var e = data ? P2ScreenData.Find(data.errors, q) : null;
            if (e == null) { Print("UNKNOWN FAULT CODE: " + q); lastError = true; return; }
            Print(e.response);
            awaiting = string.IsNullOrWhiteSpace(e.followUpResponse) ? null : e;
            if (data && !string.IsNullOrWhiteSpace(data.fuelFaultCode) && P2ScreenData.Normalize(q) == P2ScreenData.Normalize(data.fuelFaultCode) && !P2Progress.FuelFaultSeen)
            { P2Progress.FuelFaultSeen = true; P2Progress.Notify(); }
        }

        // 노션 SEQ04: "복구 방법을 원한다면 해당 기체 모델을 입력하시오" → 맞으면 노브 안내
        void FollowUp(string v)
        {
            string want = awaiting.followUpKey;
            if (!string.IsNullOrWhiteSpace(want) && P2ScreenData.Normalize(v) != P2ScreenData.Normalize(want))
            { Print("MODEL NOT RECOGNIZED. ENTER VESSEL MODEL."); lastError = true; return; }
            Print(awaiting.followUpResponse);
            awaiting = null;
        }

        void Survey(string q)
        {
            if (q.Length == 0) { Print("USAGE: SURVEY <CODE>"); return; }
            if (data && data.surveys != null && data.surveys.Length > 0)
            {
                // 확정안: 행성마다 식별 코드가 따로 (A44202 → 행성 A 부적합, B447D1 → KE-447D 적합)
                int idx = -1;
                for (int i = 0; i < data.surveys.Length; i++)
                    if (data.surveys[i] != null && P2ScreenData.Normalize(data.surveys[i].key) == P2ScreenData.Normalize(q)) idx = i;
                if (idx < 0) { Print("NO SURVEY DATA: " + q); lastError = true; return; }
                Print(data.surveys[idx].response);
                int bit = 1 << idx;
                if ((P2Progress.Surveys & bit) == 0)
                {
                    P2Progress.Surveys |= bit;
                    if (idx == 0) SurveyCompleted?.Invoke();
                    P2Progress.Notify();
                }
                return;
            }
            string want = data ? data.surveyCode : "";
            if (!string.IsNullOrWhiteSpace(want) && P2ScreenData.Normalize(q) != P2ScreenData.Normalize(want))
            { Print("NO SURVEY DATA: " + q); lastError = true; return; }
            Print(data ? data.surveyResult : "[DATA PENDING]");
            if (!SurveyDone) { P2Progress.Surveys |= 1; SurveyCompleted?.Invoke(); P2Progress.Notify(); }
        }

        // 확정안 SEQ08: P1이 REBOOT 후 받은 RT-2751 → 승인 → 업링크 레버로 귀환 신호
        void Return(string q)
        {
            if (q.Length == 0) { Print("USAGE: RETURN <CODE>"); return; }
            string want = data ? data.returnCode : "";
            if (string.IsNullOrWhiteSpace(want) || P2ScreenData.Normalize(q) != P2ScreenData.Normalize(want))
            { Print("INVALID RETURN CODE: " + q); lastError = true; return; }
            Print(data.returnResponse);
            if (!P2Progress.ReturnAuthorized) { P2Progress.ReturnAuthorized = true; P2Progress.Notify(); }
        }

        void Print(string text)
        {
            foreach (var l in (text ?? "").Replace("\r", "").Split('\n')) lines.Add(l);
            while (lines.Count > MaxLines) lines.RemoveAt(0);
        }

        void Refresh()
        {
            if (!outText) return;
            outText.text = string.Join("\n", lines);
            bool cursor = Focused && blinkPhase == 0;
            inText.text = "> " + input + (cursor ? "_" : "");
        }
    }
}
