using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Houston.SceneFlow.EditorTools
{
    [CustomPropertyDrawer(typeof(FlowScenePathAttribute))]
    public sealed class FlowScenePathDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(property.stringValue);
            EditorGUI.BeginChangeCheck();
            var selected = (SceneAsset)EditorGUI.ObjectField(position, label, scene, typeof(SceneAsset), false);
            if (EditorGUI.EndChangeCheck()) property.stringValue = selected ? AssetDatabase.GetAssetPath(selected) : "";
            EditorGUI.EndProperty();
        }
    }

    [CustomPropertyDrawer(typeof(FlowNodeIdAttribute))]
    public sealed class FlowNodeIdDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            // Read serialized IDs so edits in the same Inspector draw are immediately available.
            var nodes = property.serializedObject.FindProperty("nodes");
            var ids = new List<string> { "" };
            if (nodes != null)
                for (int i = 0; i < nodes.arraySize; i++)
                {
                    string id = nodes.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue;
                    if (!string.IsNullOrWhiteSpace(id) && !ids.Contains(id)) ids.Add(id);
                }
            if (!string.IsNullOrEmpty(property.stringValue) && !ids.Contains(property.stringValue)) ids.Add(property.stringValue);
            var labels = ids.Select(id => id == "" ? "(Select destination)" : id).ToArray();
            int current = Mathf.Max(0, ids.IndexOf(property.stringValue));
            int index = EditorGUI.Popup(position, label, current, labels.Select(s => new GUIContent(s)).ToArray());
            if (index != current) property.stringValue = ids[index];
            EditorGUI.EndProperty();
        }
    }

    // Only fields relevant to the selected trigger are shown.
    [CustomPropertyDrawer(typeof(FlowRoute))]
    public sealed class FlowRouteDrawer : PropertyDrawer
    {
        private IEnumerable<string> Fields(SerializedProperty p)
        {
            yield return "displayName"; yield return "enabled"; yield return "targetNode"; yield return "trigger";
            var trigger = (FlowTrigger)p.FindPropertyRelative("trigger").enumValueIndex;
            if (trigger == FlowTrigger.Signal || trigger == FlowTrigger.StateChanged) yield return "eventKey";
            if (trigger == FlowTrigger.AfterSeconds) yield return "delaySeconds";
            yield return "conditionMode"; yield return "conditions"; yield return "assignments";
            yield return "useFade"; yield return "resetTimeScale";
        }
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = EditorGUIUtility.singleLineHeight;
            if (property.isExpanded)
                foreach (var field in Fields(property))
                    height += EditorGUIUtility.standardVerticalSpacing + EditorGUI.GetPropertyHeight(property.FindPropertyRelative(field), true);
            return height;
        }
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            string name = property.FindPropertyRelative("displayName").stringValue;
            string target = property.FindPropertyRelative("targetNode").stringValue;
            property.isExpanded = EditorGUI.Foldout(line, property.isExpanded, $"{name}  →  {target}", true);
            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                float y = line.yMax;
                foreach (var field in Fields(property).ToArray())
                {
                    var child = property.FindPropertyRelative(field);
                    float h = EditorGUI.GetPropertyHeight(child, true);
                    y += EditorGUIUtility.standardVerticalSpacing;
                    EditorGUI.PropertyField(new Rect(position.x, y, position.width, h), child, true);
                    y += h;
                }
                EditorGUI.indentLevel--;
            }
            EditorGUI.EndProperty();
        }
    }

    [CustomPropertyDrawer(typeof(FlowNode))]
    public sealed class FlowNodeDrawer : PropertyDrawer
    {
        private static readonly string[] Fields = { "id", "scenePath", "resetStateOnEnter", "entryAssignments", "routes" };
        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = EditorGUIUtility.singleLineHeight;
            if (property.isExpanded)
                foreach (var field in Fields)
                    height += EditorGUIUtility.standardVerticalSpacing + EditorGUI.GetPropertyHeight(property.FindPropertyRelative(field), true);
            return height;
        }
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);
            var line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            string id = property.FindPropertyRelative("id").stringValue;
            var routes = property.FindPropertyRelative("routes");
            property.isExpanded = EditorGUI.Foldout(line, property.isExpanded,
                $"{(string.IsNullOrEmpty(id) ? "New node" : id)}  ({routes.arraySize} routes)", true);
            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                float y = line.yMax;
                foreach (var field in Fields)
                {
                    var child = property.FindPropertyRelative(field);
                    float h = EditorGUI.GetPropertyHeight(child, true);
                    y += EditorGUIUtility.standardVerticalSpacing;
                    EditorGUI.PropertyField(new Rect(position.x, y, position.width, h), child, true);
                    y += h;
                }
                EditorGUI.indentLevel--;
            }
            EditorGUI.EndProperty();
        }
    }

    [CustomEditor(typeof(SceneFlowGraph))]
    public sealed class SceneFlowGraphEditor : UnityEditor.Editor
    {
        private List<string> messages;
        public override void OnInspectorGUI()
        {
            EditorGUILayout.HelpBox("Nodes = scenes or logical situations. Routes = outgoing branches. First eligible route wins (top to bottom).", MessageType.Info);
            DrawDefaultInspector();
            EditorGUILayout.Space();
            var graph = (SceneFlowGraph)target;
            if (GUILayout.Button("Validate Flow")) messages = Validate(graph);
            if (messages != null)
            {
                if (messages.Count == 0) EditorGUILayout.HelpBox("No graph issues detected.", MessageType.Info);
                foreach (var msg in messages) EditorGUILayout.HelpBox(msg, MessageType.Warning);
            }
            using (new EditorGUI.DisabledScope(Application.isPlaying))
                if (GUILayout.Button("Install / Assign Manager in Current Scene")) Install(graph);
        }
        private static List<string> Validate(SceneFlowGraph graph)
        {
            var result = new List<string>();
            var ids = new HashSet<string>();
            var paths = new HashSet<string>();
            foreach (var n in graph.nodes)
            {
                if (n == null) { result.Add("Null node."); continue; }
                if (string.IsNullOrWhiteSpace(n.id)) result.Add("A node has an empty ID.");
                else if (!ids.Add(n.id)) result.Add("Duplicate node ID: " + n.id);
                if (string.IsNullOrEmpty(n.scenePath) || AssetDatabase.LoadAssetAtPath<SceneAsset>(n.scenePath) == null)
                    result.Add(n.id + ": assign a valid Scene asset.");
                else
                {
                    if (!paths.Add(n.scenePath)) result.Add(n.id + ": scene is shared by multiple nodes. Routed loads are fine; direct Play chooses the first matching node.");
                    if (SceneUtility.GetBuildIndexByScenePath(n.scenePath) < 0)
                        result.Add(n.id + ": verify this scene is included in your active Build Profile.");
                }
                if (n.routes == null) continue;
                foreach (var r in n.routes)
                {
                    if (r == null) continue;
                    if (!r.enabled) continue;
                    if (graph.FindNode(r.targetNode) == null) result.Add(n.id + ": missing route target " + r.targetNode);
                    if (r.trigger == FlowTrigger.Signal && string.IsNullOrWhiteSpace(r.eventKey)) result.Add(n.id + ": signal route needs an Event Key.");
                    if (r.conditions != null && r.conditions.Any(c => c == null || string.IsNullOrWhiteSpace(c.key))) result.Add(n.id + ": condition has a blank key.");
                }
            }
            return result;
        }
        private static void Install(SceneFlowGraph graph)
        {
            var scene = SceneManager.GetActiveScene();
            if (!scene.IsValid() || !scene.isLoaded) return;
            var manager = Object.FindObjectsByType<SceneFlowManager>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(m => m.gameObject.scene == scene);
            if (!manager)
            {
                // This must be a dedicated root object because it persists between scenes.
                var go = new GameObject("SceneFlowManager");
                Undo.RegisterCreatedObjectUndo(go, "Create Scene Flow Manager");
                SceneManager.MoveGameObjectToScene(go, scene);
                manager = Undo.AddComponent<SceneFlowManager>(go);
            }
            var so = new SerializedObject(manager);
            so.FindProperty("graph").objectReferenceValue = graph;
            so.ApplyModifiedProperties();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = manager.gameObject;
            Debug.Log("[SceneFlow] Assigned graph in " + scene.name + ". Save the scene.");
        }
    }

    [CustomEditor(typeof(SceneFlowManager))]
    public sealed class SceneFlowManagerEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();
            if (!Application.isPlaying) return;
            var manager = (SceneFlowManager)target;
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Live Flow", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Current node", manager.CurrentNodeId);
            EditorGUILayout.LabelField("Transitioning", manager.IsTransitioning.ToString());
            foreach (var pair in manager.State) EditorGUILayout.LabelField(pair.Key, pair.Value);
            Repaint();
        }
    }
}
