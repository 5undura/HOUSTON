using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// 카메라 사진을 모니터에 꽉 채운다. 사진(16:9)이 모니터(약 3:2)보다 넓어서 위아래에 초록 바탕이 남았다.
    /// 찌그러뜨리지 않고 넘치는 좌우만 조금 자른다. P1ScreenFix가 크기를 맞춘 뒤에 실행된다.
    /// </summary>
    [DefaultExecutionOrder(2400)]
    public sealed class P1PhotoFill : MonoBehaviour
    {
        RawImage photo;
        Vector3 fullScale;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Attach();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Attach();

        static void Attach()
        {
            var cam = FindAnyObjectByType<P1ExternalCamera>();
            if (!FindAnyObjectByType<P1BasicControls>() || !cam || cam.GetComponent<P1PhotoFill>()) return;
            var field = typeof(P1ExternalCamera).GetField("photoDisplay", BindingFlags.NonPublic | BindingFlags.Instance);
            var photo = field != null ? field.GetValue(cam) as RawImage : null;
            if (!photo) return;
            var fill = cam.gameObject.AddComponent<P1PhotoFill>();
            fill.photo = photo;
            fill.fullScale = photo.rectTransform.localScale;   // P1ScreenFix.Start보다 먼저라 원래 크기다
        }

        void LateUpdate()
        {
            if (!photo || !photo.texture) return;
            var rt = photo.rectTransform;
            if (rt.localScale != fullScale) rt.localScale = fullScale;
            var size = rt.rect.size;
            if (size.x < 1f || size.y < 1f) return;
            float shown = size.x / size.y, tex = (float)photo.texture.width / photo.texture.height;
            var uv = tex > shown ? new Rect((1f - shown / tex) * .5f, 0f, shown / tex, 1f)
                                 : new Rect(0f, (1f - tex / shown) * .5f, 1f, tex / shown);
            if (photo.uvRect != uv) photo.uvRect = uv;
        }
    }
}
