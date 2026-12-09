using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class TitleScreen : MonoBehaviour
{
    [SerializeField] private TMP_FontAsset titleFont;

    [SerializeField] private GameObject titleArtwork;
    [SerializeField] private UnityEngine.UI.Button newGameButton;

    [SerializeField] private UnityEngine.UI.Button continueButton;
    [SerializeField] private RectTransform selectionArrow;
    [SerializeField] private GameObject graduationStamp;
    private GameObject lastSelection;

    private bool loadingStory;
    private GameObject nameDialog;
    private TMP_InputField nameInput;
    private Button nameConfirm;
    [SerializeField] private Button practiceButton;
    [SerializeField] private Button endingCollectionButton;

    [System.Serializable]
    private class CollectionCard
    {
        public Image frame;
        public GameObject locked, unlocked;
        public TMP_Text title;
        public GameObject hint;
        public Button viewButton;
        public RawImage background;
        public Image character, stamp;
    }
    [SerializeField] private GameObject collectionRoot;
    [SerializeField] private RectTransform collectionPanel;
    [SerializeField] private TMP_Text collectionCount;
    [SerializeField] private Button collectionBack;
    [SerializeField] private CollectionCard[] collectionCards;

    public void ShowEndingCollection()
    {
        if (SettingsMenu.BlocksGameplay || loadingStory || nameDialog != null || collectionRoot == null) return;
        GameUISkin skin = Resources.Load<GameUISkin>("GameUISkin");
        nameDialog = collectionRoot;
        collectionRoot.SetActive(true);
        int count = 0;
        Button first = null;
        for (int i = 0; i < collectionCards.Length; i++)
        {
            CollectionCard card = collectionCards[i];
            bool unlocked = GameSaveStore.HasEnding(i + 1);
            if (unlocked) count++;
            if (skin != null) card.frame.sprite = unlocked ? skin.collectionUnlockedCard : skin.collectionLockedCard;
            card.locked.SetActive(!unlocked);
            card.unlocked.SetActive(unlocked);
            card.hint.SetActive(!unlocked);
            card.viewButton.gameObject.SetActive(unlocked);
            card.title.text = unlocked ? EndingName(i + 1) : "미해금";
            if (!unlocked) continue;
            EndingScreenArt art = EndingScreenBank.Load(i + 1);
            if (art != null)
            {
                card.background.texture = art.background;
                card.character.sprite = art.character;
                card.stamp.sprite = art.stamp;
                Rect rect = card.background.rectTransform.rect;
                if (art.background != null && rect.width > 0 && rect.height > 0)
                {
                    float ratio = (float)art.background.width / art.background.height / (rect.width / rect.height);
                    card.background.uvRect = ratio > 1 ? new Rect((1 - 1 / ratio) / 2, 0, 1 / ratio, 1) : new Rect(0, (1 - ratio) / 2, 1, ratio);
                }
            }
            if (first == null) first = card.viewButton;
        }
        collectionCount.text = "수집한 엔딩  " + count + " / 4";
        UIPresentation.Enter(collectionPanel.gameObject);
        (first != null ? first : collectionBack).Select();
    }

    private static string EndingName(int ending)
    {
        return ending == 1 ? "무사 졸업" : ending == 2 ? "한 학기만 더…" : ending == 3 ? "대학원으로!" : "제적은 내 운명…";
    }

    public void ShowCollectedEnding(int ending)
    {
        if (!GameSaveStore.HasEnding(ending) || SettingsMenu.BlocksGameplay || loadingStory || nameDialog == null) return;
        loadingStory = true;
        nameDialog.SetActive(false);
        var events = UnityEngine.EventSystems.EventSystem.current;
        GameObject selected = events != null ? events.currentSelectedGameObject : null;
        events?.SetSelectedGameObject(null);
        OpeningVideo.PlayEnding(ending, () =>
        {
            if (this == null) return;
            loadingStory = false;
            GameAudio.Music("BGM_01");
            if (nameDialog != null) nameDialog.SetActive(true);
            if (selected != null && selected.activeInHierarchy)
                UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(selected);
        }, titleFont, includeCredits: false);
    }

    public void CloseCollection()
    {
        if (SettingsMenu.BlocksGameplay) return;
        collectionRoot.SetActive(false); nameDialog = null;
        endingCollectionButton?.Select();
    }

    private void Start()
    {
        if (collectionRoot != null) collectionRoot.SetActive(false);
        ShowTitle();
        if (MiniGameSceneFlow.ConsumePracticeMenu()) ShowPracticeMenu();
    }

    public void ShowPracticeMenu()
    {
        if (SettingsMenu.BlocksGameplay || loadingStory || nameDialog != null) return;
        GameUISkin skin = Resources.Load<GameUISkin>("GameUISkin");
        nameDialog = new GameObject("Practice Selection", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        nameDialog.transform.SetParent(transform, false);
        Canvas canvas = nameDialog.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = nameDialog.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform shade = NameRect("Shade", nameDialog.transform, Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one;
        shade.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.04f, 0.1f, 0.78f);
        RectTransform panel = NameRect("Practice Panel", nameDialog.transform, Vector2.zero, new Vector2(1100, 730));
        Image background = panel.gameObject.AddComponent<Image>();
        background.color = new Color32(25, 31, 46, 255);
        if (skin != null) skin.ApplyPanel(background);
        NameLabel(panel, "미니게임 연습하기", new Vector2(0, 260), new Vector2(940, 70), 44);
        NameLabel(panel, "본편 저장에 영향을 주지 않습니다", new Vector2(0, 190), new Vector2(940, 50), 25);
        string[] games = { "1 · 장애물 피하기", "2 · 스페이스 연타", "3 · 카드 뒤집기", "4 · 타자 디펜스" };
        Button first = null;
        for (int i = 0; i < games.Length; i++)
        {
            int game = i + 1;
            Button button = NameButton(panel, games[i], new Vector2(i % 2 == 0 ? -245 : 245, i < 2 ? 70 : -75), skin, () =>
            {
                if (SettingsMenu.BlocksGameplay || loadingStory) return;
                if (!Application.CanStreamedLevelBeLoaded("MiniGame" + game))
                {
                    GameAudio.Cue("ui_error", 0.4f, true);
                    return;
                }
                loadingStory = true;
                MiniGameSceneFlow.StartPractice(game);
            });
            button.GetComponent<RectTransform>().sizeDelta = new Vector2(450, 110);
            button.GetComponentInChildren<TMP_Text>().rectTransform.sizeDelta = new Vector2(420, 90);
            if (first == null) first = button;
        }
        NameButton(panel, "타이틀로", new Vector2(0, -245), skin, () =>
        {
            Destroy(nameDialog); nameDialog = null;
            if (practiceButton != null) practiceButton.Select();
        });
        UIPresentation.Enter(panel.gameObject);
        first?.Select();
    }

    private void ShowTitle()
    {
        GameAudio.Music("BGM_01");
        if (titleArtwork != null)
            foreach (Button button in titleArtwork.GetComponentsInChildren<Button>(true))
                if (button.GetComponent<AudioUIFeedback>() == null) button.gameObject.AddComponent<AudioUIFeedback>();
        StartCoroutine(PlayTitleShine());
        if (continueButton != null)
        {
            bool canContinue = GameSaveStore.HasSave;
            continueButton.interactable = canContinue;
            if (continueButton.image != null)
                continueButton.image.color = new Color(1f, 1f, 1f, canContinue ? 1f : 0.45f);
        }
        if (titleArtwork != null)
        {
            titleArtwork.SetActive(true);
            UIPresentation.Enter(graduationStamp, 0.25f, true);
            if (newGameButton != null) newGameButton.Select();
        }
    }

    private void LateUpdate()
    {
        if (selectionArrow == null || titleArtwork == null || !titleArtwork.activeSelf)
            return;
        var events = UnityEngine.EventSystems.EventSystem.current;
        GameObject selected = events != null ? events.currentSelectedGameObject : null;
        if (selected == null || selected == lastSelection || selected.transform.parent != titleArtwork.transform)
            return;
        if (selected.transform is RectTransform rect)
        {
            selectionArrow.anchoredPosition = rect.anchoredPosition +
                Vector2.left * (rect.rect.width * 0.5f + 30f);
            lastSelection = selected;
        }
    }

    private System.Collections.IEnumerator PlayTitleShine()
    {
        yield return new WaitForSecondsRealtime(0.45f);
        if (!loadingStory) GameAudio.Cue("title_shine",0.45f);
    }

    public void ContinueGame()
    {
        if (SettingsMenu.BlocksGameplay || loadingStory || nameDialog != null || !GameSaveStore.RequestContinue()) return;
        loadingStory = true;
        SceneManager.LoadScene("Story_S");
    }

    public void OpenSettings()
    {
        if (loadingStory || nameDialog != null) return;
        SettingsMenu.OpenTitleSettings(titleFont);
    }

    public void QuitGame()
    {
        if (SettingsMenu.BlocksGameplay || loadingStory || nameDialog != null) return;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void Advance()
    {
        if (SettingsMenu.BlocksGameplay)
            return;

        if (loadingStory)
            return;

        if (nameDialog != null) return;
        ShowNameDialog();
    }

    private void ShowNameDialog()
    {
        GameUISkin skin = Resources.Load<GameUISkin>("GameUISkin");
        nameDialog = new GameObject("Player Name Dialog", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        nameDialog.transform.SetParent(transform, false);
        Canvas canvas = nameDialog.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.overrideSorting = true;
        canvas.sortingOrder = 900;
        CanvasScaler scaler = nameDialog.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform shade = NameRect("Shade", nameDialog.transform, Vector2.zero, Vector2.zero);
        shade.anchorMin = Vector2.zero;
        shade.anchorMax = Vector2.one;
        shade.gameObject.AddComponent<Image>().color = new Color(0.02f, 0.04f, 0.1f, 0.78f);
        RectTransform panel = NameRect("Name Panel", nameDialog.transform, Vector2.zero, new Vector2(960f, 620f));
        Image background = panel.gameObject.AddComponent<Image>();
        background.color = new Color32(25, 31, 46, 255);
        if (skin != null) skin.ApplyPanel(background);
        NameLabel(panel, "이름을 넣어주세요", new Vector2(0f, 185f), new Vector2(740f, 70f), 46f);
        NameLabel(panel, "게임에서 사용할 이름을 입력하세요 (최대 12자)", new Vector2(0f, 110f), new Vector2(780f, 50f), 25f);
        RectTransform inputRect = NameRect("Player Name", panel, new Vector2(0f, 5f), new Vector2(720f, 100f));
        Image inputBackground = inputRect.gameObject.AddComponent<Image>();
        inputBackground.color = new Color32(12, 22, 43, 255);
        if (skin != null && skin.choiceButton != null)
        {
            inputBackground.sprite = skin.choiceButton;
            inputBackground.type = Image.Type.Sliced;
            inputBackground.color = Color.white;
        }
        RectTransform viewport = NameRect("Viewport", inputRect, Vector2.zero, new Vector2(610f, 74f));
        viewport.gameObject.AddComponent<RectMask2D>();
        TMP_Text text = NameLabel(viewport, "", Vector2.zero, new Vector2(600f, 70f), 36f);
        text.richText = false;
        TMP_Text placeholder = NameLabel(viewport, "이름 입력", Vector2.zero, new Vector2(600f, 70f), 32f);
        placeholder.color = new Color32(165, 187, 210, 255);
        nameInput = inputRect.gameObject.AddComponent<TMP_InputField>();
        nameInput.targetGraphic = inputBackground;
        nameInput.textViewport = viewport;
        nameInput.textComponent = text;
        nameInput.placeholder = placeholder;
        nameInput.characterLimit = 12;
        nameInput.lineType = TMP_InputField.LineType.SingleLine;
        nameInput.richText = false;
        nameInput.caretColor = Color.white;
        nameInput.customCaretColor = true;
        nameInput.onValidateInput = (value, index, c) => char.IsLetterOrDigit(c) || c == ' ' || c == '-' || c == '_' ? c : '\0';
        nameConfirm = NameButton(panel, "시작하기", new Vector2(190f, -150f), skin, ConfirmName);
        nameConfirm.interactable = false;
        NameButton(panel, "취소", new Vector2(-190f, -150f), skin, CancelName);
        nameInput.onValueChanged.AddListener(value => nameConfirm.interactable = !string.IsNullOrWhiteSpace(value));
        nameInput.onSubmit.AddListener(_ => ConfirmName());
        UIPresentation.Enter(panel.gameObject);
        nameInput.Select();
        nameInput.ActivateInputField();
    }

    private static RectTransform NameRect(string label, Transform parent, Vector2 position, Vector2 size)
    {
        RectTransform rect = new GameObject(label, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private TMP_Text NameLabel(Transform parent, string value, Vector2 position, Vector2 size, float fontSize)
    {
        TMP_Text text = NameRect("Label", parent, position, size).gameObject.AddComponent<TextMeshProUGUI>();
        text.font = titleFont != null ? titleFont : TMP_Settings.defaultFontAsset;
        text.text = value;
        text.fontSize = fontSize;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.raycastTarget = false;
        return text;
    }

    private Button NameButton(Transform parent, string label, Vector2 position, GameUISkin skin, UnityEngine.Events.UnityAction action)
    {
        RectTransform rect = NameRect(label, parent, position, new Vector2(330f, 100f));
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = new Color32(50, 68, 97, 255);
        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        NameLabel(rect, label, Vector2.zero, new Vector2(280f, 70f), 32f);
        if (skin != null) skin.ApplyButton(button);
        button.onClick.AddListener(action);
        return button;
    }

    private void CancelName()
    {
        if (loadingStory) return;
        GameAudio.Cue("ui_cancel",0.4f,true);
        Destroy(nameDialog);
        nameDialog = null;
        nameInput = null;
        if (newGameButton != null) newGameButton.Select();
    }

    private void ConfirmName()
    {
        if (!loadingStory && nameInput != null && string.IsNullOrWhiteSpace(nameInput.text))
        {
            GameAudio.Cue("ui_error",0.4f,true);
            return;
        }
        if (loadingStory || SettingsMenu.BlocksGameplay || nameInput == null || string.IsNullOrWhiteSpace(nameInput.text)) return;
        GameSaveStore.NewGame(nameInput.text.Trim());
        GameAudio.Cue("ui_confirm",0.5f,true);
        loadingStory = true;
        Destroy(nameDialog);
        nameDialog = null;
        if (titleArtwork != null) titleArtwork.SetActive(false);
        UnityEngine.EventSystems.EventSystem.current?.SetSelectedGameObject(null);
        OpeningVideo.Play(() => SceneManager.LoadScene("Story_S"), titleFont);
    }
}
