using UnityEngine;

public class FingertipFollower : MonoBehaviour
{
    [SerializeField] private OVRSkeleton skeleton;
    [SerializeField] private Rigidbody[] fingertips;

    private static readonly OVRSkeleton.BoneId[] TipBones =
    {
        OVRSkeleton.BoneId.XRHand_ThumbTip,
        OVRSkeleton.BoneId.XRHand_IndexTip,
        OVRSkeleton.BoneId.XRHand_MiddleTip,
        OVRSkeleton.BoneId.XRHand_RingTip,
        OVRSkeleton.BoneId.XRHand_LittleTip,
    };

    private Transform[] tipTransforms;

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
            fingertips[i].MovePosition(tipTransforms[i].position);
    }
}