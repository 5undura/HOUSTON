#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

// One-click creator for the RIGHT (P2 VITALS) monitor's world-space Canvas.
// Does not edit P2InteractionManager, chair scripts or infection scripts.
public static class P2VitalsSetupEditor
{
    private const string MenuRoot = "Tools/HOUSTON/P2 Vitals/";
    private const string CanvasName = "P2_VitalMonitorCanvas";
    private static Font defaultFont;

    [MenuItem(MenuRoot + "1. Setup On Selected Screen")]
    private static void SetupSelected()
    {
        Transform selected = Selection.activeTransform;
        if (selected == null || !selected.gameObject.scene.IsValid())
        {
            EditorUtility.DisplayDialog("P2 Vitals", "Hierarchy에서 오른쪽 모니터의 Screen 오브젝트를 선택하세요.", "OK");
            return;
        }

        if (selected.Find(CanvasName) != null)
        {
            EditorUtility.DisplayDialog("P2 Vitals", "이미 P2_VitalMonitorCanvas가 있습니다. 중복 설치를 막았습니다.\n화면을 새로 만들려면 기존 Canvas를 수동으로 삭제한 후 다시 실행하세요.", "OK");
            return;
        }

        defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (defaultFont == null)
        {
            EditorUtility.DisplayDialog("P2 Vitals", "Unity 기본 폰트를 불러오지 못했습니다. UGUI 패키지 및 Unity 버전을 확인하세요.", "OK");
            return;
        }

        P2VitalsState state = Object.FindFirstObjectByType<P2VitalsState>();
        if (state == null)
        {
            GameObject host = new GameObject("P2_VitalsSystem");
            Undo.RegisterCreatedObjectUndo(host, "Create P2 vital system");
            state = Undo.AddComponent<P2VitalsState>(host);
        }
        P2InfectionStatus infection = Object.FindFirstObjectByType<P2InfectionStatus>();
        if (infection != null)
        {
            Undo.RecordObject(state, "Bind infection status");
            state.SetInfectionSource(infection);
            EditorUtility.SetDirty(state);
        }

        GameObject canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        Undo.RegisterCreatedObjectUndo(canvasGo, "Create P2 vitals screen");
        RectTransform root = canvasGo.GetComponent<RectTransform>();
        root.SetParent(selected, false);
        root.localPosition = new Vector3(0f, 0f, 0.008f);
        root.localRotation = Quaternion.identity;
        root.localScale = Vector3.one * 0.001f;
        root.sizeDelta = new Vector2(1280f, 720f);
        root.pivot = new Vector2(0.5f, 0.5f);
        root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);

        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 40;
        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;

        Color bg = C("#07150F");
        Color card = C("#0B2119");
        Color border = C("#245A40");
        Color main = C("#8EF5B0");
        Color muted = C("#8AAE96");

        Image background = Panel(root, "Background", 0, 0, 1280, 720, bg);
        background.transform.SetAsFirstSibling();
        // A subtle inset rim increases legibility on low-poly monitors.
        Panel(root, "InnerFrame", 0, 0, 1240, 678, border);
        Panel(root, "InnerFill", 0, 0, 1234, 672, bg);

        Label(root, "Header", "HOUSTON // P2 VITAL MONITOR", -360, 316, 650, 40, 29, main, TextAnchor.MiddleLeft);
        Label(root, "Online", "SYSTEM ONLINE", 454, 317, 305, 36, 22, muted, TextAnchor.MiddleRight);

        CreateCard(root, "PatientCard", -405, 222, "PATIENT", "STABLE", out Text statusValue);
        CreateCard(root, "HeartRateCard", 0, 222, "HEART RATE", "060 BPM", out Text bpmValue);
        CreateCard(root, "AlertCard", 405, 222, "ALERT", "LOW", out Text alertValue);

        Panel(root, "ECG_Frame", 0, -13, 1218, 360, border);
        RectTransform graphPanel = Panel(root, "ECG_Panel", 0, -13, 1212, 354, card).rectTransform;
        Label(graphPanel, "ECG_Title", "ECG  /  LIVE", -468, 151, 240, 34, 22, main, TextAnchor.MiddleLeft);
        Label(graphPanel, "LeadTitle", "LEAD II", 468, 151, 230, 34, 20, muted, TextAnchor.MiddleRight);
        GameObject graphGo = new GameObject("ContinuousECG", typeof(RectTransform), typeof(P2ECGGraphic));
        RectTransform graphRt = graphGo.GetComponent<RectTransform>();
        graphRt.SetParent(graphPanel, false);
        Layout(graphRt, 0, -19, 1178, 282);
        P2ECGGraphic graph = graphGo.GetComponent<P2ECGGraphic>();
        graph.raycastTarget = false;
        graph.Bind(state);

        RectTransform infectionBox = BorderedBox(root, "InfectionBox", -307, -278, 601, 130, card, border);
        Label(infectionBox, "InfectionTitle", "INFECTION LEVEL", -166, 37, 370, 36, 21, muted, TextAnchor.MiddleLeft);
        Text infectionValue = Label(infectionBox, "InfectionValue", "000%", -205, -1, 300, 48, 38, main, TextAnchor.MiddleLeft);
        Panel(infectionBox, "InfectionBarBackground", 0, -44, 538, 11, C("#214332"));
        Image infectionFill = Panel(infectionBox, "InfectionBarFill", 0, -44, 538, 11, main);
        infectionFill.type = Image.Type.Filled;
        infectionFill.fillMethod = Image.FillMethod.Horizontal;
        infectionFill.fillOrigin = 0;
        infectionFill.fillAmount = 0f;

