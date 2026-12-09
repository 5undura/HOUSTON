using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Optional soft outline for a screen or any interactable model. Does not modify
// source materials. Suitable for normal MeshFilter + MeshRenderer meshes.
[DisallowMultipleComponent]
public sealed class P2OutlineTarget : MonoBehaviour
{
    [Header("Outline shell material uses Hidden/P2/OutlineShellURP")]
    public Material outlineMaterial;
    public Renderer[] sourceRenderers = new Renderer[0];
    public Color outlineColor = new Color(0.60f, 0.82f, 0.91f, 1f);
    [Range(0.001f, 0.05f)] public float outlineWorldWidth = 0.008f;
    [Range(0f, 1f)] public float maxOpacity = 0.36f;
    [Range(0.01f, 2f)] public float fadeInSeconds = 0.20f;
    [Range(0.01f, 2f)] public float fadeOutSeconds = 0.25f;
    [Range(0f, 0.5f)] public float pulseAmount = 0.10f;
    [Min(0.2f)] public float pulsePeriodSeconds = 1.2f;

    private readonly List<MeshRenderer> shells = new List<MeshRenderer>();
    private MaterialPropertyBlock props;
    private bool highlighted;
    private float strength;

    private void Awake()
    {
        props = new MaterialPropertyBlock();
        if (outlineMaterial == null)
        {
            Debug.LogWarning("P2OutlineTarget: Assign an URP Outline material. Run the MedPod setup wizard again.", this);
            enabled = false;
            return;
        }
        if (sourceRenderers == null || sourceRenderers.Length == 0)
            sourceRenderers = GetComponentsInChildren<Renderer>(true);
        foreach (Renderer r in sourceRenderers)
        {
            if (r == null || !(r is MeshRenderer)) continue;
            MeshFilter filter = r.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null) continue;
            GameObject go = new GameObject("P2_OutlineShell_RUNTIME");
            go.transform.SetParent(r.transform, false);
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            go.layer = r.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            int count = Mathf.Max(1, filter.sharedMesh.subMeshCount);
            Material[] materials = new Material[count];
            for (int i = 0; i < materials.Length; i++) materials[i] = outlineMaterial;
            mr.sharedMaterials = materials;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.enabled = false;
            shells.Add(mr);
        }
        if (shells.Count == 0)
            Debug.LogWarning("P2OutlineTarget: No MeshRenderer + MeshFilter found. Choose a visible Mesh Renderer in Source Renderers.", this);
    }

    public void SetHighlighted(bool value) => highlighted = value;

    private void Update()
    {
        float duration = highlighted ? fadeInSeconds : fadeOutSeconds;
        strength = Mathf.MoveTowards(strength, highlighted ? 1f : 0f,
            Time.deltaTime / Mathf.Max(0.01f, duration));
        bool visible = strength > 0.002f;
        if (!visible && shells.Count == 0) return;
        float pulse = 1f + pulseAmount * Mathf.Sin(Time.time * Mathf.PI * 2f /
            Mathf.Max(0.2f, pulsePeriodSeconds));
        Color c = outlineColor;
        c.a = Mathf.Clamp01(maxOpacity * strength * pulse);
        props.SetColor("_OutlineColor", c);
        props.SetFloat("_OutlineWidth", outlineWorldWidth);
        foreach (MeshRenderer shell in shells)
        {
            if (shell == null) continue;
            shell.enabled = visible;
            if (visible) shell.SetPropertyBlock(props);
        }
    }

    private void OnDisable()
    {
        highlighted = false;
        strength = 0f;
        foreach (MeshRenderer mr in shells) if (mr != null) mr.enabled = false;
    }
}
