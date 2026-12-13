using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

// SEQ 01: physically picks up the EXACT prop already placed on the shelf.
// Does not instantiate, resize, or substitute any paper mesh.
// v4: supports differently-shaped real paper models, per-sheet inspect pose,
// and optional aspect-correct texture padding on the existing page surface.
// Uses the existing P2Interactable / P2InteractionExtension focus system.
[DisallowMultipleComponent]
[RequireComponent(typeof(P2Interactable))]
public sealed class P2Seq01BlueprintDesk : P2InteractionExtension
{
    public enum PaperImageFit
    {
        StretchLikeV3,
        ContainWithPaperMargins
    }

    public enum PaperFaceAspect
    {
        LandscapeA4,
        PortraitA4,
        Custom
    }

    [Serializable]
    public class BlueprintSheet
    {
        public string vesselName = "VESPER-09";
        public Texture2D image;
        public bool matchingVessel;

        [Tooltip("OPTIONAL: if each page is a real, separate scene object, drag it here. Leave ALL blank for one physical prop with switching textures.")]
        public Transform scenePageObject;

        [Tooltip("OPTIONAL: renderer showing the image for this scene page (must be on that page). If blank, the first child Renderer is used.")]
        public Renderer scenePageRenderer;

        [Header("PER-SHEET VIEW (optional)")]
        [Tooltip("Optional pose just for this clue. Duplicate InspectAnchor under BlueprintFocusViewPoint and assign it here. Leave blank to use the shared Inspect Anchor.")]
        public Transform inspectAnchorOverride;
        [Tooltip("Fine adjustment relative to the chosen view anchor. Units: meters.")]
        public Vector3 inspectOffsetLocal = Vector3.zero;
        [Tooltip("Fine rotation adjustment for this sheet in degrees. Leave zero to avoid extra turns between sheets.")]
        public Vector3 inspectEulerOffset = Vector3.zero;

        [Header("IMAGE ASPECT - never resizes the scene mesh")]
        [Tooltip("StretchLikeV3 keeps old behavior. ContainWithPaperMargins preserves the artwork aspect and adds blank margins, without changing the paper mesh shape.")]
        public PaperImageFit imageFit = PaperImageFit.StretchLikeV3;
        [Tooltip("Width / height ratio of this physical page face, NOT the source image. For mixed actual paper models set each page independently.")]
        public PaperFaceAspect paperFaceAspect = PaperFaceAspect.LandscapeA4;
        [Min(0.2f)] public float customPaperAspect = 1.41421356f;
    }

    [Header("REAL PAPER PROP - REQUIRED")]
    [Tooltip("Drag the ACTUAL paper/stack object that is already visible on this shelf. Do not drag the shelf, BlueprintStack, or a prefab asset.")]
    public Transform physicalPaperRoot;
    [Tooltip("Used when only one physical paper object is present: the Renderer whose paper material receives the current clue image.")]
    public Renderer pageSurfaceRenderer;
    [Tooltip("Material slot on pageSurfaceRenderer / each scenePageRenderer that contains the page image.")]
    [Min(0)] public int pageMaterialIndex = 0;
    [Tooltip("Rotate the grabbed real prop to match InspectAnchor. Scale is never modified.")]
    public bool rotateToInspectAnchor = true;

    [Header("FOCUS TARGET - MOVE THIS IN THE SCENE TO POSITION THE PAPER")]
    [Tooltip("Target pose for the existing paper prop. Normally a child of BlueprintFocusViewPoint.")]
    public Transform inspectAnchor;
    [Tooltip("Legacy anchor retained for existing Inspector data; physical props return to their ACTUAL start position instead.")]
    public Transform deskStackAnchor;
    [Tooltip("Legacy generated stack reference, unused in physical-prop mode; safe to leave assigned.")]
    public Transform stackRoot;

