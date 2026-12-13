using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// P1 조종실 다듬기. 이아연 님의 P1 코드·씬 파일은 건드리지 않고, 조종실 씬이 열리면 실행 중에만 자동으로 붙는다.
    /// - 패널 선택 시 해당 장치의 조작 시점으로 부드럽게 회전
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
            var controls = Object.FindAnyObjectByType<P1BasicControls>();
            if (!controls) return;
            if (!controls.GetComponent<P1ViewSmoother>()) controls.gameObject.AddComponent<P1ViewSmoother>();
            P1NotionFlight.Attach(Object.FindAnyObjectByType<P1Mission>());   // 노션: 카메라 화살표 없앰, MOVE 버튼, SCAN 10초 정밀 탐사 (HookAll 전에 버튼 생성)
            var hub = controls.GetComponent<P1PressFeedback>(); if (!hub) hub = controls.gameObject.AddComponent<P1PressFeedback>();
            hub.HookAll();
            var menu = HoustonPauseMenu.Ensure(controls.gameObject);
            menu.showMouseAndMotion = false; // P1PauseOptions에서 감도와 흔들림을 배치한다.
            P1ShipAtmosphere.Attach(Object.FindAnyObjectByType<P1Mission>());
            P1ScreenFix.Attach(Object.FindAnyObjectByType<P1Mission>());   // 플레이 테스트: NAV 좌표 글자 잘림·사진 찌그러짐·AIM 표시
            P1WorldScreens.Attach(Object.FindAnyObjectByType<P1Mission>());   // 왼쪽 위 보조 패널 대신 실제 모니터에 표시
            P1SmoothParts.Attach();   // 스위치·노브·슬라이더·전선 부드럽게   // 노션 SEQ04·05 정전·비상등·흔들림
            Houston.P2.P2Sfx.Play(Houston.P2.P2Sfx.Kind.Click, 0f);   // 효과음(+배경 웅웅거림) 준비
        }
    }
}
