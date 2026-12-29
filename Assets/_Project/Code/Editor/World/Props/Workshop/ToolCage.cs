using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// A mesh tool cage 1.1 x 1.9 x 0.6 m with two shelves, a barred door and a keypad beside it. Parts a later step uses are named:
        /// the group <c>CageDoor</c> (its pivot on the hinge), the group <c>Keypad</c> (display and twelve keys) and the empty slots
        /// <c>ToolSlot_IrThermometer</c> and <c>ToolSlot_ClampMeter</c> on the middle shelf. +Z is the door side; pivot on the floor.
        /// </summary>
        [Model(Prop.ToolCage)]
        private static void BuildToolCage(Transform root)
        {
            const float width = 1.1f;
            const float height = 1.9f;
            const float depth = 0.6f;
            const float post = 0.04f;
            const float shelf = 1.02f;
            float x0 = -width / 2f;
            float x1 = width / 2f;
            float z0 = -depth / 2f;
            float z1 = depth / 2f;

            var frame = new MeshBuilder();
            foreach (float x in new[] { x0, x1 - post })
            {
                foreach (float z in new[] { z0, z1 - post }) frame.AddBox(new Vector3(x, 0f, z), new Vector3(x + post, height, z + post));
            }
            foreach (float y in new[] { 0.04f, height - post })
            {
                frame.AddBox(new Vector3(x0 + post, y, z0), new Vector3(x1 - post, y + post, z0 + post));
                frame.AddBox(new Vector3(x0 + post, y, z1 - post), new Vector3(x1 - post, y + post, z1));
                frame.AddBox(new Vector3(x0, y, z0 + post), new Vector3(x0 + post, y + post, z1 - post));
                frame.AddBox(new Vector3(x1 - post, y, z0 + post), new Vector3(x1, y + post, z1 - post));
            }
            // The post between the door and the keypad.
            const float jamb = 0.3f;
            frame.AddBox(new Vector3(jamb, 0.04f, z1 - post), new Vector3(jamb + post, height - post, z1));
            frame.Attach("Frame", root, SurfaceMaterial.CabinetGrey);

            var mesh = new MeshBuilder();
            void Bars(Vector3 from, Vector3 along, int count, float tall)
            {
                for (int i = 1; i < count; i++)
                {
                    var at = from + along * (i / (float)count);
                    AddRod(mesh, at, at + Vector3.up * tall, 0.004f, 6);
                }
                foreach (float t in new[] { 0.33f, 0.66f }) AddRod(mesh, from + Vector3.up * tall * t, from + along + Vector3.up * tall * t, 0.004f, 6);
            }
            float inside = height - 0.12f;
            Bars(new Vector3(x0 + post / 2f, 0.08f, z0 + post), new Vector3(0f, 0f, depth - 2f * post), 7, inside);
            Bars(new Vector3(x1 - post / 2f, 0.08f, z0 + post), new Vector3(0f, 0f, depth - 2f * post), 7, inside);
            Bars(new Vector3(x0 + post, 0.08f, z0 + post / 2f), new Vector3(width - 2f * post, 0f, 0f), 13, inside);
            Bars(new Vector3(jamb + post, 0.08f, z1 - post / 2f), new Vector3(x1 - jamb - 2f * post, 0f, 0f), 3, inside);
            mesh.Attach("Mesh", root, SurfaceMaterial.GalvanisedSteel);

            var shelves = new MeshBuilder();
            foreach (float y in new[] { 0.45f, shelf - 0.025f, 1.5f })
            {
                shelves.AddBox(new Vector3(x0 + post, y, z0 + post), new Vector3(x1 - post, y + 0.025f, z1 - post - 0.03f));
            }
            shelves.Attach("Shelves", root, SurfaceMaterial.ShelfBoard);

            // The door: its pivot on the hinge (the left post as one stands in front of it is at +X).
            var door = ModelUtility.CreateGroup("CageDoor", root);
            door.localPosition = new Vector3(x0 + post, 0f, z1 - post / 2f);
            var doorFrame = new MeshBuilder();
            float doorWidth = jamb - (x0 + post) - 0.004f;
            foreach (float x in new[] { 0.002f, doorWidth - 0.03f }) doorFrame.AddBox(new Vector3(x, 0.09f, -0.012f), new Vector3(x + 0.03f, height - 0.09f, 0.012f));
            foreach (float y in new[] { 0.09f, 0.95f, height - 0.12f }) doorFrame.AddBox(new Vector3(0.032f, y, -0.012f), new Vector3(doorWidth - 0.03f, y + 0.03f, 0.012f));
            for (int i = 1; i < 9; i++)
            {
                float x = doorWidth * i / 9f;
                AddRod(doorFrame, new Vector3(x, 0.1f, 0f), new Vector3(x, height - 0.1f, 0f), 0.004f, 6);
            }
            doorFrame.Attach("Door", door, SurfaceMaterial.CabinetPull);

            var keypad = ModelUtility.CreateGroup("Keypad", root);
            keypad.localPosition = new Vector3(jamb + 0.12f, 1.2f, z1);
            var body = new MeshBuilder();
            body.AddBox(new Vector3(-0.06f, -0.11f, -0.02f), new Vector3(0.06f, 0.11f, 0.012f));
            body.Attach("KeypadBody", keypad, SurfaceMaterial.BlackHousing);
            var display = new MeshBuilder();
            display.AddBox(new Vector3(-0.045f, 0.055f, 0.012f), new Vector3(0.045f, 0.092f, 0.014f));
            display.Attach("KeypadDisplay", keypad, SurfaceMaterial.Screen);
            var keys = new MeshBuilder();
            for (int row = 0; row < 4; row++)
            {
                for (int column = 0; column < 3; column++)
                {
                    float kx = (1 - column) * 0.031f;
                    float ky = 0.025f - row * 0.031f;
                    keys.AddBox(new Vector3(kx - 0.012f, ky - 0.012f, 0.012f), new Vector3(kx + 0.012f, ky + 0.012f, 0.018f));
                }
            }
            keys.Attach("Keys", keypad, SurfaceMaterial.LiftButtonMetal);

            foreach (var (name, x) in new[] { ("ToolSlot_IrThermometer", 0.14f), ("ToolSlot_ClampMeter", -0.22f) })
            {
                var slot = new GameObject(name).transform;
                slot.SetParent(root, false);
                slot.localPosition = new Vector3(x, shelf, 0.02f);
            }

            AddBoxCollider(root, new Vector3(0f, height / 2f, 0f), new Vector3(width, height, depth));
        }
    }
}
