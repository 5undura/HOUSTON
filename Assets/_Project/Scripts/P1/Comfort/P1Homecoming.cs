using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Houston.P1
{
    // The two clients have no shared state. The crew record opens on the pilot's radio acknowledgement.
    public sealed class P1Homecoming : MonoBehaviour
    {
        public bool CreditsVisible { get; private set; }
        public Button Reply { get; private set; }

        P1MissionState state;
        Font font;
        CanvasGroup panel, page;
        Text channel, message, footer;
        static readonly Color Mint = new Color(.67f, 1f, .77f);
        static readonly Color Dim = new Color(.42f, .72f, .62f);

        public void Begin(P1MissionState mission)
        {
            state = mission;
            font = Resources.Load<Font>("P1/Fonts/GalmuriMono11") ?? HoustonUI.Font;
            var canvas = HoustonUI.Canvas("P1_Homecoming", 40, transform);
            panel = canvas.gameObject.AddComponent<CanvasGroup>();
            panel.alpha = 0;
            HoustonUI.Fill(canvas.transform, new Color(.008f, .026f, .028f));
            var full = HoustonUI.Rect(canvas.transform, "Downlink", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            page = full.gameObject.AddComponent<CanvasGroup>();
            var center = Vector2.one * .5f;
            foreach (float y in new[] { -106f, 135f })
            {
                var line = HoustonUI.Rect(full, "Rule", center, center, new Vector2(-330, y), new Vector2(330, y + 1));
                HoustonUI.Fill(line, new Color(.21f, .45f, .35f)).raycastTarget = false;
            }
            channel = Line(full, "Channel", 170, 18, Dim);
            message = Line(full, "Message", 16, 30, Mint);
            footer = Line(full, "Status", -144, 19, Dim);
            Reply = HoustonUI.Button(full, "관제 응답 확인", new Vector2(0, -214), new Vector2(310, 58), 22,
                () => { if (!HoustonPauseMenu.Paused) state.ConfirmControlStable(); });
            Reply.name = "P1_ConfirmRadioReply";
            Reply.GetComponentInChildren<Text>().font = font;
            Reply.gameObject.SetActive(false);
            StartCoroutine(Play());
        }

        Text Line(Transform parent, string id, float y, int size, Color color)
        {
            var center = Vector2.one * .5f;
            var row = HoustonUI.Rect(parent, id, center, center, new Vector2(-354, y - 90), new Vector2(354, y + 90));
            var label = HoustonUI.Label(row, "", size, color);
            label.font = font;
            label.lineSpacing = 1.18f;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = size;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        static IEnumerator Fade(CanvasGroup group, float target, float duration)
        {
            while (group.alpha != target)
            {
                group.alpha = Mathf.MoveTowards(group.alpha, target, Time.deltaTime / duration);
                yield return null;
            }
        }

        void Show(string id, string text, string status)
        {
            channel.text = id;
            message.text = text;
            footer.text = status;
        }

        IEnumerator Subtitle(string speaker, string text)
        {
            Show("B-1   /   B-07      ·      RADIO", text, speaker);
            yield return new WaitForSeconds(3.5f);
        }

        IEnumerator Play()
        {
            Show("EARTH   /   B-1      ·      2071", state.EndingText, "지구 궤도 진입   ·   엔진 정지");
            yield return Fade(panel, 1f, 1.8f);
            yield return new WaitForSeconds(1.5f);
            footer.text = "관제사의 의료 캡슐 치료가 끝나고 응답이 오면 확인하세요.";
            Reply.gameObject.SetActive(true);
            yield return new WaitUntil(() => state.ControlStable);
            Reply.gameObject.SetActive(false);
            yield return Subtitle("P1   /   조종사", "관제실, 들려? 나 돌아왔어.");
            yield return Subtitle("P2   /   관제사", "들려. 임무 성공이야.");
            Show("HOUSTON      ·      MISSION ARCHIVE", state.CrewReport, "KE-447D   /   탐사 자료 보존 완료");
            yield return new WaitForSeconds(4.5f);
            yield return Fade(page, 0f, .6f);
            Show("ENDING 01     /     두 사람의 귀환", "두 사람은 살아남았고,\n인류는 새로운 터전을 찾았다.", "");
            yield return Fade(page, 1f, .8f);
            yield return new WaitForSeconds(3.5f);
            yield return Fade(page, 0f, 1.4f);
            Show("C R E D I T S", "H O U S T O N\n\n이아연   윤정훈   장우진   최원우   하지운", "게임엔진 I     /     TEAM HOUSTON");
            yield return Fade(page, 1f, 1f);
            CreditsVisible = true;
        }
    }
}