    [Header("MIXED PORTRAIT / LANDSCAPE VIEW - v4")]
    [Tooltip("If real individual page objects are assigned, move the stack so the CURRENT page (not merely the stack pivot) lands on its view anchor. Recommended ON for mixed sizes.")]
    public bool alignActiveScenePageToViewAnchor = true;
    [Tooltip("Optional. Rotate the entire physical stack so the active page itself matches its view-anchor orientation. Turn OFF to avoid rotating the stack when changing sheets.")]
    public bool alignActiveScenePageRotation = false;
    [Tooltip("Time taken to adjust the reading position when switching to a different page's anchor.")]
    [Min(0.05f)] public float pageReframeSeconds = 0.25f;
    [Tooltip("Background for ContainWithPaperMargins. The IMAGE scales inside a texture; the 3D paper mesh is untouched.")]
    public Color paperMarginColor = new Color(0.94f, 0.93f, 0.88f, 1f);

    // Serialized compatibility with the earlier versions. Never used to size/spawn paper in v3.
    [HideInInspector] public float sheetWidth = 1.12f;
    [HideInInspector] public float sheetHeight = 0.76f;
    [Tooltip("When separate physical page objects are assigned, distance between real pages along negative local Lift Axis.")]
    [Range(0.0005f, 0.02f)] public float sheetSpacing = 0.0025f;

    [Header("CLUE IMAGES AND PROGRESSION")]
    public BlueprintSheet[] sheets = new BlueprintSheet[0];
    public P2InteractionProgress progress;
    public string inspectedFlag = "p2_seq01_blueprint_inspected";
    [Min(0f)] public float matchingPageReadSeconds = 0.9f;

    [Header("PICK UP / PUT DOWN")]
    [Min(0.05f)] public float pickUpSeconds = 0.75f;
    [Min(0.05f)] public float putDownSeconds = 0.55f;

    [Header("PAGE SLIDE - ZERO ROTATION")]
    [Min(0.15f)] public float pageTurnSeconds = 0.65f;
    [Min(0f)] public float pageLiftDistance = 0.025f;
    [Min(0f)] public float pageSlideDistance = 0.11f;
    [Min(0f)] public float pageTuckClearance = 0.003f;
    [Tooltip("Axis on the original paper prop pointing OUT of the page (typically local +Y for a flat object lying on a shelf).")]
    public Vector3 pageLiftAxisLocal = Vector3.up;
    [Tooltip("Axis along the paper toward its back edge (often local +Z on a shelf). Set negative if the direction is reversed.")]
    public Vector3 pageSlideAxisLocal = Vector3.forward;

    [Header("EXISTING UI REFERENCES")]
    public Button previousButton;
    public Button nextButton;
    public TMP_Text counterText;
    public TMP_Text guidanceText;

    private sealed class Page
    {
        public Transform transform;
        public BlueprintSheet data;
    }

    private sealed class MaterialBackup
    {
        public Renderer renderer;
        public Material[] originals;
    }

    private readonly List<Page> pagesInOrder = new List<Page>();
    private readonly List<MaterialBackup> materialBackups = new List<MaterialBackup>();
    private readonly List<Material> ownedMaterials = new List<Material>();
    private readonly HashSet<Renderer> preparedRenderers = new HashSet<Renderer>();
    private readonly Dictionary<BlueprintSheet, RenderTexture> aspectFitCache = new Dictionary<BlueprintSheet, RenderTexture>();

    private Coroutine moving;
    private Coroutine turning;
    private bool focused;
    private bool ready;
    private bool separatePhysicalPages;
    private bool validPhysicalProp;
    private Vector3 restWorldPosition;
    private Quaternion restWorldRotation;
    private Vector3 restLocalScale;
    private Vector3 pageBaseLocalPosition;
    private int shownIndex;
    private float matchingReadTimer;

