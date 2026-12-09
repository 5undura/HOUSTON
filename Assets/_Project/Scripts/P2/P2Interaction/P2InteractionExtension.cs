using UnityEngine;

// Optional extension point for future unique puzzle/monitor interactions.
// Attach a derived MonoBehaviour to the same GameObject as P2Interactable.
// The shared interaction system never has to be rewritten for puzzle-specific behavior.
public abstract class P2InteractionExtension : MonoBehaviour
{
    public virtual void OnFocusBegin(P2Interactable owner) { }
    public virtual void OnFocusReady(P2Interactable owner) { }
    public virtual void OnFocusUpdate(P2Interactable owner, float deltaTime, float infection01) { }
    public virtual void OnFocusEnd(P2Interactable owner) { }
    public virtual void OnPuzzleCompleted(P2Interactable owner) { }
}
