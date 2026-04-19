using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Attach to each piano key GameObject. The key's BoxCollider is set to a trigger
/// at runtime so that OVRSkeleton physics capsules (from hand tracking) and
/// controller colliders can enter/exit it. When contact is detected from above,
/// the key animates pressing down and plays its note.
///
/// Audio options:
///   - Assign a unique AudioClip to noteClip for full-quality per-key samples.
///   - Or leave noteClip null and set semitonesFromC4 to use pitch-shifting from
///     a single base clip assigned on the PianoOctave parent's PianoOctaveSetup.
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

    [Tooltip("Speed of the press/release animation (higher = snappier).")]
    [SerializeField] private float pressSpeed = 18f;

    [Tooltip("Minimum Y distance the contacting collider must be above the key top " +
             "surface to register as a press. Prevents accidental triggers from below.")]
    [SerializeField] private float aboveThreshold = 0.003f;

    [Tooltip("Optional: restrict triggers to a specific Unity layer (e.g. 'Hands'). " +
             "Set to 'Nothing' to accept contacts from any layer.")]
    [SerializeField] private LayerMask contactLayers = 1 << 3; // default: Hands layer only

    // ── Voice limiter (shared across all keys) ────────────────────────────────
    private static readonly List<AudioSource> _activeVoices = new List<AudioSource>();
    private const int MaxVoices = 16;

    // ── Internal state ─────────────────────────────────────────────────────────
    private Vector3 _restLocalPos;
    private Vector3 _pressedLocalPos;
    private bool _isPressed;
    private int _contactCount;           // physics trigger contacts
    private int _fingertipContactCount;  // position-based contacts (PianoHandTracker)
    private AudioSource _audio;
    private BoxCollider _collider;
    private Bounds _restBounds;

    // ── Unity lifecycle ────────────────────────────────────────────────────────

    private void Awake()
    {
        _collider = GetComponent<BoxCollider>();
        _collider.isTrigger = true;
        _restBounds = _collider.bounds;

        _audio = GetComponent<AudioSource>();
        _audio.playOnAwake = false;
        _audio.spatialBlend = 1f;
        _audio.volume = 0.75f;
        _audio.priority = 64;

        _restLocalPos = transform.localPosition;
        _pressedLocalPos = _restLocalPos - new Vector3(0f, pressDepth, 0f);
    }

    private void Update()
    {
        // Smoothly animate between rest and pressed positions
        Vector3 target = _isPressed ? _pressedLocalPos : _restLocalPos;
        transform.localPosition = Vector3.Lerp(
            transform.localPosition, target, pressSpeed * Time.deltaTime);
    }

    // ── Trigger callbacks (physics capsules, real headset only) ───────────────

    // Set to true by PianoHandTracker so physics contacts are ignored when the
    // position-based tracker is already handling input.
    [System.NonSerialized] public bool UseTrackerOnly = false;

    private void OnTriggerEnter(Collider other)
    {
        if (UseTrackerOnly) return;
        if ((contactLayers.value & (1 << other.gameObject.layer)) == 0) return;

        float keyTopY = transform.position.y + _collider.bounds.extents.y;
        if (other.transform.position.y < keyTopY - aboveThreshold) return;

        _contactCount++;
        UpdatePressedState();
    }

    private void OnTriggerExit(Collider other)
    {
        if (UseTrackerOnly) return;
        if ((contactLayers.value & (1 << other.gameObject.layer)) == 0) return;

        _contactCount = Mathf.Max(0, _contactCount - 1);
        UpdatePressedState();
    }

    /// <summary>
    /// Called by PianoHandTracker each frame with fingertip position data.
    /// touching=true when the fingertip is inside the key's press zone.
    /// </summary>
    public void SetFingertipContact(int fingertipId, bool touching)
    {
        if (touching)
            _fingertipContactCount++;
        else
            _fingertipContactCount = Mathf.Max(0, _fingertipContactCount - 1);

        UpdatePressedState();
    }

    // ── Press / Release ────────────────────────────────────────────────────────

    private void Press()
    {
        if (_isPressed) return;
        _isPressed = true;

        if (_audio.clip != null)
            PlayNote();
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

    private void Release()
    {
        _isPressed = false;
        // Note continues to ring; call _audio.Stop() here for an abrupt cutoff.
    }

    private void UpdatePressedState()
    {
        bool shouldBePressed = _contactCount > 0 || _fingertipContactCount > 0;
        if (shouldBePressed && !_isPressed) Press();
        else if (!shouldBePressed && _isPressed) Release();
    }

    // ── Public API (for PianoOctaveSetup and external scripts) ────────────────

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
        // If the piano moves in the scene, you might need to update this, 
        // but for a stationary piano, caching once in Awake is fine.
        return _restBounds; 
    }

    public bool IsPressed => _isPressed;
}