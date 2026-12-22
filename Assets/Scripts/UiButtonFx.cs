using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Плавное увеличение при наведении и "вдавливание" при нажатии. Вешается на кнопки.</summary>
public class UiButtonFx : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public float hoverScale = 1f;
    private readonly System.Collections.Generic.Dictionary<TMPro.TMP_Text, Color> _old = new System.Collections.Generic.Dictionary<TMPro.TMP_Text, Color>();
    public float pressScale = 1f;
    public float speed = 16f;

    private bool _hover;
    private bool _down;
    private Button _button;

    private void Awake()
    {
        _button = GetComponent<Button>();

        // Кнопка, на которую кликнули, остаётся "выбранной" и перестаёт подсвечиваться при наведении.
        // Отключаем навигацию/выбор, и подсветка работает всегда.
        if (_button != null)
        {
            Navigation n = _button.navigation;
            n.mode = Navigation.Mode.None;
            _button.navigation = n;
            ColorBlock c = _button.colors;
            bool red = c.normalColor.r > c.normalColor.g * 1.3f;
            c.normalColor = c.selectedColor = red ? PixelTheme.Red : PixelTheme.Panel;
            c.highlightedColor = c.pressedColor = PixelTheme.Text;
            _button.colors = c;
            PixelTheme.Frame((RectTransform)transform);
        }
    }

    private void OnEnable()
    {
        _hover = false;
        _down = false;
        transform.localScale = Vector3.one;
    }

    private void Update()
    {
        float target = 1f;
        if (_button == null || _button.interactable)
            target = _down ? pressScale : (_hover ? hoverScale : 1f);

        float k = 1f - Mathf.Exp(-speed * Time.unscaledDeltaTime);
        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * target, k);
    }

    public void OnPointerEnter(PointerEventData e)
    {
        _hover = true;
        if (_button == null || !_button.interactable) return;
        foreach (var t in GetComponentsInChildren<TMPro.TMP_Text>())
        {
            if (!_old.ContainsKey(t)) _old[t] = t.color;
            t.color = PixelTheme.Back;
        }
    }

    private void Restore()
    {
        foreach (var p in _old) if (p.Key != null) p.Key.color = p.Value;
        _old.Clear();
    }

    private void OnDisable() { Restore(); }
    public void OnPointerExit(PointerEventData e) { _hover = false; _down = false; Restore(); }
    public void OnPointerDown(PointerEventData e) { _down = true; }
    public void OnPointerUp(PointerEventData e) { _down = false; }
}