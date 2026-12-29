using System.Collections.Generic;
using ColdShutdown.Core;
using ColdShutdown.Runtime;
using UnityEditor;
using UnityEngine;
using static ColdShutdown.Editor.MeshBuilder;

namespace ColdShutdown.Editor
{
    public static partial class Props
    {
        // The breaker compartments, bottom to top: each SwitchgearRowHeight high, SwitchgearRowPitch apart, from SwitchgearRowBottom.
        private const float SwitchgearRowBottom = 0.30f;
        private const float SwitchgearRowHeight = 0.40f;
        private const float SwitchgearRowPitch = 0.42f;
        private const float SwitchgearHalfOpening = 0.36f;

        // Where the clamp goes round a compartment's cable (height above its floor, depth), and the slope of that piece of cable.
        private const float ClampHeight = 0.21f;
        private const float ClampDepth = 0.215f;
        private const float ClampSlopeDegrees = 25f;

        /// <summary>
        /// Low-voltage switchgear section 0.8 x 2.2 x 0.6 m: a sheet-steel cabinet on a plinth with three breaker compartments and an
        /// instrument door above them. Each compartment has a hinged door (louvre, rotary breaker handle, pilot lamps, lever lock;
        /// <see cref="BreakerDoor"/>, shut until F opens it) and behind it a moulded-case breaker with its busbar stubs and one outgoing
        /// cable, with a tag, that runs forward, sideways and down. The instrument door carries the sheet for the wiring diagram. The
        /// numbers and the diagram are written by the run (<see cref="SwitchgearCabinet"/>): both sections are this one prop. The
        /// colliders are the cabinet's walls and shelves, so the view reaches into an open compartment. The front faces +Z.
        /// </summary>
        [Model(Prop.Switchgear)]
        private static void BuildSwitchgear(Transform root)
        {
            const float width = 0.8f;
            const float height = 2.2f;
            const float depth = 0.6f;
            const float skin = 0.03f;
            const float back = 0.02f;            // the back wall of the compartments
            const float instrumentBottom = 1.56f;
            const float instrumentTop = 2.16f;
            float front = depth / 2f;
            float core = front - skin;
            float half = SwitchgearHalfOpening;

            var grey = new MeshBuilder();
            var black = new MeshBuilder();
            var joint = new MeshBuilder();
            var chrome = new MeshBuilder();
            var slats = new MeshBuilder();
            var dark = new MeshBuilder();
            var duct = new MeshBuilder();
            var plates = new MeshBuilder();
            var paper = new MeshBuilder();

            black.AddRoundedBlock(Vector3.zero, width - 0.04f, depth - 0.04f, 0.015f, 0.1f, 0.005f);
            // The solid back half, the two sides and the floors between the compartments.
            grey.AddExtrusion(RoundedRectLoop(-width / 2f, width / 2f, -depth / 2f, back, new[] { 0.015f, 0.015f, 0f, 0f }, 3), new Vector3(0f, 0.1f, 0f), new Vector3(0f, height, 0f),
                Vector3.right, Vector3.forward, Vector3.down, Vector3.up);
            grey.AddBox(new Vector3(-width / 2f, 0.1f, back), new Vector3(-half, height, core));
            grey.AddBox(new Vector3(half, 0.1f, back), new Vector3(width / 2f, height, core));
            float lastTop = SwitchgearRowBottom + 2f * SwitchgearRowPitch + SwitchgearRowHeight;
            grey.AddBox(new Vector3(-half, 0.1f, back), new Vector3(half, SwitchgearRowBottom, core));
            for (int i = 0; i < 2; i++)
            {
                float top = SwitchgearRowBottom + i * SwitchgearRowPitch + SwitchgearRowHeight;
                grey.AddBox(new Vector3(-half, top, back), new Vector3(half, top + SwitchgearRowPitch - SwitchgearRowHeight, core));
            }
            grey.AddBox(new Vector3(-half, lastTop, back), new Vector3(half, height, core));

            var holes = new List<Vector4>();
            for (int i = 0; i < 3; i++)
            {
                float y0 = SwitchgearRowBottom + i * SwitchgearRowPitch;
                holes.Add(new Vector4(-half, y0, half, y0 + SwitchgearRowHeight));
            }
            AddSkin(grey, -width / 2f, width / 2f, 0.1f, height, core, front, holes);
            AddDoorJoint(joint, -half, half, instrumentBottom, instrumentTop, front);
            for (int i = 0; i < 3; i++)
            {
                float y0 = SwitchgearRowBottom + i * SwitchgearRowPitch;
                foreach (float hy in new[] { y0 + 0.05f, y0 + SwitchgearRowHeight - 0.05f })
                {
                    chrome.AddLathe(new[] { P(0.008f, 0f, true), P(0.008f, 0.06f, true), P(0.0001f, 0.06f, true) }, 12, true,
                        new Vector3(-half - 0.01f, hy - 0.03f, front + 0.002f), Quaternion.identity);
                }
            }

            // The instrument door: the sheet of the wiring diagram, held by four screws.
            var sheetSize = new Vector2(0.66f, 0.52f);
            var sheetCentre = new Vector3(0f, (instrumentBottom + instrumentTop) / 2f, front + 0.0025f);
            paper.AddBox(new Vector3(-sheetSize.x / 2f, sheetCentre.y - sheetSize.y / 2f, front),
                new Vector3(sheetSize.x / 2f, sheetCentre.y + sheetSize.y / 2f, front + 0.002f));
            foreach (int sx in new[] { -1, 1 })
            {
                foreach (int sy in new[] { -1, 1 })
                {
                    chrome.AddLathe(new[] { P(0.007f, 0f, true), P(0.007f, 0.004f, true), P(0.0001f, 0.005f, true) }, 8, false,
                        new Vector3(sx * (sheetSize.x / 2f + 0.014f), sheetCentre.y + sy * (sheetSize.y / 2f - 0.02f), front), Quaternion.Euler(90f, 0f, 0f));
                }
            }
            AddDuct(duct, -0.15f, 0.15f, -0.2f, 0.05f, height, RoomContract.CeilingHeight);

            grey.Attach("Cabinet", root, SurfaceMaterial.ElectricGrey);
            black.Attach("Plinth", root, SurfaceMaterial.BlackHousing);
            joint.Attach("Joints", root, SurfaceMaterial.BlackHousing);
            chrome.Attach("Hardware", root, SurfaceMaterial.Chrome);
            paper.Attach("DiagramPaper", root, SurfaceMaterial.SignFace);
            duct.Attach("BusbarDuct", root, SurfaceMaterial.Trunking);

            var sheet = ModelUtility.CreateGroup("DiagramSheet", root);
            sheet.localPosition = sheetCentre;

            // Top to bottom, as the breakers are numbered.
            var compartments = new SwitchgearCabinet.Compartment[3];
            for (int i = 0; i < 3; i++)
            {
                float y0 = SwitchgearRowBottom + (2 - i) * SwitchgearRowPitch;
                compartments[i] = BuildCompartment(root, $"C{i + 1}", y0, front, back);
            }

            // The walls and floors, never the openings; the instrument door's part stands a little proud.
            AddBoxCollider(root, new Vector3(0f, height / 2f, (-depth / 2f + back) / 2f), new Vector3(width, height, back + depth / 2f));
            foreach (int side in new[] { -1, 1 })
            {
                AddBoxCollider(root, new Vector3(side * (half + width / 2f) / 2f, height / 2f, (back + front) / 2f), new Vector3(width / 2f - half, height, front - back));
            }
            AddBoxCollider(root, new Vector3(0f, SwitchgearRowBottom / 2f, (back + front) / 2f), new Vector3(2f * half, SwitchgearRowBottom, front - back));
            for (int i = 0; i < 2; i++)
            {
                float top = SwitchgearRowBottom + i * SwitchgearRowPitch + SwitchgearRowHeight;
                float gap = SwitchgearRowPitch - SwitchgearRowHeight;
                AddBoxCollider(root, new Vector3(0f, top + gap / 2f, (back + front) / 2f), new Vector3(2f * half, gap, front - back));
            }
            AddBoxCollider(root, new Vector3(0f, (lastTop + height) / 2f, (back + front) / 2f), new Vector3(2f * half, height - lastTop, front - back));

            var cabinet = root.gameObject.AddComponent<SwitchgearCabinet>();
            cabinet.Assemble(compartments, sheet, sheetSize);
        }

