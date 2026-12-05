using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using System.Text;

public class TypingGameManager : MonoBehaviour
{
    [Header("UI 연결")]
    public RectTransform wordArea;
    public TMP_Text wordPrefab;
    public TMP_InputField typingInput;

    public TMP_Text livesText;
    public TMP_Text timerText;
    public TMP_Text scoreText;
    public TMP_Text resultText;
    public GameObject resultPanel;

    [Header("게임 설정")]
    public int maxLives = 3;
    public float playTime = 60f;

    [Min(0.1f)]
    public float spawnInterval = 2f;

    [Header("회복 단어")]
    [Range(0f, 1f)] public float recoveryWordChance = 0.15f;

    public float fallSpeed = 80f;

    [Header("캐릭터 표정")]
    public MiniGameSpriteAnimation professorAnimation;
    public MiniGameSpriteAnimation studentAnimation;
    public TMP_Text professorSpeech;
    public Sprite[] professorAngry;
    public Sprite[] studentSad;
    public Sprite[] professorHappy;
    public Sprite[] studentHappy;

    [Header("시간에 따른 난이도")]
    [Min(1f)] public float endSpeedMultiplier = 2f;

    [Header("출제 단어 (최대 50개, 한글 2~6글자)")]
    public string[] words =
    {
        "강의계획서",
        "수강신청",
        "수강정정",
        "전공필수",
        "전공선택",
        "교양필수",
        "복수전공",
        "부전공",
        "이수학점",
        "졸업학점",
        "출석부",
        "출석인정",
        "공결신청",
        "중간고사",
        "기말고사",
        "성적평가",
        "성적정정",
        "상대평가",
        "절대평가",
        "평균평점",
        "지도교수",
        "담당교수",
        "교수연구실",
        "학과사무실",
        "조교실",
        "대학원",
        "석사과정",
        "박사과정",
        "학위논문",
        "졸업논문",
        "논문심사",
        "논문지도",
        "참고문헌",
        "선행연구",
        "연구방법",
        "연구윤리",
        "자료분석",
        "설문조사",
        "실험보고서",
        "조별과제",
        "과제제출",
        "발표자료",
        "학술대회",
        "학술지",
        "세미나",
        "장학금",
        "등록금",
        "계절학기",
        "졸업요건",
        "현장실습"
    };

    public UnityEngine.UI.Image heartsImage;
    public Sprite[] heartSprites;
    private HeartBeatUI heartBeat;
    public MiniGameSceneFlow sceneFlow;

    private void Awake() => sceneFlow = MiniGameSceneFlow.Attach(this, sceneFlow);

    private class FallingWord
    {
        public RectTransform bubble;
        public string answer;
        public TMP_Text view;
        public CanvasGroup group;
        public UnityEngine.UI.Image background;
        public bool restoresLife;
        public TMP_Text recoveryBadge;
        public Color normalTextColor;
    }

    private readonly List<FallingWord> activeWords =
        new List<FallingWord>();

    private readonly Stack<FallingWord> availableWords = new Stack<FallingWord>();

    private int currentLives;
    private int score;
    private float remainingTime;
    private float spawnTimer;
    private bool isFinished;
    private bool isSubmitting;
    private bool wordsReady;
    private readonly Queue<string> wordDeck = new Queue<string>();
    private readonly List<string> roundWords = new List<string>();
    private string lastWord;
    private float speechRemaining;
    private int speechPriority;
    private const string DefaultSpeech = "써보세요!";
    private static readonly string[] CorrectSpeech = { "좋아요!", "맞아요!", "잘했어요!" };
    private static readonly string[] MilestoneSpeech = { "훌륭해요!", "아주 좋아요!", "멋집니다!" };
    private static readonly string[] MissSpeech = { "다시 써요!", "집중해요!", "신중하게!" };

