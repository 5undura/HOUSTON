using System.Reflection;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Houston.P1
{
    /// <summary>
    /// 탐사 사진을 코드가 그린 임시 무늬 대신 흑백 관측 사진으로 바꾼다.
    /// 행성 A 탐사 지점 3곳(01 충돌구, 02 평지, 03 균열), 행성 A 궤도(E-4), 행성 B.
    /// 궤도 사진은 P2 행성 정보 화면과 단서가 같다: A = 충돌구 + 위성 2개, B = 고리 + 위성 2개.
    /// P1SurveyCamera의 빈 그림 칸을 실행 중에만 채운다. 이미 그림이 연결된 칸은 그대로 둔다.
    /// </summary>
    [DefaultExecutionOrder(2350)]   // P1PhotoFill(2400)이 크기를 맞추기 전에
    public sealed class P1SurveyPhotos : MonoBehaviour
    {
        const string Folder = "P1/SurveyPhotos/";
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;

        P1Mission mission;
        RawImage photo;
        Texture2D orbitA;
        FieldInfo generated;
        P1SurveyCamera cam;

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
            var cam = FindAnyObjectByType<P1SurveyCamera>();
            if (!FindAnyObjectByType<P1BasicControls>() || !cam || cam.GetComponent<P1SurveyPhotos>()) return;
            Fill(cam, "planetA", 0, "T_P1_Survey_A01_Craters");
            Fill(cam, "planetA", 1, "T_P1_Survey_A02_Plain");
            Fill(cam, "planetA", 2, "T_P1_Survey_A03_Fissures");
            Fill(cam, "planetB", 2, "T_P1_Survey_B_Orbit");

            var self = cam.gameObject.AddComponent<P1SurveyPhotos>();
            self.cam = cam;
            self.mission = FindAnyObjectByType<P1Mission>();
            self.photo = typeof(P1SurveyCamera).GetField("photoDisplay", Private)?.GetValue(cam) as RawImage;
            self.generated = typeof(P1SurveyCamera).GetField("generated", Private);
            self.orbitA = Resources.Load<Texture2D>(Folder + "T_P1_Survey_A_Orbit");
        }

        static void Fill(P1SurveyCamera cam, string fieldName, int index, string file)
        {
            var field = typeof(P1SurveyCamera).GetField(fieldName, Private);
            var tex = Resources.Load<Texture2D>(Folder + file);
            if (field == null || !tex) return;
            var slots = field.GetValue(cam) as Texture2D[] ?? new Texture2D[4];
            if (slots.Length <= index) System.Array.Resize(ref slots, 4);
            if (!slots[index]) slots[index] = tex;
            field.SetValue(cam, slots);
        }

        // E-4 궤도 사진은 그림 칸이 따로 없어서, 임시 무늬가 화면에 오르면 바로 바꿔 건다.
        void LateUpdate()
        {
            if (!photo || !orbitA || generated == null || !photo.enabled || !photo.texture) return;
            var state = mission ? mission.State : null;
            if (state == null || state.Stage != P1Stage.SurveyA || state.CurrentSite >= 0) return;
            if (ReferenceEquals(photo.texture, generated.GetValue(cam))) photo.texture = orbitA;
        }
    }
}
