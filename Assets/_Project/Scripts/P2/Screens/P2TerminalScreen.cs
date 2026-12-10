using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Houston.P2
{
    /// <summary>
    /// 남쪽 벽 CRT: 관리자 터미널. 노션 SEQ01(탐사선 검색 → 좌표), SEQ04(오류 코드 → 해결 방법).
    /// 명령: HELP, SEARCH &lt;ID&gt; &lt;NAME&gt;, ERROR &lt;CODE&gt;, CLEAR. 명령어 없이 "HX-12 WREN"이나 "SX6543"만 쳐도 찾는다.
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
                    Print("  CLEAR                CLEAR SCREEN");
                    return;
                case "CLEAR": lines.Clear(); return;
                case "SEARCH": Search(rest); return;
                case "ERROR": Error(rest); return;
            }
            // 노션: "터미널에 HX-12 WREN 입력하면 좌표 출력" → 명령어 없이도 받는다
            if (data && P2ScreenData.Find(data.vessels, cmd) != null) { Search(cmd); return; }
            if (data && P2ScreenData.Find(data.errors, cmd) != null) { Error(cmd); return; }
            if (cmd.StartsWith("HX")) { Search(cmd); return; }        // "HX-12"만 쳐도 이름이 필요하다고 안내
            Print("UNKNOWN COMMAND. TYPE HELP."); lastError = true;
        }

        void Search(string q)
        {
            if (q.Length == 0) { Print("USAGE: SEARCH <ID> <NAME>"); return; }
            var e = data ? P2ScreenData.Find(data.vessels, q) : null;
            if (e != null) { Print(e.response); return; }
            // ID만 쳤을 때: 이름까지 필요하다고 알려 준다 (이름은 복도 현황판에 있음)
            string n = P2ScreenData.Normalize(q);
            if (data && data.vessels != null)
                foreach (var v in data.vessels)
                    if (v != null && P2ScreenData.Normalize(v.key).StartsWith(n) && n.Length >= 3)
                    { Print("ID AND VESSEL NAME REQUIRED."); lastError = true; return; }
            Print("NO RECORD: " + q); lastError = true;
        }

        void Error(string q)
        {
            if (q.Length == 0) { Print("USAGE: ERROR <CODE>"); return; }
            var e = data ? P2ScreenData.Find(data.errors, q) : null;
            Print(e != null ? e.response : "UNKNOWN FAULT CODE: " + q);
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
