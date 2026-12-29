using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// A flat picture facing +Z round <paramref name="centre"/>, showing the part <paramref name="uv"/> of its texture the right way
        /// round: the viewer stands on +Z, so the picture's left edge is at +X.
        /// </summary>
        private static void AddPicture(MeshBuilder builder, Vector3 centre, float width, float height, Rect uv)
        {
            var left = new Vector3(width / 2f, 0f, 0f);
            var up = new Vector3(0f, height / 2f, 0f);
            builder.AddPanel(centre + left - up, centre - left - up, centre - left + up, centre + left + up, Vector3.forward,
                new Vector2(uv.xMin, uv.yMin), new Vector2(uv.xMax, uv.yMin), new Vector2(uv.xMax, uv.yMax), new Vector2(uv.xMin, uv.yMax));
        }

        /// <summary>A round bar from one point to another, with closed ends.</summary>
        private static void AddRod(MeshBuilder builder, Vector3 from, Vector3 to, float radius, int sides = 10)
        {
            builder.AddTube(new[] { from, to }, radius, sides, Vector3.zero, Quaternion.identity);
            builder.AddDisc(from, from - to, radius, sides);
            builder.AddDisc(to, to - from, radius, sides);
        }

        /// <summary>An upright cylinder with a slightly rounded top edge, standing on <paramref name="foot"/>.</summary>
        private static void AddDrum(MeshBuilder builder, Vector3 foot, float radius, float height, int sides = 20)
        {
            float bevel = Mathf.Min(radius, height) * 0.12f;
            builder.AddLathe(new[]
            {
                MeshBuilder.P(0.0001f, 0f, true), MeshBuilder.P(radius, 0f, true), MeshBuilder.P(radius, height - bevel),
                MeshBuilder.P(radius - bevel, height, true), MeshBuilder.P(0.0001f, height, true),
            }, sides, true, foot, Quaternion.identity);
        }
    }
}
