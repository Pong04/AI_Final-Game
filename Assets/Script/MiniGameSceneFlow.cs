using System;
using System.Collections;
using TMPro;
using UnityEngine.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DefaultExecutionOrder(-150)]
public class MiniGameSceneFlow : MonoBehaviour
{
    private static bool practiceMode;
    private static bool practiceMenuRequested;
    public bool IsPractice { get; private set; }
    public static void StartPractice(int game)
    {
        if (game < 1 || game > 4) return;
        practiceMode = true;
        SceneManager.LoadScene("MiniGame" + game);
    }
    public static bool ConsumePracticeMenu()
    {
        bool requested = practiceMenuRequested;
        practiceMenuRequested = false;
        practiceMode = false;
        return requested;
    }
    public string nextSceneName;
    public int episodeIndex;
    public int professorAffinity;
    public int scoreBefore;

    public Action<int> ReturnToStory { get; set; }
    public Action RetryGame { get; set; }
    public int retriesRemaining;
    public bool CanRetry => RetryGame != null && retriesRemaining > 0;
    public bool RequestRetry(Action<int> showRemaining)
    {
        if (!waitingForContinue || resultHearts > 0 || !CanRetry ||
            presentationElapsed < 0.65f || SettingsMenu.BlocksGameplay) return false;
        waitingForContinue = false;
        retriesRemaining--;
        showRemaining?.Invoke(retriesRemaining);
        GameAudio.Cue("ui_confirm", 0.45f, true);
        StartCoroutine(BeginRetryAfterFeedback());
        return true;
    }

    private IEnumerator BeginRetryAfterFeedback()
    {
        float elapsed = 0f;
        while (elapsed < 0.6f)
        {
            if (!SettingsMenu.BlocksGameplay) elapsed += Time.unscaledDeltaTime;
            yield return null;
        }
        RetryGame?.Invoke();
    }

    private bool isMoving;
    private bool waitingForContinue;
    private int resultHearts;
    private float presentationElapsed;

    private static MiniGameSceneFlow countdownOwner;
    private bool starting;
    private bool readyRequested;
    private int blockedThroughFrame = -1;
    private Coroutine countdownRoutine;
    private GameObject countdownCanvas;
    public static bool IsCountingDown => countdownOwner != null &&
        (countdownOwner.starting || Time.frameCount <= countdownOwner.blockedThroughFrame);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCountdown()
    {
        countdownOwner = null;
        practiceMode = practiceMenuRequested = false;
    }

    public static MiniGameSceneFlow Attach(Component manager, MiniGameSceneFlow existing)
    {
        if (existing != null) return existing;
        MiniGameSceneFlow flow = manager.GetComponent<MiniGameSceneFlow>();
        return flow != null ? flow : manager.gameObject.AddComponent<MiniGameSceneFlow>();
    }

    private void Awake()
    {
        countdownOwner = this;
        starting = true;
        if (practiceMode && gameObject.scene.name.StartsWith("MiniGame") &&
            int.TryParse(gameObject.scene.name.Substring(8), out int game))
        {
            IsPractice = true;
            episodeIndex = game - 1;
            ReturnToStory = _ =>
            {
                practiceMenuRequested = true;
                practiceMode = false;
                SceneManager.LoadScene("Start_S1");
            };
        }
    }
    private void Start() => countdownRoutine = StartCoroutine(PlayStartCountdown());

