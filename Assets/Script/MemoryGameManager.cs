using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class MemoryGameManager : MonoBehaviour
{
    [Header("카드 연결")]
    public Transform cardBoard;
    public MemoryCard cardPrefab;

    [Header("UI")]
    public TMP_Text pairText;

    [Header("결과창")]
    public GameObject resultPanel;
    public TMP_Text resultText;

    [Header("게임 설정")]
    public float flipBackDelay = 0.8f;

    [Header("시험 설정")]
    [Min(1)] public int maxHearts = StoryRules.MemoryFullHearts;
    [Min(0f)] public float previewTime = 3f;

    [Header("서로 다른 단어 8개")]
    public string[] words =
    {
        "사과", "바다", "학교", "게임",
        "고양이", "노트북", "하늘", "친구"
    };

    public UnityEngine.UI.Image heartsImage;
    public Sprite[] heartSprites;
    private HeartBeatUI heartBeat;
    public Sprite[] cardIcons;
    public MiniGameSceneFlow sceneFlow;

    private void Awake() => sceneFlow = MiniGameSceneFlow.Attach(this, sceneFlow);

    private MemoryCard firstCard;
    private MemoryCard secondCard;

    private int matchedPairs;
    private int attempts;
    private int hearts;
    private UnityEngine.UI.Image[] heartIcons;
    private Sprite fullHeart, emptyHeart;
    private float previewRemaining;
    private TMP_Text memorizationNotice;
    private readonly List<MemoryCard> cards = new List<MemoryCard>();

    private bool isChecking;
    private bool isFinished;
    private int consecutiveMatches;

    private bool awaitingCountdown = true;

    private IEnumerator Start()
    {
        hearts = maxHearts;
        BuildHeartDisplay();
        previewRemaining = previewTime;
        heartBeat = HeartBeatUI.Attach(heartsImage, hearts);

        if (resultPanel != null)
        {
            resultPanel.SetActive(false);
        }

        if (resultText != null)
        {
            resultText.gameObject.SetActive(true);
        }

        if (!ValidateWords())
        {
            FinishGame(false);
            yield break;
        }

        CreateCards();
        CreateMemorizationNotice();
        UpdateUI();
        foreach (MemoryCard card in cards) card.Hide(false);
        if (memorizationNotice != null) memorizationNotice.transform.parent.gameObject.SetActive(false);
        while (SettingsMenu.BlocksGameplay) yield return null;
        foreach (MemoryCard card in cards) card.Reveal(false);
        previewRemaining = previewTime;
        awaitingCountdown = false;
        shownPreview = -1;
        GameAudio.Cue("card_shuffle",0.45f);
        UpdateUI();
    }

    private void Update()
    {
        if (SettingsMenu.BlocksGameplay || awaitingCountdown)
            return;

        if (isFinished)
            return;

        if (previewRemaining > 0f)
        {
            previewRemaining = Mathf.Max(0f, previewRemaining - Time.deltaTime);
            if (previewRemaining <= 0f)
                foreach (MemoryCard card in cards)
                    card.Hide();
        }

        UpdateUI();
    }

    private void CreateMemorizationNotice()
    {
        if (previewRemaining <= 0f || cardBoard == null) return;
        Canvas canvas = cardBoard.GetComponentInParent<Canvas>();
        if (canvas == null) return;
        var banner = new GameObject("Memorization Notice", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        var rect = banner.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -175f);
        rect.sizeDelta = new Vector2(1100f, 64f);
        var background = banner.GetComponent<UnityEngine.UI.Image>();
        background.color = new Color32(34, 59, 108, 245);
        background.raycastTarget = false;
        var label = new GameObject("Countdown", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(rect, false);
        memorizationNotice = label.GetComponent<TMP_Text>();
        memorizationNotice.rectTransform.anchorMin = Vector2.zero;
        memorizationNotice.rectTransform.anchorMax = Vector2.one;
        memorizationNotice.rectTransform.offsetMin = new Vector2(20f, 0f);
        memorizationNotice.rectTransform.offsetMax = new Vector2(-20f, 0f);
        memorizationNotice.font = pairText != null ? pairText.font : TMP_Settings.defaultFontAsset;
        memorizationNotice.fontSize = 32f;
        memorizationNotice.alignment = TextAlignmentOptions.Midline;
        memorizationNotice.color = Color.white;
        memorizationNotice.raycastTarget = false;
    }

    private bool ValidateWords()
    {
        if (words == null || words.Length != 8)
        {
            Debug.LogError("Words에는 단어 8개가 필요합니다.");
            return false;
        }

        HashSet<string> uniqueWords = new HashSet<string>();

        foreach (string word in words)
        {
            if (string.IsNullOrWhiteSpace(word) ||
                !uniqueWords.Add(word.Trim()))
            {
                Debug.LogError(
                    "빈 단어 없이 서로 다른 단어 8개를 입력해주세요."
                );

                return false;
            }
        }

        return true;
    }

    private void CreateCards()
    {
        List<string> deck = new List<string>();

        foreach (string word in words)
        {
            deck.Add(word.Trim());
            deck.Add(word.Trim());
        }

        for (int i = deck.Count - 1; i > 0; i--)
        {
            int randomIndex = Random.Range(0, i + 1);

            string temp = deck[i];
            deck[i] = deck[randomIndex];
            deck[randomIndex] = temp;
        }

        foreach (string word in deck)
        {
            MemoryCard card = Instantiate(cardPrefab, cardBoard);
            card.Initialize(word, this);
            int iconIndex = System.Array.IndexOf(words, word);
            if (cardIcons != null && iconIndex >= 0 && iconIndex < cardIcons.Length)
                card.SetIcon(cardIcons[iconIndex]);
            cards.Add(card);
            if (previewRemaining > 0f)
                card.Reveal(false);
        }
    }

    public void SelectCard(MemoryCard card)
    {
        if (SettingsMenu.BlocksGameplay || isFinished || isChecking || previewRemaining > 0f ||
            card.IsRevealed || card.IsMatched || card.IsAnimating)
        {
            return;
        }

        card.Reveal();
        GameAudio.Cue("card_flip",0.45f);

        if (firstCard == null)
        {
            firstCard = card;
            return;
        }

        secondCard = card;
        attempts++;

        UpdateUI();
        StartCoroutine(CheckPair());
    }

    private IEnumerator CheckPair()
    {
        isChecking = true;
        while (firstCard.IsAnimating || secondCard.IsAnimating)
        {
            yield return null;
            if (isFinished) yield break;
        }

        if (firstCard.Word == secondCard.Word)
        {
            firstCard.SetMatched();
            secondCard.SetMatched();

            matchedPairs++;
            consecutiveMatches++;
            GameAudio.Cue("card_match",0.55f);
            if (consecutiveMatches >= 2) GameAudio.Cue("combo",0.3f);
        }
        else
        {
            hearts--;
            consecutiveMatches = 0;
            GameAudio.Cue("card_mismatch",0.5f);
            GameAudio.Cue("heart_lose",0.35f);
            firstCard.PlayMismatch();
            secondCard.PlayMismatch();
            UpdateUI();
            yield return new WaitForSeconds(Mathf.Max(flipBackDelay,
                Mathf.Max(firstCard.mismatchDuration, secondCard.mismatchDuration)));

            if (isFinished)
                yield break;

            firstCard.Hide();
            secondCard.Hide();
            while (firstCard.IsAnimating || secondCard.IsAnimating)
            {
                yield return null;
                if (isFinished) yield break;
            }
        }

        firstCard = null;
        secondCard = null;

        UpdateUI();

        if (matchedPairs == 8)
        {
            FinishGame(true);
        }
        else if (hearts <= 0)
        {
            FinishGame(false);
        }

        isChecking = false;
    }

    private int shownHearts = -1, shownPairs = -1, shownPreview = -1;

    private void BuildHeartDisplay()
    {
        if (heartsImage == null || heartSprites == null || heartSprites.Length < 4) return;
        fullHeart = SingleHeart(heartSprites[3]);
        emptyHeart = SingleHeart(heartSprites[0]);
        heartsImage.enabled = false;
        heartsImage.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 360f);
        heartIcons = new UnityEngine.UI.Image[maxHearts];
        for (int i = 0; i < maxHearts; i++)
        {
            var obj = new GameObject("Heart " + (i + 1), typeof(RectTransform), typeof(UnityEngine.UI.Image));
            var rect = obj.GetComponent<RectTransform>();
            rect.SetParent(heartsImage.transform, false);
            rect.anchorMin = new Vector2((float)i / maxHearts, 0f);
            rect.anchorMax = new Vector2((float)(i + 1) / maxHearts, 1f);
            rect.offsetMin = new Vector2(2f, 0f);
            rect.offsetMax = new Vector2(-2f, 0f);
            var image = obj.GetComponent<UnityEngine.UI.Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
            heartIcons[i] = image;
        }
    }

    private static Sprite SingleHeart(Sprite strip)
    {
        if (strip == null) return null;
        Rect area = strip.rect;
        area.width /= 3f;
        return Sprite.Create(strip.texture, area, new Vector2(0.5f, 0.5f), strip.pixelsPerUnit, 0, SpriteMeshType.FullRect);
    }

    private void OnDestroy()
    {
        if (memorizationNotice != null) Destroy(memorizationNotice.transform.parent.gameObject);
        if (fullHeart != null) Destroy(fullHeart);
        if (emptyHeart != null) Destroy(emptyHeart);
    }

    private void UpdateUI()
    {
        if (heartBeat != null) heartBeat.SetHearts(hearts);
        int preview = Mathf.CeilToInt(previewRemaining);
        if (preview != shownPreview)
        {
            if (preview > 0) GameAudio.Cue("countdown_beep",0.35f);
            else if (shownPreview > 0) GameAudio.Cue("countdown_go",0.45f);
        }
        if (shownHearts == hearts && shownPairs == matchedPairs && shownPreview == preview)
            return;
        shownHearts = hearts;
        shownPairs = matchedPairs;
        shownPreview = preview;
        if (memorizationNotice != null)
        {
            memorizationNotice.transform.parent.gameObject.SetActive(previewRemaining > 0f && !isFinished);
            if (previewRemaining > 0f)
                memorizationNotice.SetText("{0}초 동안 카드 위치를 기억하세요!  ·  {1}", Mathf.CeilToInt(previewTime), preview);
        }

        if (heartIcons != null)
            for (int i = 0; i < heartIcons.Length; i++)
                heartIcons[i].sprite = i < hearts ? fullHeart : emptyHeart;

        if (pairText != null)
        {
            pairText.SetText("짝 : {0} / 8", matchedPairs);
        }

    }

    private void FinishGame(bool success)
    {
        if (isFinished)
            return;

        isFinished = true;
        foreach (MemoryCard card in cards) card.Lock();
        if (heartBeat != null) heartBeat.Stop();

        if (!success)
            hearts = 0;

        Grade grade = StoryRules.GradeForHearts(hearts, 2);

        string title = success ? "클리어!" : "실패";

        ShowResult(
            title + "\n\n" +
            "등급 : " + grade + "\n" +
            "맞춘 짝 : " + matchedPairs + " / 8\n" +
            "총 시도 : " + attempts + "회\n" +
            "남은 하트 : " + hearts + " / " + maxHearts + " · " + StoryRules.PointsForHearts(hearts, 2) + "점"
        );

        UIPresentation.ShowResult(resultPanel, resultText, grade, hearts, sceneFlow, 2);
        if (sceneFlow != null)
        {
            sceneFlow.OnGameFinished(hearts);
        }
    }

    private void ShowResult(string message)
    {
        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
        }

        if (resultText != null)
        {
            resultText.text = message;
        }
    }
}
