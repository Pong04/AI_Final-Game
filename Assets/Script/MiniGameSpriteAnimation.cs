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

    private void Update()
    {
        if (SettingsMenu.IsPaused)
            return;

        elapsed += Time.deltaTime;
        Sprite[] sequence = runnerBody != null && Mathf.Abs(runnerBody.linearVelocity.y) > 0.5f &&
                            jumpFrames != null && jumpFrames.Length > 0 ? jumpFrames : frames;
        if (sequence == null || sequence.Length == 0)
            return;

        Sprite frame = sequence[Mathf.FloorToInt(elapsed * framesPerSecond) % sequence.Length];
        if (spriteRenderer != null && spriteRenderer.sprite != frame)
            spriteRenderer.sprite = frame;
        if (image != null && image.sprite != frame)
            image.sprite = frame;
    }
}
