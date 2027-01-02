using ColdShutdown.Runtime;
using UnityEditor;
using UnityEngine;
using static ColdShutdown.Editor.MeshBuilder;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        // The patch field takes the units PatchFirstSlot to PatchLastSlot (whole pairs of panels), with two rows of five jumpers.
        private const int PatchFirstSlot = 20;
        private const int PatchLastSlot = 31;
        private const int PatchColumns = 5;
        private const float PatchColumnPitch = 0.085f;

        /// <summary>
        /// The cross-connect cabinet the player can work in (FXC-1): like <see cref="Prop.CrossConnectCabinet"/>, but its glass door swings on a
        /// hinge (<see cref="CabinetDoor"/>, F) and in the middle of the frame a patch field holds ten jumpers in two rows, 1-5 above 6-10, left to
        /// right. Each jumper is a yellow loop between two duplex adapters with an amber link LED over it and a box collider of its own
        /// (<see cref="PatchCabinet"/> on the root). The colliders of the cabinet leave the front open, so the view reaches the field with the
        /// door open.
        /// </summary>
        [Model(Prop.CrossConnectCabinetPatch)]
        private static void BuildCrossConnectCabinetPatch(Transform root)
        {
            var p = new RackParts();
            BuildCrossConnectBody(p, PatchFirstSlot, PatchLastSlot);

            const float front = FibrePanelFront;
            float fieldBottom = FibreSlotY(PatchFirstSlot);
            float fieldTop = FibreSlotY(PatchLastSlot + 1);
            p.Box(SurfaceMaterial.ServerBlack, -0.2413f, fieldBottom, 0.215f, 0.2413f, fieldTop, front);

            var jumpers = new PatchCabinet.Jumper[PatchColumns * 2];
            for (int i = 0; i < jumpers.Length; i++)
            {
                // The viewer's left is +X: numbers run from there.
                float x = (PatchColumns / 2 - i % PatchColumns) * PatchColumnPitch;
                float y = i < PatchColumns ? 1.42f : 1.17f;
                jumpers[i] = BuildJumper(root, p, i + 1, x, y);
            }

            p.Attach("Frame", root);
            var labels = new MeshBuilder();
            AddLabel(labels, new Vector3(0f, MeetRackHeight - 0.02f, MeetRackDepth / 2f), Vector3.left, Vector3.up, 0.14f, 0.035f, MeetLabel.CrossConnect);
            labels.Attach("Labels", root, SurfaceMaterial.MeetLabels);

            var door = BuildPatchDoor(root);

            // The back of the cabinet up to just behind the panels, the posts, and the strips below and above the door: the front stays open.
            const float half = MeetRackWidth / 2f;
            const float d = MeetRackDepth / 2f;
            const float backFront = 0.2f;
            AddBoxCollider(root, new Vector3(0f, MeetRackHeight / 2f, (-d - 0.01f + backFront) / 2f), new Vector3(MeetRackWidth, MeetRackHeight, backFront + d + 0.01f));
            foreach (int side in new[] { -1, 1 })
            {
                AddBoxCollider(root, new Vector3(side * (half - 0.015f), MeetRackHeight / 2f, (backFront + d + 0.01f) / 2f), new Vector3(0.03f, MeetRackHeight, d + 0.01f - backFront));
            }
            AddBoxCollider(root, new Vector3(0f, 0.037f, (backFront + d + 0.01f) / 2f), new Vector3(MeetRackWidth - 0.06f, 0.074f, d + 0.01f - backFront));
            AddBoxCollider(root, new Vector3(0f, 2.173f, (backFront + d + 0.01f) / 2f), new Vector3(MeetRackWidth - 0.06f, 0.054f, d + 0.01f - backFront));

            root.gameObject.AddComponent<PatchCabinet>().Assemble(door, jumpers, Surfaces.Get(SurfaceMaterial.LedAmber), Surfaces.Get(SurfaceMaterial.ServerVoid));
        }

        // One jumper of the field: its two adapters (part of the frame), the loop that comes out when it is pulled, its LED, its collider and
        // the place its number is written.
        private static PatchCabinet.Jumper BuildJumper(Transform root, RackParts p, int number, float x, float y)
        {
            const float front = FibrePanelFront;
            const float zFace = front + 0.0055f;
            const float reach = 0.05f;
            var group = ModelUtility.CreateGroup($"Jumper_{number}", root);
            var cord = ModelUtility.CreateGroup($"Jumper_{number}_Cord", group);

            var plugs = new MeshBuilder();
            var loop = new MeshBuilder();
            foreach (int end in new[] { -1, 1 })
            {
                float yc = y + end * reach;
                AddAdapter(p, x, yc, front);
                AddAdapterInside(p, x, yc, front);
                plugs.AddBox(new Vector3(x - 0.009f, yc - 0.005f, zFace), new Vector3(x + 0.009f, yc + 0.005f, zFace + 0.016f));
            }
            loop.AddTube(new[]
            {
                new Vector3(x, y + reach, zFace + 0.016f), new Vector3(x, y + reach - 0.004f, zFace + 0.03f), new Vector3(x, y + 0.025f, zFace + 0.04f),
                new Vector3(x, y, zFace + 0.042f), new Vector3(x, y - 0.025f, zFace + 0.04f), new Vector3(x, y - reach + 0.004f, zFace + 0.03f),
                new Vector3(x, y - reach, zFace + 0.016f),
            }, 0.005f, 8, Vector3.zero, Quaternion.identity);
            plugs.Attach($"Jumper_{number}_Plugs", cord, SurfaceMaterial.DetectorWhite);
            loop.Attach($"Jumper_{number}_Loop", cord, SurfaceMaterial.SafetyYellow);

            var lamp = new MeshBuilder();
            lamp.AddBox(new Vector3(x - 0.015f, y + 0.074f, front), new Vector3(x + 0.015f, y + 0.096f, front + 0.009f));
            var led = lamp.Attach($"Jumper_{number}_Led", group, SurfaceMaterial.ServerVoid);

            var label = ModelUtility.CreateGroup($"Jumper_{number}_Label", group);
            label.localPosition = new Vector3(x, y - 0.085f, front + 0.002f);

            var hit = group.gameObject.AddComponent<BoxCollider>();
            hit.center = new Vector3(x, y, front + 0.03f);
            hit.size = new Vector3(0.06f, 0.125f, 0.05f);

            return new PatchCabinet.Jumper { root = group, cord = cord, led = led.GetComponent<Renderer>(), hit = hit, label = label };
        }

        // The glass door on its hinge, at the viewer's right (-X), with the lever lock on the left.
        private static CabinetDoor BuildPatchDoor(Transform root)
        {
            const float face = MeetRackDepth / 2f;
            const float leafX = 0.367f;
            const float leafY0 = 0.078f;
            const float leafY1 = 2.142f;
            const float paneX0 = -0.327f;
            const float paneX1 = 0.300f;
            const float leafBack = face - 0.020f;
            const float leafFront = face - 0.005f;

            var hinge = ModelUtility.CreateGroup("DoorHinge", root);
            hinge.localPosition = new Vector3(-leafX, 0f, leafFront);
            var shift = -hinge.localPosition;

            var leaf = new MeshBuilder();
            var black = new MeshBuilder();
            var chrome = new MeshBuilder();
            var glass = new MeshBuilder();
            AddDoorStiles(leaf, -leafX, leafX, leafY0, leafY1, paneX0, paneX1, leafBack, leafFront, 0.006f);
            leaf.AddBox(new Vector3(paneX0, leafY0, leafBack), new Vector3(paneX1, 0.12f, leafFront));
            leaf.AddBox(new Vector3(paneX0, 2.10f, leafBack), new Vector3(paneX1, leafY1, leafFront));
            glass.AddBox(new Vector3(paneX0, 0.12f, face - 0.0125f), new Vector3(paneX1, 2.10f, face - 0.0105f));
            AddLeverLock(black, chrome, (paneX1 + leafX) / 2f, (leafY0 + leafY1) / 2f, 0.8f, leafFront);

            foreach (var (builder, name, surface) in new[]
            {
                (leaf, "Door_Leaf", SurfaceMaterial.RackDoor), (black, "Door_Lock", SurfaceMaterial.BlackHousing),
                (chrome, "Door_Lever", SurfaceMaterial.Chrome), (glass, "Door_Glass", SurfaceMaterial.ClearGlass),
            })
            {
                // Authored in the cabinet's space, moved onto the hinge.
                var moved = new MeshBuilder();
                moved.Append(builder, shift, Quaternion.identity);
                moved.Attach(name, hinge, surface);
            }

            AddBoxCollider(hinge, new Vector3(leafX, (leafY0 + leafY1) / 2f, -0.008f), new Vector3(2f * leafX, leafY1 - leafY0, 0.016f));
            var door = hinge.gameObject.AddComponent<CabinetDoor>();
            var serialized = new SerializedObject(door);
            serialized.FindProperty("hinge").objectReferenceValue = hinge;
            serialized.FindProperty("ajarAngle").floatValue = 0f;
            serialized.FindProperty("openAngle").floatValue = 110f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return door;
        }
    }
}
