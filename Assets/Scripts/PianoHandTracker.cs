// using System.Collections.Generic;
// using UnityEngine;

// public class PianoHandTracker : MonoBehaviour
// {
//     [Header("Hand Skeletons")]
//     [SerializeField] private OVRSkeleton leftHandSkeleton;
//     [SerializeField] private OVRSkeleton rightHandSkeleton;

//     [Header("Piano")]
//     [SerializeField] private GameObject pianoOctave;

//     [Header("Tuning")]
//     [SerializeField] private float hoverHeight = 0.01f;
//     [SerializeField] private float belowKeyDepth = 0.05f;
//     [SerializeField] private float reentryDeadZone = 0.12f;
//     [SerializeField] [Range(1, 6)] private int velocitySmoothFrames = 3;
//     [SerializeField] private float minDownwardVelocity = 0.05f;

//     private static readonly OVRSkeleton.BoneId[] TipBones =
//     {
//         OVRSkeleton.BoneId.Hand_Thumb3,
//         OVRSkeleton.BoneId.Hand_Index3,
//         OVRSkeleton.BoneId.Hand_Middle3,
//         OVRSkeleton.BoneId.Hand_Ring3,
//         OVRSkeleton.BoneId.Hand_Pinky3,
//     };

//     private PianoKey[] _keys;
//     private Rigidbody[] _keyRigidbodies;
//     private Rigidbody[] _fingerRigidbodies;

//     private readonly Dictionary<int, Queue<Vector3>> _positionHistory = new Dictionary<int, Queue<Vector3>>();
//     private readonly Dictionary<(int, int), bool> _wasInZone = new Dictionary<(int, int), bool>();
//     private readonly Dictionary<(int, int), float> _lastExitTime = new Dictionary<(int, int), float>();

//     private void Start()
//     {
//         if (pianoOctave != null)
//         {
//             _keys = pianoOctave.GetComponentsInChildren<PianoKey>();
//             _keyRigidbodies = new Rigidbody[_keys.Length];
//             for (int i = 0; i < _keys.Length; i++)
//                 _keyRigidbodies[i] = _keys[i].GetComponent<Rigidbody>();
//         }
//         else
//         {
//             Debug.LogWarning("[PianoHandTracker] pianoOctave is not assigned.");
//         }

//         // Finger Rigidbodies are set up once the skeletons are initialised.
//         // OVRSkeleton bones aren't populated in Start() yet, so we defer to the
//         // first Update() frame where bones are available.
//     }

//     private bool _fingersInitialised = false;

//     private void Update()
//     {
//         if (_keys == null || _keys.Length == 0) return;

//         if (!_fingersInitialised)
//             TryInitFingerRigidbodies();

//         ProcessSkeleton(leftHandSkeleton,  handIndex: 0);
//         ProcessSkeleton(rightHandSkeleton, handIndex: 1);
//     }

//     private void TryInitFingerRigidbodies()
//     {
//         // Wait until at least one skeleton has bones populated
//         OVRSkeleton ready = null;
//         if (leftHandSkeleton  != null && leftHandSkeleton.Bones  != null && leftHandSkeleton.Bones.Count  > 0) ready = leftHandSkeleton;
//         if (rightHandSkeleton != null && rightHandSkeleton.Bones != null && rightHandSkeleton.Bones.Count > 0) ready = rightHandSkeleton;
//         if (ready == null) return;

//         var rbs = new List<Rigidbody>();

//         foreach (OVRSkeleton skeleton in new[] { leftHandSkeleton, rightHandSkeleton })
//         {
//             if (skeleton == null) continue;
//             IList<OVRBone> bones = skeleton.Bones;
//             if (bones == null) continue;

//             foreach (OVRBone bone in bones)
//             {
//                 bool isTip = false;
//                 foreach (OVRSkeleton.BoneId tipId in TipBones)
//                     if (bone.Id == tipId) { isTip = true; break; }

//                 if (!isTip || bone.Transform == null) continue;

//                 Rigidbody rb = bone.Transform.GetComponent<Rigidbody>();
//                 if (rb == null)
//                     rb = bone.Transform.gameObject.AddComponent<Rigidbody>();

