using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Houston.SceneFlow.EditorTools
{
    public static class SceneFlowExample
    {
        [MenuItem("Tools/HOUSTON/Scene Flow/Create Example Graph")]
        private static void CreateExample()
        {
            string path = EditorUtility.SaveFilePanelInProject("Create HOUSTON flow graph", "HOUSTON_SceneFlow", "asset", "Choose where to save the editable flow graph.");
            if (string.IsNullOrEmpty(path)) return;
            // Never replace an existing graph.
            path = AssetDatabase.GenerateUniqueAssetPath(path);
            var graph = ScriptableObject.CreateInstance<SceneFlowGraph>();
            graph.defaultState = new List<FlowValue>
            {
                new FlowValue("role", "none"), new FlowValue("p1.choice", "unset"),
                new FlowValue("p2.choice", "unset"), new FlowValue("ending.variant", "none"),
                new FlowValue("p1.dead", "false"), new FlowValue("p2.dead", "false")
            };
            var menu = Node("MAIN_MENU", Route("Start game", "START", "INTRO"));
            menu.resetStateOnEnter = true;
            graph.nodes.Add(menu);
            graph.nodes.Add(Node("INTRO", Route("Intro completed", "INTRO_DONE", "PLAYER_SELECT"), Route("Skip", "SKIP", "PLAYER_SELECT")));
            graph.nodes.Add(Node("PLAYER_SELECT", Route("Choose P1", "SELECT_P1", "P1_CUTSCENE"), Route("Choose P2", "SELECT_P2", "P2_CUTSCENE"), Route("Back", "RETURN_MENU", "MAIN_MENU")));
            AddPlayer(graph, "P1", "p1");
            AddPlayer(graph, "P2", "p2");
            AssetDatabase.CreateAsset(graph, path);
            AssetDatabase.SaveAssets();
            Selection.activeObject = graph;
            EditorGUIUtility.PingObject(graph);
            Debug.Log("[SceneFlow] Example created. Assign each node's Scene Path in the Inspector, then Validate Flow.");
        }
        private static void AddPlayer(SceneFlowGraph graph, string player, string key)
        {
            var cutscene = Node(player + "_CUTSCENE", Route("Cutscene completed", "CUTSCENE_DONE", player + "_GAME"), Route("Skip", "SKIP", player + "_GAME"));
            cutscene.entryAssignments.Add(new FlowValue("role", player));
            graph.nodes.Add(cutscene);
            var death = Route("Final death", "DIED", player + "_DEATH");
            death.assignments.Add(new FlowValue(key + ".dead", "true"));
            var endingA = Route("Ending A", "FINISH", player + "_END_A"); endingA.conditions.Add(Is(key + ".choice", "A"));
            var endingB = Route("Ending B", "FINISH", player + "_END_B"); endingB.conditions.Add(Is(key + ".choice", "B"));
            var game = Node(player + "_GAME", death, endingA, endingB, Route("Return to menu", "RETURN_MENU", "MAIN_MENU"));
            game.entryAssignments.Add(new FlowValue("role", player));
            graph.nodes.Add(game);
            var retry = Route("Retry game", "RETRY", player + "_GAME");
            retry.assignments.Add(new FlowValue(key + ".dead", "false"));
            retry.assignments.Add(new FlowValue(key + ".choice", "unset"));
            graph.nodes.Add(Node(player + "_DEATH", retry, Route("Return to menu", "RETURN_MENU", "MAIN_MENU")));
            foreach (string variant in new[] { "A", "B" })
            {
                var ending = Node(player + "_END_" + variant, Route("Credits finished", "CREDITS_DONE", "MAIN_MENU"), Route("Return to menu", "RETURN_MENU", "MAIN_MENU"));
                ending.entryAssignments.Add(new FlowValue("role", player));
                ending.entryAssignments.Add(new FlowValue("ending.variant", variant));
                graph.nodes.Add(ending);
            }
        }
        private static FlowNode Node(string id, params FlowRoute[] routes) => new FlowNode { id = id, routes = new List<FlowRoute>(routes) };
        private static FlowRoute Route(string name, string signal, string target) => new FlowRoute { displayName = name, eventKey = signal, targetNode = target, trigger = FlowTrigger.Signal };
        private static FlowCondition Is(string key, string value) => new FlowCondition { key = key, comparison = FlowComparison.Equals, value = value };
    }
}
