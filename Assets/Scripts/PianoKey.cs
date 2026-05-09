using UnityEngine;

public class PianoKey : MonoBehaviour
{
    [Header("Identity")]
    public string noteName = "C4";

    [Header("Audio")]
    public AudioClip noteClip;
    public int semitonesFromC4 = 0;

    [Header("Key Behaviour")]
    [SerializeField] private float cooldown = 0.5f;

    private float lastPlayTime = -1f;
    private bool isPressed = false;

    private Collider currentContact = null;

    private void OnTriggerEnter(Collider other)
    {
        if (currentContact != null) return;
        currentContact = other;
        lastPlayTime = Time.time;
        PlayNote();
    }

    private void OnTriggerExit(Collider other)
    {
        if (other == currentContact)
        {
            currentContact = null;
            isPressed = false;
        }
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