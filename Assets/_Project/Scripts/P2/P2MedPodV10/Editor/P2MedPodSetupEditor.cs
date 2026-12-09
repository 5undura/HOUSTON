#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

// One-click, non-destructive setup for the scene instance of P2_MedPod_01.
// Creates child rig points as prefab INSTANCE OVERRIDES; no Unpack required.
public static class P2MedPodSetupEditor
{
    private const string BasePath = "Assets/_Project/Scripts/P2/P2MedPodV10/Shaders";

    [MenuItem("Tools/P2/MedPod v10/1. Setup Selected MedPod")]
    private static void Setup()
    {
        GameObject root = Selection.activeGameObject;
        if (root == null || EditorUtility.IsPersistent(root))
        {
            EditorUtility.DisplayDialog("MedPod v10", "Hierarchy에서 P2_MedPod_01 (씬 오브젝트)을 먼저 선택하세요.", "OK");
            return;
        }
        Transform screen = FindChildBySuffix(root.transform, "_Screen", "Screen");
        Transform lidMesh = FindChildBySuffix(root.transform, "_Lid", "Lid");
        if (screen == null || lidMesh == null || screen == lidMesh)
        {
            EditorUtility.DisplayDialog("MedPod v10", "선택한 루트 아래에 이름이 _Screen, _Lid 로 끝나는 모델이 있어야 합니다. 부모 P2_MedPod_01을 선택하세요.", "OK");
            return;
        }
        int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Setup P2 MedPod v10");
        Collider screenCollider = screen.GetComponent<Collider>();
        if (screenCollider == null) screenCollider = Undo.AddComponent<BoxCollider>(screen.gameObject);
        if (screenCollider is MeshCollider && ((MeshCollider)screenCollider).convex == false)
            Debug.Log("MedPod v10: Screen uses a non-convex MeshCollider. That is OK for static geometry.", screen);
        screenCollider.isTrigger = false;

        P2MedPodLid lid = root.GetComponent<P2MedPodLid>();
        if (lid == null) lid = Undo.AddComponent<P2MedPodLid>(root);
        P2MedPodController medPod = root.GetComponent<P2MedPodController>();
        if (medPod == null) medPod = Undo.AddComponent<P2MedPodController>(root);

        Renderer lidRenderer = lidMesh.GetComponentInChildren<Renderer>(true);
        Bounds bounds = FindAllBounds(root.transform);
        Bounds lidBounds = lidRenderer != null ? lidRenderer.bounds : bounds;
        Transform rig = GetOrMakeChild(root.transform, "MedPod_RigPoints");
        Vector3 forward = root.transform.forward;
        Vector3 right = root.transform.right;
        Vector3 up = root.transform.up;
        Vector3 center = bounds.center;
        float halfX = Mathf.Max(0.45f, Vector3.Dot(bounds.extents, Abs(right)));
        float halfZ = Mathf.Max(0.85f, Vector3.Dot(bounds.extents, Abs(forward)));
        float floor = bounds.min.y;
        // These are PLACEHOLDERS: player must adjust to the actual bed, pillow and hinge.
        float standingY = floor + 1.45f;
        float sittingY = floor + 0.94f;
        float lyingY = floor + 0.66f;
        Vector3 stand = new Vector3(center.x, standingY, center.z);
        Vector3 seat = new Vector3(center.x, sittingY, center.z);
        Vector3 lie = new Vector3(center.x, lyingY, center.z);
        Vector3 bedside = stand + right * (halfX + 0.2f);
        Transform aL = GetOrMakePose(rig, "Approach_L", stand - right * (halfX + 0.70f), Quaternion.LookRotation(right, up));
        Transform aR = GetOrMakePose(rig, "Approach_R", stand + right * (halfX + 0.70f), Quaternion.LookRotation(-right, up));
        Transform aF = GetOrMakePose(rig, "Approach_F", stand + forward * (halfZ + 0.65f), Quaternion.LookRotation(-forward, up));
        Transform w1 = GetOrMakePose(rig, "Waypoint_01_Bedside", bedside, Quaternion.LookRotation(-right, up));
        Transform w2 = GetOrMakePose(rig, "Waypoint_02_Sit", seat + forward * 0.10f,
            Quaternion.LookRotation((forward + up * 0.10f).normalized, up));
        Transform w3 = GetOrMakePose(rig, "Waypoint_03_Recline", lie - forward * (halfZ * 0.28f) + up * 0.22f,
            Quaternion.LookRotation((forward * 0.35f + up).normalized, forward));
        Transform final = GetOrMakePose(rig, "FocusViewPoint", lie - forward * (halfZ * 0.62f),
            Quaternion.LookRotation(up, forward));
        Transform hinge = GetOrMakePose(rig, "LidHinge", lidBounds.center - forward * (halfZ * 0.85f), root.transform.rotation);

        SerializedObject sl = new SerializedObject(lid);
        sl.FindProperty("lidMesh").objectReferenceValue = lidMesh;
        sl.FindProperty("hingePoint").objectReferenceValue = hinge;
        sl.ApplyModifiedProperties();

        P2FirstPersonController player = Object.FindFirstObjectByType<P2FirstPersonController>();
        P2InfectionStatus infection = player != null ? player.GetComponent<P2InfectionStatus>() : null;
        P2InfectionProgression progression = player != null ? player.GetComponent<P2InfectionProgression>() : null;
        P2CameraEffects effects = player != null ? player.GetComponent<P2CameraEffects>() : null;
        Camera camera = player != null ? player.GetComponentInChildren<Camera>() : null;

        SerializedObject sp = new SerializedObject(medPod);
        sp.FindProperty("screenCollider").objectReferenceValue = screenCollider;
        sp.FindProperty("lid").objectReferenceValue = lid;
        sp.FindProperty("playerController").objectReferenceValue = player;
        sp.FindProperty("infection").objectReferenceValue = infection;
        sp.FindProperty("progression").objectReferenceValue = progression;
        sp.FindProperty("cameraEffects").objectReferenceValue = effects;
        sp.FindProperty("playerCamera").objectReferenceValue = camera;
        sp.FindProperty("lyingEyePoint").objectReferenceValue = final;
        SetArray(sp.FindProperty("approachCandidates"), aL, aF, aR);
        SetArray(sp.FindProperty("entryWaypoints"), w1, w2, w3);
        sp.ApplyModifiedProperties();

        if (player != null)
        {
            P2HoverHighlightManager hover = player.GetComponent<P2HoverHighlightManager>();
            if (hover == null) hover = Undo.AddComponent<P2HoverHighlightManager>(player.gameObject);
            SerializedObject sh = new SerializedObject(hover);
            sh.FindProperty("playerCamera").objectReferenceValue = camera;
            sh.FindProperty("playerController").objectReferenceValue = player;
            sh.FindProperty("progress").objectReferenceValue = player.GetComponent<P2InteractionProgress>();
            sh.ApplyModifiedProperties();
        }

        P2OutlineTarget outline = screen.GetComponent<P2OutlineTarget>();
        if (outline == null) outline = Undo.AddComponent<P2OutlineTarget>(screen.gameObject);
        Material material = GetOrCreateOutlineMaterial();
        SerializedObject so = new SerializedObject(outline);
        so.FindProperty("outlineMaterial").objectReferenceValue = material;
        Renderer[] renderers = screen.GetComponentsInChildren<Renderer>(true);
        SerializedProperty sources = so.FindProperty("sourceRenderers");
        sources.arraySize = renderers.Length;
        for (int i = 0; i < renderers.Length; i++)
            sources.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
        so.ApplyModifiedProperties();

        if (screen.GetComponentInParent<P2Interactable>() != null ||
            screen.GetComponentInParent<P2IncubatorTreatment>() != null)
            Debug.LogError("MedPod v10: LEGACY P2Interactable / P2IncubatorTreatment exists on MedPod root or Screen. Remove those components from THIS pod only; they block the new sequence.", root);
        if (lidMesh.GetComponentInParent<Animator>() != null)
            Debug.LogWarning("MedPod v10: Animator found on Lid or its parent. Disable/remove the lid Animator to prevent animation fighting script-driven rotation.", lidMesh);
        if (player == null || infection == null || progression == null || effects == null || camera == null)
            Debug.LogError("MedPod v10: Player references incomplete. Check P2_Player and its Camera/Effects/Infection components.", root);

        EditorUtility.SetDirty(root);
        Undo.CollapseUndoOperations(group);
        Selection.activeGameObject = root;
        EditorUtility.DisplayDialog("MedPod v10 Setup Complete",
            "RigPoints 8개를 만들고 Lid/MedPod/Highlight를 연결했습니다.\n\n반드시 CameraPoints의 각 위치/회전과 LidHinge를 실제 모델에 맞게 수정하세요.\n\n기존 MedPod용 P2Interactable/P2IncubatorTreatment가 있다면 제거 후 Play 하세요.", "OK");
        Debug.Log("MedPod v10: Setup finished. Adjust RigPoints, hinge and Lid Open Angle in Inspector BEFORE Play.", root);
    }

