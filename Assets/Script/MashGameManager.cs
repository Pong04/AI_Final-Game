using UnityEngine;
using UnityEngine.UI;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class MashGameManager : MonoBehaviour
{
    [Header("UI")]
    public Slider powerGauge;
    public TMP_Text percentText;
    public TMP_Text countText;
    public TMP_Text timerText;

    [Header("경고 이미지")]
    public Image warningImage;
    public RectTransform mashVisual;
    private RectTransform warningRect;
    private Vector2 warningPosition;
    private Vector3 warningScale;
    private Quaternion warningRotation;
    private Color warningColor;
    private float warningElapsed;

    [Header("결과창")]
    public GameObject resultPanel;
    public TMP_Text resultText;

    [Header("게임 설정")]
    [Range(0f, 100f)]
    public float startGauge = 30f;

    public float increasePerPress = 3f;
    public float decreasePerSecond = 15f;

    [Min(0.1f)]
    public float timeLimit = 20f;

    [Header("하트 판정")]
    [Range(0f, 100f)] public float checkpointPercent = 50f;

    public UnityEngine.UI.Image heartsImage;
    public Sprite[] heartSprites;
    private HeartBeatUI heartBeat;
    public MiniGameSceneFlow sceneFlow;

    private void Awake() => sceneFlow = MiniGameSceneFlow.Attach(this, sceneFlow);

    private float currentGauge;
    private float remainingTime;
    private int pressCount;
    private int hearts;
    private int nextCheckpoint;
    private bool isFinished;
    private GameObject interruptionRoot;
    [Header("방해 팝업 이미지: 광고, 동기 연락, 교수님 연락")]
    public Sprite[] interruptionSprites;
    private Image interruptionIcon;
    private RectTransform interruptionPanel;
    private readonly Vector3[] hudCorners = new Vector3[4];
    private readonly System.Collections.Generic.List<RectTransform> hudElements = new System.Collections.Generic.List<RectTransform>();
    private readonly System.Collections.Generic.List<Rect> reservedHud = new System.Collections.Generic.List<Rect>(10);
    private readonly System.Collections.Generic.List<Vector2> popupPositions = new System.Collections.Generic.List<Vector2>(128);
    private Vector2 cachedCanvasSize;
    private Vector2Int cachedScreenSize;
    private TMP_Text interruptionText;
    private float interruptionDelay = 2.5f;
    private float interruptionAge;
    private int interruptionKind = -1;
    private bool interrupted;

    private void Start()
    {
        currentGauge = Mathf.Clamp(startGauge, 0f, 100f);
        remainingTime = timeLimit;
        pressCount = 0;
        hearts = StoryRules.FullHearts;
        heartBeat = HeartBeatUI.Attach(heartsImage, hearts);
        nextCheckpoint = 1;
        isFinished = false;

        powerGauge.minValue = 0f;
        powerGauge.maxValue = 100f;
        powerGauge.wholeNumbers = false;
        powerGauge.interactable = false;

        if (resultPanel != null)
        {
            resultPanel.SetActive(false);
        }

        if (resultText != null)
        {
            resultText.gameObject.SetActive(true);
        }

        if (warningImage != null)
        {
            warningRect = warningImage.rectTransform;
            warningPosition = warningRect.anchoredPosition;
            warningScale = warningRect.localScale;
            warningRotation = warningRect.localRotation;
            warningColor = warningImage.color;
        }
        UpdateUI();
    }

    private void Update()
    {
        if (SettingsMenu.BlocksGameplay)
            return;

        bool spacePressed;

#if ENABLE_INPUT_SYSTEM
        spacePressed = Keyboard.current != null &&
                       Keyboard.current.spaceKey.wasPressedThisFrame;

#else
        spacePressed = Input.GetKeyDown(KeyCode.Space);
#endif

        if (isFinished)
            return;

        AnimateWarning();
        UpdateInterruption();

        remainingTime = Mathf.Max(
            0f,
            remainingTime - Time.deltaTime
        );

        // 시간이 흐르면 게이지 감소
        currentGauge = Mathf.Max(
            0f,
            currentGauge - decreasePerSecond * Time.deltaTime
        );

        // 스페이스바를 새로 누를 때마다 증가
        if (spacePressed && !interrupted)
        {
            pressCount++;
            GameAudio.Cue("key_type_" + ((pressCount - 1) % 4 + 1),0.22f);
            if (pressCount % 10 == 0) GameAudio.Cue("progress_tick",0.35f);
            if (mashVisual != null) UIPresentation.Pulse(mashVisual.gameObject, 0.018f);

            currentGauge = Mathf.Clamp(
                currentGauge + increasePerPress,
                0f,
                100f
            );
        }

        // 제한시간을 세 구간으로 나눠 목표 게이지 미달 시 하트를 잃는다.
        while (nextCheckpoint <= StoryRules.FullHearts &&
               remainingTime <= timeLimit * (StoryRules.FullHearts - nextCheckpoint) / StoryRules.FullHearts)
        {
            if (currentGauge < checkpointPercent)
            {
                hearts--;
                GameAudio.Cue("heart_lose",0.45f);
                GameAudio.Cue("glitch",0.35f);
                GameAudio.Cue("system_alarm",0.35f);
            }
            else GameAudio.Cue("download_up",0.4f);

            nextCheckpoint++;
        }

        if (remainingTime <= 0f)
        {
            FinishGame();
            return;
        }

        UpdateUI();
    }

    private void AnimateWarning()
    {
        if (warningRect == null) return;
        warningElapsed += Time.deltaTime;
        // Two soft warning pulses per second, with a small rocking motion.
        float wave = Mathf.Sin(warningElapsed * Mathf.PI * 4f);
        Color color = warningColor;
        color.a *= 0.7f + 0.3f * wave;
        warningImage.color = color;
        warningRect.localScale = warningScale * (1f + 0.05f * wave);
        warningRect.anchoredPosition = warningPosition + Vector2.up * (4f * wave);
        warningRect.localRotation = warningRotation * Quaternion.Euler(0f, 0f,
            Mathf.Sin(warningElapsed * Mathf.PI * 6f) * 3f);
    }

    private void ResetWarning()
    {
        if (warningRect == null || warningImage == null) return;
        warningImage.color = warningColor;
        warningRect.anchoredPosition = warningPosition;
        warningRect.localScale = warningScale;
        warningRect.localRotation = warningRotation;
    }

    private void OnDisable()
    {
        ResetWarning();
        if (interruptionRoot != null) interruptionRoot.SetActive(false);
        interrupted = false;
    }

    private void UpdateInterruption()
    {
        if (interrupted)
        {
            interruptionAge += Time.deltaTime;
            return;
        }
        interruptionDelay -= Time.deltaTime;
        if (interruptionDelay > 0f) return;
        if (interruptionRoot == null) CreateInterruption();
        interruptionKind = (interruptionKind + Random.Range(1, 3)) % 3;
        interruptionIcon.sprite = interruptionSprites != null && interruptionKind < interruptionSprites.Length
            ? interruptionSprites[interruptionKind] : null;
        interruptionIcon.gameObject.SetActive(interruptionIcon.sprite != null);
        interruptionIcon.rectTransform.sizeDelta = new Vector2(110, 110);
        interruptionIcon.rectTransform.anchoredPosition = new Vector2(-195, 35);
        interruptionText.rectTransform.sizeDelta = new Vector2(360, 220);
        interruptionText.rectTransform.anchoredPosition = new Vector2(65, 35);
        interruptionText.text = interruptionKind == 0
            ? "광고 도착!\n지금 가입하면 과제 걱정 끝!\n\n연타가 차단되었습니다."
            : interruptionKind == 1
                ? "동기에게 연락이 왔습니다\n혹시 내 몫도 해 줄 수 있어?\n\n연타가 차단되었습니다."
                : "교수님에게 연락이 왔습니다\n과제 진행 상황을 알려 주세요.\n\n연타가 차단되었습니다.";
        interrupted = true;
        interruptionAge = 0f;
        interruptionRoot.SetActive(true);
        PositionInterruption();
        GameAudio.Cue("system_alarm", 0.35f);
        UIPresentation.Enter(interruptionRoot, 0f, false);
    }

    private void CreateInterruption()
    {
        interruptionRoot = new GameObject("Mash Interruption", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        interruptionRoot.transform.SetParent(transform, false);
        Canvas canvas = interruptionRoot.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 700;
        CanvasScaler scaler = interruptionRoot.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var panel = new GameObject("Popup", typeof(RectTransform), typeof(Image));
        panel.transform.SetParent(interruptionRoot.transform, false);
        RectTransform panelRect = interruptionPanel = (RectTransform)panel.transform;
        panelRect.sizeDelta = new Vector2(600, 360);
        var skin = Resources.Load<GameUISkin>("GameUISkin");
        panel.GetComponent<Image>().color = new Color32(25, 36, 65, 255);
        if (skin != null) skin.ApplyPanel(panel.GetComponent<Image>());
        var iconObject = new GameObject("Notification Icon", typeof(RectTransform), typeof(Image));
        iconObject.transform.SetParent(panel.transform, false);
        interruptionIcon = iconObject.GetComponent<Image>();
        interruptionIcon.preserveAspect = true;
        interruptionIcon.raycastTarget = false;
        var textObject = new GameObject("Message", typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(panel.transform, false);
        interruptionText = textObject.GetComponent<TMP_Text>();
        interruptionText.font = percentText != null ? percentText.font : TMP_Settings.defaultFontAsset;
        interruptionText.fontSize = 28;
        interruptionText.alignment = TextAlignmentOptions.Center;
        interruptionText.raycastTarget = false;
        interruptionText.rectTransform.sizeDelta = new Vector2(540, 230);
        interruptionText.rectTransform.anchoredPosition = new Vector2(0, 35);
        var close = new GameObject("Close", typeof(RectTransform), typeof(Image), typeof(Button));
        close.transform.SetParent(panel.transform, false);
        ((RectTransform)close.transform).sizeDelta = new Vector2(320, 64);
        ((RectTransform)close.transform).anchoredPosition = new Vector2(0, -125);
        Button button = close.GetComponent<Button>();
        if (skin != null) skin.ApplyButton(button);
        var caption = Instantiate(textObject, close.transform);
        TMP_Text captionText = caption.GetComponent<TMP_Text>();
        captionText.text = "마우스 클릭 · 닫기";
        captionText.fontSize = 24f;
        captionText.rectTransform.sizeDelta = new Vector2(300, 60);
        captionText.rectTransform.anchoredPosition = Vector2.zero;
        button.onClick.AddListener(() =>
        {
            if (SettingsMenu.BlocksGameplay || !interrupted || interruptionAge < 0.3f) return;
            interrupted = false;
            interruptionRoot.SetActive(false);
            interruptionDelay = Random.Range(2.5f, 4f);
        });
    }

    private void PositionInterruption()
    {
        RectTransform canvasRect = (RectTransform)interruptionRoot.transform;
        Vector2Int screenSize = new Vector2Int(Screen.width, Screen.height);
        bool rebuild = popupPositions.Count == 0 || cachedScreenSize != screenSize ||
            cachedCanvasSize != canvasRect.rect.size;
        if (rebuild)
        {
            Canvas.ForceUpdateCanvases();
            cachedScreenSize = screenSize;
            cachedCanvasSize = canvasRect.rect.size;
            Rect bounds = canvasRect.rect;
            Vector2 half = interruptionPanel.sizeDelta * 0.5f;
            reservedHud.Clear();
            popupPositions.Clear();
            Canvas hud = powerGauge.GetComponentInParent<Canvas>();
            hud.GetComponentsInChildren<RectTransform>(false, hudElements);
            foreach (RectTransform element in hudElements)
            {
                string n = element.name;
                if (n != "Timer" && n != "Timer backing" && n != "Hearts" &&
                    n != "Power" && n != "Power Gauge" && n != "Count" &&
                    n != "Count frame" && n != "Guide" && n != "Instruction frame") continue;
                element.GetWorldCorners(hudCorners);
                Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 max = new Vector2(float.MinValue, float.MinValue);
                Camera camera = hud.renderMode == RenderMode.ScreenSpaceOverlay ? null : hud.worldCamera;
                foreach (Vector3 corner in hudCorners)
                {
                    Vector2 screen = RectTransformUtility.WorldToScreenPoint(camera, corner);
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 local);
                    min = Vector2.Min(min, local);
                    max = Vector2.Max(max, local);
                }
                reservedHud.Add(Rect.MinMaxRect(min.x - 16, min.y - 16, max.x + 16, max.y + 16));
            }
            for (float x = bounds.xMin + half.x + 20; x <= bounds.xMax - half.x - 20; x += 20)
            for (float y = bounds.yMin + half.y + 20; y <= bounds.yMax - half.y - 20; y += 20)
            {
                Rect candidate = new Rect(x - half.x, y - half.y, half.x * 2, half.y * 2);
                bool safe = true;
                foreach (Rect area in reservedHud) if (candidate.Overlaps(area)) { safe = false; break; }
                if (safe) popupPositions.Add(new Vector2(x, y));
            }
        }
        // If a very narrow display leaves no free area, skip rather than cover the HUD.
        if (popupPositions.Count == 0)
        {
            interrupted = false;
            interruptionRoot.SetActive(false);
            interruptionDelay = 2.5f;
            return;
        }
        interruptionPanel.anchoredPosition = popupPositions[Random.Range(0, popupPositions.Count)];
    }

    private int shownHearts = -1, shownCount = -1, shownPercent = -1, shownTenths = -1;
    private float shownTarget = -1f;

    private void UpdateUI()
    {
        if (heartBeat != null) heartBeat.SetHearts(hearts);
        powerGauge.value = currentGauge;
        int percent = Mathf.FloorToInt(currentGauge);
        int tenths = Mathf.RoundToInt(remainingTime * 10f);
        if (shownHearts == hearts && shownCount == pressCount && shownPercent == percent &&
            shownTenths == tenths && shownTarget == checkpointPercent)
            return;
        bool heartsChanged = shownHearts != hearts;
        bool countChanged = shownCount != pressCount || heartsChanged;
        bool percentChanged = shownPercent != percent || shownTarget != checkpointPercent;
        bool timeChanged = shownTenths != tenths;
        shownHearts = hearts;
        shownCount = pressCount;
        shownPercent = percent;
        shownTenths = tenths;
        shownTarget = checkpointPercent;

        if (heartsChanged && heartsImage != null && heartSprites != null && heartSprites.Length == 4)
            heartsImage.sprite = heartSprites[Mathf.Clamp(hearts, 0, 3)];

        if (percentChanged && percentText != null)
        {
            percentText.SetText("{0}% / 목표 {1}%", Mathf.FloorToInt(currentGauge), checkpointPercent);
        }

        if (countChanged && countText != null)
        {
            countText.SetText("연타 ×{0} / 하트 {1}", pressCount, hearts);
        }

        if (timeChanged && timerText != null)
        {
            timerText.SetText("TIME : {0:1}", remainingTime);
        }
    }

    private void FinishGame()
    {
        if (isFinished)
            return;

        isFinished = true;
        if (interruptionRoot != null) interruptionRoot.SetActive(false);
        GameAudio.Cue(hearts > 0 ? "task_complete" : "system_alarm",0.5f);
        if (heartBeat != null) heartBeat.Stop();
        ResetWarning();
        UpdateUI();

        Grade grade = StoryRules.GradeForHearts(hearts);

        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
        }

        if (resultText != null)
        {
            string title = grade == Grade.F ? "실패" : "클리어!";

            resultText.text =
                title + "\n\n" +
                "등급 : " + grade + "\n" +
                "최종 게이지 : " +
                Mathf.FloorToInt(currentGauge) + "%\n" +
                "연타 횟수 : " + pressCount + "회\n\n";
        }

        UIPresentation.ShowResult(resultPanel, resultText, grade, hearts, sceneFlow, 1);
        if (sceneFlow != null)
        {
            sceneFlow.OnGameFinished(hearts);
        }
    }
}
