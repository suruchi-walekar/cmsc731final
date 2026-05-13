using UnityEngine;

public class HandTracker : MonoBehaviour
{
    [SerializeField] private OVRSkeleton skeleton;
    [SerializeField] private Rigidbody[] fingertips;
    [SerializeField] [Range(1, 10)] private int smoothFrames = 5;
    [SerializeField] private string handId = "L";

    private static readonly OVRSkeleton.BoneId[] TipBones =
    {
        OVRSkeleton.BoneId.XRHand_ThumbTip,
        OVRSkeleton.BoneId.XRHand_IndexTip,
        OVRSkeleton.BoneId.XRHand_MiddleTip,
        OVRSkeleton.BoneId.XRHand_RingTip,
        OVRSkeleton.BoneId.XRHand_LittleTip,
    };

    private Transform[] tipTransforms;
    private Vector3[][] positionBuffers;
    private Vector3[] smoothedPositions;
    private const float LowPassAlpha = 0.35f;
    public Vector3[] fingertipVelocities;

    private void Start() {
        for (int i = 0; i < fingertips.Length; i++)
            fingertips[i].gameObject.name = $"Finger_{i}_{handId}";
    }

    private void CacheTipTransforms()
    {
        tipTransforms = new Transform[TipBones.Length];
        for (int i = 0; i < TipBones.Length; i++)
            foreach (var bone in skeleton.Bones)
                if (bone.Id == TipBones[i])
                {
                    tipTransforms[i] = bone.Transform;
                    break;
                }

        positionBuffers = new Vector3[TipBones.Length][];
        for (int i = 0; i < TipBones.Length; i++)
            positionBuffers[i] = new Vector3[smoothFrames];

        smoothedPositions = new Vector3[TipBones.Length];
        for (int i = 0; i < TipBones.Length; i++)
            smoothedPositions[i] = tipTransforms[i].position;

        fingertipVelocities = new Vector3[TipBones.Length];
    }

    private void FixedUpdate()
    {
        if (tipTransforms == null)
        {
            if (skeleton.IsDataValid && skeleton.Bones.Count > 0)
                CacheTipTransforms();
            return;
        }
        for (int i = 0; i < fingertips.Length; i++) {
            Vector3 target = SmoothedPosition(i);
            fingertipVelocities[i] = (target - fingertips[i].position) / Time.fixedDeltaTime;
            fingertips[i].MovePosition(target);
        }
    }

    private Vector3 SmoothedPosition(int i)
    {
        smoothedPositions[i] = Vector3.Lerp(smoothedPositions[i], tipTransforms[i].position, LowPassAlpha);
        return smoothedPositions[i];
    }
}