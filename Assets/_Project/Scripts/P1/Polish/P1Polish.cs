using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// P1 조종실 다듬기. 이아연 님의 P1 코드·씬 파일은 건드리지 않고, 조종실 씬이 열리면 실행 중에만 자동으로 붙는다.
    /// - 시점 전환(1~4 키)을 즉시 컷 대신 부드럽게 돌리고, 의자 도는 소리
    /// - 3D 버튼(P1WorldButton)을 누르면 눌림 + 딸깍 소리
    /// - 배경 웅웅거림, ESC 일시정지 메뉴(시작 화면으로/종료)
    /// </summary>
    public static class P1Polish
    {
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
            var controls = Object.FindFirstObjectByType<P1BasicControls>();
            if (!controls) return;
            if (!controls.GetComponent<P1ViewSmoother>()) controls.gameObject.AddComponent<P1ViewSmoother>();
            var hub = controls.GetComponent<P1PressFeedback>() ?? controls.gameObject.AddComponent<P1PressFeedback>();
            hub.HookAll();
            var menu = HoustonPauseMenu.Ensure(controls.gameObject);
            menu.showMouseAndMotion = false;
            Houston.P2.P2Sfx.Play(Houston.P2.P2Sfx.Kind.Click, 0f);   // 효과음(+배경 웅웅거림) 준비
        }
    }
}
