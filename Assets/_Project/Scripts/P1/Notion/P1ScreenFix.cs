using System.Reflection;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// 2026-12-12 에이전트 플레이 테스트에서 나온 P1 화면 문제를 실행 중에만 고친다 (씬 파일은 그대로).
    /// - NAV 좌표 글자(PositionText): 글자가 커서 위가 잘리고, 모니터 그림의 가짜 글자 줄(초록 막대)과 겹침
    ///   → 크기 자동 맞춤 + 글자 뒤에 어두운 바탕
    /// - 카메라 사진: 가로로 긴 사진이 세로 모니터에 늘어나 찌그러짐 → 원래 비율 유지 (위아래 또는 좌우 여백)
    /// - 화살표를 없앴는데 남아 있던 "AIM: UP" 표시 → 사진 있음/없음만
    /// P1Polish가 자동으로 붙인다.
    /// </summary>
    public sealed class P1ScreenFix : MonoBehaviour
    {
        TMP_Text position, direction;
        readonly RawImage[] photos = new RawImage[2];
        readonly Texture[] lastTex = new Texture[2];
        readonly Vector3[] baseScale = new Vector3[2];

        public static void Attach(P1Mission m)
        {
            if (!m || m.GetComponent<P1ScreenFix>()) return;
            m.gameObject.AddComponent<P1ScreenFix>();
        }

        static T Field<T>(object o, string name) where T : class =>
            o == null ? null : o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(o) as T;

        void Start()
        {
            var mission = GetComponent<P1Mission>();
            position = Field<TMP_Text>(mission, "positionText");
            if (position)
            {
                position.enableAutoSizing = true;
                position.fontSizeMin = 10f;
                position.fontSizeMax = Mathf.Min(position.fontSize, 34f);
                position.overflowMode = TextOverflowModes.Truncate;
                // 글자 바로 뒤에 어두운 바탕 (모니터 그림의 초록 막대 가림)
                var bg = new GameObject("PositionBacking", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                bg.transform.SetParent(position.transform.parent, false);
                bg.transform.SetSiblingIndex(position.transform.GetSiblingIndex());
                var r = bg.rectTransform; var pr = position.rectTransform;
                r.anchorMin = pr.anchorMin; r.anchorMax = pr.anchorMax; r.pivot = pr.pivot;
                r.anchoredPosition = pr.anchoredPosition; r.sizeDelta = pr.sizeDelta + new Vector2(12f, 12f);
                bg.color = new Color(0.035f, 0.07f, 0.05f, 0.97f);
                bg.raycastTarget = false;
            }

            // NAV 숫자 키패드는 그림이라 눌리지 않음 → 섹터는 키보드로 친다는 안내
            var sector = Field<TMP_InputField>(FindAnyObjectByType<P1LocationConfirm>(), "sectorInput");
            if (sector && sector.placeholder is TMP_Text ph) ph.text = "TYPE SECTOR ON KEYBOARD + ENTER";

            var cam = FindAnyObjectByType<P1ExternalCamera>();
            // 외부 카메라 사진은 팀원 P1PhotoFill이 매 프레임 꽉 채우기(좌우 자르기)로 맞춘다 → 여기선 손대지 않음 (12/13 겹침 정리)
            photos[0] = FindAnyObjectByType<P1PhotoFill>() ? null : Field<RawImage>(cam, "photoDisplay");
            direction = Field<TMP_Text>(cam, "directionText");
            var survey = FindAnyObjectByType<P1SurveyCamera>();
            photos[1] = Field<RawImage>(survey, "photoDisplay");
            if (photos[1] == photos[0]) photos[1] = null;
            for (int i = 0; i < 2; i++) if (photos[i]) baseScale[i] = photos[i].rectTransform.localScale;
        }

        void LateUpdate()
        {
            for (int i = 0; i < 2; i++) FitPhoto(i);
            if (direction && direction.text.StartsWith("AIM:"))
                direction.text = direction.text.Contains("PHOTO: --") ? "NO PHOTO" : "PHOTO SAVED";
        }

        void FitPhoto(int i)
        {
            var img = photos[i];
            if (!img || img.texture == lastTex[i]) return;
            lastTex[i] = img.texture;
            var rt = img.rectTransform;
            rt.localScale = baseScale[i];
            if (!img.texture) return;
            // 실제 모니터 위에서 보이는 가로세로 비율 (캔버스가 모니터에 맞춰 늘어나 있어서 월드 기준으로 잰다)
            var c = new Vector3[4]; rt.GetWorldCorners(c);
            float w = Vector3.Distance(c[0], c[3]), h = Vector3.Distance(c[0], c[1]);
            if (w < 1e-6f || h < 1e-6f) return;
            float shown = w / h, tex = (float)img.texture.width / img.texture.height;
            var s = baseScale[i];
            if (tex > shown) s.y *= shown / tex; else s.x *= tex / shown;
            rt.localScale = s;
        }
    }
}
