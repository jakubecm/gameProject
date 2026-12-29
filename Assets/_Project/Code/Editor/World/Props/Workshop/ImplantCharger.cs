using UnityEngine;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>A charger for a body implant: a round puck with a raised charging ring and a blue light, its cable lying beside it. Pivot on the bench.</summary>
        [Model(Prop.ImplantCharger)]
        private static void BuildImplantCharger(Transform root)
        {
            var puck = new MeshBuilder();
            AddDrum(puck, Vector3.zero, 0.055f, 0.022f, 28);
            puck.Attach("Puck", root, SurfaceMaterial.CabinetWhite);
            var ring = new Vector3[24];
            for (int i = 0; i < ring.Length; i++)
            {
                float a = 2f * Mathf.PI * i / ring.Length;
                ring[i] = new Vector3(Mathf.Cos(a) * 0.033f, 0.024f, Mathf.Sin(a) * 0.033f);
            }
            var coil = new MeshBuilder();
            coil.AddTube(ring, 0.006f, 8, Vector3.zero, Quaternion.identity, true);
            coil.Attach("Ring", root, SurfaceMaterial.ValveSteel);
            var light = new MeshBuilder();
            light.AddBox(new Vector3(-0.008f, 0.008f, 0.054f), new Vector3(0.008f, 0.015f, 0.057f));
            light.Attach("Light", root, SurfaceMaterial.LedBlue);
            var lead = new MeshBuilder();
            lead.AddTube(new[] { new Vector3(-0.053f, 0.008f, 0f), new Vector3(-0.09f, 0.004f, -0.01f), new Vector3(-0.11f, 0.004f, 0.04f), new Vector3(-0.07f, 0.004f, 0.07f) },
                0.004f, 6, Vector3.zero, Quaternion.identity);
            lead.Attach("Lead", root, SurfaceMaterial.BlackHousing);
            AddBoxCollider(root, new Vector3(-0.027f, 0.016f, 0.006f), new Vector3(0.17f, 0.032f, 0.13f));
        }
    }
}
