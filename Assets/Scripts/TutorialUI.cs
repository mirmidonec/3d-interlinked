using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Интерактивный туториал: затемнение со "световым пятном" на нужном элементе, карточка с текстом,
/// живые демо (клавиши загораются, прибор реагирует на кнопки). Блокирует управление игрока.
/// Запускается из DayUI в первый день после интро и плашки дня. Создаётся и удаляется кодом.
/// </summary>
public class TutorialUI : MonoBehaviour
{
    public static bool IsActive { get; private set; }

    private const string PrefKey = "TutorialSeen";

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
        public Image[] fill = new Image[3];
        public TMP_Text[] val = new TMP_Text[3];
        public float[] cur = { 74f, 0.52f, 0.4f };
        public float[] tgt = { 74f, 0.52f, 0.4f };
    }

    private static readonly Color Accent = new Color(0.25f, 0.85f, 1f);
    private static readonly Color Green = new Color(0.49f, 0.99f, 0.60f);
    private static readonly Color Red = new Color(1f, 0.42f, 0.42f);
    private static readonly Color Amber = new Color(1f, 0.78f, 0.34f);
    private static readonly Color PanelBg = new Color(0.03f, 0.05f, 0.08f, 0.96f);
    private static readonly Color TextMain = new Color(0.90f, 0.93f, 0.96f);
    private static readonly Color TextDim = new Color(0.55f, 0.60f, 0.67f);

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

    // оболочка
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

    // печать текста
    private float _typed;
    private int _typeTotal;
    private bool _typing;

    // демо
    private readonly List<KeyCap> _caps = new List<KeyCap>();
    private readonly List<Spinner> _spinners = new List<Spinner>();
    private DemoMeter _meter;
    private bool _demoCalm, _demoNervous;

    // ===================================================================
    // Запуск
    // ===================================================================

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

    // ===================================================================
    // Блокировка управления
    // ===================================================================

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

    // ===================================================================
    // Шаги
    // ===================================================================

    private void BuildSteps()
    {
        _steps.Clear();

        _steps.Add(new Step
        {
            title = Loc.T("WELCOME, DETECTIVE", "ДОБРО ПОЖАЛОВАТЬ, ДЕТЕКТИВ"),
            body = Loc.T(
                "You have five nights. Every night one suspect is brought to your office. Some of them are human. Some are not. Your job is to tell the difference.",
                "У вас пять ночей. Каждую ночь в кабинет приводят одного подозреваемого. Кто-то из них человек. Кто-то нет. Ваша задача: отличить одних от других.")
        });

        _steps.Add(new Step
        {
            title = Loc.T("EVERYTHING AT A GLANCE", "ВСЁ ВАЖНОЕ НА ВИДУ"),
            body = Loc.T(
                "Day, money, bullets, cassettes and mistakes are always here. A correct verdict earns money. A wrong one costs money and one of three chances. Three mistakes or an empty purse and you are fired.",
                "День, деньги, патроны, кассеты и ошибки всегда здесь. Верный вердикт приносит деньги. Ошибка стоит денег и одной из трёх попыток. Три ошибки или пустая касса, и вас уволят."),
            target = () => _ui != null ? _ui.MetaRect : null
        });

        _steps.Add(new Step
        {
            title = Loc.T("OBJECTIVES", "ЗАДАНИЯ"),
            body = Loc.T(
                "This panel always tells you what to do next. Steps can be done in any order: finished ones cross themselves out.",
                "Эта панель всегда подсказывает, что делать дальше. Шаги можно выполнять в любом порядке: выполненные зачёркиваются сами."),
            target = () => _ui != null ? _ui.QuestRect : null
        });

        _steps.Add(new Step
        {
            title = Loc.T("CONTROLS", "УПРАВЛЕНИЕ"),
            body = Loc.T(
                "Press the keys and mouse buttons below: they light up. Hints above objects will tell you the rest.",
                "Нажимайте клавиши и кнопки мыши ниже: они загораются. Остальное подскажут надписи над предметами."),
            demo = BuildKeycaps
        });

        _steps.Add(new Step
        {
            title = Loc.T("PREPARE THE ROOM", "ПОДГОТОВКА К ДОПРОСУ"),
            body = Loc.T(
                "1. Look around: the notebook keeps interrogation records, a revolver lies on the desk.\n2. Insert a cassette into the recorder (RMB). It will record the interrogation.\n3. Sit in the chair (RMB) and switch on the interrogation device (RMB).\nThe cassette must go in BEFORE the interrogation starts.",
                "1. Осмотрите комнату: блокнот хранит протоколы, на столе лежит револьвер.\n2. Вставьте кассету в диктофон (ПКМ). Она запишет допрос.\n3. Сядьте в кресло (ПКМ) и включите устройство допроса (ПКМ).\nКассету нужно вставить ДО начала допроса."),
            demo = BuildCassette
        });

        _steps.Add(new Step
        {
            title = Loc.T("THE INTERROGATION", "ДОПРОС"),
            body = Loc.T(
                "Choose questions with keys 1, 2, 3 or the mouse. The device watches three signs: pulse, pupil and response delay. High values mean stress, but one number is never proof. Try it:",
                "Выбирайте вопросы клавишами 1, 2, 3 или мышью. Прибор следит за тремя признаками: пульсом, зрачком и задержкой ответа. Высокие значения значат стресс, но одно число ничего не доказывает. Попробуйте:"),
            demo = BuildMeterDemo,
            canContinue = () => _demoCalm && _demoNervous,
            lockedHint = Loc.T("Press both buttons to continue", "Нажмите обе кнопки, чтобы продолжить")
        });

        _steps.Add(new Step
        {
            title = Loc.T("VOICE ANALYSIS", "АНАЛИЗ ГОЛОСА"),
            body = Loc.T(
                "If a cassette was in the recorder, you can play it back on the computer before the verdict (the Play button or Tab). Turn the frequency knob with the mouse, wheel or A and D until the wave becomes clean. A locked signal shows the replicant probability and earns a bonus.",
                "Если в диктофоне была кассета, перед вердиктом запись можно прослушать на компьютере (кнопка «Прослушать запись» или Tab). Крутите ручку частоты мышью, колесом или клавишами A и D, пока волна не станет чистой. Пойманный сигнал покажет вероятность репликанта и принесёт бонус."),
            demo = BuildDialDemo
        });

        _steps.Add(new Step
        {
            title = Loc.T("THE VERDICT", "ВЕРДИКТ"),
            body = Loc.T(
                "When the questions run out, choose HUMAN or REPLICANT.\nA human must be released: walk up and press RMB.\nA replicant must be eliminated: take the revolver (RMB) and fire with LMB. Bullets are limited.",
                "Когда вопросы закончатся, выберите ЧЕЛОВЕК или РЕПЛИКАНТ.\nЧеловека нужно отпустить: подойдите к нему и нажмите ПКМ.\nРепликанта нужно устранить: возьмите револьвер (ПКМ) и стреляйте ЛКМ. Патроны ограничены."),
            demo = BuildVerdictDemo
        });

        _steps.Add(new Step
        {
            title = Loc.T("MONEY AND THE SHOP", "ДЕНЬГИ И МАГАЗИН"),
            body = Loc.T(
                "After every night you get a report, then the black market: buy bullets and cassettes for the next night.",
                "После каждой ночи вы получаете отчёт, затем попадаете на чёрный рынок: там покупаются патроны и кассеты на следующую ночь."),
            demo = BuildMoneyDemo
        });

        _steps.Add(new Step
        {
            title = Loc.T("GOOD LUCK", "УДАЧИ, ДЕТЕКТИВ"),
            body = Loc.T(
                "Five nights. Three mistakes and you are out. Watch their eyes, trust the numbers, and do not trust a perfect answer.",
                "Пять ночей. Три ошибки, и вас уволят. Смотрите на глаза, доверяйте цифрам и не верьте слишком гладким ответам.")
        });
    }

    // ===================================================================
    // Навигация
    // ===================================================================

    private void GoTo(int i)
    {
        _index = Mathf.Clamp(i, 0, _steps.Count - 1);
        Step s = _steps[_index];

        _caps.Clear();
        _spinners.Clear();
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
            rt.anchoredPosition = new Vector2(0f, 56f + Mathf.Lerp(-26f, 0f, k));
            yield return null;
        }
        _cardGroup.alpha = 1f;
        rt.anchoredPosition = new Vector2(0f, 56f);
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

    // ===================================================================
    // Update
    // ===================================================================

    private void Update()
    {
        if (_canvasGo == null || _index < 0) return;
        float dt = Time.unscaledDeltaTime;
        float t = Time.unscaledTime;

        // клавиатура
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            OnNext();
        if (Input.GetKeyDown(KeyCode.Backspace)) OnBack();

        // печать
        if (_typing)
        {
            _typed += dt * 120f;
            int n = Mathf.FloorToInt(_typed);
            if (n >= _typeTotal) CompleteTyping();
            else _body.maxVisibleCharacters = n;
        }

        // кнопка "дальше" тускнеет, пока условие не выполнено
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
        if (has)
        {
            want = TargetRect(target, 14f);
        }
        else
        {
            want = new Rect(0f, 0f, 0f, 0f);   // дырка схлопнута в центре: всё затемнено
        }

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
        SetRect(_dim[0], cr.xMin, _hole.yMax, cr.width, cr.yMax - _hole.yMax, dc);                       // верх
        SetRect(_dim[1], cr.xMin, cr.yMin, cr.width, _hole.yMin - cr.yMin, dc);                          // низ
        SetRect(_dim[2], cr.xMin, _hole.yMin, _hole.xMin - cr.xMin, _hole.height, dc);                   // слева
        SetRect(_dim[3], _hole.xMax, _hole.yMin, cr.xMax - _hole.xMax, _hole.height, dc);                // справа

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

        if (_meter != null)
        {
            float k = 1f - Mathf.Exp(-5f * dt);
            for (int i = 0; i < 3; i++)
            {
                _meter.cur[i] = Mathf.Lerp(_meter.cur[i], _meter.tgt[i], k);
                float v = _meter.cur[i];
                float n; int level; string text;
                if (i == 0) { n = Mathf.InverseLerp(50f, 150f, v); level = v >= 120f ? 2 : (v >= 95f ? 1 : 0); text = Mathf.RoundToInt(v) + " " + Loc.T("bpm", "уд/мин"); }
                else if (i == 1) { n = v; level = v >= 0.70f ? 2 : (v >= 0.55f ? 1 : 0); text = v.ToString("F2"); }
                else { n = v / 5f; level = v >= 3f ? 2 : (v >= 2f ? 1 : 0); text = v.ToString("F1") + " " + Loc.T("s", "с"); }

                Color c = level == 2 ? Red : (level == 1 ? Amber : Green);
                _meter.fill[i].rectTransform.anchorMax = new Vector2(Mathf.Max(0.03f, Mathf.Clamp01(n)), 1f);
                _meter.fill[i].color = c;
                _meter.val[i].text = text;
                _meter.val[i].color = c;
            }
        }
    }

    // ===================================================================
    // Демо
    // ===================================================================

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
        RectTransform col = VCol(row, 8f);
        RectTransform caps = HRow(col, 8f, 64f);
        for (int i = 0; i < labels.Length; i++)
        {
            RectTransform cap = UiFx.Rect("Cap", caps);
            Image bg = UiFx.Panel(cap, new Color(1f, 1f, 1f, 0.09f), 12);
            UiFx.Layout(cap.gameObject, capW, 64f, capW, 64f);
            TMP_Text l = UiFx.Text(cap, "Label", 24, TextAlignmentOptions.Center, TextMain, _font);
            l.fontStyle = FontStyles.Bold;
            l.text = labels[i];
            l.enableWordWrapping = false;
            UiFx.Stretch(l.rectTransform);
            _caps.Add(new KeyCap { bg = bg, label = l, down = downs[i] });
        }
        TMP_Text d = UiFx.Text(col, "Desc", 18, TextAlignmentOptions.Center, TextDim, _font);
        d.text = desc;
        d.enableWordWrapping = false;
        UiFx.Layout(d.gameObject, minH: 24f, prefH: 24f);
    }

    private void BuildKeycaps(RectTransform root)
    {
        RectTransform row = HRow(root, 34f, 110f);

        KeyGroup(row, Loc.T("Walk", "Ходьба"), new[] { "W", "A", "S", "D" },
            new Func<bool>[] { () => Input.GetKey(KeyCode.W), () => Input.GetKey(KeyCode.A), () => Input.GetKey(KeyCode.S), () => Input.GetKey(KeyCode.D) }, 64f);
        KeyGroup(row, Loc.T("Inspect / fire", "Осмотр / выстрел"), new[] { Loc.T("LMB", "ЛКМ") },
            new Func<bool>[] { () => Input.GetMouseButton(0) }, 96f);
        KeyGroup(row, Loc.T("Use / take", "Использовать / взять"), new[] { Loc.T("RMB", "ПКМ") },
            new Func<bool>[] { () => Input.GetMouseButton(1) }, 96f);
        KeyGroup(row, Loc.T("Zoom", "Приблизить"), new[] { "Z" },
            new Func<bool>[] { () => Input.GetKey(KeyCode.Z) }, 64f);
        KeyGroup(row, Loc.T("Put away / stand up", "Убрать / встать"), new[] { "Q" },
            new Func<bool>[] { () => Input.GetKey(KeyCode.Q) }, 64f);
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

    private void BuildMeterDemo(RectTransform root)
    {
        _meter = new DemoMeter();
        RectTransform row = HRow(root, 40f, 150f);

        RectTransform left = VCol(row, 12f);
        MakeSmallButton(left, Loc.T("CALM ANSWER", "СПОКОЙНЫЙ ОТВЕТ"), new Color(0.10f, 0.38f, 0.22f, 1f), new Color(0.18f, 0.62f, 0.36f, 1f), () =>
        {
            _meter.tgt[0] = 74f; _meter.tgt[1] = 0.52f; _meter.tgt[2] = 0.4f; _demoCalm = true;
        });
        MakeSmallButton(left, Loc.T("NERVOUS ANSWER", "НЕРВНЫЙ ОТВЕТ"), new Color(0.45f, 0.12f, 0.14f, 1f), new Color(0.80f, 0.22f, 0.26f, 1f), () =>
        {
            _meter.tgt[0] = 126f; _meter.tgt[1] = 0.76f; _meter.tgt[2] = 3.6f; _demoNervous = true;
        });

        RectTransform right = VCol(row, 10f);
        string[] names = { Loc.T("PULSE", "ПУЛЬС"), Loc.T("PUPIL", "ЗРАЧОК"), Loc.T("DELAY", "ЗАДЕРЖКА") };
        for (int i = 0; i < 3; i++)
        {
            RectTransform line = HRow(right, 14f, 36f);
            TMP_Text n = UiFx.Text(line, "Name", 19, TextAlignmentOptions.MidlineLeft, TextDim, _font);
            n.text = names[i];
            n.enableWordWrapping = false;
            UiFx.Layout(n.gameObject, 110f, 30f, 110f, 30f);

            RectTransform bar = UiFx.Rect("Bar", line);
            UiFx.Panel(bar, new Color(1f, 1f, 1f, 0.08f), 8);
            UiFx.Layout(bar.gameObject, 280f, 16f, 280f, 16f);
            _meter.fill[i] = UiFx.Img(bar, "Fill", UiFx.Rounded(8), Green, true);
            _meter.fill[i].rectTransform.anchorMin = Vector2.zero;
            _meter.fill[i].rectTransform.anchorMax = new Vector2(0.3f, 1f);
            _meter.fill[i].rectTransform.offsetMin = Vector2.zero;
            _meter.fill[i].rectTransform.offsetMax = Vector2.zero;

            _meter.val[i] = UiFx.Text(line, "Val", 21, TextAlignmentOptions.MidlineRight, Green, _font);
            _meter.val[i].fontStyle = FontStyles.Bold;
            _meter.val[i].enableWordWrapping = false;
            UiFx.Layout(_meter.val[i].gameObject, 130f, 30f, 130f, 30f);
        }
    }

    private void BuildDialDemo(RectTransform root)
    {
        RectTransform holder = UiFx.Rect("Dial", root);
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
    }

    private void BuildVerdictDemo(RectTransform root)
    {
        RectTransform row = HRow(root, 40f, 130f);
        VerdictChip(row, Loc.T("HUMAN", "ЧЕЛОВЕК"), Loc.T("release: RMB on the suspect", "отпустить: ПКМ по подозреваемому"),
            new Color(0.10f, 0.40f, 0.22f, 1f));
        VerdictChip(row, Loc.T("REPLICANT", "РЕПЛИКАНТ"), Loc.T("revolver (RMB), fire (LMB)", "револьвер (ПКМ), выстрел (ЛКМ)"),
            new Color(0.48f, 0.12f, 0.14f, 1f));
    }

    private void VerdictChip(Transform parent, string title, string sub, Color bg)
    {
        RectTransform chip = UiFx.Rect("Chip", parent);
        UiFx.Panel(chip, bg, 18);
        UiFx.Layout(chip.gameObject, 400f, 110f, 400f, 110f);
        TMP_Text t = UiFx.Text(chip, "Text", 38, TextAlignmentOptions.Center, Color.white, _font);
        t.fontStyle = FontStyles.Bold;
        t.characterSpacing = 4f;
        t.text = title + "\n<size=46%><color=#FFFFFFB8>" + sub + "</color></size>";
        UiFx.Stretch(t.rectTransform);
    }

    private void BuildMoneyDemo(RectTransform root)
    {
        RectTransform panel = UiFx.Rect("Table", root);
        UiFx.Panel(panel, new Color(1f, 1f, 1f, 0.05f), 16);
        UiFx.Layout(panel.gameObject, 600f, 190f, 600f, 190f);

        TMP_Text t = UiFx.Text(panel, "Text", 22, TextAlignmentOptions.TopLeft, TextMain, _font);
        UiFx.Stretch(t.rectTransform, 26f, 26f, 14f, 10f);
        string g = "#7CFC9A", r = "#FF6B6B";
        t.text =
            Loc.T("Correct verdict", "Верный вердикт") + "<pos=78%><color=" + g + ">+$" + GameState.RewardCorrect + "</color>\n" +
            Loc.T("Voice analysis locked", "Анализ голоса пойман") + "<pos=78%><color=" + g + ">+$" + GameState.BonusTape + "</color>\n" +
            Loc.T("Replicant eliminated", "Репликант устранён") + "<pos=78%><color=" + g + ">+$" + GameState.BonusKill + "</color>\n" +
            Loc.T("Wrong verdict", "Ошибка") + "<pos=78%><color=" + r + ">-$" + GameState.PenaltyWrong + "</color>\n" +
            Loc.T("Innocent killed", "Убит невиновный") + "<pos=78%><color=" + r + ">-$" + GameState.PenaltyInnocentKilled + "</color>\n" +
            Loc.T("Expenses per night", "Расходы за ночь") + "<pos=78%><color=" + r + ">-$" + GameState.DailyCost + "</color>";
    }

    private Button MakeSmallButton(Transform parent, string label, Color normal, Color hover, Action onClick)
    {
        Button b = MakeButton(parent, label, 300f, 58f, normal, hover, 22);
        b.onClick.AddListener(() => onClick());
        return b;
    }

    // ===================================================================
    // Построение оболочки
    // ===================================================================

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

        // невидимый блокиратор кликов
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
        UiFx.Anchor(_card, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(1020f, 0f));
        UiFx.Panel(_card, PanelBg, 26);
        _cardGroup = _card.gameObject.AddComponent<CanvasGroup>();

        var v = _card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(38, 38, 26, 26);
        v.spacing = 14f;
        v.childAlignment = TextAnchor.UpperLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = _card.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // верхняя строка: номер шага и "пропустить"
        RectTransform top = UiFx.Rect("Top", _card);
        var th = top.gameObject.AddComponent<HorizontalLayoutGroup>();
        th.childAlignment = TextAnchor.MiddleLeft;
        th.childControlWidth = true;
        th.childControlHeight = true;
        th.childForceExpandWidth = false;
        th.childForceExpandHeight = false;
        UiFx.Layout(top.gameObject, minH: 40f, prefH: 40f);
        _stepLabel = UiFx.Text(top, "Step", 22, TextAlignmentOptions.MidlineLeft, Accent, _font);
        _stepLabel.characterSpacing = 4f;
        UiFx.Layout(_stepLabel.gameObject, flexW: 1f);
        _skip = MakeButton(top, Loc.T("SKIP", "ПРОПУСТИТЬ"), 190f, 38f, new Color(1f, 1f, 1f, 0.06f), new Color(1f, 1f, 1f, 0.16f), 16);
        _skip.onClick.AddListener(OnSkip);

        _title = UiFx.Text(_card, "Title", 44, TextAlignmentOptions.TopLeft, Color.white, _font);
        _title.fontStyle = FontStyles.Bold;
        _title.characterSpacing = 3f;

        _body = UiFx.Text(_card, "Body", 27, TextAlignmentOptions.TopLeft, TextMain, _font);
        UiFx.Layout(_body.gameObject, minH: 84f);

        _demoRoot = UiFx.Rect("Demo", _card);
        var dv = _demoRoot.gameObject.AddComponent<VerticalLayoutGroup>();
        dv.spacing = 12f;
        dv.childAlignment = TextAnchor.UpperCenter;
        dv.childControlWidth = true;
        dv.childControlHeight = true;
        dv.childForceExpandWidth = false;
        dv.childForceExpandHeight = false;
        var dfit = _demoRoot.gameObject.AddComponent<ContentSizeFitter>();
        dfit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // точки прогресса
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

        // нижняя строка: назад / подсказка / дальше
        RectTransform bottom = UiFx.Rect("Bottom", _card);
        var bh = bottom.gameObject.AddComponent<HorizontalLayoutGroup>();
        bh.spacing = 16f;
        bh.childAlignment = TextAnchor.MiddleCenter;
        bh.childControlWidth = true;
        bh.childControlHeight = true;
        bh.childForceExpandWidth = false;
        bh.childForceExpandHeight = false;
        UiFx.Layout(bottom.gameObject, minH: 62f, prefH: 62f);

        _back = MakeButton(bottom, Loc.T("BACK", "НАЗАД"), 170f, 56f, new Color(1f, 1f, 1f, 0.07f), new Color(1f, 1f, 1f, 0.18f), 22);
        _back.onClick.AddListener(OnBack);

        _hint = UiFx.Text(bottom, "Hint", 19, TextAlignmentOptions.Center, TextDim, _font);
        UiFx.Layout(_hint.gameObject, flexW: 1f);

        _next = MakeButton(bottom, Loc.T("NEXT", "ДАЛЬШЕ"), 260f, 60f, new Color(0.12f, 0.42f, 0.55f, 1f), new Color(0.20f, 0.66f, 0.85f, 1f), 26);
        _next.onClick.AddListener(OnNext);
        _nextLabel = _next.GetComponentInChildren<TMP_Text>();

        _demoRoot.gameObject.SetActive(false);
    }
}