//                 rb.useGravity = false;
//                 // Kinematic: the finger is driven by hand tracking, not physics.
//                 // It will still push non-kinematic keys via collision, but won't
//                 // receive reaction forces or get launched by the key spring.
//                 rb.isKinematic = true;
//                 rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

//                 rbs.Add(rb);
//             }
//         }

//         _fingerRigidbodies = rbs.ToArray();
//         _fingersInitialised = true;
//     }

//     private void ProcessSkeleton(OVRSkeleton skeleton, int handIndex)
//     {
//         if (skeleton == null) return;

//         IList<OVRBone> bones = skeleton.Bones;
//         if (bones == null || bones.Count == 0) return;

//         for (int fingerIdx = 0; fingerIdx < TipBones.Length; fingerIdx++)
//         {
//             OVRSkeleton.BoneId targetId = TipBones[fingerIdx];
//             Vector3 tipPos = Vector3.zero;
//             bool foundBone = false;

//             foreach (OVRBone bone in bones)
//             {
//                 if (bone.Id != targetId || bone.Transform == null) continue;
//                 tipPos = bone.Transform.position;
//                 foundBone = true;
//                 break;
//             }

//             if (!foundBone) continue;

//             int fingertipId = handIndex * 10 + fingerIdx;

//             if (!_positionHistory.TryGetValue(fingertipId, out Queue<Vector3> history))
//             {
//                 history = new Queue<Vector3>();
//                 _positionHistory[fingertipId] = history;
//             }
//             history.Enqueue(tipPos);
//             while (history.Count > velocitySmoothFrames + 1)
//                 history.Dequeue();

//             Vector3 smoothVelocity = Vector3.zero;
//             if (history.Count >= 2)
//             {
//                 Vector3[] buf = history.ToArray();
//                 float dt = Time.deltaTime * (buf.Length - 1);
//                 if (dt > 0f)
//                     smoothVelocity = (buf[buf.Length - 1] - buf[0]) / dt;
//             }

//             int closestKeyIdx = FindClosestKeyInRange(tipPos);

//             for (int keyIdx = 0; keyIdx < _keys.Length; keyIdx++)
//             {
//                 var pair = (fingertipId, keyIdx);
//                 _wasInZone.TryGetValue(pair, out bool inZonePrev);

//                 bool inZoneNow = (keyIdx == closestKeyIdx) && IsInVerticalRange(_keys[keyIdx], tipPos);

//                 if (inZonePrev && !inZoneNow)
//                     _lastExitTime[pair] = Time.time;

//                 // Kinematic finger collision handles the actual key movement.
//                 // The tracker's job here is only press/release state for audio,
//                 // using velocity + zone entry as the trigger signal.
//                 if (inZoneNow && !inZonePrev)
//                 {
//                     _lastExitTime.TryGetValue(pair, out float exitTime);
//                     bool inDeadZone = (Time.time - exitTime) < reentryDeadZone;

//                     if (!inDeadZone && smoothVelocity.y < -minDownwardVelocity)
//                         _keys[keyIdx].TriggerPress();
//                 }

//                 if (!inZoneNow && inZonePrev)
//                     _keys[keyIdx].TriggerRelease();

//                 _wasInZone[pair] = inZoneNow;
//             }
//         }
//     }

//     private int FindClosestKeyInRange(Vector3 tipPos)
//     {
//         int best = -1;
//         float bestDist = float.MaxValue;

//         for (int i = 0; i < _keys.Length; i++)
//         {
//             Bounds b = _keys[i].GetRestBounds();
//             if (tipPos.x < b.min.x || tipPos.x > b.max.x) continue;
//             if (tipPos.z < b.min.z || tipPos.z > b.max.z) continue;

//             float dist = Mathf.Abs(tipPos.x - b.center.x) + Mathf.Abs(tipPos.z - b.center.z);
//             if (dist < bestDist)
//             {
//                 bestDist = dist;
//                 best = i;
//             }
//         }

//         return best;
//     }

//     private bool IsInVerticalRange(PianoKey key, Vector3 tipPos)
//     {
//         Bounds b = key.GetRestBounds();
//         float keyTopY = b.max.y;
//         return tipPos.y <= keyTopY + hoverHeight && tipPos.y >= keyTopY - belowKeyDepth;
//     }
// }