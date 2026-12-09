#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using TMPro;

// All authoring helpers work on added children / components and do not unpack source prefabs.
public static class P2Seq01ArchiveSetupEditor
{
    private const string AssetsPath = "Assets/_Project/Scripts/P2/Seq01Archive/SampleTextures/";
    private static readonly Color Navy = new Color(0.035f, 0.062f, 0.087f, 0.96f);
    private static readonly Color DeepNavy = new Color(0.026f, 0.040f, 0.058f, 0.92f);
    private static readonly Color Icy = new Color(0.65f, 0.86f, 0.89f);
    private static readonly Color Green = new Color(0.49f, 0.93f, 0.67f);

    [MenuItem("Tools/HOUSTON/SEQ 01/1. Setup Selected Blueprint Desk")]
    public static void SetupBlueprints()
    {
        GameObject root = Selection.activeGameObject;
        if (root == null) { EditorUtility.DisplayDialog("SEQ01", "Hierarchy에서 도면이 놓인 책상/선반의 루트를 먼저 선택하세요.", "OK"); return; }
        if (root.GetComponentInChildren<P2Seq01BlueprintDesk>(true) != null)
        { EditorUtility.DisplayDialog("SEQ01", "이미 이 책상에 도면 시스템이 있습니다. 기존 RigPoint를 편집하세요.", "OK"); return; }

        EnsureEventSystem();
        Bounds bounds = ReadBounds(root);
        Vector3 direction = FromPropToPlayer(bounds.center);
        GameObject rig = NewChild("Seq01_BlueprintRig", root.transform);
        Transform deskAnchor = NewChild("DeskStackAnchor", rig.transform).transform;
        deskAnchor.position = new Vector3(bounds.center.x, bounds.max.y + .027f, bounds.center.z);
        deskAnchor.rotation = Quaternion.LookRotation(Vector3.down, direction);

        Transform focus = NewChild("BlueprintFocusViewPoint", rig.transform).transform;
        float focusRange = Mathf.Clamp(bounds.extents.magnitude * 1.1f, 0.85f, 1.3f);
        focus.position = bounds.center + direction * focusRange + Vector3.up * 0.22f;
        Vector3 focusTarget = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        focus.rotation = Quaternion.LookRotation((focusTarget - focus.position).normalized, Vector3.up);

        Transform inspect = NewChild("InspectAnchor", focus).transform;
        inspect.localPosition = new Vector3(0f, -.035f, .85f);
        inspect.localRotation = Quaternion.identity;
        Transform stack = NewChild("BlueprintStack", root.transform).transform;
        stack.SetPositionAndRotation(deskAnchor.position, deskAnchor.rotation);

        GameObject hotspot = NewChild("BlueprintInteractionZone", root.transform);
        hotspot.transform.position = deskAnchor.position + Vector3.up * .055f;
        hotspot.transform.rotation = Quaternion.identity;
        BoxCollider collider = Undo.AddComponent<BoxCollider>(hotspot);
        collider.size = new Vector3(Mathf.Clamp(bounds.size.x, .55f, 1.20f), .09f,
            Mathf.Clamp(bounds.size.z, .38f, .88f));
        collider.center = Vector3.zero;
        P2Interactable interactable = Undo.AddComponent<P2Interactable>(hotspot);
        interactable.displayName = "Flight Blueprints";
        interactable.focusViewPoint = focus;
        interactable.focusFieldOfView = 52f;
        interactable.focusTransitionSeconds = .65f;
        interactable.interactionDistance = 2.5f;
        interactable.humanMotionAmount = .25f;
        interactable.hesitationChance = .05f;

        P2Seq01BlueprintDesk desk = Undo.AddComponent<P2Seq01BlueprintDesk>(hotspot);
        desk.deskStackAnchor = deskAnchor;
        desk.inspectAnchor = inspect;
        desk.stackRoot = stack;
        desk.progress = Object.FindFirstObjectByType<P2InteractionProgress>();
        desk.sheets = new P2Seq01BlueprintDesk.BlueprintSheet[4];
        string[] names = { "KESTREL-04", "CIRRUS-12", "VESPER-09", "PEREGRINE-03" };
        for (int i = 0; i < desk.sheets.Length; i++)
        {
            desk.sheets[i] = new P2Seq01BlueprintDesk.BlueprintSheet();
            desk.sheets[i].vesselName = names[i];
            desk.sheets[i].image = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetsPath + "Blueprint_" + (i + 1).ToString("00") + ".png");
            desk.sheets[i].matchingVessel = i == 2;
        }