    private void Awake()
    {
        if (progress == null) progress = FindFirstObjectByType<P2InteractionProgress>();
        if (previousButton != null) previousButton.onClick.AddListener(PreviousPage);
        if (nextButton != null) nextButton.onClick.AddListener(NextPage);

        if (physicalPaperRoot == null)
        {
            Debug.LogError("[BlueprintDesk] Physical Paper Root is missing. Drag the ACTUAL placed paper prop from Hierarchy into this field. No paper meshes are generated.", this);
            UpdateCaption();
            return;
        }
        if (physicalPaperRoot == transform || transform.IsChildOf(physicalPaperRoot))
        {
            Debug.LogError("[BlueprintDesk] Physical Paper Root must be a separate paper model, NOT this interactable or one of its ancestors.", this);
            UpdateCaption();
            return;
        }
        if (inspectAnchor == null)
        {
            Debug.LogError("[BlueprintDesk] Inspect Anchor not assigned. Move the existing InspectAnchor to the desired reading position.", this);
            UpdateCaption();
            return;
        }

        restWorldPosition = physicalPaperRoot.position;
        restWorldRotation = physicalPaperRoot.rotation;
        restLocalScale = physicalPaperRoot.localScale;
        validPhysicalProp = true;

        DetectPhysicalPages();
        if (separatePhysicalPages)
        {
            ArrangePhysicalPages();
            foreach (Page page in pagesInOrder)
                ApplyClueTexture(GetPageRenderer(page), page.data);
        }
        else
        {
            if (pageSurfaceRenderer == null)
                pageSurfaceRenderer = physicalPaperRoot.GetComponentInChildren<Renderer>(true);
            if (pageSurfaceRenderer == null)
                Debug.LogWarning("[BlueprintDesk] No Page Surface Renderer. Physical pickup will work, but clue images cannot be switched until a renderer is assigned.", this);
            ApplyCurrentSinglePageTexture();
        }
        UpdateCaption();
    }

    private void DetectPhysicalPages()
    {
        separatePhysicalPages = false;
        pagesInOrder.Clear();
        if (sheets == null || sheets.Length == 0) return;

        int assigned = 0;
        HashSet<Transform> seen = new HashSet<Transform>();
        foreach (BlueprintSheet sheet in sheets)
        {
            if (sheet != null && sheet.scenePageObject != null)
            {
                assigned++;
                if (!sheet.scenePageObject.IsChildOf(physicalPaperRoot) || !seen.Add(sheet.scenePageObject))
                {
                    Debug.LogWarning("[BlueprintDesk] Each Scene Page Object must be a UNIQUE child of Physical Paper Root. Falling back to the single-prop image mode.", this);
                    return;
                }
            }
        }

        if (assigned == 0) return; // SINGLE PHYSICAL PROP: slide it, swap its page texture.
        if (assigned != sheets.Length || sheets.Length < 2)
        {
            Debug.LogWarning("[BlueprintDesk] For individual physical-page animation, assign Scene Page Object on EVERY sheet (2+). Otherwise leave them ALL blank for single-prop mode.", this);
            return;
        }
        foreach (BlueprintSheet sheet in sheets)
            pagesInOrder.Add(new Page { transform = sheet.scenePageObject, data = sheet });
        pageBaseLocalPosition = pagesInOrder[0].transform.localPosition;
        separatePhysicalPages = true;
    }

    private Renderer GetPageRenderer(Page page)
    {
        if (page == null || page.data == null) return null;
        return page.data.scenePageRenderer != null
            ? page.data.scenePageRenderer
            : page.transform.GetComponentInChildren<Renderer>(true);
    }

    private void ApplyCurrentSinglePageTexture()
    {
        if (sheets == null || sheets.Length == 0 || pageSurfaceRenderer == null) return;
        BlueprintSheet sheet = sheets[Mathf.Clamp(shownIndex, 0, sheets.Length - 1)];
        ApplyClueTexture(pageSurfaceRenderer, sheet);
    }

