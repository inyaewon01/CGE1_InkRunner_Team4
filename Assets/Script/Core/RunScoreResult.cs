using InkRunner.BlackInkPrototype;
using TMPro;
using UnityEngine;

[RequireComponent(typeof(TextMeshProUGUI))]
public sealed class RunScoreResult : MonoBehaviour
{
    private void OnEnable()
    {
        GetComponent<TextMeshProUGUI>().text = $"FINAL SCORE\n{BlackInkTestController.LastRunScore:N0}";
    }
}
