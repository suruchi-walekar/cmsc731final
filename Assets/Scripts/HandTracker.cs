using UnityEngine;

public class HandTracker : MonoBehaviour
{
    [SerializeField] private OVRSkeleton skeleton;
    [SerializeField] private Rigidbody[] fingertips;
    [SerializeField] [Range(1, 10)] private int smoothFrames = 5;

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
    private int[] bufferCounts;
    private int[] bufferHeads;

    private void Start() {
        for (int i = 0; i < fingertips.Length; i++)
            fingertips[i].gameObject.name = $"Finger_{i}";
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
        bufferCounts    = new int[TipBones.Length];
        bufferHeads     = new int[TipBones.Length];
        for (int i = 0; i < TipBones.Length; i++)
            positionBuffers[i] = new Vector3[smoothFrames];
    }

    private void FixedUpdate()
    {
        if (tipTransforms == null)
        {
            if (skeleton.IsDataValid && skeleton.Bones.Count > 0)
                CacheTipTransforms();
            return;
        }
        for (int i = 0; i < fingertips.Length; i++)
            fingertips[i].MovePosition(SmoothedPosition(i));
    }

    private Vector3 SmoothedPosition(int i)
    {
        var buf   = positionBuffers[i];
        int head  = bufferHeads[i];
        buf[head] = tipTransforms[i].position;
        bufferHeads[i]  = (head + 1) % buf.Length;
        if (bufferCounts[i] < buf.Length) bufferCounts[i]++;

        Vector3 sum = Vector3.zero;
        for (int j = 0; j < bufferCounts[i]; j++)
            sum += buf[j];
        return sum / bufferCounts[i];
    }
}