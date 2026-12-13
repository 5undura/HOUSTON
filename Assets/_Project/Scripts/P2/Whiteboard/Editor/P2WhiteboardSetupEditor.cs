#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using TMPro;

// Tools > HOUSTON > P2 Whiteboard. Does not modify existing player scripts.
public static class P2WhiteboardSetupEditor
{
    private static readonly Color Cyan = new Color(0.56f, 0.86f, 0.77f);

    [MenuItem("Tools/HOUSTON/P2 Whiteboard/1. Setup Selected Board")]
    private static void SetupBoard()
    {
        GameObject board = Selection.activeGameObject;
        if (board == null)
        {
            EditorUtility.DisplayDialog("P2 Whiteboard", "Hierarchy에서 화이트보드 모델의 최상위 오브젝트를 선택하세요.", "OK");
            return;
        }
        if (board.GetComponentInChildren<P2WhiteboardInspect>(true) != null)
        {
            EditorUtility.DisplayDialog("P2 Whiteboard", "이 보드에는 이미 시스템이 있습니다. 다시 실행하지 말고 기존 WhiteboardRig를 편집하세요.", "OK");
            return;
        }
        EnsureEventSystem();
        Bounds bounds = FindBounds(board);
        Vector3 center = bounds.center;
        P2InteractionManager manager = Object.FindFirstObjectByType<P2InteractionManager>();
        Camera cam = manager != null ? manager.GetComponentInChildren<Camera>() : Camera.main;
        Vector3 front = cam != null ? cam.transform.position - center : board.transform.forward;
        front.y = 0f;
        if (front.sqrMagnitude < .02f) front = board.transform.forward;
        front.Normalize();
        Quaternion screenFacing = Quaternion.LookRotation(front, Vector3.up);

        Transform rig = Child("WhiteboardRig", board.transform);
        Transform boardEye = Child("BoardViewPoint", rig);
        float size = Mathf.Max(bounds.size.x, bounds.size.y);
        float distance = Mathf.Clamp(size * 1.15f, 1.0f, 2.6f);
        boardEye.position = center + front * distance;
        boardEye.rotation = Quaternion.LookRotation(center - boardEye.position, Vector3.up);
        Transform activeEye = Child("BoardActiveFocusPoint", rig);
        activeEye.SetPositionAndRotation(boardEye.position, boardEye.rotation);

        Transform hit = Child("BoardInteractionZone", board.transform);
        hit.position = center + front * .065f;
        hit.rotation = screenFacing;
        BoxCollider box = Undo.AddComponent<BoxCollider>(hit.gameObject);
        box.isTrigger = false;
        box.size = new Vector3(Mathf.Max(.5f, ProjectSize(bounds, hit.right) * .92f),
                               Mathf.Max(.45f, ProjectSize(bounds, Vector3.up) * .92f), .06f);
        P2Interactable interactable = Undo.AddComponent<P2Interactable>(hit.gameObject);
        interactable.displayName = "Whiteboard Clues";
        interactable.focusViewPoint = activeEye;
        interactable.focusFieldOfView = 52f;
        interactable.focusTransitionSeconds = .85f;
        interactable.interactionDistance = 3f;
        interactable.humanMotionAmount = .15f;
        interactable.hesitationChance = .02f;
        interactable.focusNearClipPlane = .02f;

        P2WhiteboardInspect inspect = Undo.AddComponent<P2WhiteboardInspect>(hit.gameObject);
        inspect.boardRoot = board.transform;
        inspect.whiteboardRig = rig;
        inspect.boardViewPoint = boardEye;
        inspect.activeFocusPoint = activeEye;
        inspect.viewingCamera = cam;

        GameObject canvas = MakeCanvas(hit);
        interactable.focusUI = canvas;
        CreateHeader(canvas.transform);
        TMP_Text status = MakeText("ClueStatus", canvas.transform,
            "CLICK A CLUE TO INSPECT   /   ESC: EXIT", 22, Cyan, TextAlignmentOptions.Center);
        Anchor(status.rectTransform, new Vector2(.5f, 0f), new Vector2(1300, 50), new Vector2(0, 48));
        Button back = CreateBackButton(canvas.transform);
        inspect.backButton = back;
        inspect.statusText = status;
        canvas.SetActive(false);

        EditorUtility.SetDirty(inspect);
        EditorUtility.SetDirty(interactable);
        Selection.activeGameObject = boardEye.gameObject;
        EditorUtility.DisplayDialog("P2 Whiteboard", "화이트보드의 E 상호작용 및 전체 보기 카메라를 만들었습니다.\n\n다음: (1) BoardViewPoint 위치 확인 (2) 실제 단서 오브젝트를 하나씩 선택하고 2번 메뉴를 실행하세요.\n\n기존 보드와 단서는 움직이거나 복제하지 않았습니다.", "OK");
    }

