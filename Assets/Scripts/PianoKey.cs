using UnityEngine;

public class PianoKey : MonoBehaviour
{
    [Header("Identity")]
    public string noteName = "C4";

    [Header("Audio")]
    public AudioClip noteClip;
    public int semitonesFromC4 = 0;

    [Header("Key Behaviour")]
    [SerializeField] private float pressDepth = 0.02f;
    [SerializeField] private float springForce = 10f;

    private Rigidbody rb;
    private float localRestY;
    private bool hasPlayed = false;

    private bool isReady = false;
    private float readyTimer = 0f;
    private const float readyDelay = 0.5f;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        if (rb != null)
            rb.constraints = RigidbodyConstraints.FreezePositionX |
                             RigidbodyConstraints.FreezePositionZ |
                             RigidbodyConstraints.FreezeRotation;
        localRestY = transform.localPosition.y;
    }

    private void Update()
    {
        if (!isReady)
        {
            readyTimer += Time.deltaTime;
            if (readyTimer >= readyDelay) isReady = true;
        }
    }

    private void FixedUpdate()
    {
        if (!isReady) return;

        float worldRestY = transform.parent.TransformPoint(new Vector3(0f, localRestY, 0f)).y;
        float currentY = rb.position.y;

        if (currentY > worldRestY)
        {
            rb.position = new Vector3(rb.position.x, worldRestY, rb.position.z);
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        }
        else if (currentY < worldRestY - pressDepth)
        {
            rb.position = new Vector3(rb.position.x, worldRestY - pressDepth, rb.position.z);
            rb.linearVelocity = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
            if (!hasPlayed) PlayNote();
        }
        else if (currentY > worldRestY - (pressDepth * 0.1f))
        {
            hasPlayed = false;
        }

        if (currentY < worldRestY)
            rb.AddForce(Vector3.up * springForce, ForceMode.Force);
    }

    private void PlayNote()
    {
        hasPlayed = true;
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