    private IEnumerator PlayStartCountdown()
    {
        countdownCanvas = new GameObject("Minigame Start Countdown", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        SceneManager.MoveGameObjectToScene(countdownCanvas, gameObject.scene);
        Canvas canvas = countdownCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 800;
        CanvasScaler scaler = countdownCanvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        var background = new GameObject("Game Preview Shade", typeof(RectTransform), typeof(Image));
        var backgroundRect = (RectTransform)background.transform;
        backgroundRect.SetParent(countdownCanvas.transform, false);
        backgroundRect.anchorMin = Vector2.zero;
        backgroundRect.anchorMax = Vector2.one;
        backgroundRect.offsetMin = backgroundRect.offsetMax = Vector2.zero;
        Image paper = background.GetComponent<Image>();
        paper.color = new Color32(15, 25, 45, 150);
        paper.raycastTarget = false;
        TMP_FontAsset font = TMP_Settings.defaultFontAsset;
        foreach (TMP_Text text in FindObjectsByType<TMP_Text>())
            if (text.gameObject.scene == gameObject.scene && text.font != null) { font = text.font; break; }
        GameUISkin skin = Resources.Load<GameUISkin>("GameUISkin");
        GameObject instructions = CreateInstructions(font, skin, out RectTransform readyPrompt);
        float readyElapsed = 0f;
        float readyTick = Time.realtimeSinceStartup;
        while (true)
        {
            float readyNow = Time.realtimeSinceStartup;
            if (!SettingsMenu.IsPaused)
            {
                readyElapsed += readyNow - readyTick;
                readyPrompt.localScale = Vector3.one * (1f + Mathf.Sin(readyElapsed * Mathf.PI * 2f) * 0.025f);
                if (readyElapsed >= 0.35f && (readyRequested || ReadyPressed())) break;
            }
            readyTick = readyNow;
            yield return null;
        }
        instructions.SetActive(false);
        Destroy(instructions);
        GameAudio.Cue("ui_confirm", 0.4f, true);
        background.SetActive(false);
        TMP_Text label = UIPresentation.CreateEpisodeBanner(countdownCanvas.transform, "3", font);
        RectTransform rect = label.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(1200f, 700f);
        label.enableAutoSizing = false;
        CanvasGroup group = label.GetComponent<CanvasGroup>();
        for (int count = 3; count >= 1; count--)
        {
            while (SettingsMenu.IsPaused) yield return null;
            label.text = count.ToString();
            label.fontSize = 450f;
            GameAudio.Cue("countdown_beep", 0.45f, true);
            float elapsed = 0f;
            float lastTick = Time.realtimeSinceStartup;
            while (elapsed < 1f)
            {
                float t = Mathf.Clamp01(elapsed / 0.30f);
                float overshoot = 1f + 2.70158f * Mathf.Pow(t - 1f, 3f) + 1.70158f * Mathf.Pow(t - 1f, 2f);
                rect.localScale = Vector3.one * Mathf.LerpUnclamped(0.15f, 1f, overshoot);
                group.alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.08f), Mathf.Clamp01((1f - elapsed) / 0.15f));
                yield return null;
                float now = Time.realtimeSinceStartup;
                if (!SettingsMenu.IsPaused) elapsed += now - lastTick;
                lastTick = now;
            }
        }
        while (SettingsMenu.IsPaused) yield return null;
        starting = false;
        blockedThroughFrame = Time.frameCount;
        countdownCanvas.SetActive(false);
        GameAudio.Cue("countdown_go", 0.5f, true);
        yield return null;
        countdownRoutine = null;
        ClearCountdown();
    }

    private static bool ReadyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Space);
