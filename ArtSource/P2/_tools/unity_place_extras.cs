// HOUSTON P2 2·3순위 소품 Unity 가져오기·배치 (2026-11-29). 실행: unity cmd script eval --file ArtSource/P2/_tools/unity_place_extras.cs --timeout 300
// Test_Jiun_Combined 를 열어 두고 실행. P2_Bunker/Extras 그룹을 지우고 다시 만든다. (레버는 의자 쪽을 보게 실행 뒤 LookRotation(dirToChair)로 돌림)
using UnityEditor; using UnityEditor.SceneManagement;
var sb=new System.Text.StringBuilder();
const string Models="Assets/_Project/Models/P2/", Textures="Assets/_Project/Textures/P2/", Materials="Assets/_Project/Materials/P2/", Prefabs="Assets/_Project/Prefabs/P2/", BaseMat=Materials+"M_P2_MedPod_01.mat";
string[] papers={"PowerRule","MedRecord","Quarantine","PersonalNote","ShipPlan","VesselPlan_HX01","VesselPlan_HX03","VesselPlan_HX04","VesselPlan_HX07","VesselPlan_HX09","VesselPlan_HX12"};
var names=papers.Select(p=>"P2_Clue_"+p+"_01").ToList(); names.Add("P2_ConsoleLever_01");
AssetDatabase.Refresh();
var pf=new Dictionary<string,GameObject>();
foreach(var n in names){
  string tp=Textures+"T_"+n+".png"; AssetDatabase.ImportAsset(tp);
  var ti=(TextureImporter)AssetImporter.GetAtPath(tp); ti.filterMode=FilterMode.Point; ti.mipmapEnabled=false; ti.textureCompression=TextureImporterCompression.Uncompressed; ti.SaveAndReimport();
  string mp=Materials+"M_"+n+".mat"; if(AssetDatabase.LoadAssetAtPath<Material>(mp)==null) AssetDatabase.CopyAsset(BaseMat,mp);
  var mat=AssetDatabase.LoadAssetAtPath<Material>(mp); var tex=AssetDatabase.LoadAssetAtPath<Texture2D>(tp);
  mat.SetTexture("_BaseMap",tex); if(mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex",tex); EditorUtility.SetDirty(mat);
  string fp=Models+n+".fbx"; AssetDatabase.ImportAsset(fp);
  var mi=(ModelImporter)AssetImporter.GetAtPath(fp); mi.materialImportMode=ModelImporterMaterialImportMode.ImportStandard;
  foreach(var id in mi.GetExternalObjectMap().Keys.ToList()) mi.RemoveRemap(id);
  mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material),"M_"+n),mat); mi.SaveAndReimport();
  var model=AssetDatabase.LoadAssetAtPath<GameObject>(fp); var go=(GameObject)PrefabUtility.InstantiatePrefab(model);
  PrefabUtility.UnpackPrefabInstance(go,PrefabUnpackMode.Completely,InteractionMode.AutomatedAction); go.name=n;
  var mf=go.GetComponent<MeshFilter>(); var bc=go.AddComponent<BoxCollider>(); bc.center=mf.sharedMesh.bounds.center; bc.size=Vector3.Max(mf.sharedMesh.bounds.size,new Vector3(0.01f,0.01f,0.01f));
  var h=go.transform.Find("Handle"); if(h!=null){ var hb=h.gameObject.AddComponent<BoxCollider>(); var hm=h.GetComponent<MeshFilter>().sharedMesh.bounds; hb.center=hm.center; hb.size=hm.size; }
  pf[n]=PrefabUtility.SaveAsPrefabAsset(go,Prefabs+n+".prefab"); Object.DestroyImmediate(go);
}
AssetDatabase.SaveAssets();
// ── 배치
var bunker=GameObject.Find("P2_Bunker"); var old=bunker.transform.Find("Extras"); if(old) Object.DestroyImmediate(old.gameObject);
var grp=new GameObject("Extras").transform; grp.SetParent(bunker.transform,false);
GameObject Put(string n, Vector3 pos, Quaternion rot){ var g=(GameObject)PrefabUtility.InstantiatePrefab(pf[n],grp); g.transform.position=pos; g.transform.rotation=rot; sb.AppendLine(n+" -> "+pos.ToString("F3")); return g; }
Transform T(string path){ return GameObject.Find(path).transform; }
var shelves=GameObject.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t=>t.name.StartsWith("P2_ArchiveShelf")).ToList();
var s2=shelves.First(t=>t.name=="P2_ArchiveShelf_02");
var sN=shelves.First(t=>t.name=="P2_ArchiveShelf_01" && Mathf.Abs(t.eulerAngles.y-180)<1);
var sNW=shelves.First(t=>t.name=="P2_ArchiveShelf_01" && Mathf.Abs(t.eulerAngles.y-135)<1);
// 부하 조정 수칙: 기록 선반 2 종이 더미 위
Put("P2_Clue_PowerRule_01", s2.TransformPoint(new Vector3(0.27f,0.948f,0.31f)), s2.rotation*Quaternion.Euler(0,-8,0));
// 탐사선 도면 6장: N 선반 설계도 위에 살짝 엇갈려 쌓음 (HX-04가 맨 위 아님 — 순서 섞음)
string[] vorder={"HX12","HX07","HX01","HX09","HX04","HX03"};
for(int k=0;k<6;k++) Put("P2_Clue_VesselPlan_"+vorder[k]+"_01", sN.TransformPoint(new Vector3(-0.17f+0.012f*k,0.9265f+0.0011f*k,0.33f-0.008f*k)), sN.rotation*Quaternion.Euler(0,-6+2.5f*k,0));
// 탐사선 내부 배치도: NW 선반 기록 폴더 위
Put("P2_Clue_ShipPlan_01", sNW.TransformPoint(new Vector3(0.14f,0.937f,0.31f)), sNW.rotation*Quaternion.Euler(0,5,0));
// 의료 기록: room2 기존 의료 기록 옆
var mr=T("P2_SetDressing/P2_MedicalRecord_01");
Put("P2_Clue_MedRecord_01", mr.position+mr.rotation*new Vector3(0.05f,0.012f,0.08f), mr.rotation*Quaternion.Euler(0,12,0));
// 개인 메모: room2 식탁 위 사진 옆
var tb=T("P2_Bunker/LivingArea/P2_Table_01");
Put("P2_Clue_PersonalNote_01", new Vector3(9.22f,0.862f,1.42f), Quaternion.Euler(0,tb.eulerAngles.y+190,0));
// 격리 공지: 복도 북쪽 벽, 현황판 오른쪽 (벽에 세움: 글자 면 = 남쪽, 위 = +Y)
var vb=GameObject.FindObjectsByType<Transform>(FindObjectsSortMode.None).First(t=>t.name=="P2_VesselBoard_01");
Put("P2_Clue_Quarantine_01", new Vector3(5.72f,1.45f,vb.position.z-0.0015f), Quaternion.LookRotation(Vector3.down,Vector3.back)*Quaternion.Euler(0,0,0));
// 업링크 레버: 콘솔 오른쪽 날개 윗면 (레이캐스트로 높이)
var con=T("P2_Bunker/ControlRoom/P2_ConsoleArc_01");
Physics.SyncTransforms();
Vector3 wing=con.TransformPoint(Quaternion.Euler(0,-33,0)*new Vector3(0,0,-1.22f)); 
float y=0.9f; foreach(var h in Physics.RaycastAll(wing+Vector3.up*2,Vector3.down,3f).OrderBy(x=>x.distance)) if(h.collider.transform.IsChildOf(con)){ y=h.point.y; sb.AppendLine("wing hit "+h.collider.name+" "+h.point.ToString("F3")); break; }
var dirToChair=(new Vector3(con.position.x,0,con.position.z)-new Vector3(wing.x,0,wing.z)).normalized;
Put("P2_ConsoleLever_01", new Vector3(wing.x,y+0.001f,wing.z), Quaternion.LookRotation(dirToChair));
EditorSceneManager.MarkSceneDirty(bunker.scene); EditorSceneManager.SaveScene(bunker.scene);
return sb.ToString();
