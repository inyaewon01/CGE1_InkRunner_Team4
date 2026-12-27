using UnityEngine;

namespace InkRunner.Character
{
    /// <summary>Display corrections for matching pairs of hand-drawn run poses.</summary>
    [DisallowMultipleComponent, RequireComponent(typeof(SpriteRenderer))]
    public sealed class InkRunnerStride : MonoBehaviour
    {
        [System.Serializable]
        private struct Pose
        {
            public Sprite black;
            public Sprite white;
            [Min(0.01f)] public float scale;
            public Vector2 offsetPixels;
            public float blackHairGain;
            public float whiteHairGain;
            public float legGain;
        }

        [SerializeField] private Shader runShader;
        [SerializeField] private Pose[] poses = System.Array.Empty<Pose>();

        private static readonly int PoseId = Shader.PropertyToID("_Pose");
        private static readonly int PairId = Shader.PropertyToID("_Pair");
        private static readonly int RegionId = Shader.PropertyToID("_Region");
        private SpriteRenderer target;
        private Sprite previous;
        private Material original;
        private Material running;

        private void Awake() => target = GetComponent<SpriteRenderer>();

        private void LateUpdate()
        {
            Sprite current = target.sprite;
            if (current == previous) return;
            previous = current;
            if (current && runShader && runShader.isSupported)
            {
                foreach (var pose in poses)
                {
                    bool white = current == pose.white;
                    if (!white && current != pose.black) continue;

                    Sprite other = white ? pose.black : pose.white;
                    // This sheet uses full-rect, unrotated pairs with one shared texture.
                    if (!other || other.texture != current.texture || current.packed || other.packed)
                        break;

                    if (!running)
                        running = new Material(runShader) { hideFlags = HideFlags.HideAndDontSave };
                    if (target.sharedMaterial != running)
                    {
                        original = target.sharedMaterial;
                        target.sharedMaterial = running;
                    }

                    Vector2 offset = pose.offsetPixels / current.pixelsPerUnit;
                    running.SetVector(PoseId, new Vector4(pose.scale, offset.x, offset.y, 0f));

                    var texture = current.texture;
                    Vector2 delta = other.rect.position - current.rect.position;
                    float gain = white ? pose.whiteHairGain : pose.blackHairGain;
                    running.SetVector(PairId, new Vector4(delta.x / texture.width,
                        delta.y / texture.height, gain, pose.legGain));

                    // Local bounds in source pixels exclude the coat motifs behind the runner.
                    Vector2 origin = current.rect.position + current.pivot;
                    running.SetVector(RegionId, new Vector4((origin.x - 27f) / texture.width,
                        (origin.y + 70f) / texture.height, (origin.y + 50f) / texture.height,
                        (origin.y + 68f) / texture.height));
                    return;
                }
            }
            RestoreMaterial();
        }

        private void RestoreMaterial()
        {
            if (running && target && target.sharedMaterial == running)
                target.sharedMaterial = original;
        }

        private void OnDisable()
        {
            RestoreMaterial();
            previous = null;
        }

        private void OnDestroy()
        {
            if (running) Destroy(running);
        }
    }
}
