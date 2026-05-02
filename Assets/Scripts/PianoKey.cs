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
    [SerializeField] private float pressDepth = 0.008f;

    [SerializeField] private float springStrength = 30f;
    [SerializeField] [Range(0f, 1f)] private float damping = 0.25f;
    [SerializeField] [Range(0f, 1f)] private float returnDamping = 0.025f;

    [Tooltip("Speed of the press/release animation (higher = snappier).")]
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

    private static readonly List<AudioSource> _activeVoices = new List<AudioSource>();
    private const int MaxVoices = 16;
    private Vector3 _restLocalPos;
    private Vector3 _pressedLocalPos;
    private bool _isPressed;
    private AudioSource _audio;
    private BoxCollider _collider;
    private Bounds _restBounds;
    private Rigidbody _rb;
    private Coroutine _fadeCoroutine;
    private float _pressVolume = 1f;
    private float _lastAppliedForce = 0f;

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

        // Hard clamp position — do this FIRST before anything else
        Vector3 pos = transform.localPosition;
        pos.x = _restLocalPos.x;
        pos.z = _restLocalPos.z;
        pos.y = Mathf.Clamp(pos.y, _restLocalPos.y - pressDepth, _restLocalPos.y);
        transform.localPosition = pos;

        float travelDown = _restLocalPos.y - transform.localPosition.y;

        // If we've hit the bottom, kill all downward velocity immediately
        if (travelDown >= pressDepth)
        {
            _rb.linearVelocity = Vector3.zero;
        }

        // If we've gone above rest, kill all upward velocity and snap back
        if (travelDown < 0f)
        {
            pos.y = _restLocalPos.y;
            transform.localPosition = pos;
            _rb.linearVelocity = Vector3.zero;
        }

        // Spring force back to rest
        _rb.AddForce(Vector3.up * travelDown * springStrength, ForceMode.Force);

        // Hard cap on downward speed
        if (_rb.linearVelocity.y < -0.02f)
            _rb.linearVelocity = new Vector3(0f, -0.02f, 0f);

        // Damping
        float activeDamping = _rb.linearVelocity.y < 0f ? (1f - damping) : (1f - returnDamping);
        float frameDamping = Mathf.Pow(activeDamping, Time.fixedDeltaTime * 50f);
        _rb.linearVelocity = new Vector3(0f, _rb.linearVelocity.y * frameDamping, 0f);

        // Press/release detection
        if (!_isPressed && travelDown >= pressThreshold)
            Press(_lastAppliedForce);
        else if (_isPressed && travelDown < pressThreshold * 0.5f)
            Release();
    }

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

    public void ApplyPress(float velocity)
    {
        _lastAppliedForce = velocity;
    }

    public void HoldAtDepth(float targetY)
    {
        // Move key to match finger depth, clamped within valid travel range
        Vector3 pos = transform.localPosition;
        pos.y = Mathf.Clamp(targetY, _restLocalPos.y - pressDepth, _restLocalPos.y);
        transform.localPosition = pos;
        _rb.linearVelocity = Vector3.zero;
    }

    public float GetRestLocalY()
    {
        return _restLocalPos.y;
    }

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