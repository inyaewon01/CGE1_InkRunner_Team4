using System.Globalization;
using InkRunner.BlackInkPrototype;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform))]
public sealed class RunScoreResult : MonoBehaviour
{
    private const float DigitHeight = 63.2993f;
    private const float DigitSpacing = 4f;

    [SerializeField] private Sprite[] digitSprites = new Sprite[10];

    private void Start()
    {
        var row = (RectTransform)transform;
        string score = Mathf.Max(0, BlackInkTestController.LastRunScore).ToString(CultureInfo.InvariantCulture);
        float position = 0f;

        foreach (char character in score)
        {
            var digitObject = new GameObject("Digit " + character, typeof(RectTransform), typeof(Image));
            digitObject.layer = gameObject.layer;
            digitObject.transform.SetParent(row, false);

            var image = digitObject.GetComponent<Image>();
            image.sprite = digitSprites[character - '0'];
            image.raycastTarget = false;

            RectTransform digit = image.rectTransform;
            float width = DigitHeight * image.sprite.rect.width / image.sprite.rect.height;
            digit.anchorMin = digit.anchorMax = new Vector2(0f, 0.5f);
            digit.pivot = new Vector2(0f, 0.5f);
            digit.sizeDelta = new Vector2(width, DigitHeight);
            digit.anchoredPosition = new Vector2(position, 0f);
            position += width + DigitSpacing;
        }

        row.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, position - DigitSpacing);
    }
}
