using System.Collections;
using TMPro;
using UnityEngine;

public class UIPresentation : MonoBehaviour
{
    private Vector3 restScale;
    private Vector3 restPosition;
    private Quaternion restRotation;
    private CanvasGroup group;
    private float restAlpha;
    private bool restInteractable, restRaycasts;
    private Coroutine routine;
    private bool pulsing;
    private float pulseElapsed, pulseStrength;

    private void Awake()
    {
        restScale = transform.localScale;
        restPosition = transform.localPosition;
        restRotation = transform.localRotation;
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
        restAlpha = group.alpha;
        restInteractable = group.interactable;
        restRaycasts = group.blocksRaycasts;
    }

    private static UIPresentation Get(GameObject target)
    {
        UIPresentation effect = target.GetComponent<UIPresentation>();
        return effect != null ? effect : target.AddComponent<UIPresentation>();
    }

    public static void Enter(GameObject target, float delay = 0f, bool stamp = false)
    {
        if (target == null || !target.activeInHierarchy) return;
        var effect = Get(target);
        effect.ResetVisual();
        effect.routine = effect.StartCoroutine(effect.Appear(delay, stamp));
    }

    public static void Pulse(GameObject target, float strength = 0.06f)
    {
        if (target == null || !target.activeInHierarchy) return;
        var effect = Get(target);
        effect.ResetVisual();
        effect.pulseElapsed = 0f;
        effect.pulseStrength = strength;
        effect.pulsing = true;
    }

    public static void Stamp(GameObject target)
    {
        if (target == null || !target.activeInHierarchy) return;
        UIPresentation effect = Get(target);
        effect.ResetVisual();
        effect.routine = effect.StartCoroutine(effect.StampGrade());
    }

    private IEnumerator StampGrade()
    {
        float elapsed = 0f;
        bool sounded = false;
        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;
        while (elapsed < 0.54f)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.unscaledDeltaTime;
                if (!sounded && elapsed >= 0.38f) { sounded = true; GameAudio.Cue("stamp_grade",0.7f); }
                float descent = Mathf.Clamp01((elapsed - 0.2f) / 0.18f);
                float impact = Mathf.Clamp01((elapsed - 0.38f) / 0.16f);
                group.alpha = restAlpha * Mathf.Clamp01(descent * 5f);
                float scale = elapsed < 0.38f ? Mathf.Lerp(2.8f, 1f, descent * descent)
                    : 1f - 0.13f * Mathf.Sin(impact * Mathf.PI);
                transform.localScale = restScale * scale;
                transform.localRotation = restRotation * Quaternion.Euler(0f, 0f, Mathf.Lerp(-20f, 0f, descent));
                transform.localPosition = restPosition + Vector3.right * (Mathf.Sin(impact * Mathf.PI * 4f) * 5f * (1f - impact));
            }
            yield return null;
        }
        routine = null;
        Restore();
    }

    public static void Prompt(GameObject target)
    {
        if (target == null || !target.activeInHierarchy) return;
        UIPresentation effect = Get(target);
        effect.ResetVisual();
        effect.routine = effect.StartCoroutine(effect.AnimatePrompt());
    }

    private IEnumerator AnimatePrompt()
    {
        float elapsed = -0.65f;
        while (true)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.unscaledDeltaTime;
                if (elapsed >= 0f)
                {
                    float pulse = (1f - Mathf.Cos(elapsed * Mathf.PI * 2f / 1.4f)) * 0.5f;
                    transform.localScale = restScale * (1f + 0.035f * pulse);
                    transform.localPosition = restPosition + Vector3.up * (2f * pulse);
                    group.alpha = restAlpha * (1f - 0.25f * pulse);
                }
            }
            yield return null;
        }
    }

    private IEnumerator Appear(float delay, bool stamp)
    {
        float elapsed = 0f;
        group.alpha = 0f;
        group.interactable = group.blocksRaycasts = false;
        while (elapsed < delay)
        {
            if (!SettingsMenu.BlocksGameplay) elapsed += Time.deltaTime;
            yield return null;
        }
        elapsed = 0f;
        const float duration = 0.28f;
        while (elapsed < duration)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float ease = 1f - Mathf.Pow(1f - t, 3f);
                group.alpha = restAlpha * ease;
                transform.localScale = restScale * Mathf.Lerp(stamp ? 1.65f : 0.94f, 1f, ease);
                transform.localPosition = restPosition + (stamp ? Vector3.zero : Vector3.down * (24f * (1f - ease)));
                if (stamp) transform.localRotation = restRotation * Quaternion.Euler(0f, 0f, -14f * (1f - ease));
            }
            yield return null;
        }
        routine = null;
        Restore();
    }

    private void Update()
    {
        if (!pulsing || SettingsMenu.BlocksGameplay) return;
        pulseElapsed += Time.deltaTime;
        float t = Mathf.Clamp01(pulseElapsed / 0.18f);
        float pulse = Mathf.Sin(t * Mathf.PI);
        transform.localScale = restScale * (1f + pulseStrength * pulse);
        transform.localPosition = restPosition + Vector3.up * (3f * pulse);
        if (t >= 1f)
        {
            pulsing = false;
            Restore();
        }
    }

    private void Restore()
    {
        transform.localScale = restScale;
        transform.localPosition = restPosition;
        transform.localRotation = restRotation;
        if (group == null) return;
        group.alpha = restAlpha;
        group.interactable = restInteractable;
        group.blocksRaycasts = restRaycasts;
    }

    private void ResetVisual()
    {
        pulsing = false;
        if (routine != null) StopCoroutine(routine);
        routine = null;
        Restore();
    }

    private void OnDisable() => ResetVisual();

    public static TMP_Text CreateEpisodeBanner(Transform parent, string caption, TMP_FontAsset font)
    {
        var banner = new GameObject("Episode Banner", typeof(RectTransform), typeof(CanvasGroup), typeof(TextMeshProUGUI));
        banner.transform.SetParent(parent, false);
        var rect = (RectTransform)banner.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(1400f, 240f);
        rect.anchoredPosition = Vector2.zero;
        TMP_Text label = banner.GetComponent<TMP_Text>();
        label.font = font;
        label.text = caption;
        label.fontSize = 110f;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(255, 225, 95, 255);
        label.outlineWidth = 0.18f;
        label.outlineColor = new Color32(15, 25, 65, 255);
        label.raycastTarget = false;
        return label;
    }

    public static void ShowResult(GameObject panel, TMP_Text text, Grade grade, int hearts = 3, MiniGameSceneFlow context = null, int episode = 0)
    {
        if (panel == null) return;
        GameUISkin skin = Resources.Load<GameUISkin>("GameUISkin");
        if (skin != null && skin.resultsParts != null)
        {
            FinalResultsView.Show(panel, text, grade, hearts, context, episode, skin);
            return;
        }
        Enter(panel);
    }
}
