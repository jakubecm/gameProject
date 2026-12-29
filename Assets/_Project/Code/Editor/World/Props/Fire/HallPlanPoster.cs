using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>The printed plan of the server hall with its gas zones, 0.9 x 0.64 m in a thin frame. Pivot in the middle of its back, +Z away from the wall.</summary>
        [Model(Prop.HallPlanPoster)]
        private static void BuildHallPlanPoster(Transform root)
        {
            const float width = 0.9f;
            const float height = 0.64f;
            var frame = new MeshBuilder();
            frame.AddBox(new Vector3(-width / 2f - 0.02f, -height / 2f - 0.02f, 0f), new Vector3(width / 2f + 0.02f, height / 2f + 0.02f, 0.018f));
            frame.Attach("Frame", root, SurfaceMaterial.CabinetPull);
            var print = new MeshBuilder();
            AddPicture(print, new Vector3(0f, 0f, 0.0188f), width, height, new Rect(0f, 0f, 1f, 1f));
            print.Attach("Print", root, SurfaceMaterial.HallPlanPrint);
            AddBoxCollider(root, new Vector3(0f, 0f, 0.01f), new Vector3(width + 0.04f, height + 0.04f, 0.02f));
        }
    }
}
