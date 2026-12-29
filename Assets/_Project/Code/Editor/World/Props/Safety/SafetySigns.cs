using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        // The warning signs share one texture of four cells, top to bottom: inert gas, high voltage, battery room, and the printed labels of
        // the gas release panel.

        /// <summary>A warning sign 0.4 x 0.3 m showing cell <paramref name="cell"/> of the sign texture. Pivot in the middle of its back, +Z away from the wall.</summary>
        private static void BuildSafetySign(Transform root, int cell)
        {
            const float width = 0.4f;
            const float height = 0.3f;
            var plate = new MeshBuilder();
            plate.AddBox(new Vector3(-width / 2f, -height / 2f, 0f), new Vector3(width / 2f, height / 2f, 0.008f));
            plate.Attach("Plate", root, SurfaceMaterial.CabinetWhite);
            var face = new MeshBuilder();
            AddPicture(face, new Vector3(0f, 0f, 0.0088f), width, height, new Rect(0f, (3 - cell) / 4f, 1f, 1f / 4f));
            face.Attach("Face", root, SurfaceMaterial.SafetySigns);
            AddBoxCollider(root, new Vector3(0f, 0f, 0.005f), new Vector3(width, height, 0.01f));
        }

        [Model(Prop.SignInertGas)]
        private static void BuildSignInertGas(Transform root) => BuildSafetySign(root, 0);

        [Model(Prop.SignHighVoltage)]
        private static void BuildSignHighVoltage(Transform root) => BuildSafetySign(root, 1);

        [Model(Prop.SignBattery)]
        private static void BuildSignBattery(Transform root) => BuildSafetySign(root, 2);
    }
}
