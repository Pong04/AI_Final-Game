using System.Collections;
using UnityEngine;
using TMPro;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class RunnerPlayer : MonoBehaviour
{
    [System.NonSerialized] public ObstacleSpawner obstacleSpawner;
    [Header("이동")]
    public float runSpeed = 6f;
    public float jumpPower = 12f;

    [Header("바닥 확인")]
    public Transform groundCheck;
    public LayerMask groundLayer;
    public float groundCheckRadius = 0.12f;

    [Header("목숨")]
    public int maxLives = 3;
    public TMP_Text livesText;
    public float invincibleTime = 1f;

    [Header("목적지")]
    public TMP_Text distanceText;
    [Min(1f)] public float finishDistance = 144f;
    [Min(0f)] public float hitSlowdownTime = 1.5f;

    [Header("결과창")]
    public GameObject resultPanel;
    public TMP_Text resultText;

    public UnityEngine.UI.Image heartsImage;
    public Sprite[] heartSprites;
    private HeartBeatUI heartBeat;
    public UnityEngine.UI.Slider progressGauge;
    public MiniGameSceneFlow sceneFlow;

    private int currentLives;
    private float startX;
    private float resumeRunningAt;

    private SpriteRenderer runnerRenderer;
    private Color runnerColor;
    private Rigidbody2D rb;
    private bool jumpRequested;
    private bool isFinished;
    private bool isInvincible;
    private bool wasGrounded;
    private float stepElapsed;

    private void Awake()
    {
        sceneFlow = MiniGameSceneFlow.Attach(this, sceneFlow);
        rb = GetComponent<Rigidbody2D>();
        runnerRenderer = GetComponentInChildren<SpriteRenderer>();
        if (runnerRenderer != null) runnerColor = runnerRenderer.color;
    }

    private void Start()
    {
        currentLives = maxLives;
        heartBeat = HeartBeatUI.Attach(heartsImage, currentLives);
        startX = transform.position.x;

        if (resultPanel != null)
        {
            resultPanel.SetActive(false);
        }

        // 기존 코드에서 꺼진 텍스트도 다시 활성화
        if (resultText != null)
        {
            resultText.gameObject.SetActive(true);
        }

        UpdateLivesText();
        UpdateProgress();
    }

    private void Update()
    {
        if (SettingsMenu.BlocksGameplay)
            return;

        bool jumpPressed;

#if ENABLE_INPUT_SYSTEM
        jumpPressed = Keyboard.current != null &&
                      Keyboard.current.spaceKey.wasPressedThisFrame;

#else
        jumpPressed = Input.GetKeyDown(KeyCode.Space);
#endif

        if (isFinished)
            return;

        if (transform.position.y < -10f)
        {
            currentLives = 0;
            UpdateLivesText();
            FinishGame();
            return;
        }

        UpdateProgress();

        if (finishDistance > 0f && transform.position.x - startX >= finishDistance)
        {
            FinishGame();
            return;
        }

        if (jumpPressed)
        {
            jumpRequested = true;
        }
    }

    private void FixedUpdate()
    {
        if (SettingsMenu.BlocksGameplay || isFinished)
            return;

        bool isGrounded = Physics2D.OverlapCircle(
            groundCheck.position,
            groundCheckRadius,
            groundLayer
        ) != null;
        if (isGrounded && !wasGrounded) GameAudio.Cue("land",0.3f);
        wasGrounded = isGrounded;
        if (isGrounded && Time.time >= resumeRunningAt)
        {
            stepElapsed += Time.fixedDeltaTime;
            if (stepElapsed >= 0.32f) { stepElapsed = 0f; GameAudio.Cue("footstep",0.18f); }
        }

        Vector2 velocity = rb.linearVelocity;
        velocity.x = Time.time >= resumeRunningAt ? runSpeed : 0f;

        if (jumpRequested && isGrounded)
        {
            velocity.y = jumpPower;
            GameAudio.Cue("jump",0.45f);
        }

        rb.linearVelocity = velocity;
        jumpRequested = false;
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (SettingsMenu.BlocksGameplay || isFinished || !other.CompareTag("Obstacle"))
            return;

        // Remove the whole group before applying damage; queued contacts from it are ignored.
        if (obstacleSpawner != null)
        {
            if (!obstacleSpawner.RemoveHitGroup(other)) return;
        }
        else
        {
            if (!other.gameObject.activeInHierarchy) return;
            other.gameObject.SetActive(false);
        }

        if (isInvincible)
            return;

        if (finishDistance > 0f)
            resumeRunningAt = Time.time + hitSlowdownTime;

        currentLives = Mathf.Max(0, currentLives - 1);
        GameAudio.Cue("hit_obstacle",0.6f);
        GameAudio.Cue("heart_lose",0.4f);
        UpdateLivesText();

        if (currentLives <= 0)
        {
            FinishGame();
            return;
        }

        StartCoroutine(Invincibility());
    }

    private IEnumerator Invincibility()
    {
        isInvincible = true;

        float elapsed = 0f;
        while (elapsed < invincibleTime)
        {
            if (!SettingsMenu.BlocksGameplay)
            {
                elapsed += Time.deltaTime;
                if (runnerRenderer != null)
                {
                    Color tint = runnerColor;
                    tint.a *= Mathf.Sin(elapsed * 55f) > 0f ? 1f : 0.25f;
                    runnerRenderer.color = tint;
                }
            }
            yield return null;
        }
        if (runnerRenderer != null) runnerRenderer.color = runnerColor;

        isInvincible = false;
    }

    private void UpdateLivesText()
    {
        if (heartBeat != null) heartBeat.SetHearts(currentLives);
        if (heartsImage != null && heartSprites != null && heartSprites.Length == 4)
            heartsImage.sprite = heartSprites[Mathf.Clamp(currentLives, 0, 3)];

        if (livesText != null)
        {
            livesText.SetText("LIFE : {0}", currentLives);
        }
    }

    private int shownDistance = -1;

    private void UpdateProgress()
    {
        float traveled = Mathf.Max(0f, transform.position.x - startX);
        if (progressGauge != null)
            progressGauge.value = Mathf.Clamp01(traveled / finishDistance);
        int distance = Mathf.CeilToInt(Mathf.Max(0f, finishDistance - traveled));
        if (distanceText == null || shownDistance == distance) return;
        shownDistance = distance;
        distanceText.SetText("남은 거리 : {0}m", distance);
    }

    private void FinishGame()
    {
        if (isFinished)
            return;

        isFinished = true;
        if (heartBeat != null) heartBeat.Stop();
        jumpRequested = false;

        StopAllCoroutines();
        if (runnerRenderer != null) runnerRenderer.color = runnerColor;

        rb.linearVelocity = Vector2.zero;
        rb.simulated = false;

        Grade grade = StoryRules.GradeForHearts(currentLives);

        if (resultPanel != null)
        {
            resultPanel.SetActive(true);
        }

        if (resultText != null)
        {
            string title = currentLives > 0 ? "클리어!" : "실패";

            resultText.text =
                title + "\n\n" +
                "등급 : " + grade + "\n" +
                "남은 목숨 : " + currentLives;
        }

        UIPresentation.ShowResult(resultPanel, resultText, grade, currentLives, sceneFlow, 0);
        if (sceneFlow != null)
        {
            sceneFlow.OnGameFinished(currentLives);
        }
    }
}
