using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class AchievementsUI : MonoBehaviour
{
    public static AchievementsUI Instance { get; private set; }

    public static bool IsOpen
    {
        get { return Instance != null && (Instance._open || Time.frameCount == Instance._closedFrame); }
    }

    public static void Open()
    {
        Create();
        Instance.OpenList();
    }

    [RuntimeInitializeOnLoadMethod]
    private static void Create()
    {
        if (Instance != null) return;
        var go = new GameObject("AchievementsUI");
        DontDestroyOnLoad(go);
        go.AddComponent<AchievementsUI>();
    }

    private static readonly Color PanelC = new Color(0.035f, 0.05f, 0.06f, 0.985f);
    private static readonly Color RowOn = new Color(0.12f, 0.17f, 0.16f, 1f);
    private static readonly Color RowOff = new Color(0.075f, 0.095f, 0.10f, 1f);
    private static readonly Color TextMain = new Color(0.91f, 0.89f, 0.80f);
    private static readonly Color TextDim = new Color(0.57f, 0.62f, 0.60f);
    private static readonly Color Accent = new Color(0.40f, 0.76f, 0.67f);
    private static readonly Color TileOff = new Color(0.17f, 0.19f, 0.23f, 1f);

    private class IconView
    {
        public Image tile, glyph;
        public TMP_Text q;
    }

    private static readonly AchDef Hint = new AchDef("hint", "Achievements are here", "Open them from the pause menu (Esc).", 1, false, AchIcon.Star, new Color(0.70f, 0.55f, 0.20f));

    public static void ShowHint()
    {
        if (PlayerPrefs.GetInt("ach.hint", 0) == 1) return;
        PlayerPrefs.SetInt("ach.hint", 1);
        PlayerPrefs.Save();
        Create();
        Instance.Enqueue(Hint);
    }

    private static readonly Dictionary<AchIcon, Sprite> Sprites = new Dictionary<AchIcon, Sprite>();

    private bool _built, _open, _running;
    private int _closedFrame = -1;
    private TMP_FontAsset font;
    private RectTransform _canvasRt, _toast, _listRoot, _content;
    private CanvasGroup _toastGroup, _listGroup;
    private IconView _toastIcon;
    private TMP_Text _toastTitle, _toastDesc, _toastLabel, _countText;
    private Image _barFill;
    private ScrollRect _scroll;
    private AudioSource _source;
    private AudioClip _chime;
    private readonly Queue<AchDef> _queue = new Queue<AchDef>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        _source = gameObject.AddComponent<AudioSource>();
        _source.playOnAwake = false;
        _source.spatialBlend = 0f;
        _source.ignoreListenerPause = true;
        _chime = MakeChime();
        Achievements.Unlocked += OnUnlocked;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Achievements.Unlocked -= OnUnlocked;
            Instance = null;
        }
    }

    private void Update()
    {
        if (_open && Input.GetKeyDown(KeyCode.Escape)) CloseList();
    }

    private void OnUnlocked(AchDef d)
    {
        Enqueue(d);
    }

    private void Enqueue(AchDef d)
    {
        EnsureBuilt();
        _queue.Enqueue(d);
        if (!_running) StartCoroutine(ToastLoop());
    }

    private void EnsureBuilt()
    {
        if (_built) return;
        _built = true;
        font = DayUI.Instance != null ? DayUI.Instance.Font : null;

        var cgo = new GameObject("Canvas");
        cgo.transform.SetParent(transform, false);
        var canvas = cgo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        var scaler = cgo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        cgo.AddComponent<GraphicRaycaster>();
        _canvasRt = (RectTransform)cgo.transform;

        BuildToast();
        BuildList();
        _listRoot.gameObject.SetActive(false);
    }

    private static void Place(RectTransform rt, float x, float y, float w, float h)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
    }

    private IconView MakeIcon(Transform parent, float size)
    {
        var v = new IconView();
        v.tile = UiFx.Img(parent, "Icon", UiFx.Rounded(8), TileOff, true);
        UiFx.Layout(v.tile.gameObject, size, size, size, size);

        v.glyph = UiFx.Img(v.tile.transform, "Glyph", null, Color.white);
        float m = size * 0.17f;
        UiFx.Stretch(v.glyph.rectTransform, m, m, m, m);
        v.glyph.preserveAspect = true;

        v.q = UiFx.Text(v.tile.transform, "Q", Mathf.RoundToInt(size * 0.55f), TextAlignmentOptions.Center, TextDim, font);
        v.q.fontStyle = FontStyles.Bold;
        v.q.text = "?";
        UiFx.Stretch(v.q.rectTransform);
        return v;
    }

    private void SetIcon(IconView v, AchDef d, bool unlocked)
    {
        if (unlocked)
        {
            v.tile.color = d.color;
            v.glyph.sprite = GetSprite(d.icon);
            v.glyph.color = new Color(1f, 1f, 1f, 0.92f);
            v.glyph.gameObject.SetActive(true);
            v.q.gameObject.SetActive(false);
        }
        else
        {
            v.tile.color = TileOff;
            v.glyph.gameObject.SetActive(false);
            v.q.gameObject.SetActive(true);
        }
    }

    private Button MakeButton(Transform parent, string text)
    {
        RectTransform rt = UiFx.Rect("Button", parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = UiFx.Rounded(8);
        img.type = Image.Type.Sliced;
        img.color = Color.white;

        var b = rt.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        ColorBlock c = b.colors;
        c.normalColor = new Color(0.17f, 0.21f, 0.26f, 1f);
        c.highlightedColor = new Color(0.26f, 0.38f, 0.48f, 1f);
        c.pressedColor = new Color(0.14f, 0.26f, 0.34f, 1f);
        c.selectedColor = c.normalColor;
        b.colors = c;

        TMP_Text l = UiFx.Text(rt, "Label", 20, TextAlignmentOptions.Center, Color.white, font);
        l.fontStyle = FontStyles.Bold;
        l.characterSpacing = 3f;
        l.text = text;
        UiFx.Stretch(l.rectTransform);

        rt.gameObject.AddComponent<UiButtonFx>();
        return b;
    }

    private void BuildToast()
    {
        _toast = UiFx.Rect("Toast", _canvasRt);
        UiFx.Anchor(_toast, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, -150f), new Vector2(520f, 112f));
        UiFx.Panel(_toast, new Color(0.075f, 0.09f, 0.115f, 0.98f), 8);
        _toastGroup = _toast.gameObject.AddComponent<CanvasGroup>();
        _toastGroup.alpha = 0f;
        _toastGroup.blocksRaycasts = false;
        _toastGroup.interactable = false;

        _toastIcon = MakeIcon(_toast, 80f);
        UiFx.Anchor(_toastIcon.tile.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(80f, 80f));

        RectTransform col = UiFx.Rect("Text", _toast);
        UiFx.Stretch(col, 110f, 14f, 10f, 10f);
        var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 2f;
        v.childAlignment = TextAnchor.MiddleLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        TMP_Text label = UiFx.Text(col, "Label", 15, TextAlignmentOptions.MidlineLeft, Accent, font);
        _toastLabel = label;
        label.text = "ACHIEVEMENT UNLOCKED";
        label.characterSpacing = 3f;
        label.enableWordWrapping = false;
        UiFx.Layout(label.gameObject, minH: 20f, prefH: 20f);

        _toastTitle = UiFx.Text(col, "Title", 27, TextAlignmentOptions.MidlineLeft, Color.white, font);
        _toastTitle.fontStyle = FontStyles.Bold;
        _toastTitle.enableWordWrapping = false;
        UiFx.Layout(_toastTitle.gameObject, minH: 34f, prefH: 34f);

        _toastDesc = UiFx.Text(col, "Desc", 18, TextAlignmentOptions.TopLeft, TextDim, font);
        UiFx.Layout(_toastDesc.gameObject, minH: 24f);
    }

    private IEnumerator ToastLoop()
    {
        _running = true;
        RectTransform rt = _toast;
        while (_queue.Count > 0)
        {
            AchDef d = _queue.Dequeue();
            SetIcon(_toastIcon, d, true);
            _toastTitle.text = d.title;
            _toastDesc.text = d.desc;
            _toastLabel.text = d == Hint ? "ACHIEVEMENTS" : "ACHIEVEMENT UNLOCKED";
            if (_source != null && _chime != null) _source.PlayOneShot(_chime, 0.8f);

            float t = 0f;
            while (t < 0.45f)
            {
                t += Time.unscaledDeltaTime;
                float k = UiFx.EaseOutCubic(t / 0.45f);
                _toastGroup.alpha = k;
                rt.anchoredPosition = new Vector2(-30f, Mathf.Lerp(-150f, 30f, k));
                yield return null;
            }
            _toastGroup.alpha = 1f;
            rt.anchoredPosition = new Vector2(-30f, 30f);

            yield return new WaitForSecondsRealtime(4.5f);

            t = 0f;
            while (t < 0.35f)
            {
                t += Time.unscaledDeltaTime;
                float k = Mathf.Clamp01(t / 0.35f);
                _toastGroup.alpha = 1f - k;
                rt.anchoredPosition = new Vector2(-30f, Mathf.Lerp(30f, -150f, k * k));
                yield return null;
            }
            _toastGroup.alpha = 0f;
            yield return new WaitForSecondsRealtime(0.25f);
        }
        _running = false;
    }

    private void BuildList()
    {
        _listRoot = UiFx.Rect("List", _canvasRt);
        UiFx.Stretch(_listRoot);
        var dim = _listRoot.gameObject.AddComponent<Image>();
        dim.color = new Color(0f, 0f, 0f, 0.75f);
        dim.raycastTarget = true;
        _listGroup = _listRoot.gameObject.AddComponent<CanvasGroup>();

        Vector2 mid = new Vector2(0.5f, 0.5f);
        RectTransform panel = UiFx.Rect("Panel", _listRoot);
        UiFx.Anchor(panel, mid, mid, Vector2.zero, new Vector2(0f, 0f));
        panel.anchorMin = new Vector2(0.16f, 0.10f); panel.anchorMax = new Vector2(0.84f, 0.90f); panel.offsetMin = Vector2.zero; panel.offsetMax = Vector2.zero;
        UiFx.Panel(panel, PanelC, 10);

        TMP_Text title = UiFx.Text(panel, "Title", 34, TextAlignmentOptions.TopLeft, Color.white, font);
        title.text = "ACHIEVEMENTS";
        title.fontStyle = FontStyles.Bold;
        title.characterSpacing = 4f;
        title.enableWordWrapping = false;
        UiFx.Anchor(title.rectTransform, new Vector2(0f,1f), new Vector2(0f,1f), new Vector2(34f,-24f), new Vector2(600f,48f));

        _countText = UiFx.Text(panel, "Count", 21, TextAlignmentOptions.TopLeft, TextDim, font);
        _countText.enableWordWrapping = false;
        UiFx.Anchor(_countText.rectTransform, new Vector2(0f,1f), new Vector2(0f,1f), new Vector2(34f,-76f), new Vector2(700f,28f));

        RectTransform bar = UiFx.Rect("Bar", panel);
        UiFx.Anchor(bar, new Vector2(0f,1f), new Vector2(1f,1f), new Vector2(34f,-118f), new Vector2(-34f,-128f));
        UiFx.Panel(bar, new Color(1f, 1f, 1f, 0.08f), 3);
        _barFill = UiFx.Img(bar, "Fill", UiFx.Rounded(3), Accent, true);
        _barFill.rectTransform.anchorMin = Vector2.zero;
        _barFill.rectTransform.anchorMax = new Vector2(0f, 1f);
        _barFill.rectTransform.offsetMin = Vector2.zero;
        _barFill.rectTransform.offsetMax = Vector2.zero;

        Button close = MakeButton(panel, "CLOSE");
        UiFx.Anchor((RectTransform)close.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-40f, -28f), new Vector2(130f, 44f));
        close.onClick.AddListener(CloseList);

        RectTransform scrollRt = UiFx.Rect("Scroll", panel);
        UiFx.Anchor(scrollRt, Vector2.zero, Vector2.one, new Vector2(24f,24f), new Vector2(-24f,-150f));
        var catcher = scrollRt.gameObject.AddComponent<Image>();
        catcher.color = new Color(0f, 0f, 0f, 0f);
        catcher.raycastTarget = true;
        _scroll = scrollRt.gameObject.AddComponent<ScrollRect>();

        RectTransform vp = UiFx.Rect("Viewport", scrollRt);
        UiFx.Stretch(vp, 0f, 16f, 0f, 0f);
        vp.gameObject.AddComponent<RectMask2D>();

        _content = UiFx.Rect("Content", vp);
        _content.anchorMin = new Vector2(0f, 1f);
        _content.anchorMax = new Vector2(1f, 1f);
        _content.pivot = new Vector2(0.5f, 1f);
        _content.anchoredPosition = Vector2.zero;
        _content.sizeDelta = Vector2.zero;
        var v = _content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 8f;
        v.childAlignment = TextAnchor.UpperCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        var fit = _content.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        RectTransform sbRt = UiFx.Rect("Scrollbar", scrollRt);
        sbRt.anchorMin = new Vector2(1f, 0f);
        sbRt.anchorMax = new Vector2(1f, 1f);
        sbRt.pivot = new Vector2(1f, 0.5f);
        sbRt.sizeDelta = new Vector2(6f, 0f);
        sbRt.anchoredPosition = Vector2.zero;
        UiFx.Panel(sbRt, new Color(1f, 1f, 1f, 0.06f), 4);
        RectTransform slide = UiFx.Rect("Sliding", sbRt);
        UiFx.Stretch(slide);
        Image handle = UiFx.Img(slide, "Handle", UiFx.Rounded(4), new Color(1f, 1f, 1f, 0.3f), true);
        handle.raycastTarget = true;
        handle.rectTransform.offsetMin = Vector2.zero;
        handle.rectTransform.offsetMax = Vector2.zero;
        Scrollbar sb = sbRt.gameObject.AddComponent<Scrollbar>();
        sb.handleRect = handle.rectTransform;
        sb.targetGraphic = handle;
        sb.direction = Scrollbar.Direction.BottomToTop;

        _scroll.content = _content;
        _scroll.viewport = vp;
        _scroll.horizontal = false;
        _scroll.vertical = true;
        _scroll.movementType = ScrollRect.MovementType.Clamped;
        _scroll.scrollSensitivity = 40f;
        _scroll.verticalScrollbar = sb;
        _scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    private void OpenList()
    {
        EnsureBuilt();
        if (EventSystem.current == null && FindObjectOfType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
        Refresh();
        _open = true;
        _listRoot.gameObject.SetActive(true);
        StartCoroutine(UiFx.Fade(_listGroup, 0f, 1f, 0.15f));
        StartCoroutine(ScrollTop());
    }

    private void CloseList()
    {
        _open = false;
        _closedFrame = Time.frameCount;
        _listRoot.gameObject.SetActive(false);
    }

    private IEnumerator ScrollTop()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        _scroll.verticalNormalizedPosition = 1f;
    }

    private void Refresh()
    {
        for (int i = _content.childCount - 1; i >= 0; i--)
        {
            _content.GetChild(i).gameObject.SetActive(false);
            Destroy(_content.GetChild(i).gameObject);
        }

        int total = Achievements.All.Length;
        int got = Achievements.UnlockedCount;
        _countText.text = got + " of " + total + " unlocked (" + Mathf.RoundToInt(100f * got / total) + "%)";
        _barFill.rectTransform.anchorMax = new Vector2((float)got / total, 1f);

        var list = new List<AchDef>(Achievements.All);
        list.Sort((a, b) =>
        {
            bool ua = Achievements.IsUnlocked(a.id), ub = Achievements.IsUnlocked(b.id);
            if (ua != ub) return ua ? -1 : 1;
            if (ua) return Achievements.UnlockTime(b.id).CompareTo(Achievements.UnlockTime(a.id));
            return Array.IndexOf(Achievements.All, a).CompareTo(Array.IndexOf(Achievements.All, b));
        });
        foreach (AchDef d in list) AddRow(d);
    }

    private void AddRow(AchDef d)
    {
        bool un = Achievements.IsUnlocked(d.id);
        bool hidden = d.secret && !un;

        RectTransform row = UiFx.Rect("Row", _content);
        UiFx.Panel(row, un ? RowOn : RowOff, 8);
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(14, 18, 12, 12);
        h.spacing = 16f;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        UiFx.Layout(row.gameObject, minH: 104f, prefH: 104f);

        IconView icon = MakeIcon(row, 76f);
        SetIcon(icon, d, un);

        RectTransform col = UiFx.Rect("Col", row);
        var v = col.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 3f;
        v.childAlignment = TextAnchor.MiddleLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        UiFx.Layout(col.gameObject, flexW: 1f);

        TMP_Text t = UiFx.Text(col, "Title", 25, TextAlignmentOptions.MidlineLeft, un ? Color.white : TextMain, font);
        t.fontStyle = FontStyles.Bold;
        t.enableWordWrapping = false;
        t.text = hidden ? "Secret Achievement" : d.title;
        UiFx.Layout(t.gameObject, minH: 32f, prefH: 32f);

        TMP_Text ds = UiFx.Text(col, "Desc", 19, TextAlignmentOptions.TopLeft, TextDim, font);
        ds.enableWordWrapping = false;
        ds.text = hidden ? "Keep playing to find out." : d.desc;
        UiFx.Layout(ds.gameObject, minH: 24f, prefH: 24f);

        if (!un && !hidden && d.goal > 1)
        {
            int p = Achievements.Progress(d.id);
            RectTransform pr = UiFx.Rect("Progress", col);
            var ph = pr.gameObject.AddComponent<HorizontalLayoutGroup>();
            ph.spacing = 12f;
            ph.childAlignment = TextAnchor.MiddleLeft;
            ph.childControlWidth = true;
            ph.childControlHeight = true;
            ph.childForceExpandWidth = false;
            ph.childForceExpandHeight = false;
            UiFx.Layout(pr.gameObject, minH: 18f, prefH: 18f);

            RectTransform track = UiFx.Rect("Track", pr);
            UiFx.Panel(track, new Color(1f, 1f, 1f, 0.08f), 3);
            UiFx.Layout(track.gameObject, minW: 60f, minH: 10f, prefH: 10f, flexW: 1f);
            Image fill = UiFx.Img(track, "Fill", UiFx.Rounded(3), Accent, true);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2((float)p / d.goal, 1f);
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
            fill.gameObject.SetActive(p > 0);

            TMP_Text pt = UiFx.Text(pr, "Value", 18, TextAlignmentOptions.MidlineRight, TextMain, font);
            pt.enableWordWrapping = false;
            pt.text = p + " / " + d.goal;
            UiFx.Layout(pt.gameObject, 90f, 18f, 90f, 18f);
        }

        if (un)
        {
            TMP_Text when = UiFx.Text(row, "When", 18, TextAlignmentOptions.MidlineRight, TextDim, font);
            when.enableWordWrapping = false;
            when.text = "UNLOCKED\n" + new DateTime(Achievements.UnlockTime(d.id)).ToString("d MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
            UiFx.Layout(when.gameObject, 190f, 50f, 190f, 50f);
        }
    }

    private static AudioClip MakeChime()
    {
        const int sr = 44100;
        int n = (int)(sr * 1.6f);
        var data = new float[n];
        float[] f = { 659.25f, 987.77f, 1318.51f };
        float[] st = { 0f, 0.1f, 0.2f };
        for (int k = 0; k < f.Length; k++)
        {
            int s0 = (int)(st[k] * sr);
            for (int i = s0; i < n; i++)
            {
                float t = (i - s0) / (float)sr;
                float env = Mathf.Min(1f, t / 0.004f) * Mathf.Exp(-t * 3.4f);
                float w = Mathf.Sin(2f * Mathf.PI * f[k] * t)
                        + 0.35f * Mathf.Sin(2f * Mathf.PI * f[k] * 2.01f * t) * Mathf.Exp(-t * 5f)
                        + 0.12f * Mathf.Sin(2f * Mathf.PI * f[k] * 3.97f * t) * Mathf.Exp(-t * 9f);
                data[i] += w * env * 0.22f;
            }
        }
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(data[i], -1f, 1f);
        AudioClip clip = AudioClip.Create("AchChime", n, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static Sprite GetSprite(AchIcon icon)
    {
        Sprite s;
        if (Sprites.TryGetValue(icon, out s) && s != null) return s;

        const int S = 96;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.HideAndDontSave;
        var px = new Color32[S * S];
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float u = (x + 0.5f) / S * 2f - 1f;
                float v = (y + 0.5f) / S * 2f - 1f;
                float d = Shape(icon, u, v);
                float a = Mathf.Clamp01(0.5f - d * S * 0.5f);
                px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), 100f);
        s.hideFlags = HideFlags.HideAndDontSave;
        Sprites[icon] = s;
        return s;
    }

    private static float Cir(float x, float y, float cx, float cy, float r)
    {
        float dx = x - cx, dy = y - cy;
        return Mathf.Sqrt(dx * dx + dy * dy) - r;
    }

    private static float Box(float x, float y, float cx, float cy, float hw, float hh)
    {
        float dx = Mathf.Abs(x - cx) - hw, dy = Mathf.Abs(y - cy) - hh;
        float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
        return Mathf.Min(Mathf.Max(dx, dy), 0f) + Mathf.Sqrt(ox * ox + oy * oy);
    }

    private static float Seg(float x, float y, float ax, float ay, float bx, float by)
    {
        float px = x - ax, py = y - ay, bax = bx - ax, bay = by - ay;
        float h = Mathf.Clamp01((px * bax + py * bay) / (bax * bax + bay * bay));
        float dx = px - bax * h, dy = py - bay * h;
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static float Sub(float a, float b)
    {
        return Mathf.Max(a, -b);
    }

    private static float Shape(AchIcon icon, float x, float y)
    {
        switch (icon)
        {
            case AchIcon.Check:
                return Mathf.Min(Seg(x, y, -0.55f, 0f, -0.18f, -0.4f), Seg(x, y, -0.18f, -0.4f, 0.58f, 0.45f)) - 0.14f;

            case AchIcon.Shield:
                {
                    float s = Mathf.Max(Box(x, y, 0f, 0.15f, 0.58f, 0.68f), Cir(x, y, 0f, 0.55f, 1.05f));
                    float c = Mathf.Min(Seg(x, y, -0.28f, 0.05f, -0.08f, -0.17f), Seg(x, y, -0.08f, -0.17f, 0.3f, 0.3f)) - 0.08f;
                    return Sub(s, c);
                }

            case AchIcon.Star:
                {
                    float a = Mathf.Atan2(y + 0.05f, x);
                    float r = 0.28f + 0.62f * Mathf.Pow(Mathf.Abs(Mathf.Cos(2.5f * (a - Mathf.PI / 2f))), 2.2f);
                    return Mathf.Sqrt(x * x + (y + 0.05f) * (y + 0.05f)) - r;
                }

            case AchIcon.Eye:
                {
                    float e = Mathf.Max(Cir(x, y, 0f, -0.5f, 1f), Cir(x, y, 0f, 0.5f, 1f));
                    float ring = Sub(e, Cir(x, y, 0f, 0f, 0.32f));
                    return Mathf.Min(ring, Cir(x, y, 0f, 0f, 0.15f));
                }

            case AchIcon.Paper:
                {
                    float p = Box(x, y, 0f, 0f, 0.5f, 0.72f);
                    float l = Mathf.Min(Mathf.Min(Box(x, y, 0f, 0.35f, 0.3f, 0.045f), Box(x, y, 0f, 0.12f, 0.3f, 0.045f)),
                                        Mathf.Min(Box(x, y, 0f, -0.11f, 0.3f, 0.045f), Box(x, y, -0.1f, -0.34f, 0.2f, 0.045f)));
                    return Sub(p, l);
                }

            case AchIcon.Archive:
                {
                    float d = 10f;
                    for (int i = -1; i <= 1; i++)
                    {
                        float cy = i * 0.5f;
                        float b = Sub(Box(x, y, 0f, cy, 0.64f, 0.2f), Box(x, y, 0f, cy, 0.16f, 0.045f));
                        d = Mathf.Min(d, b);
                    }
                    return d;
                }

            case AchIcon.Bullet:
                {
                    float b = Mathf.Min(Box(x, y, 0f, -0.2f, 0.24f, 0.42f), Cir(x, y, 0f, 0.22f, 0.24f));
                    return Sub(b, Box(x, y, 0f, -0.5f, 0.4f, 0.035f));
                }

            case AchIcon.Cross:
                return Mathf.Min(Seg(x, y, -0.5f, 0.5f, 0.5f, -0.5f), Seg(x, y, -0.5f, -0.5f, 0.5f, 0.5f)) - 0.14f;

            case AchIcon.Wave:
                {
                    float w = 0.5f * Mathf.Sin(x * 6f) * (1f - x * x * 0.6f);
                    return Mathf.Max(Mathf.Abs(y - w) * 0.8f - 0.11f, Mathf.Abs(x) - 0.82f);
                }

            case AchIcon.Mouth:
                return Mathf.Min(Mathf.Abs(Cir(x, y, 0f, 0f, 0.7f)) - 0.09f, Seg(x, y, -0.32f, 0f, 0.32f, 0f) - 0.1f);

            case AchIcon.Tape:
                {
                    float b = Box(x, y, 0f, 0.05f, 0.75f, 0.52f);
                    b = Sub(b, Mathf.Min(Cir(x, y, -0.3f, 0.1f, 0.17f), Cir(x, y, 0.3f, 0.1f, 0.17f)));
                    return Sub(b, Box(x, y, 0f, -0.28f, 0.32f, 0.07f));
                }

            case AchIcon.Coin:
                return Mathf.Min(Mathf.Abs(Cir(x, y, 0f, 0f, 0.72f)) - 0.1f, Cir(x, y, 0f, 0f, 0.3f));

            case AchIcon.Cup:
                {
                    float body = Box(x, y, -0.1f, -0.1f, 0.4f, 0.4f);
                    float handle = Mathf.Abs(Cir(x, y, 0.42f, -0.05f, 0.24f)) - 0.07f;
                    float plate = Box(x, y, -0.05f, -0.58f, 0.58f, 0.05f);
                    float steam = Mathf.Min(Seg(x, y, -0.28f, 0.5f, -0.28f, 0.74f), Seg(x, y, 0.05f, 0.5f, 0.05f, 0.74f)) - 0.05f;
                    return Mathf.Min(Mathf.Min(body, handle), Mathf.Min(plate, steam));
                }

            case AchIcon.Chair:
                return Mathf.Min(Mathf.Min(Box(x, y, 0.05f, -0.05f, 0.45f, 0.07f), Box(x, y, -0.38f, 0.35f, 0.07f, 0.45f)),
                                 Mathf.Min(Box(x, y, -0.35f, -0.5f, 0.06f, 0.4f), Box(x, y, 0.45f, -0.5f, 0.06f, 0.4f)));

            case AchIcon.Bolt:
                return Mathf.Min(Seg(x, y, 0.2f, 0.75f, -0.3f, 0f), Mathf.Min(Seg(x, y, -0.3f, 0f, 0.3f, 0f), Seg(x, y, 0.3f, 0f, -0.2f, -0.75f))) - 0.11f;
        }
        return 1f;
    }
}

public class AchButtonLabel : MonoBehaviour
{
    private TMP_Text _t;

    private void OnEnable()
    {
        if (_t == null) _t = GetComponent<TMP_Text>();
        _t.text = "ACHIEVEMENTS   <size=72%><color=#8F98A0>" + Achievements.UnlockedCount + " / " + Achievements.All.Length + "</color></size>";
    }
}
