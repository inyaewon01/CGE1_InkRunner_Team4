using UnityEngine;

[ExecuteAlways]
[RequireComponent(typeof(RectTransform))]
public sealed class ScoreMenuButtonsLayout : MonoBehaviour
{
    [SerializeField] private RectTransform restartButton;
    [SerializeField] private RectTransform titleButton;

    private void OnEnable() => Arrange();

    private void OnRectTransformDimensionsChange() => Arrange();

    private void Arrange()
    {
        if (!restartButton || !titleButton)
            return;

        Rect area = ((RectTransform)transform).rect;
        if (area.height <= 0f || area.width <= 0f)
            return;

        // The longer title caption needs room for seven glyphs in a single row.
        if (area.width < 3.15f * area.height)
        {
            Place(restartButton, new Vector2(0.21f, 0.54f), new Vector2(0.79f, 1f));
            Place(titleButton, new Vector2(0.02f, 0f), new Vector2(0.98f, 0.46f));
        }
        else
        {
            Place(restartButton, new Vector2(0f, 0.12f), new Vector2(0.36f, 0.88f));
            Place(titleButton, new Vector2(0.40f, 0.12f), new Vector2(1f, 0.88f));
        }
    }

    private static void Place(RectTransform button, Vector2 min, Vector2 max)
    {
        button.anchorMin = min;
        button.anchorMax = max;
        button.offsetMin = Vector2.zero;
        button.offsetMax = Vector2.zero;
    }
}
