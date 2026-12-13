using UnityEngine;

// Add to the INVISIBLE click-zone created for a real scene clue.
// The actual clue prop never moves or changes size.
[DisallowMultipleComponent]
[RequireComponent(typeof(Collider))]
public sealed class P2WhiteboardClue : MonoBehaviour
{
    public string clueTitle = "CLUE";
    [Tooltip("Camera EYE pose for reading this clue. Move and rotate in Scene view.")]
    public Transform closeupViewPoint;
    [Tooltip("Owner of this click zone. Set by the Whiteboard editor tool.")]
    public P2WhiteboardInspect whiteboard;
}
