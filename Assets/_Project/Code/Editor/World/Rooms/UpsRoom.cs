using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Editor
{
    /// <summary>The UPS and battery room: the UPS cabinets, the battery racks and the DC cabling between them.</summary>
    public static partial class Rooms
    {
        [Template(RoomType.UpsRoom)]
        private static RoomTemplate UpsRoomTemplate(RoomType type) => new RoomTemplate
        {
            Structure = AddSmallRoomWalls,
            Dress = (dressing, cameras, layout) => DressUpsRoom(dressing, cameras),
        };

        /// <summary>
        /// UPS and battery room, 6 x 6 m: three UPS cabinets side by side against the back wall, two battery racks along each side wall,
        /// a cable tray above each row of racks with the DC cables up to it, a ventilation unit on the east wall and the warning signs.
        /// </summary>
        private static void DressUpsRoom(Transform dressing, Transform cameras)
        {
            var plant = ModelUtility.CreateGroup("Plant", dressing);
            var power = ModelUtility.CreateGroup("Power", dressing);
            var details = ModelUtility.CreateGroup("Details", dressing);
            var air = ModelUtility.CreateGroup("Ventilation", dressing);
            var ceiling = ModelUtility.CreateGroup("Ceiling", dressing);
            float back = RoomContract.SmallRoomBackWall;

            foreach (float x in new[] { -0.62f, 0f, 0.62f }) Put(Prop.UpsCabinet, plant, x, 0f, back - 0.43f, 180f, $"UpsCabinet_{x:0.0}");

            const float rackHalfDepth = 0.275f;
            const float trayBottom = 2.3f;
            const float trayWidth = 0.3f;
            var rackRows = new[] { -1.7f, -3.0f };
            foreach (int side in new[] { -1, 1 })
            {
                string wall = side < 0 ? "W" : "E";
                float x = side * (Side - rackHalfDepth - 0.01f);
                foreach (float z in rackRows)
                {
                    Put(Prop.BatteryRack, plant, x, 0f, z, side < 0 ? 90f : 270f, $"BatteryRack_{wall}_{z:0.0}");
                    // The DC cables of a rack, up from its top to the tray.
                    foreach (float off in new[] { -0.06f, 0.06f })
                    {
                        PipePath($"DcCable_{wall}_{z:0.0}_{off:0.00}", power, new[]
                        {
                            new Vector3(x + off, Props.BatteryRackHeight, z + off), new Vector3(x + off, trayBottom + 0.02f, z + off),
                        }, 0.014f, off < 0f ? SurfaceMaterial.SafetyRed : SurfaceMaterial.PowerCable);
                    }
                }
                InfrastructureModels.CableTray(power, $"Tray_{wall}", new Vector3(x, 0f, -3.65f), new Vector3(x, 0f, back), trayWidth, trayBottom,
                    SurfaceMaterial.PowerCable, new[] { -3.5f, -2.35f, -0.9f }, Ceiling);
            }

            Put(Prop.VentUnit, air, Side, 2.4f, -4.45f, 270f, "VentUnit");
            Put(Prop.SignHighVoltage, details, -Side, 1.7f, -4.35f, 90f, "Sign_Voltage");
            Put(Prop.SignBattery, details, -Side, 1.7f, -4.85f, 90f, "Sign_Battery");

            TechnicalCeiling(ceiling, air);
            SmallRoomBasics(dressing, cameras, TechnicalDetector);
        }
    }
}
