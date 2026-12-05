using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using UnityEngine.UI;
using UnityEngine.EventSystems;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

#if UNITY_EDITOR
using UnityEditor;
#endif

// 미니게임 등급
public enum Grade { A, B, F }

[System.Serializable]
public class DialogueLine
{
    public string speaker;              // 비워두면 지문(나레이션)으로 표시
    public string background;
    public string portrait;
    public string illustration;

    [TextArea(2, 5)]
    public string dialogue;
    public int choiceEpisode = -1;
    public int choiceIndex = -1;
    public int gradeEpisode = -1;
    public int gradeState; // 0:any, 1:A/B, 2:F
}

[System.Serializable]
public class StoryBackground
{
    public string id;
    public Texture2D texture;
    public bool asDialogueBackground;
}

[System.Serializable]
public class ChoiceOption
{
    public string text;                 // 버튼에 표시될 글자
    public DialogueLine[] lines;        // 이 선택지를 골랐을 때 나오는 대사
}

// 에피소드 진행 순서:
// 시작 대사 → (선택지 → 선택 결과) → 미니게임 전 대사 → 미니게임
// → 결과 화면 대사 → 등급별 대사(A/B/F) → (F면 중도 엔딩) → 마무리 대사
[System.Serializable]
public class Episode
{
    public string episodeName;

    public DialogueLine[] introLines;       // 시작 대사
    public ChoiceOption[] choices;          // 선택지 (비워두면 선택지 없음, 최대 버튼 개수만큼)
    public DialogueLine[] afterChoiceLines; // 선택 후 ~ 미니게임 전 대사

    public bool hasMinigame;
    public string gradeName;                // 성적표에 나올 이름 (출석, 조별과제 …)
    public DialogueLine[] resultIntroLines; // "결과 화면 – 등급 공개" 같은 대사
    public DialogueLine[] resultA;
    public DialogueLine[] resultB;
    public DialogueLine[] resultF;

    public bool failEndsGame;               // 체크하면 F일 때 중도 엔딩으로 끝남
    public DialogueLine[] failEndingLines;  // 중도 엔딩 대사

    public DialogueLine[] outroLines;       // 마무리 대사 (EP 클리어!)
}

[System.Serializable]
public class StoryData
{
    public Episode[] episodes;

    // 최종 엔딩 (모든 에피소드가 끝난 뒤)
    public DialogueLine[] finalIntroLines;  // 성적표 공개
    public DialogueLine[] endingGraduate;   // ENDING 01 무사히 졸업
    public DialogueLine[] endingRepeat;     // ENDING 02 한 학기만 더...
    public DialogueLine[] endingExcellent;  // ENDING 03 끝나지 않은 대학 생활
}

public class DialogueManager : MonoBehaviour
{
    [Header("UI 연결")]
    public GameObject dialoguePanel;
    public GameObject namePanel;            // 이름칸 배경 (선택 사항, 지문일 때 숨김)
    public TMP_Text nameText;
    public TMP_Text dialogueText;

    public GameObject choicePanel;
    public GameObject[] choiceButtons;      // 선택지 버튼 (EP.1이 3개라서 3개 필요)
    public TMP_Text[] choiceLabels;         // 각 버튼 안의 텍스트

    [Header("스토리")]
    public TextAsset storyJson;             // story.json
    public StoryData story;

    [Header("대화 배경")]
    public Image backgroundImage;
    [Range(0f, 1f)] public float backgroundDim = 0.25f;
    public StoryBackground[] backgrounds;

    [Header("스토리 인물 및 소품")]
    public StoryBackground[] foregroundImages;

    private string storySaveId;
    private int retriesUsed;
    private StoryData legacyStory;
    private readonly HashSet<string> legacySaveIds = new HashSet<string>();
    private string currentBackground;

    private DialogueMotion dialogueMotion;
    private Coroutine foregroundSequence;
    private string pendingPortrait;
    private string lastIntroducedItem;
    private bool waitingForPortrait;
    private Image portraitImage;
    private Image illustrationImage;

    private Dictionary<string, StoryBackground> backgroundLookup;
    private Dictionary<string, StoryBackground> foregroundLookup;
    private Image backgroundFadeImage;
    private Image backgroundDimmer;
    private Image dialogueBackdrop;
    private GameObject choiceEffectNotice;
    private Coroutine choiceEffectRoutine;
    private bool endingVideoPlaying;
    private PhoneStoryView phoneView;
    private LaptopStoryView laptopView;
    private readonly List<PhoneStoryView.Message> phoneMessages = new List<PhoneStoryView.Message>(8);
    private GameUISkin uiSkin;
    private GameUISkin UISkin => uiSkin != null ? uiSkin : (uiSkin = Resources.Load<GameUISkin>("GameUISkin"));
    private Coroutine backgroundFade;
    private float dialogueFontSize;
    private AspectRatioFitter backgroundFitter;
    private readonly Dictionary<Texture2D, Sprite> backgroundSprites = new Dictionary<Texture2D, Sprite>();

    [Header("미니게임 선택지 보정")]
    [Min(1f)] public float hardMashDecayMultiplier = 1.15f;
    [Min(1f)] public float hardTypingSpeedMultiplier = 1.25f;

    [Header("설정")]
    [Tooltip("대사 속 'OO'을 이 이름으로 바꿔줌")]
    public string playerName = "OO";
    public bool italicNarration = true;
    [Min(0)] public int startEpisodeIndex = 0;  // 테스트용 (0 = EP.1)

    [Header("게임이 완전히 끝났을 때 (타이틀로 가기 등)")]
    public UnityEvent onGameEnd;

    private enum Phase
    {
        Intro, Branch, AfterChoice, ResultIntro, Result, Outro,
        MidEnding, FinalIntro, FinalEnding
    }

    private Phase phase;
    private int episodeIndex;
    private DialogueLine[] currentLines;
    private int currentIndex;

    private bool isChoosing;
    private bool isWaitingMinigame;
    private bool isFinished;
    private bool isTyping;
    private Coroutine typingCoroutine;
    private bool showingClear;
    private GameObject finalReportPanel;

    private Grade[] grades;
    private bool[] hasGrade;
    private int[] points;
    private int professorAffinity;
    private int[] choicesMade;
    private Scene minigameScene;
    private bool minigameConfigured;
    private readonly List<GameObject> pausedStoryRoots = new List<GameObject>();

    // ───────── 시작 ─────────

