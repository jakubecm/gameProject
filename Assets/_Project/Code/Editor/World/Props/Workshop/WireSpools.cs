using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>Three small spools of hook-up wire standing side by side, 0.3 m wide; pivot on the bench. (Large cable drums stay banned.)</summary>
        [Model(Prop.WireSpools)]
        private static void BuildWireSpools(Transform root)
        {
            var flanges = new MeshBuilder();
            var wires = new[] { new MeshBuilder(), new MeshBuilder(), new MeshBuilder() };
            for (int i = 0; i < 3; i++)
            {
                float x = -0.1f + i * 0.1f;
                AddDrum(flanges, new Vector3(x, 0f, 0f), 0.04f, 0.006f);
                AddDrum(flanges, new Vector3(x, 0.064f, 0f), 0.04f, 0.006f);
                AddDrum(wires[i], new Vector3(x, 0.006f, 0f), 0.03f, 0.058f);
            }
            flanges.Attach("Flanges", root, SurfaceMaterial.BlackHousing);
            wires[0].Attach("YellowWire", root, SurfaceMaterial.FibreCord);
            wires[1].Attach("RedWire", root, SurfaceMaterial.SafetyRed);
            wires[2].Attach("BlueWire", root, SurfaceMaterial.DataCable);
            AddBoxCollider(root, new Vector3(0f, 0.035f, 0f), new Vector3(0.28f, 0.07f, 0.08f));
        }
    }
}
