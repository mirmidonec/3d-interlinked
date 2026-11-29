using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Круглая ручка: тянешь мышью вокруг центра, значение растёт по часовой стрелке.
/// Shift = точная подстройка. Вешается на прозрачную Image с включённым Raycast Target.
/// </summary>
public class UiDial : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    public float Value01 { get; set; }
    public bool Dragging { get; private set; }
    public float sweepDegrees = 270f;
    public float fineMultiplier = 0.25f;

    private float _lastAngle;
    private RectTransform _rt;

    private void Awake()
    {
        _rt = (RectTransform)transform;
    }

    public void OnPointerDown(PointerEventData e)
    {
        Dragging = true;
        _lastAngle = Angle(e);
    }

    public void OnDrag(PointerEventData e)
    {
        float a = Angle(e);
        float delta = Mathf.DeltaAngle(_lastAngle, a);   // против часовой = плюс
        _lastAngle = a;

        float mul = Input.GetKey(KeyCode.LeftShift) ? fineMultiplier : 1f;
        Value01 = Mathf.Clamp01(Value01 - delta / sweepDegrees * mul);
    }

    public void OnPointerUp(PointerEventData e)
    {
        Dragging = false;
    }

    private float Angle(PointerEventData e)
    {
        Vector2 local;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_rt, e.position, e.pressEventCamera, out local);
        return Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
    }
}
