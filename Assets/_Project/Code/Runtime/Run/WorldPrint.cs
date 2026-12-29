using UnityEngine;
using UnityEngine.UI;

namespace ColdShutdown.Runtime
{
    /// <summary>
    /// Text and line drawings on things in the world (tags, plates, the wiring diagram), made at run time: a world-space canvas measured
    /// in millimetres. It is read from the side <paramref name="parent"/>'s +Z points to.
    /// </summary>
    internal static class WorldPrint
    {
        /// <summary>
        /// A canvas <paramref name="size"/> metres, centred on <paramref name="localPosition"/>, with <paramref name="unitsPerMillimetre"/>
        /// units to the millimetre: with 4, a font size of 40 is 10 mm high (small text stays sharp).
        /// </summary>
        public static RectTransform Canvas(Transform parent, string name, Vector3 localPosition, Vector2 size, float unitsPerMillimetre = 1f)
        {
            var holder = new GameObject(name, typeof(Canvas), typeof(CanvasScaler));
            holder.transform.SetParent(parent, false);
            var canvas = holder.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            holder.GetComponent<CanvasScaler>().dynamicPixelsPerUnit = 2f;
            var rect = (RectTransform)holder.transform;
            // A canvas is seen correctly from its back (see CLAUDE.md, Terminals), so it faces away from the reader.
            rect.localPosition = localPosition;
            rect.localRotation = Quaternion.Euler(0f, 180f, 0f);
            rect.localScale = Vector3.one * (0.001f / unitsPerMillimetre);
            rect.sizeDelta = size * (1000f * unitsPerMillimetre);
            return rect;
        }

        /// <summary>A line of text filling the box <paramref name="size"/> (canvas units) whose middle is at <paramref name="at"/> from the canvas's middle.</summary>
        public static Text Text(RectTransform canvas, string name, string content, Vector2 at, Vector2 size, int fontSize, Color color,
            TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var text = UiKit.Label(canvas, name, content, fontSize, color, anchor, FontStyle.Bold);
            var centre = new Vector2(0.5f, 0.5f);
            UiKit.Place(text.rectTransform, centre, centre, at, size);
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>A filled rectangle: paper, a line, a symbol.</summary>
        public static Image Fill(RectTransform canvas, string name, Vector2 at, Vector2 size, Color color)
        {
            var box = UiKit.Box(canvas, name, color);
            var centre = new Vector2(0.5f, 0.5f);
            UiKit.Place(box.rectTransform, centre, centre, at, size);
            box.raycastTarget = false;
            return box;
        }
    }
}
