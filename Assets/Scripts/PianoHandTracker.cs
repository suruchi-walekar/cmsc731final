using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attach to any persistent GameObject (e.g. OVRCameraRig or a dedicated Manager).
///
/// Each frame this script reads the fingertip bone positions from both OVRSkeleton
/// components (left and right hand) and checks whether any fingertip is inside a
/// piano key's press zone. This works with the Meta XR Simulator and on-device
/// without relying on physics capsules.
///
/// The "press zone" is the key's BoxCollider footprint (X/Z) extended slightly
/// upward by hoverHeight — so the note triggers as soon as the fingertip
/// reaches the key surface level.
/// </summary>
public class PianoHandTracker : MonoBehaviour
{
    [Header("Hand Skeletons")]
    [Tooltip("OVRSkeleton on the left hand prefab.")]
    [SerializeField] private OVRSkeleton leftHandSkeleton;
    [Tooltip("OVRSkeleton on the right hand prefab.")]
    [SerializeField] private OVRSkeleton rightHandSkeleton;

    [Header("Piano")]
    [Tooltip("The PianoOctave parent GameObject. All PianoKey children are found automatically.")]
    [SerializeField] private GameObject pianoOctave;

    [Header("Tuning")]
    [Tooltip("How far above the key surface (meters) to start detecting contact.")]
    [SerializeField] private float hoverHeight = 0.02f;

    // Fingertip BoneIds we care about
    private static readonly OVRSkeleton.BoneId[] TipBones =
    {
        OVRSkeleton.BoneId.Hand_ThumbTip,
        OVRSkeleton.BoneId.Hand_IndexTip,
        OVRSkeleton.BoneId.Hand_MiddleTip,
        OVRSkeleton.BoneId.Hand_RingTip,
        OVRSkeleton.BoneId.Hand_PinkyTip,
    };

    // All keys in the octave
    private PianoKey[] _keys;

    // Track previous frame's contact state so we only call SetFingertipContact on changes
    // Key: unique fingertip id (hand * 10 + fingerIndex), Value: set of key indices in contact
    private Dictionary<int, HashSet<int>> _previousContacts = new Dictionary<int, HashSet<int>>();

    private void Start()
    {
        if (pianoOctave != null)
        {
            _keys = pianoOctave.GetComponentsInChildren<PianoKey>();
            // This tracker owns all key input — disable physics trigger callbacks
            // on the keys so they don't double-fire on a real headset.
            foreach (PianoKey key in _keys)
                key.UseTrackerOnly = true;
        }
        else
        {
            Debug.LogWarning("[PianoHandTracker] pianoOctave is not assigned.");
        }
    }

    private void Update()
    {
        if (_keys == null || _keys.Length == 0) return;

        ProcessSkeleton(leftHandSkeleton,  handIndex: 0);
        ProcessSkeleton(rightHandSkeleton, handIndex: 1);
    }

    private void ProcessSkeleton(OVRSkeleton skeleton, int handIndex)
    {
        if (skeleton == null) return;

        // OVRSkeleton.Bones is only populated once tracking is initialised
        IList<OVRBone> bones = skeleton.Bones;
        if (bones == null || bones.Count == 0) return;

        for (int fingerIdx = 0; fingerIdx < TipBones.Length; fingerIdx++)
        {
            OVRSkeleton.BoneId targetId = TipBones[fingerIdx];
            Transform tipTransform = null;

            foreach (OVRBone bone in bones)
            {
                if (bone.Id == targetId && bone.Transform != null)
                {
                    tipTransform = bone.Transform;
                    break;
                }
            }

            if (tipTransform == null) continue;

            Vector3 tipPos = tipTransform.position;
            int fingertipId = handIndex * 10 + fingerIdx;

            if (!_previousContacts.TryGetValue(fingertipId, out HashSet<int> prevSet))
            {
                prevSet = new HashSet<int>();
                _previousContacts[fingertipId] = prevSet;
            }

            HashSet<int> currentSet = new HashSet<int>();

            for (int keyIdx = 0; keyIdx < _keys.Length; keyIdx++)
            {
                if (IsInsidePressZone(_keys[keyIdx], tipPos))
                    currentSet.Add(keyIdx);
            }

            // Notify keys that gained contact this frame
            foreach (int keyIdx in currentSet)
            {
                if (!prevSet.Contains(keyIdx))
                    _keys[keyIdx].SetFingertipContact(fingertipId, touching: true);
            }

            // Notify keys that lost contact this frame
            foreach (int keyIdx in prevSet)
            {
                if (!currentSet.Contains(keyIdx))
                    _keys[keyIdx].SetFingertipContact(fingertipId, touching: false);
            }

            _previousContacts[fingertipId] = currentSet;
        }
    }

    private bool IsInsidePressZone(PianoKey key, Vector3 tipPos)
    {
        Collider col = key.GetComponent<Collider>();
        if (col == null) return false;

        Bounds b = col.bounds;

        // Check X and Z are within the key's footprint
        if (tipPos.x < b.min.x || tipPos.x > b.max.x) return false;
        if (tipPos.z < b.min.z || tipPos.z > b.max.z) return false;

        // Check Y: fingertip must be at or just above the key surface, not below it
        float keyTopY = b.max.y;
        if (tipPos.y < b.min.y) return false;           // fingertip is below the key entirely
        if (tipPos.y > keyTopY + hoverHeight) return false; // fingertip is too far above

        return true;
    }
}
