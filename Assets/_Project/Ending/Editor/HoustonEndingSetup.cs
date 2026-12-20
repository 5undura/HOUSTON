#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Houston.Ending;

namespace Houston.Ending.Editor
{
    public sealed class HoustonEndingSetup : EditorWindow
    {
        const string Folder = "Assets/_Project/Ending/Scenes";
        static readonly string[] Names = {"Ending_P1","Ending_P2","Ending_Credits"};
        Font font;
        Sprite logo;
        Sprite searchImage, missionImage, controlImage, extraCreditsImage;
        AudioClip music, breathing, connect, disconnect, click;
        SceneAsset mainMenu;
        Vector2 scroll;

        [MenuItem("HOUSTON/Ending/Setup Scenes")]
        public static void Open()
        {
            var window=GetWindow<HoustonEndingSetup>("HOUSTON Ending Setup");
            window.minSize=new Vector2(460,340);
            window.TryFindFont();
            window.Show();
        }

        void TryFindFont()
        {
            if (font!=null) return;
            foreach(var guid in AssetDatabase.FindAssets("Galmuri t:Font"))
            {
                font=AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(guid));
                if(font!=null) return;
            }
            foreach(var guid in AssetDatabase.FindAssets("갈무리 t:Font"))
            {
                font=AssetDatabase.LoadAssetAtPath<Font>(AssetDatabase.GUIDToAssetPath(guid));
                if(font!=null) return;
            }
        }

        void OnGUI()
        {
            scroll = EditorGUILayout.BeginScrollView(scroll);
            EditorGUILayout.LabelField("HOUSTON — Ending Scene Generator",EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Creates three independent scenes. Existing scene files are never overwritten by this tool. Assign a Korean TTF/OTF font (not a TMP asset) for reliable Korean text.",MessageType.Info);
            font=(Font)EditorGUILayout.ObjectField("Korean / Galmuri Font",font,typeof(Font),false);
            logo=(Sprite)EditorGUILayout.ObjectField("HOUSTON Logo (optional)",logo,typeof(Sprite),false);
            click=(AudioClip)EditorGUILayout.ObjectField("Enter Click (default bundled)",click,typeof(AudioClip),false);
            searchImage=(Sprite)EditorGUILayout.ObjectField("P1 Search Image (optional)",searchImage,typeof(Sprite),false);
            missionImage=(Sprite)EditorGUILayout.ObjectField("P1 Mission Image (optional)",missionImage,typeof(Sprite),false);
            controlImage=(Sprite)EditorGUILayout.ObjectField("P1 Control Image (optional)",controlImage,typeof(Sprite),false);
            extraCreditsImage=(Sprite)EditorGUILayout.ObjectField("Credits Image (optional)",extraCreditsImage,typeof(Sprite),false);
            music=(AudioClip)EditorGUILayout.ObjectField("Ending Music (optional)",music,typeof(AudioClip),false);
            breathing=(AudioClip)EditorGUILayout.ObjectField("P2 Breathing (optional)",breathing,typeof(AudioClip),false);
            connect=(AudioClip)EditorGUILayout.ObjectField("Radio Connect (optional)",connect,typeof(AudioClip),false);
            disconnect=(AudioClip)EditorGUILayout.ObjectField("Radio Disconnect (optional)",disconnect,typeof(AudioClip),false);
            mainMenu=(SceneAsset)EditorGUILayout.ObjectField("Main Menu Scene",mainMenu,typeof(SceneAsset),false);
            if(font==null) EditorGUILayout.HelpBox("A Korean OS font will be attempted if no imported font is assigned. Assign your Galmuri font for the intended pixel appearance.",MessageType.Warning);
            if(mainMenu==null) EditorGUILayout.HelpBox("Without a menu scene, the return button is disabled; Quit remains available.",MessageType.None);
            GUILayout.Space(10);
            using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if(GUILayout.Button("Generate Ending Scenes + Register in Build List",GUILayout.Height(38))) Generate();
                if(GUILayout.Button("Add Ending Entry to Selected GameObject"))
                {
                    var target=Selection.activeGameObject;
                    if(target==null) { EditorUtility.DisplayDialog("HOUSTON","Select a scene GameObject first.","OK"); EditorGUILayout.EndScrollView(); return; }
                    if(EditorUtility.IsPersistent(target)) { EditorUtility.DisplayDialog("HOUSTON","Select a scene instance, not a project asset.","OK");EditorGUILayout.EndScrollView();return; }
                    if(target.GetComponent<HoustonEndingEntry>()==null) Undo.AddComponent<HoustonEndingEntry>(target);
                    EditorGUIUtility.PingObject(target);
                }
            }
            EditorGUILayout.EndScrollView();
        }

