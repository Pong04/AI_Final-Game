using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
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
    public float spawnInterval = 3f;

    public float fallSpeed = 80f;

    [Header("출제 단어")]
    public string[] words =
    {
        "졸업유예", "초과학기", "화석", "낙제",
        "팀플", "과제", "시간", "대학원",
        "취업", "자소서", "교수님면담", "성적"
    };

    public UnityEngine.UI.Image heartsImage;
    public Sprite[] heartSprites;
    private HeartBeatUI heartBeat;
    public MiniGameSceneFlow sceneFlow;

    private class FallingWord
    {
        public RectTransform bubble;
        public string answer;
        public TMP_Text view;
        public CanvasGroup group;
        public UnityEngine.UI.Image background;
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
    private static string[] cachedApiWords;
    private static bool preloadingWords;
    private static float retryWordsAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetWordCache()
    {
        cachedApiWords = null;
        preloadingWords = false;
        retryWordsAt = 0f;
    }

    [System.Serializable] private class WordApiConfig { public string endpoint; }
    [System.Serializable] private class WordBatch { public string[] words; }

    private IEnumerator Start()
    {
        currentLives = maxLives;
        heartBeat = HeartBeatUI.Attach(heartsImage, currentLives);
        remainingTime = playTime;
        score = 0;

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
        yield return PrepareWords();
        while (SettingsMenu.BlocksGameplay) yield return null;
        spawnTimer = 0f;
        yield return new WaitForSeconds(1.5f);
        while (SettingsMenu.BlocksGameplay) yield return null;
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

        remainingTime = Mathf.Max(
            0f,
            remainingTime - Time.deltaTime
        );

        // 단어를 아래로 이동
        for (int i = activeWords.Count - 1; i >= 0; i--)
        {
            FallingWord word = activeWords[i];
            RectTransform rect = word.bubble;

            rect.anchoredPosition +=
                Vector2.down * fallSpeed * Time.deltaTime;

            // 단어 아래쪽이 영역 바닥에 닿으면 목숨 감소
            if (rect.anchoredPosition.y -
                rect.rect.height * 0.5f <= 0f)
            {
                RemoveWord(i, false);
                currentLives--;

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
        if (wordDeck.Count == 0)
            return;

        string answer = wordDeck.Dequeue();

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
                group = bubble.gameObject.AddComponent<CanvasGroup>() };
        }

        word.answer = answer.Trim();
        word.view.text = word.answer;
        word.bubble.localScale = Vector3.one;
        word.bubble.localRotation = Quaternion.identity;
        word.group.alpha = 1f;
        word.background.color = new Color32(237, 247, 255, 255);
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

    private IEnumerator PrepareWords()
    {
        TMP_Text notice = Instantiate(wordPrefab, wordArea);
        notice.text = "출제 단어를 준비하고 있어요...";
        notice.rectTransform.anchorMin = notice.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        notice.rectTransform.anchoredPosition = Vector2.zero;
        notice.rectTransform.sizeDelta = new Vector2(800f, 100f);
        notice.alignment = TextAlignmentOptions.Center;
        notice.raycastTarget = false;
        notice.gameObject.SetActive(true);
        int needed = Mathf.CeilToInt(playTime / Mathf.Max(0.1f, spawnInterval)) + 1;
        var candidates = new List<string>();
        var unique = new HashSet<string>(System.StringComparer.Ordinal);
        SettingsMenu.WarmTypingWords();
        float waitUntil = Time.realtimeSinceStartup + 1.5f;
        while (preloadingWords && cachedApiWords == null && Time.realtimeSinceStartup < waitUntil)
            yield return null;
        AddWords(cachedApiWords, candidates, unique);
        // A failed/short response must not shorten the round or stall spawning.
        if (candidates.Count < needed)
        {
            TextAsset fallback = Resources.Load<TextAsset>("TypingWordsFallback");
            if (fallback != null) AddWords(JsonUtility.FromJson<WordBatch>(fallback.text).words, candidates, unique);
            AddWords(words, candidates, unique);
        }
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            string temp = candidates[i]; candidates[i] = candidates[j]; candidates[j] = temp;
        }
        foreach (string word in candidates) wordDeck.Enqueue(word);
        Destroy(notice.gameObject);
    }

    public static IEnumerator PreloadWords()
    {
        if (cachedApiWords != null || preloadingWords || Time.realtimeSinceStartup < retryWordsAt) yield break;
        preloadingWords = true;
        TextAsset configAsset = Resources.Load<TextAsset>("TypingWordApi");
        WordApiConfig config = configAsset != null ? JsonUtility.FromJson<WordApiConfig>(configAsset.text) : null;
        bool validEndpoint = config != null && System.Uri.TryCreate(config.endpoint, System.UriKind.Absolute, out System.Uri endpoint)
            && (endpoint.Scheme == "https" || (endpoint.Scheme == "http" && endpoint.IsLoopback && (Application.isEditor || Debug.isDebugBuild)));
        if (validEndpoint)
        {
            using (UnityWebRequest request = new UnityWebRequest(config.endpoint, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{\"count\":" + 48 + "}"));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 25;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        WordBatch batch = JsonUtility.FromJson<WordBatch>(request.downloadHandler.text);
                        cachedApiWords = batch != null ? batch.words : null;
                    }
                    catch (System.ArgumentException) { Debug.LogWarning("출제 단어 응답 형식이 올바르지 않아 예비 단어를 사용합니다."); }
                }
                else Debug.LogWarning("출제 단어 서버에 연결하지 못해 예비 단어를 사용합니다. HTTP " + request.responseCode);
            }
        }
        preloadingWords = false;
        retryWordsAt = Time.realtimeSinceStartup + 30f;
    }

    private static void AddWords(string[] source, List<string> target, HashSet<string> unique)
    {
        if (source == null) return;
        foreach (string raw in source)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            string word = raw.Trim().Normalize(NormalizationForm.FormC);
            if (word.Length < 2 || word.Length > 6) continue;
            bool valid = true;
            foreach (char c in word) if (c < '\uAC00' || c > '\uD7A3') { valid = false; break; }
            if (valid && unique.Add(word)) target.Add(word);
        }
    }

    private void CheckSpaceSubmit(string text)
    {
        if (SettingsMenu.BlocksGameplay || isFinished || isSubmitting)
            return;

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
            RemoveWord(targetIndex, true);
            score++;
        }

        typingInput.SetTextWithoutNotify("");
        typingInput.ActivateInputField();

        UpdateUI();
        isSubmitting = false;
    }

    private void RemoveWord(int index, bool success)
    {
        FallingWord word = activeWords[index];
        activeWords.RemoveAt(index);
        StartCoroutine(AnimateRemovedWord(word, success));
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
        if (shownLives == currentLives && shownScore == score && shownTime == seconds)
            return;
        shownLives = currentLives;
        shownScore = score;
        shownTime = seconds;

        if (heartsImage != null && heartSprites != null && heartSprites.Length == 4)
            heartsImage.sprite = heartSprites[Mathf.Clamp(currentLives, 0, 3)];

        if (livesText != null)
            livesText.SetText("LIFE : {0}", currentLives);

        if (timerText != null)
            timerText.SetText("TIME : {0}", Mathf.CeilToInt(remainingTime));

        if (scoreText != null)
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
