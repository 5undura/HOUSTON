using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 패널에 인쇄된 흐린 글자(R-3, POWER, 버튼 글자 등)를 또렷하게 다시 그린 그림으로 바꾼다.
    /// 그림: Resources/P1/PanelText/원래이름_Text.png (ArtSource/P1/_tools/build_p1_panel_text.py로 만든다).
    /// 원본 텍스처·재질·씬은 그대로 두고, 실행 중에만 재질 복사본으로 갈아 끼운다.
    /// </summary>
    public static class P1PanelText
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Swap();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Swap();

        static void Swap()
        {
            if (!Object.FindAnyObjectByType<P1BasicControls>()) return;
            var copies = new Dictionary<Material, Material>();   // 원래 재질 → 복사본 (바꿀 것이 없으면 null)
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (!m) continue;
                    if (!copies.TryGetValue(m, out var copy)) copies[m] = copy = Copy(m);
                    if (copy) { mats[i] = copy; changed = true; }
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// 십자 버튼 가운데의 전진 버튼에 GO를 찍는다. P1NotionFlight가 N 버튼을 복사해 만들어서 글자가 N으로 남아 있었다.
        /// 버튼이 실행 중에 만들어지므로, 모두 만들어진 뒤인 P1PanelGlow.Start에서 부른다 (발광도 같은 그림을 쓴다).
        /// </summary>
        public static void LabelMoveButton()
        {
            var move = GameObject.Find("P1_NavConsole_01/Button_Move");
            var r = move ? move.GetComponent<MeshRenderer>() : null;
            var tex = Resources.Load<Texture2D>("P1/PanelText/T_P1_NavConsole_01_Move");
            if (!r || !r.sharedMaterial || !tex) return;
            var copy = new Material(r.sharedMaterial) { name = "P1_NavMove (Text)" };
            foreach (var p in new[] { "_BaseMap", "_MainTex" }) if (copy.HasProperty(p)) copy.SetTexture(p, tex);
            r.sharedMaterial = copy;
        }

        static Material Copy(Material m)
        {
            var tex = m.HasProperty("_BaseMap") || m.HasProperty("_MainTex") ? m.mainTexture : null;
            if (!tex || !tex.name.StartsWith("T_P1_") || tex.name.EndsWith("_Text")) return null;
            var sharp = Resources.Load<Texture2D>("P1/PanelText/" + tex.name + "_Text");
            if (!sharp) return null;
            var copy = new Material(m) { name = m.name + " (Text)" };
            foreach (var p in new[] { "_BaseMap", "_MainTex" })
                if (copy.HasProperty(p) && copy.GetTexture(p) == tex) copy.SetTexture(p, sharp);
            return copy;
        }
    }
}
