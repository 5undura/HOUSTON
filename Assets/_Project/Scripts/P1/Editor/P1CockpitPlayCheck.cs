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
        const string Cockpit = "Assets/_Project/Scenes/P1_Cockpit.unity";
        const string AYeon = "Assets/_Project/Scenes/Test/Test_AYeon.unity";
        static string Scene => SessionState.GetString(Active + ".scene", Cockpit);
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
        public static void Run() => RunScene(Cockpit);

        [MenuItem("HOUSTON/P1/Run Test_AYeon play check")]
        public static void RunAYeon() => RunScene(AYeon);

        static void RunScene(string path)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.SetString(Active + ".scene", path);
            EditorSceneManager.OpenScene(path);
            step=moves=run=stationIndex=testedStep=hits=0;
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
        static int stationIndex;
        static readonly string[] StationButtons = { "Button_Move", "Button_Shoot", "Button_Restart", "Button_Power" };

        static bool CheckPanelFocus()
        {
            var controls = display.pilot.GetComponent<P1BasicControls>();
            if (stationIndex == StationButtons.Length) return true;
            var view = display.views[stationIndex];
            var button = GameObject.Find(StationButtons[stationIndex]).transform;
            if (!controls.HasFocus)
            {
                display.pilot.rotation = view.rotation * Quaternion.Euler(0, 5, 0);
                Check(!controls.CanOperate(button), "free look must block clicks");
                Check(controls.FocusAimedPanel(), "target missing for " + button.name);
                Check(!controls.CanOperate(button), "focus click leaked into " + button.name);
                return false;
            }
            var target = button.GetComponentInParent<P1PanelTarget>();
            Check(target && target.View == view, "incorrect panel for " + button.name);
            if (Quaternion.Angle(display.pilot.rotation, view.rotation) > .1f) return false;
            if (!controls.CanOperate(button)) return false;
            var other = GameObject.Find(StationButtons[(stationIndex + 1) % 4]);
            Check(!controls.CanOperate(other.transform), "other panel received input");
            if (stationIndex == 0)
            {
                var field = GameObject.Find("NavInput");
                Check(field && controls.CanOperate(field.transform), "NAV field inaccessible");
                var cam = display.pilot.GetComponent<Camera>();
                var rect = (RectTransform)field.transform;
                Canvas.ForceUpdateCanvases();
                var point = cam.WorldToScreenPoint(rect.TransformPoint(rect.rect.center));
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                Check(hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(rect), "NAV pointer blocked");
                var sector = Object.FindAnyObjectByType<P1LocationConfirm>();
                var input = (TMP_InputField)new SerializedObject(sector).FindProperty("sectorInput").objectReferenceValue;
                if (!input.isFocused) return false; // TMP가 다음 프레임에 포커스를 적용한다.
                CheckSectorKeys(controls, cam, input);
                var menu = controls.GetComponent<HoustonPauseMenu>();
                menu.SetPaused(true);
                Check(!controls.CanOperate(button), "pause did not block panel");
                menu.SetPaused(false);
                Check(controls.CanOperate(button), "resume lost panel focus");
            }
            if (stationIndex == 1)
                Check(controls.CanOperate(GameObject.Find("Button_Scan").transform), "SCAN inaccessible");
            if (stationIndex == 1) CheckWreckButtonReachable();
            controls.LeavePanel();
            Check(!controls.HasFocus && !controls.CanOperate(button), "release failed");
            Debug.Log("P1 panel focus passed: " + button.name);
            stationIndex++;
            if (stationIndex == StationButtons.Length) display.pilot.rotation = display.views[1].rotation;
            return false;
        }
        static void CheckSectorKeys(P1BasicControls controls, Camera cam, TMP_InputField input)
        {
            Physics.SyncTransforms();
            void ClickKey(string suffix)
            {
                var key = GameObject.Find("P1_NavConsole_01/NavKey_" + suffix);
                Check(key && key.TryGetComponent<Collider>(out _), "missing key " + suffix);
                var point = cam.WorldToScreenPoint(key.GetComponent<Collider>().bounds.center);
                Check(point.z > 0 && cam.pixelRect.Contains((Vector2)point), "key out of view " + suffix);
                controls.SendMessage("PressAt", (Vector2)point);
            }

            input.ProcessEvent(new Event { type = EventType.KeyDown, character = 'c' });
            input.ProcessEvent(new Event { type = EventType.KeyDown, character = '2' });
            Check(input.text == "C-2", "NAV keyboard c2 gave " + input.text);
            ClickKey("Clear");
            foreach (char letter in "ABCDEFGH0123456789")
            {
                ClickKey(letter.ToString());
                Check(input.text == letter.ToString(), "key " + letter + " gave " + input.text);
                ClickKey("Clear");
                Check(input.text == "", "CLR");
            }
            ClickKey("C");
            ClickKey("2");
            Check(input.text == "C-2", "NAV separator");
            var feedback = (TMP_Text)new SerializedObject(Object.FindAnyObjectByType<P1LocationConfirm>())
                .FindProperty("feedbackText").objectReferenceValue;
            ClickKey("Enter");
            Check(feedback.text == "TAKE AN OBSERVATION PHOTO FIRST", "ENT did not submit");
            Check(input.text == "C-2" && !Object.FindAnyObjectByType<P1LocationConfirm>().HasConfirmedPosition, "NAV before photo");
            ClickKey("Clear");
            foreach (string id in new[] { "N", "S", "E", "W", "Move" })
            {
                var button = GameObject.Find("P1_NavConsole_01/Button_" + id);
                Check(button && controls.CanOperate(button.transform), "NAV control " + id);
                var point = cam.WorldToScreenPoint(button.GetComponent<Collider>().bounds.center);
                Check(point.z > 0 && cam.pixelRect.Contains((Vector2)point), "NAV control out of view " + id);
                var hits = new List<RaycastResult>();
                EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = point }, hits);
                Check(hits.Count == 0 || !(hits[0].module is GraphicRaycaster), "NAV UI covering " + id);
                Check(Physics.Raycast(cam.ScreenPointToRay(point), out var hit, 8f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && hit.collider.gameObject == button,
                    "NAV control picking " + id);
            }
            Debug.Log("P1 keypad passed: focus, A-H, 0-9, CLR, C-2, ENT, N/S/E/W/GO");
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
            foreach (char digit in text) Press("Key_" + digit);
            Press("Key_Enter");
        }
        static string before(P1MissionState s)=>s.Position;
        static readonly List<string> visited=new List<string>();
        static string Btn(char d)=>d=='N'?"Button_N":d=='E'?"Button_E":d=='S'?"Button_S":"Button_W";
        static P1Direction Dir(char d)=>d=='N'?P1Direction.North:d=='E'?P1Direction.East:d=='S'?P1Direction.South:P1Direction.West;
        static float Speed => AssetDatabase.LoadAssetAtPath<P1MissionProfile>("Assets/_Project/Data/P1/P1_AYeon.asset").settings.navigationSpeed;

        static void CheckWireOrders()
        {
            int[] targets = {2,3,1,5};
            int count = 0;
            for (int a=0;a<4;a++)
            for (int b=0;b<4;b++)
            for (int c=0;c<4;c++)
            {
                if (a==b || b==c || a==c) continue;
                var state = new P1MissionState(new P1Scenario { useAYeonRules=true });
                state.Begin("B-2");
                state.SubmitCode("3");
                state.PressPanelPower();
                foreach (int i in new[]{a,b,c,6-a-b-c})
                {
                    state.OperateWire(i,targets[i]);
                    Check(state.Wire(i)==targets[i],"wire blocked "+i);
                }
                Check(state.WiringDone && !state.CircuitReady,"wire order "+count);
                count++;
            }
            Debug.Log("P1 free wiring passed: "+count+" orders");
        }

        static void CheckObservation(P1MissionState s, string sector, string coordinate, string code, bool primary)
        {
            var screens=Object.FindAnyObjectByType<P1WorldScreens>();
            var text=(TMP_Text)typeof(P1WorldScreens).GetField("scan",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(screens);
            Check(s.PrecisionDone && s.LoggedA==primary && s.Position==coordinate && s.SurveyLog.Contains("SECTOR : "+sector) && s.SurveyLog.Contains("ID CODE : "+code),
                "observation "+sector+" at "+coordinate);
            Check(text.text.Contains(sector) && text.text.Contains(code) && text.text.Contains("\uC2A4\uCE94 \uC644\uB8CC")
                && text.text.Contains("\uAD00\uC81C\uC5D0 \uC804\uB2EC") && !text.text.Contains("\uC801\uD569") && !text.text.Contains("\uC2E4\uD328")
                && s.Message=="PRECISION SCAN COMPLETE - RELAY ID CODE TO CONTROL", "camera screen "+text.text);
            Debug.Log("P1 observation passed: "+sector+" / "+code);
        }

        static string SurveyScreenText()
        {
            var screens=Object.FindAnyObjectByType<P1WorldScreens>();
            return ((TMP_Text)typeof(P1WorldScreens).GetField("scan",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(screens)).text;
        }

        static void CheckPhotoOnly(P1MissionState s, string sector)
        {
            var screens=Object.FindAnyObjectByType<P1WorldScreens>();
            var text=(TMP_Text)typeof(P1WorldScreens).GetField("scan",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(screens);
            string screen=text.text;
            Check(screen.Contains(sector) && screen.Contains("\uAD6C\uC5ED") &&
                !screen.Contains("\uC911\uB825") && !screen.Contains("\uC628\uB3C4") &&
                !screen.Contains("\uBC29\uC0AC\uC120") && !screen.Contains("\uC9C0\uD45C") && !screen.Contains("\uCF54\uB4DC"),
                "photo-only monitor "+sector+": "+screen);
            Check(!s.SurveyLog.Contains("GRAVITY :") && !s.SurveyLog.Contains("ID CODE :"),
                "photo-only log "+sector+": "+s.SurveyLog);
        }

        static void CheckNavigation(P1MissionState s)
        {
            int blocked=0;
            for (int x=1;x<=10;x++)
                for (int y=1;y<=10;y++)
                    if (P1MissionState.IsObstacle(x,y)) blocked++;
            Check(blocked==33,"common obstacle count");
            Check(s.Position=="B-2" && s.X==150 && s.Y==150 && s.Coordinates.StartsWith("X 150  Y 150"),"B-2 center");

            // GO를 한 번만 누르고 여러 프레임 진행, 해제 즉시 정지.
            View(0); Press("Button_Move");
            for(int i=0;i<30;i++) s.Tick(75f/Speed/30);
            Check(s.GoHeld && s.Y==225,"GO held across sector");
            mission.StopGo(); s.Tick(1);
            Check(!s.Moving && s.Y==225,"release stops GO");
            s.Move(P1Direction.South);s.Tick(75f/Speed);mission.StopGo();
            Check(s.Y==150,"same distance at low frame rate");
            s.Move(P1Direction.South);s.Tick(2000f/Speed);
            Check(s.Y==0 && s.Hazards==0 && !s.GoHeld && s.Message.StartsWith("EDGE OF CHART"),"map edge");
            s.Move(P1Direction.North);s.Tick(150f/Speed);mission.StopGo();
            Debug.Log("P1 NAV passed: 33 obstacles, GO hold/release, 30 vs 1 tick, map edge");
        }

        // 실제 방향/GO 버튼을 누른 뒤 Test_AYeon은 구역 한 폭만큼 경과 시간을 주입한다.
        static bool Fly(P1MissionState s,string route)
        {
            if(moves>=route.Length)return true;
            View(0);
            var want=Dir(route[moves]);
            if(s.Heading!=want){string at=before(s);Press(Btn(route[moves]));Check(s.Moving && s.Position==at,"turn only");return false;}
            Press("Button_Move");Check(s.Moving,"travel "+route+" #"+moves+" at "+s.Position+" "+s.Message);moves++;
            if(s.AYeon)
            {
                bool outageCell=step==3 && moves==route.Length;
                s.Tick((outageCell?1500f:100.001f)/Speed);
                if(outageCell) Check(s.Outage && !s.GoHeld && s.X==450 && s.Y==350,"fast GO stopped by E-4");
                mission.StopGo();
                Check(!s.Message.StartsWith("HAZARD") && !s.Message.StartsWith("EDGE"),"unsafe route "+route);
            }
            return false;
        }
        // 막힌 쪽으로 MOVE: 움직이지 않아야 한다
        static bool Bump(P1MissionState s,char d,string expect)
        {
            View(0);
            if(s.Heading!=Dir(d)){Press(Btn(d));return false;}
            string at=s.Position;Press("Button_Move");
            if(s.AYeon){s.Tick(1500f/Speed);mission.CheckStatus();}
            Check(!s.Moving && s.Position==at && s.Message.StartsWith(expect),"blocked "+d+" at "+at+": "+s.Message);
            return true;
        }
        // 첫 플레이에서는 각 구간의 실제 MOVE 버튼과 엔딩 메뉴로 재시도까지 확인한다.
        static int testedStep, hits;
        static bool CheckImpactRetry(P1MissionState s)
        {
            if (testedStep == step) return true;
            char dir;
            string start;
            int seq;
            switch (step)
            {
                case 2: dir='E'; start="B-2"; seq=3; break;
                case 4: dir='S'; start="E-4"; seq=4; break;
                                case 7: dir='S'; start="F-6"; seq=5; break;
                case 11: dir='W'; start="H-7"; seq=8; break;
                default: return true;
            }

            if (hits < P1MissionState.MaxHazards)
            {
                Check(s.SeqNumber==seq && s.Hazards==hits && s.CanSteer, "impact counter SEQ "+seq);
                if (step==2 && hits==0 && s.Heading==P1Direction.North) CheckNavigation(s);
                View(0);
                if (s.Heading!=Dir(dir)) { Press(Btn(dir)); return false; }
                string at=s.Position;
                int serial=s.ImpactSerial;
                Press("Button_Move");
                s.Tick(1500f/Speed);
                mission.CheckStatus();
                hits++;
                Check(!s.Moving && s.Hazards==hits && s.ImpactSerial==serial+1 && s.Jolt>=.07f,
                    "impact "+hits+" at "+at);
                if (hits<3)
                {
                    Check(s.Ending==P1Ending.None && !s.GoHeld,"hold on impact");
                    if (step==2) Check(s.X==199 && s.Y==150,"stop before C-2");
                    if (step==5) Check(s.Y==400,"stop before C-4");
                    if (step==11) Check(s.X==600,"stop before F-7");
                }
                else Check(s.CanRetryImpact && s.Ending==P1Ending.Overload, "third impact");
                return false;
            }

            var retry=GameObject.Find("P1_EndingMenu/Buttons/Button_비상 귀환부터 다시");
            if (!retry || !retry.GetComponent<Button>().IsInteractable()) return false;
            Check(s.ImpactLeft==0 && retry.transform.Find("Label").GetComponent<TMP_Text>().text==s.ImpactRetryLabel,
                "impact decay and retry label");
            retry.GetComponent<Button>().onClick.Invoke();
            Check(s.Ending==P1Ending.None && s.SeqNumber==seq && s.CanSteer && s.Position.EndsWith(start)
                && s.Hazards==0 && s.Jolt==0 && !s.Waypoint1Done && !s.Waypoint2Done, "checkpoint "+start);
            if (step==7) Check(s.LoggedA,"keep planet A log");
            Debug.Log("P1 impact retry passed: SEQ "+seq+" / "+start);
            testedStep=step;
            hits=0;
            return false;
        }

        static void NextEnding(P1Ending expected)
        {
            Check(mission.State.Ending==expected,expected.ToString());
            display.SendMessage("LateUpdate");Check(display.pages[5].activeInHierarchy,"ending screen");
            Debug.Log("P1 ending verified: "+expected+" / "+mission.State.EndingText.Replace("\n"," / "));
            if(++run==3)
            {
                Debug.Log("P1 COCKPIT PLAY CHECK PASSED: SEQ01-09 / ENDINGS 01, 02, 03");
                Finish(true);
                return;
            }
            EditorSceneManager.LoadSceneInPlayMode(Scene,new LoadSceneParameters(LoadSceneMode.Single));
            step=moves=0;deadline=0;visited.Clear();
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
                    if (display == null || (run == 0 && !CheckPanelFocus())) return;
                    deadline=EditorApplication.timeSinceStartup+300;
                    bool ayeon = Scene == AYeon;
                    Check(mission.State.AYeon == ayeon, "wrong mission profile");
                    Check((GameObject.Find("P1_CameraPanel_01/CameraDeck") != null) == ayeon, "camera layout");
                    Check((GameObject.Find("P1_SystemPC_01/SystemDeck") != null) == ayeon, "PC layout");
                    Check((GameObject.Find("P1_CameraPanel_01/Screen_Sensor") != null) != ayeon, "sensor layout");
                    var original=Object.FindFirstObjectByType<P1ExternalCamera>();
                    var input=Object.FindFirstObjectByType<P1LocationConfirm>();
                    var field=(TMP_InputField)new SerializedObject(input).FindProperty("sectorInput").objectReferenceValue;
                    var screen=(RawImage)new SerializedObject(original).FindProperty("photoDisplay").objectReferenceValue;
                    CheckWreckButtonReachable();
                    field.text=ayeon?"B-2":"C-2";input.Submit();Check(!input.HasConfirmedPosition,"photo gate");
                    Check(!GameObject.Find("P1_CameraPanel_01/Button_Up"),"notion: camera arrows removed");
                    Press("Button_Shoot");Check(original.HasTakenPhoto && screen.texture.name=="T_P1_WreckObservation_02","HX-12");
                    Press("Button_Delete");Check(!screen.enabled,"delete");Press("Button_Shoot");
                    field.text="A-2";input.Submit();Check(!input.HasConfirmedPosition,"2051 coordinate rejected");
                    field.text="A-4";input.Submit();Check(!input.HasConfirmedPosition,"2031 coordinate rejected");
                    if(ayeon){field.text="C-2";input.Submit();Check(!input.HasConfirmedPosition,"obsolete C-2 rejected");}
                    Press("NavKey_Clear");Press(ayeon?"NavKey_B":"NavKey_C");Press("NavKey_2");Press("NavKey_Enter");
                    Check(input.HasConfirmedPosition && input.ConfirmedSector==(ayeon?"B-2":"C-2"),"2071 keypad fix");
                    step++;return;
                }
                var s=mission.State;
                Check(EditorApplication.timeSinceStartup<deadline,"timeout step "+step+" "+s.Stage+" "+s.Message);
                if(s.Stage==P1Stage.AutoReturn && (visited.Count==0 || visited[visited.Count-1]!=s.Position))visited.Add(s.Position);
                if(s.Moving && s.Stage!=P1Stage.AutoReturn)return;
                if(s.AYeon && run==0 && !CheckImpactRetry(s))return;
                switch(step)
                {
                    case 1:
                        if(s.Stage==P1Stage.Location)return;
                        if(run==2)
                        {
                            Click(2,"SIGNAL LOST?");Click(2,"CANCEL");
                            Check(s.Ending==P1Ending.None,"cancel report");
                            Click(2,"SIGNAL LOST?");Click(2,"END MISSION");
                            Check(s.EndingText=="CONTROL SIGNAL LOST","ending 03 text");
                            NextEnding(P1Ending.ContactLost);return;
                        }
                        if (!s.AYeon)
                        {
                            // 확정안 SEQ02: 초록 파워 버튼 → 파랑 3, 노랑 1, 빨강 2, 주황 5
                            Press("Terminal_L_02");Press("Terminal_3");Check(s.Wire(1)==1,"power gate");
                            Press("Button_Power");Check(s.PanelPowered,"panel power");
                            Press("Terminal_L_02");Press("Terminal_3");Press("Terminal_L_03");Press("Terminal_1");
                            Press("Terminal_L_01");Press("Terminal_2");Press("Terminal_L_04");Press("Terminal_5");
                            Check(s.Stage==P1Stage.FlightToA && s.Position.EndsWith("(1,1)"),"R-3 wiring");break;
                        }
                        Press("Button_Power"); Check(!s.PanelPowered, "authorization before power");
                        Enter("1"); Check(!s.Authorized && s.Message=="MANUAL ID REJECTED","wrong manual");
                        Enter("3"); Check(s.Authorized && !s.PanelPowered,"R-3 authorization");
                        View(3);
                        Press("Terminal_L_02");Press("Terminal_3");Check(s.Wire(1)==1,"power gate");
                        Press("Button_Power");Check(s.PanelPowered,"panel power");
                        Press("Fuse_02");Check(!s.Fuse(1),"wiring before fuse");
                        if(run==0) CheckWireOrders();
                        Press("Terminal_L_03"); Press("Terminal_1"); Check(s.Wire(2)==1 && s.Wire(1)==0,"yellow first displaces blue");
                        Press("Terminal_L_02"); Press("Terminal_5"); Check(s.Wire(1)==5 && !s.WiringDone,"temporary terminal");
                        Press("Terminal_L_04"); Press("Terminal_5"); Check(s.Wire(1)==0 && s.Wire(3)==5,"occupied terminal");
                        Press("Terminal_L_01");Press("Terminal_2");Press("Terminal_L_02");Press("Terminal_3");
                        Check(s.WiringDone,"blue last");
                        mission.CutWire();Check(!s.WiringDone && s.Wire(1)==0,"disconnect before PC verification");
                        Press("Terminal_3");
                        Check(s.WiringDone && !s.CircuitReady && !s.CanSteer,"no launch after wires");
                        Press("Fuse_01");Check(s.Fuse(0) && !s.Fuse(1) && s.Message=="FUSE SELECTION ERROR","fuse retry");
                        Press("Fuse_02");Check(s.CircuitReady && !s.CanSteer,"config before launch");
                        Enter("3124");Check(!s.WiringVerified && s.Message=="WIRING CODE ERROR","wrong wiring code");
                        Enter("3125");
                        Check(s.WiringVerified && s.Stage==P1Stage.FlightToA && s.Position=="B-2","R-3 wiring");
                        Debug.Log("P1 SEQ02 passed: PC / POWER / R-3 / FUSE 2 / 3125");
                        break;
                    case 2:
                        // 확정안 SEQ03: (1,2)는 소행성 → 경고 + 위치 유지
                        if(!s.AYeon && !Bump(s,'N',"PROXIMITY"))return;
                        break;
                    case 3:
                        // 동1 북2 동2 북1 동1 → (5,4) 첫 도착에서 정전
                        if(!Fly(s,s.AYeon?"NEENE":"ENNEENE"))return;
                        Check(s.Outage && (s.AYeon?s.Position=="E-4":s.Position.EndsWith("(5,4)")) && s.Fault=="SX6543","outage at (5,4)");
                        Press("Button_Move");Check(!s.Moving,"MOVE disabled in outage");
                        if (!s.AYeon)
                        {
                            // Play the same two repair-panel knobs the pilot can see.
                            View(3);
                            for(int k=0;k<10;k++) Press("Knob_01");
                            Check(s.Outage && P1RepairControls.Active.OutageAngle(0)==300,"first knob only");
                            for(int k=0;k<6;k++) Press("Knob_02");
                            Check(P1RepairControls.Active.OutageAngle(1)==180,"second knob 180");
                            moves=0;break;
                        }
                        View(3);
                        Check(s.Switch(0) && !s.Switch(1) && !s.Switch(2) && s.Total==24,"initial power");
                        Press("Switch_02"); Press("Knob_01"); Press("Slider_04");
                        Check(!s.Switch(1) && s.Angle(0)==0 && s.Slider(3)==4,"out of order");
                        Press("Switch_01"); Press("Switch_02"); Press("Switch_03");
                        Check(!s.Switch(0) && s.Switch(1) && s.Switch(2),"backup power");
                        for(int k=0;k<10;k++) Press("Knob_01");
                        for(int k=0;k<6;k++) Press("Knob_02");
                        Press("Button_Restart");
                        Check(s.Outage && !s.Calibrated && s.Angle(0)==300 && s.Angle(1)==180,"two knobs cannot restore");
                        for(int k=0;k<3;k++) Press("Knob_03");
                        Check(s.Calibrated && s.AdjustingLoads && s.Total==24,"3 knobs unlock sliders");
                        for(int k=0;k<4;k++) Press("Switch_01");
                        Check(!s.Switch(0) && s.Ending==P1Ending.None,"early main, retry");
                        s.SetLoad(0,6); s.SetLoad(1,5);
                        Check(s.Total==20 && !s.PowerReady && s.AdjustingLoads,"total alone is insufficient");
                        s.SetLoad(2,3);
                        Press("Slider_04");Press("Slider_04");
                        Check(s.PowerReady && s.Total==20 && s.Recovery==P1Recovery.MainOn,"PR-20 all four");
                        Press("Switch_02"); Check(s.Switch(1),"main first");
                        Press("Switch_01");Press("Switch_02");
                        Check(s.Switch(0) && !s.Switch(1) && s.Switch(2) && s.NeedsCode,"normal switches");
                        Press("Slider_04"); Check(s.Slider(3)==6,"ENG locked");
                        Press("Button_Restart"); Check(s.Outage,"PC auth before reboot");
                        for(int k=0;k<4;k++) Enter("6535");
                        Check(!s.ConfigVerified && s.Outage && s.Ending==P1Ending.None,"unlimited PC retries");
                        Enter("6536"); Check(s.ConfigVerified && s.Outage && !s.CanSteer,"reboot required");
                        Press("Button_Restart"); Check(!s.Outage && s.CanSteer && s.Fault=="--","power restored");
                        Debug.Log("P1 SEQ04 passed: SX6543 / switches / knobs / PR-20 / 6536 / reboot");
                        moves=0;break;
                    case 4:
                        // C-6 is the planet position; fly to a survey zone.
                        if(s.Outage)return;
                        if(!Fly(s,s.AYeon?"NNWW":"NNEENEN"))return;
                        Check(s.Stage==P1Stage.SurveyA && s.Position==(s.AYeon?"C-6":"E-4"),"A orbit");View(1);
                        if (s.AYeon)
                        {
                            Check(s.CurrentSite==-1,"C-6 is not a survey site");
                            Press("Button_Shoot");CheckPhotoOnly(s,"C-6");
                            Check(SurveyScreenText().Contains("\uD0D0\uC0AC\uAD6C\uC5ED\uC73C\uB85C \uC774\uB3D9"),"C-6 prompts pilot to move to a survey zone");
                            Press("Button_Scan");Check(!s.Scanned && !s.PrecisionDone,"C-6 has no survey scan");
                        }
                        else {Press("Button_Shoot");Check(!s.HasPhoto,"no site yet");Press("Button_Scan");Check(!s.Scanned,"scan needs site");}
                        moves=0;break;
                    case 5:
                        // C-5 A-01 fissures / A44203.
                        if(!Fly(s,s.AYeon?"S":"N"))return;
                        Check(s.Position==(s.AYeon?"C-5":"E-5") && s.CurrentSite==0,"site 01");View(1);
                        Check(!s.PrecisionDone && !s.HasPhoto,"new site starts clear");
                        Press("Button_Shoot");CheckPhotoOnly(s,s.AYeon?"A-01":"E-5");
                        Press("Button_Scan");mission.AdvanceScan(true,10f);
                        if(s.AYeon) CheckObservation(s,"A-01","C-5","A44203",false);
                        else Check(!s.PrecisionDone && s.Message.Contains("FAILED"),"A-01 unsuitable");
                        moves=0;break;
                    case 6:
                        if(!Fly(s,s.AYeon?"NN":"SE"))return;
                        if (s.AYeon)
                        {
                            Check(s.Position=="C-7" && s.CurrentSite==2,"site 03 at "+s.Position+" / site "+s.CurrentSite+" / "+s.X+","+s.Y);View(1);
                            Press("Button_Shoot");CheckPhotoOnly(s,"A-03");
                            Press("Button_Scan");mission.AdvanceScan(true,10f);
                            CheckObservation(s,"A-03","C-7","A44201",false);
                            moves=0;
                            while(!Fly(s,"N")) { }
                            Check(s.Position=="C-8" && s.CurrentSite==1,"site 02");View(1);
                            Press("Button_Shoot");CheckPhotoOnly(s,"A-02");
                            Press("Button_Scan");Check(s.SurveyLog.Contains("SECTOR : A-02") && !s.SurveyLog.Contains("GRAVITY :"),"scan data waits for completion");
                            mission.AdvanceScan(true,9f);
                            Press("Button_Delete");mission.AdvanceScan(true,10f);
                            Check(!s.LoggedA && !s.HasPhoto && s.PrecisionHold==0,"deleted photo cannot be scanned");
                            Press("Button_Shoot");Press("Button_Scan");
                            mission.AdvanceScan(true,4f);Check(SurveyScreenText().Contains("\uC815\uBC00 \uC2A4\uCE94 \uC911"),"hold shown");
                            mission.AdvanceScan(true,6f);
                            Check(s.PrecisionDone && s.SurveyLog.Contains("0.94 G") && s.SurveyLog.Contains("RADIATION : LOW") && s.SurveyLog.Contains("ID CODE : A4402"),"precision scan A4402");
                            CheckObservation(s,"A-02","C-8","A4402",true);
                        }
                        else
                        {
                            Check(s.Position=="F-4" && s.CurrentSite==1,"site 02");View(1);
                            Check(!s.PrecisionDone && !s.HasPhoto,"site starts clear");
                            Press("Button_Shoot");Press("Button_Scan");Check(s.SurveyLog.Contains("0.94 G"),"surface scan");
                            mission.AdvanceScan(true,9f);Press("Button_Delete");mission.AdvanceScan(true,10f);
                            Check(!s.LoggedA && !s.HasPhoto && s.PrecisionHold==0,"deleted photo cannot be scanned");
                            Press("Button_Shoot");Press("Button_Scan");mission.AdvanceScan(true,4f);
                            Check(SurveyScreenText().Contains("\uC815\uBC00 \uC2A4\uCE94 \uC911"),"hold shown");mission.AdvanceScan(true,6f);
                            Check(s.PrecisionDone && s.SurveyLog.Contains("ID CODE : A44202"),"legacy precision scan");
                        }
                        View(0);Press("Button_N");Check(s.Position==(s.AYeon?"C-8":"F-4"),"heading must not launch");
                        Press("Button_Move");Check(s.Position==(s.AYeon?"F-6":"D-4") && s.Stage==P1Stage.CourseCorrection,"drift");
                        break;
                    case 7:
                        // D-4↔E-4 통로 파손, D-5 장애물
                        if(!Bump(s,'E',s.AYeon?"HAZARD":"PROXIMITY"))return;
                        break;
                    case 8:
                        if(!Bump(s,s.AYeon?'S':'N',s.AYeon?"HAZARD":"PROXIMITY"))return;
                        Check(s.Stage==P1Stage.CourseCorrection && s.Ending==P1Ending.None,"two impacts allow detour");
                        moves=0;break;
                    case 9:
                        // 우회 서1 북2 동3 남1 → F-5
                        if(!Fly(s,s.AYeon?"WSSESEENNNN":"WNNEEES"))return;
                        Check(s.Stage==P1Stage.SurveyB && s.Position==(s.AYeon?"H-7":"F-5"),"B orbit");View(1);
                        Press("Button_Scan");Check(!s.LoggedB,"B scan needs photo");
                        Press("Button_Shoot");Check(s.HasPhoto,"B photo");CheckPhotoOnly(s,s.Position);Press("Button_Scan");Check(!s.LoggedB,"B needs 10 s hold");
                        mission.AdvanceScan(true,5f);Check(SurveyScreenText().Contains("\uC815\uBC00 \uC2A4\uCE94 \uC911"),"B hold shown");
                        mission.AdvanceScan(false,0);
                        mission.AdvanceScan(true,9.75f);
                        Check(!s.LoggedB && s.PrecisionHold==9.75f,"B needs uninterrupted hold");
                        mission.AdvanceScan(true,.25f);
                        Check(s.LoggedB && s.SurveyLog.Contains("ID CODE : B447D1") && s.SurveyLog.Contains("GRAVITY : 1.24 G") &&
                              s.SurveyLog.Contains("TEMPERATURE : -12 C") && s.SurveyLog.Contains("RADIATION : LOW") && !s.SurveyLog.Contains("PRESSURE :") &&
                              SurveyScreenText().Contains("\uB0AE\uC74C") && !SurveyScreenText().Contains("LOW"),"KE-447D data / B447D1 / low radiation label");
                        // 확정안 SEQ07: 귀환 가동 → SX3852, REBOOT 비활성
                        View(0);Press("Button_Move");
                        Check(s.Stage==P1Stage.ReturnFault && s.Fault=="SX3852" && s.EmergencyAlarm && s.Jolt>0,"SX3852 return fault");
                        Press("Button_Restart");Check(!s.Rebooted && s.Message.StartsWith("REBOOT DISABLED"),"reboot disabled");
                        Check(s.Prompt.Length==0 || !s.Prompt.Contains("PLANET ID"),"no orbit plot");
                        break;
                    case 10:
                        if (s.AYeon)
                        {
                            s.Tick(5f); Check(s.Stage==P1Stage.ReturnFault,"wait for E-07 confirmation");
                            Press("Button_Move"); Check(!s.Moving,"acknowledgement must not move ship");
                        }
                        else if (s.Stage==P1Stage.ReturnFault) return;
                        Check(s.Stage==P1Stage.EmergencyRoute && s.Position==(s.AYeon?"H-7":"F-5") && s.Fault=="SX3852","SEQ08 begins");
                        mission.ConfirmControlApproval();Check(s.Stage==P1Stage.EmergencyRoute,"approval needs RT-2751");
                        moves=0;
                        if(run==1){step=20;return;}
                        break;
                    case 11:
                        if(s.AYeon)
                        {
                            if(moves==0){Press("Button_Restart");Check(!s.Rebooted,"no early reboot");}
                            if(!Fly(s,"WNWNNWWSWSSS"))return;
                            Check(s.Position=="C-6" && s.X==250 && s.Y==550 && s.Waypoint2Done && !s.Rebooted && !s.CanSteer && !s.EmergencyAlarm,"gravity assist");
                            Press("Button_Restart");Check(s.AwaitingApproval && s.RouteReport.Contains("RT-2751"),"return code");
                            Debug.Log("P1 NAV passed: C-6 gravity assist / RT-2751");
                            moves=0;step=14;return;
                        }
                        // 확정안 SEQ08: 동1 → G-5 경유지 01
                        if(!Fly(s,"E"))return;
                        Check(s.Position=="G-5" && s.Waypoint1Done && s.Message=="WAYPOINT 01 COMPLETE" && s.EngineBoost>0,"waypoint 01");
                        moves=0;break;
                    case 12:
                        if(!Fly(s,"NWWS"))return;
                        Press("Button_Restart");Check(!s.Rebooted,"reboot still disabled before E-4");
                        moves=0;break;
                    case 13:
                        if(!Fly(s,"S"))return;
                        Check(s.Position=="E-4" && s.Waypoint2Done && s.Message.StartsWith("WAYPOINT 02 COMPLETE") &&
                              s.Fault=="--" && !s.EmergencyAlarm,"waypoint 02 / alarms off");
                        Press("Button_Restart");
                        Check(s.AwaitingApproval && s.RouteReport.Contains("EMERGENCY ROUTE COMPLETE") &&
                              s.RouteReport.Contains("RETURN CODE: RT-2751") && s.RouteReport.Contains("AWAITING CONTROL APPROVAL"),"RT-2751");
                        break;
                    case 14:
                    {
                        var pc=GameObject.Find("P1_SystemPC_01/Screen_Error/WorldScreen_Screen_Error/Text");
                        Check(pc,"PC screen");
                        if(!pc.GetComponent<TMP_Text>().text.Contains("RT-2751"))return;   // 화면은 다음 프레임에 바뀐다
                        var approve=Object.FindObjectsByType<Button>(FindObjectsInactive.Include).Single(x=>x.name=="Button_CONTROL APPROVED");
                        if(!approve.gameObject.activeInHierarchy)return;
                        Check(approve.interactable,"approval button shown");
                        GameObject.Find("Button_REPORT LOSS").GetComponent<Button>().onClick.Invoke();
                        approve.onClick.Invoke(); // cancel loss report
                        Check(s.AwaitingApproval && !s.ControlStable,"cancel must not authorize");
                        s.ConfirmControlStable();
                        Check(!s.ControlStable,"no premature survival");
                        approve.onClick.Invoke();
                        Check(s.Stage==P1Stage.AutoReturn,"auto return");
                        break;
                    }
                    case 15:
                        if(s.Ending==P1Ending.None)
                        {
                            Check(s.Stage==P1Stage.AutoReturn,"auto return stage");
                            if(moves==0){moves=1;View(0);Press("Button_N");Check(s.Stage==P1Stage.AutoReturn && s.FlightStatus=="AUTO","no pilot control");}
                            return;
                        }
                        Check(string.Join(",",visited)==(s.AYeon?"C-6,D-6,E-6,E-5,E-4,D-4,D-3,C-3,B-3,B-2,B-1,A-1":"E-4,E-3,D-3,C-3,C-2,B-2,B-1"),"auto path "+string.Join(",",visited));
                        Check(s.Position==s.EarthSector && (!s.AYeon || (s.X==50 && s.Y==50)) &&
                              (s.AYeon ? s.EndingText.Contains("EARTH RETURN CONFIRMED") && s.EndingText.Contains("P1 EXPEDITION RECORD READY") :
                               s.EndingText.Contains("MISSION HOUSTON") && s.EndingText.Contains("PILOT RETURNED") &&
                               s.EndingText.Contains("HABITABLE PLANET DISCOVERED") && s.EndingText.Contains("MISSION SUCCESS")),"ending 01 text");
                        break;
                    case 16:
                    {
                        var home=mission.GetComponent<P1Homecoming>();
                        if(!home || !home.ActionButton || !home.ActionButton.gameObject.activeInHierarchy || home.TerminalStage!=0)return;
                        Check(!s.ControlStable && s.CrewReport=="" && !home.EndingComplete,"await archive identity input");
                        var canvas=GameObject.Find("P1_Homecoming");
                        Check(canvas && !canvas.GetComponentInChildren<AudioSource>(true),"ending must be text only");
                        Check(home.TerminalInput.characterValidation==TMP_InputField.CharacterValidation.None &&
                            home.TerminalInput.contentType==TMP_InputField.ContentType.Standard,"name accepts any characters");
                        home.TerminalInput.text="P1 !@#$% 2071";
                        home.ActionButton.onClick.Invoke();
                        Check(s.ControlStable && s.CrewReport.Contains("PILOT STATUS: ALIVE") &&
                            s.CrewReport.Contains("CONTROL STATUS: STABLE") && s.CrewReport.Contains("COLONIZATION DATA: SECURED") &&
                            home.TerminalStage==1,"identity accepted and search opened");
                        break;
                    }
                    case 17:
                    {
                        var home=mission.GetComponent<P1Homecoming>();
                        if(!home || home.TerminalStage!=1)return;
                        home.TerminalInput.text="Pilot !@#$% 2071";
                        home.ActionButton.onClick.Invoke();
                        string result=GameObject.Find("P1_Homecoming/Downlink/Message").GetComponentInChildren<Text>().text;
                        Check(home.TerminalStage==2 && !home.TerminalInput.gameObject.activeSelf &&
                            result.Contains("Pilot !@#$% 2071") && result.Contains("\uC0C8 \uD589\uC131 \uAC1C\uCC99") &&
                            result.Contains("\uC774\uC8FC \uAE30\uB85D") && result.Contains("\uC644\uB8CC"),"archive results show colonization and migration");
                        break;
                    }
                    case 18:
                    {
                        var home=mission.GetComponent<P1Homecoming>();
                        if(!home || home.TerminalStage!=2)return;
                        home.ActionButton.onClick.Invoke();
                        Check(home.EndingComplete,"archive result acknowledged");
                        break;
                    }
                    case 19:
                        if(!mission.GetComponent<P1Homecoming>().EndingComplete || !GameObject.Find("P1_EndingMenu"))return;
                        Debug.Log("P1 SEQ09 archive terminal passed: player search / colonization / migration");
                        NextEnding(P1Ending.Returned);return;
                    case 20:
                        if (s.AYeon)
                        {
                            View(0);
                            if (s.Heading!=P1Direction.West) { Press("Button_W");return; }
                            Press("Button_Move");s.Tick(1500f/Speed);mission.CheckStatus();
                            if(s.Hazards<3)return;
                            NextEnding(P1Ending.Overload);return;
                        }
                        // 엔딩 02: E-4를 먼저 가면 경유지로 치지 않음 → 위험 진입 3회
                        if(!Fly(s,"WS"))return;
                        Check(s.Position=="E-4" && !s.Waypoint2Done && s.Message.StartsWith("WAYPOINT ORDER"),"order enforced");
                        Press("Button_Restart");Check(!s.Rebooted,"no reboot without order");
                        moves=0;break;
                    case 21:
                        if(!Fly(s,"E"))return;   // F-4
                        Check(s.Position=="F-4","at F-4");
                        break;
                    case 22:
                        if(s.Heading!=P1Direction.East){Press("Button_E");return;}
                        Press("Button_Move");Check(!s.Moving && s.Hazards==1 && s.Message.StartsWith("HAZARD 1/3"),"hazard 1 (G-4)");
                        break;
                    case 23:
                        if(s.Heading!=P1Direction.South){Press("Button_S");return;}
                        Press("Button_Move");Check(s.Hazards==2 && s.Ending==P1Ending.None,"hazard 2 (F-3)");
                        Press("Button_Move");Check(s.Ending==P1Ending.Overload && s.EndingText=="PILOT SIGNAL LOST","ending 02");
                        NextEnding(P1Ending.Overload);return;
                }
                step++;
            }
            catch(Exception ex){Debug.LogException(ex);Finish(false);}
        }
    }
}
