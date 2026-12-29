using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// A tool board 1.7 x 0.8 m on the wall with what hangs on it: spanners, screwdrivers, a hammer, pliers and two coils of cable.
        /// Pivot in the middle of its back; +Z away from the wall, 4 cm deep.
        /// </summary>
        [Model(Prop.Pegboard)]
        private static void BuildPegboard(Transform root)
        {
            const float width = 1.7f;
            const float height = 0.8f;
            var board = new MeshBuilder();
            board.AddBox(new Vector3(-width / 2f, -height / 2f, 0f), new Vector3(width / 2f, height / 2f, 0.012f));
            board.Attach("Board", root, SurfaceMaterial.PegboardBoard);

            var holes = new MeshBuilder();
            for (float x = -width / 2f + 0.05f; x < width / 2f - 0.02f; x += 0.1f)
            {
                for (float y = -height / 2f + 0.05f; y < height / 2f - 0.02f; y += 0.1f)
                {
                    holes.AddDisc(new Vector3(x, y, 0.0128f), Vector3.forward, 0.006f, 8);
                }
            }
            holes.Attach("Holes", root, SurfaceMaterial.CardboardDark);

            var steel = new MeshBuilder();
            var grips = new MeshBuilder();
            var red = new MeshBuilder();
            const float z = 0.022f;
            // Five spanners, longer from left to right, each a shank with a ring at both ends.
            for (int i = 0; i < 5; i++)
            {
                float x = -0.72f + i * 0.075f;
                float length = 0.16f + i * 0.028f;
                AddRod(steel, new Vector3(x, 0.27f, z), new Vector3(x, 0.27f - length, z), 0.008f);
                foreach (float end in new[] { 0.27f, 0.27f - length })
                {
                    var ring = new Vector3[12];
                    for (int k = 0; k < ring.Length; k++)
                    {
                        float a = 2f * Mathf.PI * k / ring.Length;
                        ring[k] = new Vector3(x + Mathf.Cos(a) * 0.018f, end + Mathf.Sin(a) * 0.018f, z);
                    }
                    steel.AddTube(ring, 0.006f, 8, Vector3.zero, Quaternion.identity, true);
                }
            }
            // Screwdrivers: a red handle over a shaft.
            for (int i = 0; i < 4; i++)
            {
                float x = -0.25f + i * 0.07f;
                AddRod(red, new Vector3(x, 0.28f, z), new Vector3(x, 0.18f, z), 0.015f);
                AddRod(steel, new Vector3(x, 0.18f, z), new Vector3(x, 0.03f + i * 0.015f, z), 0.005f);
            }
            // A hammer and a pair of pliers.
            AddRod(grips, new Vector3(0.12f, 0.2f, z), new Vector3(0.12f, -0.12f, z), 0.014f);
            steel.AddBox(new Vector3(0.06f, 0.2f, 0.012f), new Vector3(0.18f, 0.245f, 0.038f));
            foreach (int side in new[] { -1, 1 })
            {
                AddRod(red, new Vector3(0.3f + side * 0.032f, -0.02f, z), new Vector3(0.3f + side * 0.008f, 0.11f, z), 0.009f);
                AddRod(steel, new Vector3(0.3f - side * 0.006f, 0.11f, z), new Vector3(0.3f + side * 0.004f, 0.2f, z), 0.006f);
            }
            // Two coils of cable on pegs.
            var coil = new MeshBuilder();
            foreach (var (cx, radius) in new[] { (0.53f, 0.11f), (0.73f, 0.085f) })
            {
                var loop = new Vector3[20];
                for (int k = 0; k < loop.Length; k++)
                {
                    float a = 2f * Mathf.PI * k / loop.Length;
                    loop[k] = new Vector3(cx + Mathf.Cos(a) * radius * 0.8f, 0.06f + Mathf.Sin(a) * radius, z);
                }
                coil.AddTube(loop, 0.012f, 8, Vector3.zero, Quaternion.identity, true);
                AddRod(steel, new Vector3(cx, 0.06f + radius, 0.01f), new Vector3(cx, 0.06f + radius, 0.04f), 0.005f);
            }
            steel.Attach("Steel", root, SurfaceMaterial.ValveSteel);
            grips.Attach("Handles", root, SurfaceMaterial.BlackHousing);
            red.Attach("RedHandles", root, SurfaceMaterial.SafetyRed);
            coil.Attach("Cables", root, SurfaceMaterial.PowerCable);

            AddBoxCollider(root, new Vector3(0f, 0f, 0.02f), new Vector3(width, height, 0.04f));
        }
    }
}
