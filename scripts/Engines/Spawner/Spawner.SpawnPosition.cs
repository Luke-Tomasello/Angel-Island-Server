/***************************************************************************
 *
 *   RunUO                   : May 1, 2002
 *   portions copyright      : (C) The RunUO Software Team
 *   email                   : info@runuo.com
 *
 *   Angel Island UO Shards  : March 25, 2004
 *   portions copyright      : (C) 2004-2026 Tomasello Software LLC.
 *   email                   : luke@tomasello.com
 *
 ***************************************************************************/

/***************************************************************************
 *
 *   This program is free software; you can redistribute it and/or modify
 *   it under the terms of the GNU General Public License as published by
 *   the Free Software Foundation; either version 2 of the License, or
 *   (at your option) any later version.
 *
 ***************************************************************************/

/* Scripts\Engines\Spawner\Spawner.SpawnPosition.cs
 * CHANGELOG:
 *   11/23/2026, Adam (spawn placement)
 *      Report rejected searches explicitly. Apply placement rules to near-player fallbacks, use the requested map,
 *      keep land spawns above water and check real boat decks. Use a per-search budget and sample one angle per draw.
 *   5/22/2026, Adam:
 *      - New Module checkin
 *  12/4/2023, Adam (mobiles getting stuck or spawning underwater)
 *      sometimes, the map lays water tiles over gullies/ditches in dungeons (lakes).
 *          Example (5228, 911, -45) / (5228, 911, -65) (Destard)
 *      For land-only mobiles, we avoid these completely. For water capable mobs, we exclude the land tiles under the water
 *  5/31/2023, Adam (ChangingDungeons)
 *      Add is changing dungeons rule. I.e., don't allow Shame spawn to end up in Wind
 *  3/27/23, Adam (RandomPointAdjust)
 *      Modify RandomPointAdjust (used in concentric spawners) to apply gravity to outer edge.
 *      Basically, we don't want a smooth distribution of objects from spawner to the edge (of the spawn radius.)
 *      We want to 'pull' some fraction of objects away from the spawner and distribute them in the outer two bands.
 *      See Also comments: RandomPointAdjust()
 *  10/11/21, Adam
 *      Add support for spawning on a boat
 *	4/20/08, Adam
 *		Make GetSpawnPosition() a public function
 */

using Server.Items;
using Server.Multis;
using System;
using System.Collections.Generic;
using System.Numerics;
using static Server.Utility;

namespace Server.Mobiles
{
    public partial class Spawner
    {
        protected virtual int SpawnPositionTries => SpawnPointTries;

        public virtual Point3D GetSpawnPosition(object o)
        {
            return TryGetSpawnPosition(o, out Point3D point) ? point : Location;
        }

        public virtual bool TryGetSpawnPosition(object? o, out Point3D point)
        {
            if (o is Mobile mobile && Utility.IsTownVendor(mobile))
            {
                point = Location;
                return true;
            }

            return TryGetSpawnPosition(Map, Location, m_HomeRange, m_SpawnerFlags, o, out point,
                ValidateSpawnPosition, SpawnPositionTries);
        }

        public virtual bool ValidateSpawnPosition(Point3D loc, Map map)
        {
            return true;
        }

        public delegate bool LocationValidator(Point3D loc, Map map);

        // Older callers choose to use the origin if the search finds nothing.
        public static Point3D GetSpawnPosition(Map map, Point3D location, int homeRange, SpawnFlags sflags, object? o, LocationValidator? validator = null)
        {
            return TryGetSpawnPosition(map, location, homeRange, sflags, o, out Point3D point, validator) ? point : location;
        }

