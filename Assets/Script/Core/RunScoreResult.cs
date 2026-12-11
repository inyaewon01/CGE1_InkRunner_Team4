using System.Collections.Generic;
using System.Globalization;
using InkRunner.BlackInkPrototype;
using UnityEngine;
using UnityEngine.UI;

public sealed class RunScoreResult : MonoBehaviour
{
    private const float DigitHeight = 63.2993f;
    private const float DigitSpacing = 8f;

    [SerializeField] private Sprite[] scoreDigitSprites = new Sprite[10];

    private readonly List<Image> digitImages = new List<Image>();

    private void OnEnable()
    {
        string score = Mathf.Max(0, BlackInkTestController.LastRunScore)
            .ToString(CultureInfo.InvariantCulture);

        float totalWidth = DigitSpacing * (score.Length - 1);
        for (int i = 0; i < score.Length; i++)
        {
            if (i == digitImages.Count)
            {
                var digit = new GameObject("Score Digit", typeof(RectTransform), typeof(Image));
                digit.transform.SetParent(transform, false);

                Image digitImage = digit.GetComponent<Image>();
                digitImage.raycastTarget = false;
                digitImages.Add(digitImage);
            }

            Image image = digitImages[i];
            Sprite sprite = scoreDigitSprites[score[i] - '0'];
            float width = DigitHeight * sprite.rect.width / sprite.rect.height;
            image.sprite = sprite;
            image.rectTransform.sizeDelta = new Vector2(width, DigitHeight);
            image.gameObject.SetActive(true);
            totalWidth += width;
        }

        float left = -totalWidth / 2f;
        for (int i = 0; i < score.Length; i++)
        {
            RectTransform digit = digitImages[i].rectTransform;
            float width = digit.sizeDelta.x;
            digit.anchoredPosition = new Vector2(left + width / 2f, 0f);
            left += width + DigitSpacing;
        }

        for (int i = score.Length; i < digitImages.Count; i++)
            digitImages[i].gameObject.SetActive(false);
    }
}
