using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attach to each piano key GameObject. The key's BoxCollider is set to a trigger
/// at runtime so that OVRSkeleton physics capsules (from hand tracking) and
/// controller colliders can enter/exit it. When contact is detected from above,
/// the key animates pressing down and plays its note.
///
/// </summary>
[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(AudioSource))]
public class PianoKey : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] public string noteName = "C4";

    [Header("Audio")]
    [Tooltip("Per-key audio clip. Leave null to use pitch-shifting from a base clip.")]
    [SerializeField] public AudioClip noteClip;

    [Tooltip("Semitones above/below middle C (C4=0, C#4=1, D4=2 ... B4=11, C5=12). " +
             "Only used when noteClip is null and a base clip is provided via PianoOctaveSetup.")]
    [SerializeField] public int semitonesFromC4 = 0;

    [Header("Key Feel")]
    [Tooltip("How far the key travels downward when pressed (meters).")]
    [SerializeField] private float pressDepth = 0.006f;

    [SerializeField] private float springStrength = 80f;
    [SerializeField] [Range(0f, 1f)] private float damping = 0.25f;
    [SerializeField] [Range(0f, 1f)] private float returnDamping = 0.025f;

    [Tooltip("Speed of the press/release animation (higher = snappier).")]
    // [SerializeField] private float pressSpeed = 18f;
    [SerializeField] private float pressThreshold = 0.006f;

    [Header("Velocity → Volume")]
    [Tooltip("Key downward speed (m/s) that maps to minimum volume.")]
    [SerializeField] private float minPressVelocity = 0.02f;
    [Tooltip("Key downward speed (m/s) that maps to maximum volume.")]
    [SerializeField] private float maxPressVelocity = 0.6f;
    [Tooltip("Volume when the key is pressed at minimum speed.")]
    [SerializeField] [Range(0f, 1f)] private float minVolume = 0.15f;

    [Header("Sustain")]
    [Tooltip("Seconds for the note to fade to silence after the key is released.")]
    [SerializeField] private float sustainReleaseTime = 1.5f;

    [Tooltip("Minimum Y distance the contacting collider must be above the key top " +
             "surface to register as a press. Prevents accidental triggers from below.")]
    // [SerializeField] private float aboveThreshold = 0.003f;

    // [Tooltip("Optional: restrict triggers to a specific Unity layer (e.g. 'Hands'). " +
    //          "Set to 'Nothing' to accept contacts from any layer.")]
    // [SerializeField] private LayerMask contactLayers = 1 << 3; // default: Hands layer only

    // Voice limiter shared across all keys
    private static readonly List<AudioSource> _activeVoices = new List<AudioSource>();
    private const int MaxVoices = 16;

    // Internal state
    private Vector3 _restLocalPos;
    private Vector3 _pressedLocalPos;
    private bool _isPressed;
    // private int _contactCount;           // physics trigger contacts
    // private int _fingertipContactCount;  // position-based contacts (PianoHandTracker)
    private AudioSource _audio;
    private BoxCollider _collider;
    private Bounds _restBounds;
    private Rigidbody _rb;
    private Coroutine _fadeCoroutine;
    private float _pressVolume = 1f;

    private void Start() {
        _restLocalPos = transform.localPosition;
        _pressedLocalPos = _restLocalPos - new Vector3(0f, pressDepth, 0f);
        _restBounds = _collider.bounds;
    } 

    private void Awake()
    {
        _collider = GetComponent<BoxCollider>();
        _collider.isTrigger = false;

        _audio = GetComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.loop = false;
        _audio.spatialBlend = 1f;
        _audio.volume = 1f;
        _audio.priority = 64;

        _rb = GetComponent<Rigidbody>();
        if (_rb == null) {
            _rb = gameObject.AddComponent<Rigidbody>();
        }

        _rb.useGravity = false;
        _rb.isKinematic = false;
        _rb.constraints = RigidbodyConstraints.FreezeAll & ~RigidbodyConstraints.FreezePositionY;
    }

    private void FixedUpdate() {

        Vector3 pos = transform.localPosition;
        pos.x = _restLocalPos.x;
        pos.z = _restLocalPos.z;
        pos.y = Mathf.Clamp(pos.y, _restLocalPos.y - pressDepth, _restLocalPos.y);
        transform.localPosition = pos;

        float travelDown = _restLocalPos.y - transform.localPosition.y;
        if (travelDown > pressDepth) {
            Vector3 clamped = transform.localPosition;
            clamped.y = _restLocalPos.y - pressDepth;
            transform.localPosition = clamped;
            _rb.linearVelocity = new Vector3(0f, Mathf.Max(0f, _rb.linearVelocity.y), 0f);
        }

        // float displacement = _restLocalPos.y - transform.localPosition.y;
        _rb.AddForce(Vector3.up * travelDown * springStrength, ForceMode.Force);
        float activeDamping = _rb.linearVelocity.y < 0f ? (1f - damping) : (1f - returnDamping);
        float frameDamping = Mathf.Pow(activeDamping, Time.fixedDeltaTime * 50f);
        _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y * frameDamping, 0f);
        // _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y * damping, 0f);

        if (travelDown < 0f) {
            Vector3 clamped = transform.localPosition;
            clamped.y = _restLocalPos.y;
            transform.localPosition = clamped;
            _rb.linearVelocity = new Vector3(0f, Mathf.Min(0f, _rb.linearVelocity.y), 0f);
        }

        if (!_isPressed && travelDown > pressThreshold) {
            Press(Mathf.Abs(_rb.linearVelocity.y));
        }
        else if (_isPressed && travelDown < pressThreshold * 0.5f) {
            Release();
        }
    }

    // private void Update()
    // {
    //     Vector3 target = _isPressed ? _pressedLocalPos : _restLocalPos;
    //     transform.localPosition = Vector3.Lerp(
    //         transform.localPosition, target, pressSpeed * Time.deltaTime);
    // }

    // Trigger callbacks, physics capsules, real headset only

    // Set to true by PianoHandTracker so physics contacts are ignored when the
    // position-based tracker is already handling input.
    // [System.NonSerialized] public bool UseTrackerOnly = false;

    // private void OnTriggerEnter(Collider other)
    // {
    //     if (UseTrackerOnly) return;
    //     if ((contactLayers.value & (1 << other.gameObject.layer)) == 0) return;

    //     float keyTopY = transform.position.y + _collider.bounds.extents.y;
    //     if (other.transform.position.y < keyTopY - aboveThreshold) return;

    //     _contactCount++;
    //     UpdatePressedState();
    // }

    // private void OnTriggerExit(Collider other)
    // {
    //     if (UseTrackerOnly) return;
    //     if ((contactLayers.value & (1 << other.gameObject.layer)) == 0) return;

    //     _contactCount = Mathf.Max(0, _contactCount - 1);
    //     UpdatePressedState();
    // }

    /// <summary>
    /// Called by PianoHandTracker each frame with fingertip position data.
    /// touching=true when the fingertip is inside the key's press zone.
    /// </summary>
    // public void SetFingertipContact(int fingertipId, bool touching)
    // {
    //     if (touching)
    //         _fingertipContactCount++;
    //     else
    //         _fingertipContactCount = Mathf.Max(0, _fingertipContactCount - 1);

    //     UpdatePressedState();
    // }

    private void Press(float pressSpeed = 0f)
    {
        if (_isPressed) return;
        _isPressed = true;

        if (_audio.clip != null)
            PlayNote(pressSpeed);
    }

    private void PlayNote(float pressSpeed)
    {
        float t = Mathf.InverseLerp(minPressVelocity, maxPressVelocity, pressSpeed);
        _pressVolume = Mathf.Lerp(minVolume, 1f, t);

        if (_fadeCoroutine != null)
        {
            StopCoroutine(_fadeCoroutine);
            _fadeCoroutine = null;
        }
        _audio.volume = _pressVolume;

        _activeVoices.RemoveAll(a => a == null || !a.isPlaying);
        _activeVoices.Remove(_audio);
        if (_activeVoices.Count >= MaxVoices)
        {
            _activeVoices[0].Stop();
            _activeVoices.RemoveAt(0);
        }
        _audio.Play();
        _activeVoices.Add(_audio);
    }

    private void Release()
    {
        _isPressed = false;
        if (_audio.isPlaying && _fadeCoroutine == null)
            _fadeCoroutine = StartCoroutine(FadeOut());
    }

    private IEnumerator FadeOut()
    {
        float startVolume = _audio.volume;
        float elapsed = 0f;
        while (elapsed < sustainReleaseTime)
        {
            elapsed += Time.deltaTime;
            _audio.volume = Mathf.Lerp(startVolume, 0f, elapsed / sustainReleaseTime);
            yield return null;
        }
        _audio.Stop();
        _audio.volume = _pressVolume;
        _fadeCoroutine = null;
    }

    // private void UpdatePressedState()
    // {
    //     bool shouldBePressed = _contactCount > 0 || _fingertipContactCount > 0;
    //     if (shouldBePressed && !_isPressed) Press();
    //     else if (!shouldBePressed && _isPressed) Release();
    // }

    /// <summary>
    /// Assign a base audio clip and recalculate pitch from semitonesFromC4.
    /// Called by PianoOctaveSetup when using pitch-shifting mode.
    /// </summary>
    public void SetBaseClip(AudioClip baseClip)
    {
        if (noteClip != null) return; // per-key clip takes priority
        var audio = GetComponent<AudioSource>();
        audio.clip = baseClip;
        audio.pitch = Mathf.Pow(2f, semitonesFromC4 / 12f);
    }

    /// <summary>
    /// Assign a dedicated clip directly (used by PianoOctaveSetup or inspector).
    /// </summary>
    public void SetNoteClip(AudioClip clip)
    {
        noteClip = clip;
        var audio = GetComponent<AudioSource>();
        audio.clip = clip;
        audio.pitch = 1f;
    }

    public Bounds GetRestBounds() 
    {
        return _restBounds; 
    }

    public bool IsPressed => _isPressed;
}