        public static bool TryGetSpawnPosition(Map? map, Point3D location, int homeRange, SpawnFlags sflags, object? o,
            out Point3D position, LocationValidator? validator = null, int? maxAttempts = null)
        {
            position = default;
            if (map == null || map == Map.Internal || homeRange < 0 || homeRange > Math.Max(map.Width, map.Height) || !InMapBounds(map, location))
                return false;

            bool forceZ = (sflags & SpawnFlags.ForceZ) != 0;
            bool allowChangeZ = !forceZ && (sflags & SpawnFlags.AllowChangeZ) != 0;
            bool avoidPlayers = (sflags & SpawnFlags.AvoidPlayers) != 0;
            bool requireBoat = (sflags & SpawnFlags.Boat) != 0;
            bool clearPath = (sflags & SpawnFlags.ClearPath) != 0;
            bool noBlock = (sflags & SpawnFlags.NoBlock) != 0;
            Mobile? mobile = o as Mobile;
            bool canSwim = o == null || mobile?.CanSwim == true; // a terrain probe can use either surface
            bool canWalkLand = mobile?.CantWalkLand != true;
            Region? dungeon = null;
            foreach (Region region in Region.FindAll(location, map))
            {
                if (region.IsDungeonRules)
                {
                    dungeon = region;
                    break;
                }
            }

            int attempts = homeRange == 0 ? 1 : Math.Clamp(maxAttempts ?? SpawnPointTries, 1, MaxSpawnPointTries);
            HashSet<Point2D> sampled = new();
            List<Point3D> candidates = new();
            for (int attempt = 0; attempt < attempts; ++attempt)
            {
                Point2D cell = GetSpawnCell(location, homeRange, sflags);
                if (!InMapBounds(map, cell) || !sampled.Add(cell))
                    continue;

                BaseBoat? boat = requireBoat ? BaseBoat.FindBoatAt(cell, map) : null;
                if (requireBoat && boat == null)
                    continue;

                List<int> heights = GetSpawnHeights(map, cell, location.Z, forceZ, allowChangeZ, boat, canSwim,
                    out HashSet<int> waterHeights, out int waterLevel);
                foreach (int z in heights)
                {
                    Point3D point = new(cell.X, cell.Y, z);
                    bool standingInWater = waterHeights.Contains(z);
                    if ((standingInWater ? !canSwim : !canWalkLand || z < waterLevel) ||
                        (boat != null && (standingInWater || !boat.IsOnDeck(point))))
                        continue;

                    if (dungeon != null && !dungeon.Contains(point))
                        continue;
                    if (validator != null && !validator(point, map))
                        continue;

                    // Land spawns traditionally allow mobiles to share a tile; water spawns check occupancy.
                    bool fits = standingInWater ? Utility.CanSpawnWaterMobile(map, point)
                        : Utility.CanSpawnLandMobile(map, point, CanFitFlags.requireSurface);
                    if (fits)
                        candidates.Add(point);
                }
            }

            Utility.Shuffle(candidates);
            if (!forceZ && !allowChangeZ)
                candidates.Sort((a, b) => (b.Z == location.Z).CompareTo(a.Z == location.Z));

            bool MeetsPathRules(Point3D point) =>
                (!clearPath || CanReach(point, location, map, mobile)) &&
                (!noBlock || HasEscapeRoute(point, map, mobile));

            List<Point3D>? nearPlayers = avoidPlayers ? new() : null;
            foreach (Point3D point in candidates)
            {
                if (nearPlayers != null && Utility.NearPlayer(map, point, 15))
                {
                    nearPlayers.Add(point);
                    continue;
                }

                if (MeetsPathRules(point))
                {
                    position = point;
                    return true;
                }
            }

            // Relax only player proximity. Boat, fit, region, validator and path rules still apply.
            if (nearPlayers != null)
            {
                if ((sflags & SpawnFlags.SpawnFar) != 0)
                    nearPlayers.Sort((a, b) => Utility.GetDistanceToSqrt(location, b).CompareTo(Utility.GetDistanceToSqrt(location, a)));

                foreach (Point3D point in nearPlayers)
                {
                    if (MeetsPathRules(point))
                    {
                        position = point;
                        return true;
                    }
                }
            }

            SpawnPointFails++;
            return false;
        }

        private static bool InMapBounds(Map map, IPoint2D point) =>
            point.X >= 0 && point.X < map.Width && point.Y >= 0 && point.Y < map.Height;

