using ColdShutdown.Runtime;
using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// The technician's rugged service tablet, 28 x 18 cm: a graphite body with rounded corners, thick yellow rubber bumpers
        /// round the four corners, three keys on the right edge, an antenna stub and a hand strap across the back. The screen
        /// (24 x 13.5 cm, 16:9, the part <c>Tablet_Screen</c>) faces +Z; the pivot is the middle of the screen's surface, because
        /// the tablet is held, not put down. The screen's canvas and the component are added by <see cref="TabletTool"/>.
        /// </summary>
        [Model(Prop.ServiceTablet)]
        private static void BuildServiceTablet(Transform root)
        {
            const float width = 0.28f;
            const float height = 0.18f;
            const float depth = 0.022f;

            var body = new MeshBuilder();
            body.AddRoundedSlab(new Vector3(0f, 0f, -depth - 0.001f), width, height, 0.016f, depth, 0.003f, 5, true);
            body.Attach("Body", root, SurfaceMaterial.KeyboardGraphite);

            // The bumpers reach further back than the body and a little past its corners, and stop just behind the screen.
            var bumpers = new MeshBuilder();
            const float bumper = 0.046f;
            const float bumperDepth = 0.03f;
            foreach (int x in new[] { -1, 1 })
            {
                foreach (int y in new[] { -1, 1 })
                {
                    var corner = new Vector3(x * (width / 2f - 0.018f), y * (height / 2f - 0.018f), -bumperDepth - 0.0015f);
                    bumpers.AddRoundedSlab(corner, bumper, bumper, 0.018f, bumperDepth, 0.004f, 5, true);
                }
            }
            bumpers.Attach("Bumpers", root, SurfaceMaterial.SafetyYellow);

            var keys = new MeshBuilder();
            for (int i = 0; i < 3; i++)
            {
                float y = 0.022f - i * 0.022f;
                keys.AddBox(new Vector3(width / 2f - 0.001f, y - 0.007f, -0.016f), new Vector3(width / 2f + 0.003f, y + 0.007f, -0.008f));
            }
            keys.AddBox(new Vector3(-width / 2f + 0.05f, height / 2f - 0.001f, -0.018f), new Vector3(-width / 2f + 0.062f, height / 2f + 0.022f, -0.008f));
            keys.Attach("Keys", root, SurfaceMaterial.BlackHousing);

            var strap = new MeshBuilder();
            float back = -depth - 0.001f;
            strap.AddBox(new Vector3(-0.085f, -0.016f, back - 0.012f), new Vector3(0.085f, 0.016f, back - 0.008f));
            strap.AddBox(new Vector3(-0.095f, -0.019f, back - 0.012f), new Vector3(-0.082f, 0.019f, back));
            strap.AddBox(new Vector3(0.082f, -0.019f, back - 0.012f), new Vector3(0.095f, 0.019f, back));
            strap.Attach("Strap", root, SurfaceMaterial.BlackHousing);

            var screen = new MeshBuilder();
            float w = HeldTablet.ScreenWidth / 2f;
            float h = HeldTablet.ScreenHeight / 2f;
            screen.AddPanel(new Vector3(-w, -h, 0f), new Vector3(w, -h, 0f), new Vector3(w, h, 0f), new Vector3(-w, h, 0f), Vector3.forward,
                Vector2.zero, Vector2.right, Vector2.one, Vector2.up);
            screen.Attach(TabletTool.ScreenName, root, SurfaceMaterial.Screen);
        }
    }
}
