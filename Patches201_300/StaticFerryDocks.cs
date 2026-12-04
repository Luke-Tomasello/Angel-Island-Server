/***************************************************************************
 *
 *                         StaticFerryDocks
 *
 *  One-time placement data + helper for PatchV281.
 *
 *  Two Yew-crossing ferry boats were historically real staff-owned BaseBoats,
 *  which world cleanup ([prelaunch etc.) kept trying to delete, so those routines
 *  had to be special-cased to spare them. We replace them with decorative STATIC
 *  boats (a fixed collection of ship tiles), which cleanup never touches.
 *
 *  The tile lists below were captured live with the FerryBoatBuilder harness
 *  (Shard.Tests/Harnesses/FerryBoatBuilder): the hull comes from the small-boat
 *  multi for the facing, with the covered hull cell under the gang plank removed
 *  so the plank is walkable. Each entry is (itemID, x, y, z), in absolute world
 *  coordinates; both boats are placed on Felucca AND Trammel at the same spot.
 *
 *  At each dock the patch first deletes the old staff-owned real BaseBoat if one is
 *  present (Felucca has them; Trammel does not), then places the static tiles.
 *
 *  Placement is idempotent: Patcher.AddStatic skips a tile already present at that
 *  cell, and the boat delete only ever matches a real BaseBoat (never our statics),
 *  so PatchV281 is rerun-safe.
 *
 *  CHANGELOG
 *  11/29/2026, Adam
 *      Initial checkin.
 *
 ***************************************************************************/

using Server;
using Server.Items;
using Server.Multis;
using static Server.Patcher;

namespace Patches201_300
{
    internal static class StaticFerryDocks
    {
        // each boat's anchor cell (the deck center / old boat's mast), used to find and
        //  delete the old staff-owned real BaseBoat before placing the static one
        private static readonly Point2D Anchor1 = new Point2D(432, 1225);
        private static readonly Point2D Anchor2 = new Point2D(479, 1222);

        // Boat 1: south-facing, west gang plank (0x3ED5), anchor (432,1225,0)
        private static readonly (int Id, int X, int Y, int Z)[] Boat1 =
        {
            (0x3EE2, 432, 1225, 0),
            (0x3E4B, 432, 1221, 0),
            (0x3EB9, 432, 1229, 0),
            (0x3EB2, 434, 1225, 0),
            (0x3EAC, 433, 1225, 0),
            (0x3EAC, 433, 1224, 0),
            (0x3EAC, 433, 1226, 0),
            (0x3EAC, 432, 1226, 0),
            (0x3EAC, 432, 1224, 0),
            (0x3EE1, 431, 1226, 0),
            (0x3EA1, 431, 1224, 0),
            (0x3EA1, 431, 1225, 0),
            (0x3EA1, 431, 1226, 0),
            (0x3EB1, 430, 1226, 0),
            (0x3EB1, 430, 1224, 0),
            (0x3EA0, 433, 1223, 0),
            (0x3E9F, 431, 1223, 0),
            (0x3EAC, 432, 1223, 0),
            (0x3EE3, 434, 1225, 0),
            (0x3EE6, 434, 1224, 0),
            (0x3EB2, 434, 1226, 0),
            (0x3EA6, 433, 1227, 0),
            (0x3EAC, 432, 1227, 0),
            (0x3EA5, 431, 1227, 0),
            (0x3EAD, 432, 1222, 0),
            (0x3E9D, 431, 1222, 0),
            (0x3E9E, 433, 1222, 0),
            (0x3EE0, 430, 1227, 0),
            (0x3EA8, 433, 1228, 0),
            (0x3EA7, 431, 1228, 0),
            (0x3EAC, 432, 1228, 0),
            (0x3EB6, 431, 1229, 0),
            (0x3EB5, 433, 1229, 0),
            (0x3E9B, 431, 1221, 0),
            (0x3E9C, 433, 1221, 0),
            (0x3EB4, 432, 1230, 0),
            (0x3EC4, 432, 1220, 0),
            (0x3ED5, 430, 1225, 0),   // gang plank (west)
        };

