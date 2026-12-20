using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace Houston.P1
{
    /// <summary>
    /// 실제 모니터(P1WorldScreens가 만든 화면)에 들어갈 한글을 몇 줄로 나눌지 정한다.
    /// PSX 화면은 세로 300줄이라 작은 모니터에는 한글이 3줄까지만 읽힌다.
    /// → 겹치는 문구는 빼고, 남은 줄이 많으면 몇 초마다 쪽을 넘긴다. 입력 줄(>)은 항상 남긴다.
    /// 숫자·코드·좌표는 하나도 빼지 않는다.
    /// </summary>
    static class P1KoreanLayout
    {
        const float PageSeconds = 3.5f;

        sealed class Page { public string key = ""; public float start; }
        static readonly Dictionary<TMP_Text, Page> state = new Dictionary<TMP_Text, Page>();
        static readonly Regex Tags = new Regex(@"<[^>]+>", RegexOptions.Compiled);

        public static void Clear() => state.Clear();

        /// <summary>모니터 이름. 모니터 글자가 아니면 null.</summary>
        public static string ScreenOf(TMP_Text t)
        {
            if (t.name != "Text" || !t.transform.parent) return null;
            string p = t.transform.parent.name;
            if (p == "WorldScreen_Screen_ScanData" && t.GetComponentInParent<P1CameraPanel>()) return "AYeon_Scan";
            if (p == "WorldScreen_Screen_Error" && t.GetComponentInParent<P1SystemDeck>()) return "AYeon_PC";
            return p.StartsWith("WorldScreen_") ? p.Substring("WorldScreen_".Length) : null;
        }

        static int Rows(string screen) => screen == "Screen_Power" ? 5 : 3;
        static int Columns(string screen) => screen == "Screen_Power" ? 17 : 14;   // 반각 기준

        /// <summary>화면 크기에 맞는 글자 크기를 한 번 정한다.</summary>
        public static void Fit(TMP_Text t, string screen)
        {
            if (screen == "Screen_Radar") return;   // 둥근 화면은 원래 크기 맞춤 그대로
            var r = t.rectTransform.rect;
            float size = screen == "AYeon_Scan"
                ? Mathf.Min(r.height / 13f, r.width / 7.4f)
                : Mathf.Min(r.height / (Rows(screen) * 1.2f), r.width / (Columns(screen) * 0.5f));
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.lineSpacing = 0f;
            t.enableAutoSizing = true;
            t.fontSizeMax = size;
            t.fontSizeMin = size * 0.5f;
            if (screen == "Screen_Error" || screen == "AYeon_PC") EnlargeLossButton(t);
        }

        // PC 화면 구석의 통신 두절 버튼: 글자가 너무 작고 아래가 테두리에 가려서 키우고 위로 올린다
        static void EnlargeLossButton(TMP_Text t)
        {
            var b = t.transform.parent.Find("Btn_SIGNAL LOST?") as RectTransform;
            if (!b) return;
            var canvas = ((RectTransform)t.transform.parent).rect;
            b.sizeDelta = new Vector2(canvas.width * 0.27f, canvas.height * 0.25f);
            b.anchoredPosition = new Vector2(canvas.width * 0.335f, -canvas.height * 0.31f);
            var label = b.GetComponentInChildren<TMP_Text>(true);
            if (!label) return;
            label.rectTransform.sizeDelta = b.sizeDelta * 0.92f;
            label.enableAutoSizing = true;
            label.fontSizeMax = b.sizeDelta.y * 0.85f;
        }

        public static string Build(TMP_Text t, string screen, string english, Func<string, string> tr)
        {
            if (screen == "AYeon_Scan") return english; // Survey에서 완성한 고정 레이아웃
            if (screen == "Screen_Radar") return tr(english);

            var src = Tags.Replace(english, "").Split('\n');
            var lines = new List<string>();
            string pinned = null;
            switch (screen)
            {
                case "Screen_ScanData": Scan(src, lines, tr); break;
                case "AYeon_PC":
                case "Screen_Error": pinned = Pc(src, lines, tr, screen == "AYeon_PC"); break;
                case "Screen_Power": Repair(src, lines, tr); break;
                default: return tr(english);
            }

            // 인증 중에는 코드 순서와 입력 칸이 한 화면에 있어야 한다. 긴 순서 한 줄은 TMP가 축소한다.
            if (screen == "AYeon_PC" && pinned != null && lines.Count == 2)
                return string.Join("\n", lines) + "\n" + pinned;
            int cols = Columns(screen), rows = Rows(screen) - (pinned != null ? 1 : 0);
            var wrapped = new List<string>();
            var one = new List<string>();
            foreach (var l in lines)
            {
                one.Clear(); Wrap(l, cols, one);
                // 한 문구가 두 쪽으로 갈라지지 않게 다음 쪽으로 넘긴다
                int used = wrapped.Count % rows;
                if (used > 0 && one.Count <= rows && used + one.Count > rows) while (wrapped.Count % rows != 0) wrapped.Add("");
                wrapped.AddRange(one);
            }

            string key = string.Join("\n", wrapped);
            if (!state.TryGetValue(t, out var page)) state[t] = page = new Page();
            if (page.key != key) { page.key = key; page.start = Time.unscaledTime; }   // 내용이 바뀌면 첫 쪽부터

            int pages = Mathf.Max(1, (wrapped.Count + rows - 1) / rows);
            int now = pages == 1 ? 0 : (int)((Time.unscaledTime - page.start) / PageSeconds) % pages;
            var sb = new StringBuilder();
            for (int i = now * rows; i < Mathf.Min(wrapped.Count, (now + 1) * rows); i++)
            {
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(wrapped[i]);
            }
            if (pinned != null) sb.Append('\n').Append(pinned);
            return sb.ToString();
        }

        // ---------- 화면별 줄 구성 ----------

        static void Scan(string[] src, List<string> o, Func<string, string> tr)
        {
            // src[0] = SURVEY LOG
            string first = src.Length > 1 ? src[1] : "";
            if (first == "PLANET SURFACE SCAN" && src.Length > 3)
            {
                for (int i = 2; i < src.Length; i++) if (src[i].Length > 0) o.Add(Value(tr(src[i])));
                return;
            }
            if (first == "PRECISION SCAN COMPLETE")
            {
                o.Add("정밀 스캔 완료");
                // 확정안 SEQ06 행성 B: 측정값(중력·온도·기압)도 관제에 불러 줘야 한다
                foreach (var l in src)
                    if (l.StartsWith("GRAVITY") || l.StartsWith("TEMPERATURE") || l.StartsWith("PRESSURE")) o.Add(Value(tr(l)));
                    else if (l.StartsWith("ID CODE")) o.Add(Value(tr(l)).Replace("식별 코드", "코드"));
                o.Add("관제에 전달");
                return;
            }
            if (first.StartsWith("A:"))
            {
                bool empty = true;
                var rows = new List<string>();
                for (int i = 1; i < src.Length; i++)
                {
                    var parts = src[i].Split(new[] { " / " }, StringSplitOptions.None);
                    if (!src[i].EndsWith("--")) empty = false;
                    if (parts.Length == 4)   // B: 2.10 g / 12 C / 2.40 atm / 12 km/s
                    {
                        rows.Add("B 중력 " + parts[0].Substring(2).Trim());
                        rows.Add("B 온도 " + parts[1]);
                        rows.Add("B 기압 " + parts[2]);
                        rows.Add("B 속도 " + parts[3]);
                    }
                    else rows.Add(tr(src[i]).Replace("[데이터 대기]", "대기"));
                }
                if (empty) o.Add(tr(src[0]));
                o.AddRange(rows);
                return;
            }
            for (int i = 1; i < src.Length; i++) if (src[i].Length > 0) o.Add(first == "PRECISION SCAN" && src[i] == "HOLD SCAN" ? "SCAN 누르기" : tr(src[i]));
        }

        // "중력 : 0.94 G" → "중력 0.94 G"
        static string Value(string s) => s.Replace(" : ", " ").Replace("[데이터 대기]", "대기");

        // 세로 화면에는 페이지 전환 없이 구역, 측정값, 코드, 조작 안내를 한 번에 표시한다.
        public static string Survey(P1MissionState s)
        {
            string Row(string label, string value) => $"<color=#8AC6A7>{label}</color><pos=47%>{Value(value)}";
            string Value(string v) => string.IsNullOrWhiteSpace(v) || v == "[DATA PENDING]" ? "--" : v;
            string Header(string text) => $"<color=#CEFFD5>{text}</color>\n";
            string Status(string text) => $"<color=#FFD389>{text}</color>";
            string Surface(string v) => v switch
            {
                "CRATERS" => "\uBD84\uD654\uAD6C", "FLAT PLAIN" => "\uD3C9\uC6D0", "FISSURES" => "\uADE0\uC5F4 \uC9C0\uB300",
                "UNKNOWN" => "\uBBF8\uD655\uC778", _ => v
            };

            bool planetA = s.Stage == P1Stage.SurveyA || (s.Stage == P1Stage.CourseCorrection && s.LoggedA);
            bool planetB = s.Stage == P1Stage.SurveyB;
            if (!planetA && !planetB)
                return string.Join("\n", Header("\uD0D0\uC0AC \uAE30\uB85D"),
                    Row("\uD589\uC131 A", s.RecordedCodeA), Row("\uD589\uC131 B", s.RecordedCodeB),
                    "", Status(s.LoggedB ? "\uD0D0\uC0AC \uC644\uB8CC" : "\uC2A4\uCE94 \uB300\uAE30"));

            bool done = planetA ? s.PrecisionDone : s.LoggedB;
            var a = planetA && done ? s.RecordedSite : null;
            var b = planetB && done ? s.RecordedB : null;
            string sector = planetA ? (a ?? s.Site(s.CurrentSite))?.sector ?? s.Position : s.Position;

            // Keep all measured values hidden until precision scan completion.
            if (!done)
            {
                string status = s.Moving || (planetA && s.CurrentSite < 0) ? "\uD0D0\uC0AC\uAD6C\uC5ED\uC73C\uB85C \uC774\uB3D9" :
                    s.PrecisionHold > 0 ? $"\uC815\uBC00 \uC2A4\uCE94 \uC911\n{Math.Floor(s.PrecisionHold):0} / {s.ScanSeconds:0}\uCD08" :
                    !s.HasPhoto ? "\uCD2C\uC601 \uB300\uAE30" : "\uC815\uBC00 \uC2A4\uCE94\nSCAN 10\uCD08 \uC720\uC9C0";
                return string.Join("\n", Header(planetA ? "\uD589\uC131 A" : "\uD589\uC131 B"),
                    Row("\uAD6C\uC5ED", sector), "", Status(status));
            }

            var rows = new List<string>
            {
                Header(planetA ? "\uD589\uC131 A" : "\uD589\uC131 B"),
                Row("\uAD6C\uC5ED", sector),
                Row("\uC911\uB825", planetA ? a?.gravity : b == null ? null : FormattableString.Invariant($"{b.gravity:0.00} G")),
                Row("\uC628\uB3C4", planetA ? a?.temperature : b == null ? null : b.temperature + " C")
            };
            if (planetA)
            {
                string radiation = a?.radiation;
                rows.Add(Row("\uBC29\uC0AC\uC120", radiation == "LOW" ? "\uB0AE\uC74C" : radiation == "HIGH" ? "\uB192\uC74C" : radiation));
                rows.Add(Row("\uC9C0\uD45C", Surface(a?.surface)));
                rows.Add(Row("\uCF54\uB4DC", s.RecordedCodeA));
            }
            else
            {
                rows.Add(Row("\uBC29\uC0AC\uC120", b?.radiation == "LOW" ? "\uB0AE\uC74C" : b?.radiation));
                rows.Add(Row("\uCF54\uB4DC", s.RecordedCodeB));
            }
            rows.Add("");
            rows.Add(Status("\uC2A4\uCE94 \uC644\uB8CC") + "\n\uAD00\uC81C\uC5D0 \uC804\uB2EC");
            return string.Join("\n", rows);
        }

        static string Pc(string[] src, List<string> o, Func<string, string> tr, bool ayeon)
        {
            string input = null;
            var body = new List<string>();
            foreach (var l in src)
            {
                if (l.StartsWith("> ")) input = l;
                else if (l.Length > 0) body.Add(l);
            }
            if (body.Count == 0) return input;
            if (body[0] == "SYSTEM STANDBY") { o.Add(tr(body[0])); o.Add("위치 미확인"); return input; }

            string last = body[body.Count - 1];
            if (last.StartsWith("SYNC ") || last == "GO - REBOOT")   // 카운트 중에는 카운트만
            {
                o.Add("관제와 카운트");
                o.Add(last == "GO - REBOOT" ? "GO! 재부팅" : tr(last));
                return null;
            }

            if (body[0] == "SX6543")   // 정전: 코드 / 상태 / 어디를 만질지 (각도는 4번 화면에 나온다)
            {
                string msg = body.Count > 3 ? body[3] : "";
                bool plain = !msg.Contains("REJECTED") && !msg.StartsWith("STEP ");   // 다른 알림이 끼어들어 쪽이 갈라지지 않게
                o.Add("SX6543");
                o.Add(plain ? "주전원 차단" : msg.Contains("REJECTED") ? "각도 틀림" : tr(msg));
                o.Add("4번 패널");
                return null;
            }

            // PC는 최대 3줄. 인증할 때는 마지막 줄에 키패드 입력을 고정한다.
            if (ayeon) switch (body[0])
            {
                case "NAV BUS ERROR / MANUAL R-3":
                    o.Add("항법 오류 R-3");
                    o.Add(last == "MANUAL ID REJECTED" ? "인증 번호 오류" : "정비 번호 입력");
                    return input;
                case "MAINTENANCE MODE ENABLED":
                    o.Add("정비 모드 승인"); o.Add("R-3 수리판"); o.Add("POWER 대기"); return null;
                case "MANUAL R-3":
                    o.Add("매뉴얼 R-3"); o.Add("배선 정비 중"); return null;
                case "WIRING: OK":
                    o.Add("배선 정상"); o.Add("FUSE 1 정상"); o.Add("FUSE 2 고장"); return null;
                case "NAV BUS READY":
                    o.Add(last == "WIRING CODE ERROR" ? "회로 코드 오류" : "회로 코드 입력");
                    o.Add("파랑 노랑 빨강 주황"); return input;
                case "WIRING VERIFIED":
                    o.Add("회로 인증 완료"); o.Add("퓨즈 정상"); o.Add("항법 복구 완료"); return null;
                case "SX6543 / MAIN POWER CUTOFF":
                    o.Add("SX6543"); o.Add("주전원 차단");
                    o.Add(last == "REBOOT LOCKED" ? "재부팅 잠김" : "4번 수리판"); return null;
                case "POWER BUS STABLE":
                    o.Add(last == "CONFIG CODE ERROR" ? "복구 코드 오류" : "전력 안정 · 4자리");
                    o.Add("LIFE NAV COMM ENG"); return input;
                case "CONFIG VERIFIED":
                    o.Add("복구 인증 완료"); o.Add("전력 복구"); o.Add("REBOOT 가능"); return null;
                case "SX3852" when body.Contains("E-07 / MOVE TO CONFIRM"):
                    o.Add("SX3852"); o.Add("귀환 연료 부족"); o.Add("E-07 확인 MOVE"); return null;
            }

            if (body[0].StartsWith("FAULT ") && body.Count > 4)   // 비상 귀환: 합계·알림 먼저, 부하 표는 다음 쪽
            {
                string note = body[body.Count - 1];
                if (body[4] == "CONFIRM P2 LEVER READY")   // 확정했으면 다음에 누를 것만
                {
                    o.Add(note.StartsWith("EARLY") ? "너무 빨랐음" : "배분 확정됨"); o.Add("관제 대기"); o.Add("E 실행");
                    return null;
                }
                if (body[3].StartsWith("TOTAL 20/20"))
                {
                    bool wrong = note.StartsWith("COMMIT REJECTED");
                    o.Add("합계 20/20"); o.Add(wrong ? "배분 틀림" : "E 확정"); o.Add("");
                    return input != null && input.TrimEnd('_', ' ') != ">" ? input : null;
                }
                // 기획 SEQ 07·08: SX3852 귀환 연료 부족. PR-20은 관제가 펼칠 수칙 번호
                bool first = body[3] == "TOTAL 24/20  X0";   // 아직 아무것도 안 했으면 오류부터
                if (first) { o.Add("SX3852"); o.Add("귀환 연료 부족"); o.Add("PR-20·4번 패널"); }
                var total = Regex.Match(body[3], @"^TOTAL (\d+)/20  X(\d+)$");
                o.Add(total.Success ? $"합 {total.Groups[1].Value}/20 위반{total.Groups[2].Value}" : tr(body[3]));
                for (int i = body.Count - 1; i > 3; i--) AddMessage(body, i, o, tr);
                if (!first)
                {
                    while (o.Count % 3 != 0 && o.Count < 3) o.Add("");
                    o.Add("SX3852"); o.Add(body[1]); o.Add(body[2]);
                }
                return input != null && input.TrimEnd('_', ' ') != ">" ? input : null;
            }

            o.Add(tr(body[0]));
            for (int i = body.Count - 1; i > 0; i--) AddMessage(body, i, o, tr);   // 방금 나온 알림을 안내보다 먼저
            return input;
        }

        static void AddMessage(List<string> body, int i, List<string> o, Func<string, string> tr)
        {
            string l = body[i];
            string s = l.StartsWith("FAULT ") && l.EndsWith(" - REPORT TO CONTROL") ? "보고 대기" : tr(l);   // 오류 이름은 첫 줄에 있다
            if (!o.Contains(s)) o.Add(s);
        }

        static void Repair(string[] src, List<string> o, Func<string, string> tr)
        {
            if (src[0] == "PANEL R-3  POWER OFF")   // 전원부터 켜야 배선이 된다 (플레이 테스트: 전원 버튼을 몰라 배선이 안 됨)
            {
                o.Add("R-3 전원 꺼짐"); o.Add("");
                o.Add("전원: 왼쪽 위"); o.Add("");
                return;
            }
            var wires = new List<string>();
            foreach (var l in src)
            {
                // 스위치와 부하는 비상 귀환 때만 쓰고, 그때는 P1LoadPanel이 따로 보여 준다
                if (l.Length == 0 || l.StartsWith("SW")) continue;
                string s = tr(l);
                if (s.StartsWith("슬라이더:")) continue;
                if (l.StartsWith(">") || (l.StartsWith(" ") && l.Contains(":")))
                    wires.Add((s[0] == '>' ? ">" : " ") + s.Substring(1).Trim().Replace(": ", ""));
                else
                {
                    FlushWires(wires, o);
                    o.Add(s.Replace("R-3 패널  ", "R-3 ").Replace("   ", " "));
                }
            }
            FlushWires(wires, o);
        }

        // 전선 두 개를 한 줄에
        static void FlushWires(List<string> wires, List<string> o)
        {
            for (int i = 0; i < wires.Count; i += 2)
                o.Add(i + 1 < wires.Count ? wires[i] + new string(' ', Mathf.Max(1, 8 - Width(wires[i]))) + wires[i + 1] : wires[i]);
            wires.Clear();
        }

        // ---------- 줄바꿈 (고정폭: 한글 2칸, 나머지 1칸) ----------

        static int Width(string s)
        {
            int w = 0;
            foreach (char c in s) w += c >= 0x1100 && c != '·' ? 2 : 1;
            return w;
        }

        static void Wrap(string line, int cols, List<string> o)
        {
            if (Width(line) <= cols) { o.Add(line); return; }
            string cur = "";
            foreach (var chunk in line.Split(new[] { " · " }, StringSplitOptions.None))   // 먼저 " · "에서 나눈다
            {
                cur = "";
                foreach (var word in chunk.Split(' '))
                {
                    string next = cur.Length == 0 ? word : cur + " " + word;
                    if (cur.Length > 0 && Width(next) > cols) { o.Add(cur); cur = word; }
                    else cur = next;
                }
                if (cur.Length > 0) o.Add(cur);
            }
        }
    }
}
