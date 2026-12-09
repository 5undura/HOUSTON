#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// Does NOT edit/unpack the source prefab. Added components/children become prefab overrides.
public static class P2ThreeMonitorChairSetupEditor
{
    private const string SetupMenu = "Tools/HOUSTON/P2 Chair/1. Setup Selected Chair";
    private const string VerifyMenu = "Tools/HOUSTON/P2 Chair/2. Validate Selected Chair";

    [MenuItem(SetupMenu)]
    public static void SetupSelectedChair()
    {
        GameObject chair = Selection.activeGameObject;
        if (chair == null)
        {
            EditorUtility.DisplayDialog("P2 Chair Setup", "Hierarchy에서 의자 최상위 오브젝트를 선택하세요.", "OK");
            return;
        }
        if (chair.GetComponent<P2ThreeMonitorChair>() != null)
        {
            UpgradeExistingChair(chair);
            return;
        }
        if (chair.GetComponent("P2IncubatorTreatment") != null || chair.GetComponent("P2MedPodController") != null)
        {
            EditorUtility.DisplayDialog("P2 Chair Setup", "잘못된 선택입니다. MedPod가 아닌 의자 최상위 오브젝트를 선택하세요.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Setup P2 Three Monitor Chair");
        int group = Undo.GetCurrentGroup();

        // Keep any existing solid chair colliders. An extra local target helps E raycast.
        Transform rig = MakeChild(chair.transform, "P2_ChairRigPoints");
        Transform approach = MakeChild(rig, "ChairApproachEye"); // legacy reference only
        Transform approachL = MakeChild(rig, "ChairApproach_L");
        Transform approachF = MakeChild(rig, "ChairApproach_F");
        Transform approachR = MakeChild(rig, "ChairApproach_R");
        Transform sit = MakeChild(rig, "ChairSitEye");
        Transform left = MakeChild(rig, "LeftMonitorView");
        Transform center = MakeChild(rig, "CenterMonitorView");
        Transform right = MakeChild(rig, "RightMonitorView");
        Transform active = MakeChild(rig, "ActiveFocusProxy");

        // These are starting guesses relative to the chair's origin and forward (+Z).
        // The player must refine them in Scene view. DO NOT move the chair mesh.
        Place(approach, new Vector3(0f, 1.45f, -0.80f), Vector3.zero);
        Place(approachL, new Vector3(-0.95f, 1.45f, -0.32f), new Vector3(0f, 50f, 0f));
        Place(approachF, new Vector3(0f, 1.45f, -0.80f), Vector3.zero);
        Place(approachR, new Vector3(0.95f, 1.45f, -0.32f), new Vector3(0f, -50f, 0f));
        Place(sit, new Vector3(0f, 1.15f, -0.14f), Vector3.zero);
        Place(left, new Vector3(-0.035f, 1.16f, 0.07f), new Vector3(0f, -32f, 0f));
        Place(center, new Vector3(0f, 1.16f, 0.07f), Vector3.zero);
        Place(right, new Vector3(0.035f, 1.16f, 0.07f), new Vector3(0f, 32f, 0f));
        active.SetPositionAndRotation(center.position, center.rotation);

        Transform target = MakeChild(chair.transform, "ChairInteractionZone");
        Place(target, new Vector3(0f, 0.80f, -0.30f), Vector3.zero);
        BoxCollider box = target.GetComponent<BoxCollider>();
        if (box == null) box = Undo.AddComponent<BoxCollider>(target.gameObject);
        Undo.RecordObject(box, "Configure chair hotspot");
        box.isTrigger = false; // P2InteractionManager uses QueryTriggerInteraction.Ignore.
        box.size = new Vector3(0.72f, 0.85f, 0.42f);
        box.center = Vector3.zero;

        P2Interactable interactable = chair.GetComponent<P2Interactable>();
        if (interactable == null) interactable = Undo.AddComponent<P2Interactable>(chair);
        Undo.RecordObject(interactable, "Configure chair interaction");
        interactable.displayName = "Sit at Command Chair";
        interactable.focusViewPoint = active;
        // Nearest left/front/right approach is inserted before SitEye by the v2 manager.
        interactable.entryCameraWaypoints = new[] { sit };
        interactable.incubatorApproachCandidates = new[] { approachL, approachF, approachR };
        interactable.focusTransitionSeconds = 4.8f; // fallback only, v2 chair has separate timings.
        interactable.interactionDistance = 2.4f;
        interactable.focusFieldOfView = 65f;
        interactable.humanMotionAmount = 0.25f;
        interactable.hesitationChance = 0f;
        interactable.focusUI = null;
        interactable.closeOnCompletion = false;
        interactable.flagAwardedOnCompletion = "";
        interactable.requiredFlags = new string[0];

        P2ThreeMonitorChair controller = Undo.AddComponent<P2ThreeMonitorChair>(chair);
        Undo.RecordObject(controller, "Configure chair monitor switching");
        controller.leftMonitorView = left;
        controller.centerMonitorView = center;
        controller.rightMonitorView = right;
        controller.activeFocusProxy = active;
        controller.sitDownSeconds = 4.8f;
        controller.standUpSeconds = 2.6f;
        controller.switchSeconds = .65f;
        controller.startScreen = P2ThreeMonitorChair.ScreenSlot.Center;
        controller.wrapAround = false;
        controller.showMouseArrowButtons = true;
        controller.showKeyboardHint = true;

        EditorUtility.SetDirty(chair);
        EditorUtility.SetDirty(interactable);
        EditorUtility.SetDirty(controller);
        Undo.CollapseUndoOperations(group);

        Selection.activeGameObject = chair;
        EditorUtility.DisplayDialog("P2 Chair Setup", 
            "의자 v2 설치 완료!\n\n1) ChairApproach_L/F/R를 각각 실제 왼쪽/정면/오른쪽 통로 눈 위치로 이동\n2) ChairSitEye와 3개 MonitorView 조절\n3) P2ThreeMonitorChair에서 Sit Down / Stand Up Seconds 설정\n4) Play → 어느 방향이든 E → ESC", "OK");
    }

    [MenuItem(VerifyMenu)]
    public static void ValidateSelectedChair()
    {
        GameObject chair = Selection.activeGameObject;
        if (chair == null)
        {
            EditorUtility.DisplayDialog("P2 Chair Check", "Hierarchy에서 의자 최상위 오브젝트를 선택하세요.", "OK");
            return;
        }
        P2Interactable interactable = chair.GetComponent<P2Interactable>();
        P2ThreeMonitorChair chairSystem = chair.GetComponent<P2ThreeMonitorChair>();
        bool ok = true;
        ok &= Check(interactable != null && interactable.enabled, "P2Interactable component on chair");
        ok &= Check(chairSystem != null && chairSystem.enabled, "P2ThreeMonitorChair component on chair");
        if (interactable != null && chairSystem != null)
        {
            ok &= Check(interactable.focusViewPoint == chairSystem.activeFocusProxy && chairSystem.activeFocusProxy != null,
                "Interactable Focus View Point == ActiveFocusProxy");
            ok &= Check(chairSystem.leftMonitorView != null && chairSystem.centerMonitorView != null && chairSystem.rightMonitorView != null,
                "All three MonitorView points assigned");
            ok &= Check(interactable.entryCameraWaypoints != null && interactable.entryCameraWaypoints.Length == 1 &&
                interactable.entryCameraWaypoints[0] != null,
                "SitEye waypoint assigned");
            ok &= Check(interactable.incubatorApproachCandidates != null && interactable.incubatorApproachCandidates.Length == 3 &&
                interactable.incubatorApproachCandidates[0] != null && interactable.incubatorApproachCandidates[1] != null &&
                interactable.incubatorApproachCandidates[2] != null,
                "3 directional approach candidates assigned");
        }
        ok &= Check(chair.GetComponentInChildren<Collider>(true) != null, "Chair has at least one Collider");
        P2InteractionManager interactionManager = Object.FindFirstObjectByType<P2InteractionManager>();
        ok &= Check(interactionManager != null && interactionManager.enabled, "P2InteractionManager active in scene");
        ok &= Check(Object.FindFirstObjectByType<P2FirstPersonController>() != null, "P2FirstPersonController exists");
        EditorUtility.DisplayDialog("P2 Chair Validation", ok ?
            "기본 참조 확인 완료. Console도 확인하세요.\n카메라 위치 및 Raycast 통과 여부는 Play에서 확인해야 합니다." :
            "누락 항목이 있습니다. Console의 [P2 Chair] 메시지를 확인하세요.", "OK");
    }

    [MenuItem("Tools/HOUSTON/P2 Chair/3. Upgrade Existing Chair to v2")]
    public static void UpgradeSelectedChair()
    {
        GameObject chair = Selection.activeGameObject;
        if (chair == null || chair.GetComponent<P2ThreeMonitorChair>() == null)
        {
            EditorUtility.DisplayDialog("P2 Chair Upgrade", "기존 v1 의자 최상위 오브젝트를 선택하세요.", "OK");
            return;
        }
        UpgradeExistingChair(chair);
    }

    private static void UpgradeExistingChair(GameObject chair)
    {
        P2Interactable interactable = chair.GetComponent<P2Interactable>();
        P2ThreeMonitorChair controller = chair.GetComponent<P2ThreeMonitorChair>();
        if (interactable == null || controller == null) return;
        Undo.SetCurrentGroupName("Upgrade P2 chair to multi-direction v2");
        int group = Undo.GetCurrentGroup();
        Transform rig = MakeChild(chair.transform, "P2_ChairRigPoints");
        Transform legacy = rig.Find("ChairApproachEye");
        Transform sit = rig.Find("ChairSitEye");
        if (sit == null) sit = MakeChild(rig, "ChairSitEye");
        Vector3 centerPos = legacy != null ? legacy.localPosition : new Vector3(0f, 1.45f, -.80f);
        Vector3 leftPos = centerPos + new Vector3(-.95f, 0f, .30f);
        Vector3 rightPos = centerPos + new Vector3(.95f, 0f, .30f);
        Transform l = CreateApproachIfMissing(rig, "ChairApproach_L", leftPos, new Vector3(0f, 50f, 0f));
        Transform f = CreateApproachIfMissing(rig, "ChairApproach_F", centerPos,
            legacy != null ? legacy.localEulerAngles : Vector3.zero);
        Transform r = CreateApproachIfMissing(rig, "ChairApproach_R", rightPos, new Vector3(0f, -50f, 0f));
        Undo.RecordObject(interactable, "Upgrade chair approach references");
        Undo.RecordObject(controller, "Set chair motion timing");
        interactable.entryCameraWaypoints = new[] { sit };
        interactable.incubatorApproachCandidates = new[] { l, f, r };
        controller.sitDownSeconds = Mathf.Max(controller.sitDownSeconds, 4.8f);
        controller.standUpSeconds = Mathf.Max(controller.standUpSeconds, 2.6f);
        EditorUtility.SetDirty(interactable);
        EditorUtility.SetDirty(controller);
        Undo.CollapseUndoOperations(group);
        EditorUtility.DisplayDialog("P2 Chair Upgrade",
            "v2 업그레이드 완료. 기존 SitEye/MonitorView 위치는 유지했습니다.\n\n신규 ChairApproach_L/F/R 위치를 조정하세요.\n기존 ChairApproachEye는 호환성을 위해 남겼지만 더 이상 이동 경로에 사용하지 않습니다.", "OK");
    }

    private static Transform CreateApproachIfMissing(Transform parent, string name, Vector3 localPosition, Vector3 localEuler)
    {
        Transform t = parent.Find(name);
        if (t != null) return t; // Never overwrite positions tuned by the user.
        t = MakeChild(parent, name);
        Place(t, localPosition, localEuler);
        return t;
    }

    private static bool Check(bool condition, string description)
    {
        if (condition) Debug.Log("[P2 Chair] OK: " + description);
        else Debug.LogError("[P2 Chair] MISSING/WRONG: " + description);
        return condition;
    }

    private static Transform MakeChild(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing;
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        Undo.SetTransformParent(go.transform, parent, "Parent " + name);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;
        return go.transform;
    }

    private static void Place(Transform t, Vector3 position, Vector3 euler)
    {
        Undo.RecordObject(t, "Set up chair rig point");
        t.localPosition = position;
        t.localRotation = Quaternion.Euler(euler);
        t.localScale = Vector3.one;
    }
}
#endif
