using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class PianoOctaveSetup : MonoBehaviour
{
    
    [ContextMenu("Setup Keys")]
    public void SetupKeys()
    {
        int index = 0;

        foreach (Transform child in transform)
        {
            // 1. Ensure PianoKey exists
            PianoKey key = child.GetComponent<PianoKey>();
            if (key == null)
            {
                #if UNITY_EDITOR
                key = Undo.AddComponent<PianoKey>(child.gameObject);
                #else
                key = child.gameObject.AddComponent<PianoKey>();
                #endif
            }

            // 2. Ensure AudioSource exists
            AudioSource audioSource = child.GetComponent<AudioSource>();
            if (audioSource == null) 
            {
                audioSource = child.gameObject.AddComponent<AudioSource>();
            }
            audioSource.playOnAwake = false;
            audioSource.pitch = 1f; // Reset pitch to normal

            index++;

            #if UNITY_EDITOR
            EditorUtility.SetDirty(child.gameObject);
            #endif
        }

        Debug.Log($"[PianoOctaveSetup] Assigned {index} unique clips.");
    }
}