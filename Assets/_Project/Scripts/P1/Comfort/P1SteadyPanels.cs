using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 조종실에서 버튼이 패널과 따로 노는 것처럼 보이지 않게 한다.
    /// PSX Lit 셰이더의 정점 떨림(모서리를 거친 격자에 맞춤)과 텍스처 휨은 시점이 조금만 돌아도 버튼과 패널 그림을 서로 어긋나게 한다.
    /// P1은 시선이 늘 조금씩 움직여서 계속 눈에 띄므로 이 효과만 끈다. 저해상도·색 단계·안개는 그대로다.
    /// 볼륨 프로필 파일(VP_P1_PSX)은 건드리지 않고, 실행 중에만 우선순위가 높은 볼륨을 하나 얹는다.
    /// </summary>
    public static class P1SteadyPanels
    {
        const string Name = "P1_SteadyPanels";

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
            var controls = Object.FindAnyObjectByType<P1BasicControls>();
            if (!controls || GameObject.Find(Name)) return;
            float top = 0f;
            int layer = 0;
            foreach (var v in Object.FindObjectsByType<Volume>())
                if (v.sharedProfile && v.sharedProfile.Has<PSXVolume>()) { top = Mathf.Max(top, v.priority); layer = v.gameObject.layer; }

            var go = new GameObject(Name) { layer = layer };
            SceneManager.MoveGameObjectToScene(go, controls.gameObject.scene);   // P1 씬과 함께 사라지게
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = top + 10f;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = Name;
            profile.Add<PSXVolume>().vertexJitter.Override(false);   // 떨림을 끄면 휨도 같이 꺼진다
            volume.sharedProfile = profile;
        }
    }
}