#endif
    }

    private static RectTransform GuideRect(Transform parent, string name, float y, float width, float height)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static TMP_Text GuideLabel(Transform parent, TMP_FontAsset font, string text, float y, float height, float size, Color color)
    {
        TMP_Text label = GuideRect(parent, "Text", y, 960, height).gameObject.AddComponent<TextMeshProUGUI>();
        label.font = font; label.text = text; label.fontSize = size;
        label.alignment = TextAlignmentOptions.Center; label.color = color; label.raycastTarget = false;
        label.enableAutoSizing = true; label.fontSizeMin = size - 4; label.fontSizeMax = size;
        return label;
    }

    private GameObject CreateInstructions(TMP_FontAsset font, GameUISkin skin, out RectTransform readyPrompt)
    {
        RectTransform panel = GuideRect(countdownCanvas.transform, "Play Instructions", 0, 1120, 680);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        Image background = panel.gameObject.AddComponent<Image>();
        background.raycastTarget = false;
        if (skin != null) skin.ApplyPanel(background);
        else background.color = new Color32(25, 31, 46, 255);
        GuideLabel(panel, font, "플레이 방법", 55, 80, 52, new Color32(255, 225, 95, 255));
        int game = episodeIndex + 1;
        string scene = gameObject.scene.name;
        if (scene.StartsWith("MiniGame") && int.TryParse(scene.Substring(8), out int sceneNumber)) game = sceneNumber;
        string title, instructions;
        switch (game)
        {
            case 1:
                title = "지각 위기 · 장애물 달리기";
                instructions = "SPACE  ·  점프\n자동으로 달리는 캐릭터가 장애물을 피하도록 점프하세요.\n목적지에 도착하면 클리어!\n장애물에 닿을 때마다 하트가 줄어듭니다.";
                break;
            case 2:
                title = "조별과제 · 스페이스 연타";
                instructions = "SPACE  ·  빠르게 연타\n스페이스바를 눌러 게이지를 목표선 위로 올리세요.\n광고·연락 팝업은 마우스로 닫아야 연타할 수 있습니다.\n팝업 중에도 시간과 게이지는 줄어듭니다.\n검사 순간 목표보다 낮으면 하트가 줄어듭니다.";
                break;
            case 3:
                title = "기말고사 · 카드 짝 맞추기";
                instructions = "마우스 클릭  ·  카드 선택\n시작 후 3초 동안 카드 위치를 기억하세요.\n두 장씩 뒤집어 같은 그림을 찾아 모든 짝을 맞추세요.\n다른 그림을 고르면 하트가 줄어듭니다.";
                break;
            default:
                title = "졸업논문 · 타자 입력";
                instructions = "단어 입력 + SPACE 또는 ENTER  ·  제출\n회색: 최대 5글자 / 놓치면 HP -1\n초록색 +: 최대 10글자 / 맞히면 HP +1 (최대 5)\n빨간색 -: 최대 10글자 / 놓치면 HP -2\n시간이 지날수록 단어가 빠르게 내려옵니다.";
                break;
        }
        GuideLabel(panel, font, title, 150, 70, 38, Color.white);
        TMP_Text body = GuideLabel(panel, font, instructions, 250, 220, 31, Color.white);
        body.lineSpacing = 10;
        readyPrompt = GuideRect(panel, "Ready Prompt", 525, 600, 100);
        Image prompt = readyPrompt.gameObject.AddComponent<Image>(); prompt.raycastTarget = false;
        if (skin != null && skin.buttonNormal != null)
        { prompt.sprite = skin.buttonNormal; prompt.type = Image.Type.Sliced; prompt.pixelsPerUnitMultiplier = 1.5f; }
        else prompt.color = new Color32(50, 68, 97, 255);
        Button readyButton = readyPrompt.gameObject.AddComponent<Button>();
        readyButton.targetGraphic = prompt;
        prompt.raycastTarget = true;
        readyButton.onClick.AddListener(() => { if (!SettingsMenu.IsPaused) readyRequested = true; });
        if (skin != null) skin.ApplyButton(readyButton);
        TMP_Text readyLabel = GuideLabel(readyPrompt, font, "SPACE · 준비 완료", 0, 100, 30, Color.white);
        readyLabel.rectTransform.sizeDelta = new Vector2(560,100);
        return panel.gameObject;
    }

    private void ClearCountdown()
    {
        starting = false;
        if (countdownOwner == this) countdownOwner = null;
        if (countdownCanvas != null) Destroy(countdownCanvas);
        countdownCanvas = null;
    }

    private void OnDisable()
    {
        if (countdownRoutine != null) StopCoroutine(countdownRoutine);
        countdownRoutine = null;
        ClearCountdown();
    }

    public void OnGameFinished(int hearts)
    {
        if (isMoving || (ReturnToStory == null && string.IsNullOrWhiteSpace(nextSceneName)))
            return;

        if (countdownRoutine != null) StopCoroutine(countdownRoutine);
        countdownRoutine = null;
        ClearCountdown();
        isMoving = true;
        resultHearts = hearts;
        presentationElapsed = 0f;
        waitingForContinue = true;
    }

    private void Update()
    {
        if (!waitingForContinue || SettingsMenu.BlocksGameplay) return;
        // Let the stamp land, and ignore the Space press that finished the game.
        presentationElapsed += Time.unscaledDeltaTime;
        if (presentationElapsed < 0.65f) return;
#if ENABLE_INPUT_SYSTEM
        bool pressed = Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
        bool pressed = Input.GetKeyDown(KeyCode.Space);
#endif
        if (!pressed) return;
        GameAudio.Cue("ui_confirm",0.45f,true);
        waitingForContinue = false;

        if (ReturnToStory != null)
            ReturnToStory(resultHearts);
        else
            SceneManager.LoadScene(nextSceneName);
    }
}