    [MenuItem("Tools/P2/MedPod v10/2. Validate Selected MedPod")]
    private static void Validate()
    {
        GameObject root = Selection.activeGameObject;
        if (root == null) { Debug.LogError("Select the P2_MedPod_01 root in Hierarchy."); return; }
        P2MedPodController medPod = root.GetComponent<P2MedPodController>();
        P2MedPodLid lid = root.GetComponent<P2MedPodLid>();
        if (medPod == null || lid == null)
        {
            Debug.LogError("MedPod v10: root needs P2MedPodController and P2MedPodLid. Run Setup.", root);
            return;
        }
        SerializedObject so = new SerializedObject(medPod);
        string[] refs = {"screenCollider", "lid", "playerController", "infection", "progression", "cameraEffects", "playerCamera", "lyingEyePoint"};
        bool okay = true;
        foreach (string name in refs)
        {
            if (so.FindProperty(name).objectReferenceValue != null) continue;
            okay = false;
            Debug.LogError("MedPod missing Inspector field: " + name, root);
        }
        if (root.GetComponentInChildren<P2Interactable>(true) != null ||
            root.GetComponentInChildren<P2IncubatorTreatment>(true) != null)
        {
            okay = false;
            Debug.LogError("MedPod: remove the old P2Interactable and P2IncubatorTreatment from this device ONLY. Keep P2InteractionManager on P2_Player.", root);
        }
        if (okay) Debug.Log("MedPod v10: all required references assigned. Camera points/hinge must still be visually calibrated.", root);
    }

