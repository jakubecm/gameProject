using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>A cast-iron bench vise 0.22 x 0.17 x 0.26 m with its jaws a little open and the bar through the screw. +Z is the handle side; pivot on the bench.</summary>
        [Model(Prop.BenchVise)]
        private static void BuildBenchVise(Transform root)
        {
            var iron = new MeshBuilder();
            AddDrum(iron, new Vector3(0f, 0f, -0.03f), 0.06f, 0.025f);
            iron.AddBox(new Vector3(-0.035f, 0.025f, -0.11f), new Vector3(0.035f, 0.075f, 0.075f));
            iron.AddBox(new Vector3(-0.07f, 0.075f, -0.07f), new Vector3(0.07f, 0.14f, -0.035f));
            iron.AddBox(new Vector3(-0.07f, 0.075f, 0.02f), new Vector3(0.07f, 0.14f, 0.055f));
            iron.Attach("Iron", root, SurfaceMaterial.MotorGreen);
            var jaws = new MeshBuilder();
            jaws.AddBox(new Vector3(-0.07f, 0.14f, -0.045f), new Vector3(0.07f, 0.165f, -0.028f));
            jaws.AddBox(new Vector3(-0.07f, 0.14f, 0.013f), new Vector3(0.07f, 0.165f, 0.03f));
            AddRod(jaws, new Vector3(0f, 0.055f, 0.075f), new Vector3(0f, 0.055f, 0.13f), 0.016f);
            AddRod(jaws, new Vector3(-0.09f, 0.055f, 0.115f), new Vector3(0.09f, 0.055f, 0.115f), 0.007f);
            jaws.Attach("Steel", root, SurfaceMaterial.ValveSteel);
            AddBoxCollider(root, new Vector3(0f, 0.0825f, 0.005f), new Vector3(0.2f, 0.165f, 0.26f));
        }
    }
}
