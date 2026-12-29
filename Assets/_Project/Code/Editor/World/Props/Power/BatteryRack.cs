using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>Height of a battery rack's top.</summary>
        public const float BatteryRackHeight = 1.75f;

        /// <summary>
        /// An open steel rack 1.2 x 1.75 x 0.55 m with four tiers of six battery blocks each: dark cases, brass terminals under red and
        /// black covers, copper links in series. +Z is the front; pivot on the floor.
        /// </summary>
        [Model(Prop.BatteryRack)]
        private static void BuildBatteryRack(Transform root)
        {
            const float width = 1.2f;
            const float depth = 0.55f;
            const float post = 0.04f;
            var steel = new MeshBuilder();
            foreach (float x in new[] { -width / 2f, width / 2f - post })
            {
                foreach (float z in new[] { -depth / 2f, depth / 2f - post }) steel.AddBox(new Vector3(x, 0f, z), new Vector3(x + post, BatteryRackHeight, z + post));
            }
            var cases = new MeshBuilder();
            var red = new MeshBuilder();
            var black = new MeshBuilder();
            var links = new MeshBuilder();
            var labels = new MeshBuilder();
            const float pitch = 0.185f;
            foreach (float y in new[] { 0.14f, 0.54f, 0.94f, 1.34f })
            {
                steel.AddBox(new Vector3(-width / 2f, y - 0.03f, -depth / 2f + post), new Vector3(-width / 2f + post, y, depth / 2f - post));
                steel.AddBox(new Vector3(width / 2f - post, y - 0.03f, -depth / 2f + post), new Vector3(width / 2f, y, depth / 2f - post));
                steel.AddBox(new Vector3(-width / 2f + post, y - 0.02f, -depth / 2f + 0.05f), new Vector3(width / 2f - post, y, depth / 2f - 0.05f));
                for (int i = 0; i < 6; i++)
                {
                    float x = (i - 2.5f) * pitch;
                    cases.AddBox(new Vector3(x - 0.084f, y, -0.2f), new Vector3(x + 0.084f, y + 0.27f, 0.22f));
                    labels.AddBox(new Vector3(x - 0.05f, y + 0.09f, 0.22f), new Vector3(x + 0.05f, y + 0.17f, 0.222f));
                    red.AddBox(new Vector3(x + 0.025f, y + 0.27f, 0.13f), new Vector3(x + 0.065f, y + 0.295f, 0.18f));
                    black.AddBox(new Vector3(x - 0.065f, y + 0.27f, 0.13f), new Vector3(x - 0.025f, y + 0.295f, 0.18f));
                    if (i < 5) links.AddBox(new Vector3(x + 0.045f, y + 0.296f, 0.14f), new Vector3(x + pitch - 0.045f, y + 0.306f, 0.17f));
                }
            }
            steel.Attach("Steel", root, SurfaceMaterial.GalvanisedSteel);
            cases.Attach("Blocks", root, SurfaceMaterial.BatteryCase);
            red.Attach("Positive", root, SurfaceMaterial.SafetyRed);
            black.Attach("Negative", root, SurfaceMaterial.BlackHousing);
            links.Attach("Links", root, SurfaceMaterial.CopperTrim);
            labels.Attach("BlockLabels", root, SurfaceMaterial.CabinetWhite);
            AddBoxCollider(root, new Vector3(0f, BatteryRackHeight / 2f, 0f), new Vector3(width, BatteryRackHeight, depth));
        }
    }
}