    private IEnumerator Start()
    {
        currentLives = maxLives;
        heartBeat = HeartBeatUI.Attach(heartsImage, currentLives);
        remainingTime = playTime;
        score = 0;
        if (professorSpeech != null)
        {
            professorSpeech.text = DefaultSpeech;
            professorSpeech.enableAutoSizing = true;
            professorSpeech.fontSize = 21f;
            professorSpeech.fontSizeMin = 16f;
            professorSpeech.fontSizeMax = 21f;
            professorSpeech.textWrappingMode = TextWrappingModes.NoWrap;
            professorSpeech.margin = new Vector4(12f, 4f, 12f, 4f);
        }

        if (resultPanel != null)
        {
            resultPanel.SetActive(false);
        }

        if (resultText != null)
        {
            resultText.gameObject.SetActive(true);
        }

        typingInput.lineType = TMP_InputField.LineType.SingleLine;
        typingInput.onSubmit.AddListener(SubmitWord);
        typingInput.onValueChanged.AddListener(CheckSpaceSubmit);
        typingInput.SetTextWithoutNotify("");

        UpdateUI();
        typingInput.interactable = false;
        PrepareWords();
        while (SettingsMenu.BlocksGameplay) yield return null;
        spawnTimer = 0f;
        wordsReady = true;
        typingInput.interactable = true;
        SpawnWord();

        typingInput.ActivateInputField();
    }

    private void Update()
    {
        if (SettingsMenu.BlocksGameplay)
            return;

        if (isFinished || !wordsReady)
            return;

        if (speechRemaining > 0f)
        {
            speechRemaining -= Time.deltaTime;
            if (speechRemaining <= 0f && professorSpeech != null) professorSpeech.text = DefaultSpeech;
        }

        remainingTime = Mathf.Max(
            0f,
            remainingTime - Time.deltaTime
        );

        float progress = playTime > 0f ? Mathf.Clamp01(1f - remainingTime / playTime) : 1f;
        float currentFallSpeed = fallSpeed * Mathf.Lerp(1f, Mathf.Max(1f, endSpeedMultiplier), progress);

        // 단어를 아래로 이동
        for (int i = activeWords.Count - 1; i >= 0; i--)
        {
            FallingWord word = activeWords[i];
            RectTransform rect = word.bubble;

            rect.anchoredPosition +=
                Vector2.down * currentFallSpeed * Time.deltaTime;

            // 단어 아래쪽이 영역 바닥에 닿으면 목숨 감소
            if (rect.anchoredPosition.y -
                rect.rect.height * 0.5f <= 0f)
            {
                RemoveWord(i, false);
                currentLives--;
                ShowProfessorSpeech(MissSpeech[Mathf.Clamp(maxLives - currentLives - 1, 0, MissSpeech.Length - 1)], 1.4f, 2);
                if (professorAnimation != null) professorAnimation.React(professorAngry, 1.4f, 1);
                if (studentAnimation != null) studentAnimation.React(studentSad, 1.4f, 1);

                if (currentLives <= 0)
                {
                    FinishGame(false);
                    return;
                }
            }
        }

        if (remainingTime <= 0f)
        {
            FinishGame(true);
            return;
        }

        spawnTimer += Time.deltaTime;

        if (spawnTimer >= Mathf.Max(0.1f, spawnInterval))
        {
            spawnTimer = 0f;
            SpawnWord();
        }

        UpdateUI();
    }