        GameObject canvas = MakeCanvas("Seq01_BlueprintCanvas", root.transform, 202);
        var full = Panel("OverlayTint", canvas.transform, new Color(0f, .02f, .04f, .18f), false);
        Stretch(full, Vector2.zero, Vector2.zero);
        TMP_Text heading = MakeText("Header", canvas.transform, "HOUSTON  /  MISSING VESSEL ARCHIVE", 27, Icy,
            TextAlignmentOptions.Left);
        AnchorBox(heading.rectTransform, new Vector2(.5f, 1f), new Vector2(900f, 60f), new Vector2(0f, -65f));

        TMP_Text counter = MakeText("PageCounter", canvas.transform, "ARCHIVE SHEET 01 / 04", 25, Icy,
            TextAlignmentOptions.Center);
        AnchorBox(counter.rectTransform, new Vector2(.5f, 0f), new Vector2(700f, 50f), new Vector2(0f, 105f));
        TMP_Text hint = MakeText("Help", canvas.transform,
            "CLICK ARROWS / LEFT RIGHT KEYS / ESC TO PUT DOWN", 18, new Color(.56f, .69f, .72f), TextAlignmentOptions.Center);
        AnchorBox(hint.rectTransform, new Vector2(.5f, 0f), new Vector2(1000f, 50f), new Vector2(0f, 62f));
        Button left = MakeButton("PreviousSheetButton", canvas.transform, "<", new Vector2(-610f, -20f), Icy);
        Button right = MakeButton("NextSheetButton", canvas.transform, ">", new Vector2(610f, -20f), Icy);
        desk.previousButton = left; desk.nextButton = right;
        desk.counterText = counter; desk.guidanceText = hint;
        interactable.focusUI = canvas;
        canvas.SetActive(false);
        EditorUtility.SetDirty(desk); EditorUtility.SetDirty(interactable);
        Selection.activeGameObject = focus.gameObject;
        EditorUtility.DisplayDialog("Blueprint Desk Setup", "완료: BlueprintInteractionZone, RigPoint, 실제 3D 종이, 좌우 UI가 준비됐습니다.\n\n다음: DeskStackAnchor(책상 위)와 BlueprintFocusViewPoint(카메라 시점)을 Scene에서 맞춰 주세요.\n각 샘플 도면 이미지는 원하는 이미지로 교체할 수 있습니다.", "OK");
    }

    [MenuItem("Tools/HOUSTON/SEQ 01/2. Setup Selected Terminal")]
    public static void SetupTerminal()
    {
        GameObject root = Selection.activeGameObject;
        if (root == null) { EditorUtility.DisplayDialog("SEQ01", "Hierarchy에서 터미널 모니터 오브젝트를 먼저 선택하세요.", "OK"); return; }
        if (root.GetComponent<P2Seq01Terminal>() != null)
        { EditorUtility.DisplayDialog("SEQ01", "이미 터미널 시스템이 있습니다. 기존 Inspector를 편집하세요.", "OK"); return; }
        EnsureEventSystem();
        Bounds b = ReadBounds(root);
        Vector3 dir = FromPropToPlayer(b.center);
        P2Interactable interactable = GetOrAdd<P2Interactable>(root);
        if (root.GetComponentInChildren<Collider>() == null)
        {
            BoxCollider collider = Undo.AddComponent<BoxCollider>(root);
            collider.center = root.transform.InverseTransformPoint(b.center);
            collider.size = root.transform.InverseTransformVector(b.size);
        }

        Transform focus = NewChild("TerminalFocusViewPoint", root.transform).transform;
        focus.position = b.center + dir * Mathf.Clamp(b.extents.magnitude * 1.1f, .65f, 1.0f);
        focus.rotation = Quaternion.LookRotation((b.center - focus.position).normalized, Vector3.up);
        interactable.displayName = "Flight Archive Terminal";
        interactable.focusViewPoint = focus;
        interactable.focusFieldOfView = 47f;
        interactable.focusTransitionSeconds = .75f;
        interactable.humanMotionAmount = .26f;
        interactable.hesitationChance = .04f;
        interactable.interactionDistance = 2.7f;
        P2Seq01Terminal terminal = GetOrAdd<P2Seq01Terminal>(root);
        terminal.progress = Object.FindFirstObjectByType<P2InteractionProgress>();

        GameObject canvas = MakeCanvas("Seq01_TerminalCanvas", root.transform, 203);
        RectTransform cover = Panel("Shadow", canvas.transform, new Color(0f, 0f, 0f, .65f), false);
        Stretch(cover, Vector2.zero, Vector2.zero);
        RectTransform panel = Panel("TerminalFrame", canvas.transform, Navy, true);
        AnchorBox(panel, new Vector2(.5f,.5f), new Vector2(1480f, 900f), Vector2.zero);
        MakeEdge(panel, new Color(.19f, .41f, .42f, .65f));

        TMP_Text topLine = MakeText("Title", panel, "HOUSTON // OBSERVATION DIVISION", 30, Green, TextAlignmentOptions.Left);
        AnchorBox(topLine.rectTransform, new Vector2(.5f,1f), new Vector2(1360f, 55f), new Vector2(0f,-48f));
        TMP_Text status = MakeText("TerminalStatus", panel, "OFFLINE  |  TYPE start_up", 20, Icy, TextAlignmentOptions.Right);
        AnchorBox(status.rectTransform, new Vector2(.5f,1f), new Vector2(780f, 36f), new Vector2(280f,-99f));
        TMP_Text divider = MakeText("Divider", panel, "──────────────────────────────────────────────────────────────", 18,
            new Color(.34f,.63f,.57f), TextAlignmentOptions.Center);
        AnchorBox(divider.rectTransform, new Vector2(.5f,1f), new Vector2(1380f, 42f), new Vector2(0f,-136f));

        RectTransform scrollRect = Panel("ScrollArea", panel, DeepNavy, true);
        AnchorBox(scrollRect, new Vector2(.5f,.5f), new Vector2(1360f, 580f), new Vector2(0f, 0f));
        ScrollRect scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
        RectTransform viewport = Panel("Viewport", scrollRect, Color.clear, false);
        Stretch(viewport, new Vector2(12f, 10f), new Vector2(-12f, -10f));
        viewport.gameObject.AddComponent<RectMask2D>();
        TMP_Text log = MakeText("OutputText", viewport, "SYSTEM BOOT", 23, Green, TextAlignmentOptions.TopLeft);
        RectTransform logRect = log.rectTransform;
        logRect.anchorMin = new Vector2(0f, 1f);
        logRect.anchorMax = new Vector2(1f, 1f);
        logRect.pivot = new Vector2(.5f, 1f);
        logRect.anchoredPosition = new Vector2(0f, 0f);
        logRect.sizeDelta = new Vector2(-22f, 120f);
        log.textWrappingMode = TextWrappingModes.Normal;
        log.overflowMode = TextOverflowModes.Overflow;
        ContentSizeFitter fitter = log.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = viewport;
        scroll.content = logRect;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 35f;

        RectTransform inputBackground = Panel("CommandInputBackground", panel, new Color(.03f,.09f,.09f,.98f), true);
        AnchorBox(inputBackground, new Vector2(.5f,0f), new Vector2(1360f, 74f), new Vector2(0f, 91f));
        TMP_Text commandPrefix = MakeText("Prompt", inputBackground, ">", 27, Green, TextAlignmentOptions.Left);
        AnchorBox(commandPrefix.rectTransform, new Vector2(0f,.5f), new Vector2(40f,48f), new Vector2(28f,0f));
        TMP_InputField input = inputBackground.gameObject.AddComponent<TMP_InputField>();
        RectTransform area = MakeRect("TextArea", inputBackground);
        Stretch(area, new Vector2(77f, 5f), new Vector2(-20f, -5f));
        area.gameObject.AddComponent<RectMask2D>();
        TMP_Text inputText = MakeText("InputText", area, "", 25, Green, TextAlignmentOptions.MidlineLeft);
        Stretch(inputText.rectTransform, Vector2.zero, Vector2.zero);
        TMP_Text placeholder = MakeText("Placeholder", area, "ENTER COMMAND (start_up)", 23,
            new Color(.34f,.52f,.47f,.75f), TextAlignmentOptions.MidlineLeft);
        Stretch(placeholder.rectTransform, Vector2.zero, Vector2.zero);
        input.textViewport = area;
        input.textComponent = inputText;
        input.placeholder = placeholder;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.characterLimit = 72;
        input.caretColor = Green;
        input.customCaretColor = true;
        input.selectionColor = new Color(.20f,.59f,.44f,.45f);
        input.targetGraphic = inputBackground.GetComponent<Image>();
        TMP_Text footer = MakeText("Footer", panel, "ENTER TO EXECUTE     •     ESC TO EXIT     •     BOOT STATE IS RETAINED", 17,
            new Color(.50f,.68f,.62f), TextAlignmentOptions.Center);
        AnchorBox(footer.rectTransform, new Vector2(.5f,0f), new Vector2(1200f,40f), new Vector2(0f,32f));
        terminal.terminalLog = log;
        terminal.statusText = status;
        terminal.commandInput = input;
        terminal.logScroll = scroll;
        interactable.focusUI = canvas;
        canvas.SetActive(false);
        EditorUtility.SetDirty(terminal);
        EditorUtility.SetDirty(interactable);
        Selection.activeGameObject = focus.gameObject;
        EditorUtility.DisplayDialog("Terminal Setup", "완료: 터미널 화면과 입력창이 생성됐습니다.\n\n다음: TerminalFocusViewPoint를 Scene에서 맞추세요.\nConsole에 오류가 없는지 확인하고 Game 뷰에서 E → start_up → Enter로 테스트하세요.", "OK");
    }

    [MenuItem("Tools/HOUSTON/SEQ 01/3. Validate Scene Connections")]
    public static void Validate()
    {
        int failures = 0;
        P2InteractionManager manager = Object.FindFirstObjectByType<P2InteractionManager>();
        P2InteractionProgress progress = Object.FindFirstObjectByType<P2InteractionProgress>();
        if (manager == null) { Debug.LogError("[SEQ01] P2InteractionManager missing on scene player."); failures++; }
        if (progress == null) { Debug.LogWarning("[SEQ01] P2InteractionProgress not found. Flags will not unlock."); }
        foreach (P2Seq01BlueprintDesk desk in Object.FindObjectsByType<P2Seq01BlueprintDesk>(FindObjectsSortMode.None))
        {
            P2Interactable interact = desk.GetComponent<P2Interactable>();
            if (interact == null || interact.focusViewPoint == null || interact.focusUI == null ||
                desk.stackRoot == null || desk.inspectAnchor == null || desk.deskStackAnchor == null ||
                desk.sheets == null || desk.sheets.Length == 0)
            { Debug.LogError("[SEQ01] Incomplete Blueprint Desk wiring", desk); failures++; }
            else Debug.Log("[SEQ01] Blueprint Desk references OK", desk);
        }
        foreach (P2Seq01Terminal term in Object.FindObjectsByType<P2Seq01Terminal>(FindObjectsSortMode.None))
        {
            P2Interactable interact = term.GetComponent<P2Interactable>();
            if (interact == null || interact.focusViewPoint == null || interact.focusUI == null ||
                term.terminalLog == null || term.commandInput == null || term.logScroll == null)
            { Debug.LogError("[SEQ01] Incomplete Terminal wiring", term); failures++; }
            else Debug.Log("[SEQ01] Terminal references OK", term);
        }
        Debug.Log("[SEQ01] Validation complete. Missing-reference groups: " + failures);
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null) return;
        GameObject go = new GameObject("EventSystem (SEQ01 UI)");
        Undo.RegisterCreatedObjectUndo(go, "Create SEQ01 EventSystem");
        go.AddComponent<EventSystem>();
        // InputSystemUIInputModule automatically configures its default UI actions on enable.
        go.AddComponent<InputSystemUIInputModule>();
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T c = go.GetComponent<T>();
        return c != null ? c : Undo.AddComponent<T>(go);
    }

    private static GameObject NewChild(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        return go;
    }

    private static RectTransform MakeRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(go, "Create UI " + name);
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static GameObject MakeCanvas(string name, Transform parent, int sortOrder)
    {
        RectTransform rect = MakeRect(name, parent);
        Canvas canvas = rect.gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortOrder;
        CanvasScaler scaler = rect.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .5f;
        rect.gameObject.AddComponent<GraphicRaycaster>();
        return rect.gameObject;
    }

    private static RectTransform Panel(string name, Transform parent, Color color, bool raycast)
    {
        RectTransform rect = MakeRect(name, parent);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        return rect;
    }

    private static TMP_Text MakeText(string name, Transform parent, string content, float size,
        Color color, TextAlignmentOptions alignment)
    {
        RectTransform rect = MakeRect(name, parent);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.richText = false;
        return text;
    }

    private static Button MakeButton(string name, Transform parent, string label, Vector2 position, Color color)
    {
        RectTransform rect = Panel(name, parent, new Color(.08f, .20f, .23f, .91f), true);
        AnchorBox(rect, new Vector2(.5f,.5f), new Vector2(94f, 112f), position);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        TMP_Text text = MakeText("Arrow", rect, label, 51f, color, TextAlignmentOptions.Center);
        Stretch(text.rectTransform, Vector2.zero, Vector2.zero);
        return button;
    }

    private static void MakeEdge(RectTransform rect, Color color)
    {
        var outline = rect.gameObject.AddComponent<Outline>();
        outline.effectColor = color;
        outline.effectDistance = new Vector2(2f,-2f);
    }

    private static void Stretch(RectTransform rect, Vector2 offsetMin, Vector2 offsetMax)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(.5f,.5f);
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
    }

    private static void AnchorBox(RectTransform rect, Vector2 anchor, Vector2 size, Vector2 pos)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(.5f,.5f);
        rect.sizeDelta = size;
        rect.anchoredPosition = pos;
    }

    private static Bounds ReadBounds(GameObject root)
    {
        Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
        if (all.Length == 0) return new Bounds(root.transform.position + Vector3.up * .7f, new Vector3(1f,1f,.6f));
        Bounds bounds = all[0].bounds;
        for (int i = 1; i < all.Length; i++) bounds.Encapsulate(all[i].bounds);
        return bounds;
    }

    private static Vector3 FromPropToPlayer(Vector3 position)
    {
        Camera cam = Object.FindFirstObjectByType<P2InteractionManager>()?.GetComponentInChildren<Camera>();
        Vector3 d = cam != null ? cam.transform.position - position : -Vector3.forward;
        d.y = 0f;
        if (d.sqrMagnitude < .05f) d = -Vector3.forward;
        return d.normalized;
    }
}
#endif
