using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>A wall calendar 0.32 x 0.45 m: the month page on a wire binding, hung from a nail. Pivot in the middle of its back, +Z away from the wall.</summary>
        [Model(Prop.WallCalendar)]
        private static void BuildWallCalendar(Transform root)
        {
            const float width = 0.32f;
            const float height = 0.45f;
            var paper = new MeshBuilder();
            paper.AddBox(new Vector3(-width / 2f, -height / 2f, 0f), new Vector3(width / 2f, height / 2f, 0.006f));
            paper.Attach("Paper", root, SurfaceMaterial.MugCeramic);
            var page = new MeshBuilder();
            AddPicture(page, new Vector3(0f, 0f, 0.0068f), width, height, new Rect(0f, 0f, 1f, 1f));
            page.Attach("Page", root, SurfaceMaterial.CalendarPage);
            var wire = new MeshBuilder();
            for (int i = 0; i < 9; i++)
            {
                float x = -0.12f + i * 0.03f;
                AddRod(wire, new Vector3(x, height / 2f - 0.01f, 0.009f), new Vector3(x, height / 2f + 0.012f, 0.005f), 0.0022f, 6);
            }
            AddRod(wire, new Vector3(0f, height / 2f + 0.025f, 0f), new Vector3(0f, height / 2f + 0.025f, 0.014f), 0.004f, 8);
            wire.Attach("Binding", root, SurfaceMaterial.Chrome);
            AddBoxCollider(root, new Vector3(0f, 0.012f, 0.007f), new Vector3(width, height + 0.03f, 0.014f));
        }
    }
}
