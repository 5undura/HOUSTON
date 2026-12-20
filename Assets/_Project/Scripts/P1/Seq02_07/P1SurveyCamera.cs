using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Houston.P1
{
    // Put this between the six existing buttons and their camera. SEQ 01 still takes its own photos.
    // Notion: no arrow aiming. The photo depends on where the ship is: the wreck at the start position,
    // the planet A survey site the ship is over (01 craters / 02 flat / 03 fissures), planet B, otherwise empty space.
    [DisallowMultipleComponent]
    public sealed class P1SurveyCamera : MonoBehaviour
    {
        [SerializeField] private P1Mission mission;
        [SerializeField] private P1ExternalCamera originalCamera;
        [SerializeField] private RawImage photoDisplay;
        [SerializeField] private TMP_Text directionText;
        [SerializeField] private TMP_Text feedbackText;
        [Tooltip("Optional artwork per planet A survey site (01 craters, 02 flat, 03 fissures).")]
        [SerializeField] private Texture2D[] planetA = new Texture2D[4];
        [Tooltip("Optional artwork in Up, Right, Down, Left order. B landmark is below.")]
        [SerializeField] private Texture2D[] planetB = new Texture2D[4];

        private static readonly string[] Labels = { "UP", "RIGHT", "DOWN", "LEFT" };
        private P1Stage site;
        private int aim;
        private int savedAim = -1;
        private Texture2D generated;
        private bool AtSurveyCamera => mission != null && mission.State != null && mission.State.Stage != P1Stage.Location;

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

        private int surveySite = -1;
        private void ObserveOrbit()
        {
            var state = mission != null ? mission.State : null;
            if (state == null) return;
            if (state.InSurvey && state.Stage != site) { site = state.Stage; aim = 0; surveySite = state.CurrentSite; DeletePhoto(); return; }
            // a new survey site on planet A clears the last site's photo
            if (state.Stage == P1Stage.SurveyA && !state.Moving && state.CurrentSite != surveySite)
            { surveySite = state.CurrentSite; DeletePhoto(); }
            if (!state.InSurvey && state.Stage != P1Stage.Location) site = state.Stage;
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
            var state = mission.State;
            if (state.PowerLost) { Show("POWER LOST - SERVICE SYSTEM PC"); return; }
            if (photoDisplay == null) { Show("PHOTO DISPLAY OFFLINE"); return; }
            if (state.Moving) { Show("HOLD STILL TO CAPTURE"); return; }
            ReleaseGenerated();
            Texture2D texture;
            string note;
            bool record = false;
            if (state.Stage == P1Stage.SurveyA && state.CurrentSite >= 0)
            {
                int i = state.CurrentSite;
                texture = planetA != null && i < planetA.Length ? planetA[i] : null;
                if (texture == null) texture = generated = SiteFrame(i);
                var info = state.Site(i);
                note = "SITE " + (state.AYeon ? state.Position : info != null ? info.label : (i + 1).ToString("00")) + " - DESCRIBE TO CONTROL";
                record = true;
            }
            else if (state.Stage == P1Stage.SurveyA)
            { texture = generated = SensorFrame(true, 0, false); note = "PLANET A - FLY TO A SURVEY SITE"; }
            else if (state.Stage == P1Stage.SurveyB)
            {
                texture = planetB != null && planetB.Length > 2 ? planetB[2] : null;
                if (texture == null) texture = generated = SensorFrame(false, 2, true);
                note = "LANDMARK RECORDED - DESCRIBE TO CONTROL"; record = true;
            }
            else { texture = generated = EmptySpace(); note = "NOTHING IN VIEW"; }
            savedAim = 0;
            photoDisplay.texture = texture;
            photoDisplay.enabled = true;
            if (record) mission.RecordSitePhoto();
            Show(note);
        }

        public void DeletePhoto()
        {
            if (!AtSurveyCamera)
            {
                if (originalCamera != null) originalCamera.DeletePhoto();
                return;
            }
            if (mission.State.HasPhoto) mission.DeleteSitePhoto();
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
                directionText.text = mission != null && mission.State != null ? "POS " + mission.State.Coordinates + "\nPHOTO: " + (savedAim < 0 ? "--" : "SAVED") : "";
            if (feedbackText != null) feedbackText.text = message;
        }

        private void ReleaseGenerated()
        {
            if (generated != null) Destroy(generated);
            generated = null;
        }

        // Empty space: stars and sensor noise (Notion: "필요하지 않은 위치에서 사진 찍으면 그냥 빈 우주")
        private static Texture2D EmptySpace()
        {
            const int w = 192, h = 108;
            var px = new Color32[w * h];
            var r = new System.Random(Time.frameCount);
            for (int i = 0; i < px.Length; i++)
            {
                double g = r.NextDouble();
                byte v = g > .995 ? (byte)(150 + r.Next(90)) : (byte)(6 + r.Next(10));
                px[i] = new Color32(v, v, (byte)Mathf.Min(255, v + 8), 255);
            }
            return Frame(w, h, px);
        }

        // Planet A surface from orbit, one per survey site: 01 craters, 02 flat plain, 03 fissures. Low-res, noisy.
        private static Texture2D SiteFrame(int site)
        {
            const int w = 192, h = 108;
            var px = new Color32[w * h];
            var r = new System.Random(400 + site);
            var craters = new System.Collections.Generic.List<Vector3>();
            if (site == 0) for (int k = 0; k < 26; k++) craters.Add(new Vector3(r.Next(w), r.Next(h), 3 + r.Next(13)));
            if (site == 1) for (int k = 0; k < 3; k++) craters.Add(new Vector3(r.Next(w), r.Next(h), 2 + r.Next(3)));
            var cracks = new System.Collections.Generic.List<Vector4>();
            if (site == 2) for (int k = 0; k < 9; k++) cracks.Add(new Vector4(r.Next(w), r.Next(h), (float)(r.NextDouble() * Mathf.PI), 30 + r.Next(70)));
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float n = (float)r.NextDouble();
                float tone = .55f + .12f * Mathf.Sin(x * .05f + y * .03f) + .1f * Mathf.Sin(x * .013f - y * .07f) + n * .12f;
                if (site == 1) tone = .62f + .05f * Mathf.Sin(x * .02f) + n * .08f;
                foreach (var c in craters)
                {
                    float d = new Vector2(x - c.x, y - c.y).magnitude;
                    if (d < c.z) tone *= .55f + .3f * (d / c.z) + ((x - c.x) > 0 ? .15f : 0f);
                    else if (d < c.z + 1.6f) tone *= 1.25f;
                }
                foreach (var c in cracks)
                {
                    Vector2 dir = new Vector2(Mathf.Cos(c.z), Mathf.Sin(c.z));
                    Vector2 p = new Vector2(x - c.x, y - c.y);
                    float along = Vector2.Dot(p, dir), side = Mathf.Abs(p.x * dir.y - p.y * dir.x + 2.5f * Mathf.Sin(along * .2f));
                    if (Mathf.Abs(along) < c.w * .5f && side < 1.1f) tone *= .3f;
                }
                if ((y & 1) == 0) tone *= .88f;   // scan lines
                tone = Mathf.Floor(Mathf.Clamp01(tone) * 14f) / 14f;
                px[y * w + x] = (Color32)new Color(.86f * tone, .58f * tone, .42f * tone, 1f);
            }
            return Frame(w, h, px);
        }

        private static Texture2D Frame(int w, int h, Color32[] px)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
            t.SetPixels32(px); t.Apply(false, true);
            return t;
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
