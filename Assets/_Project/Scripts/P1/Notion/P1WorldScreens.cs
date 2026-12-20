using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// 왼쪽 위 보조 패널(P1 Station Terminal) 대신, 그 내용을 실제 조종석 모니터에 띄운다.
    /// 조작은 전부 앞에 있는 3D 버튼으로. 보조 패널은 숨긴다. P1Polish가 자동으로 붙인다.
    /// 항법 레이더 화면 = 이동 상태 / 카메라 옆 데이터 화면 = 스캔 기록 / PC 화면 = 상태·오류·입력값 / 수리판 화면 = 배선 상태
    /// </summary>
    public sealed class P1WorldScreens : MonoBehaviour
    {
        P1Mission mission;
        TMP_Text flightSrc, systemSrc, repairSrc, sampleSrc;
        TMP_InputField codeInput;
        TMP_Text radar, scan, pc, repair, hint;
        GameObject lossAsk, approve, approvalLost;
        bool confirmingLoss;
        CanvasGroup ending;
        Text endingText;
        Image endingTitle;
        RawImage endingArt;
        float hintTimer = 12f;
        CanvasGroup hintGroup;
        P1BasicControls controls;
        Image reticle;
        GameObject focusHint, operateHint, releaseHint;
        P1Ending shownEnding;
        float lossDelay;
        TMP_FontAsset font;

        static readonly Color Green = new Color(0.55f, 1f, 0.65f);

        // 화면이 주변과 어울리게: 유리 배경·주사선·글자 번짐·화면 빛(초록 조명)·잔떨림
        readonly System.Collections.Generic.List<(TMP_Text text, Light light, CanvasGroup group)> glows = new();
        static Texture2D glassTex, scanTex;

        public static void Attach(P1Mission m)
        {
            if (!m || m.GetComponent<P1WorldScreens>()) return;
            m.gameObject.AddComponent<P1WorldScreens>().mission = m;
        }

        static T Field<T>(object o, string name) where T : class =>
            o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(o) as T;

        void Start()
        {
            flightSrc = Field<TMP_Text>(mission, "flightText");
            systemSrc = Field<TMP_Text>(mission, "systemText");
            repairSrc = Field<TMP_Text>(mission, "repairText");
            codeInput = Field<TMP_InputField>(mission, "codeInput");
            var pos = Field<TMP_Text>(mission, "positionText");
            font = pos ? pos.font : TMP_Settings.defaultFontAsset;

            // 보조 패널 숨김 (P1StationDisplay는 그대로 돌지만 보이지도, 클릭되지도 않음)
            var station = FindAnyObjectByType<P1StationDisplay>();
            if (station)
            {
                var cg = station.GetComponent<CanvasGroup>(); if (!cg) cg = station.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false;
            }

            radar = Screen("P1_NavConsole_01/Screen_Radar", 0.2f);
            if (radar) { radar.alignment = TextAlignmentOptions.Center; radar.fontSizeMax *= 0.45f; }
            bool ayeon = mission.State.AYeon;
            if (ayeon)
            {
                P1CameraPanel.Install();
                P1SystemDeck.Install();
            }
            else sampleSrc = Field<TMP_Text>(mission, "sampleText");
            scan = Screen("P1_CameraPanel_01/Screen_ScanData", ayeon ? 0.055f : 0.05f);
            if (ayeon && scan)
            {
                mission.Changed += RefreshSurvey;
                RefreshSurvey();
            }
            pc = Screen("P1_SystemPC_01/Screen_Error", 0.04f);
            repair = Screen("P1_RepairPanel_01/Screen_Power", 0.04f);
            if (pc) BuildLossButtons(pc.canvas.transform as RectTransform);
            BuildOverlay();
        }

        TMP_Text Screen(string path, float pad)
        {
            var t = GameObject.Find(path)?.transform;
            var mf = t ? t.GetComponent<MeshFilter>() : null;
            if (!mf || !mf.sharedMesh) return null;
            var b = mf.sharedMesh.bounds;
            Vector3 e = b.extents;
            int thin = e.x < e.y ? (e.x < e.z ? 0 : 2) : (e.y < e.z ? 1 : 2);
            Vector3 n = Vector3.zero; n[thin] = 1f;
            Vector3 center = t.TransformPoint(b.center);
            Vector3 nw = t.TransformDirection(n).normalized;
            Vector3 cabin = new Vector3(0, 1.3f, 0);
            if (Vector3.Dot(cabin - center, nw) < 0) { nw = -nw; n = -n; }
            Vector3 front = t.TransformPoint(b.center + Vector3.Scale(n, e) * 1.02f) + nw * 0.002f;
            Vector3 upw = Vector3.ProjectOnPlane(Vector3.up, nw);
            if (upw.sqrMagnitude < 1e-4f) upw = Vector3.ProjectOnPlane(t.up, nw);
            upw.Normalize();
            Vector3 right = Vector3.Cross(upw, nw);
            // 화면 크기(월드): 위·오른쪽 방향으로 잰 메시 범위
            float W = 0, H = 0;
            for (int i = 0; i < 3; i++)
            {
                Vector3 ax = Vector3.zero; ax[i] = 1; Vector3 aw = t.TransformVector(ax * e[i] * 2f);
                W += Mathf.Abs(Vector3.Dot(aw, right)); H += Mathf.Abs(Vector3.Dot(aw, upw));
            }
            // 화면 메시 위에 어두운 화면
            var r = t.GetComponent<Renderer>();
            var dark = Resources.Load<Material>("P1/M_P1_ScreenDark_01");
            if (r && dark) r.sharedMaterial = dark;

            var go = new GameObject("WorldScreen_" + t.name, typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            go.transform.position = front;
            go.transform.rotation = Quaternion.LookRotation(-nw, upw);
            // 월드 기준 1px = 1mm
            go.transform.SetParent(null, true); go.transform.localScale = Vector3.one * 0.001f; go.transform.SetParent(t, true);
            var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace; c.worldCamera = Camera.main;
            var rt = (RectTransform)go.transform; rt.sizeDelta = new Vector2(W * 1000f, H * 1000f);
            if (!glassTex) glassTex = Resources.Load<Texture2D>("P1/T_P1_ScreenGlass_01");
            if (!scanTex) { scanTex = Resources.Load<Texture2D>("P1/T_P1_Scanlines_01"); if (scanTex) { scanTex.wrapMode = TextureWrapMode.Repeat; scanTex.filterMode = FilterMode.Point; } }
            var group = go.AddComponent<CanvasGroup>(); group.interactable = true; group.blocksRaycasts = true;
            if (glassTex)
            {
                var gg = new GameObject("Glass", typeof(RectTransform), typeof(RawImage));
                gg.transform.SetParent(go.transform, false); Stretch((RectTransform)gg.transform);
                var gi = gg.GetComponent<RawImage>(); gi.texture = glassTex; gi.raycastTarget = false;
            }
            var tg = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            tg.transform.SetParent(go.transform, false);
            var trt = (RectTransform)tg.transform; trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            float p = Mathf.Min(W, H) * pad * 1000f; trt.offsetMin = new Vector2(p, p); trt.offsetMax = new Vector2(-p, -p);
            var tmp = tg.GetComponent<TextMeshProUGUI>();
            tmp.font = font; tmp.color = Green; tmp.enableAutoSizing = true; tmp.fontSizeMin = 4; tmp.fontSizeMax = H * 1000f / 6f;
            tmp.alignment = TextAlignmentOptions.TopLeft; tmp.textWrappingMode = TextWrappingModes.Normal; tmp.raycastTarget = false;
            tmp.lineSpacing = -10;
            // 글자 번짐: TMP 밑깔림(underlay)을 부드럽게 퍼뜨려 형광 빛처럼
            var fm = tmp.fontMaterial;
            if (fm && fm.HasProperty(ShaderUtilities.ID_UnderlayColor))
            {
                fm.EnableKeyword(ShaderUtilities.Keyword_Underlay);
                fm.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0.3f, 1f, 0.45f, 0.35f));
                fm.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.7f);
                fm.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.4f);
            }
            if (scanTex)
            {
                var sg = new GameObject("Scanlines", typeof(RectTransform), typeof(RawImage));
                sg.transform.SetParent(go.transform, false); Stretch((RectTransform)sg.transform);
                var si = sg.GetComponent<RawImage>(); si.texture = scanTex; si.raycastTarget = false;
                si.uvRect = new Rect(0, 0, W * 1000f / 2.4f, H * 1000f / 2.4f);   // 1줄 ≈ 0.6mm
            }
            // 화면 빛이 테두리·패널에 번지도록 약한 초록 조명
            var lg = new GameObject("ScreenGlow"); lg.transform.SetParent(go.transform, false);
            lg.transform.position = front + nw * Mathf.Max(0.04f, Mathf.Min(W, H) * 0.35f);
            var light = lg.AddComponent<Light>(); light.type = LightType.Point; light.color = Green;
            light.range = Mathf.Clamp(Mathf.Max(W, H) * 2f, 0.25f, 0.6f); light.intensity = 0.1f; light.shadows = LightShadows.None;
            glows.Add((tmp, light, group));
            return tmp;
        }

        static void Stretch(RectTransform r) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero; }

        void BuildLossButtons(RectTransform canvas)
        {
            float w = canvas.sizeDelta.x, h = canvas.sizeDelta.y;
            // PC 화면 오른쪽 아래: 통신 두절 신고 (엔딩 03). 실수로 누르지 않게 두 번 확인
            var ask = WorldButton(canvas, "SIGNAL LOST?", new Vector2(w * 0.5f - w * 0.17f, -h * 0.5f + h * 0.08f), new Vector2(w * 0.3f, h * 0.12f), () => lossAsk.SetActive(true));
            lossAsk = new GameObject("LossAsk", typeof(RectTransform), typeof(Image));
            lossAsk.transform.SetParent(canvas, false);
            var lr = (RectTransform)lossAsk.transform; lr.sizeDelta = new Vector2(w * 0.8f, h * 0.5f);
            lossAsk.GetComponent<Image>().color = new Color(0.05f, 0.02f, 0.02f, 0.95f);
            var q = Text(lr, "CONTROL SIGNAL LOST?\nEND MISSION", new Vector2(0, h * 0.1f), new Vector2(w * 0.75f, h * 0.22f));
            q.alignment = TextAlignmentOptions.Center; q.color = new Color(1f, .6f, .5f);
            WorldButton(lr, "END", new Vector2(-w * 0.18f, -h * 0.14f), new Vector2(w * 0.28f, h * 0.13f), () => { lossAsk.SetActive(false); mission.ReportControlLost(); });
            WorldButton(lr, "CANCEL", new Vector2(w * 0.18f, -h * 0.14f), new Vector2(w * 0.28f, h * 0.13f), () => lossAsk.SetActive(false));
            lossAsk.SetActive(false);
        }

        TMP_Text Text(RectTransform parent, string s, Vector2 pos, Vector2 size)
        {
            var g = new GameObject("T", typeof(RectTransform), typeof(TextMeshProUGUI));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchoredPosition = pos; r.sizeDelta = size;
            var t = g.GetComponent<TextMeshProUGUI>(); t.font = font; t.text = s; t.color = Green; t.raycastTarget = false;
            t.enableAutoSizing = true; t.fontSizeMin = 3; t.fontSizeMax = size.y * 0.7f; t.alignment = TextAlignmentOptions.Center;
            return t;
        }

        Button WorldButton(RectTransform parent, string s, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction a)
        {
            var g = new GameObject("Btn_" + s, typeof(RectTransform), typeof(Image), typeof(Button));
            g.transform.SetParent(parent, false);
            var r = (RectTransform)g.transform; r.anchoredPosition = pos; r.sizeDelta = size;
            var img = g.GetComponent<Image>(); img.color = new Color(0.1f, 0.25f, 0.14f, 0.9f);
            var b = g.GetComponent<Button>(); b.onClick.AddListener(() => { Houston.P2.P2Sfx.Play(Houston.P2.P2Sfx.Kind.Press, 0.7f); a(); });
            var cb = b.colors; cb.highlightedColor = new Color(0.6f, 1f, 0.7f); cb.fadeDuration = 0.08f; b.colors = cb;
            var t = Text(r, s, Vector2.zero, size * 0.9f); t.color = Green;
            return b;
        }

        void BuildOverlay()
        {
            var c = HoustonUI.Canvas("P1_Overlay", 5);
            // 2026-12-13 사용자: 문장 안내가 AI 말투·PPT 배치 같음 → 오른쪽 아래 작은 키캡 + 한 단어 (처음 몇 초만)
            controls = FindAnyObjectByType<P1BasicControls>();
            var center = Vector2.one * .5f;
            var dot = HoustonUI.Rect(c.transform, "Aim", center, center, Vector2.one * -2f, Vector2.one * 2f);
            reticle = dot.gameObject.AddComponent<Image>();
            reticle.raycastTarget = false;
            reticle.color = Green;
            var hr = HoustonUI.Rect(c.transform, "Keys", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-560, 24), new Vector2(-30, 52));
            var hgroup = hr.gameObject.AddComponent<CanvasGroup>(); hgroup.blocksRaycasts = false; hgroup.interactable = false;
            var hl = hr.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.childAlignment = TextAnchor.MiddleRight; hl.spacing = 18;
            hl.childControlWidth = hl.childControlHeight = false; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            var soft = new Color(0.86f, 0.93f, 0.88f, 1f);
            bool ayeon = mission.State.AYeon;
            string release = controls ? controls.ReleaseBinding : "우클릭";
            foreach (var (k, l) in new[] { ("E / 좌클릭", "패널 고정"), ("좌클릭", "조작"), (release, ayeon ? "시점 해제" : "해제") })
            {
                var item = new GameObject("Key " + k, typeof(RectTransform)); item.transform.SetParent(hr, false);
                if (k == release) releaseHint = item;
                else if (k == "좌클릭") operateHint = item;
                else focusHint = item;
                float width = k.Length * 16f + 12f;
                var ir0 = (RectTransform)item.transform;
                var cap = new GameObject("Cap", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); cap.transform.SetParent(ir0, false);
                cap.color = new Color(soft.r, soft.g, soft.b, 0.5f); cap.raycastTarget = false;
                var cr = cap.rectTransform; cr.anchorMin = cr.anchorMax = new Vector2(0, 0.5f); cr.sizeDelta = new Vector2(width, 26); cr.anchoredPosition = new Vector2(width * .5f, 0);
                var fill = new GameObject("Fill", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); fill.transform.SetParent(cr, false);
                fill.color = new Color(0.03f, 0.05f, 0.04f, 0.85f); fill.raycastTarget = false;
                fill.rectTransform.anchorMin = Vector2.zero; fill.rectTransform.anchorMax = Vector2.one; fill.rectTransform.offsetMin = Vector2.one; fill.rectTransform.offsetMax = -Vector2.one;
                var kt = new GameObject("K", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>(); kt.transform.SetParent(cr, false);
                kt.font = font; kt.text = k; kt.fontSize = 16; kt.color = soft; kt.alignment = TextAlignmentOptions.Center; kt.raycastTarget = false;
                kt.rectTransform.anchorMin = Vector2.zero; kt.rectTransform.anchorMax = Vector2.one; kt.rectTransform.offsetMin = kt.rectTransform.offsetMax = Vector2.zero;
                var lt = new GameObject("L", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>(); lt.transform.SetParent(ir0, false);
                lt.font = font; lt.text = l; lt.fontSize = 17; lt.color = new Color(soft.r, soft.g, soft.b, 0.8f); lt.alignment = TextAlignmentOptions.MidlineLeft; lt.raycastTarget = false;
                lt.rectTransform.anchorMin = Vector2.zero; lt.rectTransform.anchorMax = Vector2.one; lt.rectTransform.offsetMin = new Vector2(width + 8f, 0); lt.rectTransform.offsetMax = Vector2.zero;
                lt.textWrappingMode = TextWrappingModes.NoWrap; lt.overflowMode = TextOverflowModes.Overflow;
                if (item == focusHint) hint = lt;
                ir0.sizeDelta = new Vector2(width + 8f + 18 * (item == focusHint ? 11 : l.Length), 28);
            }
            hintGroup = hgroup;
            // 엔딩 카드
            var er = HoustonUI.Rect(c.transform, "Ending", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            ending = er.gameObject.AddComponent<CanvasGroup>(); ending.alpha = 0; ending.blocksRaycasts = false;
            HoustonUI.Fill(er, new Color(0, 0, 0, 1f));
            var skin = HoustonUISkin.Load();
            endingArt = new GameObject("Art", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter)).GetComponent<RawImage>();
            endingArt.transform.SetParent(er, false); endingArt.raycastTarget = false;
            var fit = endingArt.GetComponent<AspectRatioFitter>(); fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent; fit.aspectRatio = 16f / 9f;
            endingArt.texture = skin ? skin.keyArt : null; endingArt.enabled = endingArt.texture;
            var ir = HoustonUI.Rect(er, "Title", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-560, -40), new Vector2(560, 230));
            endingTitle = ir.gameObject.AddComponent<Image>(); endingTitle.preserveAspect = true; endingTitle.raycastTarget = false; endingTitle.enabled = false;
            var tr = HoustonUI.Rect(er, "Text", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-420, -230), new Vector2(420, -50));
            endingText = HoustonUI.Label(tr, "", 20, HoustonUI.PhosphorDim);

            // 확정안 SEQ08: P1·P2는 음성으로만 이어져 있어서, 관제가 승인했다고 말하면 조종사가 이 버튼으로 받는다.
            // RT-2751이 PC에 뜬 뒤에만 보인다.
            HoustonUI.EnsureEventSystem();
            TextMeshProUGUI label = null, lostLabel = null;
            var b = HoustonUI.Button(c.transform, "", new Vector2(-125f, -248f), new Vector2(360f, 56f), 22, () =>
            {
                if (HoustonPauseMenu.Paused) return;
                if (confirmingLoss) { SetLossPrompt(false); return; }
                mission.ConfirmControlApproval();
            });
            b.name = "Button_CONTROL APPROVED";
            label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            label.transform.SetParent(b.transform, false);
            var lr = label.rectTransform; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
            label.font = font; label.text = "CONTROL APPROVED"; label.fontSize = 26f; label.color = HoustonUI.Phosphor;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
            approve = b.gameObject;
            approve.SetActive(false);
            var lost = HoustonUI.Button(c.transform, "", new Vector2(190f, -248f), new Vector2(240f, 56f), 20, () =>
            {
                if (HoustonPauseMenu.Paused) return;
                if (confirmingLoss) mission.ReportControlLost();
                else SetLossPrompt(true);
            });
            lost.name = "Button_REPORT LOSS";
            approvalLost = lost.gameObject;
            approvalLost.SetActive(false);
            lostLabel = Instantiate(label, lost.transform, false);
            lostLabel.fontSize = 19;
            void SetLossPrompt(bool confirm)
            {
                confirmingLoss = confirm;
                label.text = confirm ? "취소" : "관제 승인 · 업링크 수신";
                lostLabel.text = confirm ? "신호 두절 확정 · 임무 종료" : "관제 신호 두절?";
            }
            SetLossPrompt(false);
        }

        void RefreshSurvey()
        {
            if (scan && mission.State != null) scan.text = P1KoreanLayout.Survey(mission.State);
        }

        void OnDestroy()
        {
            if (mission) mission.Changed -= RefreshSurvey;
        }

        void Update()
        {
            if (!mission || mission.State == null) return;
            var s = mission.State;
            // 노션: 오류 코드는 모니터에 바로 뜬다 (READ FAULT 버튼 없이)
            if (s.Stage != P1Stage.Ending && s.Stage != P1Stage.Location && !s.ErrorRead && s.Fault != "--")
            { mission.ReadError(); mission.CheckStatus(); }

            if (radar && flightSrc) radar.text = s.Stage == P1Stage.Location ? "NAV OFFLINE\nAWAITING POSITION FIX" : flightSrc.text;
            if (scan && sampleSrc) scan.text = "SURVEY LOG\n" + sampleSrc.text;
            if (repair && repairSrc) repair.text = s.Stage == P1Stage.Location ? "PANEL R-3\nSTANDBY" : repairSrc.text;
            if (pc && systemSrc)
            {
                string input = codeInput ? codeInput.text : "";
                string cursor = Mathf.Repeat(Time.unscaledTime, 1f) < 0.5f ? "_" : " ";
                string body;
                if (s.Stage == P1Stage.Location) body = "SYSTEM STANDBY\nWAITING FOR\nPOSITION FIX";
                else if (s.AYeon && (s.Stage == P1Stage.Diagnosis || s.Outage))
                    body = s.Prompt + "\n" + s.Message;
                else if (s.Outage) body = $"<size=160%>SX6543</size>\nMAIN POWER CUTOFF\nKNOB {s.SystemKnobAngle:000}\u00b0\n{s.Message}";
                else if (s.AYeon && s.Stage == P1Stage.ReturnFault) body = s.Fault + "\n" + s.Prompt;
                else if (s.AYeon && s.Message.StartsWith("WIRING VERIFIED")) body = s.Message;
                else if (s.AYeon && s.Ending == P1Ending.Returned) body = s.EndingText;
                else if (s.RouteReport != null) body = s.RouteReport;
                else if (s.Stage == P1Stage.Emergency)
                    body = $"FAULT {s.Fault}\nLIFE {s.Slider(0)} NAV {s.Slider(1)}\nCOMM {s.Slider(2)} ENG {s.Slider(3)}\nTOTAL {s.Total}/20  X{s.Overloads}\n{s.Prompt}\n{s.Message}";
                else body = (s.Fault != "--" ? $"<size=130%>{s.Fault}</size>\n" : "SYSTEM OK\n") +
                            (s.Prompt.Length > 0 ? s.Prompt + "\n" : "") + s.Message;
                if (s.SyncArmed) body += s.SyncCount > 0 ? $"\n<size=150%>SYNC {s.SyncCount}</size>" : "\n<size=150%>GO - REBOOT</size>";
                pc.text = body + (codeInput && codeInput.interactable && (s.AYeon || !s.Outage) ? $"\n> {input}{cursor}" : "");
                pc.color = s.Outage || s.EmergencyAlarm ? new Color(1f, 0.45f, 0.3f) : Green;
            }

            float t = Time.unscaledTime;
            for (int i = 0; i < glows.Count; i++)
            {
                var g = glows[i]; if (!g.text) continue;
                float flick = 0.94f + 0.06f * Mathf.PerlinNoise(t * 7f, i * 3.1f);
                if (g.group) g.group.alpha = flick;
                if (g.light) { g.light.color = g.text.color; g.light.intensity = 0.1f * flick * (s.Outage && g.text != pc ? 0.4f : 1f); }
            }

            if (approve && approve.activeSelf != s.AwaitingApproval)
            {
                approve.SetActive(s.AwaitingApproval);
                approvalLost.SetActive(s.AwaitingApproval);
                if (s.AwaitingApproval) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            }

            hintTimer -= Time.unscaledDeltaTime;
            bool guiding = controls && controls.isActiveAndEnabled && !HoustonPauseMenu.Paused &&
                !s.AwaitingApproval && s.Stage != P1Stage.AutoReturn && s.Ending == P1Ending.None;
            bool locked = guiding && controls.HasFocus;
            reticle.enabled = guiding && !locked &&
                (s.AYeon ? Application.isFocused : Cursor.lockState == CursorLockMode.Locked);
            bool aimed = reticle.enabled && controls.AimedLabel != null;
            focusHint.SetActive(!locked);
            operateHint.SetActive(locked);
            releaseHint.SetActive(locked);
            hint.text = aimed ? controls.AimedLabel : "패널 고정";
            hintGroup.alpha = !guiding ? 0f : locked || aimed ? 1f : Mathf.Clamp01(hintTimer / 2f);

            if (s.Ending == P1Ending.Returned)
            {
                if (shownEnding != P1Ending.Returned)
                {
                    shownEnding = s.Ending;
                    gameObject.AddComponent<P1Homecoming>().Begin(s);
                }
                return;
            }
            if (s.Ending != P1Ending.None && s.Ending != shownEnding)
            {
                shownEnding = s.Ending;
                lossDelay = s.Ending == P1Ending.Overload ? 1.2f : 0f;
                string key = s.Ending == P1Ending.Overload ? "End_ShipLost" : "End_ControlLost";
                var skin = HoustonUISkin.Load();
                var sp = skin ? skin.GetLabel(key) : null;
                endingTitle.sprite = sp; endingTitle.enabled = sp;
                if (endingArt) endingArt.color = new Color(0.45f, 0.16f, 0.14f);
                // 확정안 SEQ09 엔딩 문구
                endingText.text = (sp ? "" : (s.Ending == P1Ending.Overload ? "ENDING 02  SHIP LOST" : "ENDING 03  CONTROL LOST") + "\n\n") +
                                  s.EndingText;
            }
            if (lossDelay > 0f && shownEnding == P1Ending.Overload) { lossDelay -= Time.deltaTime; return; }
            if (ending) ending.alpha = Mathf.MoveTowards(ending.alpha, shownEnding != P1Ending.None ? 1f : 0f, Time.deltaTime);
        }
    }
}
