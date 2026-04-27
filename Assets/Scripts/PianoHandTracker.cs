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
    [SerializeField] private float hoverHeight = 0.005f;
    [SerializeField] private float horizontalMargin = 0.002f;

    [SerializeField] private float forceMultiplier = 4f;
    [SerializeField] private float minDownwardVelocity = 0.05f;

    private Rigidbody[] _keyRigidbodies;

    private static readonly OVRSkeleton.BoneId[] TipBones =
    {
        OVRSkeleton.BoneId.Hand_Thumb3,
        OVRSkeleton.BoneId.Hand_Index3,
        OVRSkeleton.BoneId.Hand_Middle3,
        OVRSkeleton.BoneId.Hand_Ring3,
        OVRSkeleton.BoneId.Hand_Pinky3,
    };

    // All keys in the octave
    private PianoKey[] _keys;

    private Dictionary<int, Vector3> _lastTipPositions = new Dictionary<int, Vector3>();

    // Track previous frame's contact state so we only call SetFingertipContact on changes
    // Key: unique fingertip id (hand * 10 + fingerIndex), Value: set of key indices in contact
    // private Dictionary<int, HashSet<int>> _previousContacts = new Dictionary<int, HashSet<int>>();

    private void Start()
    {
        if (pianoOctave != null)
        {
            _keys = pianoOctave.GetComponentsInChildren<PianoKey>();
            // This tracker owns all key input — disable physics trigger callbacks
            // on the keys so they don't double-fire on a real headset.
            // foreach (PianoKey key in _keys)
            //     key.UseTrackerOnly = true;

            _keyRigidbodies = new Rigidbody[_keys.Length];
            for (int i = 0; i < _keys.Length; i++) {
                _keyRigidbodies[i] = _keys[i].GetComponent<Rigidbody>();
            }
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
            Vector3 tipPos = Vector3.zero; // We will store the result here
            bool foundBone = false;

            foreach (OVRBone bone in bones)
            {
                if (bone.Id == targetId && bone.Transform != null)
                {
                    // 1. Get the joint position
                    Vector3 jointPos = bone.Transform.position;

                    // 2. Calculate the virtual tip position (Joint + Offset)
                    // Use 0.02f if your virtual hands look larger/longer than the real ones
                    tipPos = jointPos + (bone.Transform.forward * 0.018f); 

                    foundBone = true;
                    break;
                }
            }

            if (!foundBone) continue;
            int fingertipId = handIndex * 10 + fingerIdx;

            Vector3 velocity = Vector3.zero;
            if (_lastTipPositions.TryGetValue(fingertipId, out Vector3 lastPos)) {
                velocity = (tipPos - lastPos) / Time.deltaTime;
                if (velocity.magnitude > 5f) {
                    velocity = Vector3.zero;
                }
            }
            _lastTipPositions[fingertipId] = tipPos;

            if (velocity.y < -minDownwardVelocity)
            {
                for (int keyIdx = 0; keyIdx < _keys.Length; keyIdx++)
                {
                    if (IsInsidePressZone(_keys[keyIdx], tipPos))
                    {
                        Rigidbody rb = _keyRigidbodies[keyIdx];
                        if (rb != null)
                            rb.AddForce(Vector3.down * Mathf.Abs(velocity.y) * forceMultiplier, ForceMode.Force);
                    }
                }
            }

            // if (!_previousContacts.TryGetValue(fingertipId, out HashSet<int> prevSet))
            // {
            //     prevSet = new HashSet<int>();
            //     _previousContacts[fingertipId] = prevSet;
            // }

            // HashSet<int> currentSet = new HashSet<int>();

            // for (int keyIdx = 0; keyIdx < _keys.Length; keyIdx++)
            // {
            //     if (IsInsidePressZone(_keys[keyIdx], tipPos))
            //         currentSet.Add(keyIdx);
            // }

            // // Notify keys that gained contact this frame
            // foreach (int keyIdx in currentSet)
            // {
            //     if (!prevSet.Contains(keyIdx))
            //         _keys[keyIdx].SetFingertipContact(fingertipId, touching: true);
            // }

            // // Notify keys that lost contact this frame
            // foreach (int keyIdx in prevSet)
            // {
            //     if (!currentSet.Contains(keyIdx))
            //         _keys[keyIdx].SetFingertipContact(fingertipId, touching: false);
            // }

            // _previousContacts[fingertipId] = currentSet;
        }
    }

    private bool IsInsidePressZone(PianoKey key, Vector3 tipPos)
    {
        Collider col = key.GetComponent<Collider>();
        if (col == null) return false;

        Bounds b = key.GetRestBounds();

        float minX = b.min.x + horizontalMargin;
        float maxX = b.max.x - horizontalMargin;
        float minZ = b.min.z + horizontalMargin;
        float maxZ = b.max.z - horizontalMargin;

        if (tipPos.x < minX || tipPos.x > maxX) return false;
        if (tipPos.z < minZ || tipPos.z > maxZ) return false;

        // 2. Vertical Check
        float keyTopY = b.max.y;
        if (tipPos.y > keyTopY + hoverHeight) return false; 
        if (tipPos.y < keyTopY - 0.1f) return false;

        return true;
    }
}
