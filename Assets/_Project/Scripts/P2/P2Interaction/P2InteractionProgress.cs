using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

// Scene-session puzzle flags. An object's Required Flags determine when it can be used.
// Future save/load systems can store and restore these string IDs.
public class P2InteractionProgress : MonoBehaviour
{
    [Tooltip("Flags already unlocked when this scene begins.")]
    [SerializeField] private string[] initiallyUnlockedFlags = new string[0];
    [SerializeField] private UnityEvent onProgressChanged;

    private readonly HashSet<string> unlocked = new HashSet<string>(StringComparer.Ordinal);
    public event Action<string> FlagUnlocked;

    private void Awake()
    {
        foreach (string id in initiallyUnlockedFlags)
        {
            if (!string.IsNullOrWhiteSpace(id))
                unlocked.Add(id.Trim());
        }
    }

    public bool HasFlag(string id)
    {
        return !string.IsNullOrWhiteSpace(id) && unlocked.Contains(id.Trim());
    }

    // Can be bound directly to a Unity Button / puzzle's OnSolved() UnityEvent.
    public void UnlockFlag(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        id = id.Trim();
        if (!unlocked.Add(id)) return;
        FlagUnlocked?.Invoke(id);
        onProgressChanged?.Invoke();
    }

    public void LockFlag(string id)
    {
        if (string.IsNullOrWhiteSpace(id)) return;
        if (unlocked.Remove(id.Trim()))
            onProgressChanged?.Invoke();
    }

    public bool MeetsRequirements(string[] requiredFlags, bool requireAll)
    {
        if (requiredFlags == null || requiredFlags.Length == 0) return true;
        if (requireAll)
        {
            foreach (string flag in requiredFlags)
                if (!HasFlag(flag)) return false;
            return true;
        }

        foreach (string flag in requiredFlags)
            if (HasFlag(flag)) return true;
        return false;
    }
}
