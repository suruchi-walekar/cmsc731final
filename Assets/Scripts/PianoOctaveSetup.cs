using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// Attach to the PianoOctave parent GameObject.
///
/// Click "Setup Keys" in the Inspector context menu (the three-dot "⋮" button
/// at the top-right of this component) to automatically:
///   1. Add a PianoKey component to every direct child that doesn't already have one.
///   2. Assign the correct noteName and semitonesFromC4 to each key based on its GameObject name.
///   3. (Optional) Distribute per-key AudioClips from the noteClips array, OR
///      push the baseClip to all keys for pitch-shifting mode.
///
/// Key name → note mapping assumes the standard naming from the scene:
///   White keys: C, D, E, F, G, A, B, C2
///   Black keys: C#, D#, F#, G#, A#
/// </summary>
public class PianoOctaveSetup : MonoBehaviour
{
    [Header("Audio — choose ONE option")]

    [Tooltip("Option A: One AudioClip per key, in chromatic order starting from C4.\n" +
             "Order: C, C#, D, D#, E, F, F#, G, G#, A, A#, B, C5\n" +
             "Leave empty to use Option B.")]
    [SerializeField] private AudioClip[] noteClips;

    [Tooltip("Option B: A single middle-C (C4) recording. Each key's pitch is " +
             "calculated automatically from its semitone offset.")]
    [SerializeField] private AudioClip baseClip;

    // Maps GameObject name → (display name, semitones from C4)
    // C4 = 0, C#4 = 1, D4 = 2, D#4 = 3, E4 = 4, F4 = 5, F#4 = 6,
    // G4 = 7, G#4 = 8, A4 = 9, A#4 = 10, B4 = 11, C5 = 12
    private static readonly (string goName, string noteName, int semitones)[] NoteMap =
    {
        ("C",   "C4",  0),
        ("C#",  "C#4", 1),
        ("D",   "D4",  2),
        ("D#",  "D#4", 3),
        ("E",   "E4",  4),
        ("F",   "F4",  5),
        ("F#",  "F#4", 6),
        ("G",   "G4",  7),
        ("G#",  "G#4", 8),
        ("A",   "A4",  9),
        ("A#",  "A#4", 10),
        ("B",   "B4",  11),
        ("C2",  "C5",  12),
    };

    [ContextMenu("Setup Keys")]
    public void SetupKeys()
    {
        int chromaIndex = 0; // index into noteClips array (chromatic order)

        foreach (Transform child in transform)
        {
            // Find the matching note entry for this child's name
            string goName = child.gameObject.name;
            (string goName, string noteName, int semitones) entry = default;
            bool found = false;

            foreach (var e in NoteMap)
            {
                if (e.goName == goName)
                {
                    entry = e;
                    found = true;
                    break;
                }
            }

            if (!found)
            {
                Debug.LogWarning($"[PianoOctaveSetup] No note mapping found for child '{goName}'. Skipping.");
                continue;
            }

            // Add PianoKey if missing
            PianoKey key = child.GetComponent<PianoKey>();
            if (key == null)
            {
#if UNITY_EDITOR
                key = Undo.AddComponent<PianoKey>(child.gameObject);
#else
                key = child.gameObject.AddComponent<PianoKey>();
#endif
            }

            // Set note identity
            key.noteName = entry.noteName;
            key.semitonesFromC4 = entry.semitones;

            var audioSource = child.GetComponent<AudioSource>();
            if (audioSource != null)
            {
                audioSource.playOnAwake = false;
                audioSource.volume = 0.75f;
                audioSource.priority = 64;
            }

            // Assign audio
            if (noteClips != null && noteClips.Length > 0)
            {
                // Option A: per-key clips in chromatic order
                if (chromaIndex < noteClips.Length && noteClips[chromaIndex] != null)
                    key.SetNoteClip(noteClips[chromaIndex]);
            }
            else if (baseClip != null)
            {
                // Option B: pitch-shift from base clip
                key.SetBaseClip(baseClip);
            }

            chromaIndex++;

#if UNITY_EDITOR
            EditorUtility.SetDirty(child.gameObject);
#endif
        }

        Debug.Log($"[PianoOctaveSetup] Setup complete — {transform.childCount} keys processed.");

#if UNITY_EDITOR
        EditorUtility.SetDirty(gameObject);
#endif
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // Warn if both options are filled in
        if (noteClips != null && noteClips.Length > 0 && baseClip != null)
        {
            Debug.LogWarning("[PianoOctaveSetup] Both noteClips and baseClip are assigned. " +
                             "noteClips (Option A) will take priority.");
        }
    }
#endif
}