    private void SpawnWord()
    {
        if (wordDeck.Count == 0) ShuffleWords();
        if (wordDeck.Count == 0) return;

        string answer = wordDeck.Dequeue();
        GameAudio.Cue("word_spawn",0.2f);
        lastWord = answer;

        if (string.IsNullOrWhiteSpace(answer))
            return;

        FallingWord word;
        if (availableWords.Count > 0)
        {
            word = availableWords.Pop();
        }
        else
        {
            TMP_Text view = Instantiate(wordPrefab, wordArea);
            RectTransform bubble = new GameObject("Word Bubble", typeof(RectTransform), typeof(UnityEngine.UI.Image))
                .GetComponent<RectTransform>();
            bubble.SetParent(wordArea, false);
            bubble.sizeDelta = view.rectTransform.sizeDelta + new Vector2(20f, 8f);
            UnityEngine.UI.Image background = bubble.GetComponent<UnityEngine.UI.Image>();
            background.color = new Color32(237, 247, 255, 255);
            background.raycastTarget = false;
            view.raycastTarget = false;
            view.rectTransform.SetParent(bubble, false);
            view.rectTransform.anchorMin = view.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            view.rectTransform.anchoredPosition = Vector2.zero;
            bubble.anchorMin = bubble.anchorMax = Vector2.zero;
            bubble.pivot = new Vector2(0.5f, 0.5f);
            word = new FallingWord { bubble = bubble, view = view, background = background,
                group = bubble.gameObject.AddComponent<CanvasGroup>(), normalTextColor = view.color };
        }

        word.answer = answer.Trim();
        word.restoresLife = Random.value < Mathf.Clamp01(recoveryWordChance);
        word.view.text = word.answer;
        word.view.color = word.restoresLife ? new Color32(20, 85, 55, 255) : word.normalTextColor;
        if (word.restoresLife && word.recoveryBadge == null)
        {
            var badgeObject = new GameObject("Recovery Tag", typeof(RectTransform), typeof(TextMeshProUGUI));
            RectTransform badgeRect = (RectTransform)badgeObject.transform;
            badgeRect.SetParent(word.bubble, false);
            badgeRect.anchorMin = badgeRect.anchorMax = new Vector2(0.5f, 1f);
            badgeRect.pivot = new Vector2(0.5f, 0f);
            badgeRect.anchoredPosition = new Vector2(0f, 3f);
            badgeRect.sizeDelta = new Vector2(word.bubble.sizeDelta.x, 28f);
            word.recoveryBadge = badgeObject.GetComponent<TMP_Text>();
            word.recoveryBadge.font = word.view.font;
            word.recoveryBadge.text = "HP +1";
            word.recoveryBadge.fontSize = 20f;
            word.recoveryBadge.alignment = TextAlignmentOptions.Center;
            word.recoveryBadge.color = new Color32(255, 232, 110, 255);
            word.recoveryBadge.outlineWidth = 0.15f;
            word.recoveryBadge.outlineColor = new Color32(15, 25, 65, 255);
            word.recoveryBadge.raycastTarget = false;
        }
        if (word.recoveryBadge != null) word.recoveryBadge.gameObject.SetActive(word.restoresLife);
        word.bubble.localScale = Vector3.one;
        word.bubble.localRotation = Quaternion.identity;
        word.group.alpha = 1f;
        word.background.color = word.restoresLife ? new Color32(166, 245, 191, 255) : new Color32(237, 247, 255, 255);
        word.view.gameObject.SetActive(true);
        RectTransform rect = word.bubble;
        rect.gameObject.SetActive(true);

        float halfWidth = rect.rect.width * 0.5f;
        float halfHeight = rect.rect.height * 0.5f;
        float areaWidth = wordArea.rect.width;

        float x = areaWidth <= rect.rect.width
            ? areaWidth * 0.5f
            : Random.Range(halfWidth, areaWidth - halfWidth);

        rect.anchoredPosition = new Vector2(
            x,
            wordArea.rect.height - halfHeight
        );

        activeWords.Add(word);
    }

