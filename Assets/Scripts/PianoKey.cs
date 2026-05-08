using System.Collections.Generic;
using UnityEngine;

public class PianoKey : MonoBehaviour
{
    [Header("Identity")]
    [SerializeField] public string noteName = "C4";

    [Header("Audio")]
    [SerializeField] public AudioClip noteClip;
    [SerializeField] public int semitonesFromC4 = 0;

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
}