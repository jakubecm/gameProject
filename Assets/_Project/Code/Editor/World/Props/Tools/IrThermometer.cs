using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// A pistol-shaped infrared thermometer, about 17 cm long and 15 cm high: a yellow head with a black nose and the lens
        /// ring at the front, a small display on its back, a black grip with a red trigger under it. It points along +Z, +Y is
        /// up; the pivot is in the grip, where the hand holds it. One box collider (it is picked up).
        /// </summary>
        [Model(Prop.IrThermometer)]
        private static void BuildIrThermometer(Transform root)
        {
            var head = new MeshBuilder();
            head.AddBox(new Vector3(-0.023f, 0.038f, -0.055f), new Vector3(0.023f, 0.092f, 0.07f));
            head.AddBox(new Vector3(-0.017f, 0.092f, -0.04f), new Vector3(0.017f, 0.102f, 0.045f));
            head.Attach("Head", root, SurfaceMaterial.SafetyYellow);

            var black = new MeshBuilder();
            // The nose and the lens ring.
            black.AddBox(new Vector3(-0.02f, 0.042f, 0.07f), new Vector3(0.02f, 0.084f, 0.09f));
            var ring = new Vector3[16];
            for (int i = 0; i < ring.Length; i++)
            {
                float angle = 2f * Mathf.PI * i / ring.Length;
                ring[i] = new Vector3(Mathf.Cos(angle) * 0.013f, 0.063f + Mathf.Sin(angle) * 0.013f, 0.092f);
            }
            black.AddTube(ring, 0.004f, 8, Vector3.zero, Quaternion.identity, true);
            // The grip leans back a little: two boxes stepped make the slope.
            black.AddBox(new Vector3(-0.015f, -0.005f, -0.026f), new Vector3(0.015f, 0.038f, 0.012f));
            black.AddBox(new Vector3(-0.015f, -0.048f, -0.038f), new Vector3(0.015f, -0.005f, 0f));
            // Trigger guard.
            black.AddBox(new Vector3(-0.004f, 0.002f, 0.04f), new Vector3(0.004f, 0.038f, 0.046f));
            black.AddBox(new Vector3(-0.004f, 0.002f, 0.012f), new Vector3(0.004f, 0.008f, 0.046f));
            black.Attach("Grip", root, SurfaceMaterial.BlackHousing);

            var trigger = new MeshBuilder();
            trigger.AddBox(new Vector3(-0.005f, 0.014f, 0.012f), new Vector3(0.005f, 0.038f, 0.022f));
            trigger.Attach("Trigger", root, SurfaceMaterial.SafetyRed);

            var screen = new MeshBuilder();
            screen.AddPanel(new Vector3(0.016f, 0.048f, -0.0556f), new Vector3(-0.016f, 0.048f, -0.0556f),
                new Vector3(-0.016f, 0.082f, -0.0556f), new Vector3(0.016f, 0.082f, -0.0556f), Vector3.back,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            screen.Attach("Display", root, SurfaceMaterial.Screen);

            AddBoxCollider(root, new Vector3(0f, 0.027f, 0.018f), new Vector3(0.06f, 0.156f, 0.17f));
        }
    }
}
