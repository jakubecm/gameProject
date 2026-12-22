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
