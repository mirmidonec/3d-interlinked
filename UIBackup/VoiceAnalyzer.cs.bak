using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Анализ голоса. Полноэкранная панель поверх кадра, когда игрок за компьютером на вкладке анализа.
/// Круглая ручка частоты (тяни мышью, колесо, A/D, Shift = точнее) и осциллограмма:
/// пока частота неверная, линия хаотична и красная; рядом с идеальной она выравнивается и голубеет.
/// Держишь чистый сигнал секунду, и прибор показывает вероятность репликанта.
///
/// Повесь на объект, который включает PcScreenSwitcher как Voice Screen (или на его потомка).
/// Старые элементы (kalupashka, слайдер, тексты) больше не нужны: если назначены, скрываются.
/// </summary>
public class VoiceAnalyzer : MonoBehaviour
{
    [Header("Look")]
    [Tooltip("Если пусто, берётся шрифт DayUI")]
    [SerializeField] private TMP_FontAsset font;

    [Header("Старые элементы монитора (необязательно, будут скрыты)")]
    [SerializeField] private kalupashka wave;
    [SerializeField] private Slider slider;
    [SerializeField] private TMP_Text percentText;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private TMP_Text hintText;

    [Header("Controls")]
    [SerializeField] private float wheelStep = 0.02f;
    [SerializeField] private float keySpeed = 0.35f;

    [Header("Lock-on")]
    [SerializeField] private float lockThreshold = 0.93f;
    [SerializeField] private float lockTime = 1.0f;

    [Header("Audio (необязательно)")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip lockClip;

    private static readonly Color Cyan = new Color(0.25f, 0.85f, 1f);
    private static readonly Color Green = new Color(0.49f, 0.99f, 0.60f);
    private static readonly Color Red = new Color(1f, 0.42f, 0.42f);
    private static readonly Color Amber = new Color(1f, 0.78f, 0.34f);
    private static readonly Color TextMain = new Color(0.90f, 0.93f, 0.96f);
    private static readonly Color TextDim = new Color(0.55f, 0.60f, 0.67f);

    private const int SW = 560;
    private const int SH = 240;
    private const int TickCount = 41;

    private GameObject _canvasGo;
    private CanvasGroup _group;
    private RectTransform _panel;
    private Image _flash, _chipBg, _barFill, _probMarker, _arc, _ringOuter;
    private TMP_Text _chipText, _signalValue, _freqText, _percent, _caption, _hint;
    private RectTransform _knobRot;
    private UiDial _dial;
    private Image[] _ticks;
    private RawImage _scopeImg;
    private Texture2D _scopeTex;
    private Color32[] _scopePx, _scopeBg;

    private bool _built;
    private bool _prepared;
    private float _truth;
    private float _ideal;
    private float _quality;
    private float _shownQ;
    private float _lockTimer;
    private float _reveal;
    private bool _locked;
    private float _phase;
    private float _flashT = 1f;
    private float _stress, _elapsed;

    // ===================================================================
    // Жизненный цикл
    // ===================================================================

    private void OnEnable()
    {
        if (!_built)
        {
            _built = true;
            if (font == null && DayUI.Instance != null) font = DayUI.Instance.Font;
            BuildUi();
            HideOldElements();
        }
        if (!_prepared) Prepare();
        _canvasGo.SetActive(true);
        _group.alpha = 0f;
    }

    private void OnDisable()
    {
        if (_canvasGo != null) _canvasGo.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_canvasGo != null) Destroy(_canvasGo);
        if (_scopeTex != null) Destroy(_scopeTex);
    }

    private void Hide(Component c)
    {
        if (c == null) return;
        GameObject g = c.gameObject;
        if (g == gameObject || transform.IsChildOf(g.transform)) return;   // себя и родителей не трогаем
        g.SetActive(false);
    }

    private void HideOldElements()
    {
        Hide(wave);
        Hide(slider);
        Hide(percentText);
        Hide(statusText);
        Hide(hintText);
    }

