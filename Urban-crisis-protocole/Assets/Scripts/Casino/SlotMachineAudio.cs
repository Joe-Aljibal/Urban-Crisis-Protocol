using UnityEngine;

// Synthesised slot machine sounds (no audio assets needed). The master volume from
// GameAudioSettings applies automatically through AudioListener.volume.
public class SlotMachineAudio : MonoBehaviour
{
    const int Rate = 44100;
    static AudioClip tick, reelStop, lever, coin, smallWin, bigWin, jackpot, lose, click;

    AudioSource source;
    float lastTick;

    void Awake()
    {
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;
    }

    public void Tick()
    {
        if (Time.unscaledTime - lastTick < 0.045f) return;
        lastTick = Time.unscaledTime;
        Play(tick ??= Make("Slot Tick", 0.025f, t => Noise() * Decay(t, 160f) * 0.5f + Sine(t, 2400f) * Decay(t, 220f) * 0.3f), 0.35f);
    }

    public void ReelStop() => Play(reelStop ??= Make("Slot Reel Stop", 0.18f, t =>
        Sine(t, 110f - t * 120f) * Decay(t, 22f) * 0.9f + Noise() * Decay(t, 90f) * 0.35f), 0.8f);

    public void Lever() => Play(lever ??= Make("Slot Lever", 0.35f, t =>
    {
        float ratchet = Mathf.Repeat(t, 0.045f);
        return Noise() * Decay(ratchet, 140f) * 0.45f + Sine(t, 70f) * Decay(t, 9f) * 0.4f;
    }), 0.7f);

    public void Click() => Play(click ??= Make("Slot Click", 0.05f, t => Sine(t, 900f) * Decay(t, 90f) * 0.5f), 0.5f);

    public void Coin() => Play(coin ??= Make("Slot Coin", 0.16f, t =>
        (Sine(t, 1568f) * 0.5f + Sine(t, 2349f) * 0.35f) * Decay(t, 24f)), 0.4f);

    public void Lose() => Play(lose ??= Make("Slot Lose", 0.35f, t =>
        Square(t, 260f - t * 260f) * 0.18f * Decay(t, 7f)), 0.45f);

    public void Win(SlotSpinResult result)
    {
        if (result.IsJackpot) Play(jackpot ??= Melody("Slot Jackpot", new[] { 523f, 659f, 784f, 1047f, 784f, 1047f, 1319f, 1568f, 1319f, 1568f, 2093f }, 0.11f, 0.6f), 0.9f);
        else if (result.IsBigWin) Play(bigWin ??= Melody("Slot Big Win", new[] { 523f, 659f, 784f, 1047f, 784f, 1047f, 1319f }, 0.1f, 0.4f), 0.85f);
        else Play(smallWin ??= Melody("Slot Win", new[] { 659f, 784f, 1047f }, 0.09f, 0.25f), 0.75f);
    }

    void Play(AudioClip clip, float volume)
    {
        if (source != null && clip != null) source.PlayOneShot(clip, volume);
    }

    // ---------- synthesis ----------

    delegate float Wave(float t);

    static AudioClip Make(string name, float seconds, Wave wave)
    {
        int samples = Mathf.CeilToInt(seconds * Rate);
        var data = new float[samples];
        for (int i = 0; i < samples; i++)
        {
            float t = i / (float)Rate;
            float fade = Mathf.Clamp01((samples - i) / (Rate * 0.004f)); // avoid an end click
            data[i] = Mathf.Clamp(wave(t) * fade, -1f, 1f);
        }
        AudioClip clip = AudioClip.Create(name, samples, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip Melody(string name, float[] notes, float noteLength, float tail)
    {
        float total = notes.Length * noteLength + tail;
        return Make(name, total, t =>
        {
            int index = Mathf.Min(notes.Length - 1, (int)(t / noteLength));
            float local = t - index * noteLength;
            float f = notes[index];
            float env = index == notes.Length - 1 ? Decay(local, 4f) : Decay(local, 14f);
            return (Square(t, f) * 0.22f + Sine(t, f * 2f) * 0.2f) * env * Mathf.Clamp01(local * 300f);
        });
    }

    static float Sine(float t, float f) => Mathf.Sin(2f * Mathf.PI * f * t);
    static float Square(float t, float f) => Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t));
    static float Decay(float t, float k) => Mathf.Exp(-k * t);
    static float Noise() => Random.Range(-1f, 1f);
}