        // One compartment: what is behind the door, the cable's collider and tag, and the door on its hinge. Part names carry its name.
        private static SwitchgearCabinet.Compartment BuildCompartment(Transform root, string name, float y0, float front, float back)
        {
            float half = SwitchgearHalfOpening;
            float top = y0 + SwitchgearRowHeight;
            var inside = ModelUtility.CreateGroup(name, root);

            var mount = new MeshBuilder();
            var breaker = new MeshBuilder();
            var face = new MeshBuilder();
            var lever = new MeshBuilder();
            var copper = new MeshBuilder();
            var cable = new MeshBuilder();
            var gland = new MeshBuilder();
            var tag = new MeshBuilder();

            mount.AddBox(new Vector3(-half, y0, back), new Vector3(half, top, back + 0.004f));
            // The breaker high in the compartment, its copper stubs going up into the busbar space.
            float breakerBottom = y0 + 0.28f;
            breaker.AddBox(new Vector3(-0.1f, breakerBottom, back), new Vector3(0.1f, y0 + 0.37f, 0.11f));
            face.AddBox(new Vector3(-0.075f, breakerBottom + 0.015f, 0.11f), new Vector3(0.075f, y0 + 0.355f, 0.116f));
            lever.AddBox(new Vector3(-0.012f, breakerBottom + 0.035f, 0.116f), new Vector3(0.012f, breakerBottom + 0.065f, 0.14f));
            foreach (float x in new[] { -0.06f, 0f, 0.06f })
            {
                copper.AddBox(new Vector3(x - 0.012f, y0 + 0.37f, 0.05f), new Vector3(x + 0.012f, top, 0.062f));
            }

            // The outgoing cable: out of the breaker, forward and up through the clamping piece, sideways past the tag and down.
            var along = Quaternion.Euler(-ClampSlopeDegrees, 0f, 0f) * Vector3.forward;
            var clampCentre = new Vector3(0f, y0 + ClampHeight, ClampDepth);
            var path = new[]
            {
                new Vector3(0f, breakerBottom, 0.07f), new Vector3(0f, y0 + 0.21f, 0.09f), new Vector3(0f, clampCentre.y - 0.035f, 0.13f),
                clampCentre - along * 0.04f, clampCentre, clampCentre + along * 0.04f,
                new Vector3(-0.05f, y0 + 0.232f, 0.262f), new Vector3(-0.14f, y0 + 0.205f, 0.245f), new Vector3(-0.205f, y0 + 0.15f, 0.21f),
                new Vector3(-0.215f, y0 + 0.01f, 0.2f),
            };
            cable.AddTube(path, 0.015f, 12, Vector3.zero, Quaternion.identity);
            gland.AddLathe(new[] { P(0.028f, 0f, true), P(0.028f, 0.018f, true), P(0.016f, 0.022f, true) }, 16, true, new Vector3(-0.215f, y0, 0.2f), Quaternion.identity);
            // The tag hangs from the cable where it turns aside, tipped up towards the eyes of whoever stands in front.
            var hang = ModelUtility.CreateGroup($"{name}_TagHang", inside);
            hang.localPosition = new Vector3(-0.135f, y0 + 0.155f, 0.265f);
            hang.localRotation = Quaternion.Euler(-35f, 0f, 0f);
            tag.AddBox(new Vector3(-0.032f, -0.027f, -0.004f), new Vector3(0.032f, 0.027f, 0f));
            tag.AddBox(new Vector3(-0.003f, 0.027f, -0.004f), new Vector3(0.003f, 0.048f, -0.002f));

            mount.Attach($"{name}_Mount", inside, SurfaceMaterial.GalvanisedSteel);
            breaker.Attach($"{name}_Breaker", inside, SurfaceMaterial.BlackHousing);
            face.Attach($"{name}_BreakerFace", inside, SurfaceMaterial.KeyboardKey);
            lever.Attach($"{name}_BreakerLever", inside, SurfaceMaterial.BlackHousing);
            copper.Attach($"{name}_Busbars", inside, SurfaceMaterial.CopperTrim);
            cable.Attach($"{name}_Cable", inside, SurfaceMaterial.PowerCable);
            gland.Attach($"{name}_Gland", inside, SurfaceMaterial.BlackHousing);
            tag.Attach($"{name}_Tag", hang, SurfaceMaterial.SignFace);

            var tagText = ModelUtility.CreateGroup($"{name}_TagText", hang);
            tagText.localPosition = new Vector3(0f, 0f, 0.001f);

            // What the view ray hits to clamp it: round the clamping piece, a little generous.
            var grab = ModelUtility.CreateGroup($"{name}_Clamp", inside);
            grab.localPosition = clampCentre;
            grab.localRotation = Quaternion.LookRotation(along, Vector3.up);
            var cableCollider = grab.gameObject.AddComponent<BoxCollider>();
            cableCollider.size = new Vector3(0.11f, 0.1f, 0.09f);

            // The door, hinged on the viewer's right (-X when looking at the front), the lock on the left.
            var hinge = ModelUtility.CreateGroup($"{name}_DoorHinge", inside);
            hinge.localPosition = new Vector3(-half, 0f, front);
            float leaf = 2f * half;
            var panel = new MeshBuilder();
            var gap = new MeshBuilder();
            var black = new MeshBuilder();
            var knob = new MeshBuilder();
            var mark = new MeshBuilder();
            var metal = new MeshBuilder();
            var louvre = new MeshBuilder();
            var shade = new MeshBuilder();
            var on = new MeshBuilder();
            var off = new MeshBuilder();

            panel.AddBox(new Vector3(0.002f, y0 + 0.002f, -0.018f), new Vector3(leaf - 0.002f, top - 0.002f, 0f));
            AddDoorJoint(gap, 0f, leaf, y0, top, 0f);
            AddVent(louvre, shade, 0.16f, 0.56f, top - 0.07f, top - 0.02f, 0.0008f, 0.001f, 0.009f, 0.0165f);
            // The rotary breaker handle with its ON / OFF marks, and the two pilot lamps.
            float middle = y0 + 0.2f;
            float cx = leaf / 2f;
            black.AddBox(new Vector3(cx - 0.085f, middle - 0.085f, 0f), new Vector3(cx + 0.085f, middle + 0.075f, 0.012f));
            knob.AddLathe(new[] { P(0.045f, 0f, true), P(0.045f, 0.022f, true), P(0.04f, 0.028f), P(0.0001f, 0.028f, true) }, 28, true,
                new Vector3(cx, middle, 0.012f), Quaternion.Euler(90f, 0f, 0f));
            mark.AddBox(new Vector3(cx - 0.004f, middle, 0.04f), new Vector3(cx + 0.004f, middle + 0.038f, 0.0415f));
            on.AddBox(new Vector3(cx + 0.055f, middle + 0.045f, 0.012f), new Vector3(cx + 0.075f, middle + 0.058f, 0.015f));
            off.AddBox(new Vector3(cx - 0.075f, middle + 0.045f, 0.012f), new Vector3(cx - 0.055f, middle + 0.058f, 0.015f));
            AddLeverLock(black, metal, leaf - 0.045f, y0 + 0.17f, 0.6f, 0f);

            panel.Attach($"{name}_Door", hinge, SurfaceMaterial.ElectricGrey);
            gap.Attach($"{name}_DoorJoints", hinge, SurfaceMaterial.BlackHousing);
            black.Attach($"{name}_DoorBlack", hinge, SurfaceMaterial.BlackHousing);
            knob.Attach($"{name}_Knob", hinge, SurfaceMaterial.BlackHousing);
            mark.Attach($"{name}_KnobPointer", hinge, SurfaceMaterial.SignFace);
            metal.Attach($"{name}_DoorMetal", hinge, SurfaceMaterial.Chrome);
            louvre.Attach($"{name}_Vents", hinge, SurfaceMaterial.ElectricGrey);
            shade.Attach($"{name}_VentBacks", hinge, SurfaceMaterial.BlackHousing);
            on.Attach($"{name}_IndicatorOn", hinge, SurfaceMaterial.SafetyGreen);
            off.Attach($"{name}_IndicatorOff", hinge, SurfaceMaterial.LedRed);

            var plate = ModelUtility.CreateGroup($"{name}_NamePlate", hinge);
            plate.localPosition = new Vector3(cx - 0.22f, middle, 0.002f);

            AddBoxCollider(hinge, new Vector3(leaf / 2f, (y0 + top) / 2f, -0.009f), new Vector3(leaf, SwitchgearRowHeight, 0.018f));
            var door = hinge.gameObject.AddComponent<BreakerDoor>();
            var serialized = new SerializedObject(door);
            serialized.FindProperty("hinge").objectReferenceValue = hinge;
            serialized.FindProperty("ajarAngle").floatValue = 0f;
            serialized.FindProperty("openAngle").floatValue = 100f;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            return new SwitchgearCabinet.Compartment { door = door, cable = cableCollider, breakerPlate = plate, cableTag = tagText };
        }
    }
}
