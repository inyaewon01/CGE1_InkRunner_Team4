using UnityEngine;
using UnityEngine.Sprites;

namespace InkRunner
{
    [DefaultExecutionOrder(250)]
    [DisallowMultipleComponent]
    public sealed class LethalObstacleContour : MonoBehaviour
    {
        private SpriteRenderer artwork, contour;
        private MaterialPropertyBlock properties;
        private static readonly int Slice = Shader.PropertyToID("_Slice");

        internal static void Attach(GameObject hazard)
        {
            var renderer = hazard.GetComponentInChildren<SpriteRenderer>(true);
            if (renderer && !renderer.GetComponent<LethalObstacleContour>())
                renderer.gameObject.AddComponent<LethalObstacleContour>();
        }

        private void Awake()
        {
            artwork = GetComponent<SpriteRenderer>();
            var child = new GameObject("Lethal contour");
            child.layer = gameObject.layer;
            child.transform.SetParent(transform, false);
            contour = child.AddComponent<SpriteRenderer>();
            contour.sharedMaterial = Resources.Load<Material>("LethalObstacleContourMaterial");
            properties = new MaterialPropertyBlock();
            LateUpdate();
        }

        private void LateUpdate()
        {
            contour.enabled = artwork.enabled && artwork.sprite;
            if (!contour.enabled) return;
            if (contour.sprite != artwork.sprite)
            {
                contour.sprite = artwork.sprite;
                properties.SetVector(Slice, DataUtility.GetOuterUV(artwork.sprite));
                contour.SetPropertyBlock(properties);
            }
            contour.flipX = artwork.flipX;
            contour.flipY = artwork.flipY;
            contour.color = artwork.color;
            contour.sortingLayerID = artwork.sortingLayerID;
            contour.sortingOrder = artwork.sortingOrder + 1;
        }
    }
}