using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[DisallowMultipleComponent]
[RequireComponent(typeof(Button))]
public sealed class ButtonHoverBlink : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private const float BlinkPeriod = 0.6f;
    private const float DimmedOpacity = 0.25f;

    [SerializeField] private Graphic label;

    private Button button;
    private bool pointerInside;
    private bool isBlinking;
    private float originalAlpha;
    private float blinkStartedAt;

    private void Awake()
    {
        button = GetComponent<Button>();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        pointerInside = true;
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        pointerInside = false;
        StopBlink();
    }

    private void Update()
    {
        if (!pointerInside || !button.isActiveAndEnabled || !button.IsInteractable() || label == null)
        {
            StopBlink();
            return;
        }

        if (!isBlinking)
        {
            originalAlpha = label.color.a;
            blinkStartedAt = Time.unscaledTime;
            isBlinking = true;
        }

        float phase = Mathf.Repeat(Time.unscaledTime - blinkStartedAt, BlinkPeriod);
        SetAlpha(originalAlpha * (phase < BlinkPeriod / 2f ? DimmedOpacity : 1f));
    }

    private void OnDisable()
    {
        pointerInside = false;
        StopBlink();
    }

    private void StopBlink()
    {
        if (!isBlinking)
            return;

        isBlinking = false;
        if (label != null)
            SetAlpha(originalAlpha);
    }

    private void SetAlpha(float alpha)
    {
        Color color = label.color;
        color.a = alpha;
        label.color = color;
    }
}
