using UnityEngine;

public class GrabTable : MonoBehaviour
{
    [SerializeField] private GameObject pianoOctave;
    [SerializeField] private OVRHand leftHand;
    [SerializeField] private OVRHand rightHand;
    [SerializeField] private float grabReach = 0.25f;

    private bool _isGrabbed;
    private OVRHand _grabbingHand;
    private Vector3 _grabOffset;
    private Vector3 _octaveOffset;
    private Quaternion _lockedRotation;

    private void Start()
    {
        _lockedRotation = transform.rotation;
        if (pianoOctave != null)
            _octaveOffset = pianoOctave.transform.position - transform.position;
    }

    private void Update()
    {
        if (_isGrabbed) 
            UpdateGrab();
        else 
            CheckForGrab();
        transform.rotation = _lockedRotation;
    }

    private void CheckForGrab()
    {
        TryBeginGrab(leftHand);
        TryBeginGrab(rightHand);
    }

    private void TryBeginGrab(OVRHand hand)
    {
        if (hand == null) 
            return;
        if (!hand.GetFingerIsPinching(OVRHand.HandFinger.Index)) 
            return;
        if (Vector3.Distance(hand.transform.position, transform.position) > grabReach) 
            return;
        _isGrabbed = true;
        _grabbingHand = hand;
        _grabOffset = transform.position - hand.transform.position;
    }

    private void UpdateGrab()
    {
        if (_grabbingHand == null)
        { 
            Drop(); 
            return; 
        }
        if (!_grabbingHand.GetFingerIsPinching(OVRHand.HandFinger.Index)) 
        { 
            Drop(); 
            return; 
        }
        transform.position = _grabbingHand.transform.position + _grabOffset;
        if (pianoOctave != null)
            pianoOctave.transform.position = transform.position + _octaveOffset;
    }

    private void Drop()
    {
        _isGrabbed = false;
        _grabbingHand = null;
    }
}