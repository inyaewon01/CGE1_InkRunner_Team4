using UnityEngine;

public class DrawingSFX : MonoBehaviour
{
    [SerializeField] AudioSource source;
    private void Update()
    {
        if (!source.isPlaying)
            Destroy(gameObject);
    }
}
