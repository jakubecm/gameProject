using System;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// A scrolling line graph of one traffic signal in a uGUI window: the last <see cref="Window"/> seconds, the newest at the right. Graphs
    /// that share the clock line up, so a link that lags behind another can be seen.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public class TrafficGraph : MaskableGraphic
    {
        private const float SamplesPerSecond = 20f;
        private const float Thickness = 2.4f;

        private Func<float, float> level;
        private Func<float> now;
        private float drawnAt = float.NaN;

        public float Window { get; private set; } = 12f;

        /// <summary>The graph's value <paramref name="secondsAgo"/> (for the tests).</summary>
        public float LevelAgo(float secondsAgo) => level != null ? level(now() - secondsAgo) : 0f;

        public void Show(Func<float, float> signal, Func<float> clock, Color line, float seconds = 12f)
        {
            level = signal;
            now = clock;
            color = line;
            Window = seconds;
            raycastTarget = false;
            SetVerticesDirty();
        }

        private void Update()
        {
            if (now == null || now() == drawnAt) return;
            drawnAt = now();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var area = rectTransform.rect;

            // A faint line every second, scrolling with the signal.
            float end = now != null ? now() : 0f;
            var faint = color;
            faint.a = 0.1f;
            for (float t = Mathf.Ceil(end - Window); t <= end; t += 1f)
            {
                float x = area.xMin + (t - (end - Window)) / Window * area.width;
                Quad(mesh, new Vector2(x - 1f, area.yMin), new Vector2(x + 1f, area.yMin), new Vector2(x + 1f, area.yMax), new Vector2(x - 1f, area.yMax), faint);
            }
            if (level == null) return;

            // Samples stand on fixed moments, so the line keeps its shape while it scrolls.
            float step = 1f / SamplesPerSecond;
            Vector2 previous = default;
            bool first = true;
            for (float t = Mathf.Floor((end - Window) / step) * step; t <= end + step * 0.5f; t += step)
            {
                float x = area.xMin + Mathf.Clamp01((t - (end - Window)) / Window) * area.width;
                var point = new Vector2(x, area.yMin + Mathf.Clamp01(level(Mathf.Min(t, end))) * area.height);
                if (!first) Line(mesh, previous, point);
                previous = point;
                first = false;
            }
        }

        private void Line(VertexHelper mesh, Vector2 from, Vector2 to)
        {
            var along = to - from;
            if (along.sqrMagnitude < 1e-6f) return;
            var side = new Vector2(-along.y, along.x).normalized * Thickness / 2f;
            Quad(mesh, from - side, to - side, to + side, from + side, color);
        }

        private static void Quad(VertexHelper mesh, Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color tint)
        {
            int start = mesh.currentVertCount;
            var vertex = UIVertex.simpleVert;
            vertex.color = tint;
            vertex.position = a;
            mesh.AddVert(vertex);
            vertex.position = b;
            mesh.AddVert(vertex);
            vertex.position = c;
            mesh.AddVert(vertex);
            vertex.position = d;
            mesh.AddVert(vertex);
            mesh.AddTriangle(start, start + 1, start + 2);
            mesh.AddTriangle(start, start + 2, start + 3);
        }
    }
}
