using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class InterrogationUI : MonoBehaviour
{
    public const int Detective = 0;
    public const int Suspect = 1;

    [Header("Look")]
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private bool buildOwnEye = true;

    private const float PupilMin = 0.30f, PupilMax = 0.85f;
    private const float DelayMax = 3.5f;
    private const float PulseScale = 30f, PupilScale = 0.20f, DelayScale = 3f;

    private static readonly Color Cyan = new Color(0.25f, 0.85f, 1f);
    private static readonly Color Orange = new Color(1f, 0.55f, 0.35f);
    private static readonly Color Green = new Color(0.49f, 0.99f, 0.60f);
    private static readonly Color Red = new Color(1f, 0.42f, 0.42f);
    private static readonly Color Amber = new Color(1f, 0.78f, 0.34f);
    private static readonly Color Violet = new Color(0.72f, 0.55f, 1f);
    private static readonly Color PanelBg = new Color(0.03f, 0.05f, 0.08f, 0.90f);
    private static readonly Color TextMain = new Color(0.90f, 0.93f, 0.96f);
    private static readonly Color TextDim = new Color(0.55f, 0.60f, 0.67f);
    private static readonly Color CardBg = new Color(1f, 1f, 1f, 0.045f);

    private DialogueSystem _ds;
    private bool _bound;
    private GameObject _canvasGo;
    private RectTransform _canvasRt;

    private RectTransform _bio, _case, _dialogue, _questions, _final;

    private TMP_Text _dialogueText, _speakerText, _waitHint;
    private Image _speakerPill, _stripe;
    private bool _waiting;
    private int _speaker = -2;

    private Button[] _qButtons;
    private TMP_Text[] _qLabels, _qTags;
    private Button _replicantBtn, _humanBtn, _tapeBtn;
    private TMP_Text _summary;
    private System.Action<int> _onChosen;
    private bool _qLocked;

    private EyeBehaviour _eye;
    private Image _irisImg, _liveDot, _heart, _ripple, _vignette, _baseBg;
    private RectTransform _ring1, _ring2;
    private EcgGraphic _ecg;
    private TMP_Text _baseText, _liveText;
    private Metric _mPulse, _mPupil, _mDelay;

    private float _pulse = 75f, _pupil = 0.5f, _delay;
    private float _shownPulse = 75f, _shownPupil = 0.5f, _shownDelay;
    private float _basePulse = 75f, _basePupil = 0.5f;
    private bool _statsInit;
    private bool _drift;
    private bool _hasExp;
    private float _expPulse, _expPupil;
    private float _prevPhase;
    private float _beatT = 9f;

    private TMP_Text _caseTitle, _roundText, _readEmpty;
    private RectTransform _chipsRow, _readBody;
    private Image[] _chipBg;
    private TMP_Text[] _chipNum, _chipWord;
    private EvidenceState[] _ev = new EvidenceState[0];
    private int _round;
    private TMP_Text _rdTitle, _rdTag, _rdPill, _rdHint;
    private Image _rdPillBg;
    private MiniRow _rowPulse, _rowPupil, _rowDelay;

    private RectTransform _microRt;
    private Image _microRing;
    private bool _microActive;
    private float _microT, _microTime;
    private System.Action<bool> _microCb;
    private int _consumeFrame = -1;

    private CanvasGroup _floatGroup, _bannerGroup, _calibGroup;
    private TMP_Text _floatText, _bannerText, _calibTitle, _calibSub, _calibFeedback;
    private Coroutine _floatCo, _bannerCo;
    private RectTransform _calibZone, _calibMarker, _calibPips;
    private Image[] _pips;
    private bool _calibrating;

    private class Gauge
    {
        public RectTransform fill, needle, tickBase, tickExp;
        public Image fillImg, needleImg;
    }

    private class Metric
    {
        public RectTransform card;
        public Image cardBg, statusBg;
        public TMP_Text value, delta, status;
        public Gauge gauge;
        public string lastValue, lastDelta, lastStatus;
    }

    private class MiniRow
    {
        public RectTransform fill, mark;
        public Image fillImg;
        public TMP_Text value;
    }

    public bool ConsumesClick
    {
        get
        {
            if (_calibrating) return true;
            if (Time.frameCount == _consumeFrame) return true;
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
            default: return "-";
        }
    }

    private static string AnomalyInfo(Anomaly a)
    {
        switch (a)
        {
            case Anomaly.Lag: return Loc.T("The reaction came too late.", "Реакция пришла слишком поздно.");
            case Anomaly.Flat: return Loc.T("The reaction is far too weak for this question.", "Реакция слишком слабая для такого вопроса.");
            case Anomaly.Misfire: return Loc.T("Strong reaction to a harmless question.", "Сильная реакция на безобидный вопрос.");
            case Anomaly.Split: return Loc.T("Pulse and pupil disagree.", "Пульс и зрачок расходятся.");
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

    private static Color IntColor(int i)
    {
        return i <= 0 ? TextDim : (i == 1 ? Amber : Red);
    }

    private static string Hex(Color c)
    {
        return "#" + ColorUtility.ToHtmlStringRGB(c);
    }

    private static string Signed(float v, string fmt)
    {
        return (v >= 0f ? "+" : "") + v.ToString(fmt);
    }

    private static void SetGroup(CanvasGroup g, bool on)
    {
        g.alpha = on ? 1f : 0f;
        g.interactable = on;
        g.blocksRaycasts = on;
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
        BuildBio();
        BuildCase();
        BuildDialogue();
        BuildQuestions();
        BuildFinal();
        BuildOverlays();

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

    public void SetBaseline(float pulse, float pupil)
    {
        _basePulse = pulse;
        _basePupil = pupil;
        _baseText.text = Loc.T("BASELINE  ", "НОРМА СУБЪЕКТА  ") + Mathf.RoundToInt(pulse) + " " + Loc.T("BPM", "УД/МИН") + "  |  " + pupil.ToString("F2");
    }

    public void SetCaseInfo(string label, int rounds)
    {
        _caseTitle.text = Loc.T("CASE: ", "ДЕЛО: ") + label;
        BuildChips(rounds);
        SetRound(0, rounds);
    }

    public void SetRound(int round, int total)
    {
        _round = round;
        _roundText.text = Loc.T("ROUND ", "РАУНД ") + (round + 1) + " / " + total;
    }

    public void SetExpected(QuestionDef q)
    {
        _hasExp = q != null;
        if (q == null) return;
        _expPulse = Tuning.ExpectedPulse(q.intensity);
        _expPupil = Tuning.ExpectedPupil(q.intensity);
    }

    public void SetSignalUnreliable(bool unreliable)
    {
        _drift = unreliable;
    }

    public void SetEvidence(int round, EvidenceState state)
    {
        if (round < 0 || round >= _ev.Length) return;
        _ev[round] = state;
        StartCoroutine(UiFx.Punch(_chipBg[round].transform, 0.12f, 0.3f));
    }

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

    public void ShowQuestions(QuestionDef[] qs, System.Action<int> onChosen)
    {
        _onChosen = onChosen;
        _qLocked = false;
        for (int i = 0; i < _qButtons.Length; i++)
        {
            bool on = i < qs.Length;
            _qButtons[i].gameObject.SetActive(on);
            if (!on) continue;
            _qButtons[i].interactable = true;
            _qLabels[i].text = qs[i].text;
            _qTags[i].text = StimName(qs[i].type) + "  |  " + IntName(qs[i].intensity);
            _qTags[i].color = IntColor(qs[i].intensity);
        }
    }

    public void LockQuestions()
    {
        _qLocked = true;
        foreach (Button b in _qButtons) b.interactable = false;
    }

    private void Choose(int index)
    {
        if (_qLocked || _onChosen == null) return;
        LockQuestions();
        _onChosen(index);
    }

    public void ShowReading(int round, QuestionDef q, Reading rd)
    {
        _readEmpty.gameObject.SetActive(false);
        _readBody.gameObject.SetActive(true);

        _rdTitle.text = Loc.T("MEASUREMENT  R", "ИЗМЕРЕНИЕ  Р") + (round + 1);
        _rdTag.text = StimName(q.type) + "  |  " + IntName(q.intensity);
        _rdTag.color = IntColor(q.intensity);

        Color pc;
        string pw;
        switch (rd.State)
        {
            case EvidenceState.Confirmed: pc = Red; pw = Loc.T("CAUGHT", "ПОЙМАНО"); break;
            case EvidenceState.Anomaly: pc = Red; pw = Loc.T("TELL", "ОСЕЧКА"); break;
            case EvidenceState.Unreliable: pc = Violet; pw = Loc.T("UNRELIABLE", "НЕНАДЁЖНО"); break;
            default: pc = Green; pw = Loc.T("NORMAL", "НОРМА"); break;
        }
        _rdPill.text = pw;
        _rdPill.color = pc;
        _rdPillBg.color = new Color(pc.r, pc.g, pc.b, 0.16f);

        Anomaly tell = rd.TellToShow;
        bool pulseBad = false, pupilBad = false, delayBad = false;
        if (tell == Anomaly.Lag) delayBad = true;
        else if (tell == Anomaly.Flat || tell == Anomaly.Misfire) { pulseBad = true; pupilBad = true; }
        else if (tell == Anomaly.Split)
        {
            float pr = rd.expPulse > 0f ? rd.pulse / rd.expPulse : 1f;
            float ur = rd.expPupil > 0f ? rd.pupil / rd.expPupil : 1f;
            if (pr <= ur) pulseBad = true; else pupilBad = true;
        }

        string tilde = rd.unreliable ? "~" : "";
        Color neutral = rd.unreliable ? Amber : Cyan;

        FillRow(_rowPulse, rd.pulse / PulseScale, rd.expPulse / PulseScale, rd.expPulse > 0f,
            pulseBad ? Red : neutral,
            tilde + Signed(rd.pulse, "F0") + "<color=#7F8A96> / " + Signed(rd.expPulse, "F0") + "</color>");

        FillRow(_rowPupil, rd.pupil / PupilScale, rd.expPupil / PupilScale, rd.expPupil > 0f,
            pupilBad ? Red : neutral,
            tilde + Signed(rd.pupil, "F2") + "<color=#7F8A96> / " + Signed(rd.expPupil, "F2") + "</color>");

        Color dc = delayBad ? Red : (rd.latency >= Tuning.SlowLatency ? Amber : neutral);
        FillRow(_rowDelay, rd.latency / DelayScale, Tuning.LagLatency / DelayScale, true, dc,
            rd.latency.ToString("F2") + " " + Loc.T("s", "с") + "<color=#7F8A96> / " + Tuning.LagLatency.ToString("F1") + "</color>");

        _rdHint.text = BuildHint(rd);
        StartCoroutine(UiFx.Punch(_readBody, 0.03f, 0.25f));
    }

    private void FillRow(MiniRow r, float v, float mark, bool showMark, Color c, string text)
    {
        r.fill.anchorMax = new Vector2(Mathf.Clamp01(Mathf.Max(0.02f, v)), 1f);
        r.fillImg.color = c;
        r.mark.gameObject.SetActive(showMark);
        r.mark.anchorMin = new Vector2(Mathf.Clamp01(mark), 0f);
        r.mark.anchorMax = new Vector2(Mathf.Clamp01(mark), 1f);
        r.mark.anchoredPosition = Vector2.zero;
        r.value.text = text;
    }

    private string BuildHint(Reading rd)
    {
        Anomaly tell = rd.TellToShow;
        string red = Hex(Red), amber = Hex(Amber), green = Hex(Green), violet = Hex(Violet);

        if (rd.confirmed)
            return "<color=" + red + ">" + Loc.T("CAUGHT: ", "ПОЙМАНО: ") + AnomalyName(tell) + "</color>  " + AnomalyInfo(tell);
        if (rd.unreliable)
            return "<color=" + violet + ">" + Loc.T("UNRELIABLE: ", "НЕНАДЁЖНО: ") + "</color>" + Loc.T("the signal drifted, values are distorted.", "сигнал поплыл, значения искажены.");
        if (tell != Anomaly.None)
            return "<color=" + red + ">" + Loc.T("TELL: ", "ОСЕЧКА: ") + AnomalyName(tell) + "</color>  " + AnomalyInfo(tell);
        if (rd.latency >= Tuning.SlowLatency)
            return "<color=" + amber + ">" + Loc.T("SLOW: ", "МЕДЛЕННО: ") + "</color>" + Loc.T("hesitated, but within limits.", "замялся, но в пределах нормы.");
        if (rd.expPulse > 0f && rd.pulse / rd.expPulse < 0.7f)
            return "<color=" + amber + ">" + Loc.T("LOW: ", "СЛАБО: ") + "</color>" + Loc.T("weaker than expected, but within limits.", "слабее ожидаемого, но в пределах нормы.");
        return "<color=" + green + ">" + Loc.T("WITHIN HUMAN RANGE", "В ПРЕДЕЛАХ ЧЕЛОВЕЧЕСКОЙ НОРМЫ") + "</color>";
    }

    public void ShowMicro(float time, System.Action<bool> callback)
    {
        _microCb = callback;
        _microTime = time;
        _microT = 0f;
        _microActive = true;

        float x = Random.Range(0.36f, 0.64f);
        float y = Random.Range(0.52f, 0.84f);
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

    public IEnumerator RunCalibration(int attempts, float sweepTime, System.Action<int> done)
    {
        _calibrating = true;
        BuildPips(attempts);
        _calibFeedback.text = "";
        _calibZone.gameObject.SetActive(false);
        _calibMarker.anchorMin = _calibMarker.anchorMax = new Vector2(0f, 0.5f);
        SetGroup(_calibGroup, true);
        _calibGroup.alpha = 0f;
        yield return UiFx.Fade(_calibGroup, 0f, 1f, 0.25f);
        yield return new WaitForSecondsRealtime(0.7f);

        const float half = 0.07f;
        int hits = 0;
        for (int i = 0; i < attempts; i++)
        {
            float center = Random.Range(0.22f, 0.85f);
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
            _calibFeedback.text = hit ? Loc.T("<color=#7CFC9A>LOCKED</color>", "<color=#7CFC9A>ЗАХВАТ</color>") : Loc.T("<color=#FF6B6B>MISSED</color>", "<color=#FF6B6B>МИМО</color>");
            StartCoroutine(UiFx.Punch(_pips[i].transform, 0.5f, 0.3f));
            yield return new WaitForSecondsRealtime(0.45f);
        }

        yield return UiFx.Fade(_calibGroup, 1f, 0f, 0.25f);
        SetGroup(_calibGroup, false);
        _calibrating = false;
        if (done != null) done(hits);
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
            _pips[i] = UiFx.Img(_calibPips, "Pip", UiFx.Circle(), new Color(1f, 1f, 1f, 0.15f));
            UiFx.Layout(_pips[i].gameObject, 22f, 22f, 22f, 22f);
        }
    }

    public void SetEvidenceSummary(List<RoundResult> results)
    {
        int tells = 0, unreadable = 0;
        var sb = new StringBuilder();
        sb.AppendLine("<color=#7F8A96>" + Loc.T("ROUND", "РАУНД") + "<pos=10%>" + Loc.T("QUESTION", "ВОПРОС") + "<pos=46%>" + Loc.T("RESULT", "РЕЗУЛЬТАТ") + "</color>");

        foreach (RoundResult r in results)
        {
            Reading rd = r.reading;
            string res;
            switch (rd.State)
            {
                case EvidenceState.Confirmed:
                    tells++;
                    res = "<color=" + Hex(Red) + "><b>" + Loc.T("CAUGHT: ", "ПОЙМАНО: ") + AnomalyName(rd.confirmedTell) + "</b></color>";
                    break;
                case EvidenceState.Anomaly:
                    tells++;
                    res = "<color=" + Hex(Red) + ">" + Loc.T("TELL: ", "ОСЕЧКА: ") + AnomalyName(rd.anomaly) + "</color>";
                    break;
                case EvidenceState.Unreliable:
                    unreadable++;
                    res = "<color=" + Hex(Violet) + ">" + Loc.T("signal lost", "сигнал потерян") + "</color>";
                    break;
                default:
                    res = "<color=" + Hex(Green) + ">" + Loc.T("normal", "норма") + "</color>";
                    break;
            }
            sb.AppendLine("R" + (r.round + 1) + "<pos=10%>" + StimName(r.question.type) + " | " + IntName(r.question.intensity) + "<pos=46%>" + res);
        }

        Color tc = tells >= 2 ? Red : (tells == 1 ? Amber : Green);
        string foot = "<color=" + Hex(tc) + ">" + Loc.T("Tells: ", "Осечек: ") + tells + "</color>";
        if (unreadable > 0) foot += "     <color=" + Hex(Violet) + ">" + Loc.T("Unreadable: ", "Нечитаемо: ") + unreadable + "</color>";
        sb.AppendLine(foot);
        sb.Append("<size=75%><color=#7F8A96>" + Loc.T(
            "Two or more tells point to a replicant. A nervous human can fake one.",
            "Две и больше осечки указывают на репликанта. Нервный человек может дать ложную.") + "</color></size>");

        _summary.text = sb.ToString();
    }

    private static int Level(float v, float warn, float alarm)
    {
        return v >= alarm ? 2 : (v >= warn ? 1 : 0);
    }

    private void Update()
    {
        if (!_bound) return;
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;

        bool finalOn = _final.gameObject.activeSelf;
        if (_case.gameObject.activeSelf == finalOn) _case.gameObject.SetActive(!finalOn);

        if (!_calibrating && !_qLocked && _questions.gameObject.activeInHierarchy && _qButtons != null)
        {
            for (int i = 0; i < _qButtons.Length && i < 3; i++)
            {
                if ((Input.GetKeyDown(KeyCode.Alpha1 + i) || Input.GetKeyDown(KeyCode.Keypad1 + i))
                    && _qButtons[i].gameObject.activeSelf && _qButtons[i].interactable)
                    Choose(i);
            }
        }

        if (_waitHint != null)
            _waitHint.alpha = _waiting ? 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * 5f)) : 0f;

        UpdateMicro(dt);
        UpdateChips(t);

        if (!_bio.gameObject.activeInHierarchy)
        {
            _vignette.color = new Color(Amber.r, Amber.g, Amber.b, 0f);
            return;
        }

        UpdateBio(dt, t);
    }

    private void UpdateChips(float t)
    {
        if (_chipBg == null) return;
        for (int i = 0; i < _chipBg.Length; i++)
        {
            Color bg, num;
            string word;
            switch (_ev[i])
            {
                case EvidenceState.Normal: bg = new Color(Green.r, Green.g, Green.b, 0.18f); num = Green; word = Loc.T("OK", "НОРМА"); break;
                case EvidenceState.Anomaly: bg = new Color(Amber.r, Amber.g, Amber.b, 0.22f); num = Amber; word = Loc.T("TELL", "ОСЕЧКА"); break;
                case EvidenceState.Confirmed: bg = new Color(Red.r, Red.g, Red.b, 0.38f); num = Red; word = Loc.T("CAUGHT", "ПОЙМАНО"); break;
                case EvidenceState.Unreliable: bg = new Color(Violet.r, Violet.g, Violet.b, 0.20f); num = Violet; word = Loc.T("NOISE", "ПОМЕХИ"); break;
                default:
                    bool cur = i == _round;
                    bg = new Color(1f, 1f, 1f, cur ? 0.08f + 0.08f * (0.5f + 0.5f * Mathf.Sin(t * 5f)) : 0.06f);
                    num = cur ? Cyan : TextDim;
                    word = "-";
                    break;
            }
            _chipBg[i].color = bg;
            _chipNum[i].color = num;
            _chipWord[i].color = num;
            if (_chipWord[i].text != word) _chipWord[i].text = word;
        }
    }

    private void UpdateBio(float dt, float t)
    {
        float k = 1f - Mathf.Exp(-12f * dt);
        _shownPulse = Mathf.Lerp(_shownPulse, _pulse, k);
        _shownPupil = Mathf.Lerp(_shownPupil, _pupil, k);
        _shownDelay = Mathf.Lerp(_shownDelay, _delay, k);

        float dP = _shownPulse - _basePulse;
        float dU = _shownPupil - _basePupil;
        float act = Mathf.Clamp01(Mathf.Max(dP / 25f, dU / 0.14f));

        float ph = _ecg.Phase;
        if (_prevPhase < 0.245f && ph >= 0.245f) _beatT = 0f;
        _prevPhase = ph;
        _beatT += dt;

        float beat = Mathf.Exp(-Mathf.Pow((ph - 0.27f) / 0.07f, 2f));
        _heart.transform.localScale = Vector3.one * (1f + 0.45f * beat);
        _heart.color = Color.Lerp(new Color(1f, 0.35f, 0.4f), Red, act);

        float rk = Mathf.Clamp01(_beatT / 0.6f);
        _ripple.transform.localScale = Vector3.one * (1f + 1.2f * UiFx.EaseOutCubic(rk));
        _ripple.color = new Color(Red.r, Red.g, Red.b, (1f - rk) * 0.55f);

        Color pc;
        string pw;
        if (dP < 5f) { pc = Green; pw = Loc.T("STEADY", "РОВНО"); }
        else if (dP < 16f) { pc = Cyan; pw = Loc.T("REACTING", "РЕАКЦИЯ"); }
        else { pc = Amber; pw = Loc.T("SURGE", "ВСПЛЕСК"); }

        string expP = _hasExp ? "exp " + Signed(_expPulse, "F0") : "exp --";
        SetMetric(_mPulse, pc, pw,
            Mathf.RoundToInt(_shownPulse) + "<size=42%> " + Loc.T("BPM", "УД/МИН") + "</size>",
            Signed(dP, "F0") + " " + Loc.T("from base", "от нормы") + "\n<color=" + Hex(Amber) + ">" + expP + "</color>");
        _mPulse.value.transform.localScale = Vector3.one * (1f + 0.07f * beat);

        _ecg.bpm = _shownPulse;
        _ecg.color = _drift ? Amber : Color.Lerp(Cyan, Amber, act * 0.7f);
        _ecg.irregularity = _drift ? 0.8f : 0.15f * act;
        _ecg.amplitude = 0.36f + 0.08f * act;

        Color uc;
        string uw;
        if (dU < 0.025f) { uc = Green; uw = Loc.T("STEADY", "РОВНО"); }
        else if (dU < 0.09f) { uc = Cyan; uw = Loc.T("REACTING", "РЕАКЦИЯ"); }
        else { uc = Amber; uw = Loc.T("SURGE", "ВСПЛЕСК"); }

        string expU = _hasExp ? "exp " + Signed(_expPupil, "F2") : "exp --";
        SetMetric(_mPupil, uc, uw,
            _shownPupil.ToString("F2"),
            Signed(dU, "F2") + " " + Loc.T("from base", "от нормы") + "\n<color=" + Hex(Amber) + ">" + expU + "</color>");
        SetGauge(_mPupil.gauge,
            Mathf.InverseLerp(PupilMin, PupilMax, _shownPupil),
            Mathf.InverseLerp(PupilMin, PupilMax, _basePupil),
            _hasExp ? Mathf.InverseLerp(PupilMin, PupilMax, _basePupil + _expPupil) : -1f,
            uc);

        int dl = Level(_shownDelay, Tuning.SlowLatency, Tuning.LagLatency);
        Color dc = dl == 2 ? Red : (dl == 1 ? Amber : Green);
        string dw = dl == 2 ? Loc.T("LAG", "ЗАДЕРЖКА") : (dl == 1 ? Loc.T("SLOW", "МЕДЛЕННО") : Loc.T("NORMAL", "НОРМА"));
        SetMetric(_mDelay, dc, dw,
            _shownDelay.ToString("F2") + "<size=42%> " + Loc.T("s", "с") + "</size>",
            Loc.T("lag from ", "задержка от ") + Tuning.LagLatency.ToString("F1") + " " + Loc.T("s", "с"));
        SetGauge(_mDelay.gauge, _shownDelay / DelayMax, -1f, -1f, dc);

        if (_irisImg != null)
            _irisImg.color = Color.Lerp(new Color(0.20f, 0.70f, 0.90f), new Color(0.95f, 0.25f, 0.25f), act);
        if (_ring1 != null) _ring1.localRotation = Quaternion.Euler(0f, 0f, -t * (14f + 40f * act));
        if (_ring2 != null) _ring2.localRotation = Quaternion.Euler(0f, 0f, t * 9f);

        _liveDot.color = new Color(_drift ? Amber.r : Red.r, _drift ? Amber.g : Red.g, _drift ? Amber.b : Red.b, 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * (_drift ? 12f : 4f))));
        string live = _drift ? Loc.T("SIGNAL DRIFT", "ПОМЕХИ") : Loc.T("LIVE", "ЭФИР");
        if (_liveText.text != live) _liveText.text = live;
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

    private RectTransform Pill(Transform parent, out Image bg, out TMP_Text label, int size)
    {
        RectTransform pill = UiFx.Rect("Pill", parent);
        bg = UiFx.Panel(pill, new Color(1f, 1f, 1f, 0.1f), 11);
        var ph = pill.gameObject.AddComponent<HorizontalLayoutGroup>();
        ph.padding = new RectOffset(12, 12, 3, 3);
        ph.childAlignment = TextAnchor.MiddleCenter;
        ph.childControlWidth = true;
        ph.childControlHeight = true;
        ph.childForceExpandWidth = false;
        ph.childForceExpandHeight = false;
        UiFx.Layout(pill.gameObject, minH: 24f, prefH: 24f);
        label = UiFx.Text(pill, "Text", size, TextAlignmentOptions.Center, Green, font);
        label.fontStyle = FontStyles.Bold;
        label.characterSpacing = 2f;
        label.enableWordWrapping = false;
        return pill;
    }

    private void BuildBio()
    {
        _bio = UiFx.Rect("Biometrics", _canvasRt);
        UiFx.Anchor(_bio, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(500f, 0f));
        UiFx.Panel(_bio, PanelBg, 22);

        var v = _bio.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(22, 22, 16, 18);
        v.spacing = 10f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = _bio.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform head = Row(_bio, 28f);
        _liveDot = UiFx.Img(head, "Dot", UiFx.Circle(), Red);
        UiFx.Layout(_liveDot.gameObject, 14f, 14f, 14f, 14f);
        TMP_Text title = UiFx.Text(head, "Title", 22, TextAlignmentOptions.MidlineLeft, Cyan, font);
        title.text = "PUPIL-READER";
        title.characterSpacing = 4f;
        UiFx.Layout(title.gameObject, flexW: 1f);
        _liveText = UiFx.Text(head, "Live", 20, TextAlignmentOptions.MidlineRight, TextDim, font);
        _liveText.text = Loc.T("LIVE", "ЭФИР");
        _liveText.enableWordWrapping = false;
        UiFx.Layout(_liveText.gameObject, minW: 170f, prefW: 170f);

        RectTransform eyeHolder = UiFx.Rect("Eye", _bio);
        UiFx.Layout(eyeHolder.gameObject, minH: 170f, prefH: 170f);
        if (buildOwnEye) BuildEye(eyeHolder);

        RectTransform chip = UiFx.Rect("Baseline", _bio);
        _baseBg = UiFx.Panel(chip, new Color(1f, 1f, 1f, 0.07f), 14);
        UiFx.Layout(chip.gameObject, minH: 34f, prefH: 34f);
        _baseText = UiFx.Text(chip, "Text", 19, TextAlignmentOptions.Center, TextMain, font);
        _baseText.characterSpacing = 2f;
        _baseText.enableWordWrapping = false;
        UiFx.Stretch(_baseText.rectTransform);

        _mPulse = MakeMetric(Loc.T("PULSE", "ПУЛЬС"), true);
        RectTransform ecgRt = UiFx.Rect("Ecg", _mPulse.card);
        _ecg = ecgRt.gameObject.AddComponent<EcgGraphic>();
        _ecg.color = Cyan;
        UiFx.Layout(ecgRt.gameObject, minH: 60f, prefH: 60f);

        _mPupil = MakeMetric(Loc.T("PUPIL", "ЗРАЧОК"), false);
        _mPupil.gauge = MakeGauge(_mPupil.card, 0f, 0f);

        _mDelay = MakeMetric(Loc.T("RESPONSE DELAY", "ЗАДЕРЖКА ОТВЕТА"), false);
        _mDelay.gauge = MakeGauge(_mDelay.card, Tuning.SlowLatency / DelayMax, Tuning.LagLatency / DelayMax);

        var anim = _bio.gameObject.AddComponent<UiPanelAnim>();
        anim.slideFrom = new Vector2(90f, 0f);
        anim.duration = 0.5f;
    }

    private Metric MakeMetric(string label, bool withHeart)
    {
        var m = new Metric();

        m.card = UiFx.Rect("Card", _bio);
        m.cardBg = UiFx.Panel(m.card, CardBg, 16);
        var v = m.card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(18, 18, 10, 12);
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

        Pill(r1, out m.statusBg, out m.status, 15);

        RectTransform r2 = Row(m.card, 54f);
        m.value = UiFx.Text(r2, "Value", 46, TextAlignmentOptions.MidlineLeft, Color.white, font);
        m.value.fontStyle = FontStyles.Bold;
        m.value.enableWordWrapping = false;
        UiFx.Layout(m.value.gameObject, flexW: 1f);
        m.delta = UiFx.Text(r2, "Delta", 19, TextAlignmentOptions.MidlineRight, TextDim, font);
        m.delta.enableWordWrapping = false;
        UiFx.Layout(m.delta.gameObject, minW: 210f, prefW: 210f);

        return m;
    }

    private Gauge MakeGauge(Transform parent, float warn01, float alarm01)
    {
        RectTransform holder = UiFx.Rect("Gauge", parent);
        UiFx.Layout(holder.gameObject, minH: 18f, prefH: 18f);
        UiFx.Panel(holder, new Color(1f, 1f, 1f, 0.05f), 8);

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

        Image tb = UiFx.Img(holder, "TickBase", UiFx.Rounded(2), new Color(1f, 1f, 1f, 0.45f), true);
        g.tickBase = tb.rectTransform;
        g.tickBase.pivot = new Vector2(0.5f, 0.5f);
        g.tickBase.sizeDelta = new Vector2(3f, 6f);
        g.tickBase.gameObject.SetActive(false);

        Image te = UiFx.Img(holder, "TickExp", UiFx.Rounded(2), Amber, true);
        g.tickExp = te.rectTransform;
        g.tickExp.pivot = new Vector2(0.5f, 0.5f);
        g.tickExp.sizeDelta = new Vector2(4f, 12f);
        g.tickExp.gameObject.SetActive(false);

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

    private void BuildEye(RectTransform holder)
    {
        Vector2 mid = new Vector2(0.5f, 0.5f);

        Image ring1 = UiFx.Img(holder, "Ring1", UiFx.Ring(0.025f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f));
        UiFx.Anchor(ring1.rectTransform, mid, mid, Vector2.zero, new Vector2(160f, 160f));
        _ring1 = ring1.rectTransform;

        Image ring2 = UiFx.Img(holder, "Ring2", UiFx.Ring(0.012f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.25f));
        UiFx.Anchor(ring2.rectTransform, mid, mid, Vector2.zero, new Vector2(138f, 138f));
        _ring2 = ring2.rectTransform;

        Image eyeball = UiFx.Img(holder, "Eyeball", UiFx.Circle(), new Color(0.92f, 0.95f, 0.98f));
        UiFx.Anchor(eyeball.rectTransform, mid, mid, Vector2.zero, new Vector2(120f, 120f));

        _irisImg = UiFx.Img(eyeball.transform, "Iris", UiFx.Circle(), new Color(0.20f, 0.70f, 0.90f));
        UiFx.Anchor(_irisImg.rectTransform, mid, mid, Vector2.zero, new Vector2(77f, 77f));
        Image irisRing = UiFx.Img(_irisImg.transform, "IrisRing", UiFx.Ring(0.14f), new Color(0f, 0f, 0f, 0.35f));
        UiFx.Stretch(irisRing.rectTransform);

        Image pupil = UiFx.Img(eyeball.transform, "Pupil", UiFx.Circle(), new Color(0.02f, 0.02f, 0.03f));
        UiFx.Anchor(pupil.rectTransform, mid, mid, Vector2.zero, new Vector2(66f, 66f));
        Image glint = UiFx.Img(pupil.transform, "Glint", UiFx.Circle(), new Color(1f, 1f, 1f, 0.85f));
        UiFx.Anchor(glint.rectTransform, mid, mid, new Vector2(12f, 12f), new Vector2(10f, 10f));

        _eye = holder.gameObject.AddComponent<EyeBehaviour>();
        _eye.Bind(eyeball.rectTransform, _irisImg.rectTransform, pupil.rectTransform, null);
        _eye.IrisMoveRadius = 20f;
    }

    private void BuildChips(int total)
    {
        for (int i = _chipsRow.childCount - 1; i >= 0; i--)
        {
            _chipsRow.GetChild(i).gameObject.SetActive(false);
            Destroy(_chipsRow.GetChild(i).gameObject);
        }

        _chipBg = new Image[total];
        _chipNum = new TMP_Text[total];
        _chipWord = new TMP_Text[total];
        _ev = new EvidenceState[total];

        for (int i = 0; i < total; i++)
        {
            RectTransform c = UiFx.Rect("Chip", _chipsRow);
            _chipBg[i] = UiFx.Panel(c, new Color(1f, 1f, 1f, 0.06f), 14);
            UiFx.Layout(c.gameObject, 92f, 64f, 92f, 64f);

            TMP_Text n = UiFx.Text(c, "Num", 28, TextAlignmentOptions.Center, TextDim, font);
            n.fontStyle = FontStyles.Bold;
            n.text = (i + 1).ToString();
            n.rectTransform.anchorMin = new Vector2(0f, 0.38f);
            n.rectTransform.anchorMax = new Vector2(1f, 1f);
            n.rectTransform.offsetMin = Vector2.zero;
            n.rectTransform.offsetMax = Vector2.zero;
            _chipNum[i] = n;

            TMP_Text w = UiFx.Text(c, "Word", 13, TextAlignmentOptions.Center, TextDim, font);
            w.characterSpacing = 2f;
            w.enableWordWrapping = false;
            w.text = "-";
            w.rectTransform.anchorMin = new Vector2(0f, 0f);
            w.rectTransform.anchorMax = new Vector2(1f, 0.42f);
            w.rectTransform.offsetMin = Vector2.zero;
            w.rectTransform.offsetMax = Vector2.zero;
            _chipWord[i] = w;
        }
    }

    private void BuildCase()
    {
        _case = UiFx.Rect("Case", _canvasRt);
        UiFx.Anchor(_case, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(560f, 0f));
        UiFx.Panel(_case, PanelBg, 22);

        var v = _case.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(22, 22, 18, 20);
        v.spacing = 12f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = _case.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform head = Row(_case, 30f);
        _caseTitle = UiFx.Text(head, "Title", 22, TextAlignmentOptions.MidlineLeft, Cyan, font);
        _caseTitle.characterSpacing = 4f;
        _caseTitle.enableWordWrapping = false;
        UiFx.Layout(_caseTitle.gameObject, flexW: 1f);
        _roundText = UiFx.Text(head, "Round", 20, TextAlignmentOptions.MidlineRight, TextDim, font);
        _roundText.enableWordWrapping = false;
        UiFx.Layout(_roundText.gameObject, minW: 170f, prefW: 170f);

        _chipsRow = Row(_case, 66f);
        _chipsRow.GetComponent<HorizontalLayoutGroup>().spacing = 8f;

        Image div = UiFx.Img(_case, "Divider", null, new Color(1f, 1f, 1f, 0.08f));
        UiFx.Layout(div.gameObject, minH: 2f, prefH: 2f);

        _readEmpty = UiFx.Text(_case, "Empty", 21, TextAlignmentOptions.TopLeft, TextDim, font);
        _readEmpty.text = Loc.T("No measurements yet. Ask a question and watch how the body answers.", "Измерений пока нет. Задайте вопрос и следите, как отвечает тело.");
        UiFx.Layout(_readEmpty.gameObject, minH: 64f);

        _readBody = UiFx.Rect("Reading", _case);
        var rv = _readBody.gameObject.AddComponent<VerticalLayoutGroup>();
        rv.spacing = 8f;
        rv.childAlignment = TextAnchor.UpperLeft;
        rv.childControlWidth = true;
        rv.childControlHeight = true;
        rv.childForceExpandWidth = true;
        rv.childForceExpandHeight = false;

        RectTransform r1 = Row(_readBody, 30f);
        _rdTitle = UiFx.Text(r1, "Title", 20, TextAlignmentOptions.MidlineLeft, TextDim, font);
        _rdTitle.characterSpacing = 3f;
        _rdTitle.enableWordWrapping = false;
        UiFx.Layout(_rdTitle.gameObject, flexW: 1f);
        Pill(r1, out _rdPillBg, out _rdPill, 15);

        _rdTag = UiFx.Text(_readBody, "Tag", 20, TextAlignmentOptions.MidlineLeft, TextDim, font);
        _rdTag.characterSpacing = 2f;
        UiFx.Layout(_rdTag.gameObject, minH: 26f, prefH: 26f);

        _rowPulse = MakeMiniRow(_readBody, Loc.T("PULSE", "ПУЛЬС"));
        _rowPupil = MakeMiniRow(_readBody, Loc.T("PUPIL", "ЗРАЧОК"));
        _rowDelay = MakeMiniRow(_readBody, Loc.T("DELAY", "ЗАДЕРЖКА"));

        _rdHint = UiFx.Text(_readBody, "Hint", 22, TextAlignmentOptions.TopLeft, TextMain, font);
        UiFx.Layout(_rdHint.gameObject, minH: 60f);

        _readBody.gameObject.SetActive(false);

        var anim = _case.gameObject.AddComponent<UiPanelAnim>();
        anim.slideFrom = new Vector2(-90f, 0f);
        anim.duration = 0.5f;
    }

    private MiniRow MakeMiniRow(Transform parent, string name)
    {
        var m = new MiniRow();
        RectTransform row = Row(parent, 34f);

        TMP_Text n = UiFx.Text(row, "Name", 19, TextAlignmentOptions.MidlineLeft, TextDim, font);
        n.text = name;
        n.enableWordWrapping = false;
        UiFx.Layout(n.gameObject, 110f, 30f, 110f, 30f);

        RectTransform bar = UiFx.Rect("Bar", row);
        UiFx.Panel(bar, new Color(1f, 1f, 1f, 0.07f), 7);
        UiFx.Layout(bar.gameObject, minW: 60f, minH: 14f, prefH: 14f, flexW: 1f);

        Image fill = UiFx.Img(bar, "Fill", UiFx.Rounded(7), Cyan, true);
        m.fillImg = fill;
        m.fill = fill.rectTransform;
        m.fill.anchorMin = Vector2.zero;
        m.fill.anchorMax = new Vector2(0.02f, 1f);
        m.fill.offsetMin = Vector2.zero;
        m.fill.offsetMax = Vector2.zero;

        Image mark = UiFx.Img(bar, "Mark", UiFx.Rounded(2), Amber, true);
        m.mark = mark.rectTransform;
        m.mark.pivot = new Vector2(0.5f, 0.5f);
        m.mark.sizeDelta = new Vector2(4f, 10f);

        m.value = UiFx.Text(row, "Value", 21, TextAlignmentOptions.MidlineRight, Color.white, font);
        m.value.enableWordWrapping = false;
        UiFx.Layout(m.value.gameObject, 180f, 30f, 180f, 30f);
        return m;
    }

    private void BuildDialogue()
    {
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
        _qLabels = new TMP_Text[3];
        _qTags = new TMP_Text[3];
        for (int i = 0; i < 3; i++) _qButtons[i] = MakeQuestionCard(_questions, i);

        var anim = _questions.gameObject.AddComponent<UiPanelAnim>();
        anim.slideFrom = new Vector2(0f, -60f);
        anim.duration = 0.4f;
    }

    private Button MakeQuestionCard(Transform parent, int index)
    {
        RectTransform rt = UiFx.Rect("Question" + (index + 1), parent);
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

        var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(96, 30, 12, 14);
        v.spacing = 2f;
        v.childAlignment = TextAnchor.MiddleLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        UiFx.Layout(rt.gameObject, minH: 88f);

        TMP_Text tag = UiFx.Text(rt, "Tag", 17, TextAlignmentOptions.MidlineLeft, TextDim, font);
        tag.characterSpacing = 3f;
        tag.enableWordWrapping = false;
        UiFx.Layout(tag.gameObject, minH: 24f, prefH: 24f);
        _qTags[index] = tag;

        TMP_Text label = UiFx.Text(rt, "Label", 28, TextAlignmentOptions.MidlineLeft, TextMain, font);
        UiFx.Layout(label.gameObject, flexW: 1f, minH: 40f);
        _qLabels[index] = label;

        Image badge = UiFx.Img(rt, "Badge", UiFx.Rounded(12), new Color(Cyan.r, Cyan.g, Cyan.b, 0.18f), true);
        UiFx.Layout(badge.gameObject).ignoreLayout = true;
        RectTransform br = badge.rectTransform;
        br.anchorMin = br.anchorMax = new Vector2(0f, 0.5f);
        br.pivot = new Vector2(0f, 0.5f);
        br.anchoredPosition = new Vector2(22f, 0f);
        br.sizeDelta = new Vector2(54f, 54f);

        TMP_Text num = UiFx.Text(badge.transform, "Num", 30, TextAlignmentOptions.Center, Cyan, font);
        num.fontStyle = FontStyles.Bold;
        num.text = (index + 1).ToString();
        UiFx.Stretch(num.rectTransform);

        int captured = index;
        btn.onClick.AddListener(() => Choose(captured));

        rt.gameObject.AddComponent<UiButtonFx>();
        return btn;
    }

    private void BuildFinal()
    {
        _final = UiFx.Rect("Verdict", _canvasRt);
        UiFx.Anchor(_final, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100f, 0f));
        UiFx.Panel(_final, new Color(0.03f, 0.05f, 0.08f, 0.94f), 26);

        var v = _final.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(44, 44, 30, 30);
        v.spacing = 16f;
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
        UiFx.Layout(sumHolder.gameObject, minH: 300f, prefH: 300f);
        _summary = UiFx.Text(sumHolder, "Text", 24, TextAlignmentOptions.TopLeft, TextMain, font);
        _summary.enableWordWrapping = false;
        UiFx.Stretch(_summary.rectTransform, 26f, 26f, 16f, 12f);

        RectTransform btnRow = UiFx.Rect("Buttons", _final);
        var h = btnRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 24f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        UiFx.Layout(btnRow.gameObject, minH: 120f, prefH: 120f);

        _replicantBtn = MakeBigButton(btnRow, Loc.T("REPLICANT", "РЕПЛИКАНТ"), Loc.T("A machine", "Машина"),
            new Color(0.45f, 0.10f, 0.12f, 1f), new Color(0.80f, 0.20f, 0.24f, 1f));
        _humanBtn = MakeBigButton(btnRow, Loc.T("HUMAN", "ЧЕЛОВЕК"), Loc.T("A living person", "Живой человек"),
            new Color(0.08f, 0.35f, 0.18f, 1f), new Color(0.16f, 0.62f, 0.32f, 1f));

        _tapeBtn = MakeBigButton(_final, Loc.T("PLAY THE RECORDING", "ПРОСЛУШАТЬ ЗАПИСЬ"), null,
            new Color(0.40f, 0.30f, 0.06f, 1f), new Color(0.75f, 0.56f, 0.12f, 1f));
        UiFx.Layout(_tapeBtn.gameObject, minH: 66f, prefH: 66f);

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
        label.text = subtitle != null ? title + "\n<size=48%><color=#FFFFFFB0>" + subtitle + "</color></size>" : title;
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
        bang.fontStyle = FontStyles.Bold;
        bang.text = "!";
        UiFx.Stretch(bang.rectTransform);
        _microRt.gameObject.SetActive(false);

        _floatText = UiFx.Text(_canvasRt, "Float", 42, TextAlignmentOptions.Center, Color.white, font);
        _floatText.fontStyle = FontStyles.Bold;
        _floatText.characterSpacing = 4f;
        _floatText.enableWordWrapping = false;
        RectTransform fr = _floatText.rectTransform;
        fr.anchorMin = fr.anchorMax = new Vector2(0.5f, 0.45f);
        fr.pivot = new Vector2(0.5f, 0.5f);
        fr.sizeDelta = new Vector2(900f, 70f);
        _floatGroup = _floatText.gameObject.AddComponent<CanvasGroup>();
        _floatGroup.alpha = 0f;
        _floatGroup.blocksRaycasts = false;
        _floatGroup.interactable = false;

        RectTransform banner = UiFx.Rect("Banner", _canvasRt);
        UiFx.Anchor(banner, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -50f), new Vector2(780f, 70f));
        UiFx.Panel(banner, new Color(0.03f, 0.05f, 0.08f, 0.96f), 22);
        _bannerText = UiFx.Text(banner, "Text", 24, TextAlignmentOptions.Center, Amber, font);
        _bannerText.fontStyle = FontStyles.Bold;
        _bannerText.enableWordWrapping = false;
        UiFx.Stretch(_bannerText.rectTransform, 20f, 20f, 0f, 0f);
        _bannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
        _bannerGroup.alpha = 0f;
        _bannerGroup.blocksRaycasts = false;
        _bannerGroup.interactable = false;

        RectTransform calib = UiFx.Rect("Calibration", _canvasRt);
        UiFx.Stretch(calib);
        Image dim = calib.gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.55f);
        dim.raycastTarget = true;
        _calibGroup = calib.gameObject.AddComponent<CanvasGroup>();
        SetGroup(_calibGroup, false);

        RectTransform panel = UiFx.Rect("Panel", calib);
        UiFx.Anchor(panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 0f));
        UiFx.Panel(panel, new Color(0.03f, 0.05f, 0.08f, 0.97f), 26);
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

        _calibTitle = UiFx.Text(panel, "Title", 44, TextAlignmentOptions.Center, Amber, font);
        _calibTitle.text = Loc.T("SIGNAL DRIFT", "ПОМЕХИ В СИГНАЛЕ");
        _calibTitle.fontStyle = FontStyles.Bold;
        _calibTitle.characterSpacing = 6f;
        UiFx.Layout(_calibTitle.gameObject, minH: 60f, prefH: 60f);

        _calibSub = UiFx.Text(panel, "Sub", 24, TextAlignmentOptions.Center, TextDim, font);
        _calibSub.text = Loc.T("Click or press Space when the marker is inside the zone", "Нажми ЛКМ или Пробел, когда маркер в зоне");
        UiFx.Layout(_calibSub.gameObject, minH: 34f, prefH: 34f);

        RectTransform track = UiFx.Rect("Track", panel);
        UiFx.Panel(track, new Color(1f, 1f, 1f, 0.07f), 16);
        UiFx.Layout(track.gameObject, minH: 64f, prefH: 64f);

        Image zone = UiFx.Img(track, "Zone", UiFx.Rounded(12), new Color(Green.r, Green.g, Green.b, 0.35f), true);
        _calibZone = zone.rectTransform;
        _calibZone.offsetMin = new Vector2(0f, 6f);
        _calibZone.offsetMax = new Vector2(0f, -6f);

        Image marker = UiFx.Img(track, "Marker", UiFx.Rounded(3), Color.white, true);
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

        _calibFeedback = UiFx.Text(panel, "Feedback", 36, TextAlignmentOptions.Center, Color.white, font);
        _calibFeedback.fontStyle = FontStyles.Bold;
        _calibFeedback.characterSpacing = 5f;
        UiFx.Layout(_calibFeedback.gameObject, minH: 50f, prefH: 50f);
    }
}
