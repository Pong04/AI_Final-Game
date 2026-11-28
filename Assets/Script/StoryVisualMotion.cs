using UnityEngine;
using UnityEngine.UI;

public class StoryVisualMotion : MonoBehaviour
{
    private RectTransform rect;
    private CanvasGroup group;
    private Vector2 restPosition;
    private Vector3 restScale;
    private Quaternion restRotation;
    private bool playing, item;
    private string assetId;
    private float elapsed;

    public void Play(string id, bool isItem)
    {
        if (playing) Stop();
        rect = (RectTransform)transform;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        restPosition = rect.anchoredPosition;
        restScale = rect.localScale;
        restRotation = rect.localRotation;
        assetId = id;
        item = isItem;
        elapsed = 0f;
        playing = true;
        group.alpha = 0f;
    }

    private void Update()
    {
        if (!playing || SettingsMenu.BlocksGameplay) return;
        elapsed += Time.deltaTime;
        float entrance = Mathf.Clamp01(elapsed / 0.2f);
        float ease = 1f - Mathf.Pow(1f - entrance, 3f);
        float scale = Mathf.Lerp(0.9f, 1f, ease);
        float rotation = 0f;
        Vector2 offset = Vector2.up * (12f * (1f - ease));
        if (item)
        {
            switch (assetId)
            {
                case "S03/1": case "S05/3-1": case "S15/4":
                    rotation = Mathf.Sin(elapsed * 44f) * 5f;
                    offset.x += Mathf.Sin(elapsed * 62f) * 4f;
                    break;
                case "S09/1": case "S09/2": case "S11/4": case "S13/2": case "S20/1":
                    scale *= 1f + Mathf.Sin(elapsed * 8f) * 0.035f;
                    offset.y += Mathf.Sin(elapsed * 4f) * 5f;
                    break;
                case "S11/2-3": case "S15/1": case "S17/1-1": case "S17/1-2":
                    rotation = Mathf.Sin(elapsed * Mathf.PI * 2f) * 3f;
                    break;
                case "S21/1": case "S23/2":
                    rotation = Mathf.Sin(elapsed * 38f) * 7f * Mathf.Clamp01(1f - elapsed);
                    break;
                case "S13/4":
                    rotation = Mathf.Sin(elapsed * 34f) * 5f;
                    scale *= 1f + Mathf.Sin(elapsed * 12f) * 0.04f;
                    break;
                case "S13/1":
                    scale *= 1f + Mathf.Abs(Mathf.Sin(elapsed * 6f)) * 0.05f;
                    break;
                default:
                    offset.y += Mathf.Sin(elapsed * 2.5f) * 5f;
                    rotation = Mathf.Sin(elapsed * 2f) * 1.5f;
                    break;
            }
        }
        group.alpha = ease;
        rect.localScale = restScale * scale;
        rect.localRotation = restRotation * Quaternion.Euler(0f, 0f, rotation);
        rect.anchoredPosition = restPosition + offset;
        if (!item && entrance >= 1f) Stop();
    }

    public void Stop()
    {
        if (!playing) return;
        playing = false;
        if (rect != null)
        {
            rect.anchoredPosition = restPosition;
            rect.localScale = restScale;
            rect.localRotation = restRotation;
        }
        if (group != null) group.alpha = 1f;
    }

    private void OnDisable() => Stop();
}
