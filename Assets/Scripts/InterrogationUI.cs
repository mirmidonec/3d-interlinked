using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Интерфейс допроса: биометрия (глаз, пульс с ЭКГ, зрачок, задержка), диалоговое окно,
/// карточки вопросов (клавиши 1/2/3) и панель вердикта.
/// Строится кодом. Вешать вручную НЕ нужно: DialogueSystem сам добавит компонент в Awake
/// и вызовет Bind(), который подменит ссылки на старые панели новыми.
/// Диалог и вопросы занимают левую часть экрана, биометрия справа: они не пересекаются.
/// </summary>
public class InterrogationUI : MonoBehaviour
{
    public const int Detective = 0;
    public const int Suspect = 1;

    [Header("Look")]
    [Tooltip("Если пусто, берётся шрифт DayUI. Нужна кириллица.")]
    [SerializeField] private TMP_FontAsset font;
    [Tooltip("Рисовать свой глаз. Выключи, чтобы оставить глаз из сцены.")]
    [SerializeField] private bool buildOwnEye = true;

    // Пороги: ниже warn = норма, между warn и alarm = повышен, выше alarm = критично.
    private const float PulseNormal = 75f, PulseWarn = 95f, PulseAlarm = 120f;
    private const float PupilNormal = 0.55f, PupilWarn = 0.55f, PupilAlarm = 0.70f;
    private const float DelayWarn = 2f, DelayAlarm = 3f, DelayMax = 5f;

    private static readonly Color Cyan = new Color(0.25f, 0.85f, 1f);
    private static readonly Color Orange = new Color(1f, 0.55f, 0.35f);
    private static readonly Color Green = new Color(0.49f, 0.99f, 0.60f);
    private static readonly Color Red = new Color(1f, 0.42f, 0.42f);
    private static readonly Color Amber = new Color(1f, 0.78f, 0.34f);
    private static readonly Color PanelBg = new Color(0.03f, 0.05f, 0.08f, 0.90f);
    private static readonly Color TextMain = new Color(0.90f, 0.93f, 0.96f);
    private static readonly Color TextDim = new Color(0.55f, 0.60f, 0.67f);
    private static readonly Color CardBg = new Color(1f, 1f, 1f, 0.045f);

    private DialogueSystem _ds;
    private bool _bound;
    private GameObject _canvasGo;
    private RectTransform _canvasRt;

    private RectTransform _bio, _dialogue, _questions, _final;

    // диалог
    private TMP_Text _dialogueText, _speakerText, _waitHint;
    private Image _speakerPill, _stripe;
    private bool _waiting;
    private int _speaker = -2;

    // вопросы и вердикт
    private Button[] _qButtons;
    private Button _replicantBtn, _humanBtn, _tapeBtn;
    private TMP_Text _summary;

    // биометрия
    private EyeBehaviour _eye;
    private Image _irisImg, _liveDot, _heart, _ripple, _vignette, _stateBg;
    private RectTransform _ring1, _ring2;
    private EcgGraphic _ecg;
    private TMP_Text _stateText;
    private Metric _mPulse, _mPupil, _mDelay;

    private float _pulse = 75f, _pupil = 0.55f, _delay;
    private float _shownPulse = 75f, _shownPupil = 0.55f, _shownDelay;
    private bool _statsInit;
    private float _prevPhase;
    private float _beatT = 9f;

    private class Gauge
    {
        public RectTransform fill;
        public Image fillImg;
        public RectTransform needle;
        public Image needleImg;
    }

    private class Metric
    {
        public RectTransform card;
        public Image cardBg, statusBg;
        public TMP_Text value, delta, status;
        public Gauge gauge;
        public string lastValue, lastDelta, lastStatus;
    }

    // ===================================================================
    // Подключение к DialogueSystem
    // ===================================================================

    public void Bind(DialogueSystem ds)
    {
        if (_bound) return;
        _bound = true;
        _ds = ds;

        if (font == null && DayUI.Instance != null) font = DayUI.Instance.Font;

        HideOldUi(ds);
        CreateCanvas();
        BuildVignette();
        BuildBio();
        BuildDialogue();
        BuildQuestions();
        BuildFinal();

        ds.dialogueText = _dialogueText;
        ds.QuestionPanel = _questions.gameObject;
        ds.AnswerPanel = _dialogue.gameObject;
        ds.statsPanel = _bio.gameObject;
        ds.FinalChoicePanel = _final.gameObject;
        ds.questionButtons = _qButtons;
        ds.replicantButton = _replicantBtn;
        ds.humanButton = _humanBtn;
        ds.tapeButton = _tapeBtn;
        ds.finalStatsText = _summary;
        if (_eye != null) ds.eyeBehaviour = _eye;

        _dialogue.gameObject.SetActive(false);
        _final.gameObject.SetActive(false);
        _canvasGo.SetActive(isActiveAndEnabled);
    }

    private void OnEnable()
    {
        if (_canvasGo != null) _canvasGo.SetActive(true);
    }

