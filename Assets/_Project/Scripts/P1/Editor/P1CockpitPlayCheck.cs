using System;
using System.Linq;
using System.Collections.Generic;
using Houston.P1;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.EventSystems;
using Object = UnityEngine.Object;

namespace Houston.P1.EditorTests
{
    [InitializeOnLoad]
    public static class P1CockpitPlayCheck
    {
        const string Active = "Houston.P1.PlayCheck";
        const string Scene = "Assets/_Project/Scenes/P1_Cockpit.unity";
        static int step, moves, run;
        static double deadline;
        static P1Mission mission;
        static P1StationDisplay display;

        static P1CockpitPlayCheck()
        {
            EditorApplication.update += Update;
            EditorApplication.playModeStateChanged += mode =>
            {
                if(mode==PlayModeStateChange.EnteredEditMode) SessionState.SetBool(Active,false);
            };
        }

        [MenuItem("HOUSTON/P1/Run cockpit play check")]
        public static void Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Scene);
            step=moves=run=0;
            deadline=0;
            SessionState.SetBool(Active,true);
            EditorApplication.EnterPlaymode();
        }
        static void Check(bool ok,string hint)
        {
            if(!ok) throw new InvalidOperationException(hint);
        }
        static void Press(string name)
        {
            var obj=Object.FindObjectsByType<P1WorldButton>().Single(x=>x.name==name);
            Check(obj.TryGetComponent<Collider>(out _),name+" collider");obj.Press();
        }
        static void View(int i)
        {
            display.pilot.rotation=display.views[i].rotation;
            display.SendMessage("LateUpdate");
            Check(display.pages[i].activeInHierarchy,"station "+i);
        }
        static void CheckWreckButtonReachable()
        {
            var button=Object.FindObjectsByType<P1WorldButton>().Single(b=>b.name=="Button_Shoot");
            var cam=display.pilot.GetComponent<Camera>();
            var pointer=cam.WorldToScreenPoint(button.GetComponent<Collider>().bounds.center);
            Check(pointer.z>0 && cam.pixelRect.Contains((Vector2)pointer),"capture button in camera view");
            var hits=new List<RaycastResult>();
            Canvas.ForceUpdateCanvases();
            EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=pointer},hits);
            Check(hits.Count==0 || !(hits[0].module is GraphicRaycaster),"capture button covered by UI");
            Check(Physics.Raycast(cam.ScreenPointToRay(pointer),out var hit,8f,Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && hit.collider.GetComponentInParent<P1WorldButton>()==button,"capture button picking");
        }
        static void Click(int station,string name)
        {
            View(station);
            var b=display.pages[station].GetComponentsInChildren<Button>().Single(x=>x.name==name);
            Check(b.interactable,name+" enabled");b.onClick.Invoke();
        }
        static void Enter(string text)
        {
            View(2);
            var field=display.pages[2].GetComponentInChildren<TMP_InputField>();
            Check(field.interactable,"input enabled");field.text=text;Press("Key_Enter");
        }
        static void NextEnding(P1Ending expected)
        {
            Check(mission.State.Ending==expected,expected.ToString());
            display.SendMessage("LateUpdate");Check(display.pages[5].activeInHierarchy,"ending screen");
            Debug.Log("P1 ending verified: "+expected);
            if(++run==3)
            {
                Debug.Log("P1 COCKPIT PLAY CHECK PASSED: SEQ01-07 / ENDINGS 01, 02, 03");
                Finish(true);
                return;
            }
            EditorSceneManager.LoadSceneInPlayMode(Scene,new LoadSceneParameters(LoadSceneMode.Single));
            step=moves=0;
        }
        static void Finish(bool ok)
        {
            SessionState.SetBool(Active,false);
            if(Application.isBatchMode) EditorApplication.Exit(ok?0:2);
            else EditorApplication.ExitPlaymode();
        }
        static void Update()
        {
            if(!SessionState.GetBool(Active,false) || !EditorApplication.isPlaying || !Application.isPlaying) return;
            if(EditorApplication.isPaused) EditorApplication.isPaused=false;
            EditorApplication.QueuePlayerLoopUpdate();
            try
            {
                if(step==0)
                {
                    if(deadline==0) deadline=EditorApplication.timeSinceStartup+100;
                    Check(EditorApplication.timeSinceStartup<deadline,"P1 scene failed to initialize");
                    mission=Object.FindFirstObjectByType<P1Mission>();display=Object.FindFirstObjectByType<P1StationDisplay>();
                    if(mission==null || mission.State==null || Time.frameCount<2)return;
                    deadline=EditorApplication.timeSinceStartup+100;
                    var original=Object.FindFirstObjectByType<P1ExternalCamera>();
                    var input=Object.FindFirstObjectByType<P1LocationConfirm>();
                    var field=(TMP_InputField)new SerializedObject(input).FindProperty("sectorInput").objectReferenceValue;
                    var screen=(RawImage)new SerializedObject(original).FindProperty("photoDisplay").objectReferenceValue;
                    CheckWreckButtonReachable();
                    field.text="C-2";input.Submit();Check(!input.HasConfirmedPosition,"photo gate");
                    Press("Button_Up");Press("Button_Shoot");Check(original.HasTakenPhoto && screen.texture.name=="T_P1_WreckObservation_02","HX-12");
                    Press("Button_Delete");Check(!screen.enabled,"delete");Press("Button_Shoot");
                    field.text="A-2";input.Submit();Check(!input.HasConfirmedPosition,"2051 coordinate rejected");
                    field.text="C-2";input.Submit();Check(input.HasConfirmedPosition,"2071 fix");
                    step++;return;
                }
                var s=mission.State;
                Check(EditorApplication.timeSinceStartup<deadline,"timeout step "+step+" "+s.Stage+" "+s.Message);
                if(s.Moving)return;
                switch(step)
                {
                    case 1:
                        if(s.Stage==P1Stage.Location)return;
                        if(run==2)
                        {
                            Click(2,"SIGNAL LOST?");Click(2,"CANCEL");
                            Check(s.Ending==P1Ending.None,"cancel report");
                            Click(2,"SIGNAL LOST?");Click(2,"END MISSION");
                            NextEnding(P1Ending.ContactLost);return;
                        }
                        // 노션 SEQ02: 초록 파워 버튼 → 파랑 3, 노랑 1, 빨강 2, 주황 5
                        Press("Terminal_L_02");Press("Terminal_3");Check(s.Wire(1)==1,"power gate");
                        Press("Button_Power");Check(s.PanelPowered,"panel power");
                        Press("Terminal_L_02");Press("Terminal_3");Press("Terminal_L_03");Press("Terminal_1");
                        Press("Terminal_L_01");Press("Terminal_2");Press("Terminal_L_04");Press("Terminal_5");
                        Check(s.Stage==P1Stage.FlightToA,"R-3 wiring");break;
                    case 2:
                        if(s.Outage)
                        {   // 노션 SEQ04: SX6543 → 시스템 PC 노브 300° → 180°
                            for(int k=0;k<10;k++)Press("SystemKnob");Press("Button_Restart");Check(s.KnobStepOneDone,"knob 300");
                            for(int k=0;k<8;k++)Press("SystemKnob");Press("Button_Restart");Check(!s.Outage,"knob 180");
                        }
                        View(0);Press(moves<7?"Button_E":"Button_N");Check(s.Moving,"travel");
                        if(++moves<14)return;break;
                    case 3:
                        Check(s.Stage==P1Stage.SurveyA && s.Position=="E-4","A orbit");View(1);
                        Press("Button_Shoot");Check(!s.HasPhoto,"empty view");Press("Button_Right");Press("Button_Shoot");Check(s.HasPhoto,"craters");
                        Press("Button_Scan");
                        Enter("C");Check(s.Position=="D-4","drift");View(0);Press("Button_E");Check(!s.Moving,"debris");
                        Press("Button_N");break;
                    case 4: Press("Button_E");break;
                    case 5: Press("Button_E");break;
                    case 6:
                        Check(s.Stage==P1Stage.SurveyB && s.Position=="F-5","B orbit");View(1);Press("Button_Down");Press("Button_Shoot");
                        Press("Button_Scan");foreach(var v in new[]{"4473","3200","20","225"})Enter(v);
                        Check(s.Stage==P1Stage.Emergency && s.Total==24,"return burn");Click(2,"READ FAULT");View(3);
                        if(run==1)
                        {
                            Press("Slider_04");Press("Slider_04");Check(s.Overloads==2 && s.Ending==P1Ending.None,"two violations");
                            Press("Slider_04");NextEnding(P1Ending.Overload);return;
                        }
                        Press("Slider_01");Press("Slider_01");Press("Knob_02");Press("Knob_02");
                        Click(2,"COMMIT");Click(2,"P2 LEVER READY");Check(s.SyncArmed,"ready");break;
                    case 7:
                        if(s.SyncCount!=0)return;
                        Press("Button_Restart");Check(s.Ending==P1Ending.Returned && s.Position=="B-1","ending 01");
                        NextEnding(P1Ending.Returned);return;
                }
                step++;
            }
            catch(Exception ex){Debug.LogException(ex);Finish(false);}
        }
    }
}
