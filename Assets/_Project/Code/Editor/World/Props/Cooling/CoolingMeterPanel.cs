using ColdShutdown.Core;
using ColdShutdown.Runtime;
using UnityEditor;
using UnityEngine;
using static ColdShutdown.Editor.MeshBuilder;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        /// <summary>
        /// The thermometer wall of the cooling plant, opposite the door: six narrow pipes rise side by side from the floor, one per hall node,
        /// each with two large dial thermometers (three times life size, so the reading can be read in the game): the node's north aisle above
        /// its south aisle. The pipes bend under nested lanes, three left and three right, run along the back wall and turn into the end faces
        /// of the two heat exchangers (the exchangers' centres stand at x = +-2.33 m, their end faces at z = -0.55 m): every pipe ends in an
        /// exchanger. Every needle is an <see cref="AnalogGauge"/> of its own (<see cref="CoolingPanel"/> on the root): these are the truth of
        /// the cooling plant, set by the run, on the scale of <see cref="RunTuning.ReturnLineGaugeScale"/>. One box collider over the dials.
        /// A wall prop.
        /// </summary>
        [Model(Prop.CoolingMeterPanel)]
        private static void BuildCoolingMeterPanel(Transform root)
        {
            float r = RoomPipes.NarrowRadius;
            const float gap = 0.04f;
            float z = r + gap;
            const float dialRadius = 0.15f;
            const float upperHeight = 1.52f;
            const float lowerHeight = 1.12f;
            // The prop is turned 180 degrees on the back wall, so the exchangers' end faces (room z -0.55) are at +z here.
            const float exchangerEnd = 0.57f;
            // From the reader's left (+X) to the right.
            float[] x = { 0.95f, 0.57f, 0.19f, -0.19f, -0.57f, -0.95f };
            float[] lane = { 1.74f, 1.84f, 1.94f, 1.94f, 1.84f, 1.74f };
            float[] into = { 2.55f, 2.35f, 2.15f, -2.15f, -2.35f, -2.55f };
            var dials = new DialMeshes();
            var strap = new MeshBuilder();
            var screws = new MeshBuilder();
            var wall = Vector3.forward;
            var north = new AnalogGauge[x.Length];
            var south = new AnalogGauge[x.Length];
            for (int i = 0; i < x.Length; i++)
            {
                RoomPipes.Pipe(root, $"Pipe_{i}", new[]
                {
                    new Vector3(x[i], 0f, z), new Vector3(x[i], lane[i], z), new Vector3(into[i], lane[i], z), new Vector3(into[i], lane[i], exchangerEnd),
                }, r, SurfaceMaterial.PipeWater);
                RoomInfrastructure.AddRosette(root, $"Rosette_{i}", new Vector3(x[i], 0f, z), r, false);
                RoomPipes.Clamp(strap, screws, new Vector3(x[i], 0.45f, z), Vector3.up, wall, r, gap);
                RoomPipes.Clamp(strap, screws, new Vector3(x[i], 1.32f, z), Vector3.up, wall, r, gap);
                float direction = Mathf.Sign(into[i] - x[i]);
                for (float at = x[i] + direction * 0.7f; Mathf.Abs(at - into[i]) > 0.35f; at += direction * 0.8f)
                {
                    RoomPipes.Clamp(strap, screws, new Vector3(at, lane[i], z), Vector3.right, wall, r, gap);
                }
                north[i] = BuildReturnDial(root, dials, $"Dial_N_{i}", new Vector3(x[i], upperHeight, z + r + 0.07f), dialRadius);
                south[i] = BuildReturnDial(root, dials, $"Dial_S_{i}", new Vector3(x[i], lowerHeight, z + r + 0.07f), dialRadius);
            }
            strap.Attach("Clamps", root, SurfaceMaterial.PipeClamp);
            screws.Attach("Screws", root, SurfaceMaterial.Chrome);
            dials.Attach("Dials", root);

            AddBoxCollider(root, new Vector3(0f, (upperHeight + lowerHeight) / 2f, 0.13f), new Vector3(2.24f, upperHeight - lowerHeight + 2f * dialRadius, 0.26f));
            root.gameObject.AddComponent<CoolingPanel>().Assemble(north, south);
        }

        // One dial of the panel: its case in the shared meshes, its needle on a pivot of its own with the gauge that turns it.
        private static AnalogGauge BuildReturnDial(Transform root, DialMeshes dials, string name, Vector3 origin, float radius)
        {
            dials.AddDial(origin, radius, 0.07f, 0f, false);
            var pivot = ModelUtility.CreateGroup(name, root);
            pivot.localPosition = origin + Vector3.forward * 0.22f * radius;

            var needle = new MeshBuilder();
            float r = radius;
            var pointer = new[] { new Vector2(-0.03f * r, -0.02f * r), new Vector2(0.03f * r, -0.02f * r), new Vector2(0.008f * r, 0.74f * r), new Vector2(-0.008f * r, 0.74f * r) };
            var tail = new[] { new Vector2(-0.03f * r, 0f), new Vector2(-0.055f * r, -0.24f * r), new Vector2(0.055f * r, -0.24f * r), new Vector2(0.03f * r, 0f) };
            var to = Vector3.forward * 0.015f * r;
            needle.AddExtrusion(pointer, Vector3.zero, to, Vector3.left, Vector3.up, Vector3.back, Vector3.forward);
            needle.AddExtrusion(tail, Vector3.zero, to, Vector3.left, Vector3.up, Vector3.back, Vector3.forward);
            needle.Attach($"{name}_Needle", pivot, SurfaceMaterial.BlackHousing);

            var gauge = pivot.gameObject.AddComponent<AnalogGauge>();
            // Seen from the front a positive turn about Z goes clockwise: the lowest value stands at the lower left.
            var serialized = new SerializedObject(gauge);
            serialized.FindProperty("minAngle").floatValue = -135f;
            serialized.FindProperty("maxAngle").floatValue = 135f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            gauge.Configure(pivot, string.Empty, 0.25f);
            return gauge;
        }
    }
}