        void Generate()
        {
            if(Names.Any(n=>AssetDatabase.LoadAssetAtPath<SceneAsset>(Folder+"/"+n+".unity")!=null))
            {
                if(!EditorUtility.DisplayDialog("Existing scenes","Existing ending scenes will be kept. Only missing scenes will be generated. Change existing settings in their controller Inspector.","Continue","Cancel")) return;
            }
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var previousSetup=EditorSceneManager.GetSceneManagerSetup();
            EnsureFolder(Folder);
            var paths=new List<string>();
            int created=0;
            try
            {
                for(int i=0;i<Names.Length;i++)
                {
                    string path=Folder+"/"+Names[i]+".unity";
                    paths.Add(path);
                    if(AssetDatabase.LoadAssetAtPath<SceneAsset>(path)!=null) continue;
                    var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                    var root=new GameObject("HOUSTON Ending Controller");
                    var controller=root.AddComponent<HoustonEndingController>();
                    controller.endingKind=(EndingKind)i;
                    controller.koreanFont=font;
                    controller.titleLogo=logo;
                    controller.enterClick=click;
                    controller.p1SearchImage=searchImage;
                    controller.p1MissionImage=missionImage;
                    controller.p1ControlImage=controlImage;
                    controller.creditsImage=extraCreditsImage;
                    controller.endingMusic=music;
                    controller.p2BreathingLoop=breathing;
                    controller.radioConnect=connect;
                    controller.radioDisconnect=disconnect;
                    controller.mainMenuSceneName=mainMenu!=null?mainMenu.name:"";
                    if(!EditorSceneManager.SaveScene(scene,path)) throw new InvalidOperationException("Could not save "+path);
                    created++;
                }
                if(mainMenu!=null)
                    paths.Add(AssetDatabase.GetAssetPath(mainMenu));
                Register(paths);
                AssetDatabase.SaveAssets();
            }
            catch(Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("HOUSTON","Generation stopped. Existing scenes were not overwritten. See Console for details.","OK");
                return;
            }
            finally
            {
                if(previousSetup.Length>0) EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
            }
            EditorUtility.DisplayDialog("HOUSTON","Created "+created+" scene(s). Existing ending scenes were preserved. Check the active Build Profile scene list if it uses an override.","OK");
        }

        static void EnsureFolder(string fullPath)
        {
            string[] segments=fullPath.Split('/');
            string current=segments[0];
            for(int i=1;i<segments.Length;i++)
            {
                string next=current+"/"+segments[i];
                if(!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current,segments[i]);
                current=next;
            }
        }

        static void Register(IEnumerable<string> paths)
        {
            var list=EditorBuildSettings.scenes.ToList();
            foreach(string path in paths.Distinct())
            {
                int i=list.FindIndex(s=>s.path==path);
                if(i<0) list.Add(new EditorBuildSettingsScene(path,true));
                else if(!list[i].enabled) list[i]=new EditorBuildSettingsScene(path,true);
            }
            EditorBuildSettings.scenes=list.ToArray();
        }
    }
}
#endif
