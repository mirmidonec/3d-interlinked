using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TutorialUI : MonoBehaviour
{
    public static bool IsActive { get; private set; }

    private const string PrefKey = "TutorialSeen2";

    public static bool ShouldShow(bool always)
    {
        return always || PlayerPrefs.GetInt(PrefKey, 0) == 0;
    }

    private class Step
    {
        public string title;
        public string body;
        public Func<RectTransform> target;
        public Action<RectTransform> demo;
        public Func<bool> canContinue;
        public string lockedHint;
    }

    private class KeyCap
    {
        public Image bg;
        public TMP_Text label;
        public Func<bool> down;
        public float lit;
    }

    private class Spinner
    {
        public RectTransform rt;
        public float speed;
    }

    private class DemoMeter
    {
        public Image[] fill = new Image[5];
        public TMP_Text[] val = new TMP_Text[5];
        public float[] cur = { 1f, 1f, 1f, 1f, 0.6f };
        public float[] tgt = { 1f, 1f, 1f, 1f, 0.6f };
        public TMP_Text caption;
    }

    private class DemoBar
    {
        public Image fill;
        public TMP_Text val;
        public float cur, tgt;
        public bool invert;
    }

    private static readonly Color Accent = new Color(0.40f, 0.76f, 0.67f);
    private static readonly Color Green = new Color(0.68f, 0.82f, 0.57f);
    private static readonly Color Red = new Color(0.86f, 0.39f, 0.38f);
    private static readonly Color Amber = new Color(0.89f, 0.70f, 0.43f);
    private static readonly Color PanelBg = new Color(0.035f, 0.045f, 0.06f, 0.97f);
    private static readonly Color TextMain = new Color(0.91f, 0.89f, 0.80f);
    private static readonly Color TextDim = new Color(0.57f, 0.62f, 0.60f);

    private static readonly float[][] Sig =
    {
        new[] { 1.0f, 1.0f, 1.0f, 1.0f, 0.6f },
        new[] { 0.9f, 0.9f, 0.1f, 0.1f, 0.8f },
        new[] { 0.3f, 0.3f, 0.3f, 0.5f, 0.7f },
        new[] { 0.2f, 1.0f, 1.0f, 1.0f, 0.6f },
        new[] { 1.2f, 1.1f, 2.0f, 1.2f, 1.4f }
    };

    private DayUI _ui;
    private PlayerController _player;
    private TMP_FontAsset _font;

    private GameObject _canvasGo;
    private RectTransform _canvasRt;
    private CanvasGroup _rootGroup;
    private readonly List<Step> _steps = new List<Step>();
    private readonly List<Behaviour> _locked = new List<Behaviour>();
    private int _index = -1;
    private bool _finished;

    private readonly Image[] _dim = new Image[4];
    private readonly Image[] _frame = new Image[4];
    private RectTransform _card, _demoRoot;
    private CanvasGroup _cardGroup;
    private TMP_Text _stepLabel, _title, _body, _hint, _nextLabel;
    private Button _next, _back, _skip;
    private Image[] _dots;
    private Rect _hole;
    private bool _hasTarget;
    private float _dimAlpha = 0.86f;

    private float _typed;
    private int _typeTotal;
    private bool _typing;

    private readonly List<KeyCap> _caps = new List<KeyCap>();
    private readonly List<Spinner> _spinners = new List<Spinner>();
    private readonly List<DemoBar> _bars = new List<DemoBar>();
    private DemoMeter _meter;
    private int _sigSeen;

    public IEnumerator Run(DayUI ui, PlayerController player, TMP_FontAsset font)
    {
        _ui = ui;
        _player = player;
        _font = font;

        BuildSteps();
        CreateCanvas();
        LockInput();
        IsActive = true;

        _rootGroup.alpha = 0f;
        GoTo(0);
        yield return UiFx.Fade(_rootGroup, 0f, 1f, 0.45f);

        while (!_finished) yield return null;

        yield return UiFx.Fade(_rootGroup, 1f, 0f, 0.35f);

        PlayerPrefs.SetInt(PrefKey, 1);
        PlayerPrefs.Save();
        UnlockInput();
        IsActive = false;
    }

    private void OnDestroy()
    {
        if (_canvasGo != null) Destroy(_canvasGo);
        if (IsActive)
        {
            UnlockInput();
            IsActive = false;
        }
    }

    private void LockInput()
    {
        _locked.Clear();

        PlayerInteract pi = FindObjectOfType<PlayerInteract>();
        if (pi != null)
        {
            pi.StopAllCoroutines();
            if (pi._interactionText != null)
            {
                pi._interactionText.text = "";
                pi._interactionText.gameObject.SetActive(false);
            }
            if (pi._guidText != null) pi._guidText.gameObject.SetActive(false);
        }

        Behaviour[] list =
        {
            _player,
            pi,
            FindObjectOfType<PlayerShoot>(),
            FindObjectOfType<InventoryManager>()
        };
        foreach (Behaviour b in list)
        {
            if (b != null && b.enabled)
            {
                b.enabled = false;
                _locked.Add(b);
            }
        }

        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = true;
    }

    private void UnlockInput()
    {
        foreach (Behaviour b in _locked)
            if (b != null) b.enabled = true;
        _locked.Clear();

        if (_player == null || !_player.IsDialogue)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void BuildSteps()
    {
        _steps.Clear();

        _steps.Add(new Step
        {
            title = Loc.T("WELCOME, DETECTIVE", "ДОБРО ПОЖАЛОВАТЬ, ДЕТЕКТИВ"),
            body = Loc.T(
                "Five nights. Every night one suspect. Some are human, some are not, and no single number will tell you which. You must build a case from many small clues, like a puzzle.",
                "Пять ночей. Каждую ночь один подозреваемый. Кто-то человек, кто-то нет, и ни одна цифра не скажет, кто именно. Дело нужно собирать из множества мелких улик, как головоломку.")
        });

        _steps.Add(new Step
        {
            title = Loc.T("EVERYTHING AT A GLANCE", "ВСЁ ВАЖНОЕ НА ВИДУ"),
            body = Loc.T(
                "Day, money, bullets, cassettes and mistakes are always here. A correct verdict earns money plus bonuses for good work. A wrong one costs money and one of three chances.",
                "День, деньги, патроны, кассеты и ошибки всегда здесь. Верный вердикт приносит деньги и бонусы за хорошую работу. Ошибка стоит денег и одной из трёх попыток."),
            target = () => _ui != null ? _ui.MetaRect : null
        });

        _steps.Add(new Step
        {
            title = Loc.T("OBJECTIVES", "ЗАДАНИЯ"),
            body = Loc.T(
                "This panel always tells you what to do next. Steps can be done in any order.",
                "Эта панель всегда подсказывает, что делать дальше. Шаги можно выполнять в любом порядке."),
            target = () => _ui != null ? _ui.QuestRect : null
        });

        _steps.Add(new Step
        {
            title = Loc.T("CONTROLS", "УПРАВЛЕНИЕ"),
            body = Loc.T(
                "Press the keys and buttons below, they light up. During the interrogation: 1 2 3 ask, R recalibrate, P pressure, V verdict, H field manual.",
                "Нажимайте клавиши и кнопки ниже, они загораются. Во время допроса: 1 2 3 вопрос, R калибровка, P давление, V вердикт, H справочник."),
            demo = BuildKeycaps
        });

        _steps.Add(new Step
        {
            title = Loc.T("PREPARE THE ROOM", "ПОДГОТОВКА К ДОПРОСУ"),
            body = Loc.T(
                "1. Look around: the notebook keeps records, a revolver lies on the desk.\n2. Insert a cassette into the recorder (RMB). It records the voice.\n3. Sit in the chair (RMB) and switch on the device (RMB).\nThe cassette must go in BEFORE the interrogation starts.",
                "1. Осмотрите комнату: блокнот хранит протоколы, на столе револьвер.\n2. Вставьте кассету в диктофон (ПКМ). Она запишет голос.\n3. Сядьте в кресло (ПКМ) и включите устройство (ПКМ).\nКассету нужно вставить ДО начала допроса."),
            demo = BuildCassette
        });

        _steps.Add(new Step
        {
            title = Loc.T("TIME IS YOUR BUDGET", "ВРЕМЯ ЭТО БЮДЖЕТ"),
            body = Loc.T(
                "Every action costs 1 TIME: a question, asking a dossier fact, checking a record, recalibrating, applying pressure. Time shrinks on later days. The chips show what you spent and what it found. Spend it where your doubts are.",
                "Каждое действие стоит 1 ВРЕМЕНИ: вопрос, факт из досье, проверка записи, калибровка, давление. В поздние дни времени меньше. Плашки показывают, на что вы потратили время и что нашли. Тратьте его там, где сомнения."),
            target = null,
            demo = BuildTimeDemo
        });

        _steps.Add(new Step
        {
            title = Loc.T("FIVE SENSORS", "ПЯТЬ ДАТЧИКОВ"),
            body = Loc.T(
                "Pulse, pupil, skin, breath and answer delay. The device shows what a HUMAN would do for each question (exp). Compare. Try each profile: learn what a real human looks like, what fools you, and what machines cannot fake.",
                "Пульс, зрачок, кожа, дыхание и задержка ответа. Прибор показывает, что сделал бы ЧЕЛОВЕК на такой вопрос (exp). Сравнивайте. Попробуйте каждый профиль: узнайте, как выглядит человек, что вас обманывает и что машина не подделает."),
            demo = BuildSigDemo,
            canContinue = () => (_sigSeen & 3) == 3,
            lockedHint = Loc.T("Try HUMAN and REPLICANT to continue", "Попробуйте ЧЕЛОВЕК и РЕПЛИКАНТ, чтобы продолжить")
        });

        _steps.Add(new Step
        {
            title = Loc.T("THE DOSSIER", "ДОСЬЕ"),
            body = Loc.T(
                "ASK a fact and compare the answer with the official value. Ask again later: a liar repeats the same lie, a replicant's memory drifts. Honest people may round YEARS by one. The file itself can contain a clerical error: CHECK a record before you FLAG a contradiction. False flags cost money.",
                "СПРОСИТЕ факт и сравните ответ с официальным значением. Спросите позже ещё раз: лгун повторяет ту же ложь, память репликанта плывёт. Честные люди могут округлить СТАЖ на единицу. В самом досье бывает ошибка клерка: ПРОВЕРЬТЕ запись прежде чем ОТМЕТИТЬ противоречие. Ложные отметки стоят денег."),
            demo = BuildDossierDemo
        });

        _steps.Add(new Step
        {
            title = Loc.T("AGITATION, TRUST, CALIBRATION", "АГИТАЦИЯ, ДОВЕРИЕ, КАЛИБРОВКА"),
            body = Loc.T(
                "Fear and moral questions raise AGITATION, empathy lowers it and builds TRUST. Agitation inflates a human's readings and drifts their resting baseline; 100% ends the interrogation with a fine. High trust makes them open up. Every reading wears down CALIBRATION, and low calibration means wide error bars.",
                "Страх и мораль повышают АГИТАЦИЮ, эмпатия снижает её и растит ДОВЕРИЕ. Агитация раздувает показания человека и сдвигает его норму покоя, 100% прерывает допрос со штрафом. Высокое доверие заставляет открыться. Каждое измерение изнашивает КАЛИБРОВКУ, а низкая калибровка расширяет погрешность."),
            demo = BuildResDemo
        });

        _steps.Add(new Step
        {
            title = Loc.T("MINI-GAMES", "МИНИ-ИГРЫ"),
            body = Loc.T(
                "Success gives information, failure takes something away.\nRECALIBRATE [R]: timing sweep. Win: exact next reading. Lose: noisy signal.\nPRESSURE [P]: hold the marker in the zone. Win: next reading exact and shows hidden tells. Lose: agitation up, trust down.\nCHECK: memorize a code. Win: true record. Lose: archive locked, extra time lost.\nMICRO-FLASH: click the red mark fast to confirm a tell. A false click irritates the suspect.",
                "Успех даёт информацию, провал что-то отнимает.\nКАЛИБРОВКА [R]: попади в зону. Успех: точное следующее измерение. Провал: шум.\nДАВЛЕНИЕ [P]: держи маркер в зоне. Успех: следующее измерение точное и вскроет скрытые осечки. Провал: агитация выше, доверие ниже.\nПРОВЕРКА: запомни код. Успех: истинная запись. Провал: архив закрыт, потеряно время.\nМИКРОВСПЫШКА: быстро кликни красную метку, чтобы подтвердить осечку. Ложный клик раздражает подозреваемого."),
            demo = null
        });

        _steps.Add(new Step
        {
            title = Loc.T("VOICE ANALYSIS", "АНАЛИЗ ГОЛОСА"),
            body = Loc.T(
                "With a cassette you can analyze the voice before the verdict (Play button or Tab). Tune the frequency until the wave is clean. Faster lock means smaller error. You get two numbers: SYNTH (machine voice) and STRESS (lying or fear). A liar is stressed but human. A replicant is synthetic but calm.",
                "Если была кассета, голос можно проанализировать перед вердиктом (кнопка или Tab). Настройте частоту, пока волна не станет чистой. Чем быстрее захват, тем меньше погрешность. Вы получите два числа: СИНТЕЗ (машинный голос) и СТРЕСС (ложь или страх). Лгун напряжён, но человек. Репликант синтетичен, но спокоен."),
            demo = BuildDialDemo
        });

        _steps.Add(new Step
        {
            title = Loc.T("FIELD MANUAL", "ПОЛЕВОЙ СПРАВОЧНИК"),
            body = Loc.T(
                "Press H any time. It lists the rules of what separates humans, liars, stoics, nervous people, beta-blocker patients and the different kinds of replicants. It never says who is in front of you. Combine at least three sources before you decide.",
                "Нажмите H в любой момент. Там правила, что отличает людей, лгунов, стоиков, нервных, принимающих бета-блокаторы и разные типы репликантов. Он никогда не скажет, кто перед вами. Сопоставьте минимум три источника, прежде чем решать.")
        });

        _steps.Add(new Step
        {
            title = Loc.T("THE VERDICT", "ВЕРДИКТ"),
            body = Loc.T(
                "When ready, or when time runs out, choose HUMAN or REPLICANT. Before that, flag the dossier rows that are real contradictions.\nA human must be released: walk up and press RMB.\nA replicant must be eliminated: take the revolver (RMB) and fire with LMB.",
                "Когда готовы или время вышло, выберите ЧЕЛОВЕК или РЕПЛИКАНТ. Перед этим отметьте строки досье с реальными противоречиями.\nЧеловека нужно отпустить: подойдите и нажмите ПКМ.\nРепликанта нужно устранить: возьмите револьвер (ПКМ) и стреляйте ЛКМ."),
            demo = BuildVerdictDemo
        });

        _steps.Add(new Step
        {
            title = Loc.T("MONEY AND THE SHOP", "ДЕНЬГИ И МАГАЗИН"),
            body = Loc.T(
                "Your pay depends on how you worked: evidence, thoroughness and spare time add money, false accusations and pressure fines take it. After each night comes the black market for bullets and cassettes.",
                "Оплата зависит от того, как вы работали: улики, тщательность и сэкономленное время добавляют деньги, ложные обвинения и штрафы за давление отнимают. После каждой ночи чёрный рынок: патроны и кассеты."),
            demo = BuildMoneyDemo
        });

        _steps.Add(new Step
        {
            title = Loc.T("GOOD LUCK", "УДАЧИ, ДЕТЕКТИВ"),
            body = Loc.T(
                "No clue is proof alone. A perfect answer is suspicious. A nervous answer is not guilt. Think.",
                "Ни одна улика сама по себе не доказательство. Слишком гладкий ответ подозрителен. Нервный ответ не вина. Думайте.")
        });
    }

    private void GoTo(int i)
    {
        _index = Mathf.Clamp(i, 0, _steps.Count - 1);
        Step s = _steps[_index];

        _caps.Clear();
        _spinners.Clear();
        _bars.Clear();
        _meter = null;
        for (int k = _demoRoot.childCount - 1; k >= 0; k--)
            Destroy(_demoRoot.GetChild(k).gameObject);
        _demoRoot.gameObject.SetActive(s.demo != null);
        if (s.demo != null) s.demo(_demoRoot);

        _stepLabel.text = (_index + 1).ToString("00") + " / " + _steps.Count.ToString("00");
        _title.text = s.title;
        _body.text = s.body;
        _body.ForceMeshUpdate();
        _typeTotal = _body.textInfo.characterCount;
        _body.maxVisibleCharacters = 0;
        _typed = 0f;
        _typing = true;

        _nextLabel.text = _index == _steps.Count - 1 ? Loc.T("START", "НАЧАТЬ") : Loc.T("NEXT", "ДАЛЬШЕ");
        _back.gameObject.SetActive(_index > 0);

        for (int k = 0; k < _dots.Length; k++)
        {
            bool cur = k == _index;
            _dots[k].color = cur ? Accent : new Color(1f, 1f, 1f, k < _index ? 0.45f : 0.18f);
            _dots[k].rectTransform.sizeDelta = cur ? new Vector2(26f, 10f) : new Vector2(10f, 10f);
        }

        StopCoroutine("CardIn");
        StartCoroutine("CardIn");
    }

    private IEnumerator CardIn()
    {
        RectTransform rt = _card;
        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.unscaledDeltaTime;
            float k = UiFx.EaseOutCubic(t / 0.35f);
            _cardGroup.alpha = k;
            rt.anchoredPosition = new Vector2(0f, 40f + Mathf.Lerp(-26f, 0f, k));
            yield return null;
        }
        _cardGroup.alpha = 1f;
        rt.anchoredPosition = new Vector2(0f, 40f);
    }

    private void CompleteTyping()
    {
        _typing = false;
        _body.maxVisibleCharacters = 99999;
    }

    private void OnNext()
    {
        if (_typing) { CompleteTyping(); return; }

        Step s = _steps[_index];
        if (s.canContinue != null && !s.canContinue())
        {
            StartCoroutine(UiFx.Shake((RectTransform)_next.transform, 8f, 0.3f));
            return;
        }

        if (_index >= _steps.Count - 1) { _finished = true; return; }
        GoTo(_index + 1);
    }

    private void OnBack()
    {
        if (_index > 0) GoTo(_index - 1);
    }

    private void OnSkip()
    {
        _finished = true;
    }

    private void Update()
    {
        if (_canvasGo == null || _index < 0) return;
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            OnNext();
        if (Input.GetKeyDown(KeyCode.Backspace)) OnBack();

        if (_typing)
        {
            _typed += dt * 160f;
            int n = Mathf.FloorToInt(_typed);
            if (n >= _typeTotal) CompleteTyping();
            else _body.maxVisibleCharacters = n;
        }

        Step step = _steps[_index];
        bool ready = !_typing && (step.canContinue == null || step.canContinue());
        _nextLabel.alpha = ready ? 1f : 0.5f;
        string hint = (!_typing && !ready) ? step.lockedHint : (_typing ? Loc.T("[LMB] show all", "[ЛКМ] показать весь текст") : Loc.T("[Space] next   [Backspace] back", "[Пробел] дальше   [Backspace] назад"));
        if (_hint.text != hint) _hint.text = hint;

        UpdateSpotlight(step, dt, t);
        UpdateDemo(dt, t);
    }

    private void UpdateSpotlight(Step step, float dt, float t)
    {
        RectTransform target = step.target != null ? step.target() : null;
        Rect want;
        bool has = target != null && target.gameObject.activeInHierarchy;
        if (has) want = TargetRect(target, 14f);
        else want = new Rect(0f, 0f, 0f, 0f);

        if (has && !_hasTarget) _hole = new Rect(want.center.x, want.center.y, 0f, 0f);
        _hasTarget = has;

        float k = 1f - Mathf.Exp(-10f * dt);
        _hole = new Rect(
            Mathf.Lerp(_hole.xMin, want.xMin, k),
            Mathf.Lerp(_hole.yMin, want.yMin, k),
            Mathf.Lerp(_hole.width, want.width, k),
            Mathf.Lerp(_hole.height, want.height, k));

        _dimAlpha = Mathf.Lerp(_dimAlpha, has ? 0.78f : 0.88f, k);
        Color dc = new Color(0.01f, 0.02f, 0.04f, _dimAlpha);

        Rect cr = _canvasRt.rect;
        SetRect(_dim[0], cr.xMin, _hole.yMax, cr.width, cr.yMax - _hole.yMax, dc);
        SetRect(_dim[1], cr.xMin, cr.yMin, cr.width, _hole.yMin - cr.yMin, dc);
        SetRect(_dim[2], cr.xMin, _hole.yMin, _hole.xMin - cr.xMin, _hole.height, dc);
        SetRect(_dim[3], _hole.xMax, _hole.yMin, cr.xMax - _hole.xMax, _hole.height, dc);

        float pulse = 0.55f + 0.45f * Mathf.Sin(t * 4f);
        Color fc = new Color(Accent.r, Accent.g, Accent.b, has ? pulse : 0f);
        const float th = 3f;
        SetRect(_frame[0], _hole.xMin - th, _hole.yMax - th * 0.5f, _hole.width + th * 2f, th, fc);
        SetRect(_frame[1], _hole.xMin - th, _hole.yMin - th * 0.5f, _hole.width + th * 2f, th, fc);
        SetRect(_frame[2], _hole.xMin - th * 0.5f, _hole.yMin, th, _hole.height, fc);
        SetRect(_frame[3], _hole.xMax - th * 0.5f, _hole.yMin, th, _hole.height, fc);
    }

    private static void SetRect(Image img, float x, float y, float w, float h, Color c)
    {
        RectTransform rt = img.rectTransform;
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = new Vector2(Mathf.Max(0f, w), Mathf.Max(0f, h));
        img.color = c;
    }

    private Rect TargetRect(RectTransform t, float pad)
    {
        Vector3[] c = new Vector3[4];
        t.GetWorldCorners(c);
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(null, c[i]);
            Vector2 lp;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, sp, null, out lp);
            minX = Mathf.Min(minX, lp.x);
            minY = Mathf.Min(minY, lp.y);
            maxX = Mathf.Max(maxX, lp.x);
            maxY = Mathf.Max(maxY, lp.y);
        }
        return Rect.MinMaxRect(minX - pad, minY - pad, maxX + pad, maxY + pad);
    }

    private void UpdateDemo(float dt, float t)
    {
        foreach (KeyCap k in _caps)
        {
            bool down = k.down();
            k.lit = down ? 1f : Mathf.MoveTowards(k.lit, 0f, dt * 2.5f);
            k.bg.color = Color.Lerp(new Color(1f, 1f, 1f, 0.09f), new Color(Accent.r, Accent.g, Accent.b, 0.9f), k.lit);
            k.label.color = Color.Lerp(TextMain, new Color(0.02f, 0.05f, 0.08f), k.lit);
            if (down) k.bg.transform.localScale = Vector3.one * 0.94f;
            else k.bg.transform.localScale = Vector3.Lerp(k.bg.transform.localScale, Vector3.one, 1f - Mathf.Exp(-14f * dt));
        }

        foreach (Spinner s in _spinners)
            s.rt.localRotation = Quaternion.Euler(0f, 0f, s.rt.localEulerAngles.z + s.speed * dt);

        foreach (DemoBar b in _bars)
        {
            b.cur = Mathf.Lerp(b.cur, b.tgt, 1f - Mathf.Exp(-6f * dt));
            float n = Mathf.Clamp01(b.cur / 100f);
            float bad = b.invert ? 1f - n : n;
            Color c = b.invert ? Color.Lerp(Red, Green, n) : (b.val.name == "Trust" ? Accent : Color.Lerp(Green, Red, n));
            b.fill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, n), 1f);
            b.fill.color = c;
            b.val.text = Mathf.RoundToInt(b.cur) + "%";
            b.val.color = c;
        }

        if (_meter != null)
        {
            float k = 1f - Mathf.Exp(-6f * dt);
            for (int i = 0; i < 5; i++)
            {
                _meter.cur[i] = Mathf.Lerp(_meter.cur[i], _meter.tgt[i], k);
                float v = _meter.cur[i];
                Color c;
                string text;
                float fill;
                if (i < 4)
                {
                    c = v < 0.35f ? Red : (v < 0.7f ? Amber : (v > 1.6f ? Amber : Green));
                    text = Mathf.RoundToInt(v * 100f) + "% " + Loc.T("of exp", "от exp");
                    fill = v / 2f;
                }
                else
                {
                    c = v >= 1.5f ? Red : (v >= 1.2f ? Amber : Green);
                    text = v.ToString("F2") + " " + Loc.T("s", "с");
                    fill = v / 3.5f;
                }
                _meter.fill[i].rectTransform.anchorMax = new Vector2(Mathf.Max(0.03f, Mathf.Clamp01(fill)), 1f);
                _meter.fill[i].color = c;
                _meter.val[i].text = text;
                _meter.val[i].color = c;
            }
        }
    }

    private RectTransform HRow(Transform parent, float spacing, float height)
    {
        RectTransform rt = UiFx.Rect("Row", parent);
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        UiFx.Layout(rt.gameObject, minH: height, prefH: height);
        return rt;
    }

    private RectTransform VCol(Transform parent, float spacing)
    {
        RectTransform rt = UiFx.Rect("Col", parent);
        var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = false;
        v.childForceExpandHeight = false;
        return rt;
    }

    private void KeyGroup(Transform row, string desc, string[] labels, Func<bool>[] downs, float capW)
    {
        RectTransform col = VCol(row, 6f);
        RectTransform caps = HRow(col, 8f, 56f);
        for (int i = 0; i < labels.Length; i++)
        {
            RectTransform cap = UiFx.Rect("Cap", caps);
            Image bg = UiFx.Panel(cap, new Color(1f, 1f, 1f, 0.09f), 12);
            UiFx.Layout(cap.gameObject, capW, 56f, capW, 56f);
            TMP_Text l = UiFx.Text(cap, "Label", 22, TextAlignmentOptions.Center, TextMain, _font);
            l.fontStyle = FontStyles.Bold;
            l.text = labels[i];
            l.enableWordWrapping = false;
            UiFx.Stretch(l.rectTransform);
            _caps.Add(new KeyCap { bg = bg, label = l, down = downs[i] });
        }
        TMP_Text d = UiFx.Text(col, "Desc", 17, TextAlignmentOptions.Center, TextDim, _font);
        d.text = desc;
        d.enableWordWrapping = false;
        UiFx.Layout(d.gameObject, minH: 22f, prefH: 22f);
    }

    private void BuildKeycaps(RectTransform root)
    {
        RectTransform row = HRow(root, 30f, 90f);
        KeyGroup(row, Loc.T("Walk", "Ходьба"), new[] { "W", "A", "S", "D" },
            new Func<bool>[] { () => Input.GetKey(KeyCode.W), () => Input.GetKey(KeyCode.A), () => Input.GetKey(KeyCode.S), () => Input.GetKey(KeyCode.D) }, 56f);
        KeyGroup(row, Loc.T("Inspect / fire", "Осмотр / выстрел"), new[] { Loc.T("LMB", "ЛКМ") },
            new Func<bool>[] { () => Input.GetMouseButton(0) }, 84f);
        KeyGroup(row, Loc.T("Use / take", "Использовать"), new[] { Loc.T("RMB", "ПКМ") },
            new Func<bool>[] { () => Input.GetMouseButton(1) }, 84f);
        KeyGroup(row, Loc.T("Zoom", "Приблизить"), new[] { "Z" },
            new Func<bool>[] { () => Input.GetKey(KeyCode.Z) }, 56f);
        KeyGroup(row, Loc.T("Put away / stand", "Убрать / встать"), new[] { "Q" },
            new Func<bool>[] { () => Input.GetKey(KeyCode.Q) }, 56f);

        RectTransform row2 = HRow(root, 30f, 90f);
        KeyGroup(row2, Loc.T("Ask", "Вопрос"), new[] { "1", "2", "3" },
            new Func<bool>[] { () => Input.GetKey(KeyCode.Alpha1), () => Input.GetKey(KeyCode.Alpha2), () => Input.GetKey(KeyCode.Alpha3) }, 56f);
        KeyGroup(row2, Loc.T("Recalibrate", "Калибровка"), new[] { "R" }, new Func<bool>[] { () => Input.GetKey(KeyCode.R) }, 56f);
        KeyGroup(row2, Loc.T("Pressure", "Давление"), new[] { "P" }, new Func<bool>[] { () => Input.GetKey(KeyCode.P) }, 56f);
        KeyGroup(row2, Loc.T("Verdict", "Вердикт"), new[] { "V" }, new Func<bool>[] { () => Input.GetKey(KeyCode.V) }, 56f);
        KeyGroup(row2, Loc.T("Manual", "Справочник"), new[] { "H" }, new Func<bool>[] { () => Input.GetKey(KeyCode.H) }, 56f);
    }

    private void BuildCassette(RectTransform root)
    {
        RectTransform body = UiFx.Rect("Cassette", root);
        UiFx.Panel(body, new Color(0.78f, 0.58f, 0.16f, 1f), 16);
        UiFx.Layout(body.gameObject, 260f, 130f, 260f, 130f);

        RectTransform strip = UiFx.Rect("Strip", body);
        UiFx.Anchor(strip, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(220f, 26f));
        UiFx.Panel(strip, new Color(0.95f, 0.9f, 0.78f, 1f), 8);
        TMP_Text lab = UiFx.Text(strip, "Text", 17, TextAlignmentOptions.Center, new Color(0.25f, 0.18f, 0.06f), _font);
        lab.text = Loc.T("INTERROGATION", "ДОПРОС");
        lab.characterSpacing = 4f;
        UiFx.Stretch(lab.rectTransform);

        RectTransform window = UiFx.Rect("Window", body);
        UiFx.Anchor(window, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -14f), new Vector2(190f, 62f));
        UiFx.Panel(window, new Color(0.10f, 0.07f, 0.04f, 1f), 14);

        for (int i = 0; i < 2; i++)
        {
            float x = i == 0 ? -48f : 48f;
            Image reel = UiFx.Img(window, "Reel", UiFx.Ring(0.22f), new Color(0.9f, 0.85f, 0.7f, 1f));
            UiFx.Anchor(reel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(x, 0f), new Vector2(46f, 46f));
            Image spoke = UiFx.Img(reel.transform, "Spoke", null, new Color(0.9f, 0.85f, 0.7f, 1f));
            UiFx.Anchor(spoke.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(6f, 40f));
            _spinners.Add(new Spinner { rt = reel.rectTransform, speed = -140f });
        }
    }

    private void BuildTimeDemo(RectTransform root)
    {
        RectTransform row = HRow(root, 8f, 60f);
        string[] tags = { "Q", "ASK", "VER", "CAL", "PRS", "Q", "-" };
        Color[] cols = { Green, Amber, Green, Green, Red, Amber, TextDim };
        for (int i = 0; i < tags.Length; i++)
        {
            RectTransform c = UiFx.Rect("Chip", row);
            UiFx.Panel(c, new Color(cols[i].r, cols[i].g, cols[i].b, 0.22f), 12);
            UiFx.Layout(c.gameObject, 76f, 54f, 76f, 54f);
            TMP_Text w = UiFx.Text(c, "Word", 20, TextAlignmentOptions.Center, cols[i], _font);
            w.fontStyle = FontStyles.Bold;
            w.text = tags[i];
            UiFx.Stretch(w.rectTransform);
        }
        TMP_Text cap = UiFx.Text(root, "Cap", 19, TextAlignmentOptions.Center, TextDim, _font);
        cap.text = Loc.T("green: clean result   amber: a tell   red: failed or lost   grey: unused", "зелёный: чисто   жёлтый: осечка   красный: провал   серый: не потрачено");
        UiFx.Layout(cap.gameObject, minH: 28f, prefH: 28f);
    }

    private void BuildSigDemo(RectTransform root)
    {
        _meter = new DemoMeter();
        _sigSeen = 0;
        RectTransform row = HRow(root, 30f, 270f);

        RectTransform left = VCol(row, 8f);
        string[] names =
        {
            Loc.T("HUMAN", "ЧЕЛОВЕК"),
            Loc.T("REPLICANT", "РЕПЛИКАНТ"),
            Loc.T("STOIC HUMAN", "СТОИК"),
            Loc.T("BETA-BLOCKER", "БЕТА-БЛОКАТОР"),
            Loc.T("LIAR (on the lie)", "ЛГУН (на лжи)")
        };
        string[] caps =
        {
            Loc.T("Everything rises together, in proportion.", "Всё растёт вместе и соразмерно."),
            Loc.T("Pulse and pupil fine, skin dry, breath too steady.", "Пульс и зрачок в норме, кожа сухая, дыхание слишком ровное."),
            Loc.T("Everything weak, skin too. Consistently.", "Всё слабое, кожа тоже. Стабильно."),
            Loc.T("Only the pulse is flat. Skin and pupil normal.", "Плоский только пульс. Кожа и зрачок в норме."),
            Loc.T("Skin spikes, answer slow, on one fact only.", "Кожа скачет, ответ медленный, только на один факт.")
        };
        Color[] bg = { new Color(0.10f, 0.38f, 0.22f, 1f), new Color(0.48f, 0.12f, 0.14f, 1f), new Color(0.22f, 0.26f, 0.34f, 1f), new Color(0.30f, 0.22f, 0.45f, 1f), new Color(0.45f, 0.32f, 0.08f, 1f) };
        Color[] hv = { new Color(0.18f, 0.62f, 0.36f, 1f), new Color(0.80f, 0.22f, 0.26f, 1f), new Color(0.36f, 0.42f, 0.54f, 1f), new Color(0.50f, 0.38f, 0.72f, 1f), new Color(0.75f, 0.55f, 0.15f, 1f) };
        for (int i = 0; i < 5; i++)
        {
            int idx = i;
            MakeButton(left, names[i], 250f, 46f, bg[i], hv[i], 18).onClick.AddListener(() =>
            {
                for (int k = 0; k < 5; k++) _meter.tgt[k] = Sig[idx][k];
                _meter.caption.text = caps[idx];
                _sigSeen |= 1 << idx;
            });
        }

        RectTransform right = VCol(row, 6f);
        string[] mn = { Loc.T("PULSE", "ПУЛЬС"), Loc.T("PUPIL", "ЗРАЧОК"), Loc.T("SKIN", "КОЖА"), Loc.T("BREATH", "ДЫХАНИЕ"), Loc.T("DELAY", "ЗАДЕРЖКА") };
        for (int i = 0; i < 5; i++)
        {
            RectTransform line = HRow(right, 12f, 34f);
            TMP_Text n = UiFx.Text(line, "Name", 18, TextAlignmentOptions.MidlineLeft, TextDim, _font);
            n.text = mn[i];
            n.enableWordWrapping = false;
            UiFx.Layout(n.gameObject, 100f, 28f, 100f, 28f);

            RectTransform bar = UiFx.Rect("Bar", line);
            UiFx.Panel(bar, new Color(1f, 1f, 1f, 0.08f), 8);
            UiFx.Layout(bar.gameObject, 220f, 14f, 220f, 14f);
            _meter.fill[i] = UiFx.Img(bar, "Fill", UiFx.Rounded(8), Green, true);
            _meter.fill[i].rectTransform.anchorMin = Vector2.zero;
            _meter.fill[i].rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _meter.fill[i].rectTransform.offsetMin = Vector2.zero;
            _meter.fill[i].rectTransform.offsetMax = Vector2.zero;

            _meter.val[i] = UiFx.Text(line, "Val", 19, TextAlignmentOptions.MidlineRight, Green, _font);
            _meter.val[i].fontStyle = FontStyles.Bold;
            _meter.val[i].enableWordWrapping = false;
            UiFx.Layout(_meter.val[i].gameObject, 140f, 28f, 140f, 28f);
        }
        _meter.caption = UiFx.Text(right, "Caption", 19, TextAlignmentOptions.TopLeft, Amber, _font);
        _meter.caption.text = Loc.T("Pick a profile.", "Выберите профиль.");
        UiFx.Layout(_meter.caption.gameObject, 490f, 52f, 490f, 52f);
    }

    private void BuildDossierDemo(RectTransform root)
    {
        RectTransform panel = UiFx.Rect("Table", root);
        UiFx.Panel(panel, new Color(1f, 1f, 1f, 0.05f), 16);
        UiFx.Layout(panel.gameObject, 800f, 170f, 800f, 170f);
        TMP_Text t = UiFx.Text(panel, "Text", 21, TextAlignmentOptions.TopLeft, TextMain, _font);
        UiFx.Stretch(t.rectTransform, 24f, 24f, 14f, 10f);
        string g = "#7CFC9A", r = "#FF6B6B", a = "#FFC857", d = "#7F8A96";
        t.text =
            "<color=" + d + ">" + Loc.T("FIELD<pos=22%>OFFICIAL<pos=40%>SAID<pos=60%>MEANING", "ПОЛЕ<pos=22%>ОФИЦ.<pos=40%>СКАЗАЛ<pos=60%>СМЫСЛ") + "</color>\n" +
            Loc.T("AGE", "ВОЗРАСТ") + "<pos=22%>41<pos=40%>41 > 45<pos=60%><color=" + r + ">" + Loc.T("changed answer: suspicious", "ответ изменился: подозрительно") + "</color>\n" +
            Loc.T("YEARS", "СТАЖ") + "<pos=22%>11<pos=40%>12<pos=60%><color=" + g + ">" + Loc.T("honest rounding", "честное округление") + "</color>\n" +
            Loc.T("FLOOR", "ЭТАЖ") + "<pos=22%>3<pos=40%>5, 5<pos=60%><color=" + a + ">" + Loc.T("same lie twice: liar or file error?", "одна ложь дважды: лгун или ошибка?") + "</color>\n" +
            Loc.T("SHIFT", "СМЕНА") + "<pos=22%>06:00<pos=40%>06:00<pos=60%><color=" + g + ">" + Loc.T("matches", "совпадает") + "</color>";
    }

    private DemoBar MakeDemoBar(Transform parent, string name, string label, bool invert, float start)
    {
        var b = new DemoBar { invert = invert, cur = start, tgt = start };
        RectTransform line = HRow(parent, 12f, 32f);
        TMP_Text n = UiFx.Text(line, "Name", 18, TextAlignmentOptions.MidlineLeft, TextDim, _font);
        n.text = label;
        n.enableWordWrapping = false;
        UiFx.Layout(n.gameObject, 170f, 28f, 170f, 28f);

        RectTransform bar = UiFx.Rect("Bar", line);
        UiFx.Panel(bar, new Color(1f, 1f, 1f, 0.08f), 8);
        UiFx.Layout(bar.gameObject, 360f, 14f, 360f, 14f);
        b.fill = UiFx.Img(bar, "Fill", UiFx.Rounded(8), Green, true);
        b.fill.rectTransform.anchorMin = Vector2.zero;
        b.fill.rectTransform.anchorMax = new Vector2(0.3f, 1f);
        b.fill.rectTransform.offsetMin = Vector2.zero;
        b.fill.rectTransform.offsetMax = Vector2.zero;

        b.val = UiFx.Text(line, name, 20, TextAlignmentOptions.MidlineRight, Green, _font);
        b.val.fontStyle = FontStyles.Bold;
        b.val.enableWordWrapping = false;
        UiFx.Layout(b.val.gameObject, 90f, 28f, 90f, 28f);
        _bars.Add(b);
        return b;
    }

    private void BuildResDemo(RectTransform root)
    {
        DemoBar ag = MakeDemoBar(root, "Agit", Loc.T("AGITATION", "АГИТАЦИЯ"), false, 10f);
        DemoBar tr = MakeDemoBar(root, "Trust", Loc.T("TRUST", "ДОВЕРИЕ"), false, 40f);
        DemoBar ca = MakeDemoBar(root, "Cal", Loc.T("CALIBRATION", "КАЛИБРОВКА"), true, 100f);

        RectTransform row = HRow(root, 12f, 52f);
        MakeButton(row, Loc.T("EMPATHY", "ЭМПАТИЯ"), 210f, 48f, new Color(0.10f, 0.38f, 0.22f, 1f), new Color(0.18f, 0.62f, 0.36f, 1f), 18).onClick.AddListener(() =>
        {
            ag.tgt = Mathf.Max(0f, ag.tgt - 10f);
            tr.tgt = Mathf.Min(100f, tr.tgt + 20f);
        });
        MakeButton(row, Loc.T("FEAR QUESTION", "ВОПРОС СТРАХ"), 210f, 48f, new Color(0.45f, 0.12f, 0.14f, 1f), new Color(0.80f, 0.22f, 0.26f, 1f), 18).onClick.AddListener(() =>
        {
            ag.tgt = Mathf.Min(100f, ag.tgt + 25f);
            tr.tgt = Mathf.Max(0f, tr.tgt - 10f);
            ca.tgt = Mathf.Max(0f, ca.tgt - 10f);
        });
        MakeButton(row, Loc.T("READING", "ИЗМЕРЕНИЕ"), 210f, 48f, new Color(0.22f, 0.26f, 0.34f, 1f), new Color(0.36f, 0.42f, 0.54f, 1f), 18).onClick.AddListener(() =>
        {
            ca.tgt = Mathf.Max(0f, ca.tgt - 15f);
        });
        MakeButton(row, Loc.T("RECALIBRATE", "КАЛИБРОВКА"), 210f, 48f, new Color(0.10f, 0.30f, 0.40f, 1f), new Color(0.20f, 0.50f, 0.65f, 1f), 18).onClick.AddListener(() =>
        {
            ca.tgt = 100f;
        });
    }

    private void BuildDialDemo(RectTransform root)
    {
        RectTransform row = HRow(root, 40f, 150f);

        RectTransform holder = UiFx.Rect("Dial", row);
        UiFx.Layout(holder.gameObject, 150f, 150f, 150f, 150f);
        Image ring = UiFx.Img(holder, "Ring", UiFx.Ring(0.04f), new Color(Accent.r, Accent.g, Accent.b, 0.5f));
        UiFx.Stretch(ring.rectTransform);
        Image knob = UiFx.Img(holder, "Knob", UiFx.Circle(), new Color(0.08f, 0.11f, 0.16f, 1f));
        UiFx.Anchor(knob.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(106f, 106f));
        RectTransform ptr = UiFx.Rect("Pointer", holder);
        UiFx.Anchor(ptr, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(106f, 106f));
        Image bar = UiFx.Img(ptr, "Bar", UiFx.Rounded(3), Accent, true);
        UiFx.Anchor(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -6f), new Vector2(6f, 26f));
        _spinners.Add(new Spinner { rt = ptr, speed = -50f });

        TMP_Text t = UiFx.Text(row, "Text", 22, TextAlignmentOptions.MidlineLeft, TextMain, _font);
        UiFx.Layout(t.gameObject, 520f, 120f, 520f, 120f);
        t.text =
            "SYNTH  <color=#FF6B6B>" + Loc.T("high = machine voice", "высокий = машинный голос") + "</color>\n" +
            "STRESS <color=#FFC857>" + Loc.T("high = lying or fear", "высокий = ложь или страх") + "</color>\n" +
            "<color=#7F8A96>" + Loc.T("Both numbers carry an error margin. Fast lock, small margin.", "У обоих чисел есть погрешность. Быстрый захват, малая погрешность.") + "</color>";
    }

    private void BuildVerdictDemo(RectTransform root)
    {
        RectTransform row = HRow(root, 40f, 110f);
        VerdictChip(row, Loc.T("HUMAN", "ЧЕЛОВЕК"), Loc.T("release: RMB on the suspect", "отпустить: ПКМ по подозреваемому"), new Color(0.10f, 0.40f, 0.22f, 1f));
        VerdictChip(row, Loc.T("REPLICANT", "РЕПЛИКАНТ"), Loc.T("revolver (RMB), fire (LMB)", "револьвер (ПКМ), выстрел (ЛКМ)"), new Color(0.48f, 0.12f, 0.14f, 1f));
    }

    private void VerdictChip(Transform parent, string title, string sub, Color bg)
    {
        RectTransform chip = UiFx.Rect("Chip", parent);
        UiFx.Panel(chip, bg, 18);
        UiFx.Layout(chip.gameObject, 400f, 100f, 400f, 100f);
        TMP_Text t = UiFx.Text(chip, "Text", 36, TextAlignmentOptions.Center, Color.white, _font);
        t.fontStyle = FontStyles.Bold;
        t.characterSpacing = 4f;
        t.text = title + "\n<size=46%><color=#FFFFFFB8>" + sub + "</color></size>";
        UiFx.Stretch(t.rectTransform);
    }

    private void BuildMoneyDemo(RectTransform root)
    {
        RectTransform panel = UiFx.Rect("Table", root);
        UiFx.Panel(panel, new Color(1f, 1f, 1f, 0.05f), 16);
        UiFx.Layout(panel.gameObject, 700f, 250f, 700f, 250f);

        TMP_Text t = UiFx.Text(panel, "Text", 20, TextAlignmentOptions.TopLeft, TextMain, _font);
        UiFx.Stretch(t.rectTransform, 26f, 26f, 12f, 8f);
        string g = "#7CFC9A", r = "#FF6B6B";
        t.text =
            Loc.T("Correct verdict", "Верный вердикт") + "<pos=80%><color=" + g + ">+$" + GameState.RewardCorrect + "</color>\n" +
            Loc.T("Voice analysis locked", "Анализ голоса пойман") + "<pos=80%><color=" + g + ">+$" + GameState.BonusTape + "</color>\n" +
            Loc.T("Replicant eliminated", "Репликант устранён") + "<pos=80%><color=" + g + ">+$" + GameState.BonusKill + "</color>\n" +
            Loc.T("Contradictions cited (each)", "Найдено противоречие (каждое)") + "<pos=80%><color=" + g + ">+$10</color>\n" +
            Loc.T("Thorough investigation", "Тщательное расследование") + "<pos=80%><color=" + g + ">+$35</color>\n" +
            Loc.T("Time saved (per unit)", "Сэкономленное время (за ед.)") + "<pos=80%><color=" + g + ">+$4</color>\n" +
            Loc.T("False accusation (each)", "Ложное обвинение (каждое)") + "<pos=80%><color=" + r + ">-$15</color>\n" +
            Loc.T("Wrong verdict / innocent killed", "Ошибка / убит невиновный") + "<pos=80%><color=" + r + ">-$" + GameState.PenaltyWrong + " / -$" + GameState.PenaltyInnocentKilled + "</color>\n" +
            Loc.T("Procedure violation / pressure", "Нарушение процедуры / давление") + "<pos=80%><color=" + r + ">-$20 / -$10</color>\n" +
            Loc.T("Expenses per night", "Расходы за ночь") + "<pos=80%><color=" + r + ">-$" + GameState.DailyCost + "</color>";
    }

    private Button MakeButton(Transform parent, string label, float w, float h, Color normal, Color hover, int size)
    {
        RectTransform rt = UiFx.Rect("Button", parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UiFx.Rounded(16);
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

        UiFx.Layout(rt.gameObject, w, h, w, h);

        TMP_Text l = UiFx.Text(rt, "Label", size, TextAlignmentOptions.Center, Color.white, _font);
        l.fontStyle = FontStyles.Bold;
        l.characterSpacing = 3f;
        l.text = label;
        l.enableWordWrapping = false;
        UiFx.Stretch(l.rectTransform);

        rt.gameObject.AddComponent<UiButtonFx>();
        return btn;
    }

    private void CreateCanvas()
    {
        _canvasGo = new GameObject("TutorialCanvas");
        var canvas = _canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        var scaler = _canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        _canvasGo.AddComponent<GraphicRaycaster>();
        _rootGroup = _canvasGo.AddComponent<CanvasGroup>();
        _canvasRt = (RectTransform)_canvasGo.transform;

        Image blocker = UiFx.Img(_canvasRt, "Blocker", null, new Color(0f, 0f, 0f, 0f));
        blocker.raycastTarget = true;
        UiFx.Stretch(blocker.rectTransform);

        for (int i = 0; i < 4; i++)
        {
            _dim[i] = UiFx.Img(_canvasRt, "Dim" + i, null, new Color(0.01f, 0.02f, 0.04f, 0.86f));
            SetCenterAnchors(_dim[i].rectTransform);
        }
        for (int i = 0; i < 4; i++)
        {
            _frame[i] = UiFx.Img(_canvasRt, "Frame" + i, null, new Color(Accent.r, Accent.g, Accent.b, 0f));
            SetCenterAnchors(_frame[i].rectTransform);
        }

        BuildCard();
    }

    private static void SetCenterAnchors(RectTransform rt)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0f, 0f);
    }

    private void BuildCard()
    {
        _card = UiFx.Rect("Card", _canvasRt);
        UiFx.Anchor(_card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(0f, 0f));
        _card.anchorMin = new Vector2(0.16f, 0f); _card.anchorMax = new Vector2(0.84f, 0f); _card.offsetMin = new Vector2(0f, 30f); _card.offsetMax = new Vector2(0f, 0f);
        UiFx.Panel(_card, PanelBg, 26);
        _cardGroup = _card.gameObject.AddComponent<CanvasGroup>();

        var v = _card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(38, 38, 22, 22);
        v.spacing = 12f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = _card.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform top = UiFx.Rect("Top", _card);
        var th = top.gameObject.AddComponent<HorizontalLayoutGroup>();
        th.childAlignment = TextAnchor.MiddleLeft;
        th.childControlWidth = true;
        th.childControlHeight = true;
        th.childForceExpandWidth = false;
        th.childForceExpandHeight = false;
        UiFx.Layout(top.gameObject, minH: 38f, prefH: 38f);
        _stepLabel = UiFx.Text(top, "Step", 22, TextAlignmentOptions.MidlineLeft, Accent, _font);
        _stepLabel.characterSpacing = 4f;
        UiFx.Layout(_stepLabel.gameObject, flexW: 1f);
        _skip = MakeButton(top, Loc.T("SKIP", "ПРОПУСТИТЬ"), 190f, 36f, new Color(1f, 1f, 1f, 0.06f), new Color(1f, 1f, 1f, 0.16f), 16);
        _skip.onClick.AddListener(OnSkip);

        _title = UiFx.Text(_card, "Title", 40, TextAlignmentOptions.TopLeft, Color.white, _font);
        _title.fontStyle = FontStyles.Bold;
        _title.characterSpacing = 3f;

        _body = UiFx.Text(_card, "Body", 24, TextAlignmentOptions.TopLeft, TextMain, _font);
        UiFx.Layout(_body.gameObject, minH: 84f);

        _demoRoot = UiFx.Rect("Demo", _card);
        var dv = _demoRoot.gameObject.AddComponent<VerticalLayoutGroup>();
        dv.spacing = 10f;
        dv.childAlignment = TextAnchor.UpperCenter;
        dv.childControlWidth = true;
        dv.childControlHeight = true;
        dv.childForceExpandWidth = false;
        dv.childForceExpandHeight = false;
        var dfit = _demoRoot.gameObject.AddComponent<ContentSizeFitter>();
        dfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform dots = UiFx.Rect("Dots", _card);
        var dh = dots.gameObject.AddComponent<HorizontalLayoutGroup>();
        dh.spacing = 8f;
        dh.childAlignment = TextAnchor.MiddleCenter;
        dh.childControlWidth = false;
        dh.childControlHeight = false;
        dh.childForceExpandWidth = false;
        dh.childForceExpandHeight = false;
        UiFx.Layout(dots.gameObject, minH: 14f, prefH: 14f);
        _dots = new Image[_steps.Count];
        for (int i = 0; i < _dots.Length; i++)
        {
            _dots[i] = UiFx.Img(dots, "Dot", UiFx.Rounded(4), new Color(1f, 1f, 1f, 0.18f), true);
            _dots[i].rectTransform.sizeDelta = new Vector2(10f, 10f);
        }

        RectTransform bottom = UiFx.Rect("Bottom", _card);
        var bh = bottom.gameObject.AddComponent<HorizontalLayoutGroup>();
        bh.spacing = 16f;
        bh.childAlignment = TextAnchor.MiddleCenter;
        bh.childControlWidth = true;
        bh.childControlHeight = true;
        bh.childForceExpandWidth = false;
        bh.childForceExpandHeight = false;
        UiFx.Layout(bottom.gameObject, minH: 60f, prefH: 60f);

        _back = MakeButton(bottom, Loc.T("BACK", "НАЗАД"), 170f, 54f, new Color(1f, 1f, 1f, 0.07f), new Color(1f, 1f, 1f, 0.18f), 22);
        _back.onClick.AddListener(OnBack);

        _hint = UiFx.Text(bottom, "Hint", 19, TextAlignmentOptions.Center, TextDim, _font);
        UiFx.Layout(_hint.gameObject, flexW: 1f);

        _next = MakeButton(bottom, Loc.T("NEXT", "ДАЛЬШЕ"), 260f, 58f, new Color(0.12f, 0.42f, 0.55f, 1f), new Color(0.20f, 0.66f, 0.85f, 1f), 26);
        _next.onClick.AddListener(OnNext);
        _nextLabel = _next.GetComponentInChildren<TMP_Text>();

        _demoRoot.gameObject.SetActive(false);
    }
}