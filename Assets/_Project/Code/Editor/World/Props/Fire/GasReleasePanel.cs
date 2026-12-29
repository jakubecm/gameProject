using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// The inert-gas release panel, 0.36 x 0.56 m: a yellow cabinet with a status display, the HOLD and ABORT buttons and the manual
        /// release under a glass cover. Named for later: <c>StatusDisplay</c>, <c>HoldButton</c>, <c>AbortButton</c>, <c>ManualRelease</c>
        /// and <c>GlassCover</c>. Pivot in the middle of its back, +Z away from the wall.
        /// </summary>
        [Model(Prop.GasReleasePanel)]
        private static void BuildGasReleasePanel(Transform root)
        {
            const float width = 0.36f;
            const float height = 0.56f;
            const float face = 0.085f;
            var box = new MeshBuilder();
            box.AddRoundedSlab(Vector3.zero, width, height, 0.015f, face, 0.004f, 3, true);
            box.Attach("Box", root, SurfaceMaterial.SafetyYellow);
            var display = new MeshBuilder();
            display.AddBox(new Vector3(-0.13f, 0.13f, face), new Vector3(0.13f, 0.23f, face + 0.004f));
            display.Attach("StatusDisplay", root, SurfaceMaterial.Screen);

            var collars = new MeshBuilder();
            var hold = new MeshBuilder();
            var abort = new MeshBuilder();
            foreach (var (mushroom, x) in new[] { (hold, 0.085f), (abort, -0.085f) })
            {
                AddRod(collars, new Vector3(x, 0.045f, face), new Vector3(x, 0.045f, face + 0.014f), 0.045f, 20);
                AddRod(mushroom, new Vector3(x, 0.045f, face + 0.014f), new Vector3(x, 0.045f, face + 0.042f), 0.033f, 20);
            }
            collars.Attach("Collars", root, SurfaceMaterial.BlackHousing);
            hold.Attach("HoldButton", root, SurfaceMaterial.SupportBlue);
            abort.Attach("AbortButton", root, SurfaceMaterial.MotorGreen);

            // Printed labels, cut from the sign texture (its fourth cell, pixels counted from the top of the cell).
            static Rect Label(float left, float top, float w, float h) => new Rect(left / 512f, (384f - top - h) / 1536f, w / 512f, h / 1536f);
            var labels = new MeshBuilder();
            AddPicture(labels, new Vector3(0.085f, 0.11f, face + 0.001f), 0.096f, 0.03f, Label(0f, 0f, 256f, 80f));
            AddPicture(labels, new Vector3(-0.085f, 0.11f, face + 0.001f), 0.096f, 0.03f, Label(256f, 0f, 256f, 80f));
            AddPicture(labels, new Vector3(0f, -0.033f, face + 0.001f), 0.19f, 0.0356f, Label(0f, 96f, 512f, 96f));
            labels.Attach("Labels", root, SurfaceMaterial.SafetySigns);

            var plate = new MeshBuilder();
            plate.AddBox(new Vector3(-0.1f, -0.235f, face), new Vector3(0.1f, -0.055f, face + 0.006f));
            plate.Attach("ReleasePlate", root, SurfaceMaterial.SafetyRed);
            var handle = new MeshBuilder();
            AddRod(handle, new Vector3(0f, -0.145f, face + 0.006f), new Vector3(0f, -0.145f, face + 0.026f), 0.022f);
            AddRod(handle, new Vector3(-0.05f, -0.145f, face + 0.026f), new Vector3(0.05f, -0.145f, face + 0.026f), 0.014f);
            handle.Attach("ManualRelease", root, SurfaceMaterial.SafetyRed);
            var glass = new MeshBuilder();
            glass.AddBox(new Vector3(-0.085f, -0.215f, face + 0.052f), new Vector3(0.085f, -0.075f, face + 0.055f));
            glass.Attach("GlassCover", root, SurfaceMaterial.ClearGlass);
            var rim = new MeshBuilder();
            foreach (float x in new[] { -0.09f, 0.084f }) rim.AddBox(new Vector3(x, -0.22f, face + 0.006f), new Vector3(x + 0.006f, -0.07f, face + 0.056f));
            foreach (float y in new[] { -0.22f, -0.076f }) rim.AddBox(new Vector3(-0.084f, y, face + 0.006f), new Vector3(0.084f, y + 0.006f, face + 0.056f));
            rim.Attach("CoverRim", root, SurfaceMaterial.SafetyRed);
            AddBoxCollider(root, new Vector3(0f, 0f, 0.072f), new Vector3(width, height, 0.144f));
        }
    }
}
