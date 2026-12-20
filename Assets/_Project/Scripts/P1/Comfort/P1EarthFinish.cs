using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Houston.SceneFlow;
using UnityEngine;

namespace Houston.P1
{
    /// <summary>
    /// 자동 귀환으로 지구(A-1)에 도착하면 엔진이 잦아드는 것을 잠깐 보여 준 뒤, 장면 전환 시스템(SceneFlow)에 "FINISH" 신호를 보내 P1 엔딩(Ending_P1)으로 넘긴다.
    /// P2가 게임을 마칠 때 보내는 신호와 같다. 장면 전환 시스템과 미션 코드는 팀원 코드라 읽기만 한다.
    /// P1HullDamage가 실행 중에 붙인다 (P1_Cockpit_Final·Test_Cockpit_Combined·Test_Wonwoo_Horror).
    /// </summary>
    public sealed class P1EarthFinish : MonoBehaviour
    {
        const float HoldSeconds = 5f;      // 지구 도착 문구·엔진 잦아듦을 보여 주는 시간
        const string Finish = "FINISH";

        static readonly FieldInfo CurrentNode = typeof(SceneFlowManager).GetField("current", BindingFlags.Instance | BindingFlags.NonPublic);

        P1Mission mission;
        float arrivedAt = -1f;
        bool sent;

        internal bool Sent => sent;
        internal string SentSignal { get; private set; }

        void Update()
        {
            if (sent) return;
            if (!mission) mission = FindAnyObjectByType<P1Mission>();
            var s = mission ? mission.State : null;
            if (s == null || !s.AYeon || !s.AtEarth || s.Ending != P1Ending.None) { arrivedAt = -1f; return; }
            if (arrivedAt < 0f) { arrivedAt = Time.unscaledTime; Debug.Log("[HOUSTON P1] 지구 도착: " + HoldSeconds + "초 뒤 엔딩으로"); }
            if (HoustonPauseMenu.Paused || Time.unscaledTime - arrivedAt < HoldSeconds) return;
            Send();
        }

        void Send()
        {
            sent = true;
            var manager = SceneFlowManager.Instance;
            if (!manager)
            {
                Debug.LogWarning("[HOUSTON P1] 장면 전환 시스템이 없어 엔딩으로 넘어가지 않음 (시작 화면 HoustonOpeningV2에서 시작하면 넘어간다)");
                return;
            }
            SentSignal = FinishKey(manager);
            Debug.Log("[HOUSTON P1] 엔딩 신호 보냄: " + Finish + " (현재 " + manager.CurrentNodeId + ")");
            manager.Emit(SentSignal);
        }

        /// <summary>지금 장면의 연결 중 이름이 FINISH인 것을 찾아 그대로 쓴다. 이름 앞뒤에 빈칸·탭이 잘못 들어가 있어도 넘어가게.</summary>
        static string FinishKey(SceneFlowManager manager)
        {
            if (CurrentNode?.GetValue(manager) is FlowNode node && node.routes != null)
                foreach (var r in node.routes)
                    if (r != null && r.enabled && r.trigger == FlowTrigger.Signal && r.eventKey != null && r.eventKey.Trim() == Finish)
                        return r.eventKey;
            return Finish;
        }
    }
}