    private static Vector3 Abs(Vector3 a) => new Vector3(Mathf.Abs(a.x), Mathf.Abs(a.y), Mathf.Abs(a.z));

    private static Bounds FindAllBounds(Transform root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        bool any = false;
        Bounds b = new Bounds(root.position, Vector3.one * 2f);
        foreach (Renderer r in renderers)
        {
            if (!any) { b = r.bounds; any = true; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    private static Transform FindChildBySuffix(Transform root, string suffix, string plain)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == root) continue;
            string s = t.name;
            if (s.EndsWith(suffix, System.StringComparison.OrdinalIgnoreCase) ||
                s.Equals(plain, System.StringComparison.OrdinalIgnoreCase)) return t;
        }
        return null;
    }

    private static Transform GetOrMakeChild(Transform parent, string name)
    {
        Transform tr = parent.Find(name);
        if (tr != null) return tr;
        GameObject go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static Transform GetOrMakePose(Transform parent, string name, Vector3 pos, Quaternion rotation)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing; // never overwrite manual edits on re-run
        Transform tr = GetOrMakeChild(parent, name);
        tr.position = pos;
        tr.rotation = rotation;
        return tr;
    }

    private static void SetArray(SerializedProperty array, params Transform[] values)
    {
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
    }

    private static Material GetOrCreateOutlineMaterial()
    {
        string path = BasePath + "/P2MedPodOutline.mat";
        Material found = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (found != null) return found;
        Shader shader = Shader.Find("Hidden/P2/OutlineShellURP");
        if (shader == null)
        {
            Debug.LogError("MedPod outline shader not imported. Check P2OutlineShellURP.shader and wait for Unity to finish compiling.");
            return null;
        }
        Material material = new Material(shader);
        material.name = "P2MedPodOutline";
        AssetDatabase.CreateAsset(material, path);
        AssetDatabase.SaveAssets();
        return material;
    }
}
#endif
