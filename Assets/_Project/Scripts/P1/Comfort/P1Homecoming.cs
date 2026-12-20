using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Houston.P1
{
    // P1 ending: fade out from Earth return, then search the expedition archive by player-entered name.
    public sealed class P1Homecoming : MonoBehaviour
    {
        public bool EndingComplete { get; private set; }
        public int TerminalStage { get; private set; }
        public string EnteredName { get; private set; }
        public TMP_InputField TerminalInput { get; private set; }
        public Button ActionButton { get; private set; }

        P1MissionState state;
        Font legacyFont;
        CanvasGroup panel, page;
        Text channel, message, footer;
        TMP_Text actionLabel;
        static readonly Color Mint = new Color(.67f, 1f, .77f);
        static readonly Color Dim = new Color(.42f, .72f, .62f);
        static readonly Color Terminal = new Color(.008f, .026f, .022f, 1f);
        static readonly Color Edge = new Color(.18f, .48f, .31f, 1f);

        public void Begin(P1MissionState mission)
        {
            state = mission;
            legacyFont = Resources.Load<Font>("P1/Fonts/GalmuriMono11") ?? HoustonUI.Font;
            var canvas = HoustonUI.Canvas("P1_Homecoming", 40, transform);
            panel = canvas.gameObject.AddComponent<CanvasGroup>();
            panel.alpha = 0;
            HoustonUI.Fill(canvas.transform, new Color(.004f, .01f, .012f, 1f));
            var full = HoustonUI.Rect(canvas.transform, "Downlink", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            page = full.gameObject.AddComponent<CanvasGroup>();

            var center = Vector2.one * .5f;
            var card = HoustonUI.Rect(full, "ArchiveTerminal", center, center, new Vector2(-440, -290), new Vector2(440, 290));
            HoustonUI.Fill(card, Terminal);
            Border(card, new Vector2(-440, -290), new Vector2(-436, 290));
            Border(card, new Vector2(436, -290), new Vector2(440, 290));
            Border(card, new Vector2(-436, 286), new Vector2(436, 290));
            Border(card, new Vector2(-436, -290), new Vector2(436, -286));
            card.SetAsFirstSibling();

            channel = Line(full, "Channel", 185, 18, Dim);
            message = Line(full, "Message", 82, 27, Mint);
            footer = Line(full, "Status", -230, 17, Dim);
            BuildInput(full);
            BuildAction(full);
            TerminalInput.gameObject.SetActive(false);
            ActionButton.gameObject.SetActive(false);
            StartCoroutine(Play());
        }

        void Border(Transform parent, Vector2 min, Vector2 max)
        {
            var rect = HoustonUI.Rect(parent, "Frame", Vector2.one * .5f, Vector2.one * .5f, min, max);
            HoustonUI.Fill(rect, Edge).raycastTarget = false;
        }

        Text Line(Transform parent, string id, float y, int size, Color color)
        {
            var center = Vector2.one * .5f;
            var row = HoustonUI.Rect(parent, id, center, center, new Vector2(-380, y - 72), new Vector2(380, y + 72));
            var label = HoustonUI.Label(row, "", size, color);
            label.font = legacyFont;
            label.lineSpacing = 1.12f;
            label.resizeTextForBestFit = true;
            label.resizeTextMinSize = 14;
            label.resizeTextMaxSize = size;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return label;
        }

        void BuildInput(Transform parent)
        {
            var center = Vector2.one * .5f;
            var root = HoustonUI.Rect(parent, "PlayerNameInput", center, center,
                new Vector2(-330, -34), new Vector2(330, 34));
            var background = root.gameObject.AddComponent<Image>();
            background.color = new Color(.015f, .045f, .035f, 1f);
            background.raycastTarget = true;
            var outline = root.gameObject.AddComponent<Outline>();
            outline.effectColor = HoustonUI.PhosphorDim;
            outline.effectDistance = new Vector2(2, 2);

            TerminalInput = root.gameObject.AddComponent<TMP_InputField>();
            TerminalInput.contentType = TMP_InputField.ContentType.Standard;
            TerminalInput.characterValidation = TMP_InputField.CharacterValidation.None;
            TerminalInput.lineType = TMP_InputField.LineType.SingleLine;
            TerminalInput.characterLimit = 0;
            TerminalInput.richText = false;
            TerminalInput.targetGraphic = background;
            TerminalInput.selectionColor = new Color(.34f, .72f, .46f, .55f);

            var viewport = HoustonUI.Rect(root, "Text Area", Vector2.zero, Vector2.one,
                new Vector2(18, 4), new Vector2(-18, -4));
            viewport.gameObject.AddComponent<RectMask2D>();
            var text = InputText(viewport, "Text", "", Mint);
            var placeholder = InputText(viewport, "Placeholder", "", Dim);
            placeholder.fontStyle = FontStyles.Italic;
            TerminalInput.textViewport = viewport;
            TerminalInput.textComponent = text;
            TerminalInput.placeholder = placeholder;
        }

        TMP_Text InputText(Transform parent, string name, string value, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var text = go.GetComponent<TextMeshProUGUI>();
            var korean = P1KoreanScreens.KoreanFont();
            if (korean) text.font = korean;
            text.text = value;
            text.fontSize = 23;
            text.color = color;
            text.alignment = TextAlignmentOptions.MidlineLeft;
            text.raycastTarget = false;
            return text;
        }

        void BuildAction(Transform parent)
        {
            ActionButton = HoustonUI.Button(parent, "", new Vector2(0, -150), new Vector2(230, 58), 22, OnAction);
            ActionButton.name = "ArchiveAction";
            var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            label.transform.SetParent(ActionButton.transform, false);
            var rect = label.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one; rect.offsetMin = rect.offsetMax = Vector2.zero;
            actionLabel = label.GetComponent<TextMeshProUGUI>();
            var korean = P1KoreanScreens.KoreanFont();
            if (korean) actionLabel.font = korean;
            actionLabel.fontSize = 22;
            actionLabel.color = HoustonUI.Phosphor;
            actionLabel.alignment = TextAlignmentOptions.Center;
            actionLabel.raycastTarget = false;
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

        IEnumerator Play()
        {
            Show($"EARTH / {state.EarthSector} / 2071", state.EndingText, "MISSION HOUSTON");
            yield return Fade(panel, 1f, 1.6f);
            yield return new WaitForSeconds(1.2f);
            yield return Fade(page, 0f, .7f);

            TerminalStage = 0;
            TerminalInput.text = "";
            TerminalInput.placeholder.GetComponent<TMP_Text>().text = "\uC774\uB984\uC744 \uC785\uB825\uD558\uC138\uC694";
            actionLabel.text = "\uB2E4\uC74C";
            Show("HOUSTON / ARCHIVE TERMINAL", "\uD50C\uB808\uC774\uC5B4 \uC774\uB984\uC73C\uB85C \uC6D0\uC815 \uAE30\uB85D\uC744 \uCC3E\uC2B5\uB2C8\uB2E4", "PROFILE LOOKUP / 2071");
            TerminalInput.gameObject.SetActive(true);
            ActionButton.gameObject.SetActive(true);
            page.alpha = 0f;
            yield return Fade(page, 1f, .8f);
            TerminalInput.ActivateInputField();
            yield return new WaitUntil(() => EndingComplete);
        }

        void OnAction()
        {
            if (HoustonPauseMenu.Paused) return;
            if (TerminalStage == 0)
            {
                if (TerminalInput.text.Length == 0)
                {
                    footer.text = "\uC774\uB984\uC744 \uC785\uB825\uD558\uC138\uC694";
                    TerminalInput.ActivateInputField();
                    return;
                }
                EnteredName = TerminalInput.text;
                state.ConfirmControlStable();
                TerminalStage = 1;
                TerminalInput.text = EnteredName;
                TerminalInput.placeholder.GetComponent<TMP_Text>().text = "\uAC80\uC0C9\uC5B4";
                Show("HOUSTON / EXPEDITION SEARCH", "\uC870\uD68C\uD560 \uC774\uB984\uC744 \uD655\uC778\uD558\uACE0 \uAC80\uC0C9\uC744 \uB204\uB974\uC138\uC694", "QUERY READY");
                actionLabel.text = "\uAC80\uC0C9";
                TerminalInput.ActivateInputField();
                return;
            }
            if (TerminalStage == 1)
            {
                if (TerminalInput.text.Length == 0)
                {
                    footer.text = "\uAC80\uC0C9\uC5B4\uB97C \uC785\uB825\uD558\uC138\uC694";
                    TerminalInput.ActivateInputField();
                    return;
                }
                string query = TerminalInput.text;
                TerminalStage = 2;
                TerminalInput.DeactivateInputField();
                TerminalInput.gameObject.SetActive(false);
                Show("HOUSTON / SEARCH RESULTS",
                    "\uAC80\uC0C9 \uACB0\uACFC 1\uAC74\n\n" + query + "\uB2D8\uC758 P1 \uC6D0\uC815\n\uC5C5\uC801: \uC0C8 \uD589\uC131 \uAC1C\uCC99\n\uC774\uC8FC \uAE30\uB85D: \uC2E0\uADDC \uD589\uC131 \uC815\uCC29 \uC644\uB8CC",
                    "ARCHIVE MATCH / COLONIZATION & MIGRATION COMPLETE");
                actionLabel.text = "\uAE30\uB85D \uD655\uC778";
                return;
            }

            EndingComplete = true;
            ActionButton.gameObject.SetActive(false);
        }
    }
}
