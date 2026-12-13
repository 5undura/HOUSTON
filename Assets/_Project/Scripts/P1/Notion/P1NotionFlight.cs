using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;

namespace Houston.P1
{
    /// <summary>
    /// 노션 "게임엔진 퍼즐 요소 정리" 기준 P1 조작. 씬 파일은 그대로 두고 실행 중에만 붙는다 (P1Polish가 붙임).
    /// - SEQ01 카메라: 화살표 버튼 없앰 (사진은 지금 위치에 따라 달라짐, P1SurveyCamera)
    /// - SEQ02~04 조종: 상하좌우 = 기체 머리 방향, 가운데 MOVE 버튼 = 그 방향으로 전진 (버튼을 여기서 만든다)
    /// - SEQ05 행성 A: SCAN 버튼을 10초 이상 누르고 있으면 정밀 탐사
    /// </summary>
    public sealed class P1NotionFlight : MonoBehaviour
    {
        P1Mission mission;
        Camera cam;
        P1BasicControls controls;
        Collider scanCollider;
        float hold;
        bool fired;

        public static void Attach(P1Mission m)
        {
            if (!m || m.GetComponent<P1NotionFlight>()) return;
            m.gameObject.AddComponent<P1NotionFlight>().mission = m;
        }

        void Awake()
        {
            mission = GetComponent<P1Mission>();
            foreach (var n in new[] { "Button_Up", "Button_Down", "Button_Left", "Button_Right" })
            {
                var t = GameObject.Find("P1_CameraPanel_01/" + n);
                if (t) t.SetActive(false);
            }
            BuildMoveButton();
            var scan = GameObject.Find("P1_CameraPanel_01/Button_Scan");
            if (scan) scanCollider = scan.GetComponentInChildren<Collider>();
        }

        // 십자 버튼 가운데 빈 자리에 MOVE 버튼 (N 버튼을 복사해서 주황색으로)
        void BuildMoveButton()
        {
            var north = GameObject.Find("P1_NavConsole_01/Button_N");
            var east = GameObject.Find("P1_NavConsole_01/Button_E");
            var west = GameObject.Find("P1_NavConsole_01/Button_W");
            if (!north || !east || !west || GameObject.Find("P1_NavConsole_01/Button_Move")) return;
            var move = Instantiate(north, north.transform.parent);
            move.name = "Button_Move";
            move.transform.localPosition = new Vector3(north.transform.localPosition.x,
                (east.transform.localPosition.y + west.transform.localPosition.y) * .5f,
                (east.transform.localPosition.z + west.transform.localPosition.z) * .5f);
            move.transform.localRotation = north.transform.localRotation;
            var r = move.GetComponent<Renderer>();
            if (r)
            {
                var block = new MaterialPropertyBlock();
                r.GetPropertyBlock(block);
                var amber = new Color(1f, .55f, .12f);
                block.SetColor("_BaseColor", amber); block.SetColor("_Color", amber);
                r.SetPropertyBlock(block);
            }
            var button = move.GetComponent<P1WorldButton>();
            var field = typeof(P1WorldButton).GetField("onPressed", BindingFlags.NonPublic | BindingFlags.Instance);
            if (button && field != null && field.GetValue(button) is UnityEvent ev)
            {
                for (int i = 0; i < ev.GetPersistentEventCount(); i++) ev.SetPersistentListenerState(i, UnityEventCallState.Off);
                ev.AddListener(mission.Thrust);
            }
        }

        void Update()
        {
            if (!mission || mission.State == null) return;
            if (!cam)
            {
                controls = FindAnyObjectByType<P1BasicControls>();
                cam = controls ? controls.GetComponent<Camera>() : Camera.main;
                if (!cam) return;
            }
            var mouse = Mouse.current;
            bool holding = false;
            if (mouse != null && mouse.leftButton.isPressed && scanCollider &&
                controls && controls.CanOperate(scanCollider.transform))
            {
                var ray = cam.ScreenPointToRay(mouse.position.ReadValue());
                holding = scanCollider.Raycast(ray, out _, 6f);
            }
            var s = mission.State;
            if (holding && s.CanPrecisionScan)   // 행성 A 탐사 지점, 행성 B(확정안 SEQ06) 모두 SCAN 10초
            {
                hold += Time.unscaledDeltaTime;
                if (!fired && hold >= SecondsNeeded) { fired = true; mission.PrecisionScan(); }
                else if (!fired && (int)(hold * 4) != (int)((hold - Time.unscaledDeltaTime) * 4)) mission.SetPrecisionHold(hold);
            }
            else if (hold > 0)
            {
                hold = 0; fired = false;
                mission.SetPrecisionHold(0);
            }
        }

        float SecondsNeeded
        {
            get
            {
                var f = typeof(P1Mission).GetField("scenario", BindingFlags.NonPublic | BindingFlags.Instance);
                var sc = f != null ? f.GetValue(mission) as P1Scenario : null;
                return sc != null && sc.precisionHoldSeconds > 0 ? sc.precisionHoldSeconds : 10f;
            }
        }
    }
}