    private void PrepareWords()
    {
        var unique = new HashSet<string>(System.StringComparer.Ordinal);
        roundWords.Clear();
        if (words != null)
        {
            foreach (string raw in words)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string word = raw.Trim().Normalize(NormalizationForm.FormC);
                if (word.Length < 2 || word.Length > 6) continue;
                bool valid = true;
                foreach (char c in word) if (c < '\uAC00' || c > '\uD7A3') { valid = false; break; }
                if (valid && unique.Add(word)) roundWords.Add(word);
                if (roundWords.Count == 50) break;
            }
        }
        ShuffleWords();
    }

    private void ShuffleWords()
    {
        // Draw every word once before reshuffling; never repeat across a bag boundary.
        for (int i = roundWords.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            string temp = roundWords[i]; roundWords[i] = roundWords[j]; roundWords[j] = temp;
        }
        if (roundWords.Count > 1 && roundWords[0] == lastWord)
        {
            int j = Random.Range(1, roundWords.Count);
            string temp = roundWords[0]; roundWords[0] = roundWords[j]; roundWords[j] = temp;
        }
        wordDeck.Clear();
        foreach (string word in roundWords) wordDeck.Enqueue(word);
    }

    private void CheckSpaceSubmit(string text)
    {
        if (SettingsMenu.BlocksGameplay || isFinished || isSubmitting)
            return;
        if (wordsReady && !string.IsNullOrEmpty(text)) GameAudio.Cue("key_type_" + (text.Length % 4 + 1),0.14f);

        // 입력한 내용 끝에 스페이스가 있으면 제출
        if (!text.EndsWith(" "))
            return;

        string answer = text.Trim();

        // 스페이스를 제거하되 입력 이벤트를 다시 발생시키지 않음
        typingInput.SetTextWithoutNotify(answer);

        if (string.IsNullOrEmpty(answer))
            return;

        SubmitWord(answer);
    }

    private void SubmitWord(string submittedText)
    {
        if (SettingsMenu.BlocksGameplay || isFinished || isSubmitting)
            return;
        GameAudio.Cue("key_enter",0.2f);

        StartCoroutine(CheckAnswer(submittedText));
    }

    private IEnumerator CheckAnswer(string submittedText)
    {
        isSubmitting = true;

        // 입력창의 해당 프레임 처리가 끝난 뒤 확인
        yield return null;
        while (SettingsMenu.BlocksGameplay)
            yield return null;

        if (isFinished)
        {
            isSubmitting = false;
            yield break;
        }

        string answer = typingInput.text.Trim();

        if (string.IsNullOrEmpty(answer))
        {
            answer = submittedText.Trim();
        }

        int targetIndex = -1;
        float lowestY = float.MaxValue;

        for (int i = 0; i < activeWords.Count; i++)
        {
            if (activeWords[i].answer != answer)
                continue;

            float y = activeWords[i].bubble.anchoredPosition.y;

            // 동일한 단어 중 가장 아래의 단어 선택
            if (y < lowestY)
            {
                lowestY = y;
                targetIndex = i;
            }
        }

        if (targetIndex >= 0)
        {
            bool restoresLife = activeWords[targetIndex].restoresLife;
            RemoveWord(targetIndex, true);
            score++;
            GameAudio.Cue("word_correct",0.45f);
            if (score % 5 == 0)
            {
                GameAudio.Cue("score_up",0.4f);
                ShowProfessorSpeech(MilestoneSpeech[(score / 5 - 1) % MilestoneSpeech.Length], 1.2f, 1);
                if (professorAnimation != null) professorAnimation.React(professorHappy, 1.2f);
                if (studentAnimation != null) studentAnimation.React(studentHappy, 1.2f);
            }
            else ShowProfessorSpeech(CorrectSpeech[(score - 1) % CorrectSpeech.Length], 0.9f);
            if (restoresLife) TryRestoreLife();
        }
        else
        {
            GameAudio.Cue("word_wrong",0.35f);
            ShowProfessorSpeech("확인해요!", 0.9f);
        }

        typingInput.SetTextWithoutNotify("");
        typingInput.ActivateInputField();

        UpdateUI();
        isSubmitting = false;
    }

    private bool TryRestoreLife()
    {
        int limit = Mathf.Min(maxLives, StoryRules.FullHearts);
        if (currentLives >= limit) return false;
        currentLives = Mathf.Min(limit, currentLives + 1);
        GameAudio.Cue("bonus_pickup", 0.5f);
        ShowProfessorSpeech("체력 회복!", 1.1f, 2);
        return true;
    }

    private void RemoveWord(int index, bool success)
    {
        if (!success)
        {
            GameAudio.Cue("player_damage",0.5f);
            GameAudio.Cue("heart_lose",0.35f);
        }
        else GameAudio.Cue("word_destroy",0.15f);
        FallingWord word = activeWords[index];
        activeWords.RemoveAt(index);
        StartCoroutine(AnimateRemovedWord(word, success));
    }

    private void ShowProfessorSpeech(string message, float duration, int priority = 0)
    {
        if (professorSpeech == null || (speechRemaining > 0f && priority < speechPriority)) return;
        professorSpeech.text = message;
        speechRemaining = duration;
        speechPriority = priority;
        UIPresentation.Pulse(professorSpeech.gameObject, 0.04f);
    }

    private IEnumerator AnimateRemovedWord(FallingWord word, bool success)
    {
        CanvasGroup group = word.group;
        var background = word.background;
        Vector2 origin = word.bubble.anchoredPosition;
        float elapsed = 0f;
        const float duration = 0.24f;
        if (!success) background.color = new Color32(255, 130, 130, 255);
        while (elapsed < duration)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                group.alpha = 1f - t;
                word.bubble.localScale = Vector3.one * (1f + (success ? 0.2f : 0.04f) * Mathf.Sin(t * Mathf.PI));
                word.bubble.anchoredPosition = origin + (success ? Vector2.up * (24f * t) :
                    Vector2.right * (Mathf.Sin(t * 32f) * 9f * (1f - t)));
            }
            yield return null;
        }
        word.bubble.gameObject.SetActive(false);
        availableWords.Push(word);
    }

    private int shownLives = -1, shownScore = -1, shownTime = -1;

    private void UpdateUI()
    {
        if (heartBeat != null) heartBeat.SetHearts(currentLives);
        int seconds = Mathf.CeilToInt(remainingTime);
        if (shownTime != seconds && seconds > 0 && seconds <= 10)
        {
            GameAudio.Cue(seconds == 10 ? "timer_warning" : "timer_tick",0.28f);
        }
        if (shownLives == currentLives && shownScore == score && shownTime == seconds)
            return;
        bool livesChanged = shownLives != currentLives;
        bool scoreChanged = shownScore != score;
        bool timeChanged = shownTime != seconds;
        shownLives = currentLives;
        shownScore = score;
        shownTime = seconds;

        if (livesChanged && heartsImage != null && heartSprites != null && heartSprites.Length == 4)
            heartsImage.sprite = heartSprites[Mathf.Clamp(currentLives, 0, 3)];

        if (livesChanged && livesText != null)
            livesText.SetText("LIFE : {0}", currentLives);

        if (timeChanged && timerText != null)
            timerText.SetText("TIME : {0}", Mathf.CeilToInt(remainingTime));

        if (scoreChanged && scoreText != null)
            scoreText.SetText("SCORE : {0}", score);
    }

    private void FinishGame(bool survived)
    {
        if (isFinished)
            return;

        isFinished = true;
        if (heartBeat != null) heartBeat.Stop();

        typingInput.DeactivateInputField();
        typingInput.interactable = false;

        UpdateUI();

        Grade grade = StoryRules.GradeForHearts(currentLives);

        float elapsedTime = Mathf.Clamp(
            playTime - remainingTime,
            0f,
            playTime
        );

        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
        }

        if (resultText != null)
        {
            string title = survived ? "클리어!" : "실패";

            resultText.text =
                title + "\n\n" +
                "등급 : " + grade + "\n" +
                "맞힌 단어 : " + score + "개\n" +
                "남은 목숨 : " + currentLives + "\n" +
                "생존 시간 : " + elapsedTime.ToString("F1") + "초";
        }

        UIPresentation.ShowResult(resultPanel, resultText, grade, currentLives, sceneFlow, 3);
        if (sceneFlow != null)
        {
            sceneFlow.OnGameFinished(currentLives);
        }
    }

    private void OnDestroy()
    {
        if (typingInput != null)
        {
            typingInput.onSubmit.RemoveListener(SubmitWord);
            typingInput.onValueChanged.RemoveListener(CheckSpaceSubmit);
        }
    }
}
