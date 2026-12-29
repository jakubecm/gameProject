using ColdShutdown.Core;
using UnityEngine;

namespace ColdShutdown.Editor
{
    /// <summary>The workshop: the technician's workbench and locker, shelves of spare parts and the tool cage.</summary>
    public static partial class Rooms
    {
        [Template(RoomType.Workshop)]
        private static RoomTemplate WorkshopTemplate(RoomType type) => new RoomTemplate
        {
            Structure = WorkshopStructure,
            Dress = (dressing, cameras, layout) => DressWorkshop(dressing, cameras),
        };

        // The tool cage is logic (task B2 locks it and puts the tools in it), so it is part of the structure.
        private static void WorkshopStructure(Transform room)
        {
            AddSmallRoomWalls(room);
            var structure = room.Find(StructureName);
            const float cageHalfWidth = 0.55f;
            const float cageHalfDepth = 0.3f;
            Put(Prop.ToolCage, structure, Side - cageHalfWidth - 0.02f, 0f, RoomContract.SmallRoomBackWall - cageHalfDepth - 0.01f, 180f, "ToolCage");
        }

        /// <summary>
        /// Workshop, 6 x 6 m: the workbench against the back wall left of the middle with the tool board above it, a vise, a soldering
        /// station, wire spools and an implant charger on it; three shelves of spare parts and boxes along the west wall; on the east wall
        /// the technician's locker, open, with his dog's photo in it, and a wall calendar; the tool cage in the north-east corner
        /// (<see cref="WorkshopStructure"/>).
        /// </summary>
        private static void DressWorkshop(Transform dressing, Transform cameras)
        {
            var bench = ModelUtility.CreateGroup("Workbench", dressing);
            var storage = ModelUtility.CreateGroup("Storage", dressing);
            var personal = ModelUtility.CreateGroup("Personal", dressing);
            var air = ModelUtility.CreateGroup("Ventilation", dressing);
            var ceiling = ModelUtility.CreateGroup("Ceiling", dressing);
            float back = RoomContract.SmallRoomBackWall;

            const float benchX = -0.75f;
            const float benchZ = -0.36f;
            float top = Props.WorkbenchHeight;
            Put(Prop.Workbench, bench, benchX, 0f, benchZ, 180f, "Workbench");
            Put(Prop.Pegboard, bench, benchX, 1.55f, back, 180f, "Pegboard");
            // Left to right as one stands at the bench (that is west to east).
            Put(Prop.BenchVise, bench, benchX - 0.72f, top, benchZ - 0.14f, 180f, "Vise");
            Put(Prop.SolderingStation, bench, benchX - 0.3f, top, benchZ + 0.05f, 180f, "SolderingStation");
            Put(Prop.ImplantCharger, bench, benchX + 0.2f, top, benchZ - 0.08f, 180f, "ImplantCharger");
            Put(Prop.WireSpools, bench, benchX + 0.62f, top, benchZ + 0.12f, 180f, "WireSpools");

            const float shelfHalf = 0.2f;
            int index = 0;
            foreach (float z in new[] { -1.4f, -2.45f, -3.5f })
            {
                var at = new Vector3(-Side + shelfHalf, 0f, z);
                Put(Prop.Shelf, storage, at, 90f, $"Shelf_{++index}");
                var boards = Props.ShelfBoardTops;
                var turn = Quaternion.Euler(0f, 90f, 0f);
                for (int board = 0; board < boards.Length; board++)
                {
                    var on = at + Vector3.up * boards[board];
                    if ((board + index) % 2 == 0)
                    {
                        Put(Prop.SpareParts, storage, on, 90f, $"Parts_{index}_{board + 1}");
                        continue;
                    }
                    Put(board % 2 == 0 ? Prop.BoxCartonFlat : Prop.BoxLidFlat, storage, on + turn * new Vector3(-0.24f, 0f, 0f), 90f, $"Box_{index}_{board + 1}_A");
                    if (index % 2 == 1) Put(Prop.BoxLidCube, storage, on + turn * new Vector3(0.24f, 0f, 0f), 90f, $"Box_{index}_{board + 1}_B");
                }
            }

            const float lockerZ = -3.0f;
            Put(Prop.TechnicianLocker, personal, Side - 0.26f, 0f, lockerZ, 270f, "TechnicianLocker");
            Put(Prop.WallCalendar, personal, Side, 1.5f, -2.0f, 270f, "Calendar");

            TechnicalCeiling(ceiling, air);
            SmallRoomBasics(dressing, cameras, TechnicalDetector);
        }
    }
}
