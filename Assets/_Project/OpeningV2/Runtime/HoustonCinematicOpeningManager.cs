using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace Houston.OpeningV2
{
    [DisallowMultipleComponent]
    public sealed class HoustonCinematicOpeningManager : MonoBehaviour
    {
        public enum Role { None = 0, Pilot = 1, Control = 2 }
        public static Role SelectedRole { get; private set; }

        [Header("Scenes (use the Inspector scene fields)")]
        [SerializeField] private string pilotScenePath;
        [SerializeField] private string controlScenePath;

        [Header("Optional image overrides")]
        public Texture titleOverride, briefingOverride, readyOverride;
        public Texture pilotPreview;
        public Texture controlPreview;
        [Header("Optional audio")]
        public AudioClip clickClip;
        public AudioClip transitionClip;
        [Range(0f, 1f)] public float transitionVolume = .16f;
        public bool useDefaultTransition = true;
        public AudioClip ambienceClip;
        [Range(0f, 1f)] public float clickVolume = .25f;
        [Range(0f, 1f)] public float ambienceVolume = .25f;
        public bool useDefaultClick = true;

        [Header("Transition")]
        [Range(0f, 1f)] public float panelFadeSeconds = .30f;
        [Range(0f, 2f)] public float sceneFadeSeconds = .8f;
        public GameObject optionalSettingsPanel;

        [Header("Generated UI references")]
        public CanvasGroup titlePanel, briefingPanel, rolePanel, readyPanel, fadeOverlay;
        public Button titleStart, titleQuit, titleSettings, briefingBack, briefingNext;
        public Button rolesBack, pilotButton, controlButton, readyBack, launchButton;
        public Toggle roleConfirmed, voiceConfirmed;
        public Text chosenRoleText, partnerRoleText, errorText;
        public RawImage titleImage, briefingImage, readyImage, pilotImage, controlImage, grainOverlay;
        public Texture defaultTitle, defaultBriefing, defaultReady, defaultRoleSplit;
        [Header("Film grain (subtle and optional)")]
        [Range(0f,.16f)] public float grainStrength=.065f;
        [Range(1f,24f)] public float grainFps=12f;
        public AudioSource uiAudio, ambienceAudio;

        private CanvasGroup[] panels;
        private Button[] initialButtons;
        private int page;
        private bool busy;
        private AudioClip generatedClick, generatedTransition;
        private Texture2D grainTexture;
        private System.Random grainRandom;
        private float grainCountdown;

        private void Awake()
        {
            SelectedRole = Role.None;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            panels = new[] { titlePanel, briefingPanel, rolePanel, readyPanel };
            initialButtons = new[] { titleStart, briefingNext, pilotButton, readyBack };
            foreach (CanvasGroup panel in panels)
            {
                if (panel == null)
                {
                    Debug.LogError("[HOUSTON] Opening UI is incomplete. Recreate the opening scene.", this);
                    enabled = false;
                    return;
                }
            }
            if (fadeOverlay == null || roleConfirmed == null || voiceConfirmed == null ||
                launchButton == null || chosenRoleText == null || partnerRoleText == null || errorText == null)
            {
                Debug.LogError("[HOUSTON] Required opening references are missing.", this);
                enabled = false;
                return;
            }

#if ENABLE_INPUT_SYSTEM
            var inputModule = FindFirstObjectByType<InputSystemUIInputModule>();
            if (inputModule != null && inputModule.actionsAsset == null)
                inputModule.AssignDefaultActions();
#endif
            ApplyImages();
            if (optionalSettingsPanel != null) optionalSettingsPanel.SetActive(false);
            if (titleSettings != null)
                titleSettings.gameObject.SetActive(optionalSettingsPanel != null);

            Wire(titleStart, () => Go(1));
            Wire(briefingBack, () => Go(0));
            Wire(briefingNext, () => Go(2));
            Wire(rolesBack, () => Go(1));
            Wire(pilotButton, () => Choose(Role.Pilot));
            Wire(controlButton, () => Choose(Role.Control));
            Wire(readyBack, () => Go(2));
            Wire(launchButton, Launch);
            Wire(titleQuit, Quit);
            Wire(titleSettings, OpenSettings);
            roleConfirmed.onValueChanged.AddListener(_ => UpdateReady());
            voiceConfirmed.onValueChanged.AddListener(_ => UpdateReady());

            for (int i = 0; i < panels.Length; i++)
                SetPanel(panels[i], i == 0, i == 0 ? 1f : 0f);
            fadeOverlay.gameObject.SetActive(true);
            fadeOverlay.alpha = 0;
            fadeOverlay.blocksRaycasts = false;
            if (uiAudio != null && useDefaultClick && clickClip == null)
                generatedClick = CreateDefaultClick();
            if (uiAudio != null && useDefaultTransition && transitionClip == null)
                generatedTransition = CreateRadioTransition();
            InitGrain();
            if (ambienceAudio != null && ambienceClip != null)
            {
                ambienceAudio.clip = ambienceClip;
                ambienceAudio.loop = true;
                ambienceAudio.volume = ambienceVolume;
                ambienceAudio.Play();
            }
            UpdateReady();
        }

        private void Start()
        {
            if (EventSystem.current != null && titleStart != null)
                EventSystem.current.SetSelectedGameObject(titleStart.gameObject);
        }

        private void InitGrain()
        {
            if (grainOverlay == null) return;
            grainRandom=new System.Random(731);
            grainTexture=new Texture2D(128,128,TextureFormat.RGBA32,false);
            grainTexture.name="HOUSTON Animated Film Grain";
            grainTexture.wrapMode=TextureWrapMode.Repeat;
            grainTexture.filterMode=FilterMode.Point;
            var pixels=new Color32[128*128];
            for(int i=0;i<pixels.Length;i++)
            {
                byte v=(byte)(grainRandom.Next(2)==0?0:255);
                pixels[i]=new Color32(v,v,v,(byte)grainRandom.Next(45,145));
            }
            grainTexture.SetPixels32(pixels);
            grainTexture.Apply(false,true);
            grainOverlay.texture=grainTexture;
            grainOverlay.color=new Color(1,1,1,grainStrength);
            grainOverlay.raycastTarget=false;
        }

        private void Update()
        {
            if(grainTexture==null || grainOverlay==null || grainRandom==null) return;
            grainOverlay.color=new Color(1,1,1,grainStrength);
            grainCountdown-=Time.unscaledDeltaTime;
            if(grainCountdown<=0f)
            {
                grainCountdown=1f/Mathf.Max(1f,grainFps);
                grainOverlay.uvRect=new Rect((float)grainRandom.NextDouble(),(float)grainRandom.NextDouble(),16f,9f);
            }
        }

        private void Wire(Button button, UnityEngine.Events.UnityAction action)
        {
            if (button == null) return;
            button.onClick.AddListener(() =>
            {
                if (busy) return;
                PlayClick();
                action.Invoke();
            });
        }

        private void SetPanel(CanvasGroup group, bool active, float alpha)
        {
            group.gameObject.SetActive(active);
            group.alpha = alpha;
            group.interactable = active && !busy;
            group.blocksRaycasts = active && !busy;
        }

        private void Go(int next)
        {
            if (busy || next == page || next < 0 || next >= panels.Length) return;
            if (next == 3 && SelectedRole == Role.None) return;
            if (next == 2)
            {
                roleConfirmed.SetIsOnWithoutNotify(false);
                voiceConfirmed.SetIsOnWithoutNotify(false);
                SelectedRole = Role.None;
                errorText.text = "";
                UpdateReady();
            }
            StartCoroutine(ChangePanel(next));
        }

        private void Choose(Role role)
        {
            SelectedRole = role;
            chosenRoleText.text = role == Role.Pilot ? "선택한 역할: 탐사 대원 / PILOT" : "선택한 역할: 관제 대원 / CONTROL";
            partnerRoleText.text = role == Role.Pilot ? "상대 대원: 관제 대원 / CONTROL" : "상대 대원: 탐사 대원 / PILOT";
            roleConfirmed.SetIsOnWithoutNotify(false);
            voiceConfirmed.SetIsOnWithoutNotify(false);
            errorText.text = "";
            UpdateReady();
            Go(3);
        }

        private IEnumerator ChangePanel(int next)
        {
            busy = true;
            PlayTransition();
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            CanvasGroup old = panels[page];
            old.interactable = old.blocksRaycasts = false;
            fadeOverlay.blocksRaycasts = true;
            yield return Fade(old, old.alpha, 0f, panelFadeSeconds);
            SetPanel(old, false, 0f);
            page = next;
            CanvasGroup target = panels[page];
            SetPanel(target, true, 0f);
            yield return Fade(target, 0f, 1f, panelFadeSeconds);
            busy = false;
            target.interactable = target.blocksRaycasts = true;
            fadeOverlay.blocksRaycasts = false;
            if (EventSystem.current != null && initialButtons[page] != null)
                EventSystem.current.SetSelectedGameObject(initialButtons[page].gameObject);
        }

        private static IEnumerator Fade(CanvasGroup group, float from, float to, float duration)
        {
            group.alpha = from;
            if (duration > 0f)
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    group.alpha = Mathf.Lerp(from, to, Mathf.Clamp01(elapsed / duration));
                    yield return null;
                }
            }
            group.alpha = to;
        }

        private void UpdateReady()
        {
            launchButton.interactable = roleConfirmed.isOn && voiceConfirmed.isOn && SelectedRole != Role.None;
        }

        private void Launch()
        {
            if (!roleConfirmed.isOn || !voiceConfirmed.isOn || SelectedRole == Role.None) return;
            string path = SelectedRole == Role.Pilot ? pilotScenePath : controlScenePath;
            int index = string.IsNullOrWhiteSpace(path) ? -1 : SceneUtility.GetBuildIndexByScenePath(path);
            if (index < 0 || path == gameObject.scene.path)
            {
                errorText.text = "연결할 씬을 확인하십시오. (Scene / Build Settings)";
                Debug.LogWarning("[HOUSTON] Assign a valid destination and add it to the active scene list: " + path, this);
                return;
            }
            StartCoroutine(LoadDestination(index));
        }

        private IEnumerator LoadDestination(int buildIndex)
        {
            busy = true;
            PlayTransition();
            panels[page].interactable = panels[page].blocksRaycasts = false;
            fadeOverlay.blocksRaycasts = true;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
            yield return Fade(fadeOverlay, 0, 1, sceneFadeSeconds);
            Time.timeScale = 1f;
            AsyncOperation op = null;
            try { op = SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single); }
            catch (System.Exception ex) { Debug.LogException(ex, this); }
            if (op != null) yield break;
            errorText.text = "씬을 시작하지 못했습니다. 연결 설정을 확인하십시오.";
            yield return Fade(fadeOverlay, 1, 0, sceneFadeSeconds);
            busy = false;
            fadeOverlay.blocksRaycasts = false;
            panels[page].interactable = panels[page].blocksRaycasts = true;
            if (EventSystem.current != null && launchButton != null)
                EventSystem.current.SetSelectedGameObject(launchButton.gameObject);
        }

        public void OpenSettings()
        {
            if (optionalSettingsPanel == null || busy) return;
            titlePanel.interactable = titlePanel.blocksRaycasts = false;
            optionalSettingsPanel.SetActive(true);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        }

        // Connect the existing settings UI's close button to this method if used.
        public void CloseSettings()
        {
            if (optionalSettingsPanel == null) return;
            optionalSettingsPanel.SetActive(false);
            if (page == 0 && !busy)
            {
                titlePanel.interactable = titlePanel.blocksRaycasts = true;
                if (EventSystem.current != null && titleSettings != null)
                    EventSystem.current.SetSelectedGameObject(titleSettings.gameObject);
            }
        }

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        public void ApplyImages()
        {
            ApplyImage(titleImage, titleOverride != null ? titleOverride : defaultTitle,16f/9f);
            ApplyImage(briefingImage, briefingOverride != null ? briefingOverride : defaultBriefing,16f/9f);
            ApplyImage(readyImage, readyOverride != null ? readyOverride : defaultReady,16f/9f);
            if(pilotPreview!=null) ApplyImage(pilotImage,pilotPreview,8f/9f);
            else ApplyRoleHalf(pilotImage,defaultRoleSplit,false);
            if(controlPreview!=null) ApplyImage(controlImage,controlPreview,8f/9f);
            else ApplyRoleHalf(controlImage,defaultRoleSplit,true);
        }

        private static void ApplyRoleHalf(RawImage image,Texture texture,bool right)
        {
            if(image==null||texture==null) return;
            image.texture=texture;
            image.uvRect=new Rect(right ? .5f : 0f,0f,.5f,1f);
        }

        private static void ApplyImage(RawImage image, Texture texture, float targetAspect)
        {
            if (image == null || texture == null || texture.height <= 0) return;
            image.texture = texture;
            float sourceAspect = (float)texture.width / texture.height;
            float w = Mathf.Min(1f, targetAspect / sourceAspect);
            float h = Mathf.Min(1f, sourceAspect / targetAspect);
            image.uvRect = new Rect((1f-w)/2f, (1f-h)/2f, w, h);
        }

        private void PlayTransition()
        {
            AudioClip clip=transitionClip!=null?transitionClip:generatedTransition;
            if(uiAudio!=null&&clip!=null) uiAudio.PlayOneShot(clip,transitionVolume);
        }

        private static AudioClip CreateRadioTransition()
        {
            const int rate=22050,length=4410;
            var samples=new float[length];
            var random=new System.Random(819);
            float low=0;
            for(int i=0;i<length;i++)
            {
                float t=i/(float)rate;
                float white=(float)(random.NextDouble()*2-1);
                low=.76f*low+.24f*white;
                float envelope=Mathf.Min(1,t/.016f)*Mathf.Exp(-t*19f);
                samples[i]=envelope*(.20f*(white-low)+.12f*Mathf.Sin(2f*Mathf.PI*(510f*t+180f*t*t)));
            }
            var clip=AudioClip.Create("HOUSTON_Radio_Switch",length,1,rate,false);
            clip.SetData(samples,0);
            return clip;
        }

        private void PlayClick()
        {
            AudioClip clip = clickClip != null ? clickClip : generatedClick;
            if (uiAudio != null && clip != null) uiAudio.PlayOneShot(clip, clickVolume);
        }

        private static AudioClip CreateDefaultClick()
        {
            const int rate = 22050, length = 1764;
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float t = (float)i / rate;
                float envelope = Mathf.Min(1f, t / .004f) * Mathf.Exp(-t * 55f);
                samples[i] = .38f * envelope * Mathf.Sin(2f * Mathf.PI * 620f * t);
            }
            var clip = AudioClip.Create("HOUSTON_UI_click", length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        private void OnDestroy()
        {
            if (generatedClick != null) Destroy(generatedClick);
            if (generatedTransition != null) Destroy(generatedTransition);
            if (grainTexture != null) Destroy(grainTexture);
        }
    }
}
