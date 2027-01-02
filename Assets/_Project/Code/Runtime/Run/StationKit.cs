using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// Builds what is left of the prototype stations from primitives: the tool bench and the plate on it. Placeholders:
    /// the real props come later from the world tools.
    /// </summary>
    internal static class StationKit
    {
        public static readonly Color Body = new Color(0.12f, 0.14f, 0.16f);
        public static readonly Color ScreenBackground = new Color(0.02f, 0.05f, 0.06f);

        private static readonly Dictionary<(string shader, Color color), Material> Materials = new Dictionary<(string, Color), Material>();

        /// <summary>A thing with a line of text on it.</summary>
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
