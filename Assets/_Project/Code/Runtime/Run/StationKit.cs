using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// Builds the prototype stations from primitives: a pedestal with a tilted screen and a text on it. The kiosk's pivot is on the floor and its
    /// forward axis points at the player. Placeholders: the real props come later from the world tools.
    /// </summary>
    internal static class StationKit
    {
        public static readonly Color Body = new Color(0.12f, 0.14f, 0.16f);
        public static readonly Color ScreenBackground = new Color(0.02f, 0.05f, 0.06f);

        private static readonly Dictionary<(string shader, Color color), Material> Materials = new Dictionary<(string, Color), Material>();

        /// <summary>The label of a kiosk.</summary>
        public readonly struct Kiosk
        {
            public readonly GameObject Root;
            public readonly Text Label;

            public Kiosk(GameObject root, Text label)
            {
                Root = root;
                Label = label;
            }
        }

        /// <summary>A kiosk <paramref name="footprint"/> wide and deep and <paramref name="height"/> high, with a box collider the interaction ray hits.</summary>
        public static Kiosk Create(Transform parent, string name, Vector2 footprint, float height, Color textColor, int fontSize = 34)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            float pedestal = height * 0.62f;
            Primitive("Pedestal", root.transform, PrimitiveType.Cube, new Vector3(footprint.x, pedestal, footprint.y), new Vector3(0f, pedestal / 2f, 0f),
                Mat("Universal Render Pipeline/Lit", Body));

            // The screen leans back a little; its pivot is the middle of its lower edge.
            float screenHeight = height - pedestal;
            var screen = new GameObject("Screen").transform;
            screen.SetParent(root.transform, false);
            screen.localPosition = new Vector3(0f, pedestal, -footprint.y * 0.1f);
            screen.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            Primitive("Slab", screen, PrimitiveType.Cube, new Vector3(footprint.x, screenHeight, 0.05f), new Vector3(0f, screenHeight / 2f, 0f),
                Mat("Universal Render Pipeline/Unlit", ScreenBackground));

            // A canvas is seen correctly from its back (see CLAUDE.md, Terminals), so it faces away from the viewer.
            var canvasObject = new GameObject("Label", typeof(Canvas));
            canvasObject.transform.SetParent(screen, false);
            canvasObject.transform.localPosition = new Vector3(0f, screenHeight / 2f, 0.027f);
            canvasObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvasObject.transform;
            rect.sizeDelta = new Vector2(footprint.x * 1000f * 0.92f, screenHeight * 1000f * 0.9f);
            rect.localScale = Vector3.one * 0.001f;

            var label = UiKit.Label(rect, "Text", string.Empty, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(label.rectTransform);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, height / 2f, 0f);
            collider.size = new Vector3(footprint.x, height, footprint.y);
            return new Kiosk(root, label);
        }

        /// <summary>The return-line board of the cooling plant: one dial per aisle, the label under it, a title on top.</summary>
        public readonly struct Board
        {
            public readonly GameObject Root;
            public readonly IReadOnlyList<AnalogGauge> Gauges;

            public Board(GameObject root, IReadOnlyList<AnalogGauge> gauges)
            {
                Root = root;
                Gauges = gauges;
            }
        }

        public static readonly Color DialFace = new Color(0.92f, 0.92f, 0.86f);
        public static readonly Color NeedleColor = new Color(0.75f, 0.08f, 0.06f);

        /// <summary>
        /// A cabinet <paramref name="columns"/> dials wide and two high (the aisles <paramref name="labels"/> in column-major order: first the
        /// north row, then the south row), the pivot on the floor, the front towards +Z. Each dial is an <see cref="AnalogGauge"/> with its needle.
        /// </summary>
        /// <summary>Width of the dial board for <paramref name="columns"/> dials in a row (the footprint the placer needs).</summary>
        public static float DialBoardWidth(int columns) => Mathf.Max(1.2f, columns * DialPitch + 0.2f);

        public const float DialBoardDepth = 0.2f;
        private const float DialPitch = 0.27f;

        public static Board CreateDialBoard(Transform parent, string name, string title, IReadOnlyList<string> labels, int columns, Color textColor)
        {
            const float pitch = DialPitch;
            const float depth = DialBoardDepth;
            const float height = 1.9f;
            float width = DialBoardWidth(columns);

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            Primitive("Cabinet", root.transform, PrimitiveType.Cube, new Vector3(width, height, depth), new Vector3(0f, height / 2f, 0f), Mat("Universal Render Pipeline/Lit", Body));

            float faceZ = depth / 2f + 0.004f;
            var canvasObject = new GameObject("Labels", typeof(Canvas));
            canvasObject.transform.SetParent(root.transform, false);
            canvasObject.transform.localPosition = new Vector3(0f, height / 2f, faceZ + 0.001f);
            canvasObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var canvasRect = (RectTransform)canvasObject.transform;
            canvasRect.sizeDelta = new Vector2(width * 1000f, height * 1000f);
            canvasRect.localScale = Vector3.one * 0.001f;

            var heading = UiKit.Label(canvasRect, "Title", title, 44, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            heading.rectTransform.anchorMin = heading.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            heading.rectTransform.sizeDelta = new Vector2(width * 1000f, 80f);
            // A canvas turned round (seen from behind) is mirrored in x: positions are given from the front and flipped here.
            heading.rectTransform.anchoredPosition = new Vector2(0f, (1.75f - height / 2f) * 1000f);

            var gauges = new List<AnalogGauge>();
            var needleMaterial = Mat("Universal Render Pipeline/Unlit", NeedleColor);
            var faceMaterial = Mat("Universal Render Pipeline/Unlit", DialFace);
            for (int i = 0; i < labels.Count; i++)
            {
                int column = i % columns;
                int row = i / columns;
                float x = (column - (columns - 1) / 2f) * pitch;
                float y = row == 0 ? 1.38f : 0.9f;

                var face = Primitive("Dial_" + labels[i], root.transform, PrimitiveType.Cylinder, new Vector3(0.2f, 0.004f, 0.2f), new Vector3(x, y, faceZ), faceMaterial);
                face.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                var pivot = new GameObject("Needle_" + labels[i]).transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = new Vector3(x, y, faceZ + 0.006f);
                var stick = Primitive("Stick", pivot, PrimitiveType.Cube, new Vector3(0.012f, 0.085f, 0.004f), new Vector3(0f, 0.0425f, 0f), needleMaterial);
                stick.transform.localRotation = Quaternion.identity;

                var gauge = pivot.gameObject.AddComponent<AnalogGauge>();
                gauge.Configure(pivot, labels[i], 0f);
                gauges.Add(gauge);

                var text = UiKit.Label(canvasRect, "Label_" + labels[i], labels[i], 30, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
                text.rectTransform.anchorMin = text.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                text.rectTransform.sizeDelta = new Vector2(pitch * 1000f, 40f);
                text.rectTransform.anchoredPosition = new Vector2(-x * 1000f, (y - 0.15f - height / 2f) * 1000f);
            }

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, height / 2f, 0f);
            collider.size = new Vector3(width, height, depth);
            return new Board(root, gauges);
        }

        /// <summary>A flat plate for a wall with a text, the pivot in the middle, the front towards +Z (no collider).</summary>
        public static Kiosk CreateWallPlate(Transform parent, string name, Vector2 size, Color textColor, int fontSize)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            Primitive("Plate", root.transform, PrimitiveType.Cube, new Vector3(size.x, size.y, 0.03f), Vector3.zero, Mat("Universal Render Pipeline/Unlit", ScreenBackground));

            var canvasObject = new GameObject("Label", typeof(Canvas));
            canvasObject.transform.SetParent(root.transform, false);
            canvasObject.transform.localPosition = new Vector3(0f, 0f, 0.016f);
            canvasObject.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)canvasObject.transform;
            rect.sizeDelta = new Vector2(size.x * 1000f * 0.94f, size.y * 1000f * 0.9f);
            rect.localScale = Vector3.one * 0.001f;

            var label = UiKit.Label(rect, "Text", string.Empty, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
            UiKit.Stretch(label.rectTransform);
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            return new Kiosk(root, label);
        }

        /// <summary>
        /// A plain work bench <paramref name="footprint"/> wide and deep with its top <paramref name="height"/> high and one box collider up
        /// to there, the pivot on the floor, the front towards +Z. A stand-in until the Workshop's tool cage exists.
        /// </summary>
        public static GameObject CreateBench(Transform parent, string name, Vector2 footprint, float height)
        {
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            var steel = Mat("Universal Render Pipeline/Lit", new Color(0.33f, 0.35f, 0.37f));
            var legs = Mat("Universal Render Pipeline/Lit", Body);

            const float top = 0.045f;
            Primitive("Top", root.transform, PrimitiveType.Cube, new Vector3(footprint.x, top, footprint.y), new Vector3(0f, height - top / 2f, 0f), steel);
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int z in new[] { -1, 1 })
                {
                    var at = new Vector3(x * (footprint.x / 2f - 0.04f), (height - top) / 2f, z * (footprint.y / 2f - 0.04f));
                    Primitive("Leg", root.transform, PrimitiveType.Cube, new Vector3(0.05f, height - top, 0.05f), at, legs);
                }
            }
            Primitive("Shelf", root.transform, PrimitiveType.Cube, new Vector3(footprint.x - 0.08f, 0.025f, footprint.y - 0.08f), new Vector3(0f, 0.22f, 0f), legs);

            var collider = root.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, height / 2f, 0f);
            collider.size = new Vector3(footprint.x, height, footprint.y);
            return root;
        }

        private static GameObject Primitive(string name, Transform parent, PrimitiveType type, Vector3 size, Vector3 position, Material material)
        {
            var piece = GameObject.CreatePrimitive(type);
            piece.name = name;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = size;
            // The kiosk has one collider of its own; the pieces are only to look at.
            var own = piece.GetComponent<Collider>();
            if (Application.isPlaying) Object.Destroy(own);
            else Object.DestroyImmediate(own);
            if (piece.TryGetComponent(out MeshRenderer renderer)) renderer.sharedMaterial = material;
            return piece;
        }

        private static Material Mat(string shaderName, Color color)
        {
            if (Materials.TryGetValue((shaderName, color), out var cached) && cached != null) return cached;

            var shader = Shader.Find(shaderName) ?? Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard") ?? Shader.Find("Sprites/Default");
            var material = new Material(shader) { color = color, name = "StationKit_" + color };
            Materials[(shaderName, color)] = material;
            return material;
        }
    }
}
