using UnityEngine;
using UnityEngine.UI;

public class FocusBrackets : MonoBehaviour
{
    private static FocusBrackets _instance;
    public static bool Exists => _instance != null;
    public static FocusBrackets Instance
    {
        get
        {
            if (_instance == null)
                _instance = new GameObject("FocusBrackets").AddComponent<FocusBrackets>();
            return _instance;
        }
    }

    public Color color = new Color(0.788f, 0.765f, 0.647f, 0.95f);
    public float length = 22f;
    public float thickness = 3f;
    public float padding = 10f;
    public float smooth = 18f;

    private RectTransform _canvasRt, _tl, _br;
    private Collider _target;
    private Rect _rect;
    private float _alpha;
    private bool _wasShown;
    private Image[] _bars = new Image[4];

    private void Awake()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = -100;
        _canvasRt = (RectTransform)transform;

        _tl = MakeCorner(true);
        _br = MakeCorner(false);
    }

    private RectTransform MakeCorner(bool topLeft)
    {
        var root = new GameObject(topLeft ? "TL" : "BR", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(transform, false);
        root.anchorMin = root.anchorMax = Vector2.zero;
        root.pivot = Vector2.zero;

        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject("Bar", typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform;
            rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.pivot = topLeft ? new Vector2(0f, 1f) : new Vector2(1f, 0f);
            rt.anchoredPosition = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            _bars[(topLeft ? 0 : 2) + i] = img;
        }
        return root;
    }

    public void SetTarget(Collider c)
    {
        _target = c;
    }

    public void Clear()
    {
        _target = null;
    }

    private void LateUpdate()
    {
        Camera cam = Camera.main;
       bool show = _target != null && _target.enabled && _target.gameObject.activeInHierarchy && cam != null
            && Cursor.lockState == CursorLockMode.Locked
            && !PauseMenu.IsPaused && !CameraTranzition.InPC && !CameraTranzition.InTransition;

        Rect want = default;
        if (show) show = TryGetRect(cam, _target.bounds, out want);

        float dt = Time.unscaledDeltaTime;
        _alpha = Mathf.MoveTowards(_alpha, show ? 1f : 0f, dt * 8f);

        if (show)
        {
            if (!_wasShown) _rect = want;
            float k = 1f - Mathf.Exp(-smooth * dt);
            _rect = new Rect(
                Mathf.Lerp(_rect.xMin, want.xMin, k),
                Mathf.Lerp(_rect.yMin, want.yMin, k),
                Mathf.Lerp(_rect.width, want.width, k),
                Mathf.Lerp(_rect.height, want.height, k));
        }
        _wasShown = show;

        bool visible = _alpha > 0.01f;
        if (_tl.gameObject.activeSelf != visible)
        {
            _tl.gameObject.SetActive(visible);
            _br.gameObject.SetActive(visible);
        }
        if (!visible) return;

        float s = Screen.height / 1080f;
        float pad = (padding + (1f - _alpha) * 14f) * s;
        float len = length * s;
        float th = Mathf.Max(2f, thickness * s);

        _tl.anchoredPosition = new Vector2(_rect.xMin - pad, _rect.yMax + pad);
        _br.anchoredPosition = new Vector2(_rect.xMax + pad, _rect.yMin - pad);

        Color c = new Color(color.r, color.g, color.b, color.a * _alpha);
        for (int i = 0; i < 4; i++)
        {
            bool horizontal = i % 2 == 0;
            _bars[i].rectTransform.sizeDelta = horizontal ? new Vector2(len, th) : new Vector2(th, len);
            _bars[i].color = c;
        }
    }

    private static bool TryGetRect(Camera cam, Bounds b, out Rect rect)
    {
        float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
        Vector3 e = b.extents;
        for (int i = 0; i < 8; i++)
        {
            Vector3 p = b.center + new Vector3(
                (i & 1) == 0 ? -e.x : e.x,
                (i & 2) == 0 ? -e.y : e.y,
                (i & 4) == 0 ? -e.z : e.z);
            Vector3 sp = cam.WorldToScreenPoint(p);
            if (sp.z <= 0f) { rect = default; return false; }
            minX = Mathf.Min(minX, sp.x);
            minY = Mathf.Min(minY, sp.y);
            maxX = Mathf.Max(maxX, sp.x);
            maxY = Mathf.Max(maxY, sp.y);
        }
        rect = Rect.MinMaxRect(minX, minY, maxX, maxY);
        return true;
    }
}