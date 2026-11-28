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
