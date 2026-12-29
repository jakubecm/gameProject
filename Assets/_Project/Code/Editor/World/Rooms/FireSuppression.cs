using System.Collections.Generic;
using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Editor
{
    /// <summary>Fire suppression control: the alarm and gas release panels and the inert-gas cylinders for the hall.</summary>
    public static partial class Rooms
    {
        [Template(RoomType.FireSuppression)]
        private static RoomTemplate FireSuppressionTemplate(RoomType type) => new RoomTemplate
        {
            Structure = FireSuppressionStructure,
            Dress = (dressing, cameras, layout) => DressFireSuppression(dressing, cameras),
        };

        // The two panels become interactive later (their buttons, lights and display are named parts), so they are structure.
        private static void FireSuppressionStructure(Transform room)
        {
            AddSmallRoomWalls(room);
            var structure = room.Find(StructureName);
            Put(Prop.FireAlarmPanel, structure, -Side, 1.4f, -1.9f, 90f, "FireAlarmPanel");
            // Its top edge is at the height of every hand-height fitting.
            Put(Prop.GasReleasePanel, structure, Side, Props.FittingTopHeight - 0.28f, -2.2f, 270f, "GasReleasePanel");
        }

        /// <summary>
        /// Fire suppression control, 6 x 6 m: the bank of inert-gas cylinders along the back wall with its manifold, the gas pipe leaving it
        /// through the ceiling and a keep-clear hatching in front; on the west wall the fire alarm panel and the printed plan of the hall, on
        /// the east wall the release panel; warning signs beside both.
        /// </summary>
        private static void DressFireSuppression(Transform dressing, Transform cameras)
        {
            var plant = ModelUtility.CreateGroup("Plant", dressing);
            var details = ModelUtility.CreateGroup("Details", dressing);
            var air = ModelUtility.CreateGroup("Ventilation", dressing);
            var markings = ModelUtility.CreateGroup("Markings", dressing);
            var ceiling = ModelUtility.CreateGroup("Ceiling", dressing);
            float back = RoomContract.SmallRoomBackWall;

            const float bankZ = -0.21f;
            Put(Prop.GasCylinderBank, plant, 0f, 0f, back + bankZ, 180f, "CylinderBank");
            // The bank is turned round, so its outlet end is on the west; the pipe goes up from there to the hall's gas lines.
            float outletX = -Props.ManifoldEnd;
            float outletZ = back + bankZ + 0.08f;
            PipePath("GasRiser", plant, new[]
            {
                new Vector3(outletX, Props.ManifoldHeight, outletZ), new Vector3(outletX - 0.22f, Props.ManifoldHeight, outletZ),
                new Vector3(outletX - 0.22f, Ceiling, outletZ),
            }, 0.03f, SurfaceMaterial.PipeGas);
            Hatching(markings, "KeepClear_Cylinders", -1.2f, back - 0.95f, 1.2f, back - 0.5f);

            Put(Prop.HallPlanPoster, details, -Side, 1.5f, -3.1f, 90f, "HallPlan");
            Put(Prop.SignInertGas, details, -Side, 2.15f, -1.9f, 90f, "Sign_Alarm");
            Put(Prop.SignInertGas, details, Side, 1.85f, -2.2f, 270f, "Sign_Release");

            TechnicalCeiling(ceiling, air);
            SmallRoomBasics(dressing, cameras, TechnicalDetector);
        }
    }
}
