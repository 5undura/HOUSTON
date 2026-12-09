using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TMPro;

// Adds a physical, animated stack of blueprint sheets to the EXISTING v9 interaction manager.
// Put on the SAME GameObject as P2Interactable. Neither player nor manager scripts are replaced.
[DisallowMultipleComponent]
[RequireComponent(typeof(P2Interactable))]
public sealed class P2Seq01BlueprintDesk : P2InteractionExtension
{
    [Serializable]
    public class BlueprintSheet
    {
        public string vesselName = "VESPER-09";
        public Texture2D image;
        [Tooltip("Only this record unlocks the optional 'inspected correct blueprint' flag.")]
        public bool matchingVessel;
    }

    [Header("3D sheet positions (stationary anchors)")]
    public Transform deskStackAnchor;
    public Transform inspectAnchor;
    public Transform stackRoot;
    [Min(0.2f)] public float sheetWidth = 1.12f;
    [Min(0.2f)] public float sheetHeight = 0.76f;
    [Range(0.001f, 0.012f)] public float sheetSpacing = 0.0035f;

    [Header("Images and archive identity")]
    public BlueprintSheet[] sheets = new BlueprintSheet[0];
    public P2InteractionProgress progress;
    public string inspectedFlag = "p2_seq01_blueprint_inspected";
    [Min(0f)] public float matchingPageReadSeconds = 0.9f;

    [Header("Camera prop animation")]
    [Min(0.05f)] public float pickUpSeconds = 0.55f;
    [Min(0.05f)] public float putDownSeconds = 0.45f;
    [Min(0.15f)] public float pageTurnSeconds = 0.70f;

    [Header("UI - assigned automatically by Tools > HOUSTON > SEQ 01")]
    public Button previousButton;
    public Button nextButton;
    public TMP_Text counterText;
    public TMP_Text guidanceText;

    private readonly List<Page> order = new List<Page>();
    private Coroutine moving;
    private Coroutine turning;
    private bool focused;
    private bool ready;
    private bool turningForward;
    private int shownIndex;
    private float matchingReadTimer;
    private Material paperBackMaterial;

    private sealed class Page
    {
        public Transform pivot;
        public Mesh geometry;
        public Material faceMaterial;
        public BlueprintSheet data;
    }

    private void Awake()
    {
        if (progress == null) progress = FindFirstObjectByType<P2InteractionProgress>();
        if (previousButton != null) previousButton.onClick.AddListener(PreviousPage);
        if (nextButton != null) nextButton.onClick.AddListener(NextPage);
        SpawnSheets();
        if (stackRoot != null && deskStackAnchor != null)
            ApplyAnchorInstant(deskStackAnchor);
        UpdateCaption();
    }

    private void Update()
    {
        if (!focused || !ready || turning != null || order.Count == 0) return;

        // Clicking the visible arrows is primary. Keyboard arrows work as an alternative.
        if (UnityEngine.InputSystem.Keyboard.current != null)
        {
            var keyboard = UnityEngine.InputSystem.Keyboard.current;
            if (keyboard.rightArrowKey.wasPressedThisFrame) NextPage();
            else if (keyboard.leftArrowKey.wasPressedThisFrame) PreviousPage();
        }
        if (order[0].data != null && order[0].data.matchingVessel)
        {
            matchingReadTimer += Time.deltaTime;
            if (matchingReadTimer >= matchingPageReadSeconds && progress != null &&
                !string.IsNullOrWhiteSpace(inspectedFlag))
                progress.UnlockFlag(inspectedFlag);
        }
        else matchingReadTimer = 0f;
    }

    public override void OnFocusBegin(P2Interactable owner)
    {
        focused = true;
        ready = false;
        matchingReadTimer = 0f;
        MoveTo(inspectAnchor, pickUpSeconds);
        SetButtonsEnabled(false);
    }

    public override void OnFocusReady(P2Interactable owner)
    {
        ready = true;
        SetButtonsEnabled(order.Count > 1);
        UpdateCaption();
    }

