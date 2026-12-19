#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace Houston.OpeningV2
{
    public static class HoustonCinematicOpeningSetup
    {
        private const string Base = "Assets/_Project/OpeningV2";
        private const string ScenePath = "Assets/_Project/Scenes/HoustonOpeningV2.unity";
        private const string V1Path = "Assets/_Project/Scenes/HoustonOpening.unity";
        private static Font korean, titleFont;
        private static readonly Color Ink = new Color(.90f,.90f,.86f,1);
        private static readonly Color Muted = new Color(.73f,.75f,.73f,1);
        private static readonly Color Black = new Color(.012f,.015f,.016f,1);
        private static readonly Rect ScreenRect = new Rect(0,0,1920,1080);

        private sealed class Previous
        {
            public string pilot="",control="";
            public AudioClip click,ambience;
            public float clickVolume=.25f,ambienceVolume=.25f;
        }

        [MenuItem("Tools/HOUSTON/Create Cinematic Opening V2",false,1)]
        public static void CreateOpening()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            bool exists=AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)!=null;
            if(exists)
            {
                int choice=EditorUtility.DisplayDialogComplex("HOUSTON — Cinematic V2",
                    "V2 씬이 이미 있습니다. 기존 씬을 열거나 새 복사본을 생성할 수 있습니다.",
                    "기존 V2 열기","취소","새 복사본");
                if(choice==1)return;
                if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
                if(choice==0)
                {
                    EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);
                    SelectManager();return;
                }
            }
            else if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;

            korean=AssetDatabase.LoadAssetAtPath<Font>(Base+"/Fonts/HoustonUIKorean-Regular.otf");
            titleFont=AssetDatabase.LoadAssetAtPath<Font>(Base+"/Fonts/BebasNeue-Regular.ttf");
            if(korean==null||titleFont==null)
            {
                EditorUtility.DisplayDialog("HOUSTON V2","폰트 경로를 확인하세요. Assets/_Project/OpeningV2/Fonts 에 두 Font 파일이 있어야 합니다. 중첩 Assets 폴더가 없어야 합니다.","확인");
                return;
            }
            Texture2D titleArt=Art("Title"),briefArt=Art("Briefing"),roleArt=Art("RoleSplit"),readyArt=Art("Ready");
            if(titleArt==null||briefArt==null||roleArt==null||readyArt==null)
            {
                EditorUtility.DisplayDialog("HOUSTON V2","Assets/_Project/OpeningV2/Art 에 Title, Briefing, RoleSplit, Ready PNG가 모두 있어야 합니다.","확인");
                return;
            }

            Previous previous=ReadPrevious();
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            AssetDatabase.Refresh();
            string path=AssetDatabase.GenerateUniqueAssetPath(ScenePath);
            Scene scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);

            var cam=new GameObject("Main Camera",typeof(Camera),typeof(AudioListener));
            cam.tag="MainCamera";
            var camera=cam.GetComponent<Camera>();camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Black;camera.cullingMask=0;camera.orthographic=true;

            var events=new GameObject("EventSystem",typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            events.AddComponent<InputSystemUIInputModule>();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
            var canvas=new GameObject("Canvas",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));
            canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
            var scaler=canvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
            scaler.referenceResolution=new Vector2(1920,1080);
            var full=canvas.GetComponent<RectTransform>();
            var black=StretchObject(full,"BackgroundFill");
            var blackImage=black.gameObject.AddComponent<Image>();blackImage.color=Black;blackImage.raycastTarget=false;
            var stage=StretchObject(full,"Frame_16x9");
            var aspect=stage.gameObject.AddComponent<AspectRatioFitter>();
            aspect.aspectMode=AspectRatioFitter.AspectMode.FitInParent;aspect.aspectRatio=16f/9f;

            var m=new GameObject("OpeningManager",typeof(HoustonCinematicOpeningManager)).GetComponent<HoustonCinematicOpeningManager>();
            m.uiAudio=Audio(m.transform,"UI Audio");m.ambienceAudio=Audio(m.transform,"Ambience Audio");
            m.defaultTitle=titleArt;m.defaultBriefing=briefArt;m.defaultRoleSplit=roleArt;m.defaultReady=readyArt;
            m.clickClip=previous.click;m.ambienceClip=previous.ambience;
            m.clickVolume=previous.clickVolume;m.ambienceVolume=previous.ambienceVolume;
            var so=new SerializedObject(m);
            so.FindProperty("pilotScenePath").stringValue=previous.pilot;
            so.FindProperty("controlScenePath").stringValue=previous.control;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 01. Title: art occupies the whole frame. The blank left side carries the title.
            m.titlePanel=Group(stage,"TitlePanel");var t=(RectTransform)m.titlePanel.transform;
            m.titleImage=Raw(t,"Title Background",ScreenRect,titleArt);
            var wordmark=Label(t,"HOUSTON wordmark",R(150,275,1120,195),"H O U S T O N",164,Ink,TextAnchor.MiddleLeft,titleFont);
            wordmark.resizeTextMinSize=130;
            Label(t,"Tagline",R(163,470,1160,57),"당신의 목소리가 닿는 곳까지.",36,Muted);
            m.titleStart=TextButton(t,"Start",R(158,695,350,78),"임무 시작",43,true);
            m.titleQuit=TextButton(t,"Quit",R(158,781,220,66),"종료",34,false);
            m.titleSettings=TextButton(t,"Settings",R(158,855,220,66),"설정",34,false);
            m.titleSettings.gameObject.SetActive(false);

            // 02. Briefing: actual image of distant craft and radio dish, no container.
            m.briefingPanel=Group(stage,"BriefingPanel");var b=(RectTransform)m.briefingPanel.transform;
            m.briefingImage=Raw(b,"Briefing Background",ScreenRect,briefArt);
            Label(b,"Headline",R(140,194,1640,94),"서로 다른 공간, 하나의 임무.",58,Ink,TextAnchor.MiddleCenter);
            Label(b,"Briefing Line 1",R(130,305,1660,68),"HOUSTON은 두 사람이 각자의 PC에서 플레이하는 협동 게임입니다.",34,Muted,TextAnchor.MiddleCenter);
            Label(b,"Briefing Line 2",R(130,378,1660,68),"상대방과 정보를 공유하고 함께 문제를 해결하십시오.",36,Ink,TextAnchor.MiddleCenter);
            Label(b,"Briefing Line 3",R(130,452,1660,68),"서로의 화면은 되도록 보지 마십시오.",34,Muted,TextAnchor.MiddleCenter);
            m.briefingBack=TextButton(b,"Back",R(80,962,250,70),"이전",32,false);
            m.briefingNext=TextButton(b,"Next",R(1570,962,270,70),"다음",38,true,TextAnchor.MiddleRight);

            // 03. Roles: independently interactive halves. Shared source image uses two UV regions.
            m.rolePanel=Group(stage,"RoleSelectPanel");var r=(RectTransform)m.rolePanel.transform;
            m.pilotButton=RoleHalf(r,false,roleArt,"탐사 대원","P I L O T",out m.pilotImage);
            m.controlButton=RoleHalf(r,true,roleArt,"관제 대원","C O N T R O L",out m.controlImage);
            // Thin dark divider; not a container border.
            Box(r,"Split",R(958,0,4,1080),new Color(0,0,0,.8f));
            Label(r,"Headline",R(120,64,1680,82),"임무 위치를 선택하십시오.",53,Ink,TextAnchor.MiddleCenter);
            Label(r,"Rule",R(120,150,1680,55),"두 사람은 서로 다른 역할을 선택해야 합니다.",30,Muted,TextAnchor.MiddleCenter);
            m.rolesBack=TextButton(r,"Back",R(63,987,180,65),"이전",30,false);

            // 04. Ready: manual confirmation with no network assumptions.
            m.readyPanel=Group(stage,"ReadyPanel");var re=(RectTransform)m.readyPanel.transform;
            m.readyImage=Raw(re,"Ready Background",ScreenRect,readyArt);
            Label(re,"Heading",R(145,238,1420,96),"통신 상태를 확인하십시오.",61,Ink);
            m.chosenRoleText=Label(re,"Chosen Role",R(150,350,1120,57),"선택한 역할: 탐사 대원 / PILOT",35,Ink);
            m.partnerRoleText=Label(re,"Partner Role",R(150,413,1120,49),"상대 대원: 관제 대원 / CONTROL",29,Muted);
            m.roleConfirmed=Check(re,"Role Confirmation",R(150,505,1300,78),"서로 다른 역할을 선택했습니다.");
            m.voiceConfirmed=Check(re,"Voice Confirmation",R(150,597,1300,78),"서로 대화할 수 있으며 준비되었습니다.");
            m.errorText=Label(re,"Error",R(150,730,1510,70),"",29,new Color(.95f,.60f,.54f,1));
            m.launchButton=TextButton(re,"Launch",R(150,849,340,92),"임무 개시",49,true);
            m.readyBack=TextButton(re,"Back",R(550,855,300,82),"역할 다시 선택",33,false);
            m.launchButton.interactable=false;

            // Shared moving grain; click-through, only rendered during Play.
            m.grainOverlay=Raw(stage,"Animated Film Grain",ScreenRect,null);
            m.grainOverlay.color=Color.clear;
            foreach(var g in new[]{m.briefingPanel,m.rolePanel,m.readyPanel})
            { g.alpha=0;g.interactable=false;g.blocksRaycasts=false;g.gameObject.SetActive(false); }
            var fade=StretchObject(full,"FadeOverlay");
            var fadeImage=fade.gameObject.AddComponent<Image>();fadeImage.color=Color.black;fadeImage.raycastTarget=true;
            m.fadeOverlay=fade.gameObject.AddComponent<CanvasGroup>();
            m.fadeOverlay.alpha=0;m.fadeOverlay.blocksRaycasts=false;m.fadeOverlay.interactable=false;

            m.ApplyImages();
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene,path)){Debug.LogError("[HOUSTON V2] Scene save failed.");return;}
            Selection.activeGameObject=m.gameObject;
            EditorGUIUtility.PingObject(m.gameObject);
            Debug.Log("[HOUSTON V2] Created "+path+". Check scene destinations in the Inspector.");
        }

        [MenuItem("Tools/HOUSTON/Open Cinematic Opening V2",false,2)]
        private static void OpenV2()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)==null){CreateOpening();return;}
            if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {EditorSceneManager.OpenScene(ScenePath,OpenSceneMode.Single);SelectManager();}
        }
        private static void SelectManager()
        {
            var m=Object.FindFirstObjectByType<HoustonCinematicOpeningManager>();
            if(m!=null)Selection.activeGameObject=m.gameObject;
        }

        private static Previous ReadPrevious()
        {
            var data=new Previous();
            // Only the original opening scene is read; never migrate or save P1/P2 scenes.
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(V1Path)==null)return data;
            Scene old=SceneManager.GetSceneByPath(V1Path);
            bool openedHere=!old.IsValid()||!old.isLoaded;
            try
            {
                if(openedHere)old=EditorSceneManager.OpenScene(V1Path,OpenSceneMode.Additive);
                foreach(var root in old.GetRootGameObjects())
                foreach(var comp in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    if(comp==null||comp.GetType().FullName!="Houston.Opening.HoustonOpeningManager")continue;
                    var source=new SerializedObject(comp);
                    data.pilot=source.FindProperty("pilotScenePath")?.stringValue??"";
                    data.control=source.FindProperty("controlScenePath")?.stringValue??"";
                    data.click=source.FindProperty("clickClip")?.objectReferenceValue as AudioClip;
                    data.ambience=source.FindProperty("ambienceClip")?.objectReferenceValue as AudioClip;
                    data.clickVolume=source.FindProperty("clickVolume")?.floatValue??.25f;
                    data.ambienceVolume=source.FindProperty("ambienceVolume")?.floatValue??.25f;
                    return data;
                }
            }
            catch(System.Exception ex){Debug.LogWarning("[HOUSTON V2] Previous opening settings could not be read: "+ex.Message);}
            finally{if(openedHere&&old.IsValid()&&old.isLoaded)EditorSceneManager.CloseScene(old,true);}
            return data;
        }

        private static Texture2D Art(string name)
        {
            string path=Base+"/Art/"+name+".png";
            var ti=AssetImporter.GetAtPath(path) as TextureImporter;
            if(ti!=null&&(ti.textureType!=TextureImporterType.Default||ti.wrapMode!=TextureWrapMode.Clamp||ti.mipmapEnabled||ti.npotScale!=TextureImporterNPOTScale.None||
                ti.textureCompression!=TextureImporterCompression.Uncompressed||ti.maxTextureSize<2048))
            {
                ti.textureType=TextureImporterType.Default;
                ti.mipmapEnabled=false;ti.npotScale=TextureImporterNPOTScale.None;
                ti.textureCompression=TextureImporterCompression.Uncompressed;
                ti.maxTextureSize=2048;ti.wrapMode=TextureWrapMode.Clamp;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static AudioSource Audio(Transform parent,string name)
        {
            var a=new GameObject(name,typeof(AudioSource)).GetComponent<AudioSource>();
            a.transform.SetParent(parent,false);a.playOnAwake=false;return a;
        }

        private static Button RoleHalf(RectTransform parent,bool right,Texture texture,string text,string latin,out RawImage image)
        {
            var hit=Box(parent,right?"Control Role":"Pilot Role",R(right?960:0,0,960,1080),Color.clear);
            hit.raycastTarget=true;
            var half=hit.rectTransform;
            var btn=half.gameObject.AddComponent<Button>();
            image=RawLocal(half,"Role Image",new Rect(0,0,960,1080),960,1080,texture);
            image.uvRect=new Rect(right ? .5f : 0f,0,.5f,1);
            btn.targetGraphic=image;
            var colors=btn.colors;
            colors.normalColor=new Color(.76f,.76f,.76f,1);
            colors.highlightedColor=Color.white;colors.selectedColor=Color.white;
            colors.pressedColor=new Color(.92f,.96f,.91f,1);
            colors.disabledColor=new Color(.62f,.62f,.62f,1);
            colors.colorMultiplier=1;colors.fadeDuration=.32f;btn.colors=colors;
            LabelLocal(half,"Role Name",new Rect(90,810,780,97),960,1080,text,62,Ink,TextAnchor.MiddleCenter);
            LabelLocal(half,"Role English",new Rect(90,908,780,46),960,1080,latin,33,Muted,TextAnchor.MiddleCenter,titleFont);
            return btn;
        }

        private static Button TextButton(RectTransform parent,string name,Rect rect,string text,int size,bool primary,TextAnchor align=TextAnchor.MiddleLeft)
        {
            var bg=Box(parent,name,rect,Color.clear);bg.raycastTarget=true;
            var btn=bg.gameObject.AddComponent<Button>();
            var label=LabelLocal(bg.rectTransform,"Label",new Rect(0,0,rect.width,rect.height),rect.width,rect.height,text,size,Color.white,align);
            btn.targetGraphic=label;
            var colors=btn.colors;
            colors.normalColor=primary?Ink:Muted;
            colors.highlightedColor=Color.white;colors.selectedColor=Color.white;
            colors.pressedColor=new Color(.56f,.70f,.62f,1);
            colors.disabledColor=new Color(.35f,.37f,.36f,1);
            colors.colorMultiplier=1;colors.fadeDuration=.16f;btn.colors=colors;
            return btn;
        }

        private static Toggle Check(RectTransform parent,string name,Rect rect,string text)
        {
            var hit=Box(parent,name,rect,Color.clear);hit.raycastTarget=true;
            var toggle=hit.gameObject.AddComponent<Toggle>();
            var pair=hit.rectTransform;
            var outline=BoxLocal(pair,"Outline",new Rect(0,18,42,42),rect.width,rect.height,Ink);
            BoxLocal(outline.rectTransform,"Inside",new Rect(2,2,38,38),42,42,Black);
            var mark=BoxLocal(outline.rectTransform,"Mark",new Rect(8,8,26,26),42,42,Ink);
            LabelLocal(pair,"Label",new Rect(70,0,rect.width-70,rect.height),rect.width,rect.height,text,37,Ink,TextAnchor.MiddleLeft);
            toggle.targetGraphic=outline;toggle.graphic=mark;toggle.isOn=false;
            var colors=toggle.colors;colors.normalColor=Color.white;colors.highlightedColor=Color.white;
            colors.selectedColor=new Color(.8f,.9f,.85f,1);colors.pressedColor=Muted;
            colors.fadeDuration=.12f;toggle.colors=colors;
            return toggle;
        }
        private static Rect R(float x,float y,float w,float h)=>new Rect(x,y,w,h);
        private static RectTransform StretchObject(RectTransform parent,string name)
        {
            var tr=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            tr.SetParent(parent,false);tr.anchorMin=Vector2.zero;tr.anchorMax=Vector2.one;
            tr.offsetMin=tr.offsetMax=Vector2.zero;return tr;
        }
        private static RectTransform Place(RectTransform parent,string name,Rect rect,float w=1920,float h=1080)
        {
            var tr=new GameObject(name,typeof(RectTransform)).GetComponent<RectTransform>();
            tr.SetParent(parent,false);
            tr.anchorMin=new Vector2(rect.x/w,1f-(rect.y+rect.height)/h);
            tr.anchorMax=new Vector2((rect.x+rect.width)/w,1f-rect.y/h);
            tr.offsetMin=tr.offsetMax=Vector2.zero;return tr;
        }
        private static CanvasGroup Group(RectTransform parent,string name)=>StretchObject(parent,name).gameObject.AddComponent<CanvasGroup>();
        private static Image Box(RectTransform parent,string name,Rect rect,Color color)=>BoxLocal(parent,name,rect,1920,1080,color);
        private static Image BoxLocal(RectTransform parent,string name,Rect rect,float w,float h,Color color)
        {
            var image=Place(parent,name,rect,w,h).gameObject.AddComponent<Image>();
            image.color=color;image.raycastTarget=false;return image;
        }
        private static RawImage Raw(RectTransform parent,string name,Rect rect,Texture texture)=>RawLocal(parent,name,rect,1920,1080,texture);
        private static RawImage RawLocal(RectTransform parent,string name,Rect rect,float w,float h,Texture texture)
        {
            var im=Place(parent,name,rect,w,h).gameObject.AddComponent<RawImage>();
            im.texture=texture;im.raycastTarget=false;return im;
        }
        private static Text Label(RectTransform parent,string name,Rect rect,string text,int size,Color color,
            TextAnchor align=TextAnchor.MiddleLeft,Font custom=null)
            =>LabelLocal(parent,name,rect,1920,1080,text,size,color,align,custom);
        private static Text LabelLocal(RectTransform parent,string name,Rect rect,float w,float h,string text,int size,Color color,TextAnchor align,Font custom=null)
        {
            var txt=Place(parent,name,rect,w,h).gameObject.AddComponent<Text>();
            txt.font=custom!=null?custom:korean;txt.text=text;txt.fontSize=size;txt.color=color;
            txt.alignment=align;txt.raycastTarget=false;
            txt.resizeTextForBestFit=true;txt.resizeTextMinSize=Mathf.Max(16,size-10);txt.resizeTextMaxSize=size;
            txt.horizontalOverflow=HorizontalWrapMode.Wrap;txt.verticalOverflow=VerticalWrapMode.Truncate;
            var shadow=txt.gameObject.AddComponent<Shadow>();shadow.effectColor=new Color(0,0,0,.80f);
            shadow.effectDistance=new Vector2(1,-2);return txt;
        }
    }

    [CustomEditor(typeof(HoustonCinematicOpeningManager))]
    public sealed class HoustonCinematicOpeningInspector : Editor
    {
        private bool advanced, references;
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var m=(HoustonCinematicOpeningManager)target;
            EditorGUILayout.HelpBox("Cinematic Opening V2 — v1 씬과 별도로 생성됩니다. 기존 v1에 연결되어 있던 P1/P2 씬을 가져옵니다. 아래 두 필드를 확인하세요.",MessageType.Info);
            SceneField("pilotScenePath","P1 / 탐사선 Scene");SceneField("controlScenePath","P2 / 관제실 Scene");
            bool changed=serializedObject.ApplyModifiedProperties();
            using(new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                if(GUILayout.Button("Add Opening + P1/P2 to Build Scene List"))Add(m,false);
                if(GUILayout.Button("Set V2 Opening as First Build Scene")&&EditorUtility.DisplayDialog("Build Scene List","V2를 첫 번째 빌드 씬으로 배치할까요? 기존 씬은 보존됩니다.","배치","취소"))Add(m,true);
                if(GUILayout.Button("Validate Scene Connections"))Validate(m);
            }
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("배경 이미지 교체 (선택)",EditorStyles.boldLabel);
            serializedObject.Update();
            Draw("titleOverride","타이틀 배경");Draw("briefingOverride","설명 배경");
            Draw("pilotPreview","P1 실제 화면 이미지");Draw("controlPreview","P2 실제 화면 이미지");Draw("readyOverride","통신 확인 배경");
            advanced=EditorGUILayout.Foldout(advanced,"효과음 / 필름 그레인 / 화면 전환",true);
            if(advanced)
            {
                Draw("grainStrength","움직이는 그레인 강도");Draw("grainFps","그레인 변화 속도");
                Draw("clickClip","클릭음");Draw("transitionClip","전환 무전음");Draw("ambienceClip","배경음");
                Draw("clickVolume","클릭 볼륨");Draw("transitionVolume","전환 볼륨");Draw("ambienceVolume","배경 볼륨");
                Draw("useDefaultClick","기본 클릭음 사용");Draw("useDefaultTransition","기본 전환음 사용");
                Draw("panelFadeSeconds","패널 페이드 시간");Draw("sceneFadeSeconds","씬 암전 시간");
                Draw("optionalSettingsPanel","기존 설정 Panel (선택)");
            }
            references=EditorGUILayout.Foldout(references,"자동 연결된 UI",true);
            if(references)DrawPropertiesExcluding(serializedObject,"m_Script","pilotScenePath","controlScenePath","titleOverride","briefingOverride","pilotPreview","controlPreview","readyOverride","clickClip","transitionClip","ambienceClip","clickVolume","transitionVolume","ambienceVolume","useDefaultClick","useDefaultTransition","panelFadeSeconds","sceneFadeSeconds","optionalSettingsPanel","grainStrength","grainFps");
            changed|=serializedObject.ApplyModifiedProperties();
            if(changed&&!EditorApplication.isPlaying)
            {
                var images=new Object[]{m.titleImage,m.briefingImage,m.pilotImage,m.controlImage,m.readyImage}.Where(o=>o!=null).ToArray();
                if(images.Length>0)Undo.RecordObjects(images,"Update Opening Art");
                m.ApplyImages();
                foreach(var i in images)EditorUtility.SetDirty(i);
                EditorUtility.SetDirty(m);EditorSceneManager.MarkSceneDirty(m.gameObject.scene);
            }
            EditorGUILayout.Space();EditorGUILayout.LabelField("편집 모드 화면 미리보기",EditorStyles.boldLabel);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                EditorGUILayout.BeginHorizontal();
                if(GUILayout.Button("Title"))Preview(m,0);
                if(GUILayout.Button("Briefing"))Preview(m,1);
                if(GUILayout.Button("Roles"))Preview(m,2);
                if(GUILayout.Button("Ready"))Preview(m,3);
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.HelpBox("게임 시작 시 항상 타이틀 화면부터 표시됩니다. Unity 6의 활성 Build Profile에 별도 씬 목록이 있다면 그 목록도 확인하세요. Ctrl+S로 저장.",MessageType.None);
        }

        private void Draw(string name,string label)=>EditorGUILayout.PropertyField(serializedObject.FindProperty(name),new GUIContent(label),true);
        private void SceneField(string name,string label)
        {
            var p=serializedObject.FindProperty(name);
            var scene=AssetDatabase.LoadAssetAtPath<SceneAsset>(p.stringValue);
            EditorGUI.BeginChangeCheck();
            var next=(SceneAsset)EditorGUILayout.ObjectField(label,scene,typeof(SceneAsset),false);
            if(EditorGUI.EndChangeCheck())p.stringValue=next==null?"":AssetDatabase.GetAssetPath(next);
        }
        private void Add(HoustonCinematicOpeningManager m,bool first)
        {
            var opening=m.gameObject.scene.path;
            if(string.IsNullOrEmpty(opening)){Debug.LogWarning("[HOUSTON V2] Save the scene first.");return;}
            var scenes=EditorBuildSettings.scenes.ToList();
            foreach(string p in new[]{opening,serializedObject.FindProperty("pilotScenePath").stringValue,serializedObject.FindProperty("controlScenePath").stringValue}
                .Where(p=>!string.IsNullOrWhiteSpace(p)&&AssetDatabase.LoadAssetAtPath<SceneAsset>(p)!=null).Distinct())
            {
                int i=scenes.FindIndex(s=>s.path==p);
                if(i<0)scenes.Add(new EditorBuildSettingsScene(p,true));
                else if(!scenes[i].enabled)scenes[i]=new EditorBuildSettingsScene(p,true);
            }
            if(first){scenes.RemoveAll(s=>s.path==opening);scenes.Insert(0,new EditorBuildSettingsScene(opening,true));}
            EditorBuildSettings.scenes=scenes.ToArray();Validate(m);
        }
        private void Validate(HoustonCinematicOpeningManager m)
        {
            string open=m.gameObject.scene.path,p=serializedObject.FindProperty("pilotScenePath").stringValue,c=serializedObject.FindProperty("controlScenePath").stringValue;
            string issues="";
            if(p==c&&!string.IsNullOrEmpty(p))issues+="P1/P2가 동일한 씬을 가리킵니다.\n";
            foreach(var entry in new[]{new{Label="Opening V2",Path=open},new{Label="P1",Path=p},new{Label="P2",Path=c}})
            {
                if(string.IsNullOrEmpty(entry.Path)||AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.Path)==null)
                    issues+=entry.Label+": 씬 연결이 없습니다.\n";
                else if(entry.Label!="Opening V2"&&entry.Path==open)issues+=entry.Label+": 오프닝 자체는 연결할 수 없습니다.\n";
                else if(!EditorBuildSettings.scenes.Any(s=>s.path==entry.Path&&s.enabled))issues+=entry.Label+": Build Scene List에 활성화되지 않았습니다.\n";
            }
            EditorUtility.DisplayDialog("HOUSTON V2",issues.Length==0?"기본 씬 목록의 연결이 정상입니다. Play Mode 및 활성 Build Profile도 확인하세요.":issues,"확인");
        }
        private static void Preview(HoustonCinematicOpeningManager m,int page)
        {
            var groups=new[]{m.titlePanel,m.briefingPanel,m.rolePanel,m.readyPanel};
            for(int i=0;i<groups.Length;i++)
            {
                var g=groups[i];if(g==null)continue;
                Undo.RecordObjects(new Object[]{g,g.gameObject},"Preview Cinematic Panel");
                g.gameObject.SetActive(i==page);g.alpha=i==page?1f:0f;
                g.interactable=g.blocksRaycasts=i==page;EditorUtility.SetDirty(g);
            }
            EditorSceneManager.MarkSceneDirty(m.gameObject.scene);
            SceneView.RepaintAll();
        }
    }
}
#endif
