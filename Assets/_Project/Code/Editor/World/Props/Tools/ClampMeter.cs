using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// A clamp meter, about 24 cm high: a graphite body with a red rim round a display, a dial under it, and the round jaw
        /// on top that goes round a cable. The display faces -Z (towards whoever holds it), +Y is up; the pivot is in the middle
        /// of the body, where the hand holds it. One box collider (it is picked up).
        /// </summary>
        [Model(Prop.ClampMeter)]
        private static void BuildClampMeter(Transform root)
        {
            var body = new MeshBuilder();
            body.AddRoundedSlab(new Vector3(0f, -0.02f, -0.018f), 0.075f, 0.14f, 0.014f, 0.036f, 0.003f, 4, true);
            body.Attach("Body", root, SurfaceMaterial.KeyboardGraphite);

            var rim = new MeshBuilder();
            rim.AddBox(new Vector3(-0.035f, -0.008f, -0.0205f), new Vector3(0.035f, 0.047f, -0.018f));
            // The neck the jaw sits on.
            rim.AddBox(new Vector3(-0.019f, 0.05f, -0.013f), new Vector3(0.019f, 0.07f, 0.013f));
            rim.Attach("Rim", root, SurfaceMaterial.SafetyRed);

            var screen = new MeshBuilder();
            screen.AddPanel(new Vector3(0.031f, -0.004f, -0.0211f), new Vector3(-0.031f, -0.004f, -0.0211f),
                new Vector3(-0.031f, 0.043f, -0.0211f), new Vector3(0.031f, 0.043f, -0.0211f), Vector3.back,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            screen.Attach("Display", root, SurfaceMaterial.Screen);

            // The jaw: a thick ring open at the very top, and the trigger tip that closes the gap, on its own pivot so it can swing.
            var jaw = new MeshBuilder();
            var path = new Vector3[25];
            for (int i = 0; i < path.Length; i++)
            {
                float angle = (105f + 330f * i / (path.Length - 1)) * Mathf.Deg2Rad;
                path[i] = new Vector3(Mathf.Cos(angle) * 0.032f, 0.102f + Mathf.Sin(angle) * 0.032f, 0f);
            }
            jaw.AddTube(path, 0.008f, 10, Vector3.zero, Quaternion.identity);
            jaw.AddDisc(path[0], path[0] - path[1], 0.008f, 10);
            jaw.AddDisc(path[path.Length - 1], path[path.Length - 1] - path[path.Length - 2], 0.008f, 10);
            jaw.Attach("Jaw", root, SurfaceMaterial.BlackHousing);

            var tip = ModelUtility.CreateGroup("JawTip", root);
            var hinge = path[path.Length - 1];
            tip.localPosition = hinge;
            var tipPath = new Vector3[7];
            for (int i = 0; i < tipPath.Length; i++)
            {
                float angle = (75f + 30f * i / (tipPath.Length - 1)) * Mathf.Deg2Rad;
                tipPath[i] = new Vector3(Mathf.Cos(angle) * 0.032f, 0.102f + Mathf.Sin(angle) * 0.032f, 0f) - hinge;
            }
            var closer = new MeshBuilder();
            closer.AddTube(tipPath, 0.0078f, 10, Vector3.zero, Quaternion.identity);
            closer.Attach("JawTipMesh", tip, SurfaceMaterial.BlackHousing);

            var dial = new MeshBuilder();
            dial.AddLathe(new[] { MeshBuilder.P(0.017f, 0f, true), MeshBuilder.P(0.015f, 0.008f, true), MeshBuilder.P(0f, 0.008f) }, 16, true,
                new Vector3(0f, -0.038f, -0.018f), Quaternion.Euler(-90f, 0f, 0f));
            dial.AddBox(new Vector3(-0.0015f, -0.038f, -0.0275f), new Vector3(0.0015f, -0.023f, -0.026f));
            dial.Attach("Dial", root, SurfaceMaterial.BlackHousing);

            AddBoxCollider(root, new Vector3(0f, 0.025f, 0f), new Vector3(0.09f, 0.24f, 0.05f));
        }
    }
}