    [MenuItem("Tools/HOUSTON/P2 Whiteboard/2. Add Click Zone For Selected Clue")]
    private static void SetupClue()
    {
        GameObject clueObject = Selection.activeGameObject;
        if (clueObject == null)
        {
            EditorUtility.DisplayDialog("P2 Whiteboard", "Hierarchy에서 보드에 붙어 있는 실제 단서(메시/이미지 오브젝트)를 선택하세요.", "OK");
            return;
        }
        P2WhiteboardInspect owner = null;
        foreach (P2WhiteboardInspect inspect in Object.FindObjectsByType<P2WhiteboardInspect>(FindObjectsSortMode.None))
        {
            if (inspect.boardRoot != null && clueObject.transform.IsChildOf(inspect.boardRoot) &&
                clueObject.GetComponentInParent<P2WhiteboardClue>() == null)
            { owner = inspect; break; }
        }
        if (owner == null)
        {
            EditorUtility.DisplayDialog("P2 Whiteboard", "선택한 단서가 화이트보드 아래에 있지 않습니다.\n먼저 1번 메뉴로 보드 설정 후, 보드의 자식인 실제 단서 오브젝트를 선택하세요.", "OK");
            return;
        }
        if (clueObject.GetComponentInChildren<P2WhiteboardClue>(true) != null)
        {
            EditorUtility.DisplayDialog("P2 Whiteboard", "선택한 오브젝트 아래에 이미 클릭 영역이 있습니다.", "OK");
            return;
        }
        Renderer[] renderers = clueObject.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
        {
            EditorUtility.DisplayDialog("P2 Whiteboard", "선택한 단서에 Renderer가 없습니다. 실제 종이/포스터 메시 오브젝트를 선택해 주세요.", "OK");
            return;
        }
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        Vector3 center = bounds.center;
        Vector3 normal = (owner.boardViewPoint.position - center).normalized;
        Quaternion facing = Quaternion.LookRotation(normal, Vector3.up);

        Transform click = Child("ClueClick_" + clueObject.name, owner.whiteboardRig);
        click.position = center + normal * .03f;
        click.rotation = facing;
        BoxCollider box = Undo.AddComponent<BoxCollider>(click.gameObject);
        box.isTrigger = false;
        box.size = new Vector3(Mathf.Max(.08f, ProjectSize(bounds, click.right) * 1.02f),
                               Mathf.Max(.08f, ProjectSize(bounds, click.up) * 1.02f), .05f);
        P2WhiteboardClue mark = Undo.AddComponent<P2WhiteboardClue>(click.gameObject);
        mark.whiteboard = owner;
        mark.clueTitle = clueObject.name;

        Transform closeEye = Child("ClueView_" + clueObject.name, owner.whiteboardRig);
        float near = Mathf.Clamp(Mathf.Max(box.size.x, box.size.y) * .98f, .28f, .85f);
        closeEye.position = center + normal * near;
        closeEye.rotation = Quaternion.LookRotation(center - closeEye.position, Vector3.up);
        mark.closeupViewPoint = closeEye;
        EditorUtility.SetDirty(mark);
        Selection.activeGameObject = closeEye.gameObject;
        EditorUtility.DisplayDialog("P2 Whiteboard", "단서 클릭 영역과 근접 카메라 지점을 생성했습니다.\n\nClueView_... 를 선택한 상태로 Scene에서 W/E로 위치·방향을 맞추세요. 카메라에서 너무 커 보이면 보드 쪽에서 멀어지도록 이동하면 됩니다.\n실제 단서 모델은 그대로 남습니다.", "OK");
    }

