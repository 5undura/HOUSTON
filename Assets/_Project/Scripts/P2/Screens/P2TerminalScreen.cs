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
    ///
    /// 2026-12-18 리뷰 반영: 처음 볼 때만 화면 암전(이후엔 주사선만), 코드가 처음 받아들여지면 주황 번쩍 + 낮은 두 음,
    /// 흔들림·번쩍은 픽셀 계단, 타자 틱은 줄마다 한 번, 한글 입력 상태여도 키 위치로 입력, 글자 크기 12(픽셀 폰트 정확히 2배)
    /// </summary>
    public sealed class P2TerminalScreen : P2ScreenSurface
    {
        [Tooltip("배경 틀 그림 (UI_P2_Screen_Terminal_01)")]
        public Texture frame;
        const int MaxLines = 13;
        const int LineChars = 51;   // 306px / 6px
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
        // Entry가 [Serializable]이라 Unity가 빈 인스턴스를 채워 넣어 첫 포커스부터 "모델 대기"였음 (2026-12-18 QA) → 직렬화 제외
        [NonSerialized] P2ScreenData.Entry awaiting;    // 오류 코드 뒤 기체 모델을 기다리는 중
        string draft = "";   // ↑로 기록을 부르기 전에 치던 것

        readonly List<int> plainLen = new List<int>();   // 줄마다 태그를 뺀 글자 수 (매 프레임 정규식 안 돌게)
        Text outText, inText;
        readonly RawImage[] chipBg = new RawImage[5];
        readonly Text[] chipText = new Text[5];
        RawImage inFill, wipe, wipeLine;

        // 애니메이션
        const float WipeTime = 0.35f, ScanTime = 0.14f, TypeSpeed = 480f;
        static readonly int[] ShakeSteps = { 3, -3, 2, -2, 1, 0 };   // 30ms씩, 정수 픽셀
        float wipeStart = -10f, wipeLen = WipeTime, shakeStart = -10f, flashStart = -10f, okStart = -10f;
        bool booted;
        int okChip = -1;
        int lastShownInt = -1, tickedLine = -1;
        float backHeld;
        readonly System.Text.StringBuilder sb = new System.Text.StringBuilder();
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
                chipText[i] = AddText(Cmds[i].name, x, 18, w, 13, 12, Green, TextAnchor.MiddleCenter);
                chipText[i].verticalOverflow = VerticalWrapMode.Overflow;      // 글자 12의 줄 높이(16)가 칩(13)보다 커서 잘렸음
                chipText[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                x += w + 4;
            }
            AddText("HELP", 270, 18, 44, 13, 12, Dim, TextAnchor.MiddleRight).verticalOverflow = VerticalWrapMode.Overflow;

            outText = AddText("", 8, 36, 306, 182, 12, Green);
            outText.lineSpacing = 0.85f;
            inFill = AddImage(Texture2D.whiteTexture, 3, 220, 314, 14);   // 틀에 그려진 프롬프트를 덮는다
            inFill.color = Panel;
            inText = AddText("", 10, 220, 306, 14, 12, Green, TextAnchor.MiddleLeft);
            inText.verticalOverflow = VerticalWrapMode.Overflow;

            wipe = AddImage(Texture2D.whiteTexture, 0, 0, frameSize.x, frameSize.y); wipe.color = Color.black;
            wipeLine = AddImage(Texture2D.whiteTexture, 0, 0, frameSize.x, 2); wipeLine.color = new Color(0.7f, 1f, 0.75f, 0.9f);
            wipe.enabled = wipeLine.enabled = false;

            Print("B-07 ADMIN TERMINAL  READY");
            // 2026-12-20 사용자: 내비와 터미널에 뭘 넣는지 헷갈린다 → 첫 화면에 한 줄씩
            Print("입력: <color=" + AmberHex + ">탐사선 이름 · 코드</color>");
            Print("좌표 → 가운데 항로 화면");
            Print("");
            stable = lines.Count;
            Refresh();
        }

        protected override void OnFocusChanged(bool focused)
        {
            focusTime = Time.unscaledTime;   // 화면에 들어올 때 누른 E가 입력되지 않게
            if (focused)
            {
                // 처음 볼 때만 화면 전체 암전, 다시 볼 때는 밝은 주사선만 빠르게 (좌표 다시 보러 올 때 답답하지 않게)
                wipeStart = Time.unscaledTime; wipeLen = booted ? ScanTime : WipeTime; booted = true;
            }
            else
            {
                // 나가면 묻던 것은 취소 (리뷰: Y/N 확인이 남아 나중 입력을 먹거나, 귀환 뒤 Y로 엔딩 02가 났음)
                if (confirmLost) { confirmLost = false; Print("취소."); FinishTyping(); }
                awaiting = null;
            }
            Refresh();
        }

        void OnChar(char c)
        {
            if (!Focused || Time.unscaledTime - focusTime < 0.2f) return;
            if (input.Length >= MaxInput) { shakeStart = Time.unscaledTime; return; }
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
                foreach (var ch in TypedKeys(kb)) OnChar(ch);
                // 백스페이스: 누르고 있으면 0.4초 뒤부터 반복
                if (kb.backspaceKey.isPressed)
                {
                    bool fire = kb.backspaceKey.wasPressedThisFrame;
                    backHeld += Time.unscaledDeltaTime;
                    if (backHeld > 0.4f) { backHeld -= 0.05f; fire = true; }
                    if (fire && input.Length > 0) { input = input.Substring(0, input.Length - 1); P2Sfx.Play(P2Sfx.Kind.Key, 0.3f, 0.9f); Refresh(); }
                }
                else backHeld = 0f;
                if (kb.tabKey.wasPressedThisFrame) Complete();
                if (kb.upArrowKey.wasPressedThisFrame) Recall(+1);
                if (kb.downArrowKey.wasPressedThisFrame) Recall(-1);
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame) Submit();
            }
            if (Focused && (int)(Time.unscaledTime * 2f) % 2 != blinkPhase) { blinkPhase ^= 1; Refresh(); }
            if (outText) Animate();
        }

        // ---------- 입력 돕기 ----------

        static Color A(Color c) { c.a = 1f; return c; }
        static int CmdIndex(string name) { for (int i = 0; i < Cmds.Length; i++) if (Cmds[i].name == name) return i; return -1; }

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
            if (historyIndex < 0 && dir < 0) return;   // 아래로 더 가면 치던 것을 지우지 않는다
            if (historyIndex < 0) draft = input;
            historyIndex = Mathf.Clamp(historyIndex + dir, -1, history.Count - 1);
            input = historyIndex < 0 ? draft : history[history.Count - 1 - historyIndex];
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

        static int[,] dist = new int[MaxInput + 2, 8];
        static int Distance(string a, string b)
        {
            if (a.Length + 1 > dist.GetLength(0) || b.Length + 1 > dist.GetLength(1)) dist = new int[a.Length + 2, b.Length + 2];
            var d = dist;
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
                int before = ProgressMask();
                Execute(cmd);
                int gained = ProgressMask() & ~before & ~64;   // PILOT LOST는 성공 신호가 아님
                if (lastError) { P2Sfx.Play(P2Sfx.Kind.Error, 0.6f); shakeStart = flashStart = Time.unscaledTime; }
                else if (gained != 0)
                {
                    // 진행이 처음 넘어간 순간만: 입력줄 주황 번쩍 + 그 명령 칩 주황 + 낮은 두 음 (문구는 안 늘림)
                    okStart = Time.unscaledTime;
                    okChip = (gained & 0x30) != 0 ? 1 : (gained & 0x08) != 0 ? 3 : (gained & 0x40) != 0 ? 4 : (gained & 0x07) != 0 ? 2 : 0;
                    P2Sfx.Play(P2Sfx.Kind.Confirm, 0.7f);
                }
                else P2Sfx.Play(P2Sfx.Kind.Enter, 0.6f);
                lastError = false;
            }
            Refresh();
        }

        int modelOk;   // 기체 모델 확인 횟수 (진행 신호용)
        static int ProgressMask(int surveys, bool fuel, bool ret, bool lost) => (surveys & 7) | (ret ? 8 : 0) | (fuel ? 16 : 0) | (lost ? 64 : 0);
        int ProgressMask() => ProgressMask(P2Progress.Surveys, P2Progress.FuelFaultSeen, P2Progress.ReturnAuthorized, P2Progress.PilotLost) | (modelOk > 0 ? 32 : 0);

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
                    Print("SEARCH <ID 이름>   탐사선·행성 기록");
                    Print("ERROR  <코드>      오류 조회");
                    Print("SURVEY <코드>      탐사 결과");
                    Print("RETURN <코드>      귀환 승인");
                    Print("PILOT LOST         조종사 신호 상실");
                    Print("코드만 쳐도 됨.  TAB = 자동완성");
                    return;
                case "CLEAR": lines.Clear(); plainLen.Clear(); stable = 0; return;
                case "SEARCH": awaiting = null; Search(rest); return;
                case "ERROR": awaiting = null; Error(rest); return;
                case "SURVEY": awaiting = null; Survey(rest); return;
                case "RETURN": awaiting = null; Return(rest); return;
                case "PILOT": awaiting = null; Pilot(rest); return;
            }
            // 기체 모델을 기다리는 중이어도 다른 코드는 그대로 받는다 (리뷰: 모델 안 넣고 넘어가면 이후 코드가 전부 "MODEL NOT RECOGNIZED")
            if (awaiting != null && (string.IsNullOrWhiteSpace(awaiting.followUpKey) || P2ScreenData.Normalize(cmd) == P2ScreenData.Normalize(awaiting.followUpKey))) { FollowUp(cmd); return; }
            // 노션: "터미널에 HX-12 WREN 입력하면 좌표 출력" → 명령어 없이도 받는다
            if (data && P2ScreenData.Find(data.vessels, cmd) != null) { Search(cmd); return; }
            if (data && P2ScreenData.Find(data.errors, cmd) != null) { Error(cmd); return; }
            if (data && !string.IsNullOrWhiteSpace(data.surveyCode) && P2ScreenData.Normalize(cmd) == P2ScreenData.Normalize(data.surveyCode)) { Survey(cmd); return; }
            if (data && P2ScreenData.Find(data.surveys, cmd) != null) { Survey(cmd); return; }
            if (data && P2ScreenData.Find(data.planets, cmd) != null) { Search(cmd); return; }
            if (data && !string.IsNullOrWhiteSpace(data.returnCode) && P2ScreenData.Normalize(cmd) == P2ScreenData.Normalize(data.returnCode)) { Return(cmd); return; }
            // 기체 모델을 기다리는 중이면 HX·KE로 시작해도 모델 답으로 받는다 (2026-12-20 플레이테스트: 검색으로 빠져 헷갈림)
            if (awaiting != null) { FollowUp(cmd); return; }
            if (cmd.StartsWith("HX") || cmd.StartsWith("KE")) { Search(cmd); return; }
            if (data && data.vessels != null && cmd.Length >= 3) foreach (var v in data.vessels) if (v != null && P2ScreenData.Normalize(v.key).EndsWith(P2ScreenData.Normalize(cmd))) { Search(cmd); return; }
            // 좌표(B-2 같은 칸 이름)는 이 화면이 아니라 항로 화면에 넣는다
            if (System.Text.RegularExpressions.Regex.IsMatch(cmd, "^[A-J] ?-? ?(10|[1-9])$")) { Fail("좌표는 가운데 항로 화면에 입력"); return; }
            Fail("알 수 없는 입력: " + cmd);
            Print("명령: SEARCH / ERROR / SURVEY / RETURN");
        }

        // 오류 줄은 타자 없이 바로 빨갛게
        void Fail(string msg) { FinishTyping(); Print("<color=" + RedHex + ">" + msg + "</color>"); FinishTyping(); lastError = true; }

        void Search(string q)
        {
            if (q.Length == 0) { Fail("SEARCH <ID 이름>   예: HX-00 NAME"); return; }
            var e = data ? P2ScreenData.Find(data.vessels, q) ?? P2ScreenData.Find(data.planets, q) : null;
            if (e != null) { Print(e.response); return; }
            string n = P2ScreenData.Normalize(q);
            // ID만 쳤을 때 (이름은 복도 현황판에 있음)
            if (data && data.vessels != null && n.Length >= 3)
                foreach (var v in data.vessels)
                    if (v != null && (P2ScreenData.Normalize(v.key).StartsWith(n) || P2ScreenData.Normalize(v.key).EndsWith(n)))   // 이름만 쳐도 (2026-12-20 플레이테스트: WREN → 기록 없음)
                    { Fail("ID와 탐사선 이름을 같이 입력"); return; }
            // "KE-447"처럼 행성 이름 앞부분 (확정안 SEQ06: C/D 구분)
            if (data && data.planets != null && n.Length >= 3)
            {
                var hits = new List<string>();
                foreach (var pl in data.planets)
                    if (pl != null && P2ScreenData.Normalize(pl.key).StartsWith(n)) hits.Add(pl.key);
                if (hits.Count > 0) { Print("검색 " + hits.Count + "건:  " + string.Join("  ", hits)); return; }
            }
            Fail("기록 없음: " + q);
        }

        void Error(string q)
        {
            if (q.Length == 0) { Fail("ERROR <코드>   예: SX0000"); return; }
            var e = data ? P2ScreenData.Find(data.errors, q) : null;
            if (e == null) { Fail("없는 오류 코드: " + q); return; }
            Print(e.response);
            awaiting = string.IsNullOrWhiteSpace(e.followUpResponse) ? null : e;
            if (awaiting != null && !P2Progress.PowerFault) { P2Progress.PowerFault = true; P2Progress.Notify(); }
            if (data && !string.IsNullOrWhiteSpace(data.fuelFaultCode) && P2ScreenData.Normalize(q) == P2ScreenData.Normalize(data.fuelFaultCode) && !P2Progress.FuelFaultSeen)
            { P2Progress.FuelFaultSeen = true; P2Progress.Notify(); }
        }

        // 노션 SEQ04: 기체 모델을 넣으면 노브 안내
        void FollowUp(string v)
        {
            string want = awaiting.followUpKey;
            if (!string.IsNullOrWhiteSpace(want) && P2ScreenData.Normalize(v) != P2ScreenData.Normalize(want))
            { Fail("등록되지 않은 기체 모델: " + v); return; }
            Print(awaiting.followUpResponse);
            awaiting = null;
            modelOk++;
            if (!P2Progress.PowerGuided) { P2Progress.PowerGuided = true; P2Progress.Notify(); }
        }

        void Survey(string q)
        {
            if (q.Length == 0) { Fail("SURVEY <코드>   예: A00000"); return; }
            if (data && data.surveys != null && data.surveys.Length > 0)
            {
                // 확정안: 행성마다 식별 코드가 따로 (A44202 → 행성 A 부적합, B447D1 → KE-447D 적합)
                int idx = -1;
                for (int i = 0; i < data.surveys.Length; i++)
                    if (data.surveys[i] != null && P2ScreenData.Normalize(data.surveys[i].key) == P2ScreenData.Normalize(q)) idx = i;
                if (idx < 0) { Fail("탐사 자료 없음: " + q); return; }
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
            { Fail("탐사 자료 없음: " + q); return; }
            Print(data ? data.surveyResult : "[DATA PENDING]");
            if (!SurveyDone) { P2Progress.Surveys |= 1; SurveyCompleted?.Invoke(); P2Progress.Notify(); }
        }

        // 확정안 SEQ08: P1이 REBOOT 후 받은 RT-2751 → 승인 → 업링크 레버로 귀환 신호
        void Return(string q)
        {
            if (q.Length == 0) { Fail("RETURN <코드>   예: RT-0000"); return; }
            string want = data ? data.returnCode : "";
            if (string.IsNullOrWhiteSpace(want) || P2ScreenData.Normalize(q) != P2ScreenData.Normalize(want))
            { Fail("잘못된 귀환 코드: " + q); return; }
            Print(data.returnResponse);
            if (!P2Progress.ReturnAuthorized) { P2Progress.ReturnAuthorized = true; P2Progress.Notify(); }
        }

        // 확정안 ENDING 02: 조종사가 "기체 잃었다"고 하면 관제가 직접 신호 상실을 기록한다 (P1 SIGNAL LOST? 버튼과 짝)
        void Pilot(string q)
        {
            if (P2ScreenData.Normalize(q) != P2ScreenData.Normalize("LOST")) { Fail("PILOT LOST 로 입력"); return; }
            if (P2Progress.PilotLost) { Print("조종사 신호는 이미 끊겼다."); return; }
            if (P2Progress.ReturnSignalSent) { Fail("조종사 연결 중 - 자동 귀환 진행"); return; }
            Print("<color=" + RedHex + ">조종사 신호 상실로 기록할까?</color>");
            Print("<color=" + RedHex + ">임무가 끝난다.  Y / N</color>");
            confirmLost = true;
        }

        void ConfirmLost(string a)
        {
            confirmLost = false;
            if ((a == "Y" || a == "YES") && P2Progress.ReturnSignalSent) { Fail("조종사 연결 중 - 자동 귀환 진행"); return; }
            if (a == "Y" || a == "YES")
            {
                Print("조종사 연결 종료.");
                Print("<color=" + RedHex + ">조종사 신호 상실.</color>");
                P2Progress.PilotLost = true; P2Progress.Notify();
            }
            else Print("취소.");
        }

        // ---------- 출력 ----------

        void Print(string text)
        {
            foreach (var raw in (text ?? "").Replace("\r", "").Split('\n'))
            {
                // 한 줄 폭을 넘으면 직접 나눈다 (자동 줄바꿈이 줄 수를 늘려 최신 줄이 잘리지 않게)
                string l = raw;
                bool tagged = l.StartsWith("<color");
                while (!tagged && Width(l) > LineChars) { int cut = CutAt(l, LineChars); Add(l.Substring(0, cut)); l = l.Substring(cut); }
                Add(l);
            }
            while (lines.Count > MaxLines) { lines.RemoveAt(0); plainLen.RemoveAt(0); stable = Mathf.Max(0, stable - 1); }
            lastShownInt = -1;
        }

        // 한글은 영문 두 칸 폭 (줄 나눔을 글자 수가 아니라 폭으로)
        static int W(char c) => c >= 0x1100 ? 2 : 1;
        static int Width(string l) { int w = 0; foreach (var c in l) w += W(c); return w; }
        static int CutAt(string l, int max) { int w = 0; for (int i = 0; i < l.Length; i++) { w += W(l[i]); if (w > max) return Mathf.Max(1, i); } return l.Length; }

        void Add(string l)
        {
            var h = Highlight(l);
            lines.Add(h);
            plainLen.Add(Plain(h).Length);
        }

        // 무전으로 불러 줄 값(좌표·코드·각도)과 "> 할 일" 줄은 주황으로
        static readonly System.Text.RegularExpressions.Regex Key = new System.Text.RegularExpressions.Regex(
            @"(?<![A-Z0-9-])([A-H]-[1-9]\d?|[A-Z]{2}-\d{3,4}[A-Z]?|[A-Z]{1,2}\d{4,5}[A-Z0-9]?|\d{2,3}°)(?![A-Z0-9])");
        static string Highlight(string l)
        {
            if (l.Contains("<color")) return l;
            if (l.StartsWith("> ")) return "<color=" + AmberHex + ">" + l + "</color>";   // 데이터의 "> 할 일" 줄
            if (l.Contains("마지막 기록")) return l;   // 마지막 기록 위치는 불러 줄 값이 아님 (주황 = 무전으로 불러 줄 값)
            return Key.Replace(l, m => m.Value == "B-07" ? m.Value : "<color=" + AmberHex + ">" + m.Value + "</color>");
        }

        void FinishTyping() { stable = lines.Count; shown = 0f; lastShownInt = -1; }

        void Animate()
        {
            float now = Time.unscaledTime;
            float w = (now - wipeStart) / wipeLen;
            bool wiping = w >= 0f && w < 1f;
            bool fullWipe = wipeLen >= WipeTime;
            wipe.enabled = wiping && fullWipe;
            wipeLine.enabled = wiping;
            if (wiping)
            {
                float y = Mathf.Floor(w * frameSize.y / 2f) * 2f;   // 2px 단위로 끊어 내려감
                if (fullWipe) Place(wipe.rectTransform, 0, y, frameSize.x, frameSize.y - y);
                Place(wipeLine.rectTransform, 0, y - 1, frameSize.x, 2);
            }

            bool changed = false;
            if (stable < lines.Count && !(wiping && fullWipe))
            {
                shown += TypeSpeed * Time.unscaledDeltaTime;
                int cur = CurrentTypingLine();
                if (cur != tickedLine) { tickedLine = cur; P2Sfx.Play(P2Sfx.Kind.Key, 0.3f); }   // 줄이 시작될 때마다 한 번
                if (shown >= PlainLength(stable)) FinishTyping();
                int si = Mathf.FloorToInt(shown);
                if (si != lastShownInt) { lastShownInt = si; changed = true; }
            }
            else tickedLine = -1;

            // 틀림: 정수 픽셀 계단 흔들림 + 빨강이 3단계로 꺼짐
            int step = Mathf.FloorToInt((now - shakeStart) / 0.03f);
            float dx = step >= 0 && step < ShakeSteps.Length ? ShakeSteps[step] : 0f;
            Place(inText.rectTransform, 10 + dx, 220, 306, 14);   // 6이면 베젤 모서리에 ">"가 가려졌음
            float fl = now - flashStart, ok = now - okStart;
            Color fill = Panel;
            if (fl >= 0f && fl < 0.24f) fill = Color.Lerp(new Color(0.4f, 0.07f, 0.05f), Panel, Mathf.Floor(fl / 0.08f) / 3f);
            else if (ok >= 0f && ok < 0.4f) fill = Color.Lerp(new Color(0.25f, 0.16f, 0.04f), Panel, Mathf.Floor(ok / 0.1f) / 4f);
            inFill.color = fill;
            if (ok >= 0f && ok < 0.7f) changed = true;               // 칩 주황 유지
            else if (okChip >= 0) { okChip = -1; changed = true; }
            if (changed) Refresh();
        }

        static readonly System.Text.RegularExpressions.Regex Tag = new System.Text.RegularExpressions.Regex("</?color[^>]*>");
        static string Plain(string s) => Tag.Replace(s, "");
        int PlainLength(int from) { int n = 0; for (int i = from; i < lines.Count; i++) n += plainLen[i] + 1; return n; }
        int CurrentTypingLine()
        {
            int left = Mathf.FloorToInt(shown);
            for (int i = stable; i < lines.Count; i++) { if (left <= plainLen[i]) return i; left -= plainLen[i] + 1; }
            return lines.Count;
        }

        // 타자 출력 중인 줄은 보인 글자까지만 (줄 전체 색은 유지)
        string Body()
        {
            sb.Length = 0;
            for (int i = 0; i < stable && i < lines.Count; i++) sb.Append(lines[i]).Append('\n');
            int left = Mathf.FloorToInt(shown);
            for (int i = stable; i < lines.Count && left > 0; i++)
            {
                if (left > plainLen[i]) { sb.Append(lines[i]).Append('\n'); left -= plainLen[i] + 1; continue; }
                string l = lines[i], p = Plain(l);
                bool whole = l.StartsWith("<color") && l.EndsWith("</color>") && l.IndexOf("<color", 1) < 0;
                if (whole) sb.Append(l, 0, l.IndexOf('>') + 1).Append(p, 0, left).Append("</color>");
                else sb.Append(p, 0, left);
                sb.Append('_');
                left = 0;
            }
            return sb.ToString();
        }

        void Refresh()
        {
            if (!outText) return;
            outText.text = Body();
            bool cursor = Focused && blinkPhase == 0;
            string ghost = Focused ? Ghost() : "";
            // 커서가 꺼질 때도 자리를 차지해 흐린 글자가 흔들리지 않게
            inText.text = "> " + input + (Focused ? (cursor ? "_" : "<color=#00000000>_</color>") : "") +
                          (ghost.Length > 0 ? "<color=" + GhostHex + ">" + ghost + "</color>" : "");

            // 치는 중인 명령 칩에 불
            int sp = input.IndexOf(' ');
            string head = sp < 0 ? input : input.Substring(0, sp);
            int on = !Focused ? -1 : confirmLost ? 4 : awaiting != null ? 1 : sp < 0 ? MatchCmd(head) : CmdIndex(FixHead(head));
            for (int i = 0; i < chipBg.Length; i++)
            {
                bool okLit = i == okChip, lit = i == on;
                // 켜진 칩: 꽉 찬 밝은 초록은 화면 발광에서 하얗게 날아감 → 어둡게 채우고 글자만 밝게
                // 게임 화면에선 발광+블룸이 겹쳐 밝은 칩이 하얗게 날아감 → 채움은 아주 어둡게, 글자만 색
                chipBg[i].color = okLit ? A(Amber * 0.3f) : lit ? (i == 4 ? A(Red * 0.25f) : A(Green * 0.22f)) : Panel;
                chipText[i].color = okLit ? Amber : lit ? (i == 4 ? Red : Green) : (i == 4 ? A(Red * 0.55f) : Dim);
            }
        }
    }
}