    // Preserve the original renderer and its material assets. Only runtime clones receive textures.
    private void ApplyClueTexture(Renderer renderer, BlueprintSheet sheet)
    {
        if (renderer == null || sheet == null || sheet.image == null) return;
        Material[] materials = renderer.sharedMaterials;
        if (materials == null || materials.Length == 0) return;
        int index = Mathf.Clamp(pageMaterialIndex, 0, materials.Length - 1);
        if (materials[index] == null) return;

        if (!preparedRenderers.Contains(renderer))
        {
            materialBackups.Add(new MaterialBackup { renderer = renderer, originals = (Material[])materials.Clone() });
            Material[] copies = (Material[])materials.Clone();
            Material runtimeCopy = new Material(materials[index]);
            runtimeCopy.name = materials[index].name + "_BlueprintRuntime";
            copies[index] = runtimeCopy;
            ownedMaterials.Add(runtimeCopy);
            renderer.sharedMaterials = copies;
            preparedRenderers.Add(renderer);
            materials = copies;
        }
        else materials = renderer.sharedMaterials;

        Material mat = materials[index];
        Texture imageToShow = sheet.imageFit == PaperImageFit.ContainWithPaperMargins
            ? GetOrCreateAspectFit(sheet) : (Texture)sheet.image;
        if (imageToShow == null) return;
        bool applied = false;
        if (mat.HasProperty("_BaseMap")) { mat.SetTexture("_BaseMap", imageToShow); applied = true; }
        if (mat.HasProperty("_MainTex")) { mat.SetTexture("_MainTex", imageToShow); applied = true; }
        if (mat.HasProperty("_BaseColorMap")) { mat.SetTexture("_BaseColorMap", imageToShow); applied = true; }
        if (!applied)
            Debug.LogWarning("[BlueprintDesk] Paper material has no main texture property. Use URP Lit/Unlit with normal full-sheet UVs.", renderer);
    }

    private RenderTexture GetOrCreateAspectFit(BlueprintSheet sheet)
    {
        if (sheet == null || sheet.image == null) return null;
        if (aspectFitCache.TryGetValue(sheet, out RenderTexture existing) && existing != null)
            return existing;

        float paperAspect = 1.41421356f;
        if (sheet.paperFaceAspect == PaperFaceAspect.PortraitA4) paperAspect = 1f / 1.41421356f;
        else if (sheet.paperFaceAspect == PaperFaceAspect.Custom)
            paperAspect = Mathf.Clamp(sheet.customPaperAspect, 0.2f, 5f);

        int height = 1024;
        int width = Mathf.Max(64, Mathf.RoundToInt(height * paperAspect));
        if (width > 2048) { width = 2048; height = Mathf.RoundToInt(width / paperAspect); }
        if (width < 256) { width = 256; height = Mathf.RoundToInt(width / paperAspect); }
        height = Mathf.Clamp(height, 256, 2048);

        RenderTexture rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
        rt.name = "Blueprint_AspectFit_" + sheet.vesselName;
        rt.wrapMode = TextureWrapMode.Clamp;
        rt.filterMode = FilterMode.Bilinear;
        rt.Create();

        float imageAspect = (float)sheet.image.width / Mathf.Max(1, sheet.image.height);
        float outputAspect = (float)width / height;
        float drawWidth, drawHeight;
        if (imageAspect > outputAspect)
        {
            drawWidth = width;
            drawHeight = width / imageAspect;
        }
        else
        {
            drawHeight = height;
            drawWidth = height * imageAspect;
        }

        RenderTexture old = RenderTexture.active;
        RenderTexture.active = rt;
        GL.Clear(true, true, paperMarginColor);
        GL.PushMatrix();
        try
        {
            GL.LoadPixelMatrix(0f, width, height, 0f);
            Graphics.DrawTexture(new Rect((width - drawWidth) * 0.5f,
                                          (height - drawHeight) * 0.5f,
                                          drawWidth, drawHeight), sheet.image);
        }
        finally
        {
            GL.PopMatrix();
            RenderTexture.active = old;
        }
        aspectFitCache.Add(sheet, rt);
        return rt;
    }

    private int PageCount => sheets == null ? 0 : sheets.Length;

    private BlueprintSheet ActiveSheet
    {
        get
        {
            if (separatePhysicalPages)
                return pagesInOrder.Count > 0 ? pagesInOrder[0].data : null;
            return PageCount > 0 ? sheets[Mathf.Clamp(shownIndex, 0, PageCount - 1)] : null;
        }
    }