    private void OnDisable()
    {
        if (_canvasGo != null) _canvasGo.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_canvasGo != null) Destroy(_canvasGo);
    }

    private void Off(GameObject g)
    {
        // Не выключаем объект, на котором сидим сами, и его родителей.
        if (g == null || g == gameObject || transform.IsChildOf(g.transform)) return;
        g.SetActive(false);
    }

    private void Off(Component c)
    {
        if (c != null) Off(c.gameObject);
    }

    private void HideOldUi(DialogueSystem d)
    {
        Off(d.QuestionPanel);
        Off(d.AnswerPanel);
        Off(d.statsPanel);
        Off(d.FinalChoicePanel);
        Off(d.dialogueText);
        Off(d.pulseText);
        Off(d.pupilText);
        Off(d.delayText);
        Off(d.finalStatsText);
        Off(d.replicantButton);
        Off(d.humanButton);
        Off(d.tapeButton);
        if (d.questionButtons != null)
            foreach (Button b in d.questionButtons) Off(b);

        if (buildOwnEye && d.eyeBehaviour != null) d.eyeBehaviour.HideVisuals();
    }

    // ===================================================================
    // Публичное API для DialogueSystem
    // ===================================================================

    public void SetStats(float pulse, float pupil, float delay)
    {
        _pulse = pulse;
        _pupil = pupil;
        _delay = delay;
        if (!_statsInit)
        {
            _statsInit = true;
            _shownPulse = pulse;
            _shownPupil = pupil;
            _shownDelay = delay;
        }
    }

    /// <summary>0 = детектив, 1 = подозреваемый, любое другое = системная строка.</summary>
    public void SetSpeaker(int who)
    {
        if (!_bound || who == _speaker) return;
        _speaker = who;

        Color c;
        string label;
        if (who == Detective) { c = Cyan; label = Loc.T("DETECTIVE", "ДЕТЕКТИВ"); }
        else if (who == Suspect) { c = Orange; label = Loc.T("SUSPECT", "ПОДОЗРЕВАЕМЫЙ"); }
        else { c = TextDim; label = Loc.T("INTERROGATION", "ДОПРОС"); }

        _speakerText.text = label;
        _speakerText.color = c;
        _speakerPill.color = new Color(c.r, c.g, c.b, 0.18f);
        _stripe.color = c;

        if (isActiveAndEnabled && _dialogue.gameObject.activeInHierarchy)
            StartCoroutine(UiFx.Punch(_speakerPill.transform, 0.10f, 0.25f));
    }

    public void SetWaiting(bool waiting)
    {
        _waiting = waiting;
    }

    public void SetSummary(float avgPulse, float maxPulse, float avgPupil, float maxPupil, float avgDelay, float maxDelay)
    {
        string pu = Loc.T("bpm", "уд/мин");
        string sec = Loc.T("s", "с");

        string pulseAvg = Hot(avgPulse, PulseWarn, PulseAlarm, avgPulse.ToString("F0") + " " + pu);
        string pulseMax = Hot(maxPulse, PulseWarn, PulseAlarm, maxPulse.ToString("F0"));
        string pupilAvg = Hot(avgPupil, PupilWarn, PupilAlarm, avgPupil.ToString("F2"));
        string pupilMax = Hot(maxPupil, PupilWarn, PupilAlarm, maxPupil.ToString("F2"));
        string delayAvg = Hot(avgDelay, DelayWarn, DelayAlarm, avgDelay.ToString("F2") + " " + sec);
        string delayMax = Hot(maxDelay, DelayWarn, DelayAlarm, maxDelay.ToString("F2"));

        var sb = new StringBuilder();
        sb.AppendLine("<color=#7F8A96>" + Loc.T("INTERROGATION DATA", "ДАННЫЕ ДОПРОСА")
            + "<pos=52%>" + Loc.T("AVERAGE", "СРЕДНЕЕ") + "<pos=78%>" + Loc.T("MAX", "МАКС") + "</color>");
        sb.AppendLine(Loc.T("Pulse", "Пульс") + "<pos=52%>" + pulseAvg + "<pos=78%>" + pulseMax);
        sb.AppendLine(Loc.T("Pupil", "Зрачок") + "<pos=52%>" + pupilAvg + "<pos=78%>" + pupilMax);
        sb.Append(Loc.T("Delay", "Задержка") + "<pos=52%>" + delayAvg + "<pos=78%>" + delayMax);
        _summary.text = sb.ToString();
    }

    private string Hot(float v, float warn, float alarm, string text)
    {
        string col = v >= alarm ? "#FF6B6B" : (v >= warn ? "#FFC857" : "#7CFC9A");
        return $"<color={col}>{text}</color>";
    }

    // ===================================================================
    // Update
    // ===================================================================

    private static int Level(float v, float warn, float alarm)
    {
        return v >= alarm ? 2 : (v >= warn ? 1 : 0);
    }

    private static Color LevelColor(int level)
    {
        return level == 2 ? Red : (level == 1 ? Amber : Green);
    }

    private void Update()
    {
        if (!_bound) return;
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;

        // горячие клавиши 1/2/3
        if (_questions.gameObject.activeInHierarchy && _qButtons != null)
        {
            for (int i = 0; i < _qButtons.Length && i < 3; i++)
            {
                if ((Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) && _qButtons[i].interactable)
                    _qButtons[i].onClick.Invoke();
            }
        }

        if (_waitHint != null)
            _waitHint.alpha = _waiting ? 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * 5f)) : 0f;

        if (!_bio.gameObject.activeInHierarchy)
        {
            if (_vignette != null) _vignette.color = new Color(1f, 0.1f, 0.1f, 0f);
            return;
        }

        float k = 1f - Mathf.Exp(-7f * dt);
        _shownPulse = Mathf.Lerp(_shownPulse, _pulse, k);
        _shownPupil = Mathf.Lerp(_shownPupil, _pupil, k);
        _shownDelay = Mathf.Lerp(_shownDelay, _delay, k);

        int lvPulse = Level(_shownPulse, PulseWarn, PulseAlarm);
        int lvPupil = Level(_shownPupil, PupilWarn, PupilAlarm);
        int lvDelay = Level(_shownDelay, DelayWarn, DelayAlarm);

        float pulseStress = Mathf.InverseLerp(PulseNormal + 10f, PulseAlarm + 10f, _shownPulse);
        float pupilStress = Mathf.InverseLerp(PupilNormal, 0.80f, _shownPupil);
        float delayStress = Mathf.InverseLerp(1.5f, 3.5f, _shownDelay);
        float stress = Mathf.Max(pulseStress, Mathf.Max(pupilStress, delayStress));

        // ----- пульс: сердце бьётся в такт ЭКГ -----
        float ph = _ecg.Phase;
        if (_prevPhase < 0.245f && ph >= 0.245f) _beatT = 0f;
        _prevPhase = ph;
        _beatT += dt;

        float beat = Mathf.Exp(-Mathf.Pow((ph - 0.27f) / 0.07f, 2f));
        _heart.transform.localScale = Vector3.one * (1f + 0.45f * beat);
        _heart.color = Color.Lerp(new Color(1f, 0.35f, 0.4f), Red, pulseStress);

        float rk = Mathf.Clamp01(_beatT / 0.6f);
        _ripple.transform.localScale = Vector3.one * (1f + 1.2f * UiFx.EaseOutCubic(rk));   // небольшое кольцо, не заходит на подпись
        _ripple.color = new Color(Red.r, Red.g, Red.b, (1f - rk) * 0.55f);

        int bpm = Mathf.RoundToInt(_shownPulse);
        float dP = _shownPulse - PulseNormal;
        SetMetric(_mPulse, lvPulse,
            bpm + "<size=42%> " + Loc.T("BPM", "УД/МИН") + "</size>",
            Signed(dP, "F0") + " " + Loc.T("vs normal", "от нормы"), dP, 8f, t);
        _mPulse.value.transform.localScale = Vector3.one * (1f + 0.07f * beat + (lvPulse == 2 ? 0.05f * Mathf.Sin(t * 22f) : 0f));

        _ecg.bpm = _shownPulse;
        _ecg.color = Color.Lerp(Cyan, Red, pulseStress);
        _ecg.irregularity = Mathf.Clamp01(pulseStress * 0.9f);
        _ecg.amplitude = 0.36f + 0.10f * pulseStress;

        // ----- зрачок -----
        float dU = _shownPupil - PupilNormal;
        SetMetric(_mPupil, lvPupil,
            _shownPupil.ToString("F2"),
            Signed(dU, "F2") + " " + Loc.T("vs normal", "от нормы"), dU, 0.08f, t);
        SetGauge(_mPupil.gauge, _shownPupil, lvPupil);

        // ----- задержка -----
        SetMetric(_mDelay, lvDelay,
            _shownDelay.ToString("F2") + "<size=42%> " + Loc.T("s", "с") + "</size>",
            Loc.T("alert from ", "тревога от ") + DelayAlarm.ToString("F0") + " " + Loc.T("s", "с"), 0f, 99f, t);
        SetGauge(_mDelay.gauge, _shownDelay / DelayMax, lvDelay);

        // ----- общее состояние и глаз -----
        string stateWord;
        Color stateColor;
        if (stress < 0.30f) { stateWord = Loc.T("CALM", "СПОКОЕН"); stateColor = Green; }
        else if (stress < 0.65f) { stateWord = Loc.T("NERVOUS", "НЕРВНИЧАЕТ"); stateColor = Amber; }
        else { stateWord = Loc.T("PANIC", "ПАНИКА"); stateColor = Red; }
        string stateStr = Loc.T("SUBJECT: ", "СОСТОЯНИЕ: ") + stateWord;
        if (_stateText.text != stateStr) _stateText.text = stateStr;
        _stateText.color = stateColor;
        _stateBg.color = new Color(stateColor.r, stateColor.g, stateColor.b, 0.14f + (stress > 0.65f ? 0.08f * Mathf.Sin(t * 8f) : 0f));

        if (_irisImg != null)
            _irisImg.color = Color.Lerp(new Color(0.20f, 0.70f, 0.90f), new Color(0.95f, 0.25f, 0.25f), stress);
        if (_ring1 != null) _ring1.localRotation = Quaternion.Euler(0f, 0f, -t * (14f + 40f * stress));
        if (_ring2 != null) _ring2.localRotation = Quaternion.Euler(0f, 0f, t * 9f);

        _liveDot.color = new Color(Red.r, Red.g, Red.b, 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * 4f)));

        bool anyAlarm = _pulse > PulseAlarm || _pupil > PupilAlarm || _delay > DelayAlarm;
        float vTarget = anyAlarm ? 0.10f + 0.06f * Mathf.Sin(t * 5f) : 0f;
        Color vc = _vignette.color;
        vc.a = Mathf.Lerp(vc.a, vTarget, 1f - Mathf.Exp(-4f * dt));
        _vignette.color = vc;
    }

    private static string Signed(float v, string fmt)
    {
        return (v >= 0f ? "+" : "") + v.ToString(fmt);
    }

    private void SetMetric(Metric m, int level, string valueText, string deltaText, float delta, float deltaWarn, float t)
    {
        Color c = LevelColor(level);

        string word = level == 2 ? Loc.T("CRITICAL", "КРИТИЧНО")
                    : (level == 1 ? Loc.T("ELEVATED", "ПОВЫШЕН") : Loc.T("NORMAL", "НОРМА"));
        if (m.lastStatus != word) { m.lastStatus = word; m.status.text = word; }
        m.status.color = c;
        m.statusBg.color = new Color(c.r, c.g, c.b, 0.16f);

        if (m.lastValue != valueText) { m.lastValue = valueText; m.value.text = valueText; }
        m.value.color = Color.Lerp(Color.white, c, level == 0 ? 0f : (level == 1 ? 0.55f : 1f));

        if (m.lastDelta != deltaText) { m.lastDelta = deltaText; m.delta.text = deltaText; }
        Color dc = Mathf.Abs(delta) < deltaWarn ? TextDim : (delta > 0f ? Amber : Cyan);
        if (level == 2 && deltaWarn < 90f) dc = Red;
        m.delta.color = dc;

        m.cardBg.color = level == 2
            ? new Color(Red.r, Red.g, Red.b, 0.07f + 0.06f * (0.5f + 0.5f * Mathf.Sin(t * 8f)))
            : CardBg;
    }

    private void SetGauge(Gauge g, float value01, int level)
    {
        value01 = Mathf.Clamp01(value01);
        Color c = LevelColor(level);

        g.fill.anchorMax = new Vector2(Mathf.Max(0.02f, value01), 0.78f);
        g.fillImg.color = new Color(c.r, c.g, c.b, 0.85f);

        g.needle.anchorMin = new Vector2(value01, 0f);
        g.needle.anchorMax = new Vector2(value01, 1f);
        g.needle.anchoredPosition = Vector2.zero;
        g.needleImg.color = Color.white;
    }

    // ===================================================================
    // Построение
    // ===================================================================

    private void CreateCanvas()
    {
        _canvasGo = new GameObject("InterrogationCanvas");
        var canvas = _canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;

        var scaler = _canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        _canvasGo.AddComponent<GraphicRaycaster>();
        _canvasRt = (RectTransform)_canvasGo.transform;
    }

    private void BuildVignette()
    {
        _vignette = UiFx.Img(_canvasRt, "AlarmVignette", UiFx.Vignette(), new Color(1f, 0.1f, 0.1f, 0f));
        UiFx.Stretch(_vignette.rectTransform);
    }

    private RectTransform Row(Transform parent, float height)
    {
        RectTransform rt = UiFx.Rect("Row", parent);
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 10f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        UiFx.Layout(rt.gameObject, minH: height, prefH: height);
        return rt;
    }

    private void BuildBio()
    {
        _bio = UiFx.Rect("Biometrics", _canvasRt);
        UiFx.Anchor(_bio, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(500f, 0f));
        UiFx.Panel(_bio, PanelBg, 22);

        var v = _bio.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(22, 22, 18, 20);
        v.spacing = 10f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = _bio.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // заголовок
        RectTransform head = Row(_bio, 28f);
        _liveDot = UiFx.Img(head, "Dot", UiFx.Circle(), Red);
        UiFx.Layout(_liveDot.gameObject, 14f, 14f, 14f, 14f);
        TMP_Text title = UiFx.Text(head, "Title", 22, TextAlignmentOptions.MidlineLeft, Cyan, font);
        title.text = "PUPIL-READER";
        title.characterSpacing = 4f;
        UiFx.Layout(title.gameObject, flexW: 1f);
        TMP_Text live = UiFx.Text(head, "Live", 20, TextAlignmentOptions.MidlineRight, TextDim, font);
        live.text = Loc.T("LIVE", "ЭФИР");
        UiFx.Layout(live.gameObject, minW: 70f, prefW: 70f);

        // глаз
        RectTransform eyeHolder = UiFx.Rect("Eye", _bio);
        UiFx.Layout(eyeHolder.gameObject, minH: 214f, prefH: 214f);   // с запасом под внешнее кольцо (200 px)
        if (buildOwnEye) BuildEye(eyeHolder);

        // общее состояние подозреваемого
        RectTransform chip = UiFx.Rect("State", _bio);
        _stateBg = UiFx.Panel(chip, new Color(1f, 1f, 1f, 0.1f), 14);
        UiFx.Layout(chip.gameObject, minH: 34f, prefH: 34f);
        _stateText = UiFx.Text(chip, "Text", 20, TextAlignmentOptions.Center, Green, font);
        _stateText.fontStyle = FontStyles.Bold;
        _stateText.characterSpacing = 3f;
        UiFx.Stretch(_stateText.rectTransform);

        // ---- ПУЛЬС ----
        _mPulse = MakeMetric(Loc.T("PULSE", "ПУЛЬС"), true);
        RectTransform ecgRt = UiFx.Rect("Ecg", _mPulse.card);
        _ecg = ecgRt.gameObject.AddComponent<EcgGraphic>();
        _ecg.color = Cyan;
        UiFx.Layout(ecgRt.gameObject, minH: 74f, prefH: 74f);

        // ---- ЗРАЧОК ----
        _mPupil = MakeMetric(Loc.T("PUPIL", "ЗРАЧОК"), false);
        _mPupil.gauge = MakeZoneGauge(_mPupil.card, PupilWarn, PupilAlarm);
        MakeZoneLabels(_mPupil.card, PupilWarn, PupilAlarm);

        // ---- ЗАДЕРЖКА ----
        _mDelay = MakeMetric(Loc.T("RESPONSE DELAY", "ЗАДЕРЖКА ОТВЕТА"), false);
        _mDelay.gauge = MakeZoneGauge(_mDelay.card, DelayWarn / DelayMax, DelayAlarm / DelayMax);
        MakeZoneLabels(_mDelay.card, DelayWarn / DelayMax, DelayAlarm / DelayMax);

        var anim = _bio.gameObject.AddComponent<UiPanelAnim>();
        anim.slideFrom = new Vector2(90f, 0f);
        anim.duration = 0.5f;
    }

    /// <summary>Карточка показателя: название + плашка статуса, крупное значение + отклонение от нормы.</summary>
    private Metric MakeMetric(string label, bool withHeart)
    {
        var m = new Metric();

        m.card = UiFx.Rect("Card", _bio);
        m.cardBg = UiFx.Panel(m.card, CardBg, 16);
        var v = m.card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(18, 18, 12, 14);
        v.spacing = 6f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        RectTransform r1 = Row(m.card, 28f);
        if (withHeart)
        {
            _heart = UiFx.Img(r1, "Heart", UiFx.Circle(), Red);
            UiFx.Layout(_heart.gameObject, 20f, 20f, 20f, 20f);
            _ripple = UiFx.Img(_heart.transform, "Ripple", UiFx.Ring(0.10f), new Color(Red.r, Red.g, Red.b, 0f));
            UiFx.Stretch(_ripple.rectTransform);
        }
        TMP_Text l = UiFx.Text(r1, "Label", 20, TextAlignmentOptions.MidlineLeft, TextDim, font);
        l.text = label;
        l.characterSpacing = 3f;
        l.enableWordWrapping = false;
        UiFx.Layout(l.gameObject, flexW: 1f);

        RectTransform pill = UiFx.Rect("Pill", r1);
        m.statusBg = UiFx.Panel(pill, new Color(1f, 1f, 1f, 0.1f), 11);
        var ph = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
        ph.padding = new RectOffset(12, 12, 3, 3);
        ph.childAlignment = TextAnchor.MiddleCenter;
        ph.childControlWidth = true;
        ph.childControlHeight = true;
        ph.childForceExpandWidth = false;
        ph.childForceExpandHeight = false;
        UiFx.Layout(pill.gameObject, minH: 24f, prefH: 24f);
        m.status = UiFx.Text(pill, "Text", 15, TextAlignmentOptions.Center, Green, font);
        m.status.fontStyle = FontStyles.Bold;
        m.status.characterSpacing = 2f;
        m.status.enableWordWrapping = false;

        RectTransform r2 = Row(m.card, 54f);
        m.value = UiFx.Text(r2, "Value", 46, TextAlignmentOptions.MidlineLeft, Color.white, font);
        m.value.fontStyle = FontStyles.Bold;
        m.value.enableWordWrapping = false;
        UiFx.Layout(m.value.gameObject, flexW: 1f);
        m.delta = UiFx.Text(r2, "Delta", 19, TextAlignmentOptions.MidlineRight, TextDim, font);
        m.delta.enableWordWrapping = false;
        UiFx.Layout(m.delta.gameObject, minW: 200f, prefW: 200f);

        return m;
    }

    /// <summary>Шкала с тремя цветными зонами (норма, повышен, тревога), заполнением и белой стрелкой.</summary>
    private Gauge MakeZoneGauge(Transform parent, float warn01, float alarm01)
    {
        RectTransform holder = UiFx.Rect("Gauge", parent);
        UiFx.Layout(holder.gameObject, minH: 18f, prefH: 18f);
        UiFx.Panel(holder, new Color(1f, 1f, 1f, 0.05f), 8);

        MakeZone(holder, 0f, warn01, Green);
        MakeZone(holder, warn01, alarm01, Amber);
        MakeZone(holder, alarm01, 1f, Red);

        var g = new Gauge();
        g.fillImg = UiFx.Img(holder, "Fill", UiFx.Rounded(5), Green, true);
        g.fill = g.fillImg.rectTransform;
        g.fill.anchorMin = new Vector2(0f, 0.22f);
        g.fill.anchorMax = new Vector2(0.02f, 0.78f);
        g.fill.offsetMin = Vector2.zero;
        g.fill.offsetMax = Vector2.zero;

        g.needleImg = UiFx.Img(holder, "Needle", UiFx.Rounded(2), Color.white, true);
        g.needle = g.needleImg.rectTransform;
        g.needle.anchorMin = new Vector2(0f, 0f);
        g.needle.anchorMax = new Vector2(0f, 1f);
        g.needle.pivot = new Vector2(0.5f, 0.5f);
        g.needle.sizeDelta = new Vector2(4f, 10f);
        g.needle.anchoredPosition = Vector2.zero;
        return g;
    }

    private void MakeZone(Transform parent, float from, float to, Color c)
    {
        Image z = UiFx.Img(parent, "Zone", UiFx.Rounded(4), new Color(c.r, c.g, c.b, 0.20f), true);
        RectTransform r = z.rectTransform;
        r.anchorMin = new Vector2(from, 0f);
        r.anchorMax = new Vector2(to, 1f);
        r.offsetMin = new Vector2(1.5f, 2f);
        r.offsetMax = new Vector2(-1.5f, -2f);
    }

    private void MakeZoneLabels(Transform parent, float warn01, float alarm01)
    {
        RectTransform row = UiFx.Rect("ZoneLabels", parent);
        UiFx.Layout(row.gameObject, minH: 16f, prefH: 16f);
        ZoneLabel(row, warn01 * 0.5f, Loc.T("NORMAL", "НОРМА"), Green);
        ZoneLabel(row, (warn01 + alarm01) * 0.5f, Loc.T("ELEVATED", "ПОВЫШЕН"), Amber);
        ZoneLabel(row, (alarm01 + 1f) * 0.5f, Loc.T("ALERT", "ТРЕВОГА"), Red);
    }

    private void ZoneLabel(Transform parent, float anchorX, string text, Color c)
    {
        TMP_Text t = UiFx.Text(parent, "Zone", 13, TextAlignmentOptions.Center, new Color(c.r, c.g, c.b, 0.75f), font);
        t.text = text;
        t.characterSpacing = 2f;
        t.enableWordWrapping = false;
        RectTransform r = t.rectTransform;
        r.anchorMin = r.anchorMax = new Vector2(anchorX, 0.5f);
        r.pivot = new Vector2(0.5f, 0.5f);
        r.sizeDelta = new Vector2(110f, 16f);
        r.anchoredPosition = Vector2.zero;
    }

    private void BuildEye(RectTransform holder)
    {
        Image ring1 = UiFx.Img(holder, "Ring1", UiFx.Ring(0.025f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f));
        UiFx.Anchor(ring1.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200f, 200f));
        _ring1 = ring1.rectTransform;

        Image ring2 = UiFx.Img(holder, "Ring2", UiFx.Ring(0.012f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.25f));
        UiFx.Anchor(ring2.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(172f, 172f));
        _ring2 = ring2.rectTransform;

        Image eyeball = UiFx.Img(holder, "Eyeball", UiFx.Circle(), new Color(0.92f, 0.95f, 0.98f));
        UiFx.Anchor(eyeball.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(150f, 150f));

        _irisImg = UiFx.Img(eyeball.transform, "Iris", UiFx.Circle(), new Color(0.20f, 0.70f, 0.90f));
        UiFx.Anchor(_irisImg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
        Image irisRing = UiFx.Img(_irisImg.transform, "IrisRing", UiFx.Ring(0.14f), new Color(0f, 0f, 0f, 0.35f));
        UiFx.Stretch(irisRing.rectTransform);

        Image pupil = UiFx.Img(eyeball.transform, "Pupil", UiFx.Circle(), new Color(0.02f, 0.02f, 0.03f));
        UiFx.Anchor(pupil.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(82f, 82f));
        Image glint = UiFx.Img(pupil.transform, "Glint", UiFx.Circle(), new Color(1f, 1f, 1f, 0.85f));
        UiFx.Anchor(glint.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(15f, 15f), new Vector2(12f, 12f));

        _eye = holder.gameObject.AddComponent<EyeBehaviour>();
        _eye.Bind(eyeball.rectTransform, _irisImg.rectTransform, pupil.rectTransform, null);
        _eye.IrisMoveRadius = 26f;
    }

    private void BuildDialogue()
    {
        // Левая часть экрана; справа остаётся место под панель биометрии (500 + поля).
        _dialogue = UiFx.Rect("Dialogue", _canvasRt);
        _dialogue.anchorMin = new Vector2(0f, 0f);
        _dialogue.anchorMax = new Vector2(1f, 0f);
        _dialogue.pivot = new Vector2(0.5f, 0f);
        _dialogue.offsetMin = new Vector2(60f, 50f);
        _dialogue.offsetMax = new Vector2(-580f, 320f);
        UiFx.Panel(_dialogue, PanelBg, 22);

        _stripe = UiFx.Img(_dialogue, "Stripe", UiFx.Rounded(3), Cyan, true);
        RectTransform sr = _stripe.rectTransform;
        sr.anchorMin = new Vector2(0f, 0f);
        sr.anchorMax = new Vector2(0f, 1f);
        sr.pivot = new Vector2(0f, 0.5f);
        sr.sizeDelta = new Vector2(6f, -36f);
        sr.anchoredPosition = new Vector2(14f, 0f);

        _speakerPill = UiFx.Img(_dialogue, "Pill", UiFx.Rounded(18), new Color(1f, 1f, 1f, 0.15f), true);
        UiFx.Anchor(_speakerPill.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -24f), new Vector2(280f, 38f));
        _speakerText = UiFx.Text(_speakerPill.transform, "Text", 22, TextAlignmentOptions.Center, Cyan, font);
        _speakerText.fontStyle = FontStyles.Bold;
        _speakerText.characterSpacing = 3f;
        UiFx.Stretch(_speakerText.rectTransform);

        _dialogueText = UiFx.Text(_dialogue, "Text", 32, TextAlignmentOptions.TopLeft, TextMain, font);
        UiFx.Stretch(_dialogueText.rectTransform, 40f, 40f, 80f, 40f);

        _waitHint = UiFx.Text(_dialogue, "Hint", 20, TextAlignmentOptions.BottomRight, TextDim, font);
        _waitHint.text = Loc.T("[LMB] continue", "[ЛКМ] далее");
        UiFx.Anchor(_waitHint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 14f), new Vector2(300f, 30f));
        _waitHint.alpha = 0f;

        var anim = _dialogue.gameObject.AddComponent<UiPanelAnim>();
        anim.slideFrom = new Vector2(0f, -50f);
        anim.scaleFrom = 0.98f;
        anim.duration = 0.35f;
    }

    private void BuildQuestions()
    {
        // Тоже слева: длинные вопросы растут вверх, но не заходят под панель биометрии.
        _questions = UiFx.Rect("Questions", _canvasRt);
        _questions.anchorMin = new Vector2(0f, 0f);
        _questions.anchorMax = new Vector2(1f, 0f);
        _questions.pivot = new Vector2(0.5f, 0f);
        _questions.offsetMin = new Vector2(60f, 50f);
        _questions.offsetMax = new Vector2(-580f, 50f);

        var v = _questions.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 14f;
        v.childAlignment = TextAnchor.LowerCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = _questions.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text header = UiFx.Text(_questions, "Header", 20, TextAlignmentOptions.MidlineLeft, TextDim, font);
        header.text = Loc.T("CHOOSE A QUESTION   [1] [2] [3]", "ВЫБЕРИ ВОПРОС   [1] [2] [3]");
        header.characterSpacing = 4f;
        UiFx.Layout(header.gameObject, minH: 30f, prefH: 30f);

        _qButtons = new Button[3];
        for (int i = 0; i < 3; i++) _qButtons[i] = MakeQuestionCard(_questions, i + 1);

        var anim = _questions.gameObject.AddComponent<UiPanelAnim>();
        anim.slideFrom = new Vector2(0f, -60f);
        anim.duration = 0.4f;
    }

    private Button MakeQuestionCard(Transform parent, int number)
    {
        RectTransform rt = UiFx.Rect("Question" + number, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UiFx.Rounded(16);
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        img.raycastTarget = true;

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock c = btn.colors;
        c.normalColor = new Color(0.05f, 0.08f, 0.12f, 0.92f);
        c.highlightedColor = new Color(0.10f, 0.28f, 0.38f, 0.98f);
        c.pressedColor = new Color(0.08f, 0.20f, 0.28f, 1f);
        c.selectedColor = c.normalColor;
        c.disabledColor = new Color(0.05f, 0.06f, 0.08f, 0.6f);
        btn.colors = c;

        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(96, 30, 16, 16);
        h.spacing = 0f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = false;
        UiFx.Layout(rt.gameObject, minH: 88f);

        // ВАЖНО: Label создаётся ПЕРВЫМ. DialogueSystem подписывает кнопку через
        // GetComponentInChildren<TMP_Text>(), и это обязан быть текст вопроса, а не цифра на значке.
        TMP_Text label = UiFx.Text(rt, "Label", 28, TextAlignmentOptions.MidlineLeft, TextMain, font);
        UiFx.Layout(label.gameObject, flexW: 1f, minH: 54f);

        // Значок с цифрой не участвует в раскладке, стоит слева по центру.
        Image badge = UiFx.Img(rt, "Badge", UiFx.Rounded(12), new Color(Cyan.r, Cyan.g, Cyan.b, 0.18f), true);
        UiFx.Layout(badge.gameObject).ignoreLayout = true;
        RectTransform br = badge.rectTransform;
        br.anchorMin = br.anchorMax = new Vector2(0f, 0.5f);
        br.pivot = new Vector2(0f, 0.5f);
        br.anchoredPosition = new Vector2(22f, 0f);
        br.sizeDelta = new Vector2(54f, 54f);

        TMP_Text num = UiFx.Text(badge.transform, "Num", 30, TextAlignmentOptions.Center, Cyan, font);
        num.fontStyle = FontStyles.Bold;
        num.text = number.ToString();
        UiFx.Stretch(num.rectTransform);

        rt.gameObject.AddComponent<UiButtonFx>();
        return btn;
    }

    private void BuildFinal()
    {
        _final = UiFx.Rect("Verdict", _canvasRt);
        UiFx.Anchor(_final, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 0f));
        UiFx.Panel(_final, new Color(0.03f, 0.05f, 0.08f, 0.94f), 26);

        var v = _final.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(44, 44, 34, 34);
        v.spacing = 20f;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = _final.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text title = UiFx.Text(_final, "Title", 56, TextAlignmentOptions.Center, Color.white, font);
        title.text = Loc.T("VERDICT", "ВЕРДИКТ");
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 8f;
        UiFx.Layout(title.gameObject, minH: 72f, prefH: 72f);

        TMP_Text sub = UiFx.Text(_final, "Sub", 26, TextAlignmentOptions.Center, TextDim, font);
        sub.text = Loc.T("The interrogation is over. Who is in front of you?", "Допрос окончен. Кто перед тобой?");
        UiFx.Layout(sub.gameObject, minH: 36f, prefH: 36f);

        RectTransform sumHolder = UiFx.Rect("Summary", _final);
        UiFx.Panel(sumHolder, new Color(1f, 1f, 1f, 0.05f), 16);
        UiFx.Layout(sumHolder.gameObject, minH: 150f, prefH: 150f);
        _summary = UiFx.Text(sumHolder, "Text", 28, TextAlignmentOptions.TopLeft, TextMain, font);
        UiFx.Stretch(_summary.rectTransform, 26f, 26f, 18f, 14f);

        RectTransform btnRow = UiFx.Rect("Buttons", _final);
        var h = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 24f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        UiFx.Layout(btnRow.gameObject, minH: 130f, prefH: 130f);

        _replicantBtn = MakeBigButton(btnRow, Loc.T("REPLICANT", "РЕПЛИКАНТ"), Loc.T("A machine", "Машина"),
            new Color(0.45f, 0.10f, 0.12f, 1f), new Color(0.80f, 0.20f, 0.24f, 1f));
        _humanBtn = MakeBigButton(btnRow, Loc.T("HUMAN", "ЧЕЛОВЕК"), Loc.T("A living person", "Живой человек"),
            new Color(0.08f, 0.35f, 0.18f, 1f), new Color(0.16f, 0.62f, 0.32f, 1f));

        _tapeBtn = MakeBigButton(_final, Loc.T("PLAY THE RECORDING", "ПРОСЛУШАТЬ ЗАПИСЬ"), null,
            new Color(0.40f, 0.30f, 0.06f, 1f), new Color(0.75f, 0.56f, 0.12f, 1f));
        UiFx.Layout(_tapeBtn.gameObject, minH: 70f, prefH: 70f);

        var anim = _final.gameObject.AddComponent<UiPanelAnim>();
        anim.scaleFrom = 0.9f;
        anim.slideFrom = new Vector2(0f, -30f);
        anim.duration = 0.45f;
    }

    private Button MakeBigButton(Transform parent, string title, string subtitle, Color normal, Color hover)
    {
        RectTransform rt = UiFx.Rect("Button", parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UiFx.Rounded(18);
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        img.raycastTarget = true;

        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        ColorBlock c = btn.colors;
        c.normalColor = normal;
        c.highlightedColor = hover;
        c.pressedColor = Color.Lerp(normal, Color.black, 0.3f);
        c.selectedColor = normal;
        c.disabledColor = new Color(0.1f, 0.1f, 0.1f, 0.6f);
        btn.colors = c;

        TMP_Text label = UiFx.Text(rt, "Label", subtitle != null ? 42 : 30, TextAlignmentOptions.Center, Color.white, font);
        label.fontStyle = FontStyles.Bold;
        label.characterSpacing = 4f;
        label.text = subtitle != null ? $"{title}\n<size=48%><color=#FFFFFFB0>{subtitle}</color></size>" : title;
        UiFx.Stretch(label.rectTransform);

        rt.gameObject.AddComponent<UiButtonFx>();
        return btn;
    }
}