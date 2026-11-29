using UnityEngine;
using UnityEngine.UI;

// Shared heartbeat for the life display in every minigame.
public class HeartBeatUI : MonoBehaviour
{
    private RectTransform rect;
    private Vector3 restScale;
    private Vector2 restPosition;
    private Quaternion restRotation;
    private int hearts;
    private bool running;
    private float elapsed;
    private float damageRemaining;
    private AudioSource heartbeatAudio;
    private bool heartbeatStarted, heartbeatPaused;

    public static HeartBeatUI Attach(Image image, int lives)
    {
        if (image == null) return null;
        HeartBeatUI beat = image.GetComponent<HeartBeatUI>();
        if (beat == null) beat = image.gameObject.AddComponent<HeartBeatUI>();
        beat.elapsed = 0f;
        beat.running = true;
        beat.SetHearts(lives);
        return beat;
    }

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
        if (rect == null) return;
        restScale = rect.localScale;
        restPosition = rect.anchoredPosition;
        restRotation = rect.localRotation;
    }

    public void SetHearts(int lives)
    {
        if (hearts > lives) damageRemaining = 0.28f;
        if (hearts != lives) { elapsed = 0f; StopHeartbeat(); }
        hearts = lives;
        if (hearts <= 0) Restore();
    }

    public void Stop()
    {
        running = false;
        StopHeartbeat();
        Restore();
    }

    private void LateUpdate()
    {
        if (rect == null || !running || hearts <= 0) { StopHeartbeat(); return; }
        if (SettingsMenu.BlocksGameplay)
        {
            if (heartbeatStarted && !heartbeatPaused) { heartbeatAudio.Pause(); heartbeatPaused = true; }
            return;
        }
        bool critical = hearts == 1;
        if (critical && EnsureHeartbeat())
        {
            if (!heartbeatStarted) { heartbeatAudio.Play(); heartbeatStarted = true; heartbeatPaused = false; }
            else if (heartbeatPaused) { heartbeatAudio.UnPause(); heartbeatPaused = false; }
            // Use the same playback clock for the heart motion and the two audible thumps.
            elapsed = heartbeatAudio.time;
        }
        else elapsed += Time.deltaTime;
        float period = critical ? 0.4f : 1.1f;
        float phase = (elapsed % period) / period;
        // Two distinct beats followed by rest: lub-dub, lub-dub.
        float firstDistance = (phase - 0.12f) / 0.07f;
        float secondDistance = (phase - 0.34f) / 0.09f;
        float first = Mathf.Exp(-firstDistance * firstDistance);
        float second = Mathf.Exp(-secondDistance * secondDistance) * 0.65f;
        float pulse = first + second;
        float amount = pulse * (critical ? 0.22f : 0.045f);
        rect.localScale = Vector3.Scale(restScale, new Vector3(1f + amount * 0.8f, 1f + amount, 1f));
        rect.anchoredPosition = restPosition + (critical
            ? new Vector2(Mathf.Sin(elapsed * 45f) * 3f, pulse * 4f) : Vector2.zero);
        if (damageRemaining > 0f)
        {
            damageRemaining = Mathf.Max(0f, damageRemaining - Time.deltaTime);
            rect.anchoredPosition += Vector2.right * (Mathf.Sin(damageRemaining * 90f) * 9f * damageRemaining / 0.28f);
        }
        rect.localRotation = critical
            ? restRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(elapsed * 36f) * 5f * pulse)
            : restRotation;
    }

    private void Restore()
    {
        if (rect == null) return;
        rect.localScale = restScale;
        rect.anchoredPosition = restPosition;
        rect.localRotation = restRotation;
    }

    private bool EnsureHeartbeat()
    {
        if (heartbeatAudio != null) return true;
        GameAudioBank bank = Resources.Load<GameAudioBank>("GameAudioBank");
        if (bank == null || bank.clips == null) return false;
        AudioClip clip = null;
        foreach (GameAudioBank.Entry entry in bank.clips)
            if (entry != null && entry.id == "heartbeat_critical") { clip = entry.clip; break; }
        if (clip == null) return false;
        heartbeatAudio = gameObject.AddComponent<AudioSource>();
        heartbeatAudio.playOnAwake = false;
        heartbeatAudio.spatialBlend = 0f;
        heartbeatAudio.loop = true;
        heartbeatAudio.clip = clip;
        ApplyHeartbeatVolume();
        return true;
    }

    private void ApplyHeartbeatVolume()
    {
        if (heartbeatAudio != null) heartbeatAudio.volume = GamePreferences.Effects * 0.6f;
    }

    private void StopHeartbeat()
    {
        if (heartbeatAudio != null && heartbeatStarted) heartbeatAudio.Stop();
        heartbeatStarted = heartbeatPaused = false;
    }

    private void OnEnable() { GamePreferences.AudioChanged += ApplyHeartbeatVolume; ApplyHeartbeatVolume(); }
    private void OnDisable()
    {
        GamePreferences.AudioChanged -= ApplyHeartbeatVolume;
        StopHeartbeat();
        Restore();
    }
    private void OnDestroy() { if (heartbeatAudio != null) Destroy(heartbeatAudio); }
}
