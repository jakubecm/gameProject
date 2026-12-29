using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>Height of the workbench's top; the things on it stand there.</summary>
        public const float WorkbenchHeight = 0.9f;

        /// <summary>
        /// A workbench 1.8 x 0.9 x 0.7 m: a thick wooden top on a black steel frame, a lower shelf and a unit of three drawers at one end.
        /// The front (+Z) is where one works; pivot on the floor in the middle.
        /// </summary>
        [Model(Prop.Workbench)]
        private static void BuildWorkbench(Transform root)
        {
            const float width = 1.8f;
            const float depth = 0.7f;
            var top = new MeshBuilder();
            top.AddBox(new Vector3(-width / 2f, WorkbenchHeight - 0.045f, -depth / 2f), new Vector3(width / 2f, WorkbenchHeight, depth / 2f));
            top.Attach("Top", root, SurfaceMaterial.BenchWood);

            var frame = new MeshBuilder();
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int z in new[] { -1, 1 })
                {
                    float cx = x * (width / 2f - 0.05f);
                    float cz = z * (depth / 2f - 0.05f);
                    frame.AddBox(new Vector3(cx - 0.025f, 0f, cz - 0.025f), new Vector3(cx + 0.025f, WorkbenchHeight - 0.045f, cz + 0.025f));
                }
            }
            frame.AddBox(new Vector3(-width / 2f + 0.07f, 0.2f, -depth / 2f + 0.04f), new Vector3(width / 2f - 0.07f, 0.23f, depth / 2f - 0.04f));
            frame.Attach("Frame", root, SurfaceMaterial.BlackHousing);

            var drawers = new MeshBuilder();
            var pulls = new MeshBuilder();
            const float left = 0.36f;
            drawers.AddBox(new Vector3(left, 0.34f, -depth / 2f + 0.06f), new Vector3(width / 2f - 0.08f, WorkbenchHeight - 0.05f, depth / 2f - 0.04f));
            for (int i = 0; i < 3; i++)
            {
                float y = 0.41f + i * 0.16f;
                drawers.AddBox(new Vector3(left + 0.02f, y - 0.065f, depth / 2f - 0.04f), new Vector3(width / 2f - 0.1f, y + 0.065f, depth / 2f - 0.028f));
                pulls.AddBox(new Vector3(left + 0.13f, y + 0.015f, depth / 2f - 0.028f), new Vector3(width / 2f - 0.21f, y + 0.035f, depth / 2f - 0.012f));
            }
            drawers.Attach("Drawers", root, SurfaceMaterial.CabinetGrey);
            pulls.Attach("Pulls", root, SurfaceMaterial.Chrome);

            AddBoxCollider(root, new Vector3(0f, WorkbenchHeight / 2f, 0f), new Vector3(width, WorkbenchHeight, depth));
        }
    }
}
