using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// The fire alarm control panel, 0.55 x 0.45 x 0.12 m: a light grey box with a display, a column of zone lights and a row of
        /// buttons. Named for later: <c>Display</c>, the lights <c>Zone_1</c> to <c>Zone_6</c> (each its own object) and <c>Buttons</c>.
        /// Pivot in the middle of its back, +Z away from the wall.
        /// </summary>
        [Model(Prop.FireAlarmPanel)]
        private static void BuildFireAlarmPanel(Transform root)
        {
            const float width = 0.55f;
            const float height = 0.45f;
            var box = new MeshBuilder();
            box.AddRoundedSlab(Vector3.zero, width, height, 0.012f, 0.11f, 0.004f, 3, true);
            box.Attach("Box", root, SurfaceMaterial.ElectricGrey);
            var trim = new MeshBuilder();
            trim.AddBox(new Vector3(-0.25f, 0.155f, 0.11f), new Vector3(0.25f, 0.205f, 0.113f));
            trim.Attach("Header", root, SurfaceMaterial.SafetyRed);

            // Seen from the front, the display is on the left (+X) and the zones on the right.
            var display = new MeshBuilder();
            display.AddBox(new Vector3(0.01f, 0.02f, 0.11f), new Vector3(0.23f, 0.13f, 0.114f));
            display.Attach("Display", root, SurfaceMaterial.Screen);
            for (int i = 0; i < 6; i++)
            {
                float y = 0.125f - i * 0.045f;
                var light = new MeshBuilder();
                AddRod(light, new Vector3(-0.07f, y, 0.11f), new Vector3(-0.07f, y, 0.119f), 0.011f);
                light.Attach($"Zone_{i + 1}", root, SurfaceMaterial.SafetyGreen);
                trim = new MeshBuilder();
                trim.AddBox(new Vector3(-0.23f, y - 0.008f, 0.11f), new Vector3(-0.095f, y + 0.008f, 0.112f));
                trim.Attach($"ZoneLabel_{i + 1}", root, SurfaceMaterial.BlackHousing);
            }
            var buttons = new MeshBuilder();
            for (int i = 0; i < 4; i++)
            {
                float x = 0.2f - i * 0.055f;
                buttons.AddBox(new Vector3(x - 0.02f, -0.1f, 0.11f), new Vector3(x + 0.02f, -0.065f, 0.122f));
            }
            buttons.Attach("Buttons", root, SurfaceMaterial.LiftButtonMetal);
            var keyLock = new MeshBuilder();
            AddRod(keyLock, new Vector3(-0.2f, -0.16f, 0.11f), new Vector3(-0.2f, -0.16f, 0.124f), 0.016f);
            keyLock.Attach("KeySwitch", root, SurfaceMaterial.Chrome);
            AddBoxCollider(root, new Vector3(0f, 0f, 0.062f), new Vector3(width, height, 0.124f));
        }
    }
}
