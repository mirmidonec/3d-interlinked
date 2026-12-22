using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class InterrogationUI : MonoBehaviour
{
    public const int Detective = 0;
    public const int Suspect = 1;

    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private bool buildOwnEye = true;

    private const float PupilMin = 0.30f, PupilMax = 0.85f, DelayMax = 3.5f;

    private static readonly Color Cyan = new Color(0.788f, 0.765f, 0.647f);
    private static readonly Color Orange = new Color(0.788f, 0.557f, 0.165f);
    private static readonly Color Green = new Color(0.431f, 0.561f, 0.306f);
    private static readonly Color Red = new Color(0.557f, 0.29f, 0.224f);
    private static readonly Color Amber = new Color(0.788f, 0.557f, 0.165f);
    private static readonly Color Violet = new Color(0.788f, 0.557f, 0.165f);
    private static readonly Color PanelBg = new Color(0.09f, 0.09f, 0.071f, 0.90f);
    private static readonly Color TextMain = new Color(0.788f, 0.765f, 0.647f);
    private static readonly Color TextDim = new Color(0.498f, 0.478f, 0.376f);
    private static readonly Color CardBg = new Color(0.788f, 0.765f, 0.647f, 0.045f);
    private static readonly Color BtnN = new Color(0.09f, 0.09f, 0.071f, 1f);
    private static readonly Color BtnH = new Color(0.498f, 0.478f, 0.376f, 1f);

    private DialogueSystem _ds;
    private CaseFile _c;
    private bool _bound;
    private GameObject _canvasGo;
    private RectTransform _canvasRt;
    private RectTransform _left, _caseP, _dossP, _rowsRoot, _bio, _dialogue, _questions, _final, _manual;

    private TMP_Text _dialogueText, _speakerText, _waitHint, _caseTitle, _timeText, _hint, _noteText, _baseText, _liveText;
    private Image _speakerPill, _stripe, _liveDot, _heart, _ripple, _vignette, _irisImg;
    private RectTransform _chipsRow, _ring1, _ring2;
    private Image[] _chipBg;
    private TMP_Text[] _chipWord;
    private Bar _bAg, _bRp, _bCal;
    private List<DRow> _rows = new List<DRow>();

    private Button[] _qButtons;
    private TMP_Text[] _qLabels, _qTags;
    private Button _btnCal, _btnPrs, _btnVer, _btnMan;
    private Button _replicantBtn, _humanBtn, _tapeBtn;
    private TMP_Text _summary;
    private Action<ActionKind, int> _onAction;
    private bool _menuActive;

    private EyeBehaviour _eye;
    private EcgGraphic _ecg;
    private Metric[] _m;

    private float _pulse = 75f, _pupil = 0.5f, _delay, _skin = 4f, _breath = 14f;
    private float _sP = 75f, _sU = 0.5f, _sD, _sK = 4f, _sB = 14f;
    private float _bP, _bU, _bK, _bB;
    private float _eP, _eU, _eK, _eB;
    private bool _baseKnown, _hasExp, _drift;
    private float _prevPhase, _beatT = 9f;
    private int _speaker = -2;
    private bool _waiting;

    private RectTransform _microRt;
    private Image _microRing;
    private bool _microActive;
    private float _microT, _microTime;
    private Action<bool> _microCb;
    private int _consumeFrame = -1;

    private CanvasGroup _floatGroup, _bannerGroup, _calibGroup;
    private TMP_Text _floatText, _bannerText, _miniTitle, _miniSub, _miniBig, _calibFeedback;
    private Coroutine _floatCo, _bannerCo;
    private RectTransform _calibZone, _calibMarker, _calibPips, _miniTrack;
    private Image _zoneImg;
    private Image[] _pips;
    private bool _calibrating;

    private class Bar { public Image fill; public TMP_Text val; }
    private class DRow { public FactDef f; public TMP_Text label, off, claims; public Button ask, ver, flag; }
    private class Gauge { public RectTransform fill, needle, tickBase, tickExp; public Image fillImg; }

    private class Metric
    {
        public RectTransform card;
        public Image statusBg;
        public TMP_Text value, delta, status;
        public Gauge gauge;
        public string lastValue, lastDelta, lastStatus;
    }

    public bool ConsumesClick
    {
        get
        {
            if (_calibrating) return true;
            if (Time.frameCount == _consumeFrame) return true;
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()) return true;
            return _microActive && _microRt != null && RectTransformUtility.RectangleContainsScreenPoint(_microRt, Input.mousePosition, null);
        }
    }

    public static string AnomalyName(Anomaly a)
    {
        switch (a)
        {
            case Anomaly.Lag: return Loc.T("LAG", "ЗАДЕРЖКА");
            case Anomaly.Flat: return Loc.T("FLAT", "ВЯЛОСТЬ");
            case Anomaly.Misfire: return Loc.T("MISFIRE", "ЛОЖНЫЙ ОТКЛИК");
            case Anomaly.Split: return Loc.T("SPLIT", "РАСХОЖДЕНИЕ");
            case Anomaly.Dry: return Loc.T("DRY SKIN", "СУХАЯ КОЖА");
            default: return "-";
        }
    }

    private static string AnomalyInfo(Anomaly a)
    {
        switch (a)
        {
            case Anomaly.Lag: return Loc.T("The reaction came too late.", "Реакция пришла слишком поздно.");
            case Anomaly.Flat: return Loc.T("Everything is far too weak for this question.", "Всё слишком слабо для такого вопроса.");
            case Anomaly.Misfire: return Loc.T("Strong reaction to a harmless question.", "Сильная реакция на безобидный вопрос.");
            case Anomaly.Split: return Loc.T("Pulse and pupil disagree.", "Пульс и зрачок расходятся.");
            case Anomaly.Dry: return Loc.T("Pulse and pupil react, the skin does not.", "Пульс и зрачок реагируют, кожа нет.");
            default: return "";
        }
    }

    private static string StimName(Stimulus s)
    {
        switch (s)
        {
            case Stimulus.Empathy: return Loc.T("EMPATHY", "ЭМПАТИЯ");
            case Stimulus.Fear: return Loc.T("FEAR", "СТРАХ");
            case Stimulus.Memory: return Loc.T("MEMORY", "ПАМЯТЬ");
            case Stimulus.Moral: return Loc.T("MORAL", "МОРАЛЬ");
            default: return Loc.T("NEUTRAL", "НЕЙТРАЛЬНЫЙ");
        }
    }

    private static string IntName(int i)
    {
        return i <= 0 ? Loc.T("NO CHARGE", "БЕЗ ЗАРЯДА") : (i == 1 ? Loc.T("MILD", "УМЕРЕННЫЙ") : Loc.T("STRONG", "СИЛЬНЫЙ"));
    }

    private static Color IntColor(int i) { return i <= 0 ? TextDim : (i == 1 ? Amber : Red); }
    private static string Hex(Color c) { return "#" + ColorUtility.ToHtmlStringRGB(c); }
    private static string Signed(float v, string fmt) { return (v >= 0f ? "+" : "") + v.ToString(fmt); }

    private static string NoteName(Note n)
    {
        switch (n)
        {
            case Note.Anxiety: return Loc.T("anxiety disorder", "тревожное расстройство");
            case Note.BetaBlocker: return Loc.T("Rx: beta-blocker", "рецепт: бета-блокатор");
            case Note.Trauma: return Loc.T("trauma history", "психотравма в анамнезе");
            default: return Loc.T("no remarks", "без замечаний");
        }
    }

    private static void SetGroup(CanvasGroup g, bool on)
    {
        g.alpha = on ? 1f : 0f;
        g.interactable = on;
        g.blocksRaycasts = on;
    }

    private static void SetT(TMP_Text t, string s)
    {
        if (t.text != s) t.text = s;
    }

    public void Bind(DialogueSystem ds)
    {
        if (_bound) return;
        _bound = true;
        _ds = ds;

        if (font == null && DayUI.Instance != null) font = DayUI.Instance.Font;

        HideOldUi(ds);
        CreateCanvas();
        BuildVignette();
        BuildLeft();
        BuildBio();
        BuildDialogue();
        BuildQuestions();
        BuildFinal();
        BuildOverlays();
        BuildManual();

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
        _manual.gameObject.SetActive(false);
        _canvasGo.SetActive(isActiveAndEnabled);
    }

    private void OnEnable() { if (_canvasGo != null) _canvasGo.SetActive(true); }
    private void OnDisable() { if (_canvasGo != null) _canvasGo.SetActive(false); }
    private void OnDestroy() { if (_canvasGo != null) Destroy(_canvasGo); }

    private void Off(GameObject g)
    {
        if (g == null || g == gameObject || transform.IsChildOf(g.transform)) return;
        g.SetActive(false);
    }

    private void Off(Component c) { if (c != null) Off(c.gameObject); }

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

    public void SetCase(CaseFile c)
    {
        _c = c;
        _caseTitle.text = Loc.T("CASE: ", "ДЕЛО: ") + c.persona.label;
        BuildChips(c.timeMax);
        BuildRows();
    }

    public void SetStats(float pulse, float pupil, float delay, float skin, float breath)
    {
        _pulse = pulse; _pupil = pupil; _delay = delay; _skin = skin; _breath = breath;
    }

    public void SetBaseline(float pulse, float pupil, float skin, float breath)
    {
        _baseKnown = true;
        _bP = pulse; _bU = pupil; _bK = skin; _bB = breath;
        _sP = _pulse; _sU = _pupil;
        _baseText.text = Loc.T("BASELINE  ", "НОРМА  ") + Mathf.RoundToInt(pulse) + " " + Loc.T("BPM", "УД/МИН") + "  |  " + pupil.ToString("F2") + "  |  " + skin.ToString("F1") + "  |  " + Mathf.RoundToInt(breath);
    }

    public void SetExpected(QuestionDef q)
    {
        _hasExp = q != null;
        if (q == null) return;
        _eP = Tuning.ExpectedPulse(q.intensity);
        _eU = Tuning.ExpectedPupil(q.intensity);
        _eK = Tuning.ExpectedSkin(q.intensity);
        _eB = Tuning.ExpectedBreath(q.type, q.intensity);
    }

    public void SetSignalUnreliable(bool unreliable) { _drift = unreliable; }
    public void SetWaiting(bool waiting) { _waiting = waiting; }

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

    public void ShowMenu(QuestionDef[] qs, Action<ActionKind, int> onAction)
    {
        _onAction = onAction;
        _menuActive = true;
        for (int i = 0; i < _qButtons.Length; i++)
        {
            bool on = i < qs.Length;
            _qButtons[i].gameObject.SetActive(on);
            if (!on) continue;
            _qLabels[i].text = qs[i].text;
            _qTags[i].text = StimName(qs[i].type) + "  |  " + IntName(qs[i].intensity);
            _qTags[i].color = IntColor(qs[i].intensity);
        }
    }

    public void LockMenu() { _menuActive = false; }

    private void Act(ActionKind k, int i)
    {
        if (!_menuActive || _calibrating || _c == null || _onAction == null) return;
        if (k != ActionKind.Verdict && _c.time < 1) return;
        _menuActive = false;
        _onAction(k, i);
    }

    public void ShowReading(int chip, QuestionDef q, Reading rd)
    {
        _hint.text = "<color=#7F7A60>" + (q.IsFact ? Loc.T("FACT", "ФАКТ") : StimName(q.type) + " | " + IntName(q.intensity)) + "</color>\n" + BuildHint(rd).Split(new[] { "  " }, StringSplitOptions.None)[0];
    }

    private string BuildHint(Reading rd)
    {
        Anomaly tell = rd.TellToShow;
        if (rd.confirmed)
            return "<color=" + Hex(Red) + ">" + Loc.T("CAUGHT: ", "ПОЙМАНО: ") + AnomalyName(tell) + "</color>  " + AnomalyInfo(tell);
        if (rd.unreliable)
            return "<color=" + Hex(Violet) + ">" + Loc.T("UNRELIABLE: ", "НЕНАДЁЖНО: ") + "</color>" + Loc.T("calibration too low, values distorted.", "калибровка слишком низкая, значения искажены.");
        if (tell != Anomaly.None)
            return "<color=" + Hex(Red) + ">" + Loc.T("TELL: ", "ОСЕЧКА: ") + AnomalyName(tell) + "</color>  " + AnomalyInfo(tell);
        if (rd.latency >= Tuning.SlowLatency)
            return "<color=" + Hex(Amber) + ">" + Loc.T("SLOW: ", "МЕДЛЕННО: ") + "</color>" + Loc.T("hesitated, but within limits.", "замялся, но в пределах нормы.");
        return "<color=" + Hex(Green) + ">" + Loc.T("NO AUTOMATIC FLAG", "АВТОМАТИЧЕСКИХ ФЛАГОВ НЕТ") + "</color>  " + Loc.T("check skin and breath yourself.", "проверьте кожу и дыхание сами.");
    }

    public void ShowMicro(float time, Action<bool> callback)
    {
        _microCb = callback;
        _microTime = time;
        _microT = 0f;
        _microActive = true;

        float x = UnityEngine.Random.Range(0.40f, 0.62f);
        float y = UnityEngine.Random.Range(0.52f, 0.84f);
        _microRt.anchorMin = _microRt.anchorMax = new Vector2(x, y);
        _microRt.anchoredPosition = Vector2.zero;
        _microRing.fillAmount = 1f;
        _microRt.gameObject.SetActive(true);
        StartCoroutine(UiFx.Punch(_microRt, 0.2f, 0.25f));
    }

    public void HideMicro()
    {
        _microActive = false;
        _microCb = null;
        if (_microRt != null) _microRt.gameObject.SetActive(false);
    }

    private void UpdateMicro(float dt)
    {
        if (!_microActive) return;

        _microT += dt;
        _microRing.fillAmount = Mathf.Clamp01(1f - _microT / _microTime);
        _microRing.color = new Color(Red.r, Red.g, Red.b, 0.6f + 0.4f * Mathf.Sin(Time.unscaledTime * 18f));

        bool over = RectTransformUtility.RectangleContainsScreenPoint(_microRt, Input.mousePosition, null);
        if (Input.GetMouseButtonDown(0) && over)
        {
            _consumeFrame = Time.frameCount;
            var cb = _microCb;
            HideMicro();
            if (cb != null) cb(true);
            return;
        }

        if (_microT >= _microTime)
        {
            var cb = _microCb;
            HideMicro();
            if (cb != null) cb(false);
        }
    }

    public void FloatText(string text, Color color)
    {
        if (_floatCo != null) StopCoroutine(_floatCo);
        _floatCo = StartCoroutine(FloatRoutine(text, color));
    }

    private IEnumerator FloatRoutine(string text, Color color)
    {
        _floatText.text = text;
        _floatText.color = color;
        RectTransform rt = _floatText.rectTransform;
        float t = 0f;
        while (t < 2f)
        {
            t += Time.unscaledDeltaTime;
            float k = t / 2f;
            _floatGroup.alpha = k < 0.15f ? k / 0.15f : 1f - Mathf.InverseLerp(0.6f, 1f, k);
            rt.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, 70f, UiFx.EaseOutCubic(k)));
            rt.localScale = Vector3.one * (1f + 0.15f * Mathf.Sin(Mathf.Clamp01(k * 4f) * Mathf.PI));
            yield return null;
        }
        _floatGroup.alpha = 0f;
        _floatCo = null;
    }

    public void Banner(string text, Color color)
    {
        if (_bannerCo != null) StopCoroutine(_bannerCo);
        _bannerCo = StartCoroutine(BannerRoutine(text, color));
    }

    private IEnumerator BannerRoutine(string text, Color color)
    {
        _bannerText.text = text;
        _bannerText.color = color;
        RectTransform rt = (RectTransform)_bannerGroup.transform;
        float t = 0f;
        while (t < 0.3f)
        {
            t += Time.unscaledDeltaTime;
            float k = UiFx.EaseOutCubic(t / 0.3f);
            _bannerGroup.alpha = k;
            rt.anchoredPosition = new Vector2(0f, -50f + Mathf.Lerp(30f, 0f, k));
            yield return null;
        }
        _bannerGroup.alpha = 1f;
        yield return new WaitForSecondsRealtime(2.4f);
        yield return UiFx.Fade(_bannerGroup, 1f, 0f, 0.5f);
        _bannerCo = null;
    }

    private void ShowMini(string title, string sub, bool track, bool pips, bool big)
    {
        _miniTitle.text = title;
        _miniSub.text = sub;
        _miniTrack.gameObject.SetActive(track);
        _calibPips.gameObject.SetActive(pips);
        _miniBig.gameObject.SetActive(big);
        _calibFeedback.text = "";
    }

    private IEnumerator MiniIn()
    {
        SetGroup(_calibGroup, true);
        _calibGroup.alpha = 0f;
        yield return UiFx.Fade(_calibGroup, 0f, 1f, 0.25f);
    }

    private IEnumerator MiniOut()
    {
        yield return UiFx.Fade(_calibGroup, 1f, 0f, 0.25f);
        SetGroup(_calibGroup, false);
    }

    public IEnumerator RunCalibration(int attempts, float sweepTime, Action<int> done)
    {
        _calibrating = true;
        BuildPips(attempts);
        ShowMini(Loc.T("RECALIBRATION", "КАЛИБРОВКА"), Loc.T("Click or press Space when the marker is inside the zone", "Нажми ЛКМ или Пробел, когда маркер в зоне"), true, true, false);
        _zoneImg.color = new Color(Green.r, Green.g, Green.b, 0.35f);
        _calibZone.gameObject.SetActive(false);
        _calibMarker.anchorMin = _calibMarker.anchorMax = new Vector2(0f, 0.5f);
        yield return MiniIn();
        yield return new WaitForSecondsRealtime(0.7f);

        const float half = 0.07f;
        int hits = 0;
        for (int i = 0; i < attempts; i++)
        {
            float center = UnityEngine.Random.Range(0.22f, 0.85f);
            _calibZone.anchorMin = new Vector2(center - half, 0f);
            _calibZone.anchorMax = new Vector2(center + half, 1f);
            _calibZone.gameObject.SetActive(true);
            _calibFeedback.text = "";

            float t = 0f;
            bool hit = false;
            while (t < sweepTime)
            {
                t += Time.unscaledDeltaTime;
                float m = Mathf.Clamp01(t / sweepTime);
                _calibMarker.anchorMin = _calibMarker.anchorMax = new Vector2(m, 0.5f);
                if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space))
                {
                    hit = Mathf.Abs(m - center) <= half;
                    break;
                }
                yield return null;
            }

            if (hit) hits++;
            _pips[i].color = hit ? Green : Red;
            _calibFeedback.text = hit ? Loc.T("<color=#6E8F4E>LOCKED</color>", "<color=#6E8F4E>ЗАХВАТ</color>") : Loc.T("<color=#8E4A39>MISSED</color>", "<color=#8E4A39>МИМО</color>");
            StartCoroutine(UiFx.Punch(_pips[i].transform, 0.5f, 0.3f));
            yield return new WaitForSecondsRealtime(0.45f);
        }

        yield return MiniOut();
        _calibrating = false;
        if (done != null) done(hits);
    }

    public IEnumerator RunPressure(float duration, Action<float> done)
    {
        _calibrating = true;
        ShowMini(Loc.T("PRESSURE", "ДАВЛЕНИЕ"), Loc.T("Hold LMB or Space to raise tension, release to lower it. Keep the marker inside the zone", "Держи ЛКМ или Пробел, чтобы поднять напряжение, отпусти, чтобы снизить. Держи маркер в зоне"), true, false, false);
        _calibZone.gameObject.SetActive(true);
        yield return MiniIn();

        const float half = 0.12f;
        float t = 0f, v = 0.2f, inBand = 0f, ph = UnityEngine.Random.Range(0f, 6f);
        while (t < duration)
        {
            float dt = Time.unscaledDeltaTime;
            t += dt;
            bool hold = Input.GetMouseButton(0) || Input.GetKey(KeyCode.Space);
            v = Mathf.Clamp01(v + (hold ? 0.85f : -0.65f) * dt);
            float c = Mathf.Clamp(0.5f + 0.28f * Mathf.Sin(t * 1.9f + ph) + 0.10f * Mathf.Sin(t * 3.7f), 0.15f, 0.85f);
            _calibZone.anchorMin = new Vector2(c - half, 0f);
            _calibZone.anchorMax = new Vector2(c + half, 1f);
            _calibMarker.anchorMin = _calibMarker.anchorMax = new Vector2(v, 0.5f);
            bool ok = Mathf.Abs(v - c) <= half;
            if (ok) inBand += dt;
            _zoneImg.color = ok ? new Color(Green.r, Green.g, Green.b, 0.4f) : new Color(Red.r, Red.g, Red.b, 0.35f);
            _calibFeedback.text = Mathf.RoundToInt(100f * inBand / duration) + "%  /  60%";
            yield return null;
        }

        float frac = inBand / duration;
        _calibFeedback.text = frac >= 0.6f ? Loc.T("<color=#6E8F4E>BROKEN</color>", "<color=#6E8F4E>СЛОМЛЕН</color>") : Loc.T("<color=#8E4A39>HELD</color>", "<color=#8E4A39>ВЫДЕРЖАЛ</color>");
        yield return new WaitForSecondsRealtime(0.7f);
        yield return MiniOut();
        _calibrating = false;
        if (done != null) done(frac);
    }

    private static string Spaced(string s)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    public IEnumerator RunArchive(int digits, float showTime, float inputTime, Action<bool> done)
    {
        _calibrating = true;
        var sb = new StringBuilder();
        for (int i = 0; i < digits; i++) sb.Append(UnityEngine.Random.Range(0, 10));
        string code = sb.ToString();

        ShowMini(Loc.T("RECORD LOOKUP", "ЗАПРОС В АРХИВ"), Loc.T("Memorize the code", "Запомни код"), false, false, true);
        _miniBig.text = Spaced(code);
        yield return MiniIn();
        yield return new WaitForSecondsRealtime(showTime);

        _miniSub.text = Loc.T("Type it with the number keys", "Введи его цифрами");
        string typed = "";
        float t = 0f;
        while (t < inputTime && typed.Length < digits)
        {
            t += Time.unscaledDeltaTime;
            for (int k = 0; k < 10; k++)
                if (Input.GetKeyDown(KeyCode.Alpha0 + k) || Input.GetKeyDown(KeyCode.Keypad0 + k)) typed += k.ToString();
            if (Input.GetKeyDown(KeyCode.Backspace) && typed.Length > 0) typed = typed.Substring(0, typed.Length - 1);
            _miniBig.text = Spaced(typed.PadRight(digits, '_'));
            _calibFeedback.text = Mathf.Max(0f, inputTime - t).ToString("F1") + " s";
            yield return null;
        }

        bool ok = typed == code;
        _calibFeedback.text = ok ? Loc.T("<color=#6E8F4E>ACCESS GRANTED</color>", "<color=#6E8F4E>ДОСТУП ОТКРЫТ</color>") : Loc.T("<color=#8E4A39>ACCESS DENIED</color>", "<color=#8E4A39>ДОСТУП ЗАПРЕЩЁН</color>");
        yield return new WaitForSecondsRealtime(0.8f);
        yield return MiniOut();
        _calibrating = false;
        if (done != null) done(ok);
    }

    private void BuildPips(int n)
    {
        for (int i = _calibPips.childCount - 1; i >= 0; i--)
        {
            _calibPips.GetChild(i).gameObject.SetActive(false);
            Destroy(_calibPips.GetChild(i).gameObject);
        }
        _pips = new Image[n];
        for (int i = 0; i < n; i++)
        {
            _pips[i] = UiFx.Img(_calibPips, "Pip", UiFx.Circle(), new Color(0.788f, 0.765f, 0.647f, 0.15f));
            UiFx.Layout(_pips[i].gameObject, 22f, 22f, 22f, 22f);
        }
    }

    public void SetEvidenceSummary(CaseFile c)
    {
        int[] cnt = new int[6];
        int unreadable = 0;
        var sb = new StringBuilder();
        sb.AppendLine("<color=#7F7A60>#<pos=7%>" + Loc.T("QUESTION", "ВОПРОС") + "<pos=50%>" + Loc.T("RESULT", "РЕЗУЛЬТАТ") + "</color>");

        foreach (RoundResult r in c.results)
        {
            Reading rd = r.reading;
            string res;
            switch (rd.State)
            {
                case EvidenceState.Confirmed:
                    cnt[(int)rd.confirmedTell]++;
                    res = "<color=" + Hex(Red) + ">" + Loc.T("CAUGHT: ", "ПОЙМАНО: ") + AnomalyName(rd.confirmedTell) + "</color>";
                    break;
                case EvidenceState.Anomaly:
                    cnt[(int)rd.anomaly]++;
                    res = "<color=" + Hex(Red) + ">" + Loc.T("TELL: ", "ОСЕЧКА: ") + AnomalyName(rd.anomaly) + "</color>";
                    break;
                case EvidenceState.Unreliable:
                    unreadable++;
                    res = "<color=" + Hex(Violet) + ">" + Loc.T("signal lost", "сигнал потерян") + "</color>";
                    break;
                default:
                    res = "<color=" + Hex(Green) + ">" + Loc.T("no flag", "без флага") + "</color>";
                    break;
            }
            string name;
            if (r.question.IsFact)
            {
                FactDef f = c.Fact(r.question.factKey);
                name = Loc.T("FACT: ", "ФАКТ: ") + (f != null ? f.Label : "");
            }
            else name = StimName(r.question.type) + " | " + IntName(r.question.intensity);
            sb.AppendLine((r.round + 1) + "<pos=7%>" + name + "<pos=50%>" + res);
        }

        sb.AppendLine();
        sb.AppendLine("LAG " + cnt[1] + "   FLAT " + cnt[2] + "   MISFIRE " + cnt[3] + "   SPLIT " + cnt[4] + "   DRY " + cnt[5] + (unreadable > 0 ? "   <color=" + Hex(Violet) + ">" + Loc.T("LOST ", "ПОТЕРЯНО ") + unreadable + "</color>" : ""));
        int ver = 0, fl = 0;
        foreach (FactDef f in c.facts) { if (f.verified) ver++; if (f.flagged) fl++; }
        sb.AppendLine(Loc.T("Verified records: ", "Проверено записей: ") + ver + "   " + Loc.T("Flagged: ", "Отмечено: ") + fl + "   " + Loc.T("Voice: ", "Голос: ") + (GameState.TapeAnalyzed ? Loc.T("analyzed", "проанализирован") : Loc.T("not analyzed", "не анализирован")));
        sb.Append("<size=80%><color=#7F7A60>" + Loc.T("Flag every dossier row you believe is a real contradiction. False flags cost money.", "Отметьте строки досье, где видите реальное противоречие. Ложные отметки стоят денег.") + "</color></size>");

        _summary.text = sb.ToString();
    }

    private void Update()
    {
        if (!_bound) return;
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;

        if (Input.GetKeyDown(KeyCode.H) && !_calibrating)
            _manual.gameObject.SetActive(!_manual.gameObject.activeSelf);

        if (_menuActive && !_calibrating && _questions.gameObject.activeInHierarchy && _c != null)
        {
            for (int i = 0; i < _qButtons.Length && i < 3; i++)
                if ((Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i)) && _qButtons[i].gameObject.activeSelf)
                    Act(ActionKind.Question, i);
            if (Input.GetKeyDown(KeyCode.R)) Act(ActionKind.Calibrate, 0);
            if (Input.GetKeyDown(KeyCode.P)) Act(ActionKind.Pressure, 0);
            if (Input.GetKeyDown(KeyCode.V)) Act(ActionKind.Verdict, 0);
        }

        if (_waitHint != null)
            _waitHint.alpha = _waiting ? 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * 5f)) : 0f;

        UpdateMicro(dt);
        if (_c != null) RefreshCase(t);

        if (!_bio.gameObject.activeInHierarchy)
        {
            _vignette.color = new Color(Amber.r, Amber.g, Amber.b, 0f);
            return;
        }
        if (_c != null) UpdateBio(dt, t);
    }

    private void SetBar(Bar b, float v, Color c)
    {
        b.fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, Mathf.Clamp01(v / 100f)), 1f);
        b.fill.color = c;
        SetT(b.val, Mathf.RoundToInt(v) + "%");
    }

    private void RefreshCase(float t)
    {
        SetT(_timeText, _c.time + "/" + _c.timeMax);
        _timeText.color = _c.time <= 2 ? Red : TextMain;

        for (int i = 0; i < _chipBg.Length; i++)
        {
            Chip cp = i < _c.chips.Count ? _c.chips[i] : null;
            Color bg, tx;
            if (cp == null)
            {
                bool next = i == _c.chips.Count;
                bg = new Color(1f, 1f, 1f, next ? 0.07f + 0.05f * (0.5f + 0.5f * Mathf.Sin(t * 5f)) : 0.05f);
                tx = TextDim;
            }
            else
            {
                switch (cp.state)
                {
                    case EvidenceState.Normal: tx = Green; bg = new Color(Green.r, Green.g, Green.b, 0.18f); break;
                    case EvidenceState.Anomaly: tx = Amber; bg = new Color(Amber.r, Amber.g, Amber.b, 0.24f); break;
                    case EvidenceState.Confirmed: tx = Red; bg = new Color(Red.r, Red.g, Red.b, 0.38f); break;
                    case EvidenceState.Unreliable: tx = Violet; bg = new Color(Violet.r, Violet.g, Violet.b, 0.22f); break;
                    default: tx = TextMain; bg = new Color(0.788f, 0.765f, 0.647f, 0.12f); break;
                }
            }
            _chipBg[i].color = bg;
            _chipWord[i].color = tx;
            SetT(_chipWord[i], cp != null ? cp.tag : "-");
        }

        Color ag = Color.Lerp(Green, Red, Mathf.Clamp01((_c.agitation - 30f) / 60f));
        Color ca = Color.Lerp(Red, Green, Mathf.Clamp01((_c.calibration - 30f) / 50f));
        SetBar(_bAg, _c.agitation, ag);
        SetBar(_bRp, _c.rapport, Cyan);
        SetBar(_bCal, _c.calibration, ca);

        string note = Loc.T("MEDICAL NOTE: ", "МЕД. ЗАМЕТКА: ") + NoteName(_c.model.dossierNote);
        if (_c.disclosed) note += "\n<color=" + Hex(Green) + ">" + Loc.T("DISCLOSED: ", "СО СЛОВ: ") + NoteName(_c.disclosedNote) + "</color>";
        SetT(_noteText, note);

        bool can = _menuActive && !_calibrating && _c.time >= 1;
        foreach (DRow r in _rows)
        {
            FactDef f = r.f;
            string off = f.official;
            if (f.verified)
                off = "<color=" + Hex(Green) + ">" + (f.officialOriginal != f.official ? "<s>" + f.officialOriginal + "</s> " : "") + f.official + "</color>";
            SetT(r.off, off);
            SetT(r.claims, f.claims.Count == 0 ? "<color=#171712>-</color>" : "> " + string.Join(" > ", f.claims));
            r.ask.interactable = can;
            r.ver.interactable = can && !f.verified && !f.locked;
            r.flag.interactable = _ds == null || !_ds.IsDone;
            SetBtn(r.flag, f.flagged ? new Color(0.557f, 0.29f, 0.224f, 1f) : BtnN, f.flagged ? new Color(0.557f, 0.29f, 0.224f, 1f) : BtnH);
            SetT(r.flag.GetComponentInChildren<TMP_Text>(), f.flagged ? Loc.T("Flagged", "ОТМЕЧЕНО") : Loc.T("Flag", "ОТМЕТИТЬ"));
        }

        bool act = _menuActive && !_calibrating;
        _btnCal.interactable = act && _c.time >= 1;
        _btnPrs.interactable = act && _c.time >= 1;
        _btnVer.interactable = act;
    }

    private static void SetBtn(Button b, Color n, Color h)
    {
        ColorBlock c = b.colors;
        if (c.normalColor == n) return;
        c.normalColor = n;
        c.highlightedColor = h;
        c.selectedColor = n;
        c.pressedColor = Color.Lerp(n, Color.black, 0.3f);
        b.colors = c;
    }

    private static int Level(float v, float warn, float alarm) { return v >= alarm ? 2 : (v >= warn ? 1 : 0); }

    private void Status(bool known, float d, float lo, float hi, out Color c, out string w)
    {
        if (!known) { c = TextDim; w = "--"; }
        else if (d < lo) { c = Green; w = Loc.T("STEADY", "РОВНО"); }
        else if (d < hi) { c = Cyan; w = Loc.T("REACTING", "РЕАКЦИЯ"); }
        else { c = Amber; w = Loc.T("SURGE", "ВСПЛЕСК"); }
    }

    private string DeltaText(float d, string fmt, float err, float exp)
    {
        string first = _baseKnown ? Signed(d, fmt) + "  ±" + err.ToString(fmt) : Loc.T("no baseline", "нет нормы");
        string second = _hasExp ? "exp " + Signed(exp, fmt) : "exp --";
        return first + "\n<color=" + Hex(Amber) + ">" + second + "</color>";
    }

    private void UpdateBio(float dt, float t)
    {
        float k = 1f - Mathf.Exp(-12f * dt);
        _sP = Mathf.Lerp(_sP, _pulse, k);
        _sU = Mathf.Lerp(_sU, _pupil, k);
        _sD = Mathf.Lerp(_sD, _delay, k);
        _sK = Mathf.Lerp(_sK, _skin, k);
        _sB = Mathf.Lerp(_sB, _breath, k);

        float nm = Mathf.Lerp(0.6f, 3.2f, 1f - _c.calibration / 100f);
        bool kn = _baseKnown;
        float dP = kn ? _sP - _bP : 0f;
        float dU = kn ? _sU - _bU : 0f;
        float dK = kn ? _sK - _bK : 0f;
        float dB = kn ? _sB - _bB : 0f;
        float act = kn ? Mathf.Clamp01(Mathf.Max(dP / 25f, dU / 0.14f)) : 0f;

        float ph = _ecg.Phase;
        if (_prevPhase < 0.245f && ph >= 0.245f) _beatT = 0f;
        _prevPhase = ph;
        _beatT += dt;

        float beat = Mathf.Exp(-Mathf.Pow((ph - 0.27f) / 0.07f, 2f));
        _heart.transform.localScale = Vector3.one * (1f + 0.45f * beat);
        _heart.color = Color.Lerp(new Color(0.557f, 0.29f, 0.224f), Red, act);
        float rk = Mathf.Clamp01(_beatT / 0.6f);
        _ripple.transform.localScale = Vector3.one * (1f + 1.2f * UiFx.EaseOutCubic(rk));
        _ripple.color = new Color(Red.r, Red.g, Red.b, (1f - rk) * 0.55f);

        Color c;
        string w;

        Status(kn, dP, 5f, 16f, out c, out w);
        SetMetric(_m[0], c, w, Mathf.RoundToInt(_sP) + "<size=42%> " + Loc.T("BPM", "УД/МИН") + "</size>", DeltaText(dP, "F0", 2.4f * nm, _eP));
        _m[0].value.transform.localScale = Vector3.one * (1f + 0.07f * beat);
        _ecg.bpm = _sP;
        _ecg.color = _drift ? Amber : Color.Lerp(Cyan, Amber, act * 0.7f);
        _ecg.irregularity = _drift ? 0.8f : 0.15f * act;
        _ecg.amplitude = 0.36f + 0.08f * act;

        Status(kn, dU, 0.025f, 0.09f, out c, out w);
        SetMetric(_m[1], c, w, _sU.ToString("F2"), DeltaText(dU, "F2", 0.009f * nm, _eU));
        SetGauge(_m[1].gauge, Mathf.InverseLerp(PupilMin, PupilMax, _sU), kn ? Mathf.InverseLerp(PupilMin, PupilMax, _bU) : -1f,
            kn && _hasExp ? Mathf.InverseLerp(PupilMin, PupilMax, _bU + _eU) : -1f, c);

        int dl = Level(_sD, Tuning.SlowLatency, Tuning.LagLatency);
        Color dc = dl == 2 ? Red : (dl == 1 ? Amber : Green);
        string dw = dl == 2 ? Loc.T("LAG", "ЗАДЕРЖКА") : (dl == 1 ? Loc.T("SLOW", "МЕДЛЕННО") : Loc.T("NORMAL", "НОРМА"));
        SetMetric(_m[2], dc, dw, _sD.ToString("F2") + "<size=42%> " + Loc.T("s", "с") + "</size>",
            Loc.T("lag from ", "задержка от ") + Tuning.LagLatency.ToString("F1") + " " + Loc.T("s", "с"));
        SetGauge(_m[2].gauge, _sD / DelayMax, -1f, -1f, dc);

        Status(kn, dK, 0.15f, 0.7f, out c, out w);
        SetMetric(_m[3], c, w, _sK.ToString("F1") + "<size=42%> uS</size>", DeltaText(dK, "F1", 0.25f * nm, _eK));
        SetGauge(_m[3].gauge, Mathf.InverseLerp(3f, 9f, _sK), kn ? Mathf.InverseLerp(3f, 9f, _bK) : -1f,
            kn && _hasExp ? Mathf.InverseLerp(3f, 9f, _bK + _eK) : -1f, c);

        Status(kn, dB, 0.8f, 2.5f, out c, out w);
        SetMetric(_m[4], c, w, _sB.ToString("F0") + "<size=42%> " + Loc.T("br/min", "вд/мин") + "</size>", DeltaText(dB, "F1", 0.6f * nm, _eB));
        SetGauge(_m[4].gauge, Mathf.InverseLerp(10f, 26f, _sB), kn ? Mathf.InverseLerp(10f, 26f, _bB) : -1f,
            kn && _hasExp ? Mathf.InverseLerp(10f, 26f, _bB + _eB) : -1f, c);

        if (_irisImg != null)
            _irisImg.color = Color.Lerp(new Color(0.788f, 0.765f, 0.647f), new Color(0.557f, 0.29f, 0.224f), act);
        if (_ring1 != null) _ring1.localRotation = Quaternion.Euler(0f, 0f, -t * (14f + 40f * act));
        if (_ring2 != null) _ring2.localRotation = Quaternion.Euler(0f, 0f, t * 9f);

        Color lc = _drift ? Amber : Red;
        _liveDot.color = new Color(lc.r, lc.g, lc.b, 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * (_drift ? 12f : 4f))));
        SetT(_liveText, _drift ? Loc.T("SIGNAL DRIFT", "ПОМЕХИ") : Loc.T("Live", "ЭФИР"));
        _liveText.color = _drift ? Amber : TextDim;

        float vTarget = _drift ? 0.10f + 0.05f * Mathf.Sin(t * 7f) : 0f;
        Color vc = new Color(Amber.r, Amber.g, Amber.b, _vignette.color.a);
        vc.a = Mathf.Lerp(vc.a, vTarget, 1f - Mathf.Exp(-5f * dt));
        _vignette.color = vc;
    }

    private void SetMetric(Metric m, Color c, string word, string valueText, string deltaText)
    {
        if (m.lastStatus != word) { m.lastStatus = word; m.status.text = word; }
        m.status.color = c;
        m.statusBg.color = new Color(c.r, c.g, c.b, 0.16f);
        if (m.lastValue != valueText) { m.lastValue = valueText; m.value.text = valueText; }
        m.value.color = Color.Lerp(Color.white, c, 0.45f);
        if (m.lastDelta != deltaText) { m.lastDelta = deltaText; m.delta.text = deltaText; }
    }

    private void SetGauge(Gauge g, float v01, float base01, float exp01, Color c)
    {
        v01 = Mathf.Clamp01(v01);
        g.fill.anchorMax = new Vector2(Mathf.Max(0.02f, v01), 0.78f);
        g.fillImg.color = new Color(c.r, c.g, c.b, 0.85f);
        g.needle.anchorMin = new Vector2(v01, 0f);
        g.needle.anchorMax = new Vector2(v01, 1f);
        g.needle.anchoredPosition = Vector2.zero;
        SetTick(g.tickBase, base01);
        SetTick(g.tickExp, exp01);
    }

    private static void SetTick(RectTransform tick, float x)
    {
        bool on = x >= 0f;
        if (tick.gameObject.activeSelf != on) tick.gameObject.SetActive(on);
        if (!on) return;
        x = Mathf.Clamp01(x);
        tick.anchorMin = new Vector2(x, 0f);
        tick.anchorMax = new Vector2(x, 1f);
        tick.anchoredPosition = Vector2.zero;
    }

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
        _vignette = UiFx.Img(_canvasRt, "DriftVignette", UiFx.Vignette(), new Color(Amber.r, Amber.g, Amber.b, 0f));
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

    private RectTransform VPanel(Transform parent, string name, int l, int r, int t, int b, float spacing)
    {
        RectTransform rt = UiFx.Rect(name, parent);
        UiFx.Panel(rt, PanelBg, 22);
        var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(l, r, t, b);
        v.spacing = spacing;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        return rt;
    }

    private RectTransform Pill(Transform parent, out Image bg, out TMP_Text label, int size)
    {
        RectTransform pill = UiFx.Rect("Pill", parent);
        bg = UiFx.Panel(pill, new Color(0.788f, 0.765f, 0.647f, 0.1f), 11);
        var ph = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
        ph.padding = new RectOffset(12, 12, 3, 3);
        ph.childAlignment = TextAnchor.MiddleCenter;
        ph.childControlWidth = true;
        ph.childControlHeight = true;
        ph.childForceExpandWidth = false;
        ph.childForceExpandHeight = false;
        UiFx.Layout(pill.gameObject, minH: 24f, prefH: 24f);
        label = UiFx.Text(pill, "Text", size, TextAlignmentOptions.Center, Green, font);
        
        label.characterSpacing = 0f;
        label.enableWordWrapping = false;
        return pill;
    }

    private Button SmallBtn(Transform parent, string txt, float w, float h, int size, Color n, Color hv)
    {
        RectTransform rt = UiFx.Rect("Btn", parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UiFx.Rounded(10);
        img.type = Image.Type.Sliced;
        img.color = Color.white;
        img.raycastTarget = true;

        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock c = b.colors;
        c.normalColor = n;
        c.highlightedColor = hv;
        c.pressedColor = Color.Lerp(n, Color.black, 0.3f);
        c.selectedColor = n;
        c.disabledColor = new Color(0.09f, 0.09f, 0.071f, 0.5f);
        b.colors = c;

        UiFx.Layout(rt.gameObject, w, h, w, h);
        TMP_Text l = UiFx.Text(rt, "L", size, TextAlignmentOptions.Center, Color.white, font);
        
        l.enableWordWrapping = false;
        l.text = txt;
        UiFx.Stretch(l.rectTransform);
        rt.gameObject.AddComponent<UiButtonFx>();
        return b;
    }

    private Bar MakeBar(Transform parent, string label, float y)
    {
        At(parent, 28, y, 290, 34, PixelTheme.Dim).text = label;
        RectTransform bar = UiFx.Rect("Bar", parent);
        P(bar, 276, y - 10, 290, 20);
        PixelTheme.Frame(bar);
        var b = new Bar();
        b.fill = UiFx.Img(bar, "Fill", UiFx.Rounded(0), PixelTheme.Text);
        UiFx.Stretch(b.fill.rectTransform);
        b.val = At(parent, 572, y, 76, 28, PixelTheme.Text, TextAlignmentOptions.MidlineRight);
        b.val.fontSize = 22;
        return b;
    }

    private void BuildLeft()
    {
        _left = Box(_canvasRt, "Left", 36, 32, 668, 910);
        _caseP = _left;
        _dossP = _left;
        _caseTitle = At(_left, 28, 34, 380, 34, PixelTheme.Text);
        _timeText = At(_left, 420, 34, 220, 34, Amber, TextAlignmentOptions.MidlineRight);
        _bAg = MakeBar(_left, "Agitation", 99);
        _bRp = MakeBar(_left, "Trust", 143);
        _bCal = MakeBar(_left, "Calibration", 187);
        _hint = At(_left, 28, 243, 612, 64, Red);
        _hint.enableWordWrapping = true;
        _hint.enableAutoSizing = true;
        _hint.fontSizeMin = 16;
        _hint.fontSizeMax = 32;
        _hint.text = "No measurements yet. [H] manual";
        Line(_left, 281, 612);
        Caption(_left, 28, 302, "Dossier");
        Caption(_left, 331, 302, "Official");
        Caption(_left, 460, 302, "Said");
        _rowsRoot = UiFx.Rect("Rows", _left);
        P(_rowsRoot, 0, 318, 668, 432);
        _noteText = At(_left, 28, 776, 612, 44, Amber);
        _noteText.fontSize = 20;
        _chipsRow = UiFx.Rect("Chips", _left);
        P(_chipsRow, 56, 802, 560, 94);
    }

    private void Caption(Transform parent, float x, float y, string text)
    {
        TMP_Text t = At(parent, x, y, 160, 24, PixelTheme.Dim);
        t.fontSize = 20;
        t.text = text;
    }

    private void BuildChips(int total)
    {
        for (int i = _chipsRow.childCount - 1; i >= 0; i--)
        {
            _chipsRow.GetChild(i).gameObject.SetActive(false);
            Destroy(_chipsRow.GetChild(i).gameObject);
        }
        var hlg = _chipsRow.GetComponent<HorizontalLayoutGroup>();
        if (hlg != null) DestroyImmediate(hlg);
        var grid = _chipsRow.GetComponent<GridLayoutGroup>();
        if (grid == null) grid = _chipsRow.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(50f, 44f);
        grid.spacing = new Vector2(6f, 6f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 10;
        float rowsH = Mathf.CeilToInt(total / 10f) * 50f;
        UiFx.Layout(_chipsRow.gameObject, minH: rowsH, prefH: rowsH);
        _chipBg = new Image[total];
        _chipWord = new TMP_Text[total];
        for (int i = 0; i < total; i++)
        {
            RectTransform c = UiFx.Rect("Chip", _chipsRow);
            _chipBg[i] = UiFx.Panel(c, new Color(0.788f, 0.765f, 0.647f, 0.05f), 12);
            UiFx.Layout(c.gameObject, 48f, 50f, 48f, 50f);
            TMP_Text w = UiFx.Text(c, "Word", 15, TextAlignmentOptions.Center, TextDim, font);
            
            w.enableWordWrapping = false;
            w.text = "-";
            UiFx.Stretch(w.rectTransform);
            _chipWord[i] = w;
        }
    }

    private void BuildRows()
    {
        foreach (Transform child in _rowsRoot) Destroy(child.gameObject);
        _rows.Clear();
        for (int i = 0; i < _c.facts.Count; i++)
        {
            var r = new DRow { f = _c.facts[i] };
            RectTransform row = UiFx.Rect("Fact", _rowsRoot);
            P(row, 0, i * 72, 668, 72);
            r.label = At(row, 28, 18, 290, 34, PixelTheme.Dim);
            r.label.text = r.f.Label.Substring(0, 1) + r.f.Label.Substring(1).ToLower();
            r.label.enableAutoSizing = true;
            r.label.fontSizeMin = 18;
            r.label.fontSizeMax = 32;
            r.off = At(row, 331, 18, 125, 34, PixelTheme.Text);
            r.off.enableAutoSizing = true;
            r.off.fontSizeMin = 16;
            r.off.fontSizeMax = 32;
            r.claims = At(row, 460, 18, 190, 34, Amber);
            r.claims.enableAutoSizing = true;
            r.claims.fontSizeMin = 14;
            r.claims.fontSizeMax = 32;
            int idx = i;
            r.ask = Small(row, 331, "Ask");
            r.ver = Small(row, 434, "Check");
            r.flag = Small(row, 537, "Flag");
            r.ask.onClick.AddListener(() => Act(ActionKind.Ask, idx));
            r.ver.onClick.AddListener(() => Act(ActionKind.Verify, idx));
            FactDef fd = r.f;
            r.flag.onClick.AddListener(() => { if (_ds == null || !_ds.IsDone) fd.flagged = !fd.flagged; });
            _rows.Add(r);
        }
    }

    private Metric MakeMetric(string label, bool withHeart)
    {
        var m = new Metric();
        m.card = UiFx.Rect("Card", _bio);
        UiFx.Panel(m.card, CardBg, 16);
        var v = m.card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(16, 16, 8, 10);
        v.spacing = 4f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        RectTransform r1 = Row(m.card, 26f);
        if (withHeart)
        {
            _heart = UiFx.Img(r1, "Heart", UiFx.Circle(), Red);
            UiFx.Layout(_heart.gameObject, 18f, 18f, 18f, 18f);
            _ripple = UiFx.Img(_heart.transform, "Ripple", UiFx.Ring(0.10f), new Color(Red.r, Red.g, Red.b, 0f));
            UiFx.Stretch(_ripple.rectTransform);
        }
        TMP_Text l = UiFx.Text(r1, "Label", 19, TextAlignmentOptions.MidlineLeft, TextDim, font);
        l.text = label;
        l.characterSpacing = 0f;
        l.enableWordWrapping = false;
        UiFx.Layout(l.gameObject, flexW: 1f);
        Pill(r1, out m.statusBg, out m.status, 14);

        RectTransform r2 = Row(m.card, 48f);
        m.value = UiFx.Text(r2, "Value", 38, TextAlignmentOptions.MidlineLeft, Color.white, font);
        
        m.value.enableWordWrapping = false;
        UiFx.Layout(m.value.gameObject, flexW: 1f);
        m.delta = UiFx.Text(r2, "Delta", 17, TextAlignmentOptions.MidlineRight, TextDim, font);
        m.delta.enableWordWrapping = false;
        UiFx.Layout(m.delta.gameObject, minW: 250f, prefW: 250f);
        return m;
    }

    private Gauge MakeGauge(Transform parent, float warn01, float alarm01)
    {
        RectTransform holder = UiFx.Rect("Gauge", parent);
        UiFx.Layout(holder.gameObject, minH: 16f, prefH: 16f);
        UiFx.Panel(holder, new Color(0.788f, 0.765f, 0.647f, 0.05f), 8);

        if (warn01 > 0f)
        {
            MakeZone(holder, 0f, warn01, Green);
            MakeZone(holder, warn01, alarm01, Amber);
            MakeZone(holder, alarm01, 1f, Red);
        }

        var g = new Gauge();
        g.fillImg = UiFx.Img(holder, "Fill", UiFx.Rounded(5), Green, true);
        g.fill = g.fillImg.rectTransform;
        g.fill.anchorMin = new Vector2(0f, 0.22f);
        g.fill.anchorMax = new Vector2(0.02f, 0.78f);
        g.fill.offsetMin = Vector2.zero;
        g.fill.offsetMax = Vector2.zero;

        Image tb = UiFx.Img(holder, "TickBase", UiFx.Rounded(2), new Color(0.788f, 0.765f, 0.647f, 0.45f), true);
        g.tickBase = tb.rectTransform;
        g.tickBase.pivot = new Vector2(0.5f, 0.5f);
        g.tickBase.sizeDelta = new Vector2(3f, 6f);
        g.tickBase.gameObject.SetActive(false);

        Image te = UiFx.Img(holder, "TickExp", UiFx.Rounded(2), Amber, true);
        g.tickExp = te.rectTransform;
        g.tickExp.pivot = new Vector2(0.5f, 0.5f);
        g.tickExp.sizeDelta = new Vector2(4f, 12f);
        g.tickExp.gameObject.SetActive(false);

        Image nd = UiFx.Img(holder, "Needle", UiFx.Rounded(2), Color.white, true);
        g.needle = nd.rectTransform;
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

    private void BuildBio()
    {
        _bio = Box(_canvasRt, "Biometrics", 1396, 52, 492, 720);
        _m = new Metric[5];
        string[] names = { "Pulse", "Pupil", "Delay", "Skin", "Breath" };
        float[] ys = { 47, 111, 215, 319, 383 };
        for (int i = 0; i < 5; i++)
        {
            float y = ys[i];
            At(_bio, 28, y, 110, 34, PixelTheme.Dim).text = names[i];
            var m = new Metric();
            m.statusBg = UiFx.Img(_bio, "Status", UiFx.Rounded(0), Color.clear, true);
            P(m.statusBg.rectTransform, 138, y - 14, 108, 28);
            m.status = UiFx.Text(m.statusBg.transform, "S", 18, TextAlignmentOptions.Center, PixelTheme.Text, font);
            m.status.enableWordWrapping = false;
            m.status.enableAutoSizing = true;
            m.status.fontSizeMin = 10;
            m.status.fontSizeMax = 18;
            UiFx.Stretch(m.status.rectTransform);
            m.delta = At(_bio, 250, y, 108, 40, PixelTheme.Dim);
            m.delta.enableAutoSizing = true;
            m.delta.fontSizeMin = 10;
            m.delta.fontSizeMax = 17;
            m.value = At(_bio, 363, y, 120, 34, PixelTheme.Text);
            if (i > 0)
            {
                m.gauge = i == 2 ? MakeGauge(_bio, Tuning.SlowLatency / DelayMax, Tuning.LagLatency / DelayMax) : MakeGauge(_bio, 0f, 0f);
                P((RectTransform)m.gauge.fill.parent, 28, y + 20, 436, 16);
            }
            _m[i] = m;
        }
        Line(_bio, 165, 436);
        Line(_bio, 269, 436);
        _heart = UiFx.Img(_bio, "Heart", UiFx.Rounded(0), Red);
        P(_heart.rectTransform, 118, 40, 12, 12);
        _ripple = UiFx.Img(_heart.transform, "Ripple", UiFx.Ring(0.1f), Color.clear);
        UiFx.Stretch(_ripple.rectTransform);
        RectTransform ecg = UiFx.Rect("Ecg", _bio);
        P(ecg, 28, 436, 436, 64);
        _ecg = ecg.gameObject.AddComponent<EcgGraphic>();
        RectTransform eye = UiFx.Rect("Eye", _bio);
        P(eye, 28, 512, 436, 120);
        if (buildOwnEye) BuildEye(eye);
        _baseText = At(_bio, 28, 650, 436, 28, PixelTheme.Text, TextAlignmentOptions.Center);
        _baseText.enableAutoSizing = true;
        _baseText.fontSizeMin = 10;
        _baseText.fontSizeMax = 18;
        _baseText.text = "Baseline not measured yet";
        _liveDot = UiFx.Img(_bio, "Dot", UiFx.Rounded(0), Red);
        P(_liveDot.rectTransform, 28, 684, 12, 12);
        At(_bio, 50, 690, 260, 26, PixelTheme.Dim).text = "PUPIL-READER";
        _liveText = At(_bio, 264, 690, 200, 26, PixelTheme.Dim, TextAlignmentOptions.MidlineRight);
    }

    private void BuildEye(RectTransform holder)
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);

        Image ring1 = UiFx.Img(holder, "Ring1", UiFx.Ring(0.025f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f));
        UiFx.Anchor(ring1.rectTransform, mid, mid, Vector2.zero, new Vector2(116f, 116f));
        _ring1 = ring1.rectTransform;

        Image ring2 = UiFx.Img(holder, "Ring2", UiFx.Ring(0.012f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.25f));
        UiFx.Anchor(ring2.rectTransform, mid, mid, Vector2.zero, new Vector2(100f, 100f));
        _ring2 = ring2.rectTransform;

        Image eyeball = UiFx.Img(holder, "Eyeball", UiFx.Circle(), new Color(0.788f, 0.765f, 0.647f));
        UiFx.Anchor(eyeball.rectTransform, mid, mid, Vector2.zero, new Vector2(88f, 88f));

        _irisImg = UiFx.Img(eyeball.transform, "Iris", UiFx.Circle(), new Color(0.788f, 0.765f, 0.647f));
        UiFx.Anchor(_irisImg.rectTransform, mid, mid, Vector2.zero, new Vector2(58f, 58f));
        Image irisRing = UiFx.Img(_irisImg.transform, "IrisRing", UiFx.Ring(0.14f), new Color(0f, 0f, 0f, 0.35f));
        UiFx.Stretch(irisRing.rectTransform);

        Image pupil = UiFx.Img(eyeball.transform, "Pupil", UiFx.Circle(), new Color(0.047f, 0.047f, 0.039f));
        UiFx.Anchor(pupil.rectTransform, mid, mid, Vector2.zero, new Vector2(50f, 50f));
        Image glint = UiFx.Img(pupil.transform, "Glint", UiFx.Circle(), new Color(0.788f, 0.765f, 0.647f, 0.85f));
        UiFx.Anchor(glint.rectTransform, mid, mid, new Vector2(9f, 9f), new Vector2(8f, 8f));

        _eye = holder.gameObject.AddComponent<EyeBehaviour>();
        _eye.Bind(eyeball.rectTransform, _irisImg.rectTransform, pupil.rectTransform, null);
        _eye.IrisMoveRadius = 14f;
    }

    private void BuildDialogue()
    {
        _dialogue = UiFx.Rect("Dialogue", _canvasRt);
        _dialogue.anchorMin = new Vector2(0f, 0f);
        _dialogue.anchorMax = new Vector2(1f, 0f);
        _dialogue.pivot = new Vector2(0.5f, 0f);
        _dialogue.offsetMin = new Vector2(728f, 104f);
        _dialogue.offsetMax = new Vector2(-548f, 340f);
        UiFx.Panel(_dialogue, PanelBg, 22);

        _stripe = UiFx.Img(_dialogue, "Stripe", UiFx.Rounded(3), Cyan, true);
        RectTransform sr = _stripe.rectTransform;
        sr.anchorMin = new Vector2(0f, 0f);
        sr.anchorMax = new Vector2(0f, 1f);
        sr.pivot = new Vector2(0f, 0.5f);
        sr.sizeDelta = new Vector2(6f, -36f);
        sr.anchoredPosition = new Vector2(14f, 0f);

        _speakerPill = UiFx.Img(_dialogue, "Pill", UiFx.Rounded(18), new Color(0.788f, 0.765f, 0.647f, 0.15f), true);
        UiFx.Anchor(_speakerPill.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -22f), new Vector2(280f, 36f));
        _speakerText = UiFx.Text(_speakerPill.transform, "Text", 21, TextAlignmentOptions.Center, Cyan, font);
        
        _speakerText.characterSpacing = 0f;
        UiFx.Stretch(_speakerText.rectTransform);

        _dialogueText = UiFx.Text(_dialogue, "Text", 28, TextAlignmentOptions.TopLeft, TextMain, font);
        UiFx.Stretch(_dialogueText.rectTransform, 40f, 40f, 72f, 40f);

        _waitHint = UiFx.Text(_dialogue, "Hint", 19, TextAlignmentOptions.BottomRight, TextDim, font);
        _waitHint.text = Loc.T("[LMB] continue", "[ЛКМ] далее");
        UiFx.Anchor(_waitHint.rectTransform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 12f), new Vector2(300f, 28f));
        _waitHint.alpha = 0f;

        var anim = _dialogue.gameObject.AddComponent<UiPanelAnim>();
        anim.slideFrom = new Vector2(0f, -50f);
        anim.scaleFrom = 0.98f;
        anim.duration = 0.35f;
    }

    private void BuildQuestions()
    {
        _questions = UiFx.Rect("Questions", _canvasRt);
        UiFx.Anchor(_questions, Vector2.zero, Vector2.zero, new Vector2(728, 28), new Vector2(644, 0));
        Stack(_questions, 0, 20);
        _questions.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        TMP_Text header = UiFx.Text(_questions, "Header", 18, TextAlignmentOptions.MidlineLeft, PixelTheme.Dim, font);
        header.text = "Choose a question [1][2][3] or a tool. Each action costs 1 time";
        header.enableAutoSizing = true;
        header.fontSizeMin = 12;
        header.fontSizeMax = 18;
        UiFx.Layout(header.gameObject, minH: 24, prefH: 24);
        RectTransform box = UiFx.Rect("Box", _questions);
        UiFx.Panel(box, PixelTheme.Panel, 0);
        Stack(box, 12, 4);
        _qButtons = new Button[3];
        _qLabels = new TMP_Text[3];
        _qTags = new TMP_Text[3];
        for (int i = 0; i < 3; i++) _qButtons[i] = MakeQuestionCard(box, i);
        RectTransform bar = UiFx.Rect("Tools", _questions);
        UiFx.Layout(bar.gameObject, minH: 56, prefH: 56);
        _btnCal = Tool(bar, 0, 172, "[R] calibr.", false);
        _btnPrs = Tool(bar, 176, 144, "[P] press", false);
        _btnMan = Tool(bar, 324, 160, "[H] manual", false);
        _btnVer = Tool(bar, 488, 156, "[V] verdict", true);
        _btnCal.onClick.AddListener(() => Act(ActionKind.Calibrate, 0));
        _btnPrs.onClick.AddListener(() => Act(ActionKind.Pressure, 0));
        _btnMan.onClick.AddListener(() => _manual.gameObject.SetActive(!_manual.gameObject.activeSelf));
        _btnVer.onClick.AddListener(() => Act(ActionKind.Verdict, 0));
    }

    private Button MakeQuestionCard(Transform parent, int index)
    {
        RectTransform rt = UiFx.Rect("Question" + (index + 1), parent);
        var img = rt.gameObject.AddComponent<Image>();
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(18, 12, 8, 8);
        h.spacing = 14;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        UiFx.Layout(rt.gameObject, minH: 72);
        TMP_Text num = UiFx.Text(rt, "Num", 34, TextAlignmentOptions.MidlineLeft, PixelTheme.Text, font);
        num.text = (index + 1).ToString();
        UiFx.Layout(num.gameObject, 22, -1, 22);
        RectTransform col = UiFx.Rect("Col", rt);
        Stack(col, 0, 2);
        UiFx.Layout(col.gameObject, flexW: 1);
        _qTags[index] = UiFx.Text(col, "Tag", 16, TextAlignmentOptions.MidlineLeft, PixelTheme.Dim, font);
        TMP_Text label = UiFx.Text(col, "Label", 30, TextAlignmentOptions.MidlineLeft, PixelTheme.Text, font);
        label.enableAutoSizing = true;
        label.fontSizeMin = 22;
        label.fontSizeMax = 30;
        _qLabels[index] = label;
        btn.onClick.AddListener(() => Act(ActionKind.Question, index));
        rt.gameObject.AddComponent<UiButtonFx>();
        Plain(btn, Color.clear);
        return btn;
    }

    private static void P(RectTransform rt, float x, float y, float w, float h)
    {
        UiFx.Anchor(rt, new Vector2(0, 1), new Vector2(0, 1), new Vector2(x, -y), new Vector2(w, h));
    }

    private RectTransform Box(Transform parent, string name, float x, float y, float w, float h)
    {
        RectTransform rt = UiFx.Rect(name, parent);
        P(rt, x, y, w, h);
        UiFx.Panel(rt, PixelTheme.Panel, 0);
        return rt;
    }

    private TMP_Text At(Transform parent, float x, float cy, float w, float h, Color c, TextAlignmentOptions a = TextAlignmentOptions.MidlineLeft)
    {
        TMP_Text t = UiFx.Text(parent, "T", 34, a, c, font);
        t.enableWordWrapping = false;
        P(t.rectTransform, x, cy - h / 2, w, h);
        return t;
    }

    private void Line(Transform parent, float y, float w)
    {
        P(UiFx.Img(parent, "Line", null, PixelTheme.Line).rectTransform, 28, y, w, 4);
    }

    private void Stack(RectTransform rt, int pad, float spacing)
    {
        var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(pad, pad, pad, pad);
        v.spacing = spacing;
        v.childControlWidth = v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
    }

    private static void Plain(Button b, Color normal)
    {
        ColorBlock c = b.colors;
        c.normalColor = c.selectedColor = normal;
        c.disabledColor = normal * 0.7f;
        b.colors = c;
        Transform f = b.transform.Find("PixelFrame");
        if (f != null) f.gameObject.SetActive(false);
    }

    private Button Small(Transform parent, float x, string text)
    {
        Button b = SmallBtn(parent, text, 90, 44, 22, PixelTheme.Panel, PixelTheme.Text);
        P((RectTransform)b.transform, x, 0, 90, 44);
        return b;
    }

    private Button Tool(Transform parent, float x, float w, string text, bool red)
    {
        Button b = SmallBtn(parent, text, w, 56, 30, PixelTheme.Panel, PixelTheme.Text);
        P((RectTransform)b.transform, x, 0, w, 56);
        Plain(b, red ? PixelTheme.Red : Color.clear);
        return b;
    }

    private string Info(float delta, float exp, string fmt)
    {
        return (_baseKnown ? Signed(delta, fmt) : "--") + (_hasExp ? " exp " + Signed(exp, fmt) : "");
    }

    private void BuildFinal()
    {
        _final = UiFx.Rect("Verdict", _canvasRt);
        UiFx.Anchor(_final, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(90f, 0f), new Vector2(650f, 0f));
        UiFx.Panel(_final, new Color(0.09f, 0.09f, 0.071f, 0.94f), 26);

        var v = _final.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(30, 30, 24, 24);
        v.spacing = 12f;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = _final.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text title = UiFx.Text(_final, "Title", 48, TextAlignmentOptions.Center, Color.white, font);
        title.text = Loc.T("VERDICT", "ВЕРДИКТ");
        
        title.characterSpacing = 0f;
        UiFx.Layout(title.gameObject, minH: 60f, prefH: 60f);

        TMP_Text sub = UiFx.Text(_final, "Sub", 22, TextAlignmentOptions.Center, TextDim, font);
        sub.text = Loc.T("Flag real contradictions in the dossier, then decide.", "Отметьте реальные противоречия в досье, затем решайте.");
        UiFx.Layout(sub.gameObject, minH: 32f, prefH: 32f);

        RectTransform sumHolder = UiFx.Rect("Summary", _final);
        UiFx.Panel(sumHolder, new Color(0.788f, 0.765f, 0.647f, 0.05f), 16);
        UiFx.Layout(sumHolder.gameObject, minH: 360f, prefH: 360f);
        _summary = UiFx.Text(sumHolder, "Text", 20, TextAlignmentOptions.TopLeft, TextMain, font);
        _summary.enableWordWrapping = false;
        UiFx.Stretch(_summary.rectTransform, 22f, 22f, 14f, 10f);

        RectTransform btnRow = UiFx.Rect("Buttons", _final);
        var h = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 20f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        UiFx.Layout(btnRow.gameObject, minH: 110f, prefH: 110f);

        _replicantBtn = MakeBigButton(btnRow, Loc.T("REPLICANT", "РЕПЛИКАНТ"), Loc.T("A machine", "Машина"),
            new Color(0.557f, 0.29f, 0.224f, 1f), new Color(0.557f, 0.29f, 0.224f, 1f));
        _humanBtn = MakeBigButton(btnRow, Loc.T("HUMAN", "ЧЕЛОВЕК"), Loc.T("A living person", "Живой человек"),
            new Color(0.431f, 0.561f, 0.306f, 1f), new Color(0.431f, 0.561f, 0.306f, 1f));

        _tapeBtn = MakeBigButton(_final, Loc.T("ANALYZE VOICE  (-1 TIME)", "АНАЛИЗ ГОЛОСА  (-1 ВРЕМЯ)"), null,
            new Color(0.788f, 0.557f, 0.165f, 1f), new Color(0.788f, 0.557f, 0.165f, 1f));
        UiFx.Layout(_tapeBtn.gameObject, minH: 60f, prefH: 60f);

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
        c.disabledColor = new Color(0.09f, 0.09f, 0.071f, 0.6f);
        btn.colors = c;

        TMP_Text label = UiFx.Text(rt, "Label", subtitle != null ? 38 : 28, TextAlignmentOptions.Center, Color.white, font);
        
        label.characterSpacing = 0f;
        label.text = subtitle != null ? title + "\n<size=48%><color=#C9C3A5B0>" + subtitle + "</color></size>" : title;
        UiFx.Stretch(label.rectTransform);

        rt.gameObject.AddComponent<UiButtonFx>();
        return btn;
    }

    private void BuildOverlays()
    {
        _microRt = UiFx.Rect("Micro", _canvasRt);
        _microRt.pivot = new Vector2(0.5f, 0.5f);
        _microRt.sizeDelta = new Vector2(130f, 130f);
        Image halo = UiFx.Img(_microRt, "Halo", UiFx.Circle(), new Color(Red.r, Red.g, Red.b, 0.18f));
        UiFx.Stretch(halo.rectTransform);
        _microRing = UiFx.Img(_microRt, "Ring", UiFx.Ring(0.07f), Red);
        UiFx.Stretch(_microRing.rectTransform);
        _microRing.type = Image.Type.Filled;
        _microRing.fillMethod = Image.FillMethod.Radial360;
        _microRing.fillOrigin = (int)Image.Origin360.Top;
        _microRing.fillClockwise = false;
        TMP_Text bang = UiFx.Text(_microRt, "Mark", 64, TextAlignmentOptions.Center, Color.white, font);
        
        bang.text = "!";
        UiFx.Stretch(bang.rectTransform);
        _microRt.gameObject.SetActive(false);

        _floatText = UiFx.Text(_canvasRt, "Float", 38, TextAlignmentOptions.Center, Color.white, font);
        
        _floatText.characterSpacing = 0f;
        _floatText.enableWordWrapping = false;
        RectTransform fr = _floatText.rectTransform;
        fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 0.55f);
        fr.pivot = new Vector2(0.5f, 0.5f);
        fr.sizeDelta = new Vector2(900f, 70f);
        _floatGroup = _floatText.gameObject.AddComponent<CanvasGroup>();
        _floatGroup.alpha = 0f;
        _floatGroup.blocksRaycasts = false;
        _floatGroup.interactable = false;

        RectTransform banner = UiFx.Rect("Banner", _canvasRt);
        UiFx.Anchor(banner, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(900f, 70f));
        UiFx.Panel(banner, new Color(0.09f, 0.09f, 0.071f, 0.96f), 22);
        _bannerText = UiFx.Text(banner, "Text", 22, TextAlignmentOptions.Center, Amber, font);
        
        UiFx.Stretch(_bannerText.rectTransform, 20f, 20f, 0f, 0f);
        _bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
        _bannerGroup.alpha = 0f;
        _bannerGroup.blocksRaycasts = false;
        _bannerGroup.interactable = false;

        RectTransform calib = UiFx.Rect("Mini", _canvasRt);
        UiFx.Stretch(calib);
        Image dim = calib.gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.55f);
        dim.raycastTarget = true;
        _calibGroup = calib.gameObject.AddComponent<CanvasGroup>();
        SetGroup(_calibGroup, false);

        RectTransform panel = UiFx.Rect("Panel", calib);
        UiFx.Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 0f));
        UiFx.Panel(panel, new Color(0.09f, 0.09f, 0.071f, 0.97f), 26);
        var pv = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        pv.padding = new RectOffset(50, 50, 36, 36);
        pv.spacing = 18f;
        pv.childAlignment = TextAnchor.UpperCenter;
        pv.childControlWidth = true;
        pv.childControlHeight = true;
        pv.childForceExpandWidth = true;
        pv.childForceExpandHeight = false;
        var pf = panel.gameObject.AddComponent<ContentSizeFitter>();
        pf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        _miniTitle = UiFx.Text(panel, "Title", 42, TextAlignmentOptions.Center, Amber, font);
        
        _miniTitle.characterSpacing = 0f;
        UiFx.Layout(_miniTitle.gameObject, minH: 58f, prefH: 58f);

        _miniSub = UiFx.Text(panel, "Sub", 23, TextAlignmentOptions.Center, TextDim, font);
        UiFx.Layout(_miniSub.gameObject, minH: 64f, prefH: 64f);

        _miniBig = UiFx.Text(panel, "Big", 96, TextAlignmentOptions.Center, Cyan, font);
        
        _miniBig.enableWordWrapping = false;
        UiFx.Layout(_miniBig.gameObject, minH: 120f, prefH: 120f);

        _miniTrack = UiFx.Rect("Track", panel);
        UiFx.Panel(_miniTrack, new Color(0.788f, 0.765f, 0.647f, 0.07f), 16);
        UiFx.Layout(_miniTrack.gameObject, minH: 64f, prefH: 64f);

        _zoneImg = UiFx.Img(_miniTrack, "Zone", UiFx.Rounded(12), new Color(Green.r, Green.g, Green.b, 0.35f), true);
        _calibZone = _zoneImg.rectTransform;
        _calibZone.offsetMin = new Vector2(0f, 6f);
        _calibZone.offsetMax = new Vector2(0f, -6f);

        Image marker = UiFx.Img(_miniTrack, "Marker", UiFx.Rounded(3), Color.white, true);
        _calibMarker = marker.rectTransform;
        _calibMarker.pivot = new Vector2(0.5f, 0.5f);
        _calibMarker.sizeDelta = new Vector2(8f, 20f);
        _calibMarker.anchoredPosition = Vector2.zero;
        _calibMarker.anchorMin = _calibMarker.anchorMax = new Vector2(0f, 0.5f);

        _calibPips = UiFx.Rect("Pips", panel);
        var ph = _calibPips.gameObject.AddComponent<HorizontalLayoutGroup>();
        ph.spacing = 12f;
        ph.childAlignment = TextAnchor.MiddleCenter;
        ph.childControlWidth = false;
        ph.childControlHeight = false;
        ph.childForceExpandWidth = false;
        ph.childForceExpandHeight = false;
        UiFx.Layout(_calibPips.gameObject, minH: 28f, prefH: 28f);

        _calibFeedback = UiFx.Text(panel, "Feedback", 34, TextAlignmentOptions.Center, Color.white, font);
        
        _calibFeedback.characterSpacing = 0f;
        UiFx.Layout(_calibFeedback.gameObject, minH: 48f, prefH: 48f);
    }

    private void BuildManual()
    {
        _manual = UiFx.Rect("Manual", _canvasRt);
        UiFx.Anchor(_manual, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(90f, 0f), new Vector2(1000f, 0f));
        UiFx.Panel(_manual, new Color(0.09f, 0.09f, 0.071f, 0.985f), 26);
        var v = _manual.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(40, 40, 28, 28);
        v.spacing = 12f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = _manual.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text title = UiFx.Text(_manual, "Title", 36, TextAlignmentOptions.Left, Cyan, font);
        title.text = Loc.T("FIELD MANUAL   [H] close", "ПОЛЕВОЙ СПРАВОЧНИК   [H] закрыть");
        
        title.characterSpacing = 0f;
        UiFx.Layout(title.gameObject, minH: 48f, prefH: 48f);

        TMP_Text body = UiFx.Text(_manual, "Body", 22, TextAlignmentOptions.TopLeft, TextMain, font);
        body.text = Loc.T(
            "1. HUMANS react in proportion to the question: pulse, pupil, skin and breath rise together.\n" +
            "2. REPLICANTS copy pulse and pupil, but the SKIN stays dry and the BREATH too steady. Good mimics fake even that.\n" +
            "3. LAG above 1.5 s is a tell, unless the file notes TRAUMA and the question is about memory.\n" +
            "4. Everything weak at once: a stoic human. Only the pulse weak, resting pulse under 62, skin normal: beta-blocker.\n" +
            "5. Nervous humans: high baseline, big reactions, false tells. Empathy calms them, pressure makes it worse.\n" +
            "6. Under agitation a human's resting baseline climbs. Most replicants' baseline stays put.\n" +
            "7. Exact facts (age, district, floor, siblings, shift) are never wrong for an honest human. Years may be off by 1.\n" +
            "8. A LIAR repeats the same false fact every time, skin spikes, voice STRESS is high. A REPLICANT's memory drifts when asked again, voice SYNTH is high.\n" +
            "9. The dossier can hold a clerical error. CHECK the record before you flag it. False flags cost money.\n" +
            "10. Low CALIBRATION widens the error bars; below 45% readings are unreliable. Agitation 100% ends the interrogation with a fine.\n" +
            "11. If the medical note disclosed by the suspect contradicts the file, the file is forged: a REPLICANT.",
            "1. ЛЮДИ реагируют соразмерно вопросу: пульс, зрачок, кожа и дыхание растут вместе.\n" +
            "2. РЕПЛИКАНТЫ копируют пульс и зрачок, но КОЖА остаётся сухой, а ДЫХАНИЕ слишком ровным. Хорошие имитаторы подделывают и это.\n" +
            "3. ЗАДЕРЖКА больше 1.5 с это осечка, кроме случая, когда в деле ПСИХОТРАВМА, а вопрос про память.\n" +
            "4. Всё слабое сразу: стоик-человек. Слаб только пульс, пульс покоя ниже 62, кожа в норме: бета-блокатор.\n" +
            "5. Нервные люди: высокая норма, сильные реакции, ложные осечки. Эмпатия успокаивает, давление ухудшает.\n" +
            "6. При агитации пульс покоя у человека растёт. У большинства репликантов норма стоит на месте.\n" +
            "7. Точные факты (возраст, район, этаж, родные, смена) честный человек не путает. Стаж может отличаться на 1.\n" +
            "8. ЛГУН повторяет одну и ту же ложь, кожа скачет, СТРЕСС голоса высок. Память РЕПЛИКАНТА плывёт при повторном вопросе, СИНТЕЗ голоса высок.\n" +
            "9. В досье бывает ошибка клерка. ПРОВЕРЬ запись прежде чем отмечать. Ложные отметки стоят денег.\n" +
            "10. Низкая КАЛИБРОВКА расширяет погрешность, ниже 45% измерения ненадёжны. Агитация 100% прерывает допрос со штрафом.\n" +
            "11. Если заметка, раскрытая подозреваемым, противоречит досье, досье подделано: РЕПЛИКАНТ.");
        UiFx.Layout(body.gameObject, minH: 500f);
    }
}