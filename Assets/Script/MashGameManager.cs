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
    public float timeLimit = 15f;

    [Header("하트 판정")]
    [Range(0f, 100f)] public float checkpointPercent = 50f;

    public UnityEngine.UI.Image heartsImage;
    public Sprite[] heartSprites;
    private HeartBeatUI heartBeat;
    public MiniGameSceneFlow sceneFlow;

    private float currentGauge;
    private float remainingTime;
    private int pressCount;
    private int hearts;
    private int nextCheckpoint;
    private bool isFinished;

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
        if (spacePressed)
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

    private void OnDisable() => ResetWarning();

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
        shownHearts = hearts;
        shownCount = pressCount;
        shownPercent = percent;
        shownTenths = tenths;
        shownTarget = checkpointPercent;

        if (heartsImage != null && heartSprites != null && heartSprites.Length == 4)
            heartsImage.sprite = heartSprites[Mathf.Clamp(hearts, 0, 3)];

        if (percentText != null)
        {
            percentText.SetText("{0}% / 목표 {1}%", Mathf.FloorToInt(currentGauge), checkpointPercent);
        }

        if (countText != null)
        {
            countText.SetText("연타 ×{0} / 하트 {1}", pressCount, hearts);
        }

        if (timerText != null)
        {
            timerText.SetText("TIME : {0:1}", remainingTime);
        }
    }

    private void FinishGame()
    {
        if (isFinished)
            return;

        isFinished = true;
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
