using System;
using System.Collections.Generic;
using UnityEngine;

namespace Houston.SceneFlow
{
    public enum FlowTrigger { Signal, OnEnter, AfterSeconds, StateChanged }
    public enum FlowComparison { Equals, NotEquals, Exists, NotExists, Greater, GreaterOrEqual, Less, LessOrEqual }
    public enum FlowConditionMode { All, Any }

    // Editor drawers allow dragging an actual Scene asset and selecting a node ID.
    public sealed class FlowScenePathAttribute : PropertyAttribute { }
    public sealed class FlowNodeIdAttribute : PropertyAttribute { }

    [Serializable]
    public class FlowValue
    {
        public string key;
        public string value;
        public FlowValue() { }
        public FlowValue(string key, string value) { this.key = key; this.value = value; }
    }

    [Serializable]
    public class FlowCondition
    {
        public string key;
        public FlowComparison comparison = FlowComparison.Equals;
        public string value;
        internal bool Test(Dictionary<string, string> state)
        {
            if (string.IsNullOrWhiteSpace(key)) return false;
            bool exists = state.TryGetValue(key, out var actual);
            switch (comparison)
            {
                case FlowComparison.Exists: return exists;
                case FlowComparison.NotExists: return !exists;
                case FlowComparison.Equals: return exists && string.Equals(actual, value ?? "", StringComparison.Ordinal);
                case FlowComparison.NotEquals: return exists && !string.Equals(actual, value ?? "", StringComparison.Ordinal);
            }
            if (!exists || !double.TryParse(actual, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var a) ||
                !double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var b) ||
                double.IsNaN(a) || double.IsNaN(b)) return false;
            switch (comparison)
            {
                case FlowComparison.Greater: return a > b;
                case FlowComparison.GreaterOrEqual: return a >= b;
                case FlowComparison.Less: return a < b;
                case FlowComparison.LessOrEqual: return a <= b;
                default: return false;
            }
        }
    }

    [Serializable]
    public class FlowRoute
    {
        public string displayName = "New route";
        public bool enabled = true;
        [FlowNodeId] public string targetNode;
        public FlowTrigger trigger = FlowTrigger.Signal;
        [Tooltip("Signal: exact event name. StateChanged: changed key (blank = any key). Ignored for other triggers.")]
        public string eventKey;
        [Min(0), Tooltip("Used only by AfterSeconds. Counts unscaled seconds after the scene is ready.")]
        public float delaySeconds = 3f;
        public FlowConditionMode conditionMode = FlowConditionMode.All;
        [Tooltip("Empty conditions means unconditional. All = AND, Any = OR.")]
        public List<FlowCondition> conditions = new List<FlowCondition>();
        [Tooltip("Write these values before loading the destination.")]
        public List<FlowValue> assignments = new List<FlowValue>();
        public bool useFade = true;
        public bool resetTimeScale = true;

        internal bool ConditionsPass(Dictionary<string, string> state)
        {
            if (conditions == null || conditions.Count == 0) return true;
            foreach (var c in conditions)
            {
                bool pass = c != null && c.Test(state);
                if (conditionMode == FlowConditionMode.All && !pass) return false;
                if (conditionMode == FlowConditionMode.Any && pass) return true;
            }
            return conditionMode == FlowConditionMode.All;
        }
    }

    [Serializable]
    public class FlowNode
    {
        [Tooltip("Stable unique ID. Routes point to this ID, not to the scene name.")]
        public string id = "";
        [FlowScenePath] public string scenePath;
        [Tooltip("Clear run state and restore graph defaults when this node opens (e.g. main menu).")]
        public bool resetStateOnEnter;
        public List<FlowValue> entryAssignments = new List<FlowValue>();
        [Tooltip("First eligible route wins, from top to bottom. Put specific conditions above fallbacks.")]
        public List<FlowRoute> routes = new List<FlowRoute>();
    }

    [CreateAssetMenu(fileName = "HOUSTON_SceneFlow", menuName = "HOUSTON/Scene Flow Graph")]
    public class SceneFlowGraph : ScriptableObject
    {
        public List<FlowValue> defaultState = new List<FlowValue>();
        [Tooltip("Add as many nodes/scenes and outgoing routes as needed.")]
        public List<FlowNode> nodes = new List<FlowNode>();
        public FlowNode FindNode(string id)
        {
            if (string.IsNullOrEmpty(id) || nodes == null) return null;
            return nodes.Find(n => n != null && n.id == id);
        }
        public FlowNode FindScene(string path)
        {
            if (string.IsNullOrEmpty(path) || nodes == null) return null;
            return nodes.Find(n => n != null && n.scenePath == path);
        }
    }
}