        private static List<int> GetSpawnHeights(Map map, Point2D cell, int originZ, bool forceZ, bool allowChangeZ,
            BaseBoat? boat, bool canSwim, out HashSet<int> waterHeights, out int waterLevel)
        {
            var heights = new List<int> { originZ };
            var water = new HashSet<int>();
            int highestWater = int.MinValue;

            void AddHeight(int z)
            {
                if (!forceZ && !heights.Contains(z))
                    heights.Add(z);
            }

            void AddWater(int z)
            {
                water.Add(z);
                highestWater = Math.Max(highestWater, z);
                if (canSwim)
                    AddHeight(z);
            }

            LandTile land = map.Tiles.GetLandTile(cell.X, cell.Y);
            if (!forceZ)
                AddHeight(map.GetAverageZ(cell.X, cell.Y));
            if ((TileData.LandTable[land.ID & TileData.MaxLandValue].Flags & TileFlag.Wet) != 0)
                AddWater(land.Z);

            // Use the top of a walkable static or multi component as its standing height.
            foreach (StaticTile tile in map.Tiles.GetStaticTiles(cell.X, cell.Y, true))
            {
                ItemData data = TileData.ItemTable[tile.ID & TileData.MaxItemValue];
                if ((data.Flags & TileFlag.Wet) != 0)
                    AddWater(tile.Z);
                if ((allowChangeZ || boat != null) && data.Surface && !data.Impassable)
                    AddHeight(tile.Z + data.CalcHeight);
            }

            if (boat != null)
                AddHeight(boat.Z + 3); // the standing height used by BaseBoat.FindSpawnLocationOnDeck

            if (allowChangeZ)
            {
                foreach (Item item in map.GetSector(cell).Items)
                    if (!item.Deleted && !item.Movable && item.ItemID < 0x4000 && item.AtWorldPoint(cell.X, cell.Y) &&
                        item.ItemData.Surface && !item.ItemData.Impassable)
                        AddHeight(item.Z + item.ItemData.CalcHeight);
            }

            waterHeights = water;
            waterLevel = highestWater;
            return heights;
        }

        #region SpawnPointTries and analysis 
        /* SpawnPointTries is heuristically derived.
         * The commands below returned the following values.
         * tries 10
         * fails 440
         * tries 100
         * fails 263
         * tries 50
         * fails 261
         * tries 25
         * fails 272
         * tries 15
         * fails 309
         * Because of these results, it looks like 25 (re)tries results in a reasonable
         *  cost benefit payoff
         */
        public static int SpawnPointFails;
        private const int MaxSpawnPointTries = 1000;
        public static int SpawnPointTries = 25;
        public static void Configure()
        {
            EventSink.WorldLoad += new WorldLoadEventHandler(Load);
            EventSink.WorldLoad += new WorldLoadEventHandler(Check);
            EventSink.WorldSave += new WorldSaveEventHandler(Save);
        }
        public static void Initialize()
        {
            // world building
            CommandSystem.Register("AdjustSpawn", AccessLevel.Administrator, new CommandEventHandler(AdjustSpawn_OnCommand));

            // diagnostics
            CommandSystem.Register("SpawnPointFails", AccessLevel.Owner, new CommandEventHandler(SpawnPointFails_OnCommand));
            CommandSystem.Register("SpawnPointTries", AccessLevel.Owner, new CommandEventHandler(SpawnPointTries_OnCommand));
        }
        public static void SpawnPointTries_OnCommand(CommandEventArgs e)
        {
            if (!int.TryParse(e.ArgString, out int tries) || tries < 1 || tries > MaxSpawnPointTries)
            {
                e.Mobile.SendMessage("Usage: SpawnPointTries <1-{0}>", MaxSpawnPointTries);
                return;
            }

            SpawnPointTries = tries;
            e.Mobile.SendMessage("SpawnPointTries set to {0}.", tries);
        }
        public static void SpawnPointFails_OnCommand(CommandEventArgs e)
        {
            e.Mobile.SendMessage("SpawnPointFails: {0}", SpawnPointFails);
            SpawnPointFails = 0;
        }
        #endregion
        public static Point3D GetPoint(Map map, Point3D location, int homeRange, SpawnFlags sflags)
        {
            Point2D cell = GetSpawnCell(location, homeRange, sflags);
            return new Point3D(cell.X, cell.Y, map.GetAverageZ(cell.X, cell.Y));
        }