    public override void OnFocusEnd(P2Interactable owner)
    {
        ready = false;
        focused = false;
        matchingReadTimer = 0f;
        if (turning != null)
        {
            StopCoroutine(turning);
            turning = null;
            if (!turningForward && order.Count > 1)
            {
                Page restored = order[0];
                order.RemoveAt(0);
                order.Add(restored);
            }
            foreach (Page page in order) if (page.pivot != null) page.pivot.localRotation = Quaternion.identity;
            RefreshDepth();
        }
        SetButtonsEnabled(false);
        MoveTo(deskStackAnchor, putDownSeconds);
    }

    public void NextPage()
    {
        if (!focused || !ready || turning != null || order.Count < 2) return;
        turningForward = true;
        turning = StartCoroutine(FlipPage(true));
    }

    public void PreviousPage()
    {
        if (!focused || !ready || turning != null || order.Count < 2) return;
        turningForward = false;
        turning = StartCoroutine(FlipPage(false));
    }

    private IEnumerator FlipPage(bool forward)
    {
        SetButtonsEnabled(false);
        Page flipping;
        if (forward)
            flipping = order[0];
        else
        {
            // Last sheet comes from below, folds back onto the top.
            flipping = order[order.Count - 1];
            order.RemoveAt(order.Count - 1);
            order.Insert(0, flipping);
            RefreshDepth();
            flipping.pivot.localRotation = Quaternion.Euler(0f, 170f, 0f);
        }

        Quaternion start = forward ? Quaternion.identity : Quaternion.Euler(0f, 170f, 0f);
        Quaternion finish = forward ? Quaternion.Euler(0f, -170f, 0f) : Quaternion.identity;
        float elapsed = 0f;
        while (elapsed < pageTurnSeconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.15f, pageTurnSeconds));
            // Two-stage blend gives a small amount of weight and resistance to the paper.
            float eased = t * t * (3f - 2f * t);
            if (flipping.pivot != null)
                flipping.pivot.localRotation = Quaternion.Slerp(start, finish, eased);
            yield return null;
        }

        if (forward)
        {
            order.RemoveAt(0);
            order.Add(flipping); // old top becomes bottom
        }
        else
        {
            // last sheet is already inserted at the front
        }
        if (flipping.pivot != null) flipping.pivot.localRotation = Quaternion.identity;
        shownIndex = (shownIndex + (forward ? 1 : -1) + order.Count) % order.Count;
        RefreshDepth();
        UpdateCaption();
        matchingReadTimer = 0f;
        turning = null;
        SetButtonsEnabled(focused && ready);
    }

    private void SpawnSheets()
    {
        if (stackRoot == null) return;
        if (sheets == null || sheets.Length == 0)
        {
            Debug.LogWarning("BlueprintDesk: No sheets. Add 2+ textures in the Inspector.", this);
            return;
        }
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null) shader = Shader.Find("Unlit/Texture");
        if (shader == null)
        {
            Debug.LogError("BlueprintDesk: Cannot find a compatible Unlit shader.", this);
            return;
        }
        paperBackMaterial = new Material(shader) { name = "Runtime_Blueprint_Paper_Back" };
        SetMaterialColor(paperBackMaterial, new Color(0.80f, 0.82f, 0.78f, 1f));
        for (int i = 0; i < sheets.Length; ++i)
        {
            if (sheets[i] == null) continue;
            GameObject pivotGO = new GameObject("Sheet_" + (i + 1).ToString("00") + "_" + sheets[i].vesselName);
            pivotGO.transform.SetParent(stackRoot, false);
            GameObject meshGO = new GameObject("PaperMesh");
            meshGO.transform.SetParent(pivotGO.transform, false);
            meshGO.transform.localPosition = new Vector3(sheetWidth * 0.5f, 0f, 0f);
            var filter = meshGO.AddComponent<MeshFilter>();
            var renderer = meshGO.AddComponent<MeshRenderer>();
            Mesh mesh = BuildPaperMesh(sheetWidth, sheetHeight);
            filter.sharedMesh = mesh;
            Material front = new Material(shader) { name = "Runtime_Blueprint_Front_" + i };
            SetMaterialColor(front, Color.white);
            if (sheets[i].image != null)
            {
                if (front.HasProperty("_BaseMap")) front.SetTexture("_BaseMap", sheets[i].image);
                if (front.HasProperty("_MainTex")) front.SetTexture("_MainTex", sheets[i].image);
            }
            else SetMaterialColor(front, new Color(0.77f, 0.82f, 0.85f, 1f));
            renderer.sharedMaterials = new[] { front, paperBackMaterial };
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            order.Add(new Page { pivot = pivotGO.transform, geometry = mesh, faceMaterial = front, data = sheets[i] });
        }
        RefreshDepth();
    }

    // Front faces camera at local -Z. Reversed triangles create a real physical backside while flipping.
    private static Mesh BuildPaperMesh(float width, float height)
    {
        float w = width * 0.5f, h = height * 0.5f;
        Vector3[] verts = {
            new Vector3(-w,-h,0), new Vector3(-w,h,0), new Vector3(w,h,0), new Vector3(w,-h,0),
            new Vector3(-w,-h,0), new Vector3(-w,h,0), new Vector3(w,h,0), new Vector3(w,-h,0)
        };
        Vector2[] uv = {
            new Vector2(0,0), new Vector2(0,1), new Vector2(1,1), new Vector2(1,0),
            new Vector2(0,0), new Vector2(0,1), new Vector2(1,1), new Vector2(1,0)
        };
        Mesh mesh = new Mesh { name = "Runtime_DoubleSidedBlueprint" };
        mesh.vertices = verts;
        mesh.uv = uv;
        mesh.subMeshCount = 2;
        mesh.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 0);  // -Z front
        mesh.SetTriangles(new[] { 4, 6, 5, 4, 7, 6 }, 1);  // +Z back
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static void SetMaterialColor(Material mat, Color color)
    {
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
    }

    private void RefreshDepth()
    {
        for (int i = 0; i < order.Count; i++)
        {
            if (order[i].pivot == null) continue;
            order[i].pivot.localPosition = new Vector3(-sheetWidth * 0.5f, 0f, i * sheetSpacing);
            order[i].pivot.SetSiblingIndex(order.Count - 1 - i);
        }
    }

    private void UpdateCaption()
    {
        if (counterText != null) counterText.text = order.Count == 0 ? "NO DOCUMENTS"
            : "ARCHIVE SHEET " + (shownIndex + 1).ToString("00") + " / " + order.Count.ToString("00");
        if (guidanceText != null) guidanceText.text = "CLICK ARROWS  /  LEFT  RIGHT  /  ESC TO PUT DOWN";
    }

    private void SetButtonsEnabled(bool state)
    {
        if (nextButton != null) nextButton.interactable = state;
        if (previousButton != null) previousButton.interactable = state;
    }

    private void ApplyAnchorInstant(Transform anchor)
    {
        if (stackRoot == null || anchor == null) return;
        stackRoot.position = anchor.position;
        stackRoot.rotation = anchor.rotation;
    }

    private void MoveTo(Transform anchor, float seconds)
    {
        if (moving != null) StopCoroutine(moving);
        if (anchor != null && stackRoot != null) moving = StartCoroutine(MoveStack(anchor, seconds));
    }

    private IEnumerator MoveStack(Transform anchor, float seconds)
    {
        Vector3 fromPosition = stackRoot.position;
        Quaternion fromRotation = stackRoot.rotation;
        Vector3 toPosition = anchor.position;
        Quaternion toRotation = anchor.rotation;
        float elapsed = 0f;
        while (elapsed < seconds)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / Mathf.Max(0.05f, seconds)));
            stackRoot.position = Vector3.LerpUnclamped(fromPosition, toPosition, t);
            stackRoot.rotation = Quaternion.SlerpUnclamped(fromRotation, toRotation, t);
            yield return null;
        }
        stackRoot.position = toPosition;
        stackRoot.rotation = toRotation;
        moving = null;
    }

    private void OnDestroy()
    {
        if (previousButton != null) previousButton.onClick.RemoveListener(PreviousPage);
        if (nextButton != null) nextButton.onClick.RemoveListener(NextPage);
        foreach (Page page in order)
        {
            if (page.faceMaterial != null) Destroy(page.faceMaterial);
            if (page.geometry != null) Destroy(page.geometry);
        }
        if (paperBackMaterial != null) Destroy(paperBackMaterial);
    }
}
