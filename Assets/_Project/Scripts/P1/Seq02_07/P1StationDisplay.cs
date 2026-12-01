using TMPro;
using UnityEngine;

namespace Houston.P1
{
    // The four station views use the same transforms as the original camera controller.
    public sealed class P1StationDisplay : MonoBehaviour
    {
        public P1Mission mission;
        public Transform pilot;
        public Transform[] views;
        public GameObject[] pages;
        public TMP_Text header;
        public GameObject lossConfirmation;
        private int visible = -1;

        private void LateUpdate()
        {
            int nearest = 0;
            float best = float.PositiveInfinity;
            for (int i = 0; i < views.Length; i++)
            {
                float angle = Quaternion.Angle(pilot.rotation, views[i].rotation);
                if (angle < best) { best = angle; nearest = i; }
            }
            var state = mission.State;
            int page = state.Stage == P1Stage.Location ? 4 : state.Stage == P1Stage.Ending ? 5 : nearest;
            if (visible == page) return;
            visible = page;
            for (int i = 0; i < pages.Length; i++) pages[i].SetActive(i == page);
            lossConfirmation.SetActive(false);
            header.text = page == 5 ? "MISSION REPORT" : "1 NAV   2 CAM   3 PC   4 REPAIR";
            if (page == 5)
            {
                string report;
                switch (state.Ending)
                {
                    case P1Ending.Returned:
                        report = "01   EARTH RETURN\n\nOrbit insertion complete at B-1. Both survey records recovered.\n\n" + state.SurveyLog;
                        break;
                    case P1Ending.Overload:
                        report = "02   SHIP LOST\n\nThird PR-20 violation. The power bus overloaded during the return burn. Telemetry ended in a spacecraft explosion.";
                        break;
                    default:
                        report = "03   CONTROL LOST\n\nGround control has stopped responding. The return mission is incomplete.";
                        break;
                }
                pages[page].GetComponentInChildren<TMP_Text>().text = report;
            }
        }

        public void AskContactLoss() => lossConfirmation.SetActive(true);
        public void CancelContactLoss() => lossConfirmation.SetActive(false);
        public void ConfirmContactLoss()
        {
            CancelContactLoss();
            mission.ReportControlLost();
        }
    }
}
