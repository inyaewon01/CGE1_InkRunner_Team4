using System.Globalization;
using InkRunner.BlackInkPrototype;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(RectTransform), typeof(AspectRatioFitter))]
public sealed class RunScoreResult : MonoBehaviour
{
    private const float DigitHeight = 63.2993f;
    private const float DigitSpacing = 4f;

    [SerializeField] private Sprite[] digitSprites = new Sprite[10];

    private void Start()
    {
        var row = (RectTransform)transform;
        string score = Mathf.Max(0, BlackInkTestController.LastRunScore).ToString(CultureInfo.InvariantCulture);
        float totalWidth = (score.Length - 1) * DigitSpacing;
        foreach (char character in score)
            totalWidth += DigitWidth(digitSprites[character - '0']);

        row.GetComponent<AspectRatioFitter>().aspectRatio = totalWidth / DigitHeight;
        // The scene contains the first glyph so a zero is visible even in the editor.
        Image firstDigit = row.GetComponentInChildren<Image>();
        float position = 0f;
        for (int i = 0; i < score.Length; i++)
        {
            char character = score[i];
            Image image = i == 0 ? firstDigit : null;
            if (!image)
            {
                var digitObject = new GameObject("Digit", typeof(RectTransform), typeof(Image));
                digitObject.layer = gameObject.layer;
                digitObject.transform.SetParent(row, false);
                image = digitObject.GetComponent<Image>();
            }
            image.name = "Digit " + character;
            image.sprite = digitSprites[character - '0'];
            image.raycastTarget = false;

            RectTransform digit = image.rectTransform;
            float width = DigitWidth(image.sprite);
            digit.anchorMin = new Vector2(position / totalWidth, 0f);
            digit.anchorMax = new Vector2((position + width) / totalWidth, 1f);
            digit.offsetMin = digit.offsetMax = Vector2.zero;
            position += width + DigitSpacing;
        }
    }

    private static float DigitWidth(Sprite sprite) => DigitHeight * sprite.rect.width / sprite.rect.height;
}
