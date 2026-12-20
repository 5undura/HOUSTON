using Houston.SceneFlow;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Houston.P1
{
    /// <summary>
    /// 자동 귀환으로 지구에 도착하면 잠시 도착 화면을 보여 준 뒤 P1 엔딩 씬으로 넘어간다.
    /// P2(P2GameFlow)와 같은 길을 쓴다: 시작 화면에서 온 SceneFlowManager에 FINISH 신호를 보낸다.
    /// 매니저 없이 P1 씬만 바로 실행했을 때는 엔딩 씬을 직접 연다.
    /// 미션 상태(P1MissionState)는 읽기만 한다. 씬 파일은 그대로 두고 실행 중에만 붙는다.
    /// </summary>
    public sealed class P1EndingLink : MonoBehaviour
    {
        const float ArrivalSeconds = 5f;      // "지구 도착"을 읽고 엔진이 잦아드는 시간
        const string Signal = "FINISH", EndingScene = "Ending_P1";

        P1Mission mission;
        float since;
        bool sent, done;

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
            var mission = FindAnyObjectByType<P1Mission>();
            if (!mission || !FindAnyObjectByType<P1BasicControls>() || mission.GetComponent<P1EndingLink>()) return;
            mission.gameObject.AddComponent<P1EndingLink>().mission = mission;
        }

        void Update()
        {
            if (done || HoustonPauseMenu.Paused) return;
            var s = mission ? mission.State : null;
            if (s == null || !s.AtEarth || s.Ending != P1Ending.None) { since = 0f; return; }
            since += Time.unscaledDeltaTime;
            if (since < ArrivalSeconds) return;

            var flow = SceneFlowManager.Instance;
            if (!sent && flow)
            {
                sent = true;
                flow.Emit(Signal);
                return;
            }
            if (flow && flow.IsTransitioning) { done = true; return; }
            if (sent && since < ArrivalSeconds + 1f) return;   // 신호가 처리될 시간을 준다

            done = true;
            if (Application.CanStreamedLevelBeLoaded(EndingScene)) SceneManager.LoadScene(EndingScene);
            else Debug.LogError("[P1EndingLink] 빌드 목록에 엔딩 씬이 없습니다: " + EndingScene, this);
        }
    }
}
