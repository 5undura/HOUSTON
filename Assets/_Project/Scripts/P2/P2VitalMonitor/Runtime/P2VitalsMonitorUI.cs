using UnityEngine;
using UnityEngine.UI;

// View only. The monitor has no control over infection or facility values.
public sealed class P2VitalsMonitorUI : MonoBehaviour
{
    [SerializeField] private P2VitalsState state;
    [SerializeField] private P2ECGGraphic graph;
    [SerializeField] private Text statusText;
    [SerializeField] private Text bpmText;
    [SerializeField] private Text alertText;
    [SerializeField] private Text infectionText;
    [SerializeField] private Text oxygenText;
    [SerializeField] private Image infectionFill;

    private readonly Color normalColor = new Color(0.55f, 0.97f, 0.72f);
    private readonly Color cautionColor = new Color(0.95f, 0.79f, 0.36f);
    private readonly Color criticalColor = new Color(1f, 0.37f, 0.31f);
    private float nextRefresh;

    public void Bind(P2VitalsState source, P2ECGGraphic ecg, Text status, Text bpm, Text alert,
        Text infection, Text oxygen, Image fill)
    {
        state = source; graph = ecg; statusText = status; bpmText = bpm;
        alertText = alert; infectionText = infection; oxygenText = oxygen; infectionFill = fill;
        if (graph != null) graph.Bind(source);
    }

    private void Update()
    {
        if (state == null || Time.unscaledTime < nextRefresh) return;
        nextRefresh = Time.unscaledTime + 0.075f;

        float percent = state.InfectionPercent;
        float bpm = state.HeartRateBpm;
        if (statusText != null) statusText.text = percent < 25 ? "STABLE" : percent < 50 ? "CAUTION" : percent < 75 ? "WARNING" : "CRITICAL";
        if (bpmText != null) bpmText.text = string.Format("{0:000} BPM", Mathf.RoundToInt(bpm));
        if (alertText != null) alertText.text = percent < 25 ? "LOW" : percent < 50 ? "MEDIUM" : percent < 75 ? "HIGH" : "SEVERE";
        if (infectionText != null) infectionText.text = string.Format("{0:000}%", Mathf.RoundToInt(percent));
        if (oxygenText != null) oxygenText.text = string.Format("{0:0.0}%", state.FacilityOxygenPercent);
        if (infectionFill != null)
        {
            infectionFill.fillAmount = Mathf.Clamp01(percent / 100f);
            infectionFill.color = percent < 50 ? normalColor : percent < 75 ? cautionColor : criticalColor;
        }
        Color statusColor = percent < 50 ? normalColor : percent < 75 ? cautionColor : criticalColor;
        if (statusText != null) statusText.color = statusColor;
        if (alertText != null) alertText.color = statusColor;
    }
}