        private static Point2D GetSpawnCell(Point3D location, int homeRange, SpawnFlags sflags)
        {
            if (homeRange == 0)
                return new Point2D(location.X, location.Y);

            bool far = (sflags & SpawnFlags.SpawnFar) != 0;
            if ((sflags & SpawnFlags.Concentric) != 0)
            {
                double radians = Utility.Random(360) * Math.PI / 180.0;
                Vector2 origin = new(location.X, location.Y);
                Vector2 edge = new(origin.X + homeRange * (float)Math.Cos(radians), origin.Y + homeRange * (float)Math.Sin(radians));
                if (far)
                {
                    // Pirate champ placement needs an edge band with a five-tile wiggle.
                    return new Point2D((int)edge.X + (Utility.RandomBool() ? 5 : -5),
                        (int)edge.Y + (Utility.RandomBool() ? 5 : -5));
                }

                float pull = (float)Utility.RandomDouble();
                for (int i = 0; i < EdgeGravity; ++i)
                    pull = Math.Max(pull, (float)Utility.RandomDouble());
                Vector2 point = Vector2.Lerp(origin, edge, pull);
                return new Point2D((int)point.X, (int)point.Y);
            }

            if (far)
                return new Point2D((int)(location.X + RandomFar() * homeRange), (int)(location.Y + RandomFar() * homeRange));

            int width = homeRange * 2 + 1;
            return new Point2D(location.X + Utility.Random(width) - homeRange,
                location.Y + Utility.Random(width) - homeRange);
        }

        private const int EscapeDistance = 10;

        public static bool Blocked(Point3D start, Point3D dest, Map map) => !HasEscapeRoute(dest, map, null);

        private static bool HasEscapeRoute(Point3D point, Map map, Mobile? mobile)
        {
            for (int dx = -EscapeDistance; dx <= EscapeDistance; dx += EscapeDistance)
                for (int dy = -EscapeDistance; dy <= EscapeDistance; dy += EscapeDistance)
                    if ((dx != 0 || dy != 0) && CanReach(point, new Point3D(point.X + dx, point.Y + dy, point.Z), map, mobile))
                        return true;
            return false;
        }

        private static bool CanReach(Point3D from, Point3D to, Map map, Mobile? mobile)
        {
            if (!InMapBounds(map, from) || !InMapBounds(map, to))
                return false;
            if (from == to)
                return true;
            if (from.X == to.X && from.Y == to.Y)
                return false;

            var movement = mobile == null
                ? new Movement.MovementObject(from, to, map)
                : new Movement.MovementObject(from, to, map, mobile.CanFlyOver, mobile.CantWalkLand,
                    mobile.CanSwim, mobile.Alive, mobile.Body, mobile.IsDeadBondedPet, mobile.CanOpenDoors,
                    mobile.CanMoveOverObstacles, mobile.Player);

            // MovementPath omits paths within one tile. Check the actual step and its landing surface.
            if (Utility.InRange(from, to, 1))
                return Movement.Movement.CheckMovement(movement, from, Utility.GetDirection(from, to), out int z) && z == to.Z;

            return MovementPath.PathTo(movement);
        }

        public static double RandomFar()
        {
            if (Utility.RandomBool())
                return -Math.Sqrt(Utility.RandomDouble());
            else
                return Math.Sqrt(Utility.RandomDouble());

            // if you want a steeper congregation toward the outside, replace Math.Sqrt(...) with Math.Pow(Utility.RandomDouble(), .33);
            // Pow(x, .33) is cube root, .25 is 4th root etc, etc
            // basically the higher the root, the sharper the dropoff toward center will be
        }
    }
}
