using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>Height of the manifold's header pipe in <see cref="Prop.GasCylinderBank"/> and the x of its outlet end.</summary>
        public const float ManifoldHeight = 1.98f;

        public const float ManifoldEnd = 1.08f;

        /// <summary>
        /// A bank of seven inert-gas cylinders (268 mm, 1.7 m) in a steel rack with a retaining bar, each with a valve and a hose up to
        /// the manifold's header pipe, which carries two pressure gauges. 2.2 wide, 0.42 deep; +Z is the front, pivot on the floor.
        /// </summary>
        [Model(Prop.GasCylinderBank)]
        private static void BuildGasCylinderBank(Transform root)
        {
            const float radius = 0.134f;
            const float pitch = 0.3f;
            var shells = new MeshBuilder();
            var shoulders = new MeshBuilder();
            var valves = new MeshBuilder();
            var hoses = new MeshBuilder();
            for (int i = 0; i < 7; i++)
            {
                float x = (i - 3) * pitch;
                shells.AddLathe(new[]
                {
                    MeshBuilder.P(0.0001f, 0.03f, true), MeshBuilder.P(radius, 0.03f, true), MeshBuilder.P(radius, 1.48f, true),
                }, 24, true, new Vector3(x, 0f, 0f), Quaternion.identity);
                shoulders.AddLathe(new[]
                {
                    MeshBuilder.P(radius, 1.48f, true), MeshBuilder.P(radius * 0.92f, 1.56f), MeshBuilder.P(radius * 0.6f, 1.63f), MeshBuilder.P(0.035f, 1.66f, true),
                }, 24, true, new Vector3(x, 0f, 0f), Quaternion.identity);
                AddDrum(valves, new Vector3(x, 1.66f, 0f), 0.032f, 0.075f);
                AddRod(valves, new Vector3(x, 1.7f, 0f), new Vector3(x, 1.7f, 0.07f), 0.012f);
                hoses.AddTube(new[] { new Vector3(x, 1.735f, 0f), new Vector3(x, 1.83f, 0.01f), new Vector3(x + 0.05f, 1.9f, -0.04f), new Vector3(x + 0.05f, ManifoldHeight, -0.08f) },
                    0.011f, 8, Vector3.zero, Quaternion.identity);
            }
            shells.Attach("Cylinders", root, SurfaceMaterial.SafetyRed);
            shoulders.Attach("Shoulders", root, SurfaceMaterial.CylinderGreen);
            valves.Attach("Valves", root, SurfaceMaterial.Brass);
            hoses.Attach("Hoses", root, SurfaceMaterial.BlackHousing);

            var rack = new MeshBuilder();
            rack.AddBox(new Vector3(-1.1f, 0f, -0.18f), new Vector3(1.1f, 0.03f, 0.18f));
            foreach (float x in new[] { -1.1f, 1.065f })
            {
                rack.AddBox(new Vector3(x, 0.03f, -0.19f), new Vector3(x + 0.035f, 2.05f, -0.155f));
                rack.AddBox(new Vector3(x, 1.02f, -0.155f), new Vector3(x + 0.035f, 1.07f, 0.17f));
            }
            rack.AddBox(new Vector3(-1.065f, 1.02f, 0.145f), new Vector3(1.065f, 1.07f, 0.17f));
            rack.AddBox(new Vector3(-1.065f, 1.02f, -0.19f), new Vector3(1.065f, 1.07f, -0.155f));
            rack.Attach("Rack", root, SurfaceMaterial.GalvanisedSteel);

            var header = new MeshBuilder();
            AddRod(header, new Vector3(-0.95f, ManifoldHeight, -0.08f), new Vector3(ManifoldEnd, ManifoldHeight, -0.08f), 0.028f, 14);
            header.Attach("Header", root, SurfaceMaterial.PipeGas);
            var gauges = new MeshBuilder();
            var faces = new MeshBuilder();
            foreach (float x in new[] { -0.75f, 0.45f })
            {
                AddRod(gauges, new Vector3(x, ManifoldHeight, -0.052f), new Vector3(x, ManifoldHeight, -0.02f), 0.012f);
                AddRod(gauges, new Vector3(x, ManifoldHeight, -0.02f), new Vector3(x, ManifoldHeight, 0.008f), 0.05f, 24);
                faces.AddDiscUv(new Vector3(x, ManifoldHeight, 0.0088f), Vector3.left, Vector3.up, Vector3.forward, 0.043f, 24);
            }
            gauges.Attach("GaugeCases", root, SurfaceMaterial.Chrome);
            faces.Attach("GaugeFaces", root, SurfaceMaterial.DialFace);

            AddBoxCollider(root, new Vector3(0f, 1.025f, -0.01f), new Vector3(2.2f, 2.05f, 0.36f));
        }
    }
}
