using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// HOUSTON: P2 퍼즐 장치 소품 (2026-11-29)
//  - P2_VesselBoard_01 : 미귀환 탐사선 현황판 (Lamp_1..7 자식 = 상태등, 코드에서 색 변경)
//  - P2_CoordKeypad_01 : 좌표 입력 키패드 (Key_* 자식마다 BoxCollider → 레이캐스트로 누름)
//  - P2_Whiteboard_01  : 기존 프리팹을 관제실 빈 바닥에 배치
// 메뉴 한 번으로 텍스처·머티리얼·프리팹을 만들고, 열린 씬의 P2_Bunker 아래 "Puzzle" 그룹에 배치한다.
// 배치 위치는 벽·가구에 임시 MeshCollider를 달고 레이캐스트/겹침 검사로 찾는다 (끝나면 지움).
// 결과 요약은 Console 과 Logs/houston_p2_puzzle.txt 에 남긴다.
public static class HoustonP2PuzzleProps
{
    const string Models = "Assets/_Project/Models/P2/";
    const string Textures = "Assets/_Project/Textures/P2/";
    const string Materials = "Assets/_Project/Materials/P2/";
    const string Prefabs = "Assets/_Project/Prefabs/P2/";
    const string BaseMat = Materials + "M_P2_MedPod_01.mat";
    static readonly string[] Names = { "P2_VesselBoard_01", "P2_CoordKeypad_01", "P2_Clue_Manual_R1_01", "P2_Clue_Manual_R3_01", "P2_Clue_Manual_R5_01" };

    static readonly Vector3 Chair = new Vector3(-0.52f, 0.1f, -0.57f);
    static readonly Vector3 ChairLook = new Vector3(-2.39f, 0f, -2.44f);   // 가운데 CRT(SW) 방향

    static StringBuilder log;
    static HashSet<Collider> tempSet;

    // 임시 MeshCollider(실제 메시 모양)만 대상으로 — 프리팹의 큰 BoxCollider는 무시
    static bool Ray(Vector3 o, Vector3 d, float dist, out RaycastHit hit)
    {
        foreach (var h in Physics.RaycastAll(o, d, dist).OrderBy(x => x.distance))
            if (tempSet.Contains(h.collider)) { hit = h; return true; }
        hit = default; return false;
    }

    static Collider[] Overlap(Vector3 c, Vector3 half, Quaternion r) =>
        Physics.OverlapBox(c, half, r).Where(x => tempSet.Contains(x)).ToArray();

    [MenuItem("HOUSTON/배치/P2 퍼즐 장치 (현황판·키패드·화이트보드)")]
    public static void Run()
    {
        log = new StringBuilder();
        foreach (var n in Names) Import(n);
        AssetDatabase.SaveAssets();
        var board = MakePrefab("P2_VesselBoard_01", false);
        var pad = MakePrefab("P2_CoordKeypad_01", true);
        var wb = AssetDatabase.LoadAssetAtPath<GameObject>(Prefabs + "P2_Whiteboard_01.prefab");
        var manuals = new[] { "R1", "R3", "R5" }.Select(c => MakePrefab("P2_Clue_Manual_" + c + "_01", false)).ToArray();
        Place(board, pad, wb, manuals);
        File.WriteAllText(Path.Combine(Application.dataPath, "../Logs/houston_p2_puzzle.txt"), log.ToString());
        Debug.Log("[HOUSTON] P2 퍼즐 장치\n" + log);
    }

