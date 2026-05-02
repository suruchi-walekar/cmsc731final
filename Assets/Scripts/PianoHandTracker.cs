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

    [SerializeField] private float forceMultiplier = 0.5f;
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

    // Key: fingertipId, Value: set of key indices held by that fingertip
    private Dictionary<int, HashSet<int>> _heldKeys = new Dictionary<int, HashSet<int>>();

    private void Start()
    {
        if (pianoOctave != null)
        {
            _keys = pianoOctave.GetComponentsInChildren<PianoKey>();

            _keyRigidbodies = new Rigidbody[_keys.Length];
            for (int i = 0; i < _keys.Length; i++) {
                _keyRigidbodies[i] = _keys[i].GetComponent<Rigidbody>();
            }

            // Prevent black keys from physically pushing white keys down
            for (int i = 0; i < _keys.Length; i++)
                for (int j = i + 1; j < _keys.Length; j++)
                    Physics.IgnoreCollision(
                        _keys[i].GetComponent<Collider>(),
                        _keys[j].GetComponent<Collider>()
                    );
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

        IList<OVRBone> bones = skeleton.Bones;
        if (bones == null || bones.Count == 0) return;

        for (int fingerIdx = 0; fingerIdx < TipBones.Length; fingerIdx++)
        {
            OVRSkeleton.BoneId targetId = TipBones[fingerIdx];
            Vector3 tipPos = Vector3.zero;
            bool foundBone = false;

            foreach (OVRBone bone in bones)
            {
                if (bone.Id == targetId && bone.Transform != null)
                {
                    Vector3 jointPos = bone.Transform.position;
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

            if (!_heldKeys.ContainsKey(fingertipId))
                _heldKeys[fingertipId] = new HashSet<int>();

            if (velocity.y < -minDownwardVelocity)
            {
                for (int keyIdx = 0; keyIdx < _keys.Length; keyIdx++)
                {
                    if (IsInsidePressZone(_keys[keyIdx], tipPos))
                    {
                        Rigidbody rb = _keyRigidbodies[keyIdx];
                        if (rb != null)
                        {
                            float clampedVelocity = Mathf.Clamp(Mathf.Abs(velocity.y), minDownwardVelocity, 0.3f);
                            rb.AddForce(Vector3.down * clampedVelocity * forceMultiplier, ForceMode.Force);
                            _keys[keyIdx].ApplyPress(clampedVelocity);
                        }
                        _heldKeys[fingertipId].Add(keyIdx);
                    }
                }
            }
            else
            {
                // Release keys no longer under this fingertip
                _heldKeys[fingertipId].RemoveWhere(keyIdx => !IsInsidePressZone(_keys[keyIdx], tipPos));
            }

            // Track all currently held keys across all fingertips
            foreach (int keyIdx in _heldKeys[fingertipId])
            {
                if (IsInsidePressZone(_keys[keyIdx], tipPos))
                {
                    PianoKey key = _keys[keyIdx];
                    Bounds restBounds = key.GetRestBounds();
                    
                    // How far below the key's rest surface is the fingertip?
                    float depthBelowSurface = restBounds.max.y - tipPos.y;
                    
                    // Convert that world-space depth into the key's local Y target
                    float targetLocalY = key.GetRestLocalY() - depthBelowSurface;
                    key.HoldAtDepth(targetLocalY);
                }
            }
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

        float keyTopY = b.max.y;
        if (tipPos.y > keyTopY + hoverHeight) return false; 
        if (tipPos.y < keyTopY - 0.1f) return false;

        return true;
    }
}