    private void Prepare()
    {
        _prepared = true;
        bool isReplicant = GameState.SuspectIsReplicant;

        // В 25% случаев запись неоднозначна: игроку придётся опираться на пульс и зрачок.
     CaseFile cf = CaseFile.Current;
_truth = cf != null ? cf.model.voiceSynth : (GameState.SuspectIsReplicant ? 80f : 15f);
_stress = cf != null ? cf.model.voiceStress : 20f;

        _ideal = Random.Range(0.25f, 0.85f);
        float start;
        do { start = Random.value; } while (Mathf.Abs(start - _ideal) < 0.3f);
        _dial.Value01 = start;
    }

    // ===================================================================
    // Update
    // ===================================================================

    private void Update()
    {
        if (!_built) return;
        float dt = Time.unscaledDeltaTime;

        bool active = CameraTranzition.InPC && !CameraTranzition.InTransition;
        _group.alpha = Mathf.MoveTowards(_group.alpha, active ? 1f : 0f, dt * 5f);
        _group.blocksRaycasts = active;
        _group.interactable = active;
        if (!active && _group.alpha <= 0.01f) return;

        bool hasTape = GameState.TapeLoaded;

        if (hasTape && !_locked && active) HandleInput(dt);
        if (hasTape && !_locked && active) _elapsed += dt;

        // качество сигнала
        float d = Mathf.Abs(_dial.Value01 - _ideal);
        float q = 1f - Mathf.Clamp01(d / 0.22f);
        _quality = q * q * (3f - 2f * q);
        _shownQ = Mathf.Lerp(_shownQ, _locked ? 1f : _quality, 1f - Mathf.Exp(-10f * dt));

        if (hasTape && !_locked && active)
        {
            if (_quality >= lockThreshold)
            {
                _lockTimer += dt;
                if (_lockTimer >= lockTime) LockOn();
            }
            else
            {
                _lockTimer = Mathf.Max(0f, _lockTimer - dt * 2f);
            }
        }

        _phase += dt * (3f + (1f - _shownQ) * 4f);
        if (_locked) _reveal = Mathf.Clamp01(_reveal + dt / 1.4f);
        _flashT += dt;

        UpdateVisuals(hasTape);
        DrawScope(hasTape);
    }

