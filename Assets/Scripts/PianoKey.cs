using UnityEngine;
using System.Collections.Generic;

public class PianoKey : MonoBehaviour
{
    private static readonly Dictionary<int, PianoKey> FingerOwner = new();

    [Header("Identity")]
    public string noteName = "C4";

    [Header("Audio")]
    public AudioClip noteClip;
    public int semitonesFromC4 = 0;

    [Header("Key Behaviour")]
    [SerializeField] private float pressDepth = 0.005f;
    [SerializeField] private float animSpeed = 20f;
    [SerializeField] private float pressDuration = 0.12f;
    [SerializeField] private float minDownwardVelocity = 0.05f;

    private float restY;
    private float targetY;
    private float pressStartTime = -1f;
    private Collider currentContact = null;

    private void Awake()
    {
        restY = transform.localPosition.y;
        targetY = restY;
    }

    private void Update()
    {
        if (currentContact != null && pressStartTime >= 0 && Time.time - pressStartTime > pressDuration)
            targetY = restY;

        float newY = Mathf.Lerp(transform.localPosition.y, targetY, Time.deltaTime * animSpeed);
        transform.localPosition = new Vector3(transform.localPosition.x, newY, transform.localPosition.z);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (currentContact != null) return;
        if (!int.TryParse(other.name.Replace("Finger_", ""), out int fingerIdx)) return;

        var follower = other.GetComponentInParent<HandTracker>();
        if (follower != null)
        {
            if (follower.fingertipVelocities[fingerIdx].y > -minDownwardVelocity) return;
        }

        if (FingerOwner.TryGetValue(fingerIdx, out var owner) && owner != null) return;

        currentContact = other;
        FingerOwner[fingerIdx] = this;
        pressStartTime = Time.time;
        PlayNote();
        targetY = restY - pressDepth;
    }

    private void OnTriggerExit(Collider other)
    {
        if (other != currentContact) return;
        if (int.TryParse(other.name.Replace("Finger_", ""), out int fingerIdx))
            FingerOwner.Remove(fingerIdx);
        currentContact = null;
        targetY = restY;
    }

    private void PlayNote()
    {
        var audio = GetComponent<AudioSource>();
        if (audio != null) audio.Play();
    }

    public void SetBaseClip(AudioClip baseClip)
    {
        if (noteClip != null) return;
        var audio = GetComponent<AudioSource>();
        if (audio == null) return;
        audio.clip = baseClip;
        audio.pitch = Mathf.Pow(2f, semitonesFromC4 / 12f);
    }

    public void SetNoteClip(AudioClip clip)
    {
        noteClip = clip;
        var audio = GetComponent<AudioSource>();
        if (audio == null) return;
        audio.clip = clip;
        audio.pitch = 1f;
    }
}
