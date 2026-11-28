using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class MemoryCard : MonoBehaviour
{
    public Button cardButton;
    public TMP_Text wordText;
    public Image cardImage;
    public Image iconImage;
    public Sprite frontSprite;
    public Sprite backSprite;

    public void SetIcon(Sprite icon)
    {
        if (iconImage == null)
            return;

        iconImage.sprite = icon;
        wordText.gameObject.SetActive(icon == null);
        iconImage.gameObject.SetActive(icon != null && IsRevealed);
    }

    public Color backColor = new Color(0.2f, 0.3f, 0.5f);
    public Color frontColor = Color.white;
    public Color matchedColor = new Color(0.5f, 0.9f, 0.6f);

    public string Word { get; private set; }
    public bool IsRevealed { get; private set; }
    public bool IsMatched { get; private set; }

    [Header("카드 모션")]
    [Min(0.05f)] public float flipDuration = 0.24f;
    [Min(0.05f)] public float mismatchDuration = 0.32f;
    public bool IsAnimating { get; private set; }
    private Coroutine animationRoutine;
    private Vector3 restScale;
    private Quaternion restRotation;
    private MemoryGameManager manager;

    private void Awake()
    {
        restScale = transform.localScale;
        restRotation = transform.localRotation;
    }

    public void Initialize(
        string word,
        MemoryGameManager gameManager)
    {
        Word = word;
        manager = gameManager;
        IsMatched = false;

        cardButton.onClick.RemoveListener(OnClicked);
        cardButton.onClick.AddListener(OnClicked);

        Hide(false);
    }

    private void OnClicked()
    {
        manager.SelectCard(this);
    }

    public void Reveal(bool animated = true) => Flip(true, animated);

    public void Hide(bool animated = true) => Flip(false, animated);

    private void Flip(bool revealed, bool animated)
    {
        StopAnimation();
        // Set the logical state immediately to reject repeated clicks during the turn.
        IsRevealed = revealed;
        cardButton.interactable = false;
        if (!animated || !isActiveAndEnabled)
        {
            ApplyFace();
            return;
        }
        IsAnimating = true;
        animationRoutine = StartCoroutine(AnimateFlip());
    }

    private IEnumerator AnimateFlip()
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.05f, flipDuration);
        bool swapped = false;
        while (elapsed < duration)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.deltaTime;
                float progress = Mathf.Clamp01(elapsed / duration);
                if (!swapped && progress >= 0.5f)
                {
                    ApplyFace();
                    swapped = true;
                }
                float width = Mathf.Max(0.015f, Mathf.Abs(Mathf.Cos(progress * Mathf.PI)));
                transform.localScale = new Vector3(restScale.x * width, restScale.y, restScale.z);
                cardButton.interactable = false;
            }
            yield return null;
        }
        CompleteAnimation();
    }

    public void PlayMismatch()
    {
        if (!IsRevealed || IsMatched) return;
        StopAnimation();
        IsAnimating = true;
        animationRoutine = StartCoroutine(AnimateMismatch());
    }

    private IEnumerator AnimateMismatch()
    {
        float elapsed = 0f;
        float duration = Mathf.Max(0.05f, mismatchDuration);
        Color original = cardImage.color;
        Color error = new Color(1f, 0.42f, 0.42f, original.a);
        while (elapsed < duration)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.deltaTime;
                float fade = Mathf.Clamp01(1f - elapsed / duration);
                transform.localRotation = restRotation * Quaternion.Euler(0f, 0f,
                    Mathf.Sin(elapsed * 65f) * 9f * fade);
                cardImage.color = Color.Lerp(original, error, fade);
            }
            yield return null;
        }
        CompleteAnimation();
    }

    private void ApplyFace()
    {
        wordText.text = IsRevealed ? Word : "?";
        wordText.color = IsRevealed ? Color.black : Color.white;
        Sprite face = IsRevealed ? frontSprite : backSprite;
        if (face != null) cardImage.sprite = face;
        cardImage.color = IsMatched ? matchedColor : face != null ? Color.white :
            IsRevealed ? frontColor : backColor;
        bool hasIcon = iconImage != null && iconImage.sprite != null;
        wordText.gameObject.SetActive(!hasIcon);
        if (iconImage != null) iconImage.gameObject.SetActive(hasIcon && IsRevealed);
        cardButton.interactable = !IsMatched && !IsRevealed;
    }

    private void CompleteAnimation()
    {
        transform.localScale = restScale;
        transform.localRotation = restRotation;
        IsAnimating = false;
        animationRoutine = null;
        ApplyFace();
    }

    private void StopAnimation()
    {
        if (animationRoutine != null) StopCoroutine(animationRoutine);
        CompleteAnimation();
    }

    public void SetMatched()
    {
        IsMatched = true;
        StopAnimation();
        IsAnimating = true;
        animationRoutine = StartCoroutine(AnimateMatched());
    }

    private IEnumerator AnimateMatched()
    {
        float elapsed = 0f;
        while (elapsed < 0.32f)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.deltaTime;
                float pulse = Mathf.Sin(Mathf.Clamp01(elapsed / 0.32f) * Mathf.PI);
                transform.localScale = restScale * (1f + 0.1f * pulse);
                cardImage.color = Color.Lerp(matchedColor, Color.white, pulse * 0.85f);
            }
            yield return null;
        }
        CompleteAnimation();
    }

    public void Lock()
    {
        if (!IsMatched) StopAnimation();
        cardButton.interactable = false;
    }

    private void OnDisable()
    {
        if (cardButton != null && wordText != null && cardImage != null) StopAnimation();
    }
}