        RectTransform oxygenBox = BorderedBox(root, "OxygenBox", 307, -278, 601, 130, card, border);
        Label(oxygenBox, "OxygenTitle", "FACILITY OXYGEN", -147, 36, 400, 35, 21, muted, TextAnchor.MiddleLeft);
        Text oxygenValue = Label(oxygenBox, "OxygenValue", "20.9%", -194, -11, 380, 55, 42, main, TextAnchor.MiddleLeft);
        Label(oxygenBox, "OxygenStatus", "NOMINAL / ENV LINK READY", 168, -23, 290, 32, 16, muted, TextAnchor.MiddleRight);

        Label(root, "Footer", "P2 HEALTH TELEMETRY       /       LIVE SIGNAL       /       FACILITY SYSTEM BUS", 0, -350, 1050, 17, 14, muted, TextAnchor.MiddleCenter);

        P2VitalsMonitorUI ui = Undo.AddComponent<P2VitalsMonitorUI>(canvasGo);
        ui.Bind(state, graph, statusValue, bpmValue, alertValue, infectionValue, oxygenValue, infectionFill);

        GameObject audioGo = new GameObject("P2_VitalBeepSource", typeof(AudioSource), typeof(P2VitalsBeepAudio));
        Undo.RegisterCreatedObjectUndo(audioGo, "Create P2 heartbeat speaker");
        audioGo.transform.SetParent(selected, false);
        audioGo.transform.localPosition = new Vector3(0f, 0f, 0.03f);
        audioGo.transform.localRotation = Quaternion.identity;
        audioGo.GetComponent<P2VitalsBeepAudio>().Bind(state);

        EditorUtility.SetDirty(ui);
        EditorUtility.SetDirty(graph);
        EditorUtility.SetDirty(audioGo.GetComponent<P2VitalsBeepAudio>());
        EditorSceneManager.MarkSceneDirty(selected.gameObject.scene);
        Selection.activeGameObject = canvasGo;
        Debug.Log("[P2 Vitals] UI installed. Move/scale/rotate P2_VitalMonitorCanvas so it lies just in front of the right monitor's glass. State = P2_VitalsSystem.");
        EditorUtility.DisplayDialog("P2 Vitals 설치 완료",
            "오른쪽 모니터 UI, ECG 그래프, 심박음, 공용 데이터 시스템을 생성했습니다.\n\n다음 단계:\n1. Canvas 위치/크기/회전 맞추기\n2. P2_VitalsSystem의 Infection Source 확인\n3. Play에서 BPM/파형/삐 소리 확인", "OK");
    }

    [MenuItem(MenuRoot + "2. Validate Scene")]
    private static void Validate()
    {
        P2VitalsState state = Object.FindFirstObjectByType<P2VitalsState>();
        P2VitalsMonitorUI ui = Object.FindFirstObjectByType<P2VitalsMonitorUI>();
        P2VitalsBeepAudio speaker = Object.FindFirstObjectByType<P2VitalsBeepAudio>();
        P2ECGGraphic graph = Object.FindFirstObjectByType<P2ECGGraphic>();
        string errors = "";
        if (state == null) errors += "- P2_VitalsSystem 없음\n";
        else if (state.InfectionSource == null) errors += "- 감염도 연결 누락: P2_VitalsSystem -> Infection Status\n";
        if (ui == null) errors += "- P2_VitalMonitorCanvas 없음\n";
        if (speaker == null) errors += "- P2_VitalBeepSource 없음\n";
        if (graph == null) errors += "- ContinuousECG 없음\n";
        EditorUtility.DisplayDialog("P2 Vitals 검증", errors.Length == 0 ? "기본 구성 확인 완료.\nPlay 상태에서 실제 심박음/파형/감염도 변화 테스트를 진행하세요." : errors, "OK");
    }

    private static RectTransform BorderedBox(Transform parent, string name, float x, float y, float w, float h, Color fill, Color edge)
    {
        RectTransform frame = Panel(parent, name + "Frame", x, y, w, h, edge).rectTransform;
        return Panel(frame, name, 0, 0, w - 3f, h - 3f, fill).rectTransform;
    }

    private static void CreateCard(Transform parent, string name, float x, float y, string caption, string initialValue, out Text value)
    {
        RectTransform box = BorderedBox(parent, name, x, y, 390, 108, C("#0B2119"), C("#245A40"));
        Label(box, name + "Caption", caption, 0, 24, 354, 29, 20, C("#8AAE96"), TextAnchor.MiddleCenter);
        value = Label(box, name + "Value", initialValue, 0, -18, 357, 52, 37, C("#8EF5B0"), TextAnchor.MiddleCenter);
    }

    private static Image Panel(Transform parent, string name, float x, float y, float w, float h, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        Layout(rt, x, y, w, h);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Text Label(Transform parent, string name, string words, float x, float y, float w, float h, int size, Color color, TextAnchor anchor)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        Layout(rt, x, y, w, h);
        Text text = go.GetComponent<Text>();
        text.font = defaultFont;
        text.fontSize = size;
        text.fontStyle = FontStyle.Normal;
        text.alignment = anchor;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.text = words;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }

    private static void Layout(RectTransform rt, float x, float y, float width, float height)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(width, height);
        rt.anchoredPosition = new Vector2(x, y);
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    private static Color C(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }
}
#endif