    private void HandleInput(float dt)
    {
        float delta = Input.mouseScrollDelta.y * wheelStep;

        float axis = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) axis -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) axis += 1f;

        float fine = Input.GetKey(KeyCode.LeftShift) ? 0.25f : 1f;
        delta += axis * keySpeed * fine * dt;

        if (!Mathf.Approximately(delta, 0f))
            _dial.Value01 = Mathf.Clamp01(_dial.Value01 + delta);
    }

    private void LockOn()
    {
        float err = Mathf.Lerp(6f, 24f, Mathf.Clamp01(_elapsed / 15f));
_truth = Mathf.Clamp(_truth + Random.Range(-err, err), 0f, 100f);
_stress = Mathf.Clamp(_stress + Random.Range(-err, err), 0f, 100f);
        _locked = true;
        _reveal = 0f;
        _flashT = 0f;
        GameState.TapeAnalyzed = true;
        Achievements.Add("golden_ear");
        if (audioSource != null && lockClip != null)
            audioSource.PlayOneShot(lockClip);
    }

    // ===================================================================
    // Визуал
    // ===================================================================

    private Color QualityColor(float q)
    {
        if (_locked) return Green;
        return q < 0.5f ? Color.Lerp(Red, Amber, q * 2f) : Color.Lerp(Amber, Cyan, (q - 0.5f) * 2f);
    }

    private void UpdateVisuals(bool hasTape)
    {
        float t = Time.unscaledTime;
        Color qc = QualityColor(_shownQ);

        // ручка
        float v = _dial.Value01;
        float deg = -135f + 270f * v;
        _knobRot.localRotation = Quaternion.Euler(0f, 0f, -deg);

        float freq = Mathf.Lerp(1.0f, 8.0f, v);
        string fs = freq.ToString("F2");
        if (_freqText.text != fs) _freqText.text = fs;

        _arc.fillAmount = 0.75f * _shownQ;
        _arc.color = new Color(qc.r, qc.g, qc.b, 0.9f);
        _ringOuter.color = new Color(qc.r, qc.g, qc.b, 0.30f + (_locked ? 0.2f * Mathf.Sin(t * 6f) : 0f));

        for (int i = 0; i < TickCount; i++)
        {
            bool lit = (float)i / (TickCount - 1) <= v;
            Color c = lit ? Color.Lerp(Cyan, qc, 0.6f) : new Color(1f, 1f, 1f, 0.16f);
            _ticks[i].color = c;
        }

        // сигнал
        _barFill.rectTransform.anchorMax = new Vector2(Mathf.Max(0.02f, _shownQ), 1f);
        _barFill.color = new Color(qc.r, qc.g, qc.b, 0.95f);
        string sig = Mathf.RoundToInt(_shownQ * 100f) + "%";
        if (_signalValue.text != sig) _signalValue.text = sig;
        _signalValue.color = qc;

        // статус
        string chip;
        Color chipCol;
        if (!hasTape) { chip = Loc.T("NO RECORDING", "НЕТ ЗАПИСИ"); chipCol = Red; }
        else if (_locked) { chip = Loc.T("SIGNAL LOCKED", "СИГНАЛ ЗАХВАЧЕН"); chipCol = Green; }
        else if (_lockTimer > 0.05f) { chip = Loc.T("LOCKING ", "ЗАХВАТ ") + Mathf.RoundToInt(100f * _lockTimer / lockTime) + "%"; chipCol = Cyan; }
        else { chip = Loc.T("SEARCHING", "ПОИСК СИГНАЛА"); chipCol = Amber; }
        if (_chipText.text != chip) _chipText.text = chip;
        _chipText.color = chipCol;
        _chipBg.color = new Color(chipCol.r, chipCol.g, chipCol.b, 0.16f);

        // вероятность репликанта
        if (!hasTape)
        {
            _percent.text = "--";
            _percent.color = TextDim;
            _caption.text = Loc.T("Insert a cassette before the interrogation", "Вставьте кассету до начала допроса");
            _caption.color = TextDim;
            _probMarker.gameObject.SetActive(false);
        }
        else if (_locked)
        {
            float shown = Mathf.Lerp(0f, _truth, UiFx.EaseOutCubic(_reveal));
            Color pc = _truth >= 60f ? Red : (_truth <= 40f ? Green : Amber);
            _percent.text = Mathf.RoundToInt(shown) + "%";
            _percent.color = pc;
            _caption.text = _truth >= 60f ? Loc.T("REPLICANT LIKELY", "ВЕРОЯТНО РЕПЛИКАНТ")
                          : (_truth <= 40f ? Loc.T("HUMAN LIKELY", "ВЕРОЯТНО ЧЕЛОВЕК")
                                           : Loc.T("INCONCLUSIVE: RELY ON PULSE AND PUPIL", "НЕОДНОЗНАЧНО: ОПИРАЙТЕСЬ НА ПУЛЬС И ЗРАЧОК"));
          _caption.text += "   " + Loc.T("STRESS ", "СТРЕСС ") + Mathf.RoundToInt(_stress * UiFx.EaseOutCubic(_reveal)) + "%";
_caption.fontSize = 24;
            _caption.color = pc;
            _probMarker.gameObject.SetActive(true);
            _probMarker.rectTransform.anchorMin = new Vector2(shown / 100f, 0f);
            _probMarker.rectTransform.anchorMax = new Vector2(shown / 100f, 1f);
        }
        else
        {
            float noise = Mathf.PerlinNoise(t * 6f, 3.7f) * 100f;
            float shown = Mathf.Lerp(noise, _truth, _shownQ * _shownQ);
            _percent.text = Mathf.RoundToInt(shown) + "%";
            _percent.color = new Color(1f, 1f, 1f, 0.25f + 0.35f * _shownQ);
            _caption.text = Loc.T("Lock the signal to read the result", "Поймай сигнал, чтобы увидеть результат");
            _caption.color = TextDim;
            _probMarker.gameObject.SetActive(false);
        }

        // вспышка при захвате
        float fa = Mathf.Clamp01(1f - _flashT / 0.6f);
        _flash.color = new Color(1f, 1f, 1f, 0.28f * fa * fa);
    }

    private void BuildScopeBackground()
    {
        _scopeBg = new Color32[SW * SH];
        for (int y = 0; y < SH; y++)
        {
            for (int x = 0; x < SW; x++)
            {
                float nx = (x / (float)(SW - 1)) * 2f - 1f;
                float ny = (y / (float)(SH - 1)) * 2f - 1f;
                float vig = 1f - 0.35f * (nx * nx + ny * ny) * 0.5f;

                float r = 6f * vig, g = 11f * vig, b = 16f * vig;

                bool gridV = x % 40 == 0;
                bool gridH = y % 40 == 0;
                bool center = y == SH / 2;
                float line = center ? 0.22f : ((gridV || gridH) ? 0.08f : 0f);
                r = Mathf.Lerp(r, 120f, line);
                g = Mathf.Lerp(g, 200f, line);
                b = Mathf.Lerp(b, 255f, line);

                _scopeBg[y * SW + x] = new Color32((byte)r, (byte)g, (byte)b, 255);
            }
        }
    }

    private void Blend(int x, int y, Color c, float a)
    {
        if (x < 0 || x >= SW || y < 0 || y >= SH || a <= 0.003f) return;
        int idx = y * SW + x;
        Color32 d = _scopePx[idx];
        a = Mathf.Clamp01(a);
        _scopePx[idx] = new Color32(
            (byte)Mathf.Lerp(d.r, c.r * 255f, a),
            (byte)Mathf.Lerp(d.g, c.g * 255f, a),
            (byte)Mathf.Lerp(d.b, c.b * 255f, a), 255);
    }

    private void DrawScope(bool hasTape)
    {
        System.Array.Copy(_scopeBg, _scopePx, _scopePx.Length);

        float q = hasTape ? _shownQ : 0f;
        Color lineCol = hasTape ? QualityColor(q) : new Color(0.4f, 0.45f, 0.5f);
        float t = Time.unscaledTime;
        float amp = SH * 0.36f;
        float chaos = 1f - q;
        float cleanMix = q * q;

        float prevY = 0f;
        for (int x = 0; x < SW; x++)
        {
            float u = x / (float)(SW - 1);

            float clean = Mathf.Sin(u * Mathf.PI * 2f * 3f - _phase);
            float chaotic =
                0.55f * Mathf.Sin(u * Mathf.PI * 2f * (9f + chaos * 5f) + _phase * 1.7f) +
                0.45f * Mathf.Sin(u * Mathf.PI * 2f * 17f - _phase * 2.3f + 1f) +
                (Mathf.PerlinNoise(u * 18f, t * 6f) - 0.5f) * 1.3f;

            float y = SH * 0.5f + Mathf.Lerp(chaotic, clean, cleanMix) * amp * Mathf.Lerp(1f, 0.9f, q);
            if (!hasTape) y = SH * 0.5f;

            float y0 = x == 0 ? y : prevY;
            prevY = y;
            float lo = Mathf.Min(y0, y);
            float hi = Mathf.Max(y0, y);

            int from = Mathf.FloorToInt(lo) - 7;
            int to = Mathf.CeilToInt(hi) + 7;
            float glowStrength = _locked ? 0.55f : 0.32f;
            for (int py = from; py <= to; py++)
            {
                float dist = py < lo ? lo - py : (py > hi ? py - hi : 0f);
                float core = Mathf.Clamp01(1.8f - dist);
                float glow = Mathf.Clamp01(1f - dist / 6.5f) * glowStrength;
                Blend(x, py, lineCol, Mathf.Max(core, glow));
            }
        }

        _scopeTex.SetPixels32(_scopePx);
        _scopeTex.Apply(false);
    }

    // ===================================================================
    // Построение
    // ===================================================================

    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private TMP_Text Label(Transform parent, string name, string text, int size, TextAlignmentOptions align, Color color,
                           float x, float y, float w, float h)
    {
        TMP_Text t = UiFx.Text(parent, name, size, align, color, font);
        t.text = text;
        t.enableWordWrapping = false;
        Place(t.rectTransform, x, y, w, h);
        return t;
    }

    private void BuildUi()
    {
        _canvasGo = new GameObject("VoiceAnalyzerCanvas");
        var canvas = _canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 70;
        var scaler = _canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        _canvasGo.AddComponent<GraphicRaycaster>();
        RectTransform canvasRt = (RectTransform)_canvasGo.transform;

        // корень с общей прозрачностью
        RectTransform root = UiFx.Rect("Root", canvasRt);
        UiFx.Stretch(root);
        _group = root.gameObject.AddComponent<CanvasGroup>();

        Image dim = UiFx.Img(root, "Dim", null, new Color(0f, 0f, 0f, 0.55f));
        dim.raycastTarget = true;
        UiFx.Stretch(dim.rectTransform);

        Image border = UiFx.Img(root, "Border", UiFx.Rounded(30), new Color(Cyan.r, Cyan.g, Cyan.b, 0.28f), true);
        UiFx.Anchor(border.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1246f, 726f));

        _panel = UiFx.Rect("Panel", root);
        UiFx.Anchor(_panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1240f, 720f));
        UiFx.Panel(_panel, new Color(0.03f, 0.05f, 0.08f, 0.97f), 28);

        // заголовок и статус
        TMP_Text title = Label(_panel, "Title", Loc.T("VOICE ANALYSIS", "АНАЛИЗ ГОЛОСА"), 32, TextAlignmentOptions.TopLeft, Color.white, 44f, 26f, 700f, 44f);
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 6f;
        Label(_panel, "Sub", Loc.T("Tune the frequency until the waveform turns clean", "Подстрой частоту, пока волна не станет чистой"),
              20, TextAlignmentOptions.TopLeft, TextDim, 44f, 72f, 800f, 28f);

        RectTransform chip = UiFx.Rect("Chip", _panel);
        chip.anchorMin = chip.anchorMax = new Vector2(1f, 1f);
        chip.pivot = new Vector2(1f, 1f);
        chip.anchoredPosition = new Vector2(-44f, -30f);
        chip.sizeDelta = new Vector2(320f, 42f);
        _chipBg = UiFx.Panel(chip, new Color(1f, 1f, 1f, 0.1f), 16);
        _chipText = UiFx.Text(chip, "Text", 20, TextAlignmentOptions.Center, Amber, font);
        _chipText.fontStyle = FontStyles.Bold;
        _chipText.characterSpacing = 3f;
        _chipText.enableWordWrapping = false;
        UiFx.Stretch(_chipText.rectTransform);

        // осциллограмма
        RectTransform scope = UiFx.Rect("Scope", _panel);
        Place(scope, 44f, 116f, 700f, 330f);
        UiFx.Panel(scope, new Color(0.02f, 0.03f, 0.05f, 1f), 18);
        Label(scope, "ScopeLabel", Loc.T("OSCILLOSCOPE", "ОСЦИЛЛОГРАФ"), 14, TextAlignmentOptions.TopLeft, TextDim, 20f, 12f, 300f, 20f).characterSpacing = 4f;

        RectTransform scopeImgRt = UiFx.Rect("Wave", scope);
        UiFx.Stretch(scopeImgRt, 12f, 12f, 36f, 12f);
        _scopeImg = scopeImgRt.gameObject.AddComponent<RawImage>();
        _scopeImg.raycastTarget = false;
        _scopeTex = new Texture2D(SW, SH, TextureFormat.RGBA32, false);
        _scopeTex.wrapMode = TextureWrapMode.Clamp;
        _scopeTex.filterMode = FilterMode.Bilinear;
        _scopePx = new Color32[SW * SH];
        BuildScopeBackground();
        _scopeImg.texture = _scopeTex;

        // качество сигнала
        RectTransform sig = UiFx.Rect("Signal", _panel);
        Place(sig, 44f, 462f, 700f, 70f);
        Label(sig, "Label", Loc.T("SIGNAL QUALITY", "КАЧЕСТВО СИГНАЛА"), 20, TextAlignmentOptions.TopLeft, TextDim, 0f, 0f, 400f, 28f).characterSpacing = 3f;
        _signalValue = UiFx.Text(sig, "Value", 34, TextAlignmentOptions.TopRight, Cyan, font);
        _signalValue.fontStyle = FontStyles.Bold;
        _signalValue.enableWordWrapping = false;
        _signalValue.rectTransform.anchorMin = _signalValue.rectTransform.anchorMax = new Vector2(1f, 1f);
        _signalValue.rectTransform.pivot = new Vector2(1f, 1f);
        _signalValue.rectTransform.anchoredPosition = new Vector2(0f, 2f);
        _signalValue.rectTransform.sizeDelta = new Vector2(200f, 40f);

        RectTransform barBg = UiFx.Rect("Bar", sig);
        barBg.anchorMin = new Vector2(0f, 0f);
        barBg.anchorMax = new Vector2(1f, 0f);
        barBg.pivot = new Vector2(0.5f, 0f);
        barBg.offsetMin = new Vector2(0f, 4f);
        barBg.offsetMax = new Vector2(0f, 24f);
        UiFx.Panel(barBg, new Color(1f, 1f, 1f, 0.08f), 10);
        _barFill = UiFx.Img(barBg, "Fill", UiFx.Rounded(10), Cyan, true);
        _barFill.rectTransform.anchorMin = new Vector2(0f, 0f);
        _barFill.rectTransform.anchorMax = new Vector2(0.02f, 1f);
        _barFill.rectTransform.offsetMin = Vector2.zero;
        _barFill.rectTransform.offsetMax = Vector2.zero;

        BuildDial();
        BuildProbability();

        Label(_panel, "Hint",
            Loc.T("[Drag the knob] or [wheel / A D] tune     [Shift] fine     [Q] back",
                  "[Тяни ручку] или [колесо / A D] настройка     [Shift] точнее     [Q] назад"),
            17, TextAlignmentOptions.TopLeft, TextDim, 44f, 690f, 1152f, 24f);

        // вспышка при захвате
        _flash = UiFx.Img(_panel, "Flash", UiFx.Rounded(28), new Color(1f, 1f, 1f, 0f), true);
        UiFx.Stretch(_flash.rectTransform);
    }

    private void BuildDial()
    {
        RectTransform dialRt = UiFx.Rect("Dial", _panel);
        dialRt.anchorMin = dialRt.anchorMax = new Vector2(0f, 1f);
        dialRt.pivot = new Vector2(0.5f, 0.5f);
        dialRt.anchoredPosition = new Vector2(993f, -288f);
        dialRt.sizeDelta = new Vector2(340f, 340f);

        var hit = dialRt.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        _dial = dialRt.gameObject.AddComponent<UiDial>();

        _ringOuter = UiFx.Img(dialRt, "RingOuter", UiFx.Ring(0.025f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.3f));
        UiFx.Stretch(_ringOuter.rectTransform);

        // дуга качества сигнала (270 градусов, начинается слева снизу)
        _arc = UiFx.Img(dialRt, "Arc", UiFx.Ring(0.07f), Cyan);
        UiFx.Anchor(_arc.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300f, 300f));
        _arc.type = Image.Type.Filled;
        _arc.fillMethod = Image.FillMethod.Radial360;
        _arc.fillOrigin = (int)Image.Origin360.Top;
        _arc.fillClockwise = true;
        _arc.fillAmount = 0f;
        _arc.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 135f);

        // риски
        _ticks = new Image[TickCount];
        for (int i = 0; i < TickCount; i++)
        {
            float deg = -135f + 270f * i / (TickCount - 1);
            RectTransform tc = UiFx.Rect("Tick", dialRt);
            tc.anchorMin = tc.anchorMax = new Vector2(0.5f, 0.5f);
            tc.anchoredPosition = Vector2.zero;
            tc.sizeDelta = Vector2.zero;
            tc.localRotation = Quaternion.Euler(0f, 0f, -deg);

            bool major = i % 5 == 0;
            Image tick = UiFx.Img(tc, "T", UiFx.Rounded(2), new Color(1f, 1f, 1f, 0.16f), true);
            RectTransform tr = tick.rectTransform;
            tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.5f);
            tr.pivot = new Vector2(0.5f, 0.5f);
            tr.anchoredPosition = new Vector2(0f, 142f);
            tr.sizeDelta = major ? new Vector2(4f, 20f) : new Vector2(3f, 11f);
            _ticks[i] = tick;
        }

        // корпус ручки
        Image knob = UiFx.Img(dialRt, "Knob", UiFx.Circle(), new Color(0.07f, 0.10f, 0.15f, 1f));
        UiFx.Anchor(knob.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(224f, 224f));
        Image knobEdge = UiFx.Img(knob.transform, "Edge", UiFx.Ring(0.03f), new Color(Cyan.r, Cyan.g, Cyan.b, 0.55f));
        UiFx.Stretch(knobEdge.rectTransform);
        Image knobInner = UiFx.Img(knob.transform, "Inner", UiFx.Circle(), new Color(0.10f, 0.14f, 0.20f, 1f));
        UiFx.Anchor(knobInner.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(172f, 172f));

        // указатель
        _knobRot = UiFx.Rect("Pointer", dialRt);
        UiFx.Anchor(_knobRot, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(224f, 224f));
        Image bar = UiFx.Img(_knobRot, "Bar", UiFx.Rounded(4), Cyan, true);
        UiFx.Anchor(bar.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -10f), new Vector2(8f, 44f));
        Image dot = UiFx.Img(_knobRot, "Dot", UiFx.Circle(), Color.white);
        UiFx.Anchor(dot.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(14f, 14f));

        // частота в центре
        _freqText = UiFx.Text(dialRt, "Freq", 46, TextAlignmentOptions.Center, Color.white, font);
        _freqText.fontStyle = FontStyles.Bold;
        _freqText.enableWordWrapping = false;
        UiFx.Anchor(_freqText.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 8f), new Vector2(180f, 60f));
        TMP_Text unit = UiFx.Text(dialRt, "Unit", 20, TextAlignmentOptions.Center, TextDim, font);
        unit.text = Loc.T("kHz", "кГц");
        UiFx.Anchor(unit.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -30f), new Vector2(120f, 28f));

        Label(_panel, "DialHint", Loc.T("FREQUENCY", "ЧАСТОТА"), 18, TextAlignmentOptions.Top, TextDim, 823f, 466f, 340f, 24f).characterSpacing = 4f;
    }

    private void BuildProbability()
    {
        RectTransform prob = UiFx.Rect("Probability", _panel);
        Place(prob, 44f, 548f, 1152f, 128f);
        UiFx.Panel(prob, new Color(1f, 1f, 1f, 0.05f), 20);

        Label(prob, "Label", Loc.T("REPLICANT PROBABILITY", "ВЕРОЯТНОСТЬ РЕПЛИКАНТА"), 20, TextAlignmentOptions.TopLeft, TextDim, 28f, 12f, 800f, 26f).characterSpacing = 3f;

        _percent = Label(prob, "Percent", "--", 76, TextAlignmentOptions.TopLeft, TextDim, 28f, 36f, 340f, 84f);
        _percent.fontStyle = FontStyles.Bold;

        _caption = Label(prob, "Caption", "", 30, TextAlignmentOptions.TopLeft, TextDim, 380f, 56f, 740f, 44f);
        _caption.fontStyle = FontStyles.Bold;

        // зоны: человек / неоднозначно / репликант
        RectTransform zones = UiFx.Rect("Zones", prob);
        zones.anchorMin = new Vector2(0f, 0f);
        zones.anchorMax = new Vector2(1f, 0f);
        zones.pivot = new Vector2(0.5f, 0f);
        zones.offsetMin = new Vector2(28f, 14f);
        zones.offsetMax = new Vector2(-28f, 26f);
        MakeZone(zones, 0f, 0.4f, Green);
        MakeZone(zones, 0.4f, 0.6f, Amber);
        MakeZone(zones, 0.6f, 1f, Red);

        _probMarker = UiFx.Img(zones, "Marker", UiFx.Rounded(2), Color.white, true);
        RectTransform m = _probMarker.rectTransform;
        m.anchorMin = new Vector2(0f, 0f);
        m.anchorMax = new Vector2(0f, 1f);
        m.pivot = new Vector2(0.5f, 0.5f);
        m.sizeDelta = new Vector2(5f, 14f);
        m.anchoredPosition = Vector2.zero;
        _probMarker.gameObject.SetActive(false);
    }

    private void MakeZone(Transform parent, float from, float to, Color c)
    {
        Image z = UiFx.Img(parent, "Zone", UiFx.Rounded(4), new Color(c.r, c.g, c.b, 0.35f), true);
        RectTransform r = z.rectTransform;
        r.anchorMin = new Vector2(from, 0f);
        r.anchorMax = new Vector2(to, 1f);
        r.offsetMin = new Vector2(1.5f, 0f);
        r.offsetMax = new Vector2(-1.5f, 0f);
    }
}