    private void Start()
    {
        Button dialogueButton = dialoguePanel != null ? dialoguePanel.GetComponent<Button>() : null;
        if (dialogueButton != null)
        {
            dialogueButton.transition = Selectable.Transition.None;
            dialogueButton.interactable = false;
            dialogueButton.enabled = false;
        }

        GameUISkin skin = UISkin;
        if (skin != null)
            skin.ApplyDialogue(this);

        Image dialogueImage = dialoguePanel != null ? dialoguePanel.GetComponent<Image>() : null;
        if (dialogueImage != null)
        {
            dialogueImage.overrideSprite = null;
            dialogueImage.raycastTarget = false;
        }

        dialogueFontSize = dialogueText.fontSize;
        if (choicePanel != null) choicePanel.SetActive(false);

        // Inspector가 비어 있으면 JSON에서 바로 읽기
        if ((story == null || story.episodes == null || story.episodes.Length == 0) && storyJson != null)
            story = JsonUtility.FromJson<StoryData>(storyJson.text);

        if (story == null || story.episodes == null || story.episodes.Length == 0)
        {
            Debug.LogWarning("스토리가 비어 있어요. Story Json을 넣어주세요.");
            EndGame("스토리 없음");
            return;
        }

        CreateBackgroundDimmer();
        backgroundLookup = BuildImageLookup(backgrounds);
        foregroundLookup = BuildImageLookup(foregroundImages);
        int count = story.episodes.Length;
        grades = new Grade[count];
        hasGrade = new bool[count];
        points = new int[count];
        choicesMade = new int[count];
        for (int i = 0; i < count; i++) choicesMade[i] = -1;

        storySaveId = Hash128.Compute(JsonUtility.ToJson(story)).ToString();
        InitializeSaveMigration();
        if (GameSaveStore.ConsumeContinue(out GameSaveData saved) && RestoreProgress(saved))
            return;
        string enteredName = GameSaveStore.ConsumeNewPlayerName();
        if (!string.IsNullOrWhiteSpace(enteredName)) playerName = enteredName;
        StartEpisode(startEpisodeIndex);
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        bool space = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
        bool click = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        Vector2 position = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        bool space = Input.GetKeyDown(KeyCode.Space);
        bool click = Input.GetMouseButtonDown(0);
        Vector2 position = Input.mousePosition;
#endif
        if (SettingsMenu.BlocksGameplay || isFinished || isChoosing || isWaitingMinigame || showingClear) return;
        if (space || (click && !ClickedControl(position))) NextDialogue();
    }

    private readonly List<RaycastResult> dialogueClickHits = new List<RaycastResult>();
    private PointerEventData dialoguePointer;
    private EventSystem dialogueEventSystem;

    private bool ClickedControl(Vector2 position)
    {
        EventSystem system = EventSystem.current;
        if (system == null) return false;
        if (dialoguePointer == null || dialogueEventSystem != system)
        {
            dialogueEventSystem = system;
            dialoguePointer = new PointerEventData(system);
        }
        dialoguePointer.Reset();
        dialoguePointer.position = position;
        dialogueClickHits.Clear();
        system.RaycastAll(dialoguePointer, dialogueClickHits);
        foreach (RaycastResult hit in dialogueClickHits)
        {
            Selectable control = hit.gameObject.GetComponentInParent<Selectable>();
            if (control != null && control.isActiveAndEnabled) return true;
        }
        return false;
    }

    // ───────── 흐름 제어 ─────────

    private Episode CurrentEpisode =>
        episodeIndex < story.episodes.Length ? story.episodes[episodeIndex] : null;

    private void StartEpisode(int index)
    {
        if (index >= story.episodes.Length)
        {
            StartFinal();
            return;
        }

        episodeIndex = index;
        GameAudio.Cue("chapter_start",0.45f);
        Debug.Log($"에피소드 시작: {CurrentEpisode.episodeName}");

        phase = Phase.Intro;
        PlayLines(CurrentEpisode.introLines);
    }

    private void StartFinal()
    {
        episodeIndex = story.episodes.Length;
        phase = Phase.FinalIntro;
        PlayLines(story.finalIntroLines);
    }

    private void PlayLines(DialogueLine[] lines)
    {
        if (phase == Phase.MidEnding || phase == Phase.FinalEnding)
        {
            PlayEndingVideo();
            return;
        }
        currentLines = lines;
        currentIndex = 0;

        if (currentLines == null || currentLines.Length == 0)
        {
            OnLinesFinished();
            return;
        }

        dialoguePanel.SetActive(true);
        ShowLine();
    }

    // 대사 묶음 하나가 끝나면 다음 단계로
    private void OnLinesFinished()
    {
        if (phoneView != null) phoneView.Hide();
        if (laptopView != null) laptopView.Hide();
        HideVisual(dialogueBackdrop);
        Episode ep = CurrentEpisode;

        switch (phase)
        {
            case Phase.Intro:
                if (ep.choices != null && ep.choices.Length > 0)
                    ShowChoices(ep);
                else
                    PlayAfterChoice();
                break;

            case Phase.Branch:
                PlayAfterChoice();
                break;

            case Phase.AfterChoice:
                StartMinigame();
                break;

            case Phase.ResultIntro:
                phase = Phase.Result;
                PlayLines(GetResultLines(ep, grades[episodeIndex]));
                break;

            case Phase.Result:
                if (grades[episodeIndex] == Grade.F && ep.failEndsGame)
                {
                    phase = Phase.MidEnding;
                    PlayLines(ep.failEndingLines);
                }
                else if (grades[episodeIndex] == Grade.F && episodeIndex == 3)
                {
                    StartFinal();
                }
                else
                {
                    phase = Phase.Outro;
                    PlayLines(ep.outroLines);
                }
                break;

            case Phase.Outro:
                if (episodeIndex == 3)
                    StartCoroutine(ShowEpisodeClear("EP.4 클리어!", true));
                else
                    StartEpisode(episodeIndex + 1);
                break;

            case Phase.MidEnding:
                EndGame("중도 엔딩");
                break;

            case Phase.FinalIntro:
                phase = Phase.FinalEnding;
                PlayLines(ChooseEnding());
                break;

            case Phase.FinalEnding:
                EndGame("최종 엔딩");
                break;
        }
    }

    private void PlayAfterChoice()
    {
        phase = Phase.AfterChoice;
        PlayLines(CurrentEpisode.afterChoiceLines);
    }

    // ───────── 대사 출력 ─────────

    private void ShowLine()
    {
        HideVisual(dialogueBackdrop);
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
            typingCoroutine = null;
        }

        if (dialogueMotion != null) dialogueMotion.Stop();
        while (currentIndex < currentLines.Length && !StoryRules.ShouldShowLine(currentLines[currentIndex], choicesMade, grades, hasGrade))
            currentIndex++;
        if (currentIndex >= currentLines.Length)
        {
            OnLinesFinished();
            return;
        }
        DialogueLine line = currentLines[currentIndex];
        bool audioEnding = phase == Phase.MidEnding || phase == Phase.FinalEnding;
        int audioEndingNumber = phase == Phase.MidEnding ? 4 : hasGrade.Length > 3 && hasGrade[3] && grades[3] == Grade.F ? 2 : StoryRules.FinalEnding(TotalScore(), professorAffinity);
        GameAudio.StoryLine(line, episodeIndex, audioEnding, phase == Phase.FinalIntro, audioEndingNumber);
        // Keep story/save indices stable while replacing presentation-only narration.
        if (!string.IsNullOrEmpty(line.dialogue) && line.dialogue.Contains("결과 화면") && line.dialogue.Contains("{grade}"))
        {
            currentIndex++;
            ShowLine();
            return;
        }
        if (!string.IsNullOrEmpty(line.dialogue) && line.dialogue.Contains("클리어!") && string.IsNullOrEmpty(line.speaker))
        {
            StartCoroutine(ShowEpisodeClear(line.dialogue));
            return;
        }
        if (!string.IsNullOrEmpty(line.dialogue) && line.dialogue.Contains("{report}"))
        {
            ShowFinalReport();
            return;
        }
        if (TryShowLaptopLine(line))
        {
            SaveProgress();
            return;
        }
        if (laptopView != null) laptopView.Hide();
        if (TryShowPhoneLine(line))
        {
            SaveProgress();
            return;
        }
        if (phoneView != null) phoneView.Hide();
        dialoguePanel.SetActive(true);
        ShowBackground(line.background);
        PresentForeground(line);
        string speaker = ApplyTokens(line.speaker);
        if (speaker == "주인공" && !string.IsNullOrWhiteSpace(playerName) && playerName != "OO")
            speaker = playerName;
        bool report = !string.IsNullOrEmpty(line.dialogue) && line.dialogue.Contains("{report}");
        string text = ApplyTokens(line.dialogue);
        dialogueText.fontSize = report ? Mathf.Min(dialogueFontSize, 26f) : dialogueFontSize;

