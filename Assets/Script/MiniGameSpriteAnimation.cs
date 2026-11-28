using UnityEngine;
using UnityEngine.UI;

public class MiniGameSpriteAnimation : MonoBehaviour
{
    public Sprite[] frames;
    public Sprite[] jumpFrames;
    public SpriteRenderer spriteRenderer;
    public Image image;
    public Rigidbody2D runnerBody;
    [Min(1f)] public float framesPerSecond = 8f;

    private float elapsed;
    private Sprite[] reactionFrames;
    private float reactionRemaining;
    private int reactionPriority;

    public void React(Sprite[] sequence, float duration, int priority = 0)
    {
        if (sequence == null || sequence.Length == 0 || (reactionRemaining > 0f && priority < reactionPriority)) return;
        reactionFrames = sequence;
        reactionRemaining = duration;
        reactionPriority = priority;
        elapsed = 0f;
        ApplyFrame(sequence[0]);
    }

    private void ApplyFrame(Sprite frame)
    {
        if (spriteRenderer != null && spriteRenderer.sprite != frame) spriteRenderer.sprite = frame;
        if (image != null && image.sprite != frame) image.sprite = frame;
    }

    private void Update()
    {
        if (SettingsMenu.IsPaused)
            return;

        elapsed += Time.deltaTime;
        if (reactionRemaining > 0f)
        {
            reactionRemaining -= Time.deltaTime;
            if (reactionRemaining <= 0f) elapsed = 0f;
        }
        Sprite[] sequence = runnerBody != null && Mathf.Abs(runnerBody.linearVelocity.y) > 0.5f &&
                            jumpFrames != null && jumpFrames.Length > 0 ? jumpFrames : frames;
        if (reactionRemaining > 0f) sequence = reactionFrames;
        if (sequence == null || sequence.Length == 0)
            return;

        Sprite frame = sequence[Mathf.FloorToInt(elapsed * framesPerSecond) % sequence.Length];
        ApplyFrame(frame);
    }
}
