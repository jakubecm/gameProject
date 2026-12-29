using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// A soldering station: the control box with its temperature window and knob, the iron in its spiral holder with the sponge
        /// tray, and the lead between them. 0.34 wide, +Z is the front; pivot on the bench.
        /// </summary>
        [Model(Prop.SolderingStation)]
        private static void BuildSolderingStation(Transform root)
        {
            var box = new MeshBuilder();
            box.AddRoundedBlock(new Vector3(-0.08f, 0f, 0f), 0.14f, 0.13f, 0.012f, 0.095f, 0.004f);
            box.Attach("Box", root, SurfaceMaterial.SupportBlue);
            var front = new MeshBuilder();
            front.AddBox(new Vector3(-0.13f, 0.045f, 0.065f), new Vector3(-0.07f, 0.078f, 0.067f));
            front.Attach("Window", root, SurfaceMaterial.Screen);
            var black = new MeshBuilder();
            AddRod(black, new Vector3(-0.04f, 0.045f, 0.065f), new Vector3(-0.04f, 0.045f, 0.083f), 0.017f);
            black.AddBox(new Vector3(0.05f, 0f, -0.06f), new Vector3(0.17f, 0.022f, 0.06f));
            var holder = new Vector3[60];
            for (int i = 0; i < holder.Length; i++)
            {
                float t = i / (holder.Length - 1f);
                float a = t * Mathf.PI * 2f * 6f;
                holder[i] = new Vector3(0.11f + Mathf.Cos(a) * 0.022f, 0.045f + t * 0.06f + Mathf.Sin(a) * 0.022f, -0.02f - t * 0.03f);
            }
            black.AddTube(holder, 0.003f, 6, Vector3.zero, Quaternion.identity);
            AddRod(black, new Vector3(0.11f, 0.075f, -0.02f), new Vector3(0.11f, 0.13f, 0.035f), 0.011f);
            black.AddTube(new[] { new Vector3(-0.07f, 0.02f, -0.065f), new Vector3(-0.02f, 0.006f, -0.1f), new Vector3(0.07f, 0.006f, -0.09f),
                new Vector3(0.13f, 0.03f, 0.04f), new Vector3(0.11f, 0.13f, 0.035f) }, 0.004f, 6, Vector3.zero, Quaternion.identity);
            black.Attach("Black", root, SurfaceMaterial.BlackHousing);
            var tip = new MeshBuilder();
            AddRod(tip, new Vector3(0.11f, 0.045f, -0.05f), new Vector3(0.11f, 0.075f, -0.02f), 0.0035f);
            tip.Attach("Tip", root, SurfaceMaterial.ValveSteel);
            var sponge = new MeshBuilder();
            sponge.AddBox(new Vector3(0.065f, 0.022f, 0.012f), new Vector3(0.155f, 0.034f, 0.055f));
            sponge.Attach("Sponge", root, SurfaceMaterial.SafetyYellow);
            AddBoxCollider(root, new Vector3(0.015f, 0.07f, -0.01f), new Vector3(0.33f, 0.14f, 0.19f));
        }
    }
}