    private void Update()
    {
        if (!focused || !ready || turning != null || moving != null || !validPhysicalProp || PageCount == 0) return;

        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.rightArrowKey.wasPressedThisFrame) NextPage();
            else if (keyboard.leftArrowKey.wasPressedThisFrame) PreviousPage();
        }

        BlueprintSheet sheet = ActiveSheet;
        if (sheet != null && sheet.matchingVessel)
        {
            matchingReadTimer += Time.deltaTime;
            if (matchingReadTimer >= matchingPageReadSeconds && progress != null && !string.IsNullOrWhiteSpace(inspectedFlag))
                progress.UnlockFlag(inspectedFlag);
        }
        else matchingReadTimer = 0f;
    }

    public override void OnFocusBegin(P2Interactable owner)
    {
        focused = true;
        ready = false;
        matchingReadTimer = 0f;
        SetButtonsEnabled(false);
        if (validPhysicalProp)
        {
            Vector3 targetPosition;
            Quaternion targetRotation;
            GetActiveSheetFocusPose(out targetPosition, out targetRotation);
            StartMoving(targetPosition, targetRotation, pickUpSeconds);
        }
    }

    public override void OnFocusReady(P2Interactable owner)
    {
        ready = true;
        SetButtonsEnabled(validPhysicalProp && PageCount > 1 && moving == null);
        UpdateCaption();
    }

    public override void OnFocusEnd(P2Interactable owner)
    {
        focused = false;
        ready = false;
        matchingReadTimer = 0f;
        if (turning != null)
        {
            StopCoroutine(turning);
            turning = null;
            if (separatePhysicalPages) ArrangePhysicalPages();
            else ApplyCurrentSinglePageTexture(); // interrupted turn: restore the shown page image
        }
        SetButtonsEnabled(false);
        if (validPhysicalProp) StartMoving(restWorldPosition, restWorldRotation, putDownSeconds);
    }

    public void NextPage()
    {
        if (!focused || !ready || turning != null || moving != null || !validPhysicalProp || PageCount < 2) return;
        turning = StartCoroutine(SlidePage(true));
    }

    public void PreviousPage()
    {
        if (!focused || !ready || turning != null || moving != null || !validPhysicalProp || PageCount < 2) return;
        turning = StartCoroutine(SlidePage(false));
    }

    private IEnumerator SlidePage(bool forward)
    {
        SetButtonsEnabled(false);
        if (separatePhysicalPages) yield return SlideRealPage(forward);
        else yield return SlideSingleRealPropAndSwapImage(forward);

        shownIndex = (shownIndex + (forward ? 1 : -1) + PageCount) % PageCount;

        // The next paper can be portrait/landscape and have a different custom reading pose.
        // Reframe the REAL paper root, never its scale. The page-slide itself stays rotation-free.
        if (focused && validPhysicalProp)
        {
            Vector3 targetPosition;
            Quaternion targetRotation;
            GetActiveSheetFocusPose(out targetPosition, out targetRotation);
            // Do not add a dead pause when consecutive pages share the same pose.
            if (Vector3.Distance(physicalPaperRoot.position, targetPosition) > 0.0001f ||
                Quaternion.Angle(physicalPaperRoot.rotation, targetRotation) > 0.05f)
                yield return AnimatePhysicalProp(targetPosition, targetRotation, pageReframeSeconds);
        }
        matchingReadTimer = 0f;
        UpdateCaption();
        turning = null;
        SetButtonsEnabled(focused && ready);
    }

    private Vector3 LiftAxis => pageLiftAxisLocal.sqrMagnitude < 0.0001f ? Vector3.up : pageLiftAxisLocal.normalized;
    private Vector3 SlideAxis => pageSlideAxisLocal.sqrMagnitude < 0.0001f ? Vector3.forward : pageSlideAxisLocal.normalized;

    // One actual shelf prop: animate THAT prop, then change the image on THAT prop's renderer.
    // No additional paper mesh or overlay is created.
    private IEnumerator SlideSingleRealPropAndSwapImage(bool forward)
    {
        Vector3 start = physicalPaperRoot.position;
        Vector3 lift = physicalPaperRoot.TransformDirection(LiftAxis) * pageLiftDistance;
        Vector3 slide = physicalPaperRoot.TransformDirection(SlideAxis) * pageSlideDistance;
        float duration = Mathf.Max(0.15f, pageTurnSeconds);

        yield return MoveWorld(physicalPaperRoot, start, start + lift, duration * 0.24f);
        yield return MoveWorld(physicalPaperRoot, start + lift, start + lift + slide, duration * 0.27f);

        int next = (shownIndex + (forward ? 1 : -1) + PageCount) % PageCount;
        BlueprintSheet nextSheet = sheets[next];
        ApplyClueTexture(pageSurfaceRenderer, nextSheet);

        yield return MoveWorld(physicalPaperRoot, start + lift + slide, start + slide, duration * 0.24f);
        yield return MoveWorld(physicalPaperRoot, start + slide, start, duration * 0.25f);
    }

    // Multiple physically existing scene pages: actually slide the scene page Transforms.
    // Their localScale is never changed, and all rotations are preserved during page flips.
    private IEnumerator SlideRealPage(bool forward)
    {
        int last = pagesInOrder.Count - 1;
        Page target = forward ? pagesInOrder[0] : pagesInOrder[last];
        Transform tr = target.transform;
        Vector3 start = tr.localPosition;
        Vector3 lift = LiftAxis * pageLiftDistance;
        Vector3 slide = SlideAxis * pageSlideDistance;
        float duration = Mathf.Max(0.15f, pageTurnSeconds);

        if (forward)
        {
            Vector3 atop = start + lift;
            Vector3 aside = atop + slide;
            Vector3 below = pageBaseLocalPosition + slide - LiftAxis * (last * sheetSpacing + pageTuckClearance);
            Vector3 dest = pageBaseLocalPosition - LiftAxis * (last * sheetSpacing);
            yield return MoveLocal(tr, start, atop, duration * 0.22f);
            yield return MoveLocal(tr, atop, aside, duration * 0.30f);
            yield return MoveLocal(tr, aside, below, duration * 0.22f);
            yield return MoveLocal(tr, below, dest, duration * 0.26f);
            pagesInOrder.RemoveAt(0);
            pagesInOrder.Add(target);
        }
        else
        {
            Vector3 aside = start + slide;
            Vector3 raised = pageBaseLocalPosition + slide + lift;
            Vector3 over = pageBaseLocalPosition + lift;
            yield return MoveLocal(tr, start, aside, duration * 0.26f);
            yield return MoveLocal(tr, aside, raised, duration * 0.22f);
            yield return MoveLocal(tr, raised, over, duration * 0.30f);
            yield return MoveLocal(tr, over, pageBaseLocalPosition, duration * 0.22f);
            pagesInOrder.RemoveAt(last);
            pagesInOrder.Insert(0, target);
        }
        ArrangePhysicalPages();
    }

    private void ArrangePhysicalPages()
    {
        if (!separatePhysicalPages) return;
        for (int i = 0; i < pagesInOrder.Count; i++)
        {
            if (pagesInOrder[i].transform != null)
                pagesInOrder[i].transform.localPosition = pageBaseLocalPosition - LiftAxis * (i * sheetSpacing);
        }
    }

    private void GetActiveSheetFocusPose(out Vector3 to, out Quaternion rotation)
    {
        BlueprintSheet sheet = ActiveSheet;
        Transform anchor = sheet != null && sheet.inspectAnchorOverride != null
            ? sheet.inspectAnchorOverride : inspectAnchor;
        if (anchor == null || anchor.IsChildOf(physicalPaperRoot))
        {
            // Avoid feedback if somebody mistakenly parents a view anchor to moving paper.
            anchor = inspectAnchor;
        }
        if (anchor == null)
        {
            to = restWorldPosition;
            rotation = restWorldRotation;
            return;
        }

        Vector3 localOffset = sheet != null ? sheet.inspectOffsetLocal : Vector3.zero;
        Vector3 localEuler = sheet != null ? sheet.inspectEulerOffset : Vector3.zero;
        Vector3 desiredPageCenter = anchor.TransformPoint(localOffset);
        Quaternion desiredReadingRotation = anchor.rotation * Quaternion.Euler(localEuler);
        rotation = rotateToInspectAnchor ? desiredReadingRotation : restWorldRotation;
        to = desiredPageCenter;

        if (separatePhysicalPages && alignActiveScenePageToViewAnchor && pagesInOrder.Count > 0)
        {
            Transform visiblePage = pagesInOrder[0].transform;
            if (visiblePage != null)
            {
                // Relative displacement includes scene-model scale, so the model itself
                // never needs resizing even when different pages have different dimensions.
                Quaternion inverseRoot = Quaternion.Inverse(physicalPaperRoot.rotation);
                Vector3 pageOffsetFromRoot = inverseRoot *
                    (visiblePage.position - physicalPaperRoot.position);
                if (rotateToInspectAnchor && alignActiveScenePageRotation)
                {
                    Quaternion pageRotationFromRoot = inverseRoot * visiblePage.rotation;
                    rotation = desiredReadingRotation * Quaternion.Inverse(pageRotationFromRoot);
                }
                to = desiredPageCenter - rotation * pageOffsetFromRoot;
            }
        }
    }

    private void StartMoving(Vector3 to, Quaternion rotation, float seconds)
    {
        if (moving != null) StopCoroutine(moving);
        moving = StartCoroutine(MovePhysicalProp(to, rotation, seconds));
    }

    private IEnumerator MovePhysicalProp(Vector3 to, Quaternion rotation, float seconds)
    {
        yield return AnimatePhysicalProp(to, rotation, seconds);
        moving = null;
        if (focused && ready && turning == null) SetButtonsEnabled(validPhysicalProp && PageCount > 1);
    }

    private IEnumerator AnimatePhysicalProp(Vector3 to, Quaternion rotation, float seconds)
    {
        Vector3 from = physicalPaperRoot.position;
        Quaternion fromRotation = physicalPaperRoot.rotation;
        Quaternion targetRotation = rotateToInspectAnchor ? rotation : restWorldRotation;
        float t = 0f;
        seconds = Mathf.Max(0.05f, seconds);
        while (t < seconds)
        {
            t += Time.deltaTime;
            float eased = Ease(Mathf.Clamp01(t / seconds));
            physicalPaperRoot.position = Vector3.LerpUnclamped(from, to, eased);
            physicalPaperRoot.rotation = Quaternion.SlerpUnclamped(fromRotation, targetRotation, eased);
            physicalPaperRoot.localScale = restLocalScale;
            yield return null;
        }
        physicalPaperRoot.position = to;
        physicalPaperRoot.rotation = targetRotation;
        physicalPaperRoot.localScale = restLocalScale;
    }

    private static IEnumerator MoveWorld(Transform tr, Vector3 from, Vector3 to, float seconds)
    {
        float t = 0f;
        seconds = Mathf.Max(0.01f, seconds);
        while (t < seconds)
        {
            t += Time.deltaTime;
            if (tr != null) tr.position = Vector3.LerpUnclamped(from, to, Ease(Mathf.Clamp01(t / seconds)));
            yield return null;
        }
        if (tr != null) tr.position = to;
    }

    private static IEnumerator MoveLocal(Transform tr, Vector3 from, Vector3 to, float seconds)
    {
        float t = 0f;
        seconds = Mathf.Max(0.01f, seconds);
        while (t < seconds)
        {
            t += Time.deltaTime;
            if (tr != null) tr.localPosition = Vector3.LerpUnclamped(from, to, Ease(Mathf.Clamp01(t / seconds)));
            yield return null;
        }
        if (tr != null) tr.localPosition = to;
    }

    private static float Ease(float x) => x * x * (3f - 2f * x);

    private void UpdateCaption()
    {
        if (counterText != null)
            counterText.text = PageCount == 0 ? "NO DOCUMENTS"
                : "ARCHIVE SHEET " + (shownIndex + 1).ToString("00") + " / " + PageCount.ToString("00");
        if (guidanceText != null)
            guidanceText.text = "CLICK ARROWS / LEFT RIGHT / ESC TO PUT DOWN";
    }

    private void SetButtonsEnabled(bool on)
    {
        if (previousButton != null) previousButton.interactable = on;
        if (nextButton != null) nextButton.interactable = on;
    }

    private void OnDestroy()
    {
        if (previousButton != null) previousButton.onClick.RemoveListener(PreviousPage);
        if (nextButton != null) nextButton.onClick.RemoveListener(NextPage);
        foreach (MaterialBackup backup in materialBackups)
            if (backup.renderer != null) backup.renderer.sharedMaterials = backup.originals;
        foreach (Material m in ownedMaterials)
            if (m != null) Destroy(m);
        foreach (RenderTexture rt in aspectFitCache.Values)
        {
            if (rt != null) { rt.Release(); Destroy(rt); }
        }
        aspectFitCache.Clear();
    }
}