    [MenuItem("Tools/HOUSTON/P2 Whiteboard/3. Validate Current Scene")]
    private static void Validate()
    {
        int errors = 0;
        if (Object.FindFirstObjectByType<P2InteractionManager>() == null)
        { Debug.LogError("[P2Whiteboard] Existing P2InteractionManager not found."); errors++; }
        P2WhiteboardInspect[] all = Object.FindObjectsByType<P2WhiteboardInspect>(FindObjectsSortMode.None);
        foreach (P2WhiteboardInspect board in all)
        {
            P2Interactable target = board.GetComponent<P2Interactable>();
            if (board.boardViewPoint == null || board.activeFocusPoint == null || board.viewingCamera == null ||
                target == null || target.focusViewPoint != board.activeFocusPoint || board.boardRoot == null)
            { Debug.LogError("[P2Whiteboard] Missing/incorrect board reference.", board); errors++; }
            else Debug.Log("[P2Whiteboard] Board references OK.", board);
        }
        foreach (P2WhiteboardClue clue in Object.FindObjectsByType<P2WhiteboardClue>(FindObjectsSortMode.None))
        {
            if (clue.whiteboard == null || clue.closeupViewPoint == null || clue.GetComponent<Collider>() == null)
            { Debug.LogError("[P2Whiteboard] Missing clue reference or collider.", clue); errors++; }
            else Debug.Log("[P2Whiteboard] Clue OK: " + clue.clueTitle, clue);
        }
        Debug.Log("[P2Whiteboard] Validation finished. Issues: " + errors + "; boards=" + all.Length);
    }

    private static Transform Child(string name, Transform parent)
    {
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static Bounds FindBounds(GameObject root)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(root.transform.position, new Vector3(1.5f, 1f, .06f));
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private static float ProjectSize(Bounds b, Vector3 axis)
    {
        Vector3 a = axis.normalized;
        Vector3 e = b.extents;
        return 2f * (Mathf.Abs(a.x) * e.x + Mathf.Abs(a.y) * e.y + Mathf.Abs(a.z) * e.z);
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindFirstObjectByType<EventSystem>() != null) return;
        GameObject obj = new GameObject("EventSystem (Whiteboard)");
        Undo.RegisterCreatedObjectUndo(obj, "Create EventSystem");
        obj.AddComponent<EventSystem>();
        obj.AddComponent<InputSystemUIInputModule>();
    }

    private static GameObject MakeCanvas(Transform parent)
    {
        GameObject obj = new GameObject("WhiteboardCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(obj, "Create Whiteboard Canvas");
        obj.transform.SetParent(parent, false);
        Canvas canvas = obj.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 214;
        CanvasScaler scaler = obj.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .5f;
        return obj;
    }

    private static void CreateHeader(Transform canvas)
    {
        TMP_Text label = MakeText("Header", canvas, "HOUSTON / WHITEBOARD ARCHIVE", 27, Cyan, TextAlignmentOptions.Left);
        Anchor(label.rectTransform, new Vector2(0f,1f), new Vector2(670,70), new Vector2(380,-55));
    }

    private static Button CreateBackButton(Transform parent)
    {
        GameObject obj = new GameObject("BackToBoardButton", typeof(RectTransform), typeof(Image), typeof(Button));
        Undo.RegisterCreatedObjectUndo(obj, "Create Back button");
        obj.transform.SetParent(parent, false);
        Image img = obj.GetComponent<Image>();
        img.color = new Color(.035f, .11f, .12f, .86f);
        Button button = obj.GetComponent<Button>();
        button.targetGraphic = img;
        RectTransform rect = obj.GetComponent<RectTransform>();
        Anchor(rect, new Vector2(1f,1f), new Vector2(225,72), new Vector2(-155,-60));
        TMP_Text label = MakeText("Text", obj.transform, "BACK TO BOARD", 22, Cyan, TextAlignmentOptions.Center);
        Stretch(label.rectTransform);
        return button;
    }

    private static TMP_Text MakeText(string name, Transform parent, string content, float size, Color color, TextAlignmentOptions alignment)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        Undo.RegisterCreatedObjectUndo(obj, "Create text " + name);
        obj.transform.SetParent(parent, false);
        TMP_Text txt = obj.GetComponent<TextMeshProUGUI>();
        txt.text = content;
        txt.fontSize = size;
        txt.color = color;
        txt.alignment = alignment;
        txt.raycastTarget = false;
        return txt;
    }

    private static void Anchor(RectTransform rt, Vector2 anchor, Vector2 size, Vector2 pos)
    {
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(.5f, .5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
#endif