    // ── 1) 텍스처·머티리얼·FBX 설정 ──
    static void Import(string n)
    {
        string tp = Textures + "T_" + n + ".png";
        AssetDatabase.ImportAsset(tp);
        var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
        ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport();
        string mp = Materials + "M_" + n + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(mp) == null) AssetDatabase.CopyAsset(BaseMat, mp);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        mat.SetTexture("_BaseMap", tex); if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        EditorUtility.SetDirty(mat);
        string fp = Models + n + ".fbx";
        AssetDatabase.ImportAsset(fp);
        var mi = (ModelImporter)AssetImporter.GetAtPath(fp);
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.SearchAndRemapMaterials(ModelImporterMaterialName.BasedOnMaterialName, ModelImporterMaterialSearch.Local);
        foreach (var id in mi.GetExternalObjectMap().Keys.ToList()) mi.RemoveRemap(id);
        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "M_" + n), mat);
        mi.SaveAndReimport();
        log.AppendLine($"import {n}");
    }

    // 화이트보드 판서: 원본(M_P2_Whiteboard_01_b)은 그대로 두고, 씬 인스턴스의 판 면만 새 재질로 바꾼다
    static void ApplyMemo(GameObject g)
    {
        const string tp = Textures + "T_P2_WhiteboardMemo_01.png", mp = Materials + "M_P2_WhiteboardMemo_01.mat";
        AssetDatabase.ImportAsset(tp);
        var ti = (TextureImporter)AssetImporter.GetAtPath(tp);
        if (ti == null) { log.AppendLine("WhiteboardMemo 텍스처 없음"); return; }
        ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false;
        ti.textureCompression = TextureImporterCompression.Uncompressed; ti.npotScale = TextureImporterNPOTScale.None; ti.SaveAndReimport();
        if (AssetDatabase.LoadAssetAtPath<Material>(mp) == null) AssetDatabase.CopyAsset(Materials + "M_P2_Whiteboard_01_b.mat", mp);
        var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
        mat.SetTexture("_BaseMap", tex); if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        EditorUtility.SetDirty(mat);
        int n = 0;
        foreach (var r in g.GetComponentsInChildren<MeshRenderer>())
        {
            var ms = r.sharedMaterials;
            for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == "M_P2_Whiteboard_01_b") { ms[i] = mat; n++; }
            r.sharedMaterials = ms;
        }
        log.AppendLine($"WhiteboardMemo 재질 {n}칸 교체");
    }

    // ── 2) 프리팹 ──
    static GameObject MakePrefab(string n, bool keyColliders)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Models + n + ".fbx");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(model);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = n;
        // 몸통: 루트 메시 크기의 BoxCollider
        var rootMf = go.GetComponent<MeshFilter>();
        if (rootMf != null) { var bc = go.AddComponent<BoxCollider>(); bc.center = rootMf.sharedMesh.bounds.center; bc.size = rootMf.sharedMesh.bounds.size; }
        if (keyColliders)
            foreach (Transform c in go.transform)
                if (c.name.StartsWith("Key_")) c.gameObject.AddComponent<BoxCollider>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, Prefabs + n + ".prefab");
        Object.DestroyImmediate(go);
        log.AppendLine($"prefab {n}");
        return prefab;
    }

    // ── 3) 배치 ──
    static void Place(GameObject board, GameObject pad, GameObject wb, GameObject[] manuals)
    {
        var bunker = GameObject.Find("P2_Bunker");
        if (bunker == null) { log.AppendLine("P2_Bunker 없음 — Test_Jiun_Combined 씬을 열고 다시 실행"); return; }
        var old = bunker.transform.Find("Puzzle");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var group = new GameObject("Puzzle").transform; group.SetParent(bunker.transform, false);

        var temps = new List<Collider>();
        foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
        {
            if (mf.sharedMesh == null || !mf.gameObject.activeInHierarchy) continue;
            var r = mf.GetComponent<MeshRenderer>(); if (r == null || !r.enabled) continue;
            var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; temps.Add(mc);
        }
        Physics.SyncTransforms();
        tempSet = new HashSet<Collider>(temps);
        try
        {
            // 현황판: 복도 북쪽 벽 (볼트 문 맞은편)
            if (Ray(new Vector3(4.64f, 1.6f, -0.5f), Vector3.forward, 4f, out var h))
            {
                var g = (GameObject)PrefabUtility.InstantiatePrefab(board, group);
                g.transform.position = new Vector3(h.point.x, 1.25f, h.point.z) + h.normal * 0.005f;
                g.transform.rotation = Quaternion.LookRotation(new Vector3(h.normal.x, 0, h.normal.z));
                log.AppendLine($"VesselBoard → {g.transform.position} (벽 {h.collider.name})");
            }
            else log.AppendLine("VesselBoard: 복도 북쪽 벽을 못 찾음");

            // 키패드(P2_CoordKeypad_01): 구현설계상 좌표는 터미널 `nav`로 입력하므로 배치하지 않음. 프리팹만 남겨 둠 (스트레치용)

            var look = (ChairLook - new Vector3(Chair.x, 0, Chair.z)).normalized;
            // 화이트보드 (이동식, 2.1×2.6m): 관제실 의자 뒤쪽 빈 바닥, 의자를 바라보게
            if (wb != null)
            {
                var back = -look; Vector3 best = Vector3.zero; float bestScore = -9; Quaternion bestRot = Quaternion.identity;
                for (float x = -2.6f; x <= 2.6f; x += 0.1f)
                    for (float z = -2.6f; z <= 2.6f; z += 0.1f)
                    {
                        var p = new Vector3(x, 0.1f, z);
                        var d = p - Chair; d.y = 0;
                        if (d.magnitude < 2.0f) continue;
                        if (x > 1.4f && Mathf.Abs(z) < 1.1f) continue;          // 복도 해치로 가는 길
                        var rot = Quaternion.LookRotation(-d.normalized);
                        var c = p + Vector3.up * 1.34f;
                        if (Overlap(c, new Vector3(1.12f, 1.22f, 0.48f), rot).Length > 0) continue;
                        float s = Vector3.Dot(d.normalized, back) - 0.15f * Mathf.Abs(d.magnitude - 2.4f);
                        if (s > bestScore) { bestScore = s; best = p; bestRot = rot; }
                    }
                if (bestScore > -9)
                {
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(wb, group);
                    g.transform.position = best; g.transform.rotation = bestRot;
                    ApplyMemo(g);
                    log.AppendLine($"Whiteboard → {best} yaw {bestRot.eulerAngles.y:0}");
                }
                else log.AppendLine("Whiteboard: 빈 바닥을 못 찾음");
            }
        }
        finally
        {
            // 수리 매뉴얼 3장: 기록 선반 2(매뉴얼·종이 더미·ID 배지 선반)의 기존 매뉴얼 옆에 부채꼴로
            var manual = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "P2_Manual_01");
            var shelf = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == "P2_ArchiveShelf_02");
            if (manual != null && shelf != null)
            {
                var lp = shelf.InverseTransformPoint(manual.position);
                // 계단식으로 겹쳐 놓아 아래 장들의 오른쪽 위 패널 번호(R-1, R-5)가 보이게. 맨 위가 정답 R-3
                float[] xs = { -0.03f, 0.08f, 0.025f }; float[] zs = { -0.07f, 0f, -0.035f }; float[] yaw = { -4f, 7f, 2f };   // R1, R3, R5
                int[] order = { 0, 2, 1 };                                                   // 아래부터: R1, R5, R3
                for (int k = 0; k < 3; k++)
                {
                    int i = order[k];
                    var g = (GameObject)PrefabUtility.InstantiatePrefab(manuals[i], group);
                    g.transform.position = shelf.TransformPoint(new Vector3(xs[i], lp.y + 0.0012f * k, lp.z + zs[i]));
                    g.transform.rotation = shelf.rotation * Quaternion.Euler(0, yaw[i], 0);
                    log.AppendLine($"{manuals[i].name} → {g.transform.position}");
                }
            }
            else log.AppendLine("매뉴얼: P2_Manual_01 / P2_ArchiveShelf_02 을 못 찾음");
            foreach (var c in temps) if (c != null) Object.DestroyImmediate(c);
        }
        EditorSceneManager.MarkSceneDirty(bunker.scene);
        EditorSceneManager.SaveScene(bunker.scene);
        log.AppendLine("scene saved");
    }
    // ── 4) 확인용 스냅샷: Main Camera 복사본으로 몇 군데를 찍어 Logs/p2_puzzle_*.png 로 저장 ──
    [MenuItem("HOUSTON/배치/P2 퍼즐 장치 스냅샷 (Logs 폴더)")]
    public static void Snap()
    {
        var main = Camera.main;
        if (main == null) { Debug.LogWarning("[HOUSTON] Main Camera 없음"); return; }
        var views = new (string name, Vector3 pos, Vector3 target)[]
        {
            ("board", new Vector3(4.64f, 1.6f, -1.1f), new Vector3(4.64f, 1.7f, 1.3f)),
            ("keypad", new Vector3(-0.52f, 1.55f, -0.57f), new Vector3(-1.72f, 0.95f, -1.08f)),
            ("whiteboard", new Vector3(-0.9f, 1.6f, -1.0f), new Vector3(1.2f, 1.3f, 1.1f)),
            ("overview", new Vector3(2.4f, 2.5f, -2.4f), new Vector3(-0.6f, 0.9f, 0.3f)),
            ("manuals", new Vector3(-1.75f, 1.65f, 1.35f), new Vector3(-2.15f, 1.02f, 1.95f)),
        };
        var go = Object.Instantiate(main.gameObject); go.hideFlags = HideFlags.HideAndDontSave;
        foreach (var b in go.GetComponents<MonoBehaviour>()) b.enabled = false;
        var cam = go.GetComponent<Camera>();
        var rt = new RenderTexture(960, 540, 24); cam.targetTexture = rt;
        var tex = new Texture2D(960, 540, TextureFormat.RGB24, false);
        foreach (var v in views)
        {
            go.transform.position = v.pos; go.transform.LookAt(v.target);
            cam.Render();
            RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0); tex.Apply(); RenderTexture.active = null;
            File.WriteAllBytes(Path.Combine(Application.dataPath, "../Logs/p2_puzzle_" + v.name + ".png"), tex.EncodeToPNG());
        }
        cam.targetTexture = null; Object.DestroyImmediate(go); Object.DestroyImmediate(rt); Object.DestroyImmediate(tex);
        Debug.Log("[HOUSTON] 스냅샷 저장: Logs/p2_puzzle_*.png");
    }
    // ── 5) 코드 붙일 준비: 구현설계 5-2 ③ (콘솔 콜라이더, 화면 포커스 콜라이더, 누울 때 카메라 자리) ──
    [MenuItem("HOUSTON/배치/P2 프리팹 손보기 (콜라이더·RestView)")]
    public static void PrepForCode()
    {
        log = new StringBuilder();
        // 콘솔: 의자 자리까지 덮던 큰 BoxCollider → 실제 모양 MeshCollider, InputPanel·Screen은 따로 BoxCollider
        EditPrefab("P2_ConsoleArc_01", root =>
        {
            foreach (var bc in root.GetComponents<BoxCollider>()) Object.DestroyImmediate(bc);
            var mf = root.GetComponent<MeshFilter>();
            var mc = root.GetComponent<MeshCollider>(); if (mc == null) mc = root.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh;
            foreach (var n in new[] { "InputPanel", "Screen" }) ThinBox(root.transform.Find(n));
        });
        // 벽 CRT: 화면 앞 포커스용 얇은 BoxCollider
        foreach (var n in new[] { "P2_WallCRT_01", "P2_WallCRT_02", "P2_WallCRT_03" })
            EditPrefab(n, root => ThinBox(root.transform.Find("Screen")));
        // 화면 메시 점검: 재질 칸 수, UV 범위 (RenderTexture를 그대로 입히려면 1칸, 0~1 전체여야 함)
        foreach (var n in new[] { "P2_ConsoleArc_01", "P2_WallCRT_02", "P2_WallCRT_03" })
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Models + n + ".fbx");
            var sc = model == null ? null : model.transform.Find("Screen");
            if (sc == null) { log.AppendLine($"{n}: Screen 없음"); continue; }
            var mesh = sc.GetComponent<MeshFilter>().sharedMesh; var uv = mesh.uv;
            var mn = new Vector2(uv.Min(u => u.x), uv.Min(u => u.y)); var mx = new Vector2(uv.Max(u => u.x), uv.Max(u => u.y));
            var size = mesh.bounds.size;
            log.AppendLine($"{n}/Screen: 재질 {sc.GetComponent<MeshRenderer>().sharedMaterials.Length}칸, UV {mn}~{mx}, 크기 {size.x:0.00}×{size.y:0.00} (비율 {size.x / Mathf.Max(0.001f, size.y):0.00})");
        }
        // 캡슐·침대: 누웠을 때 카메라 자리 RestView (씬 인스턴스에 추가, 대략값 → 프로그래머가 조정)
        foreach (var n in new[] { "P2_MedPod_01", "P2_Bunk_01" })
        {
            var go = Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).FirstOrDefault(t => t.name == n && t.GetComponentInChildren<Renderer>() != null);
            if (go == null) { log.AppendLine($"{n}: 씬에 없음"); continue; }
            var old = go.Find("RestView"); if (old != null) Object.DestroyImmediate(old.gameObject);
            var b = go.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
            var rv = new GameObject("RestView").transform; rv.SetParent(go, true);
            // 긴 쪽 축 = 몸 방향. 머리는 긴 축의 한쪽 끝, 시선은 발 쪽 + 위로
            var right = go.right; var fwd = go.forward;
            var lenR = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(right.x), 0, Mathf.Abs(right.z))));
            var lenF = Mathf.Abs(Vector3.Dot(b.size, new Vector3(Mathf.Abs(fwd.x), 0, Mathf.Abs(fwd.z))));
            var axis = lenR >= lenF ? right : fwd; float half = Mathf.Max(lenR, lenF) * 0.5f;
            float h = n == "P2_MedPod_01" ? b.center.y + 0.05f : b.min.y + 0.62f;
            rv.position = new Vector3(b.center.x, h, b.center.z) - axis * (half - 0.3f);
            rv.rotation = Quaternion.LookRotation(axis + Vector3.up * 0.8f);
            log.AppendLine($"{n}: RestView {rv.position} (대략값)");
        }
        // 화면 틀·파형·아이콘 (UI/Screens/UI_P2_Screen_*, Wave_*, Icon_*): uGUI에서 쓰도록 Sprite, 픽셀 그대로
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/_Project/UI/Screens" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid); var fn = Path.GetFileName(path);
            if (!(fn.StartsWith("UI_P2_Screen_") || fn.StartsWith("UI_P2_Wave_") || fn.StartsWith("UI_P2_Icon_"))) continue;
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single;
            ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None;
            ti.textureCompression = TextureImporterCompression.Uncompressed; ti.SaveAndReimport();
            log.AppendLine($"UI 텍스처 설정: {fn}");
        }
        EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        File.WriteAllText(Path.Combine(Application.dataPath, "../Logs/houston_p2_prep.txt"), log.ToString());
        Debug.Log("[HOUSTON] P2 프리팹 손보기\n" + log);
    }

    static void EditPrefab(string n, System.Action<GameObject> edit)
    {
        string path = Prefabs + n + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { log.AppendLine($"{n}: 프리팹 없음"); return; }
        var root = PrefabUtility.LoadPrefabContents(path);
        try { edit(root); PrefabUtility.SaveAsPrefabAsset(root, path); log.AppendLine($"{n}: 수정"); }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void ThinBox(Transform t)
    {
        if (t == null) return;
        var mf = t.GetComponent<MeshFilter>(); if (mf == null) return;
        var bc = t.GetComponent<BoxCollider>(); if (bc == null) bc = t.gameObject.AddComponent<BoxCollider>();
        var bnd = mf.sharedMesh.bounds; var sz = bnd.size;
        sz.x = Mathf.Max(sz.x, 0.02f); sz.y = Mathf.Max(sz.y, 0.02f); sz.z = Mathf.Max(sz.z, 0.02f);
        bc.center = bnd.center; bc.size = sz;
    }
}
