using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// Spare server parts as they lie on a shelf, 0.46 x 0.3 m: a power supply with its grille, two fan modules and a small stack of drive
        /// trays. +Z is the front; pivot on the board.
        /// </summary>
        [Model(Prop.SpareParts)]
        private static void BuildSpareParts(Transform root)
        {
            var steel = new MeshBuilder();
            var black = new MeshBuilder();
            var blue = new MeshBuilder();
            steel.AddBox(new Vector3(-0.23f, 0f, -0.14f), new Vector3(-0.12f, 0.045f, 0.13f));
            for (int i = 0; i < 4; i++)
            {
                black.AddBox(new Vector3(-0.215f + i * 0.022f, 0.008f, 0.13f), new Vector3(-0.202f + i * 0.022f, 0.037f, 0.133f));
            }
            foreach (float z in new[] { -0.07f, 0.06f })
            {
                black.AddBox(new Vector3(-0.08f, 0f, z - 0.05f), new Vector3(0.02f, 0.09f, z + 0.05f));
                steel.AddDisc(new Vector3(-0.03f, 0.0905f, z), Vector3.up, 0.012f, 12);
                var ring = new Vector3[16];
                for (int k = 0; k < ring.Length; k++)
                {
                    float a = 2f * Mathf.PI * k / ring.Length;
                    ring[k] = new Vector3(-0.03f + Mathf.Cos(a) * 0.036f, 0.092f, z + Mathf.Sin(a) * 0.036f);
                }
                steel.AddTube(ring, 0.003f, 6, Vector3.zero, Quaternion.identity, true);
            }
            for (int i = 0; i < 3; i++)
            {
                float y = i * 0.022f;
                steel.AddBox(new Vector3(0.07f, y, -0.11f + i * 0.008f), new Vector3(0.19f, y + 0.018f, 0.05f + i * 0.008f));
                blue.AddBox(new Vector3(0.1f, y + 0.004f, 0.05f + i * 0.008f), new Vector3(0.16f, y + 0.014f, 0.056f + i * 0.008f));
            }
            steel.Attach("Steel", root, SurfaceMaterial.ServerSilver);
            black.Attach("Black", root, SurfaceMaterial.ServerBlack);
            blue.Attach("Latches", root, SurfaceMaterial.SupportBlue);
            // No collider: like the boxes, they lie inside the shelving's own.
        }
    }
}
