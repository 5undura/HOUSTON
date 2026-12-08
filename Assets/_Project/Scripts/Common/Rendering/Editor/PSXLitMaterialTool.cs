using System.Linq;
using UnityEditor;
using UnityEngine;

// HOUSTON: 소품 재질을 "HOUSTON/PSX Lit"(정점 떨림 + 텍스처 일그러짐)으로 바꾸거나 되돌린다.
// 속성 이름이 URP Lit과 같아서 셰이더만 바꿔도 텍스처·색·값은 그대로.
// 정점 떨림은 전부(한쪽만 떨리면 겹친 면이 서로 파고듦), 텍스처 일그러짐(어파인)은
// 작은 소품만. 글자(단서·화면·종이)와 큰 면(바닥·벽·천장)은 끈다 — PS1도 큰 면은 잘게 나눴음.
public static class PSXLitMaterialTool
{
    const string Lit = "Universal Render Pipeline/Lit";
    const string PsxLit = "HOUSTON/PSX Lit";

    static readonly string[] Folders = { "Assets/_Project" };

    // 이름에 이게 들어가면 아예 제외 (블록아웃 회색 재질)
    static readonly string[] Skip = { "Blockout" };

    // 이름에 이게 들어가면 어파인 끔
    static readonly string[] NoAffine =
    {
        "Clue", "Screen", "Paper", "Manual", "MedicalRecord", "CrewManifest", "Blueprint",
        "Whiteboard", "RecordFolder", "KnobDial", "Decal", "Poster", "VesselBoard", "Books", "Binder",
        "Floor", "Wall_", "Ceiling", "Cabin", "Glass", "Curtain",
    };

    public static bool ShouldUse(string name) => !Skip.Any(name.Contains);
    public static bool UseAffine(string name) => !NoAffine.Any(name.Contains);

    [MenuItem("HOUSTON/Rendering/소품 재질 PSX Lit 적용 (정점 떨림)")]
    public static void Apply() => Swap(Lit, PsxLit, true);

    [MenuItem("HOUSTON/Rendering/소품 재질 URP Lit으로 되돌리기")]
    public static void Revert() => Swap(PsxLit, Lit, false);

    static void Swap(string from, string to, bool filter)
    {
        var target = Shader.Find(to);
        if (target == null) { Debug.LogError("셰이더 없음: " + to); return; }
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", Folders))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null || m.shader == null) continue;
            bool already = filter && m.shader.name == to;
            if (m.shader.name != from && !already) continue;
            if (filter && !ShouldUse(m.name)) continue;
            int queue = m.renderQueue;
            m.shader = target;
            m.renderQueue = queue;
            if (filter)
            {
                bool off = !UseAffine(m.name);
                m.SetFloat("_PSXNoAffine", off ? 1f : 0f);
                if (off) m.EnableKeyword("HOUSTON_NO_AFFINE"); else m.DisableKeyword("HOUSTON_NO_AFFINE");
            }
            else
            {
                m.DisableKeyword("HOUSTON_NO_AFFINE");
            }
            EditorUtility.SetDirty(m);
            n++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[PSX Lit] {from} → {to}: 재질 {n}개");
    }
}
