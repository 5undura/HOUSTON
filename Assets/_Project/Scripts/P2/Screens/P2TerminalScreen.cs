using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// 남쪽 벽 CRT: 관리자 터미널. 노션 SEQ01(탐사선 검색 → 좌표), SEQ04(오류 코드 → 기체 모델 → 해결 방법),
    /// SEQ05·06(탐사 식별 코드 → 결과), SEQ08(귀환 코드 → 승인), ENDING 02(조종사 신호 상실 기록).
    ///
    /// 2026-12-17 "실제 터미널 같아 어렵다" → 명령어 터미널은 그대로 두고 다른 게임 방식으로 돕는다:
    ///  - 위쪽 명령 칩 줄: 쓸 수 있는 명령이 늘 보이고, 치는 중인 명령에 불이 들어온다 (Hacknet식 상시 키 안내)
    ///  - 흐린 자동완성: "SE" → "ARCH HX-00 NAME"이 흐리게, Tab으로 채움 (셸 Tab 완성)
    ///  - 코드만 쳐도 찾는다: "HX-12 WREN", "SX6543" (Her Story식 검색어만 입력)
    ///  - 처음엔 "SEARCH "가 미리 입력돼 있다 (Her Story가 MURDER를 미리 넣어 둔 것처럼)
    ///  - ↑↓ 이전 명령 다시 부르기, 오타("SERCH")는 가장 가까운 명령으로
    ///  - 무전으로 불러 줄 값(좌표·코드)은 주황으로
    ///  - 애니메이션: 켤 때 위→아래 쓸기, 결과 타자 출력, 틀리면 입력줄 흔들림·빨간 번쩍
    /// </summary>
    public sealed class P2TerminalScreen : P2ScreenSurface
    {
        [Tooltip("배경 틀 그림 (UI_P2_Screen_Terminal_01)")]
        public Texture frame;
        const int MaxLines = 15;
        const int MaxInput = 32;

        struct Cmd { public string name, arg; }
        static readonly Cmd[] Cmds =
        {
            new Cmd { name = "SEARCH", arg = "HX-00 NAME" },
            new Cmd { name = "ERROR",  arg = "SX0000" },
            new Cmd { name = "SURVEY", arg = "A00000" },
            new Cmd { name = "RETURN", arg = "RT-0000" },
            new Cmd { name = "PILOT",  arg = "LOST" },
        };

        readonly List<string> lines = new List<string>();
        readonly List<string> history = new List<string>();
        int historyIndex = -1;
        string input = "SEARCH ";
        float focusTime;
        int blinkPhase;
        bool lastError;
        bool confirmLost;
        P2ScreenData.Entry awaiting;    // 오류 코드 뒤 기체 모델을 기다리는 중

        Text outText, inText;
        readonly RawImage[] chipBg = new RawImage[5];
        readonly Text[] chipText = new Text[5];
        RawImage inFill, wipe, wipeLine;

        // 애니메이션
        const float WipeTime = 0.35f, TypeSpeed = 480f, ShakeTime = 0.35f;
        float wipeStart = -10f, shakeStart = -10f, flashStart = -10f, lastTick;
        int stable;          // 이 줄까지는 다 보인 상태, 그 뒤는 타자 출력 중
        float shown;         // 타자 출력 중인 글자 수

        public override bool WantsKeyboard => true;
        public override string FocusHint => "TAB 자동완성|ENTER 실행|ESC 나가기";

        /// <summary>SEQ05 탐사 결과를 확인했을 때 (항로 내비가 행성 B 좌표를 띄운다)</summary>
        public static event Action SurveyCompleted;
        public static bool SurveyDone => (P2Progress.Surveys & 1) != 0;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { SurveyCompleted = null; }

        static readonly Color Panel = new Color(0.04f, 0.12f, 0.07f);
        static readonly Color Dark = new Color(0.02f, 0.06f, 0.035f);
        const string EchoHex = "#7FBF8C", GhostHex = "#3E7F4F", AmberHex = "#FFB84D", RedHex = "#FF6A5A";

        protected override void BuildContent()
        {
            var pixel = Resources.Load<Font>("P1/Fonts/GalmuriMono11");
            if (pixel) UIFont = pixel;
            if (frame) AddBackground(frame);

            // 명령 칩 줄
            float x = 8;
            for (int i = 0; i < Cmds.Length; i++)
            {
                float w = Cmds[i].name.Length * 6 + 12;
                chipBg[i] = AddImage(Texture2D.whiteTexture, x, 18, w, 13);
                chipText[i] = AddText(Cmds[i].name, x, 18, w, 13, 11, Green, TextAnchor.MiddleCenter);
                x += w + 4;
            }
            AddText("HELP", 270, 18, 44, 13, 11, Dim, TextAnchor.MiddleRight);

            outText = AddText("", 8, 36, 306, 182, 11, Green);
            outText.lineSpacing = 0.95f;
            inFill = AddImage(Texture2D.whiteTexture, 3, 220, 314, 14);   // 틀에 그려진 프롬프트를 덮는다
            inFill.color = Panel;
            inText = AddText("", 6, 220, 310, 14, 11, Green, TextAnchor.MiddleLeft);

            wipe = AddImage(Texture2D.whiteTexture, 0, 0, frameSize.x, frameSize.y); wipe.color = Color.black;
            wipeLine = AddImage(Texture2D.whiteTexture, 0, 0, frameSize.x, 2); wipeLine.color = new Color(0.7f, 1f, 0.75f, 0.9f);
            wipe.enabled = wipeLine.enabled = false;

            Print("B-07 ADMIN TERMINAL  READY");
            Print("UPLINK: SEARCHING...");
            Print("");
            stable = lines.Count;
            Refresh();
        }

        void OnEnable() { if (Keyboard.current != null) Keyboard.current.onTextInput += OnChar; }
        void OnDisable() { if (Keyboard.current != null) Keyboard.current.onTextInput -= OnChar; }

        protected override void OnFocusChanged(bool focused)
        {
            focusTime = Time.unscaledTime;   // 화면에 들어올 때 누른 E가 입력되지 않게
            if (focused) { wipeStart = Time.unscaledTime; P2Sfx.Play(P2Sfx.Kind.Enter, 0.35f); }
            Refresh();
        }

        void OnChar(char c)
        {
            if (!Focused || Time.unscaledTime - focusTime < 0.2f) return;
            if (c < ' ' || c > '~' || input.Length >= MaxInput) return;
            if (c == ' ' && (input.Length == 0 || input.EndsWith(" "))) return;
            input += char.ToUpperInvariant(c);
            historyIndex = -1;
            P2Sfx.Play(P2Sfx.Kind.Key, 0.5f);
            Refresh();
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (Focused && kb != null)
            {
                if (kb.backspaceKey.wasPressedThisFrame && input.Length > 0) { input = input.Substring(0, input.Length - 1); Refresh(); }
                if (kb.tabKey.wasPressedThisFrame) Complete();
                if (kb.upArrowKey.wasPressedThisFrame) Recall(+1);
                if (kb.downArrowKey.wasPressedThisFrame) Recall(-1);
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Submit();
            }
            if (Focused && (int)(Time.unscaledTime * 2f) % 2 != blinkPhase) { blinkPhase ^= 1; Refresh(); }
            if (outText) Animate();
        }

        // ---------- 입력 돕기 ----------

        static int MatchCmd(string head)
        {
            if (head.Length == 0) return -1;
            for (int i = 0; i < Cmds.Length; i++) if (Cmds[i].name.StartsWith(head)) return i;
            return -1;
        }

        // 흐린 글씨로 보여 줄 나머지
        string Ghost()
        {
            if (confirmLost) return input.Length == 0 ? "Y / N" : "";
            if (awaiting != null && input.Length == 0) return "MODEL";
            int sp = input.IndexOf(' ');
            if (sp < 0)
            {
                int i = MatchCmd(input);
                if (i < 0) return input.Length == 0 ? "SEARCH HX-00 NAME" : "";
                return Cmds[i].name.Substring(input.Length) + " " + Cmds[i].arg;
            }
            string head = input.Substring(0, sp), rest = input.Substring(sp + 1);
            for (int i = 0; i < Cmds.Length; i++)
                if (Cmds[i].name == head && rest.Length == 0) return Cmds[i].arg;
            return "";
        }

        void Complete()
        {
            if (confirmLost || awaiting != null) return;
            if (input.IndexOf(' ') >= 0) { if (input == "PILOT ") { input += "LOST"; Refresh(); } return; }
            int i = MatchCmd(input);
            if (i < 0) return;
            input = Cmds[i].name + " ";
            P2Sfx.Play(P2Sfx.Kind.Key, 0.6f);
            Refresh();
        }

        void Recall(int dir)
        {
            if (history.Count == 0) return;
            historyIndex = Mathf.Clamp(historyIndex + dir, -1, history.Count - 1);
            input = historyIndex < 0 ? "" : history[history.Count - 1 - historyIndex];
            P2Sfx.Play(P2Sfx.Kind.Key, 0.4f);
            Refresh();
        }

        // 오타 허용: 한두 글자 틀린 명령은 가장 가까운 명령으로 ("SERCH" → SEARCH)
        static string FixHead(string head)
        {
            if (head.Length < 4) return head;
            foreach (var c in Cmds) if (c.name == head) return head;
            string best = head; int bestD = 3;
            foreach (var c in Cmds) { int d = Distance(head, c.name); if (d < bestD) { bestD = d; best = c.name; } }
            return best;
        }

        static int Distance(string a, string b)
        {
            var d = new int[a.Length + 1, b.Length + 1];
            for (int i = 0; i <= a.Length; i++) d[i, 0] = i;
            for (int j = 0; j <= b.Length; j++) d[0, j] = j;
            for (int i = 1; i <= a.Length; i++)
                for (int j = 1; j <= b.Length; j++)
                    d[i, j] = Mathf.Min(Mathf.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            return d[a.Length, b.Length];
        }

        // ---------- 실행 ----------

        void Submit()
        {
            string cmd = input.Trim();
            input = "";
            historyIndex = -1;
            if (cmd.Length > 0)
            {
                if (history.Count == 0 || history[history.Count - 1] != cmd) history.Add(cmd);
                FinishTyping();
                Print("<color=" + EchoHex + ">> " + cmd + "</color>");
                FinishTyping();          // 친 명령 줄은 바로 보이고, 결과만 타자 출력
                Execute(cmd);
                P2Sfx.Play(lastError ? P2Sfx.Kind.Error : P2Sfx.Kind.Enter, 0.6f);
                if (lastError) shakeStart = flashStart = Time.unscaledTime;
                lastError = false;
            }
            Refresh();
        }

        void Execute(string cmd)
        {
            cmd = cmd.Trim().ToUpperInvariant();
            if (cmd.Length == 0) return;
            if (confirmLost) { ConfirmLost(cmd); return; }
            var parts = cmd.Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
            string head = FixHead(parts[0]), rest = parts.Length > 1 ? parts[1].Trim() : "";
            switch (head)
            {
                case "HELP":
                    Print("SEARCH <ID NAME>   VESSEL / PLANET RECORD");
                    Print("ERROR  <CODE>      FAULT LOOKUP");
                    Print("SURVEY <CODE>      SURVEY RESULT");
                    Print("RETURN <CODE>      RETURN APPROVAL");
                    Print("PILOT LOST         PILOT SIGNAL LOST");
                    Print("CODES ALONE WORK TOO.  TAB = COMPLETE");
                    return;
                case "CLEAR": lines.Clear(); stable = 0; return;
                case "SEARCH": awaiting = null; Search(rest); return;
                case "ERROR": awaiting = null; Error(rest); return;
                case "SURVEY": awaiting = null; Survey(rest); return;
                case "RETURN": awaiting = null; Return(rest); return;
                case "PILOT": awaiting = null; Pilot(rest); return;
            }
            if (awaiting != null && (data == null || P2ScreenData.Find(data.errors, cmd) == null)) { FollowUp(cmd); return; }
            // 노션: "터미널에 HX-12 WREN 입력하면 좌표 출력" → 명령어 없이도 받는다
            if (data && P2ScreenData.Find(data.vessels, cmd) != null) { Search(cmd); return; }
            if (data && P2ScreenData.Find(data.errors, cmd) != null) { Error(cmd); return; }
            if (data && !string.IsNullOrWhiteSpace(data.surveyCode) && P2ScreenData.Normalize(cmd) == P2ScreenData.Normalize(data.surveyCode)) { Survey(cmd); return; }
            if (data && P2ScreenData.Find(data.surveys, cmd) != null) { Survey(cmd); return; }
            if (data && P2ScreenData.Find(data.planets, cmd) != null) { Search(cmd); return; }
            if (data && !string.IsNullOrWhiteSpace(data.returnCode) && P2ScreenData.Normalize(cmd) == P2ScreenData.Normalize(data.returnCode)) { Return(cmd); return; }
            if (cmd.StartsWith("HX") || cmd.StartsWith("KE")) { Search(cmd); return; }
            Fail("UNKNOWN: " + cmd);
            Print("TRY  SEARCH / ERROR / SURVEY / RETURN");
        }

        void Fail(string msg) { Print("<color=" + RedHex + ">" + msg + "</color>"); lastError = true; }

        void Search(string q)
        {
            if (q.Length == 0) { Fail("SEARCH <ID NAME>   e.g. HX-00 NAME"); return; }
            var e = data ? P2ScreenData.Find(data.vessels, q) ?? P2ScreenData.Find(data.planets, q) : null;
            if (e != null) { Print(e.response); return; }
            string n = P2ScreenData.Normalize(q);
            // ID만 쳤을 때 (이름은 복도 현황판에 있음)
            if (data && data.vessels != null && n.Length >= 3)
                foreach (var v in data.vessels)
                    if (v != null && P2ScreenData.Normalize(v.key).StartsWith(n))
                    { Fail("ID + VESSEL NAME REQUIRED"); return; }
            // "KE-447"처럼 행성 이름 앞부분 (확정안 SEQ06: C/D 구분)
            if (data && data.planets != null && n.Length >= 3)
            {
                var hits = new List<string>();
                foreach (var pl in data.planets)
                    if (pl != null && P2ScreenData.Normalize(pl.key).StartsWith(n)) hits.Add(pl.key);
                if (hits.Count > 0) { Print(hits.Count + " MATCHES:  " + string.Join("  ", hits)); return; }
            }
            Fail("NO RECORD: " + q);
        }

        void Error(string q)
        {
            if (q.Length == 0) { Fail("ERROR <CODE>   e.g. SX0000"); return; }
            var e = data ? P2ScreenData.Find(data.errors, q) : null;
            if (e == null) { Fail("UNKNOWN FAULT CODE: " + q); return; }
            Print(e.response);
            awaiting = string.IsNullOrWhiteSpace(e.followUpResponse) ? null : e;
            if (data && !string.IsNullOrWhiteSpace(data.fuelFaultCode) && P2ScreenData.Normalize(q) == P2ScreenData.Normalize(data.fuelFaultCode) && !P2Progress.FuelFaultSeen)
            { P2Progress.FuelFaultSeen = true; P2Progress.Notify(); }
        }

        // 노션 SEQ04: 기체 모델을 넣으면 노브 안내
        void FollowUp(string v)
        {
            string want = awaiting.followUpKey;
            if (!string.IsNullOrWhiteSpace(want) && P2ScreenData.Normalize(v) != P2ScreenData.Normalize(want))
            { Fail("MODEL NOT RECOGNIZED: " + v); return; }
            Print(awaiting.followUpResponse);
            awaiting = null;
        }

        void Survey(string q)
        {
            if (q.Length == 0) { Fail("SURVEY <CODE>   e.g. A00000"); return; }
            if (data && data.surveys != null && data.surveys.Length > 0)
            {
                // 확정안: 행성마다 식별 코드가 따로 (A44202 → 행성 A 부적합, B447D1 → KE-447D 적합)
                int idx = -1;
                for (int i = 0; i < data.surveys.Length; i++)
                    if (data.surveys[i] != null && P2ScreenData.Normalize(data.surveys[i].key) == P2ScreenData.Normalize(q)) idx = i;
                if (idx < 0) { Fail("NO SURVEY DATA: " + q); return; }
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
            { Fail("NO SURVEY DATA: " + q); return; }
            Print(data ? data.surveyResult : "[DATA PENDING]");
            if (!SurveyDone) { P2Progress.Surveys |= 1; SurveyCompleted?.Invoke(); P2Progress.Notify(); }
        }

        // 확정안 SEQ08: P1이 REBOOT 후 받은 RT-2751 → 승인 → 업링크 레버로 귀환 신호
        void Return(string q)
        {
            if (q.Length == 0) { Fail("RETURN <CODE>   e.g. RT-0000"); return; }
            string want = data ? data.returnCode : "";
            if (string.IsNullOrWhiteSpace(want) || P2ScreenData.Normalize(q) != P2ScreenData.Normalize(want))
            { Fail("INVALID RETURN CODE: " + q); return; }
            Print(data.returnResponse);
            if (!P2Progress.ReturnAuthorized) { P2Progress.ReturnAuthorized = true; P2Progress.Notify(); }
        }

        // 확정안 ENDING 02: 조종사가 "기체 잃었다"고 하면 관제가 직접 신호 상실을 기록한다 (P1 SIGNAL LOST? 버튼과 짝)
        void Pilot(string q)
        {
            if (P2ScreenData.Normalize(q) != P2ScreenData.Normalize("LOST")) { Fail("PILOT LOST"); return; }
            if (P2Progress.PilotLost) { Print("PILOT SIGNAL ALREADY LOST."); return; }
            if (P2Progress.ReturnSignalSent) { Fail("PILOT LINK ACTIVE - AUTO RETURN"); return; }
            Print("<color=" + RedHex + ">CONFIRM PILOT SIGNAL LOST?</color>");
            Print("<color=" + RedHex + ">THIS ENDS THE MISSION.  Y / N</color>");
            confirmLost = true;
        }

        void ConfirmLost(string a)
        {
            confirmLost = false;
            if (a == "Y" || a == "YES")
            {
                Print("PILOT LINK TERMINATED.");
                Print("<color=" + RedHex + ">PILOT SIGNAL LOST.</color>");
                P2Progress.PilotLost = true; P2Progress.Notify();
            }
            else Print("CANCELLED.");
        }

        // ---------- 출력 ----------

        void Print(string text)
        {
            foreach (var l in (text ?? "").Replace("\r", "").Split('\n')) lines.Add(Highlight(l));
            while (lines.Count > MaxLines) { lines.RemoveAt(0); stable = Mathf.Max(0, stable - 1); }
        }

        // 무전으로 불러 줄 값(좌표·코드·각도)과 "> 할 일" 줄은 주황으로
        static readonly System.Text.RegularExpressions.Regex Key = new System.Text.RegularExpressions.Regex(
            @"(?<![A-Z0-9-])([A-H]-\d{1,2}|[A-Z]{2}-\d{3,4}[A-Z]?|[A-Z]{1,2}\d{4,5}[A-Z0-9]?|\d{2,3}°)(?![A-Z0-9])");
        static string Highlight(string l)
        {
            if (l.Contains("<color")) return l;
            if (l.StartsWith("> ")) return "<color=" + AmberHex + ">" + l + "</color>";   // 데이터의 "> 할 일" 줄
            return Key.Replace(l, m => m.Value == "B-07" ? m.Value : "<color=" + AmberHex + ">" + m.Value + "</color>");
        }

        void FinishTyping() { stable = lines.Count; shown = 0f; }

        void Animate()
        {
            float now = Time.unscaledTime;
            float w = (now - wipeStart) / WipeTime;
            bool wiping = w >= 0f && w < 1f;
            wipe.enabled = wipeLine.enabled = wiping;
            if (wiping)
            {
                float y = Mathf.SmoothStep(0f, frameSize.y, w);
                Place(wipe.rectTransform, 0, y, frameSize.x, frameSize.y - y);
                Place(wipeLine.rectTransform, 0, y - 1, frameSize.x, 2);
            }
            bool typing = false;
            if (stable < lines.Count && !wiping)
            {
                shown += TypeSpeed * Time.unscaledDeltaTime;
                if (now - lastTick > 0.045f) { lastTick = now; P2Sfx.Play(P2Sfx.Kind.Key, 0.15f); }
                if (shown >= PlainLength(stable)) FinishTyping();
                typing = true;
            }
            float sh = (now - shakeStart) / ShakeTime;
            float dx = sh >= 0f && sh < 1f ? Mathf.Sin(sh * 40f) * 4f * (1f - sh) : 0f;
            Place(inText.rectTransform, 6 + dx, 220, 310, 14);
            float fl = (now - flashStart) / 0.3f;
            inFill.color = fl >= 0f && fl < 1f ? Color.Lerp(new Color(0.4f, 0.07f, 0.05f), Panel, fl) : Panel;
            if (typing || wiping || dx != 0f || (fl >= 0f && fl < 1.2f)) Refresh();
        }

        static string Plain(string s) => System.Text.RegularExpressions.Regex.Replace(s, "<.*?>", "");
        int PlainLength(int from) { int n = 0; for (int i = from; i < lines.Count; i++) n += Plain(lines[i]).Length + 1; return n; }

        // 타자 출력 중인 줄은 보인 글자까지만 (그 줄만 색 태그를 지우고 자른다)
        string Body()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < stable && i < lines.Count; i++) sb.Append(lines[i]).Append('\n');
            int left = Mathf.FloorToInt(shown);
            for (int i = stable; i < lines.Count && left > 0; i++)
            {
                string p = Plain(lines[i]);
                if (left > p.Length) { sb.Append(lines[i]).Append('\n'); left -= p.Length + 1; }
                else { sb.Append(p.Substring(0, left)).Append('_'); left = 0; }
            }
            return sb.ToString();
        }

        void Refresh()
        {
            if (!outText) return;
            outText.text = Body();
            bool cursor = Focused && blinkPhase == 0;
            string ghost = Focused ? Ghost() : "";
            inText.text = "> " + input + (cursor ? "_" : "") +
                          (ghost.Length > 0 ? "<color=" + GhostHex + ">" + ghost + "</color>" : "");

            // 치는 중인 명령 칩에 불
            int sp = input.IndexOf(' ');
            string head = sp < 0 ? input : input.Substring(0, sp);
            int on = confirmLost ? 4 : awaiting != null ? 1 : sp < 0 ? MatchCmd(head) : Array.FindIndex(Cmds, c => c.name == FixHead(head));
            for (int i = 0; i < chipBg.Length; i++)
            {
                bool lit = i == on;
                chipBg[i].color = lit ? (i == 4 ? Red : Green) : Panel;
                chipText[i].color = lit ? Dark : (i == 4 ? Red * 0.8f : Dim * 1.4f);
            }
        }
    }
}
