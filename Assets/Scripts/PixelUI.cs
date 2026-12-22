using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;

public static class PixelTheme
{
    public static readonly Color Back = Hex("0C0C0A"), Panel = Hex("171712"), Line = Hex("6B6A57"), Text = Hex("C9C3A5"), Dim = Hex("7F7A60"), Red = Hex("8E4A39");
    private static TMP_FontAsset _font;
    private static Sprite _solid, _frame;

    private static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

    public static TMP_FontAsset Font
    {
        get
        {
            if (_font != null) return _font;
            var source = Resources.Load<Font>("PixelUI");
            if (source == null) return null;
            _font = TMP_FontAsset.CreateFontAsset(source, 40, 4, GlyphRenderMode.RASTER, 512, 512);
            var mat = Resources.Load<Material>("PixelUIBitmap");
            if (mat != null)
            {
                _font.material.shader = mat.shader;
                _font.material.SetColor("_FaceColor", Color.white);
            }
            _font.atlasTexture.filterMode = FilterMode.Point;
            return _font;
        }
    }

    public static Sprite Solid => _solid != null ? _solid : (_solid = Make(false));
    public static Sprite FrameSprite => _frame != null ? _frame : (_frame = Make(true));

    private static Sprite Make(bool hollow)
    {
        var t = new Texture2D(5, 5, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 5; y++)
            for (int x = 0; x < 5; x++)
            {
                bool ex = x == 0 || x == 4, ey = y == 0 || y == 4;
                bool on = !(ex && ey) && (!hollow || ex || ey);
                t.SetPixel(x, y, on ? Color.white : Color.clear);
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, 5, 5), new Vector2(0.5f, 0.5f), 25f, 0, SpriteMeshType.FullRect, new Vector4(2, 2, 2, 2));
    }

    public static void Frame(RectTransform rt)
    {
        if (rt.Find("PixelFrame") != null) return;
        var go = new GameObject("PixelFrame", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        var r = (RectTransform)go.transform;
        r.SetParent(rt, false);
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = r.offsetMax = Vector2.zero;
        go.GetComponent<LayoutElement>().ignoreLayout = true;
        var img = go.GetComponent<Image>();
        img.sprite = FrameSprite;
        img.type = Image.Type.Sliced;
        img.color = Line;
        img.raycastTarget = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Hook()
    {
        SceneManager.sceneLoaded -= Skin;
        SceneManager.sceneLoaded += Skin;
    }

    private static void Skin(Scene scene, LoadSceneMode mode)
    {
        var legacy = Resources.Load<Font>("PixelUI");
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                if (Font != null) t.font = Font;
            foreach (var t in root.GetComponentsInChildren<Text>(true))
                if (legacy != null) t.font = legacy;
            foreach (var img in root.GetComponentsInChildren<Image>(true))
            {
                bool control = img.GetComponent<Button>() != null || img.GetComponent<TMP_InputField>() != null;
                bool builtin = img.sprite != null && (img.sprite.name == "UISprite" || img.sprite.name == "Background" || img.sprite.name == "InputFieldBackground");
                if ((!control && !builtin) || img.color.a < 0.05f) continue;
                img.sprite = Solid;
                img.type = Image.Type.Sliced;
                img.color = Panel;
                foreach (var t in img.GetComponentsInChildren<TMP_Text>(true)) t.color = Text;
                Frame(img.rectTransform);
            }
        }
    }
}

public class PixelReveal : MonoBehaviour, UnityEngine.EventSystems.IPointerEnterHandler, UnityEngine.EventSystems.IPointerExitHandler
{
    public GameObject target;
    private void Start() { target.SetActive(false); }
    public void OnPointerEnter(UnityEngine.EventSystems.PointerEventData e) { target.SetActive(true); }
    public void OnPointerExit(UnityEngine.EventSystems.PointerEventData e) { target.SetActive(false); }
}
