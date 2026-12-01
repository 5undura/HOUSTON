using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Houston.P1
{
    // Put this between the six existing buttons and their camera. SEQ 01 still takes its own photos.
    [DisallowMultipleComponent]
    public sealed class P1SurveyCamera : MonoBehaviour
    {
        [SerializeField] private P1Mission mission;
        [SerializeField] private P1ExternalCamera originalCamera;
        [SerializeField] private RawImage photoDisplay;
        [SerializeField] private TMP_Text directionText;
        [SerializeField] private TMP_Text feedbackText;
        [Tooltip("Optional artwork in Up, Right, Down, Left order. A landmark is on the right.")]
        [SerializeField] private Texture2D[] planetA = new Texture2D[4];
        [Tooltip("Optional artwork in Up, Right, Down, Left order. B landmark is below.")]
        [SerializeField] private Texture2D[] planetB = new Texture2D[4];

        private static readonly string[] Labels = { "UP", "RIGHT", "DOWN", "LEFT" };
        private P1Stage site;
        private int aim;
        private int savedAim = -1;
        private Texture2D generated;
        private bool AtSurveyCamera => site == P1Stage.SurveyA || site == P1Stage.SurveyB;

        private void OnEnable()
        {
            if (mission != null) mission.Changed += ObserveOrbit;
            ObserveOrbit();
        }

        private void OnDisable()
        {
            if (mission != null) mission.Changed -= ObserveOrbit;
        }

        private void OnDestroy() => ReleaseGenerated();

        private void ObserveOrbit()
        {
            var state = mission != null ? mission.State : null;
            if (state == null || !state.InSurvey || state.Stage == site) return;
            site = state.Stage;
            aim = 0;
            DeletePhoto();
        }

        public void AimUp() => Point(0);
        public void AimRight() => Point(1);
        public void AimDown() => Point(2);
        public void AimLeft() => Point(3);

        private void Point(int direction)
        {
            if (!AtSurveyCamera)
            {
                if (originalCamera == null) return;
                switch (direction)
                {
                    case 0: originalCamera.AimUp(); break;
                    case 1: originalCamera.AimRight(); break;
                    case 2: originalCamera.AimDown(); break;
                    case 3: originalCamera.AimLeft(); break;
                }
                return;
            }
            aim = direction;
            Show("PRESS CAPTURE");
        }

        public void CapturePhoto()
        {
            if (!AtSurveyCamera)
            {
                if (originalCamera != null) originalCamera.CapturePhoto();
                return;
            }
            if (mission.State.Stage != site) { Show("LAST SITE ARCHIVE - OUT OF RANGE"); return; }
            if (mission.State.PowerLost) { Show("POWER LOST - SERVICE SYSTEM PC"); return; }
            if (photoDisplay == null) { Show("PHOTO DISPLAY OFFLINE"); return; }
            bool atA = site == P1Stage.SurveyA;
            bool landmark = aim == (atA ? 1 : 2);
            var bank = atA ? planetA : planetB;
            var texture = bank != null && aim < bank.Length ? bank[aim] : null;
            ReleaseGenerated();
            if (texture == null) texture = generated = SensorFrame(atA, aim, landmark);
            savedAim = aim;
            photoDisplay.texture = texture;
            photoDisplay.enabled = true;
            if (landmark) mission.RecordSitePhoto();
            Show(landmark ? "LANDMARK RECORDED - DESCRIBE TO CONTROL" : "NO LANDMARK - SWEEP OTHER VIEWS");
        }

        public void DeletePhoto()
        {
            if (!AtSurveyCamera)
            {
                if (originalCamera != null) originalCamera.DeletePhoto();
                return;
            }
            if (photoDisplay != null)
            {
                photoDisplay.texture = null;
                photoDisplay.enabled = false;
                photoDisplay.raycastTarget = false;
            }
            ReleaseGenerated();
            savedAim = -1;
            Show("NO PHOTO - PRESS CAPTURE");
        }

        private void Show(string message)
        {
            if (directionText != null)
                directionText.text = $"AIM: {Labels[aim]}\nPHOTO: {(savedAim < 0 ? "--" : Labels[savedAim])}";
            if (feedbackText != null) feedbackText.text = message;
        }

        private void ReleaseGenerated()
        {
            if (generated != null) Destroy(generated);
            generated = null;
        }

        // Low-resolution sensor frames for a blockout without planet art.
        private static Texture2D SensorFrame(bool atA, int direction, bool landmark)
        {
            const int w = 192, h = 108;
            var pixels = new Color32[w * h];
            var random = new System.Random(150 + (atA ? 5 : 0) + direction);
            var center = new Vector2(82 + direction * 7, 52);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Vector2 p = new Vector2(x, y) - center;
                float radius = p.magnitude;
                float ring = new Vector2(p.x / 69f, (p.y - p.x * 0.22f) / 14f).magnitude;
                float grain = (float)random.NextDouble();
                Color color = grain > 0.996f ? Color.gray : new Color(.025f, .04f, .065f);
                if (radius < 34f)
                {
                    float light = Mathf.Clamp01(.72f - p.x / 92f + p.y / 190f + grain * .08f);
                    color = (atA ? new Color(.91f, .62f, .43f) : new Color(.35f, .76f, .69f)) * light;
                    if (landmark && atA && ((p - new Vector2(-9, 8)).magnitude < 7 ||
                        (p - new Vector2(8, 3)).magnitude < 5)) color *= .4f;
                }
                if (landmark && !atA && ring > .88f && ring < 1f && (radius >= 34f || p.y < p.x * .22f))
                    color = new Color(.68f, .82f, .85f);
                if (landmark && ((p - new Vector2(-57, 27)).sqrMagnitude < 16 ||
                    (p - new Vector2(53, -26)).sqrMagnitude < 9)) color = Color.gray;
                color.a = 1f;
                pixels[y * w + x] = color;
            }
            var frame = new Texture2D(w, h, TextureFormat.RGBA32, false);
            frame.filterMode = FilterMode.Point;
            frame.SetPixels32(pixels);
            frame.Apply(false, true);
            return frame;
        }
    }
}