        // Boat 2: north-facing, east gang plank (0x3ED4), anchor (479,1222,-5)
        private static readonly (int Id, int X, int Y, int Z)[] Boat2 =
        {
            (0x3EDD, 479, 1222, -5),
            (0x3E4E, 480, 1226, -5),
            (0x3EAE, 479, 1218, -5),
            (0x3EB1, 477, 1222, -5),
            (0x3EAC, 479, 1220, -5),
            (0x3E9E, 480, 1219, -5),
            (0x3EAD, 479, 1219, -5),
            (0x3E9D, 478, 1219, -5),
            (0x3EAC, 480, 1221, -5),
            (0x3EA1, 478, 1221, -5),
            (0x3EA0, 480, 1220, -5),
            (0x3E9F, 478, 1220, -5),
            (0x3EAC, 479, 1221, -5),
            (0x3EA1, 478, 1222, -5),
            (0x3EAC, 480, 1222, -5),
            (0x3E9C, 480, 1218, -5),
            (0x3E9B, 478, 1218, -5),
            (0x3EE4, 481, 1221, -5),
            (0x3EB1, 477, 1221, -5),
            (0x3E9A, 479, 1217, -5),
            (0x3EDC, 478, 1223, -5),
            (0x3EA1, 478, 1223, -5),
            (0x3EAC, 479, 1223, -5),
            (0x3EAC, 480, 1223, -5),
            (0x3EA5, 478, 1224, -5),
            (0x3EAC, 479, 1224, -5),
            (0x3EA6, 480, 1224, -5),
            (0x3EB2, 481, 1223, -5),
            (0x3EB1, 477, 1223, -5),
            (0x3ECE, 477, 1224, -5),
            (0x3EA7, 478, 1225, -5),
            (0x3EAC, 479, 1225, -5),
            (0x3EA8, 480, 1225, -5),
            (0x3EB6, 478, 1226, -5),
            (0x3EAA, 479, 1226, -5),
            (0x3EBC, 479, 1227, -5),
            (0x3ED4, 481, 1222, -5),   // gang plank (east)
        };

        private static readonly Map[] Facets = { Map.Felucca, Map.Trammel };

        // place both boats on both facets, first deleting the old staff-owned real BaseBoat
        //  at each dock if one is present; returns the number of objects touched
        public static int Place()
        {
            int n = 0;
            foreach (((int Id, int X, int Y, int Z)[] boat, Point2D anchor) in
                     new[] { (Boat1, Anchor1), (Boat2, Anchor2) })
                foreach (Map map in Facets)
                {
                    n += RemoveOldBoat(anchor, map);        // "if it exists" -- Felucca has them, Trammel doesn't
                    foreach ((int Id, int X, int Y, int Z) t in boat)
                        if (AddStatic(t.Id, new Point3D(t.X, t.Y, t.Z), map) != null)
                            n++;
                }

            n += TuneTeleporters();
            return n;
        }

        // adjust the existing "cross" teleporters for the new static boat 1. These are fixed
        //  decoration serials (stable across shards, as other patches assume, e.g. PatchV207);
        //  guarded so a shard that lacks them is simply skipped. Rerun-safe (idempotent sets).
        private static int TuneTeleporters()
        {
            int n = 0;

            // boarding teleporter onto static boat 1
            if (World.FindItem(0x4000D70A) is Teleporter t1 && !t1.Deleted)
            {
                t1.MoveToWorld(new Point3D(432, 1227, 3), t1.Map);
                n++;
            }

            // far-dock teleporter now lands the player on static boat 1
            if (World.FindItem(0x4000D76B) is Teleporter t2 && !t2.Deleted)
            {
                t2.PointDest = new Point3D(432, 1227, 3);
                n++;
            }

            return n;
        }

        // delete the old staff-owned real boat whose footprint covers this dock, if any.
        //  Only ever matches a BaseBoat (a multi) -- never the static tiles we place, so
        //  this is rerun-safe: once the real boat is gone, later runs find nothing here.
        private static int RemoveOldBoat(Point2D anchor, Map map)
        {
            BaseBoat boat = BaseBoat.FindBoatAt(anchor, map);
            if (boat != null && !boat.Deleted)
            {
                boat.Delete();      // removes the hull, tillerman, planks and hold with it
                return 1;
            }
            return 0;
        }
    }
}
