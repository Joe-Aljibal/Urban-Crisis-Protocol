using System;
using Unity.Mathematics;
using UnityEngine;

public class BombFallController : MonoBehaviour
{
    [SerializeField]
    private AudioClip fallingSound;

    [SerializeField]
    private AudioClip impactSound;
    private Rigidbody rb;
    private AudioSource fallSource;
    private AudioSource impactSource;

    [SerializeField]
    private LayerMask validImpactLayer;

    // [SerializeField]
    // private float impactLeadOffset = 0f;

    [SerializeField, Min(1f)] private float maximumFallSpeed = 15f;
    private bool isFalling;
    private bool impactSoundStarted;
    public bool Falling => isFalling;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        EnsureSources();
        BeginFall();
    }

    private void EnsureSources()
    {
        fallSource = GetComponent<AudioSource>();
        if (fallSource == null) fallSource = gameObject.AddComponent<AudioSource>();
        fallSource.playOnAwake = false;
        impactSource = gameObject.AddComponent<AudioSource>();
        impactSource.playOnAwake = false;
        fallSource.dopplerLevel = 0f;
        impactSource.dopplerLevel = 0f;
    }

    private void Update()
    {
        if (!IsFalling())
            return;
        if (impactSoundStarted)
            return;

        if (!fallSource.isPlaying && fallingSound != null)
        {
            fallSource.clip = fallingSound;
            fallSource.loop = true;
            fallSource.Play();
        }
    }

    private void FixedUpdate()
    {
        if (!isFalling || rb == null) return;
        Vector3 velocity = rb.linearVelocity;
        velocity.y = Mathf.Max(velocity.y, -maximumFallSpeed);
        rb.linearVelocity = velocity;
    }

    public void PlayImpactSound()
    {
        if (impactSoundStarted)
            return;

        StartImpactSound();
    }

    private void StartImpactSound()
    {
        impactSoundStarted = true;
        impactSource.clip = impactSound;
        impactSource.loop = false;
        impactSource.Play();
        fallSource.Stop();
    }
    private void BeginFall()
    {
        rb.useGravity = true;
        isFalling = true;
        impactSoundStarted = false;
        fallSource.clip = fallingSound;
        fallSource.loop = true;
        fallSource.Play();
    }

    private float GetFallSpeed()
    {
        return Mathf.Abs(rb.linearVelocity.y);
    }

    private bool IsFalling()
    {
        return isFalling;
    }

    public void StopFall()
    {
        rb.useGravity = false;
        rb.linearVelocity = Vector3.zero;
        isFalling = false;

        fallSource.Stop();
    }
}
