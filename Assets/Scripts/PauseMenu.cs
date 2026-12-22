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

    private static readonly Color Accent = new Color(0.788f, 0.765f, 0.647f);
    private static readonly Color PanelBg = new Color(0.09f, 0.09f, 0.071f, 0.97f);
    private static readonly Color TextDim = new Color(0.498f, 0.478f, 0.376f);
    private static readonly Color TextMain = new Color(0.788f, 0.765f, 0.647f);
    private static readonly Color WarnC = new Color(0.557f, 0.29f, 0.224f);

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
        int langID = 1;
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
        _restartLabel.text = _armed == 1 ? Loc.T("CLICK AGAIN TO CONFIRM", "НАЖМИТЕ ЕЩЁ РАЗ") : Loc.T("Restart from day 1", "НАЧАТЬ С 1 ДНЯ");
        _restartLabel.color = _armed == 1 ? WarnC : PixelTheme.Text;
        _exitLabel.text = _armed == 2 ? Loc.T("CLICK AGAIN TO CONFIRM", "НАЖМИТЕ ЕЩЁ РАЗ") : Loc.T("Exit", "ВЫХОД ИЗ ИГРЫ");
        _exitLabel.color = _armed == 2 ? WarnC : PixelTheme.Text;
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
        Image dim = UiFx.Img(_root.transform, "Dim", null, PixelTheme.Back);
        dim.raycastTarget = true;
        UiFx.Stretch(dim.rectTransform);
        RectTransform panel = UiFx.Rect("Panel", _root.transform);
        UiFx.Stretch(panel);
        _panelGroup = panel.gameObject.AddComponent<CanvasGroup>();
        Label(panel, 224, 70, 60, PixelTheme.Text).text = "PAUSED";
        _sensSlider = MakeSliderRow(panel, "Sensitivity", SensMin, SensMax, _sens, out _sensValue, 339);
        _sensSlider.onValueChanged.AddListener(OnSens);
        _volSlider = MakeSliderRow(panel, "Volume", 0f, 1f, _volume, out _volumeValue, 443);
        _volSlider.onValueChanged.AddListener(OnVolume);
        TMP_Text ach;
        Button a = MakeButton(panel, 560, PixelTheme.Panel, out ach);
        ach.gameObject.AddComponent<AchButtonLabel>();
        a.onClick.AddListener(AchievementsUI.Open);
        MakeButton(panel, 652, PixelTheme.Panel, out _restartLabel).onClick.AddListener(OnRestart);
        MakeButton(panel, 744, PixelTheme.Red, out _exitLabel).onClick.AddListener(OnExit);
        TMP_Text hint = Label(panel, 875, 36, 32, PixelTheme.Dim);
        hint.text = "[Esc] back";
        hint.alignment = TextAlignmentOptions.Center;
        Image black = UiFx.Img(_root.transform, "Black", null, Color.black);
        black.raycastTarget = true;
        UiFx.Stretch(black.rectTransform);
        _blackGroup = black.gameObject.AddComponent<CanvasGroup>();
        _blackGroup.alpha = 0f;
        _blackGroup.blocksRaycasts = false;
        RefreshControls();
        UpdateLabels();
    }

    private static void Top(RectTransform rt, float x, float y, float w, float h)
    {
        UiFx.Anchor(rt, new Vector2(0.5f, 1), new Vector2(0, 1), new Vector2(x - 960, -y), new Vector2(w, h));
    }

    private TMP_Text Label(Transform parent, float y, float h, int size, Color c)
    {
        TMP_Text t = UiFx.Text(parent, "T", size, TextAlignmentOptions.MidlineLeft, c, _font);
        t.enableWordWrapping = false;
        Top(t.rectTransform, 704, y, 516, h);
        return t;
    }

    private Slider MakeSliderRow(Transform parent, string label, float min, float max, float value, out TMP_Text valueText, float y)
    {
        Label(parent, y - 2, 36, 34, PixelTheme.Dim).text = label;
        valueText = Label(parent, y - 2, 36, 34, PixelTheme.Text);
        Top(valueText.rectTransform, 1142, y - 2, 100, 36);
        RectTransform sr = UiFx.Rect("Slider", parent);
        Top(sr, 704, y + 36, 516, 44);
        Image track = UiFx.Img(sr, "Track", null, PixelTheme.Line);
        track.raycastTarget = true;
        track.rectTransform.anchorMin = new Vector2(0, 0.5f);
        track.rectTransform.anchorMax = new Vector2(1, 0.5f);
        track.rectTransform.sizeDelta = new Vector2(0, 12);
        RectTransform ha = UiFx.Rect("HandleArea", sr);
        UiFx.Stretch(ha, 14, 14, 0, 0);
        Image handle = UiFx.Img(ha, "Handle", null, PixelTheme.Text);
        handle.raycastTarget = true;
        handle.rectTransform.sizeDelta = new Vector2(28, 0);
        var s = sr.gameObject.AddComponent<Slider>();
        s.handleRect = handle.rectTransform;
        s.targetGraphic = handle;
        s.minValue = min;
        s.maxValue = max;
        s.SetValueWithoutNotify(value);
        Navigation nav = s.navigation;
        nav.mode = Navigation.Mode.None;
        s.navigation = nav;
        return s;
    }

    private Button MakeButton(Transform parent, float y, Color normal, out TMP_Text label)
    {
        RectTransform rt = UiFx.Rect("Button", parent);
        Top(rt, 704, y, 516, 72);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UiFx.Rounded(0);
        img.type = Image.Type.Sliced;
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock c = btn.colors;
        c.normalColor = normal;
        btn.colors = c;
        label = UiFx.Text(rt, "Label", 34, TextAlignmentOptions.Center, PixelTheme.Text, _font);
        label.enableAutoSizing = true;
        label.fontSizeMin = 18;
        label.fontSizeMax = 32;
        UiFx.Stretch(label.rectTransform);
        rt.gameObject.AddComponent<UiButtonFx>();
        return btn;
    }
}