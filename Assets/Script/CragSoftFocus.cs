using UnityEngine;

namespace InkRunner
{
    [ExecuteAlways, DefaultExecutionOrder(230), DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class CragSoftFocus : MonoBehaviour
    {
        private static readonly int SliceBounds = Shader.PropertyToID("_SliceBounds");
        private static readonly int PixelsPerUnit = Shader.PropertyToID("_SpritePixelsPerUnit");
        private SpriteRenderer spriteRenderer;
        private MaterialPropertyBlock properties;
        private Sprite visibleSlice;

        private void OnEnable()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            properties = new MaterialPropertyBlock();
            visibleSlice = null;
            LateUpdate();
        }

        private void LateUpdate()
        {
            // ForegroundCrags chooses its next sprite while the renderer is hidden.
            Sprite sprite = spriteRenderer.enabled ? spriteRenderer.sprite : null;
            if (sprite == visibleSlice) return;
            visibleSlice = sprite;
            if (!sprite) return;
            Rect rect = sprite.textureRect;
            Texture2D page = sprite.texture;
            spriteRenderer.GetPropertyBlock(properties);
            properties.SetVector(SliceBounds, new Vector4(rect.xMin / page.width, rect.yMin / page.height,
                rect.xMax / page.width, rect.yMax / page.height));
            properties.SetFloat(PixelsPerUnit, sprite.pixelsPerUnit);
            spriteRenderer.SetPropertyBlock(properties);
        }
    }
}