        bool isNarration = string.IsNullOrEmpty(speaker);
        nameText.text = speaker;
        if (namePanel != null)
        {
            namePanel.SetActive(!isNarration);
            if (!isNarration)
            {
                float textWidth = nameText.GetPreferredValues(speaker, Mathf.Infinity, Mathf.Infinity).x;
                RectTransform nameRect = (RectTransform)namePanel.transform;
                nameRect.sizeDelta = new Vector2(Mathf.Clamp(textWidth + 76f, 180f, 620f), 82f);
            }
        }
        if (isNarration && italicNarration) text = "<i>" + text + "</i>";

        dialogueText.maxVisibleCharacters = 0;
        dialogueText.text = text;
        dialogueText.ForceMeshUpdate();

        int totalCharacters = dialogueText.textInfo.characterCount;
        isTyping = totalCharacters > 1 && (report || GamePreferences.DialogueDelay > 0f);
        if (isTyping)
            typingCoroutine = StartCoroutine(report ? RevealReport(totalCharacters) : TypeDialogue(totalCharacters));
        else
            dialogueText.maxVisibleCharacters = int.MaxValue;
        SaveProgress();
        if (dialogueMotion == null) dialogueMotion = dialoguePanel.GetComponent<DialogueMotion>();
        if (dialogueMotion == null) dialogueMotion = dialoguePanel.AddComponent<DialogueMotion>();
        dialogueMotion.Play(StoryPresentation.MotionFor(line));
    }

    private bool TryShowLaptopLine(DialogueLine line)
    {
        if (!LaptopStoryView.Matches(line)) return false;
        GameUISkin skin = UISkin;
        if (skin == null || skin.laptopPanel == null || skin.laptopNotification == null) return false;
        if (laptopView == null) laptopView = LaptopStoryView.Create(dialoguePanel.transform.parent, skin, dialogueText.font);
        if (phoneView != null) phoneView.Hide();
        CancelForegroundSequence();
        HideVisual(portraitImage); HideVisual(illustrationImage); HideVisual(dialogueBackdrop);
        dialoguePanel.SetActive(false); isTyping = false; lastIntroducedItem = null;
        ShowBackground("ep2/s09 자취방");
        bool late = (line.dialogue ?? "").Contains("기한이 지났");
        laptopView.Show(late);
        GameAudio.Cue(late ? "system_alarm" : "phone_notify", 0.45f);
        return true;
    }

    private bool TryShowPhoneLine(DialogueLine line)
    {
        string conversation = PhoneStoryView.ConversationFor(line);
        if (conversation == null) return false;
        GameUISkin skin = UISkin;
        if (skin == null || skin.phonePanel == null) return false;
        if (phoneView == null) phoneView = PhoneStoryView.Create(dialoguePanel.transform.parent, skin.phonePanel, dialogueText.font);
        CancelForegroundSequence();
        HideVisual(portraitImage);
        HideVisual(illustrationImage);
        HideVisual(dialogueBackdrop);
        dialoguePanel.SetActive(false);
        isTyping = false;
        lastIntroducedItem = null;
        // The normal room/corridor stays behind the phone; don't show the old baked phone background.
        string room = conversation.StartsWith("chat") || conversation == "file09" ? "ep2/s09 자취방" : "ep3/s20 학교 복도 해질녘";
        ShowBackground(room);
        int first = currentIndex;
        while (first > 0 && PhoneStoryView.ConversationFor(currentLines[first - 1]) == conversation) first--;
        phoneMessages.Clear();
        for (int i = first; i <= currentIndex; i++)
        {
            DialogueLine message = currentLines[i];
            if (!StoryRules.ShouldShowLine(message, choicesMade, grades, hasGrade)) continue;
            string text = ApplyTokens(message.dialogue ?? "").Replace("(단톡방)", "").Trim();
            string sender = message.speaker == "주인공" ? playerName : ApplyTokens(message.speaker);
            bool outgoing = message.speaker == "주인공";
            bool system = string.IsNullOrWhiteSpace(sender);
            if (conversation == "file09")
            {
                sender = "지훈";
                int begin = text.IndexOf('‘'), end = text.LastIndexOf('’');
                text = "첨부파일\n" + (begin >= 0 && end > begin ? text.Substring(begin + 1, end - begin - 1) : text);
                outgoing = system = false;
            }
            else if (conversation == "mail20")
            {
                sender = "교수님";
                text = "[졸업논문]\n최종 상담 일정 안내\n\n금요일 오후 2시\n교수 연구실";
                outgoing = system = false;
            }
            phoneMessages.Add(new PhoneStoryView.Message(sender, text, outgoing, system));
        }
        phoneView.Show(conversation, phoneMessages);
        if (!string.IsNullOrWhiteSpace(line.speaker) || conversation == "file09" || conversation == "mail20")
            GameAudio.Cue(line.speaker == "주인공" ? "key_enter" : "phone_notify",0.3f);
        return true;
    }

    private static Dictionary<string, StoryBackground> BuildImageLookup(StoryBackground[] images)
    {
        var lookup = new Dictionary<string, StoryBackground>();
        if (images == null) return lookup;
        foreach (StoryBackground image in images)
            if (image != null && !string.IsNullOrEmpty(image.id) && !lookup.ContainsKey(image.id))
                lookup.Add(image.id, image);
        return lookup;
    }

    private void CreateBackgroundDimmer()
    {
        if (backgroundImage == null || backgroundDimmer != null) return;
        RectTransform rect = new GameObject("Story Background Dimmer", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
        rect.SetParent(backgroundImage.transform.parent, false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.SetSiblingIndex(backgroundImage.transform.GetSiblingIndex() + 1);
        backgroundDimmer = rect.GetComponent<Image>();
        backgroundDimmer.color = new Color(0f, 0f, 0f, backgroundDim);
        backgroundDimmer.raycastTarget = false;
    }

    private void ShowBackground(string id)
    {
        if (backgroundImage == null || backgrounds == null || string.IsNullOrEmpty(id))
            return;

        if (backgroundLookup == null) backgroundLookup = BuildImageLookup(backgrounds);
        backgroundLookup.TryGetValue(id, out StoryBackground entry);
        if (entry == null || entry.texture == null)
        {
            Debug.LogWarning($"대화 배경을 찾을 수 없습니다: {id}", this);
            return;
        }

        currentBackground = id;
        Texture2D texture = entry.texture;
        Sprite nextSprite = GetStorySprite(texture);
        if (backgroundImage.sprite == nextSprite) return;
        if (backgroundImage.sprite != null) GameAudio.Cue("scene_whoosh",0.22f);
        if (backgroundImage.sprite != null && backgroundImage.sprite != nextSprite)
            BeginBackgroundFade();
        backgroundImage.sprite = nextSprite;
        backgroundImage.color = Color.white;
        backgroundImage.raycastTarget = false;
        backgroundImage.preserveAspect = false;
        if (backgroundFitter == null)
        {
            backgroundFitter = backgroundImage.GetComponent<AspectRatioFitter>();
            if (backgroundFitter == null)
                backgroundFitter = backgroundImage.gameObject.AddComponent<AspectRatioFitter>();
            backgroundFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }

        backgroundFitter.aspectRatio = (float)texture.width / texture.height;
    }

    private void BeginBackgroundFade()
    {
        if (backgroundFade != null) StopCoroutine(backgroundFade);
        if (backgroundFadeImage == null)
        {
            backgroundFadeImage = Instantiate(backgroundImage, backgroundImage.transform.parent);
            backgroundFadeImage.name = "Background Crossfade";
            backgroundFadeImage.raycastTarget = false;
        }
        backgroundFadeImage.transform.SetSiblingIndex(backgroundImage.transform.GetSiblingIndex() + 1);
        backgroundFadeImage.sprite = backgroundImage.sprite;
        backgroundFadeImage.color = Color.white;
        AspectRatioFitter fitter = backgroundFadeImage.GetComponent<AspectRatioFitter>();
        if (fitter != null && backgroundFitter != null) fitter.aspectRatio = backgroundFitter.aspectRatio;
        backgroundFadeImage.gameObject.SetActive(true);
        backgroundFade = StartCoroutine(FadeBackground());
    }

    private IEnumerator FadeBackground()
    {
        float elapsed = 0f;
        while (elapsed < 0.28f)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.deltaTime;
                backgroundFadeImage.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(elapsed / 0.28f));
            }
            yield return null;
        }
        backgroundFadeImage.gameObject.SetActive(false);
        backgroundFade = null;
    }

    private Sprite GetStorySprite(Texture2D texture)
    {
        if (!backgroundSprites.TryGetValue(texture, out Sprite sprite))
        {
            sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            backgroundSprites.Add(texture, sprite);
        }

        return sprite;
    }

    private static void HideVisual(Image image)
    {
        if (image == null) return;
        StoryVisualMotion motion = image.GetComponent<StoryVisualMotion>();
        if (motion != null) motion.Stop();
        image.gameObject.SetActive(false);
    }

    private void CancelForegroundSequence()
    {
        if (foregroundSequence != null) StopCoroutine(foregroundSequence);
        foregroundSequence = null;
        waitingForPortrait = false;
        pendingPortrait = null;
    }

    private void PresentForeground(DialogueLine line)
    {
        CancelForegroundSequence();
        HideVisual(portraitImage);
        HideVisual(illustrationImage);
        StoryPresentation.ResolveFinalArtwork(line, out string actor, out string item);
        if (ShowDialogueBackdrop(actor) || ShowDialogueBackdrop(item))
        {
            lastIntroducedItem = null;
            return;
        }
        if (StoryPresentation.IsFullBody(item))
        {
            if (string.IsNullOrEmpty(actor)) actor = item;
            item = null;
        }
        bool hasActor = !string.IsNullOrEmpty(actor);
        bool hasItem = !string.IsNullOrEmpty(item);
        bool introduceItem = hasItem && (!hasActor || item != lastIntroducedItem);
        lastIntroducedItem = hasItem ? item : null;
        if (introduceItem)
        {
            ShowForeground(ref illustrationImage, item, "Story Illustration", new Vector2(630f, 450f));
            AnimateVisual(illustrationImage, item, true);
            if (hasActor)
            {
                pendingPortrait = actor;
                waitingForPortrait = true;
                foregroundSequence = StartCoroutine(ItemThenPortrait());
            }
        }
        else if (hasActor) ShowCenteredPortrait(actor);
    }

    private void ShowCenteredPortrait(string id)
    {
        ShowForeground(ref portraitImage, id, "Speaker Portrait", new Vector2(765f, 675f));
        AnimateVisual(portraitImage, id, false);
    }

    private bool ShowDialogueBackdrop(string id)
    {
        if (string.IsNullOrEmpty(id) || backgroundImage == null) return false;
        if (foregroundLookup == null) foregroundLookup = BuildImageLookup(foregroundImages);
        if (!foregroundLookup.TryGetValue(id, out StoryBackground entry) || !entry.asDialogueBackground || entry.texture == null) return false;
        if (dialogueBackdrop == null)
        {
            var rect = new GameObject("Dialogue Scene Background", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter)).GetComponent<RectTransform>();
            rect.SetParent(backgroundImage.transform.parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            dialogueBackdrop = rect.GetComponent<Image>();
            dialogueBackdrop.raycastTarget = false;
            rect.GetComponent<AspectRatioFitter>().aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
        }
        dialogueBackdrop.sprite = GetStorySprite(entry.texture);
        dialogueBackdrop.color = Color.white;
        dialogueBackdrop.GetComponent<AspectRatioFitter>().aspectRatio = (float)entry.texture.width / entry.texture.height;
        int backdropIndex = backgroundImage.transform.GetSiblingIndex() + 1;
        if (backgroundDimmer != null)
        {
            backdropIndex = backgroundDimmer.transform.GetSiblingIndex();
            if (dialogueBackdrop.transform.GetSiblingIndex() < backdropIndex) backdropIndex--;
        }
        dialogueBackdrop.transform.SetSiblingIndex(backdropIndex);
        dialogueBackdrop.gameObject.SetActive(true);
        return true;
    }

    private static void AnimateVisual(Image image, string id, bool item)
    {
        if (image == null || !image.gameObject.activeInHierarchy) return;
        var motion = image.GetComponent<StoryVisualMotion>();
        if (motion == null) motion = image.gameObject.AddComponent<StoryVisualMotion>();
        motion.Play(id, item);
    }

    private IEnumerator ItemThenPortrait()
    {
        float elapsed = 0f;
        while (elapsed < 1.1f)
        {
            if (!SettingsMenu.BlocksGameplay) elapsed += Time.deltaTime;
            yield return null;
        }
        foregroundSequence = null;
        RevealPendingPortrait();
    }

    private void RevealPendingPortrait()
    {
        if (!waitingForPortrait) return;
        string id = pendingPortrait;
        CancelForegroundSequence();
        HideVisual(illustrationImage);
        ShowCenteredPortrait(id);
    }

    private void ShowForeground(ref Image image, string id, string objectName, Vector2 size)
    {
        if (string.IsNullOrEmpty(id))
        {
            if (image != null) image.gameObject.SetActive(false);
            return;
        }

        if (foregroundLookup == null) foregroundLookup = BuildImageLookup(foregroundImages);
        foregroundLookup.TryGetValue(id, out StoryBackground entry);
        if (entry == null || entry.texture == null)
        {
            if (image != null) image.gameObject.SetActive(false);
            Debug.LogWarning($"스토리 이미지를 찾을 수 없습니다: {id}", this);
            return;
        }

        RectTransform panel = (RectTransform)dialoguePanel.transform;
        if (image == null)
        {
            RectTransform created = new GameObject(objectName, typeof(RectTransform), typeof(Image))
                .GetComponent<RectTransform>();
            created.SetParent(panel.parent, false);
            created.SetSiblingIndex(panel.GetSiblingIndex());
            image = created.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        RectTransform rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        RectTransform parent = (RectTransform)panel.parent;
        Vector3 panelTop = parent.InverseTransformPoint(panel.TransformPoint(
            new Vector3(panel.rect.center.x, panel.rect.yMax, 0f)));
        if (StoryPresentation.IsFullBody(id))
        {
            float previousHeight = Mathf.Min(600f, Mathf.Max(1f, parent.rect.yMax - panelTop.y - 44f));
            size = new Vector2(690f, previousHeight * 1.5f);
        }
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
        rect.localRotation = Quaternion.identity;
        float centerY = (panelTop.y + parent.rect.yMax) * 0.5f;
        centerY = Mathf.Min(centerY, parent.rect.yMax - size.y * 0.5f - 24f);
        rect.position = parent.TransformPoint(new Vector3(parent.rect.center.x, centerY, 0f));

        image.sprite = GetStorySprite(entry.texture);
        image.gameObject.SetActive(true);
    }

    private IEnumerator RevealReport(int totalCharacters)
    {
        // Reveal each subject first, and the total/affinity row last. Space still reveals all.
        List<int> rowEnds = new List<int>();
        for (int i = 0; i < totalCharacters; i++)
            if (dialogueText.textInfo.characterInfo[i].character == '\n') rowEnds.Add(i + 1);
        rowEnds.Add(totalCharacters);
        foreach (int end in rowEnds)
        {
            float elapsed = 0f;
            while (elapsed < 0.4f)
            {
                if (!SettingsMenu.BlocksGameplay) elapsed += Time.deltaTime;
                yield return null;
            }
            dialogueText.maxVisibleCharacters = end;
        }
        dialogueText.maxVisibleCharacters = int.MaxValue;
        isTyping = false;
        typingCoroutine = null;
    }

    private IEnumerator TypeDialogue(int totalCharacters)
    {
        int visible = 1;
        float elapsed = 0f;
        dialogueText.maxVisibleCharacters = visible;

        while (visible < totalCharacters)
        {
            yield return null;
            if (SettingsMenu.BlocksGameplay)
                continue;

            float delay = GamePreferences.DialogueDelay;
            if (delay <= 0f)
                break;

            elapsed += Time.deltaTime;
            while (elapsed >= delay && visible < totalCharacters)
            {
                elapsed -= delay;
                visible++;
            }

            if (dialogueText.maxVisibleCharacters != visible)
            {
                dialogueText.maxVisibleCharacters = visible;
                if (!string.IsNullOrEmpty(nameText.text))
                    GameAudio.Cue("text_blip_" + (((nameText.text.GetHashCode() & int.MaxValue) % 3) + 1),0.12f);
            }
        }

        dialogueText.maxVisibleCharacters = int.MaxValue;
        isTyping = false;
        typingCoroutine = null;
    }

    public void NextDialogue()
    {
        if (SettingsMenu.BlocksGameplay || isFinished || isChoosing || isWaitingMinigame || showingClear || currentLines == null)
            return;

        if (finalReportPanel != null)
        {
            Destroy(finalReportPanel);
            finalReportPanel = null;
        }

        if (waitingForPortrait)
        {
            RevealPendingPortrait();
            return;
        }

        if (isTyping)
        {
            if (typingCoroutine != null)
            {
                StopCoroutine(typingCoroutine);
                typingCoroutine = null;
            }
            dialogueText.maxVisibleCharacters = int.MaxValue;
            isTyping = false;
            return;
        }

        GameAudio.Cue("text_next",0.25f);
        currentIndex++;

        if (currentIndex >= currentLines.Length)
        {
            OnLinesFinished();
            return;
        }

        ShowLine();
    }

    private IEnumerator ShowEpisodeClear(string caption, bool advanceEpisode = false)
    {
        showingClear = true;
        GameAudio.Cue("bonus_pickup",0.4f);
        SaveProgress();
        CancelForegroundSequence();
        HideVisual(portraitImage);
        HideVisual(illustrationImage);
        dialoguePanel.SetActive(false);
        TMP_Text label = UIPresentation.CreateEpisodeBanner(dialoguePanel.transform.parent, caption, dialogueText.font);
        GameObject banner = label.gameObject;
        RectTransform rect = label.rectTransform;
        CanvasGroup group = banner.GetComponent<CanvasGroup>();
        float elapsed = 0f;
        while (elapsed < 1.65f)
        {
            if (!SettingsMenu.BlocksGameplay) elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / 0.38f);
            float overshoot = 1f + 2.70158f * Mathf.Pow(t - 1f, 3f) + 1.70158f * Mathf.Pow(t - 1f, 2f);
            rect.localScale = Vector3.one * Mathf.LerpUnclamped(0.15f, 1f, overshoot);
            group.alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.08f), Mathf.Clamp01((1.65f - elapsed) / 0.3f));
            yield return null;
        }
        Destroy(banner);
        showingClear = false;
        if (advanceEpisode)
        {
            StartEpisode(episodeIndex + 1);
            yield break;
        }
        currentIndex++;
        ShowLine();
    }

    private void ShowFinalReport()
    {
        CancelForegroundSequence();
        HideVisual(portraitImage);
        HideVisual(illustrationImage);
        dialoguePanel.SetActive(false);
        finalReportPanel = new GameObject("Final Report", typeof(RectTransform), typeof(Image));
        finalReportPanel.transform.SetParent(dialoguePanel.transform.parent, false);
        GameUISkin skin = UISkin;
        FinalResultsView.Show(finalReportPanel, dialogueText, Grade.A, 0, null, 3, skin, points, grades, professorAffinity);
        dialogueText.gameObject.SetActive(true);
        SaveProgress();
    }

    // Display text uses the chosen player name; raw speaker IDs remain unchanged.
    private string ApplyTokens(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";

        if (s.Contains("{grade}"))
        {
            string g = (episodeIndex < hasGrade.Length && hasGrade[episodeIndex])
                ? $"{grades[episodeIndex]} ({points[episodeIndex]}점)" : "-";
            s = s.Replace("{grade}", g);
        }

        if (s.Contains("{report}"))
            s = s.Replace("{report}", BuildReport());

        if (!string.IsNullOrWhiteSpace(playerName) && playerName != "OO")
            s = System.Text.RegularExpressions.Regex.Replace(s, "OO|주인공", _ => playerName);

        return s;
    }

    private string BuildReport()
    {
        List<string> parts = new List<string>();
        for (int i = 0; i < story.episodes.Length; i++)
        {
            if (story.episodes[i].hasMinigame && hasGrade[i])
                parts.Add($"{story.episodes[i].gradeName} {grades[i]} ({points[i]}점)");
        }
        return string.Join("\n", parts) + $"\n총점 {TotalScore()} / 400 · 교수님 호감도 {professorAffinity} / 2";
    }

    // ───────── 선택지 ─────────

    private void ShowChoices(Episode ep)
    {
        GameAudio.Cue("choice_appear",0.45f);
        if (dialogueMotion != null) dialogueMotion.Stop();
        isChoosing = true;
        int count = ep.choices.Length;

        if (choiceButtons == null || count > choiceButtons.Length)
            Debug.LogWarning($"{ep.episodeName}: 선택지가 {count}개인데 버튼이 부족해요.");

        int buttonCount = choiceButtons != null ? choiceButtons.Length : 0;
        for (int i = 0; i < buttonCount; i++)
        {
            bool use = i < count;
            if (choiceButtons[i] != null)
            {
                choiceButtons[i].SetActive(use);
            }

            if (use && choiceLabels != null && i < choiceLabels.Length && choiceLabels[i] != null)
                choiceLabels[i].text = ApplyTokens(ep.choices[i].text);
        }

        if (choicePanel != null) choicePanel.SetActive(true);
        // Child activeSelf is insufficient while its parent panel is still hidden.
        for (int i = 0; i < Mathf.Min(count, buttonCount); i++)
            if (choiceButtons[i] != null) UIPresentation.Enter(choiceButtons[i]);
        SaveProgress();
    }

    // 버튼 OnClick에 연결: A 버튼 → 0, B 버튼 → 1, C 버튼 → 2
    public void SelectChoice(int choiceIndex)
    {
        if (SettingsMenu.BlocksGameplay || !isChoosing) return;

        Episode ep = CurrentEpisode;
        if (choiceIndex < 0 || choiceIndex >= ep.choices.Length) return;

        if (choicePanel != null) choicePanel.SetActive(false);
        isChoosing = false;
        choicesMade[episodeIndex] = choiceIndex;

        if ((episodeIndex == 0 && choiceIndex == 2) || (episodeIndex == 3 && choiceIndex == 1))
            professorAffinity = Mathf.Min(2, professorAffinity + 1);

        phase = Phase.Branch;
        PlayLines(ep.choices[choiceIndex].lines);
        ShowChoiceEffect(choiceIndex);
    }

    private void ShowChoiceEffect(int choice)
    {
        ClearChoiceEffect();
        string effect = null;
        if (episodeIndex == 1)
            effect = choice == 0 ? "조별과제 · 게이지 감소 속도 +" + Mathf.RoundToInt((hardMashDecayMultiplier - 1f) * 100f) + "%" : "조별과제 · 기본 난이도 적용";
        else if (episodeIndex == 3)
            effect = choice == 0 ? "타자게임 · 단어 낙하 속도 +" + Mathf.RoundToInt((hardTypingSpeedMultiplier - 1f) * 100f) + "%" : "타자게임 · 기본 낙하 속도 적용";
        if (effect == null) return;
        bool debuff = choice == 0 &&
            ((episodeIndex == 1 && hardMashDecayMultiplier > 1f) ||
             (episodeIndex == 3 && hardTypingSpeedMultiplier > 1f));
        GameAudio.Cue(debuff ? "grade_bad" : "ui_confirm", debuff ? 0.5f : 0.3f);

        choiceEffectNotice = new GameObject("Choice Effect Notice", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
        RectTransform rect = (RectTransform)choiceEffectNotice.transform;
        bool besidePhone = phoneView != null && phoneView.gameObject.activeInHierarchy;
        rect.SetParent(besidePhone ? dialoguePanel.transform.parent : dialoguePanel.transform, false);
        rect.anchorMin = rect.anchorMax = new Vector2(1f, besidePhone ? 0.5f : 1f);
        rect.pivot = new Vector2(1f, besidePhone ? 0.5f : 0f);
        rect.anchoredPosition = besidePhone ? new Vector2(-65f, 0f) : new Vector2(-35f, 20f);
        rect.sizeDelta = besidePhone ? new Vector2(600f, 130f) : new Vector2(740f, 110f);
        Image image = choiceEffectNotice.GetComponent<Image>();
        GameUISkin skin = UISkin;
        image.sprite = skin != null ? skin.choiceButton : null;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1.3f;
        image.color = skin != null ? Color.white : new Color32(20, 32, 57, 245);
        image.raycastTarget = false;
        CanvasGroup group = choiceEffectNotice.GetComponent<CanvasGroup>();
        group.interactable = group.blocksRaycasts = false;
        var label = new GameObject("Effect Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform textRect = (RectTransform)label.transform;
        textRect.SetParent(rect, false);
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(42f, 12f);
        textRect.offsetMax = new Vector2(-42f, -12f);
        TMP_Text text = label.GetComponent<TMP_Text>();
        text.font = dialogueText.font;
        text.text = "<size=21><color=#81E5F0>선택 효과 적용</color></size>\n" + effect;
        text.fontSize = 28f;
        text.enableAutoSizing = true;
        text.fontSizeMin = 23f;
        text.fontSizeMax = 28f;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        choiceEffectRoutine = StartCoroutine(AnimateChoiceEffect(rect, group));
    }

    private IEnumerator AnimateChoiceEffect(RectTransform rect, CanvasGroup group)
    {
        float elapsed = 0f;
        Vector2 position = rect.anchoredPosition;
        while (elapsed < 4.35f)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.unscaledDeltaTime;
                float enter = Mathf.Clamp01(elapsed / 0.25f);
                float overshoot = 1f + 2.70158f * Mathf.Pow(enter - 1f, 3f) + 1.70158f * Mathf.Pow(enter - 1f, 2f);
                rect.localScale = Vector3.one * Mathf.LerpUnclamped(0.9f, 1f, overshoot);
                float exit = Mathf.Clamp01((elapsed - 4f) / 0.35f);
                group.alpha = Mathf.Clamp01(elapsed / 0.12f) * (1f - exit);
                rect.anchoredPosition = position + Vector2.up * (10f * exit);
            }
            yield return null;
        }
        choiceEffectRoutine = null;
        Destroy(choiceEffectNotice);
        choiceEffectNotice = null;
    }

    private void ClearChoiceEffect()
    {
        if (choiceEffectRoutine != null) StopCoroutine(choiceEffectRoutine);
        choiceEffectRoutine = null;
        if (choiceEffectNotice != null) Destroy(choiceEffectNotice);
        choiceEffectNotice = null;
    }

    // ───────── 미니게임 ─────────

    private void StartMinigame()
    {
        if (phoneView != null) phoneView.Hide();
        if (laptopView != null) laptopView.Hide();
        ClearChoiceEffect();
        Episode ep = CurrentEpisode;

        if (!ep.hasMinigame)
        {
            phase = Phase.Outro;
            PlayLines(ep.outroLines);
            return;
        }

        if (dialogueMotion != null) dialogueMotion.Stop();
        CancelForegroundSequence();
        HideVisual(portraitImage);
        HideVisual(illustrationImage);
        SaveProgress(minigame: true);
        GameAudio.Cue("ui_save",0.25f);
        isWaitingMinigame = true;
        dialoguePanel.SetActive(false);

        StartCoroutine(LoadMinigame("MiniGame" + (episodeIndex + 1)));
    }

    private IEnumerator LoadMinigame(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            StopForMinigameError($"빌드 목록에 {sceneName} 씬이 없습니다.");
            yield break;
        }

        foreach (GameObject root in gameObject.scene.GetRootGameObjects())
        {
            if (root == transform.root.gameObject || !root.activeSelf)
                continue;

            pausedStoryRoots.Add(root);
            root.SetActive(false);
        }

        minigameConfigured = false;
        SceneManager.sceneLoaded += ConfigureMinigame;
        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
        if (load != null)
            yield return load;

        SceneManager.sceneLoaded -= ConfigureMinigame;
        if (!minigameConfigured)
        {
            if (minigameScene.IsValid() && minigameScene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(minigameScene);

            RestoreStory();
            StopForMinigameError($"{sceneName}의 미니게임 매니저를 찾지 못했습니다.");
        }
    }

    // sceneLoaded는 미니게임 매니저의 Start 전에 호출된다.
    private void ConfigureMinigame(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Additive || scene.name != "MiniGame" + (episodeIndex + 1))
            return;

        minigameScene = scene;
        SceneManager.SetActiveScene(scene);
        int choice = GetChoice(episodeIndex);

        switch (episodeIndex)
        {
            case 0:
                RunnerPlayer runner = FindInScene<RunnerPlayer>(scene);
                if (runner == null) return;
                runner.maxLives = StoryRules.FullHearts;
                runner.sceneFlow = ConnectMinigame(runner, runner.sceneFlow);
                break;

            case 1:
                MashGameManager mash = FindInScene<MashGameManager>(scene);
                if (mash == null) return;
                if (choice == 0)
                    mash.decreasePerSecond *= hardMashDecayMultiplier;
                mash.sceneFlow = ConnectMinigame(mash, mash.sceneFlow);
                break;

            case 2:
                MemoryGameManager memory = FindInScene<MemoryGameManager>(scene);
                if (memory == null) return;
                memory.maxHearts = StoryRules.MemoryFullHearts;
                memory.sceneFlow = ConnectMinigame(memory, memory.sceneFlow);
                break;

            case 3:
                TypingGameManager typing = FindInScene<TypingGameManager>(scene);
                if (typing == null) return;
                typing.maxLives = StoryRules.TypingFullHearts;
                if (choice == 0)
                    typing.fallSpeed *= hardTypingSpeedMultiplier;
                typing.sceneFlow = ConnectMinigame(typing, typing.sceneFlow);
                break;

            default:
                return;
        }

        minigameConfigured = true;
    }

    private static T FindInScene<T>(Scene scene) where T : Component
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            T component = root.GetComponentInChildren<T>();
            if (component != null) return component;
        }

        return null;
    }

    private MiniGameSceneFlow ConnectMinigame(Component manager, MiniGameSceneFlow flow)
    {
        if (flow == null)
            flow = manager.gameObject.AddComponent<MiniGameSceneFlow>();

        flow.episodeIndex = episodeIndex;
        flow.professorAffinity = professorAffinity;
        flow.scoreBefore = TotalScore();
        flow.ReturnToStory = hearts => StartCoroutine(ReturnFromMinigame(hearts));
        flow.retriesRemaining = Mathf.Max(0, 3 - retriesUsed);
        flow.RetryGame = () => StartCoroutine(RetryMinigame());
        return flow;
    }

    private IEnumerator RetryMinigame()
    {
        if (retriesUsed >= 3) yield break;
        retriesUsed++;
        SaveProgress(minigame: true);
        SceneManager.SetActiveScene(gameObject.scene);
        yield return SceneManager.UnloadSceneAsync(minigameScene);
        GameAudio.ClearEffects();
        yield return LoadMinigame("MiniGame" + (episodeIndex + 1));
    }

    private IEnumerator ReturnFromMinigame(int hearts)
    {
        grades[episodeIndex] = StoryRules.GradeForHearts(hearts, episodeIndex);
        points[episodeIndex] = StoryRules.PointsForHearts(hearts, episodeIndex);
        hasGrade[episodeIndex] = true;
        phase = Phase.ResultIntro;
        currentIndex = 0;
        SaveProgress();

        SceneManager.SetActiveScene(gameObject.scene);
        yield return SceneManager.UnloadSceneAsync(minigameScene);
        RestoreStory();
        isWaitingMinigame = false;
        GameAudio.ClearEffects();

        PlayLines(CurrentEpisode.resultIntroLines);
    }

    private void RestoreStory()
    {
        SceneManager.SetActiveScene(gameObject.scene);
        foreach (GameObject root in pausedStoryRoots)
            if (root != null) root.SetActive(true);
        pausedStoryRoots.Clear();
    }

    private void StopForMinigameError(string message)
    {
        Debug.LogError(message, this);
        dialoguePanel.SetActive(true);
        nameText.text = "";
        dialogueText.maxVisibleCharacters = int.MaxValue;
        dialogueText.text = message;
        isFinished = true;
    }

    private void OnDestroy()
    {
        if (phoneView != null) Destroy(phoneView.gameObject);
        if (laptopView != null) Destroy(laptopView.gameObject);
        ClearChoiceEffect();
        CancelForegroundSequence();
        if (dialogueMotion != null) dialogueMotion.Stop();
        if (backgroundFadeImage != null) Destroy(backgroundFadeImage.gameObject);
        if (backgroundDimmer != null) Destroy(backgroundDimmer.gameObject);
        if (dialogueBackdrop != null) Destroy(dialogueBackdrop.gameObject);
        if (portraitImage != null) Destroy(portraitImage.gameObject);
        if (illustrationImage != null) Destroy(illustrationImage.gameObject);
        SceneManager.sceneLoaded -= ConfigureMinigame;
        foreach (Sprite sprite in backgroundSprites.Values)
            Destroy(sprite);
    }

    private DialogueLine[] GetResultLines(Episode ep, Grade grade)
    {
        switch (grade)
        {
            case Grade.A: return ep.resultA;
            case Grade.B: return ep.resultB;
            default: return ep.resultF;
        }
    }

    // ───────── 엔딩 ─────────

    private int TotalScore()
    {
        int total = 0;
        foreach (int score in points)
            total += score;
        return total;
    }

    private DialogueLine[] ChooseEnding()
    {
        if (hasGrade.Length > 3 && hasGrade[3] && grades[3] == Grade.F)
            return story.endingRepeat;
        switch (StoryRules.FinalEnding(TotalScore(), professorAffinity))
        {
            case 2: return story.endingRepeat;
            case 3: return story.endingExcellent;
            default: return story.endingGraduate;
        }
    }

    private void PlayEndingVideo()
    {
        if (endingVideoPlaying) return;
        endingVideoPlaying = true;
        if (phoneView != null) phoneView.Hide();
        if (laptopView != null) laptopView.Hide();
        currentIndex = 0;
        SaveProgress();
        isFinished = true;
        isChoosing = false;
        if (typingCoroutine != null) StopCoroutine(typingCoroutine);
        typingCoroutine = null;
        ClearChoiceEffect();
        CancelForegroundSequence();
        if (dialogueMotion != null) dialogueMotion.Stop();
        HideVisual(portraitImage);
        HideVisual(illustrationImage);
        HideVisual(dialogueBackdrop);
        dialoguePanel.SetActive(false);
        if (choicePanel != null) choicePanel.SetActive(false);
        int ending = phase == Phase.MidEnding ? 4 :
            hasGrade.Length > 3 && hasGrade[3] && grades[3] == Grade.F ? 2 : StoryRules.FinalEnding(TotalScore(), professorAffinity);
        OpeningVideo.PlayEnding(ending, () =>
        {
            GameSaveStore.NewGame();
            EndingScreenView.Show(ending, playerName, dialogueText.font, () => onGameEnd?.Invoke());
        }, dialogueText.font);
    }

    private void EndGame(string reason)
    {
        if (dialogueMotion != null) dialogueMotion.Stop();
        CancelForegroundSequence();
        HideVisual(portraitImage);
        HideVisual(illustrationImage);
        isFinished = true;
        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (choicePanel != null) choicePanel.SetActive(false);

        if (phase == Phase.MidEnding || phase == Phase.FinalEnding) GameSaveStore.NewGame();
        Debug.Log($"게임 종료: {reason}");
        onGameEnd?.Invoke();
        if (gameObject.scene.name == "Story_S")
            SceneManager.LoadScene("Start_S1");
    }

    private void InitializeSaveMigration()
    {
        TextAsset baseline = Resources.Load<TextAsset>("StoryMigrationBaseline");
        if (baseline == null) return;
        legacyStory = JsonUtility.FromJson<StoryData>(baseline.text);
        string json = JsonUtility.ToJson(legacyStory).Replace(
            ",\"choiceEpisode\":-1,\"choiceIndex\":-1,\"gradeEpisode\":-1,\"gradeState\":0", "");
        legacySaveIds.Add(Hash128.Compute(json).ToString());
        json = json.Replace("ENDING 00", "ENDING 04")
            .Replace("마감 전까지 보고서를 완성하라!", "스페이스 연타로 과제를 완성하라!")
            .Replace("개념과 정의를 짝지어 시험을 풀어라!", "기말고사 시험, 암기력을 뽑내 카드 짝을 맞춰라!");
        legacySaveIds.Add(Hash128.Compute(json).ToString());
    }

    private DialogueLine[] SavedLines(StoryData data, GameSaveData save)
    {
        Episode ep = save.episode < data.episodes.Length ? data.episodes[save.episode] : null;
        switch ((Phase)save.phase)
        {
            case Phase.Intro: return ep.introLines;
            case Phase.Branch: return ep.choices[save.choices[save.episode]].lines;
            case Phase.AfterChoice: return ep.afterChoiceLines;
            case Phase.ResultIntro: return ep.resultIntroLines;
            case Phase.Result: return GetResultLines(ep, save.grades[save.episode]);
            case Phase.Outro: return ep.outroLines;
            case Phase.MidEnding: return ep.failEndingLines;
            case Phase.FinalIntro: return data.finalIntroLines;
            case Phase.FinalEnding:
                int total = 0;
                foreach (int score in save.points) total += score;
                int ending = save.episode == 3 && save.grades[3] == Grade.F ? 2 : StoryRules.FinalEnding(total, save.affinity);
                return ending == 2 ? data.endingRepeat : ending == 3 ? data.endingExcellent : data.endingGraduate;
            default: return null;
        }
    }

    private void SaveProgress(bool minigame = false)
    {
        if (isFinished || grades == null || string.IsNullOrEmpty(storySaveId)) return;
        GameSaveStore.Write(new GameSaveData
        {
            storyId = storySaveId, episode = episodeIndex, phase = (int)phase,
            line = currentIndex, choosing = isChoosing, minigame = minigame,
            grades = grades, hasGrade = hasGrade, points = points, choices = choicesMade,
            affinity = professorAffinity,
            retriesUsed = retriesUsed,
            playerName = playerName, background = currentBackground
        });
    }

    private bool RestoreProgress(GameSaveData saved)
    {
        int count = story.episodes.Length;
        bool migrating = saved.storyId != storySaveId && legacySaveIds.Contains(saved.storyId);
        if ((saved.storyId != storySaveId && !migrating) || saved.grades.Length != count ||
            saved.episode > count || saved.phase < 0 || saved.phase > (int)Phase.FinalEnding)
            return false;
        Phase savedPhase = (Phase)saved.phase;
        bool final = savedPhase == Phase.FinalIntro || savedPhase == Phase.FinalEnding;
        if (saved.episode == count && !final) return false;
        if (saved.choosing && (savedPhase != Phase.Intro || saved.episode >= count)) return false;
        if (saved.minigame && (savedPhase != Phase.AfterChoice || saved.episode >= count ||
            !story.episodes[saved.episode].hasMinigame)) return false;
        for (int i = 0; i < count; i++)
        {
            int choiceCount = story.episodes[i].choices != null ? story.episodes[i].choices.Length : 0;
            if (saved.choices[i] < -1 || saved.choices[i] >= choiceCount ||
                (int)saved.grades[i] < 0 || (int)saved.grades[i] > (int)Grade.F) return false;
        }
        Episode ep = saved.episode < count ? story.episodes[saved.episode] : null;
        if (savedPhase == Phase.Branch && (ep == null || saved.choices[saved.episode] < 0)) return false;
        if (saved.choosing && (ep.choices == null || ep.choices.Length == 0)) return false;

        episodeIndex = saved.episode;
        phase = savedPhase;
        grades = saved.grades;
        hasGrade = saved.hasGrade;
        points = saved.points;
        choicesMade = saved.choices;
        professorAffinity = saved.affinity;
        retriesUsed = Mathf.Clamp(saved.retriesUsed, 0, 3);
        playerName = saved.playerName;
        ShowBackground(saved.background);

        if (saved.minigame)
        {
            StartMinigame();
            return true;
        }
        if (phase == Phase.MidEnding || phase == Phase.FinalEnding)
        {
            PlayEndingVideo();
            return true;
        }
        switch (phase)
        {
            case Phase.Intro: currentLines = ep.introLines; break;
            case Phase.Branch: currentLines = ep.choices[GetChoice(episodeIndex)].lines; break;
            case Phase.AfterChoice: currentLines = ep.afterChoiceLines; break;
            case Phase.ResultIntro: currentLines = ep.resultIntroLines; break;
            case Phase.Result: currentLines = GetResultLines(ep, grades[episodeIndex]); break;
            case Phase.Outro: currentLines = ep.outroLines; break;
            case Phase.MidEnding: currentLines = ep.failEndingLines; break;
            case Phase.FinalIntro: currentLines = story.finalIntroLines; break;
            case Phase.FinalEnding:
                currentLines = episodeIndex == 3 && hasGrade[3] && grades[3] == Grade.F
                    ? story.endingRepeat : ChooseEnding();
                break;
        }
        currentIndex = currentLines != null && currentLines.Length > 0
            ? Mathf.Clamp(saved.line, 0, currentLines.Length - 1) : 0;
        if (migrating && currentLines != null)
        {
            DialogueLine[] previousLines = SavedLines(legacyStory, saved);
            if (previousLines != null && previousLines.Length > 0)
            {
                string previous = previousLines[Mathf.Clamp(saved.line, 0, previousLines.Length - 1)].dialogue;
                previous = previous.Replace("ENDING 00", "ENDING 04")
                    .Replace("마감 전까지 보고서를 완성하라!", "스페이스 연타로 과제를 완성하라!")
                    .Replace("개념과 정의를 짝지어 시험을 풀어라!", "기말고사 시험, 암기력을 뽑내 카드 짝을 맞춰라!");
                int found = System.Array.FindIndex(currentLines, line => line.dialogue == previous);
                if (found >= 0) currentIndex = found;
            }
        }
        if (currentLines != null && currentLines.Length > 0)
        {
            dialoguePanel.SetActive(true);
            ShowLine();
        }
        else if (!saved.choosing)
        {
            OnLinesFinished();
        }
        if (saved.choosing) ShowChoices(ep);
        return true;
    }

    // ───────── 다른 스크립트에서 쓸 수 있는 정보 ─────────

    // 해당 에피소드에서 고른 선택지 (0=A, 1=B, 2=C, 안 골랐으면 -1)
    public int GetChoice(int episode) =>
        choicesMade != null && episode >= 0 && episode < choicesMade.Length ? choicesMade[episode] : -1;

    // 지금 진행 중인 에피소드 번호 (0 = EP.1)
    public int CurrentEpisodeIndex => episodeIndex;

    // ───────── 에디터 전용: JSON → Inspector ─────────

#if UNITY_EDITOR
    [ContextMenu("스토리 JSON 불러오기")]
    private void ImportStoryJson()
    {
        if (storyJson == null)
        {
            Debug.LogWarning("Story Json 칸에 story.json을 먼저 넣어주세요.");
            return;
        }

        Undo.RecordObject(this, "Import Story JSON");
        story = JsonUtility.FromJson<StoryData>(storyJson.text);
        EditorUtility.SetDirty(this);

        Debug.Log($"스토리 불러오기 완료: 에피소드 {story.episodes.Length}개");
    }
#endif
}
