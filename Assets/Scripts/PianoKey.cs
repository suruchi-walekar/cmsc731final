using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(AudioSource))]
[RequireComponent(typeof(Rigidbody))]
public class PianoKey : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] public string noteName = "C4";

    [Header("Audio")]
    [SerializeField] public AudioClip noteClip;
    [SerializeField] public int semitonesFromC4 = 0;

    [Header("Key Feel")]
    [SerializeField] private float pressDepth = 0.008f;
    [SerializeField] private float springStrength = 25f;

    private static readonly List<AudioSource> _activeVoices = new List<AudioSource>();
    private const int MaxVoices = 16;

    private Vector3 _restLocalPos;
    private bool _isPressed;
    private AudioSource _audio;
    private BoxCollider _collider;
    private Rigidbody _rb;

    private void Awake()
    {
        _collider = GetComponent<BoxCollider>();
        _collider.isTrigger = false;

        _audio = GetComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.loop = false;
        _audio.spatialBlend = 1f;
        _audio.volume = 0.75f;
        _audio.priority = 64;

        _rb = GetComponent<Rigidbody>();
        _rb.useGravity = false;
        _rb.isKinematic = false;
        _rb.mass = 0.1f;
        _rb.linearDamping = 8f;
        _rb.angularDamping = float.MaxValue;
        _rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        _rb.constraints = RigidbodyConstraints.FreezeAll & ~RigidbodyConstraints.FreezePositionY;
    }

    private void Start()
    {
        _restLocalPos = transform.localPosition;
    }

    private void FixedUpdate()
    {
        float displacement = _restLocalPos.y - transform.localPosition.y;

        _rb.AddForce(Vector3.up * displacement * springStrength, ForceMode.Force);

        if (displacement > pressDepth)
        {
            Vector3 p = transform.localPosition;
            p.y = _restLocalPos.y - pressDepth;
            transform.localPosition = p;
            if (_rb.linearVelocity.y < 0f)
                _rb.linearVelocity = Vector3.zero;
        }

        if (displacement < 0f)
        {
            Vector3 p = transform.localPosition;
            p.y = _restLocalPos.y;
            transform.localPosition = p;
            if (_rb.linearVelocity.y > 0f)
                _rb.linearVelocity = Vector3.zero;
        }
    }

    // Called by PianoHandTracker on zone entry with sufficient downward velocity
    public void TriggerPress()
    {
        if (_isPressed) return;
        _isPressed = true;
        if (_audio.clip != null)
            PlayNote();
    }

    // Called by PianoHandTracker when finger leaves the zone
    public void TriggerRelease()
    {
        _isPressed = false;
    }

    private void PlayNote()
    {
        _activeVoices.RemoveAll(a => a == null || !a.isPlaying);
        if (_activeVoices.Count >= MaxVoices)
        {
            _activeVoices[0].Stop();
            _activeVoices.RemoveAt(0);
        }
        _audio.PlayOneShot(_audio.clip);
        _activeVoices.Add(_audio);
    }

    public void SetBaseClip(AudioClip baseClip)
    {
        if (noteClip != null) return;
        var audio = GetComponent<AudioSource>();
        audio.clip = baseClip;
        audio.pitch = Mathf.Pow(2f, semitonesFromC4 / 12f);
    }

    public void SetNoteClip(AudioClip clip)
    {
        noteClip = clip;
        var audio = GetComponent<AudioSource>();
        audio.clip = clip;
        audio.pitch = 1f;
    }

    public Bounds GetRestBounds()
    {
        Vector3 worldRestPos = transform.parent != null
            ? transform.parent.TransformPoint(_restLocalPos)
            : _restLocalPos;

        Vector3 worldCenter = worldRestPos + transform.rotation * Vector3.Scale(_collider.center, transform.lossyScale);
        Vector3 worldSize   = Vector3.Scale(_collider.size, transform.lossyScale);

        return new Bounds(worldCenter, worldSize);
    }

    public bool IsPressed => _isPressed;
}