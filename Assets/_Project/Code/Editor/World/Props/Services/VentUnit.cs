using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>A wall ventilation unit 0.9 x 0.36 x 0.3 m: a sheet-steel case with slanted louvres and a run light. Pivot in the middle of its back, +Z away from the wall.</summary>
        [Model(Prop.VentUnit)]
        private static void BuildVentUnit(Transform root)
        {
            const float width = 0.9f;
            const float height = 0.36f;
            const float depth = 0.28f;
            var box = new MeshBuilder();
            box.AddRoundedSlab(Vector3.zero, width, height, 0.02f, depth, 0.008f, 3, true);
            box.Attach("Case", root, SurfaceMaterial.ElectricGrey);
            var dark = new MeshBuilder();
            dark.AddBox(new Vector3(-0.3f, -0.13f, depth), new Vector3(0.4f, 0.13f, depth + 0.002f));
            dark.Attach("Intake", root, SurfaceMaterial.BlackHousing);
            var louvres = new MeshBuilder();
            for (int i = 0; i < 7; i++)
            {
                float y = -0.11f + i * 0.036f;
                var blade = new MeshBuilder();
                blade.AddBox(new Vector3(-0.3f, -0.002f, -0.014f), new Vector3(0.4f, 0.002f, 0.014f));
                louvres.Append(blade, new Vector3(0f, y, depth + 0.012f), Quaternion.Euler(35f, 0f, 0f));
            }
            louvres.Attach("Louvres", root, SurfaceMaterial.GalvanisedSteel);
            var light = new MeshBuilder();
            AddRod(light, new Vector3(-0.38f, 0.1f, depth), new Vector3(-0.38f, 0.1f, depth + 0.006f), 0.012f);
            light.Attach("RunLight", root, SurfaceMaterial.SafetyGreen);
            AddBoxCollider(root, new Vector3(0f, 0f, (depth + 0.03f) / 2f), new Vector3(width, height, depth + 0.03f));
        }
    }
}
