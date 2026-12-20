using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class PauseMenu : MonoBehaviour
{
    [SerializeField] private GameObject _pauseMenu;
    [SerializeField] private Slider _volumeSlider;
    [SerializeField] private Slider _mouseSensitivitySlider;

    public PlayerController player;
    public static bool IsPaused;

    public enum Language { Russian, English }
    public static Language CurrentLanguage = Language.Russian;

    public GameObject IntroPanel;
    public static bool IsFirstAttemp = true;
    public QuestManager quest;
    public bool activeLocal;

    private const string VolumeKey = "Volume";
    private const string SensitivityKey = "MouseSensitivity";
    private const string LanguageKey = "Language";
    private const float SensMin = 0.05f;
    private const float SensMax = 2f;

    private static readonly Color Accent = new Color(0.48f, 0.84f, 0.76f);
    private static readonly Color PanelBg = new Color(0.035f, 0.045f, 0.075f, 0.985f);
    private static readonly Color TextDim = new Color(0.57f, 0.61f, 0.65f);
    private static readonly Color TextMain = new Color(0.88f, 0.87f, 0.79f);
    private static readonly Color WarnC = new Color(0.89f, 0.48f, 0.45f);

    private float _volume;
    private float _sens;
    private bool _built;
    private bool _open;
    private bool _busy;
    private int _armed;
    private int _lastVolStep = -1;
    private int _lastSensStep = -1;
    private GameObject _root;
    private CanvasGroup _rootGroup;
    private CanvasGroup _panelGroup;
    private CanvasGroup _blackGroup;
    private TMP_Text _restartLabel;
    private TMP_Text _exitLabel;
    private TMP_Text _volumeValue;
    private TMP_Text _sensValue;
    private Slider _volSlider;
    private Slider _sensSlider;
    private TMP_FontAsset _font;
    private Coroutine _armCo;
    private Coroutine _closeCo;

    private void Awake()
    {
        IsPaused = false;
        if (_pauseMenu != null) _pauseMenu.SetActive(false);
        LoadData();
        if (!IsFirstAttemp)
        {
            if (IntroPanel != null) IntroPanel.SetActive(true);
        }
        else
        {
            Cursor.lockState = CursorLockMode.Confined;
            Cursor.visible = true;
            IsFirstAttemp = false;
        }
        CurrentLanguage = Language.English;
    }

    private void Start()
    {
        CurrentLanguage = Language.English;
    }

    private void OnDestroy()
    {
        if (_root != null) Destroy(_root);
        IsPaused = false;
    }

    public void ChangeLocale(int id)
    {
        if (activeLocal) return;
        CurrentLanguage = id == 0 ? Language.Russian : Language.English;
        StartCoroutine(SetLocale(id));
    }

    private IEnumerator SetLocale(int id)
    {
        activeLocal = true;
        yield return LocalizationSettings.InitializationOperation;
        LocalizationSettings.SelectedLocale = LocalizationSettings.AvailableLocales.Locales[id];
        activeLocal = false;
    }

    public void ToggleLanguage()
    {
        CurrentLanguage = CurrentLanguage == Language.English ? Language.Russian : Language.English;
        int langID = (int)CurrentLanguage;
        PlayerPrefs.SetInt(LanguageKey, langID);
        PlayerPrefs.Save();
        StartCoroutine(SetLocale(langID));
        if (quest != null) quest.UpdateUI();
    }

    private void LoadData()
    {
        _volume = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey, 0.5f));
        _sens = Mathf.Clamp(PlayerPrefs.GetFloat(SensitivityKey, 0.5f), SensMin, SensMax);
        int langID = PlayerPrefs.GetInt(LanguageKey, 0);
        CurrentLanguage = (Language)langID;
        StartCoroutine(SetLocale(langID));
        AudioListener.volume = _volume;
        ApplySens();
    }

    private void SaveData()
    {
        PlayerPrefs.SetFloat(VolumeKey, _volume);
        PlayerPrefs.SetFloat(SensitivityKey, _sens);
        PlayerPrefs.Save();
    }

    private void ApplySens()
    {
        if (player == null) return;
        player.lookSpeedX = _sens;
        player.lookSpeedY = _sens;
    }

    public void ChangeVolume()
    {
        if (_volumeSlider == null) return;
        _volume = _volumeSlider.value;
        AudioListener.volume = _volume;
    }

    public void ChangeMouseSensitivity()
    {
        if (_mouseSensitivitySlider == null) return;
        _sens = Mathf.Clamp(_mouseSensitivitySlider.value, SensMin, SensMax);
        ApplySens();
    }

    public void ClosePauseMenu()
    {
        Close();
    }

    private void Update()
    {
        bool blocked = Ending.IsEnding || IntroText.isIntro || (player != null && player.IsDialogue) || TutorialUI.IsActive || CameraTranzition.InPC || _busy;
        if (blocked)
        {
            if (_open && !_busy) CloseImmediate();
            return;
        }
        if (AchievementsUI.IsOpen) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (_open) Close();
            else Open();
        }
    }

    private void Open()
    {
        if (!_built) Build();
        if (_closeCo != null) StopCoroutine(_closeCo);
        _open = true;
        IsPaused = true;
        Time.timeScale = 0f;
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;
        _root.SetActive(true);
        _rootGroup.interactable = true;
        _rootGroup.blocksRaycasts = true;
        RefreshControls();
        _armed = 0;
        UpdateLabels();
        StartCoroutine(UiFx.Fade(_rootGroup, 0f, 1f, 0.18f));
        StartCoroutine(UiFx.Appear(_panelGroup, 0f, 0.3f));
    }

    private void Close()
    {
        if (!_open) return;
        _open = false;
        IsPaused = false;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        SaveData();
        _rootGroup.interactable = false;
        _rootGroup.blocksRaycasts = false;
        _closeCo = StartCoroutine(CloseRoutine());
    }

    private void CloseImmediate()
    {
        _open = false;
        IsPaused = false;
        Time.timeScale = 1f;
        if (_root != null) _root.SetActive(false);
    }

    private IEnumerator CloseRoutine()
    {
        yield return UiFx.Fade(_rootGroup, 1f, 0f, 0.14f);
        if (!_open) _root.SetActive(false);
    }

    private void RefreshControls()
    {
        _volSlider.SetValueWithoutNotify(_volume);
        _sensSlider.SetValueWithoutNotify(_sens);
        _volumeValue.text = Mathf.RoundToInt(_volume * 100f) + "%";
        _sensValue.text = Mathf.RoundToInt(Mathf.InverseLerp(SensMin, SensMax, _sens) * 100f) + "%";
        _lastVolStep = Mathf.RoundToInt(_volume * 20f);
        _lastSensStep = Mathf.RoundToInt(Mathf.InverseLerp(SensMin, SensMax, _sens) * 20f);
    }

    private void OnVolume(float v)
    {
        _volume = v;
        AudioListener.volume = v;
        _volumeValue.text = Mathf.RoundToInt(v * 100f) + "%";
        int step = Mathf.RoundToInt(v * 20f);
        if (step != _lastVolStep)
        {
            _lastVolStep = step;
        }
    }

    private void OnSens(float v)
    {
        _sens = v;
        ApplySens();
        float n = Mathf.InverseLerp(SensMin, SensMax, v);
        _sensValue.text = Mathf.RoundToInt(n * 100f) + "%";
        int step = Mathf.RoundToInt(n * 20f);
        if (step != _lastSensStep)
        {
            _lastSensStep = step;
        }
    }

    private void OnRestart()
    {
        if (_busy) return;
        if (_armed != 1)
        {
            Arm(1);
            return;
        }
        StartCoroutine(LeaveRoutine(true));
    }

    private void OnExit()
    {
        if (_busy) return;
        if (_armed != 2)
        {
            Arm(2);
            return;
        }
        StartCoroutine(LeaveRoutine(false));
    }

    private void Arm(int which)
    {
        _armed = which;
        if (_armCo != null) StopCoroutine(_armCo);
        UpdateLabels();
        _armCo = StartCoroutine(DisarmRoutine());
    }

    private IEnumerator DisarmRoutine()
    {
        yield return new WaitForSecondsRealtime(2.5f);
        _armed = 0;
        UpdateLabels();
        _armCo = null;
    }

    private void UpdateLabels()
    {
        _restartLabel.text = _armed == 1 ? Loc.T("CLICK AGAIN TO CONFIRM", "НАЖМИТЕ ЕЩЁ РАЗ") : Loc.T("RESTART FROM DAY 1", "НАЧАТЬ С 1 ДНЯ");
        _restartLabel.color = _armed == 1 ? WarnC : Color.white;
        _exitLabel.text = _armed == 2 ? Loc.T("CLICK AGAIN TO CONFIRM", "НАЖМИТЕ ЕЩЁ РАЗ") : Loc.T("EXIT GAME", "ВЫХОД ИЗ ИГРЫ");
        _exitLabel.color = _armed == 2 ? WarnC : Color.white;
    }

    private IEnumerator LeaveRoutine(bool restart)
    {
        _busy = true;
        _blackGroup.blocksRaycasts = true;
        yield return UiFx.Fade(_blackGroup, 0f, 1f, 0.45f);
        SaveData();
        if (restart)
        {
            GameState.ResetRun();
            DBdata.CurrentSessionResults.Clear();
            Ending.IsEnding = false;
            Time.timeScale = 1f;
            IsPaused = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
        else
        {
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }
    }

    private void Build()
    {
        _built = true;
        _font = DayUI.Instance != null ? DayUI.Instance.Font : null;

        _root = new GameObject("PauseCanvas");
        var canvas = _root.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = _root.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        _root.AddComponent<GraphicRaycaster>();
        _rootGroup = _root.AddComponent<CanvasGroup>();
        RectTransform rootRt = (RectTransform)_root.transform;

        Image dim = UiFx.Img(rootRt, "Dim", null, new Color(0.02f, 0.02f, 0.03f, 0.78f));
        dim.raycastTarget = true;
        UiFx.Stretch(dim.rectTransform);
        Image vig = UiFx.Img(rootRt, "Vignette", UiFx.Vignette(), new Color(0f, 0f, 0f, 0.55f));
        UiFx.Stretch(vig.rectTransform);

        RectTransform panel = UiFx.Rect("Panel", rootRt);
        Vector2 mid = new Vector2(0.5f, 0.5f);
        UiFx.Anchor(panel, mid, mid, Vector2.zero, new Vector2(600f, 0f));
       // UiFx.Card(panel, PanelBg, 24);
        _panelGroup = panel.gameObject.AddComponent<CanvasGroup>();

        var v = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(44, 44, 34, 30);
        v.spacing = 18f;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = panel.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text title = UiFx.Text(panel, "Title", 56, TextAlignmentOptions.Center, Color.white, _font);
        title.text = Loc.T("PAUSED", "ПАУЗА");
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 10f;
        title.enableWordWrapping = false;
        UiFx.Layout(title.gameObject, minH: 76f, prefH: 76f);

        Image line = UiFx.Img(panel, "Line", null, new Color(Accent.r, Accent.g, Accent.b, 0.55f));
        UiFx.Layout(line.gameObject, minH: 3f, prefH: 3f);

        _sensSlider = MakeSliderRow(panel, Loc.T("MOUSE SENSITIVITY", "ЧУВСТВИТЕЛЬНОСТЬ МЫШИ"), SensMin, SensMax, _sens, out _sensValue);
        _sensSlider.onValueChanged.AddListener(OnSens);
        _volSlider = MakeSliderRow(panel, Loc.T("VOLUME", "ГРОМКОСТЬ"), 0f, 1f, _volume, out _volumeValue);
        _volSlider.onValueChanged.AddListener(OnVolume);

        Image div = UiFx.Img(panel, "Divider", null, new Color(1f, 1f, 1f, 0.08f));
        UiFx.Layout(div.gameObject, minH: 2f, prefH: 2f);

        TMP_Text achLabel;
        Button ach = MakeButton(panel, new Color(0.16f, 0.15f, 0.15f, 1f), new Color(0.28f, 0.34f, 0.37f, 1f), out achLabel);
        achLabel.gameObject.AddComponent<AchButtonLabel>();
        ach.onClick.AddListener(AchievementsUI.Open);
        Button restart = MakeButton(panel, new Color(0.16f, 0.15f, 0.15f, 1f), new Color(0.28f, 0.34f, 0.37f, 1f), out _restartLabel);
        restart.onClick.AddListener(OnRestart);
        Button exit = MakeButton(panel, new Color(0.30f, 0.12f, 0.12f, 1f), new Color(0.55f, 0.18f, 0.18f, 1f), out _exitLabel);
        exit.onClick.AddListener(OnExit);

        TMP_Text hint = UiFx.Text(panel, "Hint", 18, TextAlignmentOptions.Center, TextDim, _font);
        hint.text = Loc.T("[Esc] resume", "[Esc] продолжить");
        hint.characterSpacing = 2f;
        UiFx.Layout(hint.gameObject, minH: 26f, prefH: 26f);

        Image black = UiFx.Img(rootRt, "Black", null, Color.black);
        black.raycastTarget = true;
        UiFx.Stretch(black.rectTransform);
        _blackGroup = black.gameObject.AddComponent<CanvasGroup>();
        _blackGroup.alpha = 0f;
        _blackGroup.blocksRaycasts = false;
        _blackGroup.interactable = false;

        RefreshControls();
        UpdateLabels();
    }

    private Slider MakeSliderRow(Transform parent, string label, float min, float max, float value, out TMP_Text valueText)
    {
        RectTransform head = UiFx.Rect("Head", parent);
        var h = head.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        UiFx.Layout(head.gameObject, minH: 30f, prefH: 30f);

        TMP_Text l = UiFx.Text(head, "Label", 21, TextAlignmentOptions.MidlineLeft, TextDim, _font);
        l.text = label;
        l.characterSpacing = 3f;
        l.enableWordWrapping = false;
        l.enableAutoSizing = true;
        l.fontSizeMin = 12f;
        l.fontSizeMax = 21f;
        UiFx.Layout(l.gameObject, flexW: 1f);

        valueText = UiFx.Text(head, "Value", 26, TextAlignmentOptions.MidlineRight, Color.white, _font);
        valueText.fontStyle = FontStyles.Bold;
        valueText.enableWordWrapping = false;
        UiFx.Layout(valueText.gameObject, 90f, 30f, 90f, 30f);

        RectTransform sr = UiFx.Rect("Slider", parent);
        UiFx.Layout(sr.gameObject, minH: 36f, prefH: 36f);

        Image track = UiFx.Img(sr, "Track", UiFx.Rounded(3), new Color(1f, 1f, 1f, 0.10f), true);
        track.raycastTarget = true;
        RectTransform tr = track.rectTransform;
        tr.anchorMin = new Vector2(0f, 0.5f);
        tr.anchorMax = new Vector2(1f, 0.5f);
        tr.offsetMin = new Vector2(14f, -6f);
        tr.offsetMax = new Vector2(-14f, 6f);

        RectTransform fa = UiFx.Rect("FillArea", sr);
        fa.anchorMin = new Vector2(0f, 0.5f);
        fa.anchorMax = new Vector2(1f, 0.5f);
        fa.offsetMin = new Vector2(14f, -6f);
        fa.offsetMax = new Vector2(-14f, 6f);
        Image fill = UiFx.Img(fa, "Fill", UiFx.Rounded(3), Accent, true);
        fill.rectTransform.anchorMin = Vector2.zero;
        fill.rectTransform.anchorMax = new Vector2(0.5f, 1f);
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;

        RectTransform ha = UiFx.Rect("HandleArea", sr);
        UiFx.Stretch(ha, 14f, 14f, 0f, 0f);
        Image handle = UiFx.Img(ha, "Handle", UiFx.Circle(), Color.white);
        handle.raycastTarget = true;
        handle.rectTransform.sizeDelta = new Vector2(26f, 26f);

        var s = sr.gameObject.AddComponent<Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.direction = Slider.Direction.LeftToRight;
        s.minValue = min;
        s.maxValue = max;
        s.SetValueWithoutNotify(value);
        Navigation nav = s.navigation;
        nav.mode = Navigation.Mode.None;
        s.navigation = nav;
        ColorBlock cb = s.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = Color.white;
        cb.pressedColor = Accent;
        cb.selectedColor = Color.white;
        s.colors = cb;
        return s;
    }

    private Button MakeButton(Transform parent, Color normal, Color hover, out TMP_Text label)
    {
        RectTransform rt = UiFx.Rect("Button", parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UiFx.Rounded(16);
        img.type = Image.Type.Sliced;
        img.color = Color.white;

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock c = btn.colors;
        c.normalColor = normal;
        c.highlightedColor = hover;
        c.pressedColor = Color.Lerp(normal, Color.black, 0.3f);
        c.selectedColor = normal;
        c.disabledColor = new Color(0.1f, 0.1f, 0.1f, 0.6f);
        btn.colors = c;
        UiFx.Layout(rt.gameObject, minH: 64f, prefH: 64f);

        label = UiFx.Text(rt, "Label", 26, TextAlignmentOptions.Center, Color.white, _font);
        label.fontStyle = FontStyles.Bold;
        label.characterSpacing = 4f;
        label.enableWordWrapping = false;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = 26f;
        label.margin = new Vector4(12f, 0f, 12f, 0f);
        UiFx.Stretch(label.rectTransform);

        rt.gameObject.AddComponent<UiButtonFx>();
        return btn;
    }
}