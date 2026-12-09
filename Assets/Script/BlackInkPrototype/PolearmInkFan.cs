using System.Collections.Generic;
using UnityEngine;

namespace InkRunner.BlackInkPrototype
{
    public sealed class PolearmInkFan : MonoBehaviour
    {
        private const int Segments = 72;
        private const int Bands = 5;
        private struct Section
        {
            public float time;
            public Vector2 inner, outer;
            public Section(float time, Vector2 inner, Vector2 outer)
            {
                this.time = time;
                this.inner = inner;
                this.outer = outer;
            }
        }

        private readonly Section[] sections = new Section[Segments + 1];
        private readonly List<Vector3> vertices = new List<Vector3>((Segments + 2) * Bands);
        private readonly List<Color32> colors = new List<Color32>((Segments + 2) * Bands);
        private readonly List<int> indices = new List<int>((Segments + 1) * (Bands - 1) * 6);
        private Mesh mesh;
        private MeshRenderer ink;
        private Camera view;
        private Section head;
        private int count;

        public void Initialize(SpriteRenderer weapon, Camera camera)
        {
            view = camera;
            var layer = new GameObject("Swept ink");
            layer.transform.SetParent(transform, false);
            mesh = new Mesh { name = "Polearm ink sweep" };
            mesh.MarkDynamic();
            layer.AddComponent<MeshFilter>().sharedMesh = mesh;
            ink = layer.AddComponent<MeshRenderer>();
            ink.sharedMaterial = weapon.sharedMaterial;
            ink.sortingLayerID = weapon.sortingLayerID;
            ink.sortingOrder = weapon.sortingOrder - 2;
        }

        public void Sample(float time, Vector2 inner, Vector2 outer, Vector2 cameraPosition)
        {
            // Keep the broad afterimage legible as the scenery scrolls; the live blade remains in world space.
            inner -= cameraPosition;
            outer -= cameraPosition;
            var next = new Section(time, inner, outer);
            if (count == 0) sections[count++] = next;
            while (count <= Segments && (float)count / Segments <= time)
            {
                float stamp = (float)count / Segments;
                float f = Mathf.InverseLerp(head.time, time, stamp);
                sections[count++] = new Section(stamp, Vector2.Lerp(head.inner, inner, f),
                    Vector2.Lerp(head.outer, outer, f));
            }
            head = next;
        }

        public void Draw(float time, float opacity)
        {
            vertices.Clear();
            colors.Clear();
            indices.Clear();
            var local = ink.transform.worldToLocalMatrix;
            Vector2 cameraPosition = view.transform.position;
            int rows = count + (head.time > sections[count - 1].time ? 1 : 0);
            for (int i = 0; i < rows; i++)
            {
                Section section = i < count ? sections[i] : head;
                float strength = opacity * Mathf.Clamp01(1f - 0.8f * (time - section.time));
                Vector3 inner = local.MultiplyPoint3x4(section.inner + cameraPosition);
                Vector3 outer = local.MultiplyPoint3x4(section.outer + cameraPosition);
                vertices.Add(inner);
                vertices.Add(Vector3.Lerp(inner, outer, 0.72f));
                vertices.Add(Vector3.Lerp(inner, outer, 0.976f));
                vertices.Add(Vector3.Lerp(inner, outer, 0.987f));
                vertices.Add(outer);
                colors.Add(new Color32(69, 46, 56, 0));
                colors.Add(new Color32(77, 44, 54, (byte)(58f * strength)));
                colors.Add(new Color32(92, 60, 65, (byte)(34f * strength)));
                colors.Add(new Color32(230, 205, 168, (byte)(120f * strength)));
                colors.Add(new Color32(206, 176, 149, 0));
                if (i == 0) continue;
                for (int j = 0; j < Bands - 1; j++)
                {
                    int a = (i - 1) * Bands + j;
                    indices.Add(a); indices.Add(a + Bands); indices.Add(a + 1);
                    indices.Add(a + 1); indices.Add(a + Bands); indices.Add(a + Bands + 1);
                }
            }
            mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetTriangles(indices, 0);
        }

        public void Hide() => ink.enabled = false;

        private void OnDestroy()
        {
            if (mesh) Destroy(mesh);
        }
    }
}
