using UnityEngine;

namespace InkRunner
{
    [DefaultExecutionOrder(-100)]
    public sealed class MenuBackdropFraming : MonoBehaviour
    {
        [SerializeField] private Camera view;
        [SerializeField] private SpriteRenderer panorama;

        private void OnEnable()
        {
            if (!view || !panorama) return;

            // An orthographic camera keeps the full painted height at every aspect ratio.
            Bounds bounds = panorama.bounds;
            view.orthographicSize = bounds.extents.y;
            view.transform.position = new Vector3(bounds.center.x, bounds.center.y, view.transform.position.z);
        }
    }
}
