/***************************************************************************
 *
 *                         Patches201_300
 *
 *  GMN World Patch Library - Patches 201 through 300
 *
 *  OVERVIEW
 *  --------
 *  This library contains the implementation of world patches assigned to
 *  patch numbers 201 through 300.
 *
 *  Patches are invoked by the main Patcher through PatchLibrary.RunPatch().
 *  The library does not manage persistent patch history; that responsibility
 *  belongs to the main Patcher.
 *
 *  PatchLibrary maintains a dispatch table whose array position corresponds
 *  to the patch number within this library's range. Empty or retired patch
 *  positions are preserved as null.
 *
 *  GetLastPatch() reports the highest patch slot currently defined by this
 *  library. The full numeric range does not need to be populated.
 *
 *  ADDING A PATCH
 *  --------------
 *  1. Add the patch implementation using the standard signature:
 *
 *         private static int? PatchV100(int patchid)
 *
 *  2. Add the method to m_Patches in its permanent numeric position:
 *
 *         PatchV98,
 *         PatchV99,
 *         PatchV100,
 *
 *  3. Add the corresponding PatchIndex value in the main Patcher.
 *
 *  Return the number of objects updated when the patch applies.
 *  Return null when the patch does not apply to the current shard/server.
 *
 *  Released patch numbers are permanent. Never reorder, renumber, reuse,
 *  or collapse existing slots. Preserve retired positions as null.
 *
 ***************************************************************************/

/* Patches201_300/PatchLibrary.cs
 * ChangeLog
 *  12/9/26, Adam (Console output)
 *      Route console output through Utility.Monitor.
 *  12/8/26, Adam (PatchV292)
 *      Name the four Quiet Room music boxes muse1 through muse4 and the concert room box alexa.
 *  12/7/26, Adam (PatchV289)
 *      Set up Le Conservatoire du Galois and its Quiet Room on Felucca and Trammel.
 *      PatchV290 adds two listener boxes and a Quiet Room sign and brings the layout to the Music Conservatory.
 *      PatchV291 expands the Quiet Room on Felucca and Trammel to cover all four listener boxes.
 *  12/6/26, Adam (Wild Hunt)
 *      Keep restored Wild Hunt types in old world saves when PatchV246 runs.
 *  12/4/26, Adam (PatchV288)
 *      Scrub both historical ReservedSerialConsole type names before world load.
 *  12/3/26, Adam (PatchV285)
 *      Add PatchV285: Test Center teleporter platform cleanup. The old FeluccaToTrammel flattened the
 *      TeleporterAndSignAddon's components into loose Static items; the newer mirror keeps the real addon, leaving
 *      both. Delete the flattened duplicate (loose Statics whose ItemID is one of the addon's component graphics,
 *      next to a TestCenterTeleporter) and the separate hand-placed "Felucca" sign stacked with it, keep the addon,
 *      and set the addon's sign by facet (Felucca "Test Center", Trammel "Felucca"). Every shard; not Login Server;
 *      both facets; rerun-safe.
 *      Add PatchV286 to repair invisible guard bone containers in place.
 *      Give repaired guards an amount of one so old-school names omit the count.
 *      Add PatchV287 to make the standalone Test Center visible in the server list.
 *  12/1/26, Adam (PatchV284)
 *      Preserve the saved security settings and scrub legacy consoles before world load.
 *  11/30/26, Adam (PatchV283)
 *      Adopt reviewed legacy Wrong installations after world load.
 *  11/29/26, Adam (PatchV281)
 *      Add PatchV281: at each Yew-crossing dock, delete the old staff-owned real BaseBoat if present (Felucca has
 *      them; Trammel doesn't), then place a static ferry boat (south/west-plank at 432,1225,0 and
 *      north/east-plank at 479,1222,-5) on Felucca and Trammel. Replaces the real boats that world cleanup kept
 *      deleting (and had to be special-cased to spare). Also moves the boarding "cross" teleporter (0x4000D70A)
 *      to (432,1227,3) and retargets the far-dock teleporter (0x4000D76B) PointDest to land on it. Tile data +
 *      idempotent placement in StaticFerryDocks. Every shard; not Login Server; rerun-safe.
 *      Add PatchV282: remove the reviewed July Game of Thrones test forge and anvil after world load.
 *  11/28/26, Adam (PatchV280)
 *      Verify and remove reviewed Dagger Isle Xmas 2023 installations after world load.
 *  11/27/26, Adam (PatchV278)
 *      PatchV278 upgrades saved FreezeDry capture controls and backs up the original item files.
 *      PatchV279 adopts reviewed FreezeDry installations on Siege Perilous and the Music Conservatory after world load.
 *  11/24/26, Adam (PatchV277)
 *      Add PatchV277 (before the world loads): the owner accounts (lucanis, adam ant) are ensured to carry
 *      <accessLevel>Owner> in accounts.xml. When the owner-IP backdoor was removed (ServerList.cs 11/8/26) the shard
 *      list began gating on the account's AccessLevel; the tag was hand-added to Adam Ant but not Lucanis, and a
 *      missing tag loads as Player, so the login server sent Lucanis the public shard list (no Administrative, no Test
 *      Center). It runs before the world loads, so Accounts.Load reads the edit the same start; a tag missing or not
 *      Owner is set to Owner. Every shard (the login server included); rerun-safe.
 *  11/21/26, Adam (PatchV276: nothing lost on a failed write)
 *      PatchV276 counts restrictions the accounts database refused: any at all and it keeps the old files, has accounts.xml
 *      keep the ban flag and tags (Account.KeepLegacyBans), and returns null so it runs again at the next start. A world
 *      save before then lost the bans it couldn't move.
 *  11/18/26, Adam (PatchV276)
 *      Add PatchV276: account restrictions move into the shared Engines/Restrictions, on each shard before its first world
 *      save (the server no longer writes the old ban flag): this shard's banned accounts (with their duration and who
 *      banned them; scoped to this shard), firewall.cfg and the old firewall database (every shard), ipexception.xml
 *      (this shard), ClientException.xml's addresses (this shard) and the four accounts once hard-coded (every shard).
 *      The old files are renamed .retired. Not Test Center or event shards (copies). Running it twice adds nothing.
 *  11/18/26, Adam (PatchV275)
 *      Add PatchV275: the per-shard Reserved Names is retired (the family-wide registry is the only list of names, and
 *      PatchV272 copied every entry into it): each shard's Saves/Accounts/Reserved Names.json is renamed Reserved
 *      Names.retired.json (kept, not deleted). Every shard; one without the file has nothing to do.
 *  11/18/26, Adam (PatchV274)
 *      Add PatchV274 (before the world loads): the Music Conservatory in production starts without Siege Perilous's
 *      logs: Logs (PatchHistory.log kept: the readable record of the patches this world has had) and
 *      LogArchiveQueue are emptied. A file the server already holds open is skipped and counted. Not on development
 *      machines (Core.Development).
 *  11/18/26, Adam (PatchV273)
 *      Add PatchV273: the Music Conservatory's opening: each player's bank (staff skipped, and any bank box not worn by
 *      its player) goes, as it is, into a crate held in internal storage, a claim ticket (ClaimTicket) goes in the
 *      backpack, and the bank gets the composer's kit (CharacterCreation.FillBankbox). The ticket delivers the crate
 *      inside a house its owner owns or co-owns. Logged to Bank Claims.log.
 *  11/17/26, Adam (PatchV272)
 *      Add PatchV272: family-wide names: seeds the shared name registry (NameRegistry) with the names as they are,
 *      grandfathered (every owner keeps its name): each player shard its accounts' characters and reserved names, the
 *      Login Server the player history archive's (owner unknown: blocked until staff assign them); the placeholder and
 *      the approved junk left out; Test Center and event shards don't take part. Unwritable: tried at the next start.
 *  11/17/26, Adam (-uomc world)
 *      PatchV269 asks Upheaval() (Upheaval's world: never the Music Conservatory's, which plays by its rules) instead of
 *      UpheavalRules().
 *  11/17/26, Adam (PatchV271)
 *      Add PatchV271: server list visibility, the same on every shard: Angel Island, Siege Perilous, Mortalis, UO
 *      Seasons, Upheaval and the Angel Island Music Conservatory visible; Test Center hidden (-uotc stays available,
 *      unadvertised); Administrative unchanged (no bit, Owner only). Owner accounts see every shard regardless.
 *  11/14/26, Adam (PatchV270)
 *      Add PatchV270: where each song in the shared music database was composed (Songs.origin, for the website's music
 *      catalog), by [MusicShare origins' rule (the oldest shard in the lineage whose collected library held it). Login
 *      Server only: the database is every shard's, so it's set once, independent of any shard's world. Only differing
 *      origins are written; without a seeded database or collected libraries it waits for the next start.
 *  11/10/26, Adam (PatchV269)
 *      PatchV269 also replaces the bankers standing in the world: every running banker spawner respawns within seconds
 *      (BankerPace.Rearm), and Upheaval's new bankers are born Brigand-class fighters with a weapon (Banker). Not yet
 *      released, so added here; Test Center reruns it after PatchResetAll TC 269 (Src\Angel Island).
 *  11/9/26, Adam (PatchV269)
 *      Add PatchV269: the Gypsy Seer takes a town's bankers' heads (Upheaval has too few players for player heads alone),
 *      and the bankers' respawn is the pace. In each territory district, every running spawner of bankers (Minter is
 *      one) respawns after (the district's running banker spawners) x 1 hour, so every town yields at most one banker
 *      head an hour whatever its size (a spawner brings back one creature per delay). Spawners that are switched off
 *      are left alone. Upheaval only, Publish 4 and later (before it shopkeepers can't be killed). Not Login Server.
 *  11/8/26, Adam (PatchV268)
 *      Add PatchV268: songs credited "by MidiToAims" (MidiToAims wrote that author when "Arranged by" was blank, and
 *      named songs after their MIDI file, underscores included). Each library song so credited, any status, whose owner
 *      is a player, gets the owner's name as author and spaces for underscores in its title; copies in the world
 *      (matched by the notes' hash) too. The notes are untouched. Not Login Server.
 *  11/8/26, Adam (PatchV267)
 *      Add PatchV267: Event and Automated Event System times to true UTC. They were kept on the old game clock
 *      (AdjustedDateTime: UTC + the event's offset, -8 by default) and saved unmarked, so what a saved value means
 *      depends on the machine that saved it: on a machine set to UTC an event's times are its offset's wall clock.
 *      Each is moved by (this machine's base UTC offset - the event's offset): +8 h for a default event on a UTC
 *      machine, nothing on a Pacific one. Every change is reported. Every shard.
 *  11/7/26, Adam (PatchV245)
 *      PatchV245 runs on the login server too. InvasionPersistence is a persistence item, so it is in every world,
 *      the login server's included; skipped there, the login server stopped at world load ("Type
 *      'Server.Engines.Invasion.InvasionPersistence' was not found. Delete all of those types? (y/n)") until someone
 *      answered at its console. The patch never completed on a login server, so each one scrubs at its next start.
 *  11/7/26, Adam (PatchV266 retired)
 *      PatchV266 retired (its slot is null): music sharing is on when a shard starts with -sharemusic (Core.ShareMusic),
 *      so Main knows the state at startup; the MusicSharing feature bit it set is retired too (a shard
 *      that ran it keeps the bit set; nothing reads it).
 *  11/7/26, Adam (PatchV266)
 *      Add PatchV266: music sharing (Engines\AIMusicShare) is on by default. At a shard's first start with a seeded shared
 *      music database the MusicSharing feature turns on; without one the patch returns null (not complete) and runs
 *      again at the next start. Test Center and event shards only read. Not Login Server.
 *  11/7/26, Adam (PatchV265)
 *      Add PatchV265: music box credit (a sale's price the composer's bank box couldn't take) is now paid, on the shard
 *      that earned it only. The library was copied between shards, so the same credit records were on Upheaval, Mortalis,
 *      Seasons and Siege Perilous (2026-11-04: 20 records, 80,000 gold, two composers), earned once, on Siege Perilous.
 *      Siege Perilous keeps them (paid at the composers' next music box visit); every other shard forfeits them
 *      (MusicLibrary.ForfeitCredit). Every record goes to MusicCredits.log. Not Login Server.
 *  11/5/26, Adam (PatchV264)
 *      PatchV264 also moves three hemmed-in spawners, Felucca and Trammel (a Warlord placed on the tile could not move,
 *      or barely): Britain scribe (1493, 1713, 6) -> (1493, 1715, 6), Ocllo scribe (3614, 2467, 0) -> (3611, 2466, 0) and
 *      Jhelom butcher (1448, 4024, 0) -> (1450, 4027, 0). Runs whether or not TerritoryControl is on; not Login Server.
 *  11/4/26, Adam (PatchV264)
 *      Add PatchV264: Warlord counts carried over from an earlier campaign (a recapture before r1220 kept
 *      MiniBossesSpawned; PatchV257 repaired only the conquest flags) are set to the earned count, with
 *      TerritoryConquestRepair.RepairWarlordCounts (Patches201_300/TerritoryConquestRepair.cs). Upheaval 2026-11-04:
 *      Britain 45 -> 34. TerritoryControl is enabled and loaded; not Login Server.
 *  11/4/26, Adam (PatchV263)
 *      Add PatchV263: Upheaval breeds creatures. Turns on the BreedingEnabled dynamic feature (as the Core Management
 *      Console's BreedingEnabled does); already on, nothing changes. Upheaval only; not Login Server.
 *  10/29/26, Adam (PatchV262)
 *      Add PatchV262: the tracks remasters replaced. Approving a remaster removed the replaced track from the music library
 *      and left it in internal storage; RemasterOrphanCleanup deletes each one nothing references. Not Login Server. Not done
 *      (retried next start) if the reference scan cannot be completed.
 *  10/29/26, Adam (PatchV261)
 *      Add PatchV261: player history. Upgrades the old Data/AIPlayerHistory files and captures every player on this shard
 *      into its file (PlayerHistory.Maintain; merged, nothing on file is lost), then reloads the Doppelganger pool.
 *      Not Login Server, Test Center or event shards. Not done (retried next start) if this shard's file cannot be read or written.
 *  10/28/26, Adam (PatchV260)
 *      Add PatchV260: The Pumpkin King, retuned. The ChampEngine at 1434 1389 0 (Felucca) re-applies the ThePumpkinKing
 *      definition (Data/ChampSpawns.xml: fewer kills, fewer alive at once) and gets MaxLevels 5. A running champ restarts with the new levels.
 *      Not done (retried next start) while the old XML is installed. Not Login Server.
 *  10/28/26, Adam (PatchV259)
 *      Add PatchV259: The Pumpkin King pumpkin patch. An 8x8 PumpkinPatchVine GridSpawner (sparsity 0.8, MustSteal off,
 *      running) at 1436 1395 0 on Felucca and Test Center; a map that already has a grid spawner there is left alone.
 *      Not Login Server. The new spawner gets ScheduleRespawn, so the patch fills right away.
 *  10/28/26, Adam (PatchV258)
 *      Add PatchV258: The Pumpkin King (Halloween 2026). The ChampEngine at 1434 1389 0 (Felucca) gets MaxLevels 8: a run
 *      plays 8 of its spawn levels, spread evenly, then the boss. Not Login Server; a missing champ is reported, not an error.
 *  10/27/26, Adam (PatchV257)
 *      Add PatchV257: repair TerritoryControl conquest flags left by Orc recaptures before the 10/27 fix (stale zones,
 *      districts fully re-cleared but not conquered) with TerritoryConquestRepair (Patches201_300/TerritoryConquestRepair.cs).
 *      Silent: no announcement, bonus or Warlord; no spawner, kill, credit or ownership is changed. Only where
 *      TerritoryControl is enabled and loaded; not Login Server.
 *  10/26/26, Adam
 *      MusicOwnershipReconciler (PatchV252) moved here from Scripts/Engines/AIMusicSystem/MusicBox: one-time migration
 *      helpers live with their patches. PatchV252 itself is unchanged (it has already run).
 *  10/25/26, Adam (PatchV256)
 *      Add PatchV256: delete orphaned music virtual instrument sets (complete, unreferenced harp/lapharp/lute sets in
 *      internal storage) with MusicOrphanCleanup (Patches201_300/MusicOrphanCleanup.cs). Not Login Server.
 *      LegacyRsmRepair (PatchV255) moved here from Scripts/Engines/AIMusicSystem/Tools: one-time migration helpers live
 *      with their patches. PatchV255 itself is unchanged (it has already run).
 *  10/25/26, Adam
 *      PatchV255: a protection violation after the repair (LegacyRsmRepair.Result.ProtectionFailed) is reported in red
 *      and leaves the patch incomplete (returns null).
 *  10/24/26, Adam
 *      Add PatchV255: repair legacy rolled up sheet music (Instrument self-reference, never-hashed songs) with
 *      LegacyRsmRepair (Scripts/Engines/AIMusicSystem/Tools/LegacyRsmRepair.cs). Not Login Server.
 */

using Server;
using Server.Accounting;
using Server.Commands;
using Server.Diagnostics;
using Server.Engines;
using Server.Engines.Alignment;
using Server.Engines.ChampionSpawn;
using Server.Engines.MusicShare;
using Server.Engines.TerritoryControl;
using Server.Items;
using Server.Misc;
using Server.Mobiles;
using Server.Multis;
using Server.Multis.StaticHousing;
using Server.Regions;
using Server.SkillHandlers;
using System.Collections;
using System.Xml;
using static Server.CoreAI;
using static Server.Patcher;
using static Server.Utility;

namespace Patches201_300
{
    public static class PatchLibrary
    {
        private const int PatchOffset = 200;

        private delegate int? PatchHandler(int patchid);

        private static readonly PatchHandler[] m_Patches =
        {
            null,        // index 0 - reserved/run-always convention
            PatchV201,   // Seasons 2: initialization placeholder (empty)
            PatchV202,   // township decay, champ subsidies, Wrong level 3 champ spawner
            PatchV203,   // Seasons 2: turn off guards
            PatchV204,   // turn on PackUp (not Mortalis)
            PatchV205,   // Seasons 2: respawn to remove magic scrolls
            PatchV206,   // Seasons 2 (Debug): make all regions conquerable
            PatchV207,   // fix the Harrower summoning room
            PatchV208,   // Seasons 2: enable WaxPot on beekeepers
            PatchV209,   // Seasons 2: respawn for balanced weapon drops
            PatchV210,   // Seasons 2: turn on guards
            PatchV211,   // turn on guards
            PatchV212,   // repair custom region controller names
            PatchV213,   // Seasons 2: repair custom region controllers, respawn for limited magic
            PatchV214,   // Seasons 2: turn off event champ spawners
            PatchV215,   // Seasons: patch static housing default storage
            PatchV216,   // Seasons: increase tracking ranges
            PatchV217,   // Seasons 2: add a stable boy at each dungeon
            PatchV218,   // set the mount endurance factor to 2.0
            PatchV219,   // spawn pack animal followers for NPCs (not Siege)
            PatchV220,   // Seasons 2: respawn to replace treasure chest magic scrolls
            PatchV221,   // remove abandoned small forges, move a pack llama follower
            PatchV222,   // Seasons: replace the skill teleporter at 1361 883 with a temporary teleporter
            PatchV223,   // Seasons: restore the skill teleporter at 1361 883 after Season 2
            PatchV224,   // Seasons: total respawn of fillable containers
            PatchV225,   // Seasons: respawn to replace treasure chest magic scrolls
            PatchV226,   // Seasons 2: newbie all Orcish Kin Masks
            PatchV227,   // Seasons 2: territory districts, orc mini-bosses, township activity, creature allegiance
            PatchV228,   // Seasons 2: set orc alignment, clear orc aggression, add Ocllo and Magincia districts
            PatchV229,   // Seasons 2: enable vendor supplies
            PatchV230,   // Seasons 2: spawn gypsy seers near Felucca town criers
            PatchV231,   // Seasons 2: enable vendor supplies, disable some prison spawn
            PatchV232,   // Seasons 3/Upheaval: creature allegiance, Orcish Invasion, gypsy seers
            PatchV233,   // turn off the Terathan Keep teleporter
            null,        // PatchV234 - retired: unused slot
            PatchV235,   // Seasons 3/Upheaval: creature allegiance, Orcish Invasion, gypsy seers (redo)
            PatchV236,   // PreWorldLoad: rename StartingLootMonitor.bin to KeyGenerator.bin
            PatchV237,   // ServerStarted: convert saved DateTimes to UTC
            PatchV238,   // ServerStarted: total world respawn
            PatchV239,   // ServerStarted: seed reserved names
            PatchV240,   // migrate legacy patch history
            PatchV241,   // PreWorldLoad: migrate saves from Saves/AngelIsland to Saves/<server>
            PatchV242,   // configure login server visibility
            PatchV243,   // Upheaval: creature allegiance, respawn Orcish Invasion, gypsy seers
            PatchV244,   // restore town guardedness from Data/StaticRegions.xml
            PatchV245,   // PreWorldLoad: remove retired Invasion types
            PatchV246,   // PreWorldLoad: remove retired Wild Hunt types
            PatchV247,   // remove retired Wild Hunt spawn entries from spawners
            PatchV248,   // PreWorldLoad: remove retired Kin Ransom types
            PatchV249,   // Upheaval: fortify and newbie existing Orcish Kin Masks
            PatchV250,   // Wrong: unlock the SecretDungeonDoor at 5679 520, retarget the PortKey pad (not Angel Island)
            PatchV251,   // synchronize custom house deeds on staff-owned player vendors with their blueprints (not Login Server)
            PatchV252,   // Upheaval: reconcile music ownership and library prices from account GUIDs
            PatchV253,   // regenerate treasure map locations with the validated generator (not Login Server)
            PatchV254,   // relocate overland NPCs with invalid or uncertain placements to treasure map locations (not Login Server)
            PatchV255,   // repair legacy rolled up sheet music: Instrument self-reference, never-hashed songs (not Login Server)
            PatchV256,   // delete orphaned music virtual instrument sets (harp/lapharp/lute) from internal storage (not Login Server)
            PatchV257,   // repair territory conquest flags left by Orc recaptures (silent; not Login Server)
            PatchV258,   // The Pumpkin King: champ at 1434 1389 0 runs 8 spawn levels (MaxLevels; not Login Server)
            PatchV259,   // The Pumpkin King: pumpkin patch grid spawner at 1436 1395 0, Felucca and Test Center (not Login Server)
            PatchV260,   // The Pumpkin King: re-apply the retuned ChampSpawns.xml levels, MaxLevels 5 (restarts a running champ; not Login Server)
            PatchV261,   // player history: upgrade Data/AIPlayerHistory files, capture this shard's players (not Login Server, Test Center or event shards)
            PatchV262,   // music library: delete the tracks remasters replaced, left in internal storage (not Login Server)
            PatchV263,   // Upheaval: enable breeding (the BreedingEnabled dynamic feature; not Login Server)
            PatchV264,   // territory: set Warlord counts carried over from an earlier campaign to the earned count (not Login Server)
            PatchV265,   // music box credit: Siege Perilous keeps (and pays) credit earned before 11/7/26; every other shard forfeits it (not Login Server)
            null,        // PatchV266 - retired: music sharing is the -sharemusic startup switch
            PatchV267,   // Event and Automated Event System times to true UTC (corrected for this machine's zone; every shard)
            PatchV268,   // music library: songs credited "by MidiToAims" get their owner's name, titles lose underscores (not Login Server)
            PatchV269,   // Upheaval: bankers' respawn paces the Gypsy Seer's banker heads (running banker spawners x 1 hour, per district); bankers respawned, born armed
            PatchV270,   // Login Server: where each song in the shared music database was composed (Songs.origin, by the shards' lineage)
            PatchV271,   // server list visibility, every shard: all game shards visible (the Music Conservatory too), Test Center hidden
            PatchV272,   // family-wide names: seed the shared name registry (each player shard its names; the Login Server the archive's)
            PatchV273,   // Music Conservatory: each player's bank into a claim crate (claim ticket in the backpack), then the composer's kit
            PatchV274,   // PreWorldLoad: Music Conservatory production: empty Logs (PatchHistory.log kept) and LogArchiveQueue
            PatchV275,   // names: retire the per-shard Reserved Names (Saves/Accounts/Reserved Names.json renamed .retired; every shard)
            PatchV276,   // account restrictions: this shard's bans, firewall, IP and client exceptions into Engines/Restrictions
            PatchV277,   // PreWorldLoad: ensure owner accounts (lucanis, adam ant) carry <accessLevel>Owner> in accounts.xml (every shard)
            PatchV278,   // PreWorldLoad: migrate saved FDRegionControl items to FDCapture
            PatchV279,   // adopt reviewed legacy FreezeDry event installations after world load
            PatchV280,   // remove reviewed Dagger Isle Xmas 2023 installations after world load
            PatchV281,   // place the two Yew-crossing static ferry boats on Felucca and Trammel (not Login Server)
            PatchV282,   // remove the July Game of Thrones test forge and anvil after world load
            PatchV283,   // adopt reviewed legacy Wrong installations after world load
            PatchV284,   // PreWorldLoad: upgrade the security console and scrub retired consoles
            PatchV285,   // Test Center teleporter platforms: delete the FeluccaToTrammel flattened-static duplicates, keep the addon, set the addon sign by facet (not Login Server)
            PatchV286,   // repair invisible guard bone containers after world load
            PatchV287,   // advertise the standalone Test Center in the server list
            PatchV288,   // PreWorldLoad: scrub the retired ReservedSerialConsole
            PatchV289,   // update Le Conservatoire du Galois after world load
            PatchV290,   // extend the Quiet Room and apply the layout on Music Conservatory
            PatchV291,   // expand the Quiet Room bounds
            PatchV292,   // name the conservatory music boxes
        };

        public static int GetLastPatch()
        {
            return PatchOffset + m_Patches.Length - 1;
        }
        public static int? RunPatch(int patchNumber)
        {
            int index = patchNumber - PatchOffset;

            if (index <= 0 ||
                index >= m_Patches.Length ||
                m_Patches[index] == null)
            {
                return null;
            }

            return m_Patches[index](patchNumber);
        }

        #region PatchV281

        private static int? PatchV281(int patchid)
        {
            if (AllShards() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Place the two Yew-crossing static ferry boats (Felucca and Trammel)
                // These replace the old staff-owned real BaseBoats that world cleanup kept
                // deleting. Decorative statics are never touched by cleanup. Tile data and the
                // idempotent placement live in StaticFerryDocks (captured with FerryBoatBuilder).
                patched += StaticFerryDocks.Place();
                #endregion Place the two Yew-crossing static ferry boats (Felucca and Trammel)

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV281

        #region PatchV201

        private static int? PatchV201(int patchid)
        {
            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Initialize Seasons season 2

                //whatever we want to do for Seasons season 2 initialization

                #endregion Initialize Seasons season 2

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV201

        #region PatchV202

        private static int? PatchV202(int patchid)
        {
            if (AllShards() && !LoginServer(quiet: true))
            {

                int patched = 0;

                #region Begin Implementation

                #region Patch townships
                // Season 2 startup normalization:
                // TownshipSettings values are persisted/deserialized at runtime, so the declared
                // field initializers act only as defaults for new worlds/settings. We patch the
                // live value here instead of baking Season 2 tuning directly into the initializer
                // to preserve consistency/readability with the existing TownshipSettings model.
                Server.Township.TownshipSettings.LawGuardedFee = 750;
                patched++;

                // turn on township decay
                CoreAI.ClearDynamicFeature(CoreAI.FeatureBits.FreezeTownshipDecay);

                foreach (var tss in TownshipStone.AllTownshipStones)
                {
                    tss.RecordFameAndTaxBankInfo();
                    patched++;
                }

                #endregion Patch townships

                #region All Champ Engines now pay LB Subsidies and Fame

                foreach (ChampEngine ce in ChampEngine.Instances)
                {
                    ce.KillDatabase = true;
                    patched++;
                }
                #endregion All Champ Engines now pay LB Subsidies and Fame

                #region Patch champ spawner in Wrong level 3 (Random)

                Point3D px = new Point3D(5574, 194, 0);

                Map[] maps =
                {
                    Map.Felucca,
                    Map.TestCenter
                };

                foreach (Map map in maps)
                {
                    List<Item> items = FindItemsAt(px, map, 2);

                    foreach (Item item in items)
                    {
                        if (item is ChampEngine ce)
                        {
                            // Prevent normal wave spawns from appearing inside the tower.
                            ce.SpawnExcludeStart = new Point3D(5591, 207, -5);
                            ce.SpawnExcludeEnd = new Point3D(5569, 185, 44);

                            // Widen normal wave distribution around the tower.
                            // Final champ placement still respects level-defined range.
                            ce.HomeRange = 30;

                            patched++;
                        }
                    }
                }

                #endregion Patch champ spawner in Wrong level 3 (Random)

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV202

        #region PatchV203

        private static int? PatchV203(int patchid)
        {
            if (Seasons(2) && !LoginServer(quiet: true))
            {

                int patched = 0;

                #region Begin Implementation

                #region Turn off guards
                foreach (Region region in Region.Regions)
                {
                    if (region is StaticRegion sRegion)
                    {
                        if (sRegion.EnableGuards && sRegion is not TownshipRegion)
                        {
                            sRegion.GuardsDisabledUntil = SeasonsHelper.GetNextSeasonReset(DateTime.UtcNow);
                            patched++;
                        }
                    }
                }
                #endregion Turn off guards

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV203

        #region PatchV204

        private static int? PatchV204(int patchid)
        {
            if (AllShards() && !LoginServer(quiet: true) && !Mortalis())
            {

                int patched = 0;

                #region Begin Implementation

                #region Turn on Packup

                CoreAI.EnablePackUp = true;
                patched++;

                #endregion Turn on Packup

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV204

        #region PatchV205

        private static int? PatchV205(int patchid)
        {
            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region  Respawn to eliminate magic scrolls

                var result = TotalRespawnCommand.TotalRespawn(null);
                patched = result.TotalCount;

                #endregion Respawn to eliminate magic scrolls

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV205

        #region PatchV206

        private static int? PatchV206(int patchid)
        {
            if (Seasons(2) && Core.Debug && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region  Set all regions to IsConquerable

                foreach (Region region in Region.Regions)
                {
                    if (region is StaticRegion sRegion)
                    {
                        if (sRegion is not TownshipRegion)
                        {
                            sRegion.IsConquerable = true;
                            patched++;
                        }
                    }
                }

                #endregion Set all regions to IsConquerable

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV206

        #region PatchV207

        private static int? PatchV207(int patchid)
        {
            if (AllShards() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Patch Harrower Summoning Room

                /*
                 * One-time cleanup/build patch for the Harrower summoning room.
                 * Removes legacy misplaced decorative items and rebuilds the teleporter
                 * appearance using static tiles.
                 */

                DeleteItem(0x40015105, typeof(Item)); patched++; // sheet music 0x40015105
                DeleteItem(0x40015101, typeof(Item)); patched++; // music stand 0x40015101
                DeleteItem(0x40015106, typeof(Item)); patched++; // moongate appearance
                DeleteItem(0x40015100, typeof(Item)); patched++; // other music stand

                // teleporter appearance
                AddStatic(0x17EA, new Point3D(5151, 1759, 0), Map.Felucca); patched++;
                AddStatic(0x17EB, new Point3D(5151, 1760, 0), Map.Felucca); patched++;
                AddStatic(0x17ED, new Point3D(5151, 1761, 0), Map.Felucca); patched++;
                AddStatic(0x17F0, new Point3D(5152, 1761, 0), Map.Felucca); patched++;
                AddStatic(0x17F2, new Point3D(5153, 1761, 0), Map.Felucca); patched++;
                AddStatic(0x17F1, new Point3D(5153, 1760, 0), Map.Felucca); patched++;
                AddStatic(0x17EF, new Point3D(5153, 1759, 0), Map.Felucca); patched++;
                AddStatic(0x17EC, new Point3D(5152, 1759, 0), Map.Felucca); patched++;
                AddStatic(0x17EE, new Point3D(5152, 1760, 0), Map.Felucca); patched++;

                EnableTeleporter(0x4001849B); patched++;
                EnableTeleporter(0x400184A5); patched++;
                EnableTeleporter(0x400184CB); patched++;
                EnableTeleporter(0x400184EB); patched++;

                ChangeName(0x40119CAF, "Enlightenment"); patched++; // Oaks is the skull of Enlightenment

                #endregion Patch Harrower Summoning Room

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV207

        #region PatchV208

        private static int? PatchV208(int patchid)
        {
            CoreAI.PatchIndex bits = CoreAI.PatchIndex.PatchV208;
            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Enable WaxPot on Beekeepers

                if (!OwnerTools.AddVendorInventoryEntry("WaxPot", out string reason))
                    ErrorOut(bits, "Problem adding WaxPot to vendor inventory. Reason: {0}", ConsoleColor.Red, reason);
                else
                    patched++;
                // now respawn the beekeepers
                patched += OwnerTools.RespawnMobileType(typeof(Beekeeper), Map.Felucca);

                #endregion Enable WaxPot on Beekeepers

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV208

        #region PatchV209

        private static int? PatchV209(int patchid)
        {
            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Respawn to ensure new 'balanced' weapon drops

                var result = TotalRespawnCommand.TotalRespawn(null);
                patched = result.TotalCount;

                #endregion Respawn to ensure new 'balanced' weapon drops

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV209

        #region PatchV210

        private static int? PatchV210(int patchid)
        {
            if (Seasons(2) && !LoginServer(quiet: true))
            {

                int patched = 0;

                #region Begin Implementation

                #region Turn on guards
                // we are no longer using this GuardsDisabledUntil mechanism for Territory control
                foreach (Region region in Region.Regions)
                {
                    if (region is StaticRegion sRegion)
                    {
                        sRegion.GuardsDisabledUntil = DateTime.MinValue;
                        patched++;
                    }
                }
                #endregion Turn on guards

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV210

        #region PatchV211

        private static int? PatchV211(int patchid)
        {
            if (AllShards() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Turn on guards
                // we are no longer using this GuardsDisabledUntil mechanism for Territory control
                foreach (Region region in Region.Regions)
                {
                    if (region is StaticRegion sRegion)
                    {
                        sRegion.GuardsDisabledUntil = DateTime.MinValue;
                        patched++;
                    }
                }
                #endregion Turn on guards

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV211

        #region PatchV212

        private static int? PatchV212(int patchid)
        {
            if (AllShards() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Repair custom region controllers

                foreach (Region region in Region.Regions)
                {
                    if (region is not CustomRegion cRegion || cRegion.Name == null)
                        continue;

                    CustomRegionControl controller = cRegion.Controller;
                    if (controller == null)
                        continue;

                    if (HasLeadingOrTrailingWhitespace(controller.CustomRegion.Name))
                    {
                        controller.CustomRegion.Name = controller.CustomRegion.Name.Trim();
                        patched++;
                    }

                    if (controller.CustomRegion.Name == "Moonglow Cemetary")
                        controller.CustomRegion.Name = "Moonglow Cemetery";
                }

                #endregion Repair custom region controllers

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV212

        #region PatchV213

        private static int? PatchV213(int patchid)
        {
            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Repair custom region controllers

                // Previous versions of TerritorySystem may have changed the notion of EnableGuards.
                // We tear down, repair, then restore the system.
                bool territoriesConfigured = TerritorySystem.AreTerritoriesConfigured();
                if (territoriesConfigured)
                {
                    TerritorySystem.TearDownTerritories(null);
                }

                // Define how each protected region should be handled
                var regionActions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                {
                    { "Broken ML Map",          "Disable"}, // ML client map errors
                    { "Minoc Safe Haven",       "Keep" },   // old AI event spot? Seems ok to keep 
                    { "Invasion Spawn",         "Disable" },// accidentally set to guarded
                    { "Vesper Cemetery",        "Disable" },// accidentally set to guarded
                    { "Baron's Office",         "Remove" }, // Cove event region (normally covered by cove guards anyway)
                    { "Oc'Nivelle",             "Disable" },// AI special, never guarded
                    { "Nujel'm Odd Spots",      "Keep" },   // Odd spots not covered by the greater guard protection
                    { "The Palm Grove",         "Disable" },// old AI dueling arena
                    { "Memorial of the fallen", "Keep" },   // player memorial
                    { "Fire Temple",            "Disable" },// accidentally set to guarded
                    { "Eiffel Island",          "Disable" },// accidentally set to guarded
                    { "Britannia Royal Zoo",    "Keep" },
                    { "Moonglow",               "Keep" },
                    { "Moonglow Cemetery",      "Disable" },// accidentally set to guarded
                    { "Nujel'm",                "Keep" },
                    { "Skara Brae",             "Keep" },
                    { "Yew",                    "Keep" },
                    { "Vesper",                 "Keep" },
                    { "Trinsic",                "Keep" },
                    { "Minoc",                  "Keep" },
                    { "Britain",                "Keep" },
                    { "Cove",                   "Keep" }
                };

                foreach (Region region in Region.Regions)
                {
                    if (region is not CustomRegion cRegion || cRegion.Name == null)
                        continue;

                    if (!regionActions.TryGetValue(cRegion.Name, out string action))
                        continue;

                    CustomRegionControl controller = cRegion.Controller;
                    if (controller == null)
                        continue;

                    switch (action.ToLowerInvariant())
                    {
                        case "keep":
                            // Do nothing
                            break;

                        case "disable":
                            if (controller.CustomRegion.EnableGuards)
                            {
                                controller.CustomRegion.EnableGuards = false;
                                patched++;
                            }
                            break;

                        case "remove":
                            controller.CustomRegion.Registered = false;
                            controller.Delete();           // Delete the controller
                            patched++;
                            break;
                    }
                }

                Utility.Monitor.WriteLine($"Repaired {patched} custom region controllers.");

                if (territoriesConfigured)
                {
                    TerritorySystem.SetupTerritories(null);
                }

                #endregion Repair custom region controllers

                #region Respawn to ensure limited magical enhancements

                var result = TotalRespawnCommand.TotalRespawn(null);
                patched = result.TotalCount;

                #endregion Respawn to ensure limited magical enhancements

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV213

        #region PatchV214

        private static int? PatchV214(int patchid)
        {
            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Turn off event champ spawners
                // Disable specific Champion Engines
                int[] serialsToDisable =
                {
                    0x400BAC15, // Gargoyle Queen
                    0x401B091B  // Ocllo Pirates
                };

                foreach (int serial in serialsToDisable)
                {
                    if (World.FindItem(serial) is ChampEngine engine)
                    {
                        engine.Running = false;
                        engine.ClearMonsters = true;
                        patched++;
                        Utility.Monitor.WriteLine($"Disabled champion spawn with serial 0x{serial:X}");
                    }
                    else
                    {
                        Utility.Monitor.WriteLine($"Warning: Could not find ChampEngine with serial 0x{serial:X}");
                    }
                }

                #endregion Turn off event champ spawners

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV214

        #region PatchV215

        private static int? PatchV215(int patchid)
        {
            if (Seasons() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Patch Static Housing Default Storage

                if (Core.RuleSets.SeasonsRules())
                {
                    const string regionName = "Custom Housing Area";

                    StaticRegion trammelRegion = Region.FindByName(regionName, Map.Trammel) as StaticRegion;
                    StaticRegion feluccaRegion = Region.FindByName(regionName, Map.Felucca) as StaticRegion;

                    foreach (BaseHouse house in BaseHouse.Instances.Keys)
                    {
                        if (!(house is StaticHouse staticHouse))
                            continue;

                        bool inCustomHousingArea =
                            (trammelRegion != null && staticHouse.Map == Map.Trammel && trammelRegion.Contains(staticHouse.Location)) ||
                            (feluccaRegion != null && staticHouse.Map == Map.Felucca && feluccaRegion.Contains(staticHouse.Location));

                        if (!inCustomHousingArea)
                            continue;

                        StaticHouseHelper.HouseBlueprint blueprint = StaticHouseHelper.GetBlueprint(staticHouse.HouseBlueprintID);

                        if (blueprint == null)
                            continue;

                        var storage = StaticHouse.GetClassicStorage(blueprint.Width, blueprint.Height);

                        staticHouse.MaxLockDownsRaw = storage.Lockdowns;
                        staticHouse.MaxSecureContainersRaw = storage.Secures;
                        staticHouse.MaxLockboxesRaw = storage.Lockboxes;
                    }
                }

                #endregion Patch Static Housing Default Storage

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV215

        #region PatchV216

        private static int? PatchV216(int patchid)
        {
            if (Seasons() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Give the detective some teeth - we will scale back if need be

                CoreAI.TrackArrowRangeMultiplier = 10; patched++;
                CoreAI.TrackHintRangeMultiplier = 20; patched++;

                #endregion Give the detective some teeth - we will scale back if need be

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV216

        #region PatchV217

        private static int? PatchV217(int patchid)
        {
            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Put a stable boy at each dungeon

                Utility.SpawnFlags flags = Utility.SpawnFlags.Concentric | Utility.SpawnFlags.SpawnFar | Utility.SpawnFlags.ForceZ | Utility.SpawnFlags.NoBlock | Utility.SpawnFlags.ClearPath;
                foreach (var dt in TrackWhoGump.DungeonTransitions)
                {
                    foreach (var entrance in dt.Entrances.Where(p => p != Point3D.Zero))
                    {
                        Spawner s = new Spawner();
                        Point3D spawnerLoc = Spawner.GetSpawnPosition(dt.Map, entrance, 20, flags, s);

                        s.ObjectNamesRaw = new ArrayList() { "Stablehand" };
                        s.SpawnerFlags = flags;
                        s.MoveToWorld(spawnerLoc, Map.Felucca);
                    }
                }

                #endregion Put a stable boy at each dungeon

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV217

        #region PatchV218

        private static int? PatchV218(int patchid)
        {

            if (AllShards() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Set a more reasonable endurance factor for mounts

                CoreAI.MountEnduranceFactor = 2.0; patched++;

                #endregion Set a more reasonable endurance factor for mounts

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV218

        #region PatchV219

        private static int? PatchV219(int patchid)
        {

            if (AllShards() && !Siege() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Spawn some pack horses and pack llamas as followers to other NPCs

                // Format: (x, y, z) Type - comment
                var spawnList = new[]
                {
                    new { Loc = new Point3D(2541, 665, 0),   Type = "Gypsy",      Extras = true },
                    new { Loc = new Point3D(2575, 525, 15),  Type = "Miner",      Extras = true },
                    new { Loc = new Point3D(1420, 854, 0),   Type = "Miner",      Extras = false },
                    new { Loc = new Point3D(854, 1687, 0),   Type = "Brigand",    Extras = false },
                    new { Loc = new Point3D(715, 2234, -3),  Type = "Fisherman",  Extras = false },
                    new { Loc = new Point3D(4420, 1027, -2), Type = "Fisherman",  Extras = false }
                };

                Utility.SpawnFlags extraFlags = Utility.SpawnFlags.Concentric | Utility.SpawnFlags.SpawnFar | Utility.SpawnFlags.ForceZ | Utility.SpawnFlags.NoBlock | Utility.SpawnFlags.ClearPath;

                foreach (var entry in spawnList)
                {
                    // Create the main spawner
                    Spawner main = new Spawner();
                    main.ObjectNamesRaw = new ArrayList { entry.Type };
                    main.Followers = "PackLlama|PackHorse";           // Only on main spawners
                    main.HomeRange = 10;

                    main.MoveToWorld(entry.Loc, Map.Felucca);
                    patched++;

                    // Spawn extras around Gypsy and the first Miner
                    if (entry.Extras)
                    {
                        for (int i = 0; i < 5; i++)
                        {
                            Spawner extra = new Spawner();
                            Point3D extraLoc = Spawner.GetSpawnPosition(Map.Felucca, entry.Loc, 20, extraFlags, extra);

                            extra.ObjectNamesRaw = new ArrayList { entry.Type };  // same NPC type
                            extra.HomeRange = 12;

                            extra.MoveToWorld(extraLoc, Map.Felucca);
                            patched++;
                        }
                    }
                }

                #endregion Spawn some pack horses and pack llamas as followers to other NPCs

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV219

        #region PatchV220

        private static int? PatchV220(int patchid)
        {

            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Respawn to replace magic scrolls in treasure chests

                var result = TotalRespawnCommand.TotalRespawn(null);
                patched = result.TotalCount;

                #endregion Respawn to replace magic scrolls in treasure chests

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV220

        #region PatchV221

        private static int? PatchV221(int patchid)
        {

            if (AllShards() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation
                #region Comments
                #endregion Comments

                #region Cleanup abandoned small forges across all shards

                // Illegal / Extra SmallForgeAddon locations (should be removed)
                Point3D[] IllegalSmallForges = new Point3D[]
                        {
                    //new Point3D(1048, 1390, 0),   //  - orc fort
                    new Point3D(1417, 872, 1),      // illegal
                    new Point3D(1431, 1838, -2),    // illegal
                    new Point3D(2348, 837, 0),      // illegal
                    new Point3D(1461, 839, 0),      // illegal
                    new Point3D(1461, 814, 0),      // illegal
                    new Point3D(1484, 902, 0),
                    new Point3D(1418, 891, 1),
                    new Point3D(1424, 854, 0),
                    new Point3D(1904, 2155, -39),
                    new Point3D(1209, 1942, 0),     // illegal
                    //new Point3D(2530, 642, 0),    // - gypsy camp
                    //new Point3D(5269, 3972, 37),  // - delucia, seems ok
                    new Point3D(2384, 212, 2),      // - house 
                    //new Point3D(959, 859, 1),     // - Yew Shrine
                    new Point3D(666, 1323, 2),      // - House
                    new Point3D(1968, 2066, -40),
                            //new Point3D(1206, 2655, 6)    // - House
                        };


                Map[] maps = { Map.Felucca, Map.Trammel };

                foreach (Point3D loc in IllegalSmallForges)
                {
                    foreach (Map map in maps)
                    {
                        // Find any SmallForgeAddon at this exact location
                        foreach (Item item in map.GetItemsInRange(loc, 0))
                        {
                            if (item is SmallForgeAddon && item.Location == loc && !item.Deleted)
                            {
                                string logMsg = $"[Cleanup] Deleted illegal SmallForgeAddon at {loc} on {map.Name}";
                                Utility.Monitor.WriteLine(logMsg);

                                item.Delete();
                                patched++;
                                break; // only one per location
                            }
                        }
                    }
                }

                string summary = $"Removed {patched} illegal SmallForgeAddons.";
                Utility.Monitor.WriteLine(summary);

                #endregion Cleanup abandoned small forges across all shards

                #region Move one pack llama follower
                // from (1420, 854, 0)
                // to (1181, 1475, 0)
                // Find any spawner at this exact location
                var from = new Point3D(1420, 854, 0);
                var to = new Point3D(1181, 1475, 0);
                foreach (Item item in Map.Felucca.GetItemsInRange(from, 0))
                {
                    if (item is Spawner && item.Location == from && !item.Deleted)
                    {
                        string logMsg = $"[Cleanup] Moving spawner at {from} to {to}";
                        Utility.Monitor.WriteLine(logMsg);
                        (item as Spawner).ScheduleRespawn = true;
                        item.MoveToWorld(to, Map.Felucca);
                        patched++;
                        break; // only one per location
                    }
                }
                #endregion Move one pack llama follower

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV221

        #region PatchV222

        private static int? PatchV222(int patchid)
        {

            if (Seasons() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                Point3D loc = new Point3D(1361, 883, 0);
                Map map = Map.Felucca;

                // Find the existing SkillTeleporter at exact location
                SkillTeleporter skillTP = null;
                foreach (Item item in map.GetItemsInRange(loc, 1))
                {
                    if (item is SkillTeleporter st && !st.Deleted && st.Location == loc)
                    {
                        skillTP = st;
                        break;
                    }
                }

                if (skillTP != null)
                {
                    skillTP.Running = false;
                    patched++;
                    Utility.Monitor.WriteLine($"[Patch V160] Disabled SkillTeleporter at {skillTP.Location}");
                }

                // Create new temporary Teleporter at exact location
                Teleporter newTP = new Teleporter();
                newTP.Location = loc;
                newTP.Map = map;
                newTP.Running = true;

                // Copy destination from the SkillTeleporter
                if (skillTP != null)
                {
                    newTP.MapDest = skillTP.MapDest;
                    newTP.PointDest = skillTP.PointDest;
                }
                else
                {
                    Utility.Monitor.WriteLine("[Patch V160] Warning: SkillTeleporter not found at target location!");
                }

                newTP.MoveToWorld(loc, map);
                patched++;

                Utility.Monitor.WriteLine($"[Patch V160] Added temporary Teleporter at {loc}");

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV222

        #region PatchV223

        private static int? PatchV223(int patchid)
        {
            DateTime Season2End = new DateTime(2026, 9, 23, 0, 0, 0, DateTimeKind.Utc);
            if (Seasons() && HasExpired(Season2End) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                Point3D loc = new Point3D(1361, 883, 0);
                Map map = Map.Felucca;

                // Restore the original SkillTeleporter
                SkillTeleporter skillTP = null;
                foreach (Item item in map.GetItemsInRange(loc, 1))   // very tight search
                {
                    if (item is SkillTeleporter st && !st.Deleted && st.Location == loc)
                    {
                        skillTP = st;
                        break;
                    }
                }

                if (skillTP != null)
                {
                    skillTP.Running = true;
                    patched++;
                    Utility.Monitor.WriteLine($"[Patch V161] Restored SkillTeleporter at {skillTP.Location}");
                }

                // Delete the temporary Teleporter
                foreach (Item item in map.GetItemsInRange(loc, 1))
                {
                    if (item is Teleporter tp && !tp.Deleted && tp.Location == loc)
                    {
                        tp.Delete();
                        patched++;
                        Utility.Monitor.WriteLine($"[Patch V161] Removed temporary Teleporter at {loc}");
                        break;
                    }
                }

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV223

        #region PatchV224

        private static int? PatchV224(int patchid)
        {

            if (Seasons() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                foreach (Item item in World.Items.Values)
                {
                    if (item is FillableContainer fc)
                    {
                        fc.TotalRespawn = true;
                        patched++;
                    }
                }

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV224

        #region PatchV225

        private static int? PatchV225(int patchid)
        {

            if (Seasons() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Respawn to replace magic scrolls in treasure chests

                var result = TotalRespawnCommand.TotalRespawn(null);
                patched = result.TotalCount;

                #endregion Respawn to replace magic scrolls in treasure chests

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV225

        #region PatchV226

        private static int? PatchV226(int patchid)
        {

            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Newbie all orcish kin masks

                foreach (Item item in World.Items.Values)
                {
                    if (item is OrcishKinMask mask)
                    {
                        mask.LootType = LootType.Newbied;
                        patched++;
                    }
                }

                #endregion Newbie all orcish kin masks

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV226

        #region PatchV227

        private static int? PatchV227(int patchid)
        {

            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Patch all districts to set WasOriginallyGuarded

                foreach (var district in TerritorySystem.GetDistricts())
                {
                    if (!district.WasOriginallyGuarded)  // only set if not already set
                    {
                        district.WasOriginallyGuarded = true;
                        patched++;
                    }
                }

                #endregion Patch all districts to set WasOriginallyGuarded

                #region Patch all orc brutes and miniboses (Khartag)

                foreach (Mobile m in World.Mobiles.Values)
                {
                    if (m is Khartag khartag)
                    {
                        khartag.BardImmune = false;  // set BardImmune to false for all Khartag instances
                        patched++;
                    }
                    else if (m is OrcBrute orcBrute)
                    {
                        orcBrute.BardImmune = false; // set BardImmune to false for all OrcBrute instances
                        patched++;
                    }
                }
                #endregion Patch all orc brutes and miniboses (Khartag)

                #region Bump all townships to at least ActivityLevel.MEDIUM

                foreach (var candidate in TownshipStone.AllTownshipStones)
                {
                    if (candidate is TownshipStone township)
                    {
                        if (township.ActivityLevel < Server.Township.ActivityLevel.MEDIUM)
                        {
                            township.ActivityLevel = Server.Township.ActivityLevel.MEDIUM;
                            township.WeeksAtThisLevel++;
                            patched++;
                        }
                    }
                }

                #endregion Bump all townships to at least ActivityLevel.MEDIUM

                #region reduce visit costs

                // sanity check
                if (Server.Township.TownshipSettings.NoneToLow == 18)
                {
                    Server.Township.TownshipSettings.NoneToLow /= 2;
                    Server.Township.TownshipSettings.LowToMedium /= 2;
                    Server.Township.TownshipSettings.MediumToHigh /= 2;
                    Server.Township.TownshipSettings.HighToBooming /= 2;
                    patched++;
                }

                #endregion reduce visit costs

                #region Add Jhelom and Wind dungeon as conquerable districts

                Utility.Monitor.WriteLine("Adding districts...");

                // Jhelom - force guarded
                var jhelomRegion = Region.Regions.OfType<StaticRegion>()
                    .FirstOrDefault(r => r.Map == Map.Felucca && Insensitive.Equals(r.Name, "Jhelom"));

                string reason;
                if (jhelomRegion != null)
                {
                    jhelomRegion.EnableGuards = true;

                    if (TerritorySystem.AddDistrict("Jhelom", Map.Felucca, out reason))
                    {
                        Utility.Monitor.WriteLine("✓ Jhelom district added successfully (guarded).");
                        patched++;
                    }
                    else
                        Utility.Monitor.WriteLine($"✗ Failed to add Jhelom: {reason}");
                }
                else
                {
                    Utility.Monitor.WriteLine("✗ Jhelom region not found.");
                }

                // Wind Dungeon (no guards)
                if (TerritorySystem.AddDistrict("Wind Dungeon", Map.Felucca, out reason))
                {
                    Utility.Monitor.WriteLine("✓ Wind Dungeon district added successfully.");
                    patched++;
                }
                else
                    Utility.Monitor.WriteLine($"✗ Failed to add Wind Dungeon: {reason}");

                #endregion Add Jhelom and Wind dungeon as conquerable districts

                #region Configure CreatureAllegiance (Global)

                AlignmentConfig.CreatureAllegiance = CreatureAllegiance.Global;
                patched++;

                #endregion Configure CreatureAllegiance (Global)

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV227

        #region PatchV228

        private static int? PatchV228(int patchid)
        {

            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Patch all existing orcs to set their alignment

                foreach (Mobile mob in World.Mobiles.Values)
                {
                    if (mob is Server.Mobiles.Orc ||
                        mob is OrcCaptain ||
                        mob is OrcishMage ||
                        mob is OrcBomber ||
                        mob is OrcishLord ||
                        mob is OrcBrute ||
                        mob is Khartag)
                    {
                        BaseCreature bc = mob as BaseCreature;

                        if (bc != null && bc.GuildAlignment != AlignmentType.Orc)
                        {
                            bc.GuildAlignment = AlignmentType.Orc;
                            patched++;
                        }
                    }
                }

                #endregion Patch all existing orcs to set their alignment

                #region Clear player aggrression against orcs

                foreach (var pm in PlayerMobile.Instances)
                {
                    if (pm is PlayerMobile && pm.Account is Account acct)
                        acct.ClearOrcEnemy();
                }

                #endregion Clear player aggrression against orcs

                #region Add Ocllo and Magincia as conquerable districts
                Utility.Monitor.WriteLine("Adding districts...");

                string reason;

                // Ocllo (no guards)
                if (TerritorySystem.AddDistrict("Ocllo", Map.Felucca, out reason))
                {
                    Utility.Monitor.WriteLine("✓ Ocllo district added successfully.");
                    patched++;
                }
                else
                    Utility.Monitor.WriteLine($"✗ Failed to add Ocllo: {reason}");

                // Magincia - force guarded
                var maginciaRegion = Region.Regions.OfType<StaticRegion>()
                    .FirstOrDefault(r => r.Map == Map.Felucca && Insensitive.Equals(r.Name, "Magincia"));

                if (maginciaRegion != null)
                {
                    maginciaRegion.EnableGuards = true;

                    if (TerritorySystem.AddDistrict("Magincia", Map.Felucca, out reason))
                    {
                        Utility.Monitor.WriteLine("✓ Magincia district added successfully (guarded).");
                        patched++;
                    }
                    else
                        Utility.Monitor.WriteLine($"✗ Failed to add Magincia: {reason}");
                }
                else
                {
                    Utility.Monitor.WriteLine("✗ Magincia region not found.");
                }

                Utility.Monitor.WriteLine($"Added {patched} districts.");
                #endregion

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV228

        #region PatchV229

        private static int? PatchV229(int patchid)
        {
            CoreAI.PatchIndex bits = CoreAI.PatchIndex.PatchV229;

            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region enable various vendor supplies

                string[] itemsToAdd = new string[]
                {
                    "InteriorDecorator",
                    "TaxidermyKit",
                    "EtchingBook",
                    "EtchingKit",
                    "GlassblowingBook",
                    "SandMiningBook",
                    "Blowpipe",
                    "PotionKegDyeTub",
                    "MasonryBook",
                    "StoneMiningBook",
                    "MalletAndChisel",
                    "RockHammer",
                    "StoneGraver",
                    "WoodEngravingBook",
                    "SquareGraver",
                    "ModestUpgradeContract",
                    "ModerateUpgradeContract",
                    "PremiumUpgradeContract",
                    "LavishUpgradeContract",
                    "DeluxeUpgradeContract",
                    "StorageUpgradeInfo",
                };

                foreach (string item in itemsToAdd)
                {
                    if (!OwnerTools.AddVendorInventoryEntry(item, out string reason))
                        ErrorOut(bits, $"Problem adding {item} to vendor inventory. Reason: {{0}}", ConsoleColor.Red, reason);
                    else
                        patched++;
                }

                #endregion enable various vendor supplies

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV229

        #region PatchV230

        private static int? PatchV230(int patchid)
        {

            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Spawn GypsySeers near existing TownCrier spawners on Felucca

                List<Spawner> townCrierSpawners = new List<Spawner>();

                foreach (Item item in World.Items.Values)
                {
                    if (item is Spawner spawner &&
                        !spawner.Deleted &&
                        spawner.Running &&
                        spawner.Map == Map.Felucca &&
                        spawner.Spawns("TownCrier"))
                    {
                        if (TerritorySystem.FindDistrict(spawner.Region.Name) != null)
                            townCrierSpawners.Add(spawner);
                    }
                }

                foreach (Spawner townCrierSpawner in townCrierSpawners)
                {
                    // Make the patch safe to run more than once.
                    if (HasNearbyGypsySeerSpawner(townCrierSpawner.Location, townCrierSpawner.Map, 5))
                        continue;

                    Point3D location = FindNearbySpawnLocation(
                        townCrierSpawner.Location,
                        townCrierSpawner.Map,
                        2);

                    Spawner seerSpawner = new Spawner
                    {
                        ObjectNamesRaw = new ArrayList { "GypsySeer" },
                        HomeRange = 5,
                        MinDelay = TimeSpan.FromMinutes(30),
                        MaxDelay = TimeSpan.FromMinutes(60),
                        Running = true,
                        ScheduleRespawn = true
                    };

                    seerSpawner.MoveToWorld(location, townCrierSpawner.Map);
                    patched++;
                }

                #endregion Spawn GypsySeers near existing TownCrier spawners on Felucca

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV230

        #region PatchV231

        private static int? PatchV231(int patchid)
        {
            CoreAI.PatchIndex bits = CoreAI.PatchIndex.PatchV231;

            if (Seasons(2) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region enable various vendor supplies

                string[] itemsToAdd = new string[]
                {
                    "PrisonVisitorsTicket",
                };

                foreach (string item in itemsToAdd)
                {
                    if (!OwnerTools.AddVendorInventoryEntry(item, out string reason))
                        ErrorOut(bits, $"Problem adding {item} to vendor inventory. Reason: {{0}}", ConsoleColor.Red, reason);
                    else
                        patched++;
                }

                #endregion enable various vendor supplies

                #region Disable some prison spawn
                // Your prison spawn serial numbers / IDs to disable
                var prisonSpawnIds = new HashSet<Serial>
                {
                    0x40011D38,
                    0x4001B82A,
                    0x4001B838
                    // Add more IDs here as needed
                };

                // Step 2: Loop over instances again (or combine loops) and handle matches
                foreach (var spawner in Spawner.Instances)
                {
                    if (spawner == null) continue;

                    // Check if serial number / ID matches (adjust property if it's .Serial or .Id etc.)
                    if (prisonSpawnIds.Contains(spawner.Serial))  // or spawner.Id, etc.
                    {
                        spawner.RemoveObjects();
                        spawner.Running = false;
                        patched++;
                        Utility.Monitor.WriteLine($"Disabled prison spawner: {spawner.Serial:X8}");
                    }
                }
                #endregion Disable some prison spawn

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV231

        #region PatchV232

        private static int? PatchV232(int patchid)
        {

            if ((Seasons(3) || Upheaval()) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Configure CreatureAllegiance (Global)

                if (AlignmentConfig.CreatureAllegiance != CreatureAllegiance.Global)
                {   // should already be established for season 3
                    AlignmentConfig.CreatureAllegiance = CreatureAllegiance.Global;
                    patched++;
                }

                #endregion Configure CreatureAllegiance (Global)

                #region (Re)Establish Orcish Invasion 
                bool territoriesConfigured = TerritorySystem.AreTerritoriesConfigured();
                if (territoriesConfigured)
                {
                    TerritorySystem.TearDownTerritories(null);
                }
                else
                    TerritoryConfig.Enabled = true;

                TerritorySystem.SetupTerritories(null);

                #endregion (Re)Establish Orcish Invasion 

                #region Spawn GypsySeers near existing TownCrier spawners on Felucca
                if (!DoAnySpawnersSpawn("GypsySeer", Map.Felucca))
                {
                    List<Spawner> townCrierSpawners = new List<Spawner>();

                    foreach (Item item in World.Items.Values)
                    {
                        if (item is Spawner spawner &&
                            !spawner.Deleted &&
                            spawner.Running &&
                            spawner.Map == Map.Felucca &&
                            spawner.Spawns("TownCrier"))
                        {
                            if (TerritorySystem.FindDistrict(spawner.Region.Name) != null)
                                townCrierSpawners.Add(spawner);
                        }
                    }

                    foreach (Spawner townCrierSpawner in townCrierSpawners)
                    {
                        // Make the patch safe to run more than once.
                        if (HasNearbyGypsySeerSpawner(townCrierSpawner.Location, townCrierSpawner.Map, 5))
                            continue;

                        Point3D location = FindNearbySpawnLocation(
                            townCrierSpawner.Location,
                            townCrierSpawner.Map,
                            2);

                        Spawner seerSpawner = new Spawner
                        {
                            ObjectNamesRaw = new ArrayList { "GypsySeer" },
                            HomeRange = 5,
                            MinDelay = TimeSpan.FromMinutes(30),
                            MaxDelay = TimeSpan.FromMinutes(60),
                            Running = true,
                            ScheduleRespawn = true
                        };

                        seerSpawner.MoveToWorld(location, townCrierSpawner.Map);
                        patched++;
                    }
                }
                #endregion Spawn GypsySeers near existing TownCrier spawners on Felucca

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV232

        #region PatchV233

        private static int? PatchV233(int patchid)
        {

            if (AllShards() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Turn off teleporter to Terathan Keep

                List<Item> items = FindItemsAt(new Point3D(5140, 1773, 0), Map.Felucca);

                foreach (Item item in items)
                {
                    if (item is Teleporter ce && ce.Running)
                    {
                        ce.Running = false;
                        patched++;
                    }
                }

                #endregion Turn off teleporter to Terathan Keep

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV233

        #region PatchV234

        // null

        #endregion PatchV234

        #region PatchV235

        private static int? PatchV235(int patchid)
        {

            if ((Seasons(3) || Upheaval()) && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Configure CreatureAllegiance (Global)

                if (AlignmentConfig.CreatureAllegiance != CreatureAllegiance.Global)
                {   // should already be established for season 3
                    AlignmentConfig.CreatureAllegiance = CreatureAllegiance.Global;
                    patched++;
                }

                #endregion Configure CreatureAllegiance (Global)

                #region Configure Orcish Invasion 
                bool territoriesConfigured = TerritorySystem.AreTerritoriesConfigured();

                // Tear Down Orcish Invasion 
                if (territoriesConfigured)
                {
                    TerritorySystem.TearDownTerritories(null);
                    TerritoryConfig.Enabled = false;
                }

                // Establish Orcish Invasion for Upheaval
                if (Upheaval())
                {
                    TerritoryConfig.Enabled = true;
                    TerritorySystem.SetupTerritories(null);
                }

                #endregion Configure Orcish Invasion 

                #region Remove GypsySeer spawners from Felucca
                foreach (Item item in World.Items.Values)
                {
                    if (item is Spawner spawner &&
                        !spawner.Deleted &&
                        spawner.Map == Map.Felucca &&
                        spawner.Spawns("GypsySeer"))
                    {
                        spawner.Delete();
                        patched++;
                    }
                }
                #endregion Remove GypsySeer spawners from Felucca

                #region Spawn GypsySeers near existing TownCrier spawners on Felucca

                if (Upheaval())
                {
                    if (!DoAnySpawnersSpawn("GypsySeer", Map.Felucca))
                    {
                        List<Spawner> townCrierSpawners = new List<Spawner>();

                        foreach (Item item in World.Items.Values)
                        {
                            if (item is Spawner spawner &&
                                !spawner.Deleted &&
                                spawner.Running &&
                                spawner.Map == Map.Felucca &&
                                spawner.Spawns("TownCrier"))
                            {
                                if (TerritorySystem.FindDistrict(spawner.Region.Name) != null)
                                    townCrierSpawners.Add(spawner);
                            }
                        }

                        foreach (Spawner townCrierSpawner in townCrierSpawners)
                        {
                            // Make the patch safe to run more than once.
                            if (HasNearbyGypsySeerSpawner(townCrierSpawner.Location, townCrierSpawner.Map, 5))
                                continue;

                            Point3D location = FindNearbySpawnLocation(
                                townCrierSpawner.Location,
                                townCrierSpawner.Map,
                                2);

                            Spawner seerSpawner = new Spawner
                            {
                                ObjectNamesRaw = new ArrayList { "GypsySeer" },
                                HomeRange = 5,
                                MinDelay = TimeSpan.FromMinutes(30),
                                MaxDelay = TimeSpan.FromMinutes(60),
                                Running = true,
                                ScheduleRespawn = true
                            };

                            seerSpawner.MoveToWorld(location, townCrierSpawner.Map);
                            patched++;
                        }
                    }
                }

                #endregion Spawn GypsySeers near existing TownCrier spawners on Felucca

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV235

        #region PatchV236

        private static int? PatchV236(int patchid)
        {
            if (AllShards() && !LoginServer(quiet: true))
            {
                int patched = 0;
                EchoOut("One-time to patch KeyGenerator.bin (rename).", ConsoleColor.Magenta);

                string newPath = "Saves/KeyGenerator.bin";
                string oldPath = "Saves/StartingLootMonitor.bin";

                try
                {
                    if (File.Exists(oldPath))
                    {
                        // If a new-format file already exists, prefer it and just drop the legacy one.
                        if (File.Exists(newPath))
                        {
                            EchoOut("KeyGenerator.bin already exists; deleting legacy StartingLootMonitor.bin.", ConsoleColor.Magenta);
                            File.Delete(oldPath);
                        }
                        else
                        {
                            EchoOut("Renaming StartingLootMonitor.bin -> KeyGenerator.bin.", ConsoleColor.Magenta);
                            File.Move(oldPath, newPath);
                            patched++;
                        }
                    }
                    else
                    {
                        EchoOut("No legacy StartingLootMonitor.bin found; nothing to patch.", ConsoleColor.Magenta);
                    }
                }
                catch (Exception ex)
                {
                    EchoOut($"Error while renaming StartingLootMonitor.bin: {ex.Message}", ConsoleColor.Red);
                }

                EchoOut(string.Format("{0} file renamed.", patched), ConsoleColor.Magenta);
                return patched;
            }
            return null;
        }

        #endregion PatchV236

        #region PatchV237

        private static int? PatchV237(int patchid)
        {
            int patches = 0;
            CoreAI.PatchIndex bits = CoreAI.PatchIndex.PatchV237;
            // adam, 8/18/22
            // Summary: (PatchV237)
            //  1. Converted all DateTime saved to UTC.
            //  2. Converted all DateTime read to Local
            //  Problem solved: 
            //  The server runs on a computer set as UTC
            //  Our local development machines us Local time
            //  If you move a Saves folder from the server to your local development machine, all saved DateTimes would be in UTC (would mess with debugging DateTime issues, e.g, expirations, etc.)
            //  By explicitly converting to/from UTC, we can safely move Saves from our server to local, and even from local to server. (should we even need to patch something locally.)
            //  PatchV237:
            //  The first time the server is run, this bit will not be set, and all reads will read as Local time (the old default.)
            //  After the first run, (and a save to UTC) this bit will have been set (below). Once set, all future reads will be UTC
            //  When can we remove this code. After we have sufficient backups, we can remove the check in all DateTime *readers* after 9/15/22
            if (AllShards())
            {
                EchoOut(string.Format("Patching all DateTime saves during this run session."), ConsoleColor.Magenta);
                patches++;

                SetDynamicPatch(bits);
                return patches;
            }
            return null;
        }

        #endregion PatchV237

        #region PatchV238

        private static int? PatchV238(int patchid)
        {   // respawn the world now
            CoreAI.PatchIndex bits = CoreAI.PatchIndex.PatchV238;

            if (AllShards())
            {
                LogPatch(bits);
                EchoOut("One-time patch to respawn the world. Respawning...", ConsoleColor.Magenta);

                int patched = 0;

                List<Spawner> spawners = new();
                double nextspawn = 0.5;

                foreach (Item item in World.Items.Values)
                {
                    if (item is Spawner s && s.Deleted == false && s.Running)
                    {
                        // based on our spawner/shard config, should this spawner be respawned?
                        if (Spawner.ShouldShardEnable(s))
                        {
                            patched++;
                            s.ScheduleRespawn = true;
                        }
                    }
                }

                EchoOut(
                    string.Format(
                        "{0} Spawners scheduled. Spawning will complete in {1:0.00} seconds.",
                        patched,
                        nextspawn),
                    ConsoleColor.Magenta);

                return patched;
            }

            return null;
        }

        #endregion PatchV238

        #region PatchV239

        private static int? PatchV239(int patchid)
        {

            if (AllShards() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                patched = ReservedNames.Seed();

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV239

        #region PatchV240

        private static int? PatchV240(int patchid)
        {

            if (Core.MigratePatchHistory && !LoginServer(quiet: true))
            {
                int patched = 0;

                PatchComplete(CoreAI.PatchIndex.PatchV126, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV187, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV191, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV192, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV193, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV204, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV207, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV212, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV214, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV215, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV216, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV217, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV218, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV219, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV220, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV221, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV222, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV224, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV225, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV226, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV227, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV228, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV229, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV230, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV231, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV233, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV237, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV238, -1); patched++;
                PatchComplete(CoreAI.PatchIndex.PatchV239, -1); patched++;

                ClearDynamicPatch(CoreAI.PatchIndex.PatchV235);
                patched++;

                EchoOut(
                    "Patch history migration complete.",
                    ConsoleColor.Magenta);

                return patched;
            }

            return null;
        }

        #endregion PatchV240

        #region PatchV241

        private static int? PatchV241(int patchid)
        {

            if (AllShards())
            {
                int patched = 0;

                string source = Path.Combine(Core.SavesDirectory, "AngelIsland");
                string destination = Path.Combine(Core.SavesDirectory, Core.Server);

                if (Directory.Exists(source))
                {
                    string[] files = Directory.GetFiles(source);
                    List<string> conflicts = new List<string>();

                    //
                    // Preflight
                    //
                    // Make sure none of the files we're about to migrate
                    // already exist in the destination.
                    //
                    foreach (string file in files)
                    {
                        string target = Path.Combine(
                            destination,
                            Path.GetFileName(file));

                        if (File.Exists(target))
                            conflicts.Add(target);
                    }

                    if (conflicts.Count > 0)
                    {
                        EchoOut(
                            "PatchV241: Save migration aborted. Destination file conflict(s) detected:",
                            ConsoleColor.Red);

                        foreach (string conflict in conflicts)
                            EchoOut("  " + conflict, ConsoleColor.Red);

                        return patched;
                    }

                    //
                    // Migration
                    //
                    Directory.CreateDirectory(destination);

                    bool moveFailed = false;

                    foreach (string file in files)
                    {
                        string target = Path.Combine(
                            destination,
                            Path.GetFileName(file));

                        try
                        {
                            File.Move(file, target);
                            patched++;
                        }
                        catch (Exception ex)
                        {
                            moveFailed = true;

                            EchoOut(
                                string.Format(
                                    "PatchV241: Unable to move '{0}' to '{1}': {2}",
                                    file,
                                    target,
                                    ex.Message),
                                ConsoleColor.Red);
                        }
                    }

                    //
                    // Only remove the old directory if every file moved.
                    //
                    if (!moveFailed)
                    {
                        try
                        {
                            Directory.Delete(source);
                        }
                        catch (Exception ex)
                        {
                            EchoOut(
                                string.Format(
                                    "PatchV241: Files migrated, but unable to remove '{0}': {1}",
                                    source,
                                    ex.Message),
                                ConsoleColor.Yellow);
                        }
                    }
                    else
                    {
                        EchoOut(
                            string.Format(
                                "PatchV241: Migration incomplete. {0} has been left in place.",
                                source),
                            ConsoleColor.Red);
                    }
                }

                EchoOut(
                    string.Format(
                        "Data migration complete. {0} file{1} moved from Saves\\AngelIsland to Saves\\{2}.",
                        patched,
                        patched == 1 ? "" : "s",
                        Core.Server),
                    ConsoleColor.Magenta);

                return patched;
            }

            return null;
        }

        #endregion PatchV241

        #region PatchV242

        private static int? PatchV242(int patchid)
        {

            if (AllShards())
            {
                int patched = 0;

                // Establish the default login-server visibility for all game shards.
                //
                // Administrative is intentionally not represented by a visibility
                // feature bit. It remains Owner-IP-only by design.

                // Public shards
                CoreAI.SetDynamicFeature(CoreAI.FeatureBits.AngelIslandVisible);
                patched++;

                CoreAI.SetDynamicFeature(CoreAI.FeatureBits.SiegePerilousVisible);
                patched++;

                CoreAI.SetDynamicFeature(CoreAI.FeatureBits.MortalisVisible);
                patched++;

                CoreAI.SetDynamicFeature(CoreAI.FeatureBits.SeasonsVisible);
                patched++;

                // Non-public shards
                CoreAI.ClearDynamicFeature(CoreAI.FeatureBits.TestCenterVisible);
                patched++;

                CoreAI.ClearDynamicFeature(CoreAI.FeatureBits.UpheavalVisible);
                patched++;

                EchoOut(
                    "Shard visibility initialized: Angel Island, Siege Perilous, Mortalis, " +
                    "and UO Seasons visible; Test Center and Upheaval hidden; " +
                    "Administrative remains Owner-only.",
                    ConsoleColor.Magenta);

                return patched;
            }

            return null;
        }

        #endregion PatchV242

        #region PatchV243

        private static int? PatchV243(int patchid)
        {

            if (Upheaval() && !LoginServer(quiet: true))
            {
                int patched = 0;

                #region Begin Implementation

                #region Configure CreatureAllegiance (Global)

                if (AlignmentConfig.CreatureAllegiance != CreatureAllegiance.Global)
                {
                    AlignmentConfig.CreatureAllegiance = CreatureAllegiance.Global;
                    patched++;
                }

                #endregion Configure CreatureAllegiance (Global)

                #region Configure Orcish Invasion

                bool territoriesConfigured = TerritorySystem.AreTerritoriesConfigured();

                // Tear down existing Orcish Invasion.
                if (territoriesConfigured)
                {
                    TerritorySystem.TearDownTerritories(null);
                    TerritoryConfig.Enabled = false;
                }

                // Re-establish Orcish Invasion for Upheaval.
                TerritoryConfig.Enabled = true;
                TerritorySystem.SetupTerritories(null);

                #endregion Configure Orcish Invasion

                #region Remove GypsySeer spawners from Felucca

                foreach (Item item in World.Items.Values)
                {
                    if (item is Spawner spawner &&
                        !spawner.Deleted &&
                        spawner.Map == Map.Felucca &&
                        spawner.Spawns("GypsySeer"))
                    {
                        spawner.Delete();
                        patched++;
                    }
                }

                #endregion Remove GypsySeer spawners from Felucca

                #region Spawn GypsySeers near existing TownCrier spawners on Felucca

                if (!DoAnySpawnersSpawn("GypsySeer", Map.Felucca))
                {
                    List<Spawner> townCrierSpawners = new List<Spawner>();

                    foreach (Item item in World.Items.Values)
                    {
                        if (item is Spawner spawner &&
                            !spawner.Deleted &&
                            spawner.Running &&
                            spawner.Map == Map.Felucca &&
                            spawner.Spawns("TownCrier"))
                        {
                            if (TerritorySystem.FindDistrict(spawner.Region.Name) != null)
                                townCrierSpawners.Add(spawner);
                        }
                    }

                    foreach (Spawner townCrierSpawner in townCrierSpawners)
                    {
                        // Make the patch safe to run more than once.
                        if (HasNearbyGypsySeerSpawner(
                            townCrierSpawner.Location,
                            townCrierSpawner.Map,
                            5))
                        {
                            continue;
                        }

                        Point3D location = FindNearbySpawnLocation(
                            townCrierSpawner.Location,
                            townCrierSpawner.Map,
                            2);

                        Spawner seerSpawner = new Spawner
                        {
                            ObjectNamesRaw = new ArrayList { "GypsySeer" },
                            HomeRange = 5,
                            MinDelay = TimeSpan.FromMinutes(30),
                            MaxDelay = TimeSpan.FromMinutes(60),
                            Running = true,
                            ScheduleRespawn = true
                        };

                        seerSpawner.MoveToWorld(location, townCrierSpawner.Map);
                        patched++;
                    }
                }

                #endregion Spawn GypsySeers near existing TownCrier spawners on Felucca

                #endregion End Implementation

                return patched;
            }

            return null;
        }

        #endregion PatchV243

        #region PatchV244
        private static int? PatchV244(int patchid)
        {

            if ((Seasons() || Upheaval()) && !LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                // Restore authoritative guardedness from Data/StaticRegions.xml.
                // TerritoryControl previously disabled guards without preserving
                // the original RegionFlag.EnableGuards state.
                List<StaticRegion> liveRegions = new List<StaticRegion>(StaticRegion.XmlDatabase);

                XmlDocument xmlDoc = new XmlDocument();
                xmlDoc.Load(StaticRegion.DataFileName);

                XmlElement xmlRoot = xmlDoc["StaticRegions"];

                if (xmlRoot == null)
                {
                    Utility.Monitor.WriteLine("[PatchV244] StaticRegions root not found.");
                    return patched;
                }

                foreach (XmlElement xmlElem in xmlRoot.GetElementsByTagName("region"))
                {
                    if (xmlElem.GetAttribute("type") != "StaticRegion")
                        continue;

                    // Load the authoritative Data definition into a detached region.
                    StaticRegion dataRegion = new StaticRegion();
                    dataRegion.Load(xmlElem);

                    int index = liveRegions.FindIndex(r =>
                        r.Map == dataRegion.Map &&
                        Insensitive.Equals(r.Name, dataRegion.Name));

                    if (index == -1)
                        continue;

                    StaticRegion liveRegion = liveRegions[index];

                    bool dataGuarded =
                        dataRegion.GetFlag(RegionFlag.EnableGuards);

                    bool liveGuarded =
                        liveRegion.GetFlag(RegionFlag.EnableGuards);

                    if (liveGuarded != dataGuarded)
                    {
                        liveRegion.SetFlag(
                            RegionFlag.EnableGuards,
                            dataGuarded);

                        patched++;

                        Utility.Monitor.WriteLineFormat(
                            "[PatchV244] Restored guardedness: {0} | {1} -> {2}",
                            liveRegion.Map,
                            liveRegion.Name,
                            dataGuarded ? "Guarded" : "Unguarded");
                    }

                    // Prevent a duplicate Map+Name definition from matching
                    // this same live region a second time.
                    liveRegions.RemoveAt(index);
                }

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV244

        #region PatchV245
        private static int? PatchV245(int patchid)
        {
            // every shard, the login server too: InvasionPersistence is a persistence item, in every world (11/7/26)
            {
                int patched = 0;
                #region Begin Implementation

                ScrubReport report = WorldScrubber.Scrub(
                    new string[]
                    {
                        "Server.Engines.Invasion.InvasionPersistence",
                        "Server.Engines.Invasion.InvasionSpawner",
                        "Server.Engines.Invasion.UndeadInvasionConsole",
                        "Server.Engines.Invasion.TheGuardianConsole",

                        "Server.Engines.Invasion.TheGuardian",
                        "Server.Engines.Invasion.TheGuardianTentacles",
                        "Server.Engines.Invasion.WraithRiderMage",
                        "Server.Engines.Invasion.WraithRiderWarrior"
                    });

                foreach (ScrubTypeResult type in report.Types)
                    patched += type.ItemRecordsRemoved + type.MobileRecordsRemoved;

                #endregion End Implementation
                return patched;
            }
        }
        #endregion PatchV245

        #region PatchV246
        private static int? PatchV246(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                // Old saves can now load the restored Wild Hunt classes. Scrub only types still missing.
                string[] retired = new string[]
                {
                    "Server.Mobiles.WildHunt.Astrid",
                    "Server.Mobiles.WildHunt.Bjorn",
                    "Server.Mobiles.WildHunt.Brynhild",
                    "Server.Mobiles.WildHunt.Odin",
                    "Server.Mobiles.WildHunt.WildHuntWarrior",
                    "Server.Mobiles.WildHunt.WildHuntMage",
                    "Server.Mobiles.WildHunt.WildHuntHorse",
                    "Server.Mobiles.WildHunt.WildHuntCharger",
                    "Server.Mobiles.WildHunt.Sleipnir",
                    "Server.Mobiles.WildHunt.OdinRaven",
                    "Server.Mobiles.WildHunt.FallenSoldier"
                }.Where(name => ScriptCompiler.FindTypeByFullName(name) == null).ToArray();

                if (retired.Length == 0)
                    return 0;

                ScrubReport report = WorldScrubber.Scrub(retired);

                foreach (ScrubTypeResult type in report.Types)
                    patched += type.ItemRecordsRemoved + type.MobileRecordsRemoved;

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV246

        #region PatchV247
        private static int? PatchV247(int patchid)
        {

            if (AllShards() && !LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Remove retired Wild Hunt spawn entries
                // PatchV246 scrubbed the persisted Wild Hunt objects before World.Load, but surviving spawners
                //  (including EventSpawners) may still name those types in their spawn lists.
                // Only the retired names are removed: a whole entry when all of its ':' alternatives are retired
                //  (with its count slot in multi/Nerun's mode), otherwise just the retired alternatives.
                //  Spawners are never deleted; one left with no entries is reported (and simply spawns nothing).
                // Names are matched as spawners have resolved them: short or fully-qualified, ignoring case.
                //  A name that still resolves (SpawnerType.GetType) is never removed.
                HashSet<string> retired = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string name in new string[] { "Astrid", "Bjorn", "Brynhild", "Odin", "OdinRaven", "Sleipnir",
                    "WildHuntCharger", "WildHuntHorse", "WildHuntMage", "WildHuntWarrior", "FallenSoldier" })
                {
                    retired.Add(name);
                    retired.Add("Server.Mobiles.WildHunt." + name);
                }

                int spawners = 0, emptied = 0;
                foreach (Item item in World.Items.Values)
                    if (item is Spawner spawner && spawner.ObjectNamesRaw != null && spawner.ObjectNamesRaw.Count > 0)
                    {
                        ArrayList names = new ArrayList();
                        List<int> removedSlots = new List<int>();
                        int removed = 0;

                        for (int ix = 0; ix < spawner.ObjectNamesRaw.Count; ix++)
                        {
                            if (spawner.ObjectNamesRaw[ix] is not string entry)
                            {
                                names.Add(spawner.ObjectNamesRaw[ix]);
                                continue;
                            }

                            string[] tokens = entry.Split(':', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                            List<string> keep = new List<string>();
                            foreach (string token in tokens)
                                if (retired.Contains(token) && SpawnerType.GetType(token) == null)
                                    removed++;
                                else
                                    keep.Add(token);

                            if (keep.Count == tokens.Length)
                                names.Add(entry);                           // nothing retired: keep the entry verbatim
                            else if (keep.Count > 0)
                                names.Add(string.Join(":", keep));          // keep the surviving alternatives
                            else
                                removedSlots.Add(ix);                       // the entire entry was Wild Hunt
                        }

                        if (removed == 0)
                            continue;

                        string before = string.Format("[{0}] counts [{1}]", string.Join(", ", spawner.ObjectNamesRaw.Cast<object>()), spawner.Counts);

                        // multi/Nerun's spawners keep one count slot per entry
                        if (removedSlots.Count > 0 && (spawner.ModeMulti || spawner.ModeNeruns))
                        {
                            List<string> slots = spawner.Counts.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                            for (int i = removedSlots.Count - 1; i >= 0; i--)
                                if (removedSlots[i] < slots.Count)
                                    slots.RemoveAt(removedSlots[i]);

                            spawner.WipeSlots();
                            if (slots.Count > 0)
                                spawner.Counts = string.Join(", ", slots);
                        }

                        spawner.ObjectNamesRaw = names;                     // setter stops the timer if no entries remain

                        spawners++;
                        patched += removed;
                        if (names.Count == 0)
                            emptied++;

                        EchoOut(string.Format("{0} at {1} ({2}): {3} => [{4}] counts [{5}]{6}",
                            spawner, spawner.Location, spawner.Map, before, string.Join(", ", names.Cast<object>()), spawner.Counts,
                            names.Count == 0 ? " (no entries left; spawner kept)" : ""), ConsoleColor.Magenta);
                    }

                EchoOut(string.Format("{0} retired Wild Hunt spawn name(s) removed from {1} spawner(s); {2} spawner(s) left with no entries.",
                    patched, spawners, emptied), ConsoleColor.Magenta);
                #endregion Remove retired Wild Hunt spawn entries

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV247

        #region PatchV248
        private static int? PatchV248(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                // PreWorldLoad: remove the persisted objects of the retired Kin Ransom feature from the cold world save.
                ScrubReport report = WorldScrubber.Scrub(
                    new string[]
                    {
                        "Server.KinRansomAES",
                        "Server.Items.KinRansomChest"
                    });

                foreach (ScrubTypeResult type in report.Types)
                    patched += type.ItemRecordsRemoved + type.MobileRecordsRemoved;

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV248

        #region PatchV249
        private static int? PatchV249(int patchid)
        {

            if (Upheaval() && !LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Fortify and newbie Orcish Kin Masks
                // Since r1162, Upheaval character creation gives the starting mask the same x10 durability
                //  boost as the rest of the starting equipment (400-500 HP). Bring all existing masks to parity:
                //  boost the ones that need it, and newbie the ones that are not already protected.
                // Masks still held by uncontrolled creatures (NPC spawn loot) are left alone so they still drop.
                // A mask is unboosted when MaxHitPoints <= InitMaxHits (constructed at 40-50, wear only lowers it).
                //  A boosted mask starts at 400+, and its MaxHitPoints only falls after its HitPoints reach 0
                //  (masks cannot be repaired), so an unboosted mask must also have HitPoints > 0.
                //  Anything else (boosted, worn out, or staff-edited) is not boosted, so a rerun changes nothing.
                // Both values are scaled by 10, which is the starting-equipment boost for an unworn mask and keeps
                //  the wear proportion on a worn one (no free repair).
                // A mask needs newbie unless it is already both unstealable and unlootable (Newbied, Blessed,
                //  SiegeBlessed), so stronger protection is never downgraded.
                const int multiplier = 10;
                const LootType protectedFlags = LootType.UnStealable | LootType.UnLootable;
                int boosted = 0, newbied = 0, wornOut = 0;

                foreach (Item item in World.Items.Values)
                {
                    if (item is not OrcishKinMask mask || mask.Deleted)
                        continue;

                    if (mask.RootParent is BaseCreature bc && !bc.Controlled)
                        continue;

                    bool changed = false;

                    if (mask.MaxHitPoints > 0 && mask.MaxHitPoints <= mask.InitMaxHits)
                    {
                        if (mask.HitPoints > 0)
                        {
                            int hits = Math.Min(mask.HitPoints, mask.MaxHitPoints);
                            mask.MaxHitPoints = mask.MaxHitPoints * multiplier;
                            mask.HitPoints = hits * multiplier;
                            boosted++;
                            changed = true;
                        }
                        else
                            wornOut++;      // worn out: cannot prove it was never boosted
                    }

                    if ((mask.LootType & protectedFlags) != protectedFlags)
                    {
                        mask.LootType = LootType.Newbied;
                        newbied++;
                        changed = true;
                    }

                    if (changed)
                        patched++;
                }

                EchoOut(string.Format("{0} Orcish Kin Mask(s) updated: {1} fortified, {2} newbied; {3} worn-out mask(s) not fortified.",
                    patched, boosted, newbied, wornOut), ConsoleColor.Magenta);
                #endregion Fortify and newbie Orcish Kin Masks

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV249

        #region PatchV250
        private static int? PatchV250(int patchid)
        {

            if (!AngelIsland(quiet: true) && !LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Unlock the Wrong SecretDungeonDoor at 5679 520
                // The old BasePrisonerCamp.ManageLockTick() locked every BaseDoor within 6 tiles of the guard, so the
                //  WrongExecuteNoble camp at 5680 523 also locked this unrelated secret door (on both facets).
                //  Fixed in BasePrisonerCamp (only the camp's own BarredMetalDoors). Angel Island, which does not
                //  have the prisoner camps, shows the intended state: Locked == false. Only Locked is restored.
                Point3D location = new Point3D(5679, 520, 0);
                foreach (Map map in new Map[] { Map.Felucca, Map.TestCenter /*Trammel*/ })
                    foreach (Item item in FindItemsAt(location, map))
                        if (item is SecretDungeonDoor door && door.Locked)
                        {
                            door.Locked = false;
                            patched++;
                            EchoOut(string.Format("Unlocked {0} at {1} ({2}).", door, door.Location, door.Map), ConsoleColor.Magenta);
                        }
                #endregion Unlock the Wrong SecretDungeonDoor at 5679 520

                #region Retarget the Wrong PortKey pad
                // The nine teleporters of the PortKey pad around the PortalManager at 5868 527 15 now all go to
                //  5700 628 0. Their old destinations differ by shard, so they are identified by the pad itself:
                //  a plain Teleporter (not a subclass) with a single destination on one of the nine pad tiles, on a
                //  facet that has the PortalManager. Only PointDest changes: Running belongs to the PortalManager,
                //  and MapDest is kept (null on Felucca, meaning the traveler's facet; Trammel on Trammel).
                Point3D padCenter = new Point3D(5868, 527, 15);
                Point3D padDest = new Point3D(5700, 628, 0);
                foreach (Map map in new Map[] { Map.Felucca, Map.TestCenter /*Trammel*/ })
                {
                    if (!FindItemsAt(padCenter, map).Any(item => item is PortalManager))
                        continue;

                    for (int x = padCenter.X - 1; x <= padCenter.X + 1; x++)
                        for (int y = padCenter.Y - 1; y <= padCenter.Y + 1; y++)
                        {
                            // the center tile's teleporter sits at z 16 (under the PortalManager), the rest at z 15
                            Point3D tile = new Point3D(x, y, (x == padCenter.X && y == padCenter.Y) ? 16 : 15);
                            foreach (Item item in FindItemsAt(tile, map))
                                if (item.GetType() == typeof(Teleporter) && item is Teleporter tp && tp.PointDest != padDest
                                    && tp.PointDest2 == Point3D.Zero && tp.PointDest3 == Point3D.Zero
                                    && tp.PointDest4 == Point3D.Zero && tp.PointDest5 == Point3D.Zero)
                                {
                                    Point3D old = tp.PointDest;
                                    tp.PointDest = padDest;
                                    patched++;
                                    EchoOut(string.Format("Retargeted {0} at {1} ({2}) from {3} to {4}.", tp, tp.Location, tp.Map, old, padDest), ConsoleColor.Magenta);
                                }
                        }
                }
                #endregion Retarget the Wrong PortKey pad

                #region Reset the Wrong North SecretDungeonDoors
                // The secret doors into the east wing (5722 553) and the west wing (5652 552) carry stale key values
                //  (and the west one is locked) that no saved key matches. Restore them to the Angel Island state:
                //  unlocked, no key value. The barred prisoner gates and their camp keys are not touched.
                foreach (Point3D secretDoor in new Point3D[] { new Point3D(5722, 553, 20), new Point3D(5652, 552, 20) })
                    foreach (Map map in new Map[] { Map.Felucca, Map.TestCenter /*Trammel*/ })
                        foreach (Item item in FindItemsAt(secretDoor, map))
                            if (item is SecretDungeonDoor door && (door.Locked || door.KeyValue != 0))
                            {
                                string before = string.Format("Locked={0} KeyValue=0x{1:X8}", door.Locked, door.KeyValue);
                                door.Locked = false;
                                door.KeyValue = 0;
                                patched++;
                                EchoOut(string.Format("Reset {0} at {1} ({2}): {3} => Locked=False KeyValue=0x00000000.", door, door.Location, door.Map, before), ConsoleColor.Magenta);
                            }
                #endregion Reset the Wrong North SecretDungeonDoors

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV250

        #region PatchV251
        private static int? PatchV251(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Synchronize custom house deeds on staff-owned player vendors
                // A staff vendor's StaticDeed listing holds the price and description it was stocked with, while the
                //  deed's own Price is read from its blueprint, so listings can go stale (e.g., deeds stocked on another
                //  shard). OwnerTools.RepriceCustomHousingDeeds (shared with [RepriceHousingVendors and [PreLaunch)
                //  updates each listing in place, never touches classic house deeds, and logs and deletes deeds whose
                //  blueprint is missing (PriceError). The run, with its summary, is always written to HousingVendorSync.log.
                int repriced = OwnerTools.RepriceCustomHousingDeeds("PatchV251",
                    out int vendors, out int examined, out int invalidDeleted);
                patched = repriced + invalidDeleted;
                EchoOut(string.Format("Scanned {0} staff-owned player vendors, examined {1} custom house deeds: {2} repriced, {3} invalid deeds deleted.",
                    vendors, examined, repriced, invalidDeleted), ConsoleColor.Magenta);
                #endregion Synchronize custom house deeds on staff-owned player vendors

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV251

        #region PatchV252
        private static int? PatchV252(int patchid)
        {

            if (Upheaval() && !LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Reconcile music ownership from account GUIDs
                // Upheaval's music library came from another shard: its entries carry the composers' account GUIDs
                //  (MusicInfo.OwnerGUID) but no local owner, so MusicBoxMaintenance has zeroed their prices.
                //  PatchV184 (Mortalis only) does not apply here, and its copy scan skips every copy of a library song
                //  (RolledUpSheetMusic equality is by HashCode). MusicOwnershipReconciler binds library entries, their
                //  masters, and copies to the local character of the account with that GUID, recovers the GUID of legacy
                //  copies from a unique library match, and restores library prices from their masters. Character
                //  serials are never used as identity; unresolved and ambiguous objects are left unchanged.
                //  Rerun-safe: a second run changes nothing. Every run is written to MusicOwnership.log.
                //  If validation fails nothing is changed and the patch is left incomplete (returns null) for review.
                MusicOwnershipReconciler.Result result = MusicOwnershipReconciler.Reconcile(apply: true, "PatchV252");
                if (result.Failed)
                {
                    EchoOut(result.Summary + " See MusicOwnership.log.", ConsoleColor.Red);
                    return null;
                }
                patched = result.Changes;
                EchoOut(result.Summary, ConsoleColor.Magenta);
                #endregion Reconcile music ownership from account GUIDs

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV252

        #region PatchV253
        private static int? PatchV253(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Regenerate treasure map locations
                // The cached locations (Data\Angel Island Treasure.json) were generated with spawner anchors added without
                //  any terrain check and nearby locations validated at a Z the stored Point2D does not keep, so overland
                //  encounters and treasure chests could land in the sea, under docks, or inside buildings. The corrected
                //  generator validates every anchor and location as walkable, non-water land at GetAverageZ, uses all
                //  Felucca spawners outside Town and Guarded regions (running or not), and excludes the Moongates
                //  (and, temporarily, the Jhelom town area). Runs after the world, spawners, houses and regions are loaded.
                //  TreasureMapLocations.Regenerate writes the new file beside the old, reads it back, swaps it in (the old
                //  file is kept as .pre-PatchV253), and updates TreasureMap.Locations. Decoded treasure maps keep their
                //  chest locations. On failure nothing changes and the patch stays incomplete (returns null) to retry at
                //  the next startup. Every run is written to TreasureLocations.log.
                if (!TreasureMapLocations.Regenerate("PatchV253", out string summary))     // Generate prints the progress message
                {
                    EchoOut(summary + " See TreasureLocations.log.", ConsoleColor.Red);
                    return null;
                }
                patched = TreasureMap.Locations.Length;
                EchoOut(summary, ConsoleColor.Magenta);
                #endregion Regenerate treasure map locations

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV253

        #region PatchV254
        private static int? PatchV254(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Relocate misplaced overland NPCs
                // Overland bandits, merchants and treasure hunters spawned before PatchV253 may stand in the sea, inside
                //  buildings, or in confined spots. OverlandRelocator moves every one whose placement is invalid or
                //  uncertain to the nearest treasure map location that is itself valid (standable land, open ground
                //  reachable on foot or through a door), and moves its Home with it. Spawner-controlled and escorted NPCs,
                //  and treasure hunters whose quest has started, are exempt. Valid placements (including buildings with a
                //  reachable door) are kept. Runs after PatchV253 has regenerated the locations. Rerun-safe: a second run
                //  changes nothing. Every run is written to OverlandRelocation.log.
                Server.Engines.OverlandSpawner.OverlandRelocator.Result result = Server.Engines.OverlandSpawner.OverlandRelocator.Relocate("PatchV254");
                patched = result.Repositioned;
                EchoOut(result.Summary, result.Unresolved > 0 ? ConsoleColor.Yellow : ConsoleColor.Magenta);
                #endregion Relocate misplaced overland NPCs

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV254

        #region PatchV255
        private static int? PatchV255(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Repair legacy rolled up sheet music
                // Rolled up sheet music must play itself (Instrument == the RSM); dupes copied Instrument from their source
                //  and load with null once it is deleted. RSMs saved before songs were hashed carry HashCode 0. LegacyRsmRepair
                //  (Patches201_300/LegacyRsmRepair.cs) sets Instrument = the RSM, and stores the song hash ManuscriptPaper computes
                //  (algorithm unchanged) only when no repository key, music box list, ownership GUID or hash collision is
                //  involved. Compositionless RSMs keep hash 0; nonzero hashes, repository keys and ownership are never
                //  changed; ambiguous RSMs are reported and left. Rerun-safe: a second run changes nothing. Every run is
                //  written to LegacyRsmRepair.log, the repairs with their previous values to LegacyRsmRepair.applied.
                //  If the plan cannot be completed nothing is changed and the patch is left incomplete (returns null).
                //  The protected set (sheets repaired, their library songs, masters and copies) is written to
                //  LegacyRsmRepair.protected before anything changes and checked after; a violation is flagged (red,
                //  returns null), never rolled back: the pre-migration world backup is the rollback.
                LegacyRsmRepair.Result result = LegacyRsmRepair.Run(apply: true, "PatchV255");
                if (result.Failed || result.ProtectionFailed)
                {
                    EchoOut(result.Summary + " See LegacyRsmRepair.log.", ConsoleColor.Red);
                    return null;
                }
                patched = result.Repaired;
                EchoOut(result.Summary, result.Ambiguous + result.Skipped > 0 ? ConsoleColor.Yellow : ConsoleColor.Magenta);
                #endregion Repair legacy rolled up sheet music

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV255

        #region PatchV256
        private static int? PatchV256(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Delete orphaned music virtual instruments
                // Every MusicContext creates a harp, lapharp and lute RazorInstrument in internal storage. Contexts dropped
                //  without MusicContext.Finish() (CMusicConfigCleanup before Phase 3 Stage 1, CalypsoMusicPlayer.GetMetaData)
                //  left those sets behind (Upheaval 2026-10-23: 11,002 sets). MusicOrphanCleanup deletes only complete,
                //  unreferenced sets: live session instruments are protected, and the world and the server's static fields are
                //  scanned for references before anything is deleted. If the plan cannot be completed nothing is deleted and
                //  the patch is left incomplete (returns null). The run is written to MusicOrphanCleanup.log, the deleted sets
                //  to MusicOrphanCleanup.deleted.
                MusicOrphanCleanup.Result result = MusicOrphanCleanup.Run(apply: true, "PatchV256");
                if (result.Failed)
                {
                    EchoOut(result.Summary + " See MusicOrphanCleanup.log.", ConsoleColor.Red);
                    return null;
                }
                patched = result.Deleted;
                EchoOut(result.Summary, result.ReferencedSets + result.Incomplete > 0 ? ConsoleColor.Yellow : ConsoleColor.Magenta);
                #endregion Delete orphaned music virtual instruments

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV256

        #region PatchV257
        private static int? PatchV257(int patchid)
        {

            if (!LoginServer(quiet: true) && TerritoryConfig.Enabled && TerritorySystem.Initialized)
            {
                int patched = 0;
                #region Begin Implementation

                #region Repair territory conquest flags
                // Before the 10/27 fix an Orc recapture reset a district's webs and spawners but left its zones conquered, and a
                //  conquered zone swallowed the re-cleared web's notification: the district could never be liberated again
                //  (Upheaval 2026-10-27: Vesper and Skara Brae fully re-cleared but not conquered; Britain and Jhelom with 60
                //  and 30 stale zones). TerritoryConquestRepair brings the flags into line with what has been won, silently,
                //  touching no spawner, kill, credit or ownership. The plan is recorded before anything changes (if it cannot
                //  be, nothing changes and the patch is left incomplete); after the apply a second evaluation must find
                //  nothing to change. The run is written to TerritoryConquestRepair.log.
                TerritoryConquestRepair.Result result = TerritoryConquestRepair.Run(apply: true, "PatchV257");
                if (result.Failed)
                {
                    EchoOut(result.Summary + " See TerritoryConquestRepair.log.", ConsoleColor.Red);
                    return null;
                }
                patched = result.Changes;
                EchoOut(result.Summary, result.DamagedWebs + result.Inconsistent > 0 ? ConsoleColor.Yellow : ConsoleColor.Magenta);
                #endregion Repair territory conquest flags

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV257

        #region PatchV258
        private static int? PatchV258(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region The Pumpkin King: 8 spawn levels
                // Halloween 2026: the champ at 1434 1389 0 (Felucca) plays 8 of its spawn levels, spread evenly; the boss
                //  level still runs last. MaxLevels stays GM-editable with [props.
                Point3D location = new Point3D(1434, 1389, 0);
                foreach (ChampEngine ce in ChampEngine.Instances)
                    if (!ce.Deleted && ce.Map == Map.Felucca && ce.Location == location)
                    {
                        ce.MaxLevels = 8;
                        patched++;
                    }

                if (patched == 0)
                    EchoOut(string.Format("PatchV258: no ChampEngine at {0} on Felucca; nothing changed.", location), ConsoleColor.Yellow);
                else
                    EchoOut(string.Format("PatchV258: {0} ChampEngine(s) at {1} set to MaxLevels 8.", patched, location), ConsoleColor.Magenta);
                #endregion The Pumpkin King: 8 spawn levels

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV258

        #region PatchV259
        private static int? PatchV259(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region The Pumpkin King: pumpkin patch
                // Halloween 2026: an 8x8 PumpkinPatchVine grid spawner beside the Pumpkin King champ, on Felucca and Test Center.
                //  A map that already has a grid spawner at the spot is left alone. Staff turn it off (Running) after the event.
                Point3D location = new Point3D(1436, 1395, 0);
                foreach (Map map in new Map[] { Map.Felucca, Map.TestCenter })
                {
                    if (map == null || map == Map.Internal)
                        continue;

                    bool exists = false;
                    IPooledEnumerable eable = map.GetItemsInRange(location, 0);
                    foreach (Item item in eable)
                        if (item is GridSpawner && !item.Deleted && item.X == location.X && item.Y == location.Y)
                            exists = true;
                    eable.Free();

                    if (exists)
                    {
                        EchoOut(string.Format("PatchV259: {0} already has a grid spawner at {1}; left alone.", map, location), ConsoleColor.Yellow);
                        continue;
                    }

                    GridSpawner spawner = new GridSpawner();
                    spawner.MoveToWorld(location, map);
                    spawner.ObjectNamesRaw = new ArrayList { "PumpkinPatchVine" };   // a vine with a real pumpkin on it
                    spawner.MustSteal = false;
                    spawner.GridWidth = 8;
                    spawner.GridHeight = 8;
                    spawner.Sparsity = 0.8;
                    spawner.Running = true;
                    spawner.ScheduleRespawn = true;                                 // fill the patch now (1-15 seconds)
                    patched++;
                    EchoOut(string.Format("PatchV259: pumpkin patch grid spawner placed at {0} on {1}.", location, map), ConsoleColor.Magenta);
                }
                #endregion The Pumpkin King: pumpkin patch

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV259

        #region PatchV260
        private static int? PatchV260(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region The Pumpkin King: retuned levels
                // Halloween 2026: ThePumpkinKing levels retuned in Data/ChampSpawns.xml (fewer kills, fewer alive at once). A
                //  ChampEngine keeps its own copy of the level table, so the champ at 1434 1389 0 (Felucca) re-applies the
                //  definition, and plays 5 spawn levels (0, 4, 8, 12, 15, then the boss).
                // A running champ restarts with the new levels (re-applying the definition restarts the spawn). Not done (null:
                //  runs again next start) if the shard still has the old XML.
                const int NewFirstLevelKills = 25;
                ChampDefinition? definition = ChampDefinitions.Find("ThePumpkinKing");
                ArrayList? levels = definition?.CreateLevels();
                if (definition == null || levels == null || levels.Count == 0 || ((ChampLevelData)levels[0]).m_MaxKills != NewFirstLevelKills)
                {
                    EchoOut("PatchV260: Data/ChampSpawns.xml does not have the retuned ThePumpkinKing levels; install it. Will retry next start.", ConsoleColor.Red);
                    return null;
                }

                Point3D location = new Point3D(1434, 1389, 0);
                foreach (ChampEngine ce in ChampEngine.Instances)
                    if (!ce.Deleted && ce.Map == Map.Felucca && ce.Location == location)
                    {
                        if (ce.Running)
                            EchoOut(string.Format("PatchV260: ChampEngine at {0} is running; restarting it with the new levels.", location), ConsoleColor.Yellow);

                        ce.MaxLevels = 5;                       // before the restart below, so the new run plays 5 levels
                        ce.DefinitionName = definition.Name;    // rebuild the level table from the XML (restarts a running spawn)
                        patched++;
                    }

                if (patched == 0)
                    EchoOut(string.Format("PatchV260: no ChampEngine at {0} on Felucca; nothing changed.", location), ConsoleColor.Yellow);
                else
                    EchoOut(string.Format("PatchV260: {0} ChampEngine(s) at {1}: retuned levels, MaxLevels 5.", patched, location), ConsoleColor.Magenta);
                #endregion The Pumpkin King: retuned levels

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV260
        #region PatchV261
        private static int? PatchV261(int patchid)
        {

            if (!LoginServer(quiet: true) && !Core.RuleSets.TestCenterRules() && !Core.RuleSets.EventShardRules())
            {
                int patched = 0;
                #region Begin Implementation

                #region Player history: the capture
                // The player history archive (Data/AIPlayerHistory, see OwnerTools.PlayerHistory.cs) is the record of our
                //  players. Once per live shard: upgrade the old (version 0) files, then capture every player here into this
                //  shard's file (merged: a player on file is replaced, everyone else kept), and reload the Doppelganger pool.
                //  Test Center and event shards are not captured (their players are not the shard's). Not done (null: runs
                //  again next start) if this shard's file cannot be read or written.
                List<string> report = new List<string>();
                bool done = PlayerHistory.Maintain(report);
                foreach (string line in report)
                    EchoOut("PatchV261: " + line, done ? ConsoleColor.Magenta : ConsoleColor.Red);

                if (!done)
                {
                    EchoOut("PatchV261: player history not captured. Will retry next start.", ConsoleColor.Red);
                    return null;
                }
                patched++;
                #endregion Player history: the capture

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV261
        #region PatchV262
        private static int? PatchV262(int patchid)
        {

            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Delete the tracks remasters replaced
                // Until 10/29/26, approving a remaster removed the track it replaced from the music library and left the
                //  item in internal storage. RemasterOrphanCleanup deletes those tracks (on Map.Internal, no parent, not
                //  temporary, not in the library or the review queue, the TrackID of a remastered library track or, for a
                //  track that lost its owner, its title and author; different music), each only if nothing in the world or
                //  the server's static fields references it. If the plan cannot
                //  be completed nothing is deleted and the patch is left incomplete (returns null). The run is written to
                //  RemasterOrphanCleanup.log, the deleted tracks to RemasterOrphanCleanup.deleted.
                RemasterOrphanCleanup.Result result = RemasterOrphanCleanup.Run(apply: true, "PatchV262");
                if (result.Failed)
                {
                    EchoOut(result.Summary + " See RemasterOrphanCleanup.log.", ConsoleColor.Red);
                    return null;
                }
                patched = result.Deleted;
                EchoOut(result.Summary, result.Referenced > 0 ? ConsoleColor.Yellow : ConsoleColor.Magenta);
                #endregion Delete the tracks remasters replaced

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV262
        #region PatchV263
        private static int? PatchV263(int patchid)
        {

            if (Upheaval() && !LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Enable breeding
                // Upheaval breeds creatures (11/4/26): the BreedingEnabled dynamic feature, as the Core Management Console's
                //  BreedingEnabled property sets it. Dragons breed only in the Fire dungeon region and white wyrms in Ice
                //  (Dragon.CanBreed, WhiteWyrm.CanBreed). Already on (set by hand): nothing to do.
                if (!CoreAI.IsDynamicFeatureSet(CoreAI.FeatureBits.BreedingEnabled))
                {
                    CoreAI.SetDynamicFeature(CoreAI.FeatureBits.BreedingEnabled);
                    patched++;
                }
                EchoOut(string.Format("PatchV263: breeding is enabled{0}.", patched == 0 ? " (it already was)" : ""), ConsoleColor.Magenta);
                #endregion Enable breeding

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV263

        #region PatchV264
        private static int? PatchV264(int patchid)
        {
            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                #region Repair carried-over Warlord counts
                // Before r1220 an Orc recapture kept the district's Warlord count (MiniBossesSpawned) and PatchV257 repaired
                //  only the conquest flags: the new campaign inherited the old count and spawned no earned Warlord
                //  (Upheaval 2026-11-04: Britain 45 spawned of 34 earned). A count above what has been earned can only be
                //  carried over; it is set to the earned count, and the rest of the campaign spawns its Warlords as they are
                //  earned. Nothing is spawned here. The plan is recorded to TerritoryConquestRepair.log first (if it cannot
                //  be, nothing changes and the patch is left incomplete).
                if (TerritoryConfig.Enabled && TerritorySystem.Initialized)
                {
                    List<string> lines = new List<string>();
                    int changed = TerritoryConquestRepair.RepairWarlordCounts(apply: true, "PatchV264", lines);
                    if (changed < 0)
                    {
                        EchoOut("PatchV264: the Warlord count repair could not be recorded; nothing changed. See the exception log.", ConsoleColor.Red);
                        return null;
                    }
                    foreach (string line in lines)
                        EchoOut("PatchV264: " + line, ConsoleColor.Magenta);
                    patched = changed;
                }
                #endregion Repair carried-over Warlord counts

                #region Move hemmed-in spawners
                // Spawners hemmed in by furniture and walls: a Warlord placed on one as the fallback (TryPlaceMiniBoss)
                //  could not move, or barely (WarlordSpawnTests, 2026-11-05). Moved to open floor, on Felucca and Trammel.
                //  Already moved (nothing at the old tile): nothing to do.
                //  Britain scribe (1493, 1713, 6): boxed in (bookshelf, potted plant, wall, writing desk), no step possible.
                //  Ocllo scribe (3614, 2467, 0): north and west only.
                //  Jhelom butcher (1448, 4024, 0): south only; the zone's only anchor, so every fallback there failed the rule.
                (Point3D From, Point3D To)[] moves =
                {
                    (new Point3D(1493, 1713, 6), new Point3D(1493, 1715, 6)),
                    (new Point3D(3614, 2467, 0), new Point3D(3611, 2466, 0)),
                    (new Point3D(1448, 4024, 0), new Point3D(1450, 4027, 0)),
                };
                foreach ((Point3D from, Point3D to) in moves)
                    foreach (Map map in new[] { Map.Felucca, Map.Trammel })
                        foreach (Spawner spawner in Spawner.Instances.Where(s => s != null && !s.Deleted && s.Map == map && s.Location == from).ToList())
                        {
                            spawner.MoveToWorld(to, map);
                            patched++;
                            EchoOut(string.Format("PatchV264: spawner 0x{0:X8} [{1}] on {2} moved from {3} to {4}", spawner.Serial.Value,
                                string.Join(",", spawner.ObjectNamesRaw.Cast<object>()), map, from, to), ConsoleColor.Magenta);
                        }
                #endregion Move hemmed-in spawners

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV264
        #region PatchV265
        private static int? PatchV265(int patchid)
        {
            if (!LoginServer(quiet: true))
            {
                int patched = 0;
                #region Begin Implementation

                // Music box credit (a sale's price the composer's bank box couldn't take) was never paid before 11/7/26; it
                //  is now (MusicLibrary.CollectCredits), on the shard that earned it only. The library was copied between
                //  shards, so the same records were on Upheaval, Mortalis, Seasons and Siege Perilous (2026-11-04: 20 records,
                //  80,000 gold, two composers), earned once, on Siege Perilous. Siege Perilous keeps them, paid at the
                //  composers' next music box visit; every other shard forfeits them. Every record goes to MusicCredits.log.
                bool origin = Siege(quiet: true);
                List<object> kept = new List<object>
                {
                    "PatchV265: Siege Perilous keeps the music box credit earned before 11/7/26 (it earned it); it is paid at each composer's next music box visit",
                };

                foreach (KeyValuePair<RolledUpSheetMusic, MusicLibrary.MusicInfo> kvp in MusicLibrary.Repository.ToList())
                {
                    MusicLibrary.MusicInfo info = kvp.Value;
                    if (kvp.Key == null || info == null || info.Credit == 0)
                        continue;

                    patched++;
                    if (origin)
                        kept.Add(string.Format("kept: {0:N0} for '{1}' (0x{2:X}), composer's account GUID {3}, owner {4}",
                            info.Credit, kvp.Key, kvp.Key.Serial.Value, info.OwnerGUID, info.Owner?.ToString() ?? "none"));
                    else
                        MusicLibrary.ForfeitCredit(kvp.Key, info,
                            "PatchV265: credit earned before 11/7/26 is paid only on Siege Perilous, which earned it");
                }

                if (origin && patched > 0)
                    AimsHost.Current.WriteLog(MusicLibrary.CreditLog, null, kept);

                EchoOut(string.Format("PatchV265: {0} music box credit record(s) {1} (MusicCredits.log).", patched,
                    origin ? "kept, to be paid on this shard" : "forfeited: credit is paid only on Siege Perilous"), ConsoleColor.Magenta);

                #endregion End Implementation
                return patched;
            }

            return null;
        }
        #endregion PatchV265
        #region PatchV266

        // null (retired 11/7/26: music sharing is the -sharemusic startup switch)

        #endregion PatchV266
        #region PatchV267
        private static int? PatchV267(int patchid)
        {
            int patched = 0;
            #region Begin Implementation

            // Event and Automated Event System times to true UTC (11/8/26). They were kept on the old game clock
            //  (AdjustedDateTime.GetTime(offset): UTC + the event's offset, -8 by default, plus an hour when this machine
            //  was in daylight saving) and saved unmarked, so the writer converted them as this machine's local time.
            //  Now they are UTC and compared with DateTime.UtcNow. What a saved value s means, as a UTC moment t:
            //      t = s + (this machine's base UTC offset) - (the event's offset)     (the daylight-saving hour cancels)
            //  A machine set to UTC: an event at the default -8 moves +8 h; on a Pacific machine (production, 11/8/26) it doesn't
            //  move. Assumes the world was saved on this machine (or one in the same zone): a world copied from a machine
            //  in another zone before this patch runs is corrected for this one. Every change is reported.
            //  Patches run after the world loads and before any timer ticks: nothing fired on the old values.
            TimeSpan machine = TimeZoneInfo.Local.BaseUtcOffset;
            System.Reflection.BindingFlags inst = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic
                | System.Reflection.BindingFlags.Public;
            System.Reflection.FieldInfo fStart = typeof(Event).GetField("m_EventStart", inst)!;
            System.Reflection.FieldInfo fEnd = typeof(Event).GetField("m_EventEnd", inst)!;
            System.Reflection.FieldInfo fOffset = typeof(Event).GetField("m_OffsetFromUTC", inst)!;
            System.Reflection.FieldInfo fAction = typeof(AutomatedEventSystem).GetField("m_ActionTime", inst)!;
            Dictionary<Type, List<System.Reflection.FieldInfo>> eventFields = new Dictionary<Type, List<System.Reflection.FieldInfo>>();

            EchoOut(string.Format("PatchV267: this machine's zone is {0} (base offset {1}); event times are corrected for it.",
                TimeZoneInfo.Local.Id, machine), ConsoleColor.Magenta);

            foreach (Item item in World.Items.Values.ToList())
            {
                if (item == null || item.Deleted)
                    continue;

                if (item is AutomatedEventSystem aes)
                {   // the AES kept the default offset, -8
                    TimeSpan by = machine + TimeSpan.FromHours(8);
                    if (by == TimeSpan.Zero)
                        continue;
                    aes.EventStartTime = V267Shift(aes.EventStartTime, by);
                    aes.EventEndTime = V267Shift(aes.EventEndTime, by);
                    aes.AnnounceTime = V267Shift(aes.AnnounceTime, by);
                    aes.BroadcastTime = V267Shift(aes.BroadcastTime, by);
                    aes.FinalCleanup = V267Shift(aes.FinalCleanup, by);
                    fAction.SetValue(aes, V267Shift((DateTime)fAction.GetValue(aes)!, by));
                    aes.BeginAction(TimeSpan.FromMinutes(1.0));         // its timer was set from the old action time
                    patched++;
                    EchoOut(string.Format("PatchV267: {0} 0x{1:X8}: times moved {2} h; starts {3}, ends {4}", aes.GetType().Name,
                        aes.Serial.Value, by.TotalHours, V267Shown(aes.EventStartTime), V267Shown(aes.EventEndTime)), ConsoleColor.Magenta);
                    continue;
                }

                // an Event held by this item (EventSpawner, EventTeleporter, Sungate, Moongate, FishController, ...)
                if (!eventFields.TryGetValue(item.GetType(), out List<System.Reflection.FieldInfo>? fields))
                {
                    fields = new List<System.Reflection.FieldInfo>();
                    for (Type? t = item.GetType(); t != null && t != typeof(object); t = t.BaseType)
                        foreach (System.Reflection.FieldInfo f in t.GetFields(inst | System.Reflection.BindingFlags.DeclaredOnly))
                            if (f.FieldType == typeof(Event))
                                fields.Add(f);
                    eventFields[item.GetType()] = fields;
                }

                foreach (System.Reflection.FieldInfo f in fields)
                {
                    if (f.GetValue(item) is not Event ev)
                        continue;
                    int offset = (int)fOffset.GetValue(ev)!;
                    TimeSpan by = machine - TimeSpan.FromHours(offset);
                    if (by == TimeSpan.Zero)
                        continue;
                    fStart.SetValue(ev, V267Shift((DateTime)fStart.GetValue(ev)!, by));
                    fEnd.SetValue(ev, V267Shift((DateTime)fEnd.GetValue(ev)!, by));
                    patched++;
                    EchoOut(string.Format("PatchV267: {0} 0x{1:X8} at {2} ({3}): event times moved {4} h (its offset {5}); start {6}, end {7} ({8})",
                        item.GetType().Name, item.Serial.Value, item.Location, item.Map, by.TotalHours, offset,
                        ev.EventStart, ev.EventEnd, ev.Timezone), ConsoleColor.Magenta);
                }
            }

            EchoOut(string.Format("PatchV267: {0} event(s) corrected.", patched), ConsoleColor.Magenta);

            #endregion End Implementation
            return patched;
        }
        // a saved event time moved by 'by' (MinValue / MaxValue and times within a day of them stay: they mean
        //  "not set" / "never")
        private static DateTime V267Shift(DateTime t, TimeSpan by)
        {
            if (t <= DateTime.MinValue.AddDays(1) || t >= DateTime.MaxValue.AddDays(-1))
                return t;
            return DateTime.SpecifyKind(t + by, DateTimeKind.Utc);
        }
        private static string V267Shown(DateTime utc)
        {
            return string.Format("{0} {1}", ShardClock.ToShard(utc), ShardClock.NameAt(utc));
        }
        #endregion PatchV267
        #region PatchV268
        private static int? PatchV268(int patchid)
        {
            if (!LoginServer(quiet: true))
            {
                int patched = 0, copies = 0;
                #region Begin Implementation

                // Songs credited "by MidiToAims" (11/8/26). MidiToAims wrote "# Author: MidiToAims" when the player left
                //  "Arranged by" blank (fixed: no author line, and transcribing credits the transcriber), and named a song
                //  after its MIDI file, underscores and all ("Stone_Temple_Pilots_-_Interstate_Love_Song"). Each library
                //  song (any status) credited to MidiToAims, whose owner is a player, gets the owner's name as its author and
                //  its underscores as spaces. The notes are untouched (a song's identity, here and in the shared music
                //  database, is their hash); sheet music keeps its author as it plays (RolledUpSheetMusic.KeepsItsAuthor).
                //  Copies of those songs in the world (bought, or the composer's own) are corrected the same way, matched
                //  by the notes' hash. A song whose owner isn't a player here is left alone and reported.
                Mobile? system = AimsHost.Current.SystemMobile;
                Dictionary<int, (string Title, string Author)> corrected = new Dictionary<int, (string Title, string Author)>();

                foreach (KeyValuePair<RolledUpSheetMusic, MusicLibrary.MusicInfo> kvp in MusicLibrary.Repository.ToList())
                {
                    RolledUpSheetMusic rsm = kvp.Key;
                    MusicLibrary.MusicInfo info = kvp.Value;
                    if (rsm == null || rsm.Deleted || info == null || !V268ByTool(rsm.Author))
                        continue;

                    Mobile? owner = info.Owner ?? rsm.Owner;
                    if (owner == null || owner.Deleted || !owner.Player || owner == system || string.IsNullOrWhiteSpace(owner.Name))
                    {
                        EchoOut(string.Format("PatchV268: '{0}' (0x{1:X}, {2}) is credited to MidiToAims but its owner isn't a player here; left as is.",
                            rsm.Title, rsm.Serial.Value, info.Status), ConsoleColor.Yellow);
                        continue;
                    }

                    string oldTitle = rsm.Title;
                    V268Correct(rsm, owner.Name);
                    corrected[rsm.HashCode] = (rsm.Title, rsm.Author);
                    patched++;
                    EchoOut(string.Format("PatchV268: '{0}' by MidiToAims ({1}) is now '{2}' by {3}.", oldTitle, info.Status, rsm.Title, rsm.Author),
                        ConsoleColor.Magenta);
                }

                // the library's own sheets, by reference (sheet music is equal by the notes' hash: a copy "is" the master)
                HashSet<RolledUpSheetMusic> masters = new HashSet<RolledUpSheetMusic>(MusicLibrary.Repository.Keys, ReferenceEqualityComparer.Instance);
                if (corrected.Count > 0)
                    foreach (Item item in World.Items.Values.ToList())
                        if (item is RolledUpSheetMusic copy && !copy.Deleted && V268ByTool(copy.Author)
                            && !masters.Contains(copy) && corrected.TryGetValue(copy.HashCode, out var song))
                        {
                            copy.Author = song.Author;
                            copy.Title = song.Title;
                            if (!string.IsNullOrEmpty(copy.SongName))
                                copy.SongName = V268Spaces(copy.SongName);
                            copies++;
                        }

                EchoOut(string.Format("PatchV268: {0} song(s) credited to MidiToAims corrected, and {1} cop{2} of them.", patched, copies,
                    copies == 1 ? "y" : "ies"), ConsoleColor.Magenta);

                #endregion End Implementation
                return patched + copies;
            }

            return null;
        }
        private static bool V268ByTool(string? author)
        {
            return author != null && author.Trim().Equals("MidiToAims", StringComparison.OrdinalIgnoreCase);
        }
        private static void V268Correct(RolledUpSheetMusic rsm, string author)
        {
            rsm.Author = author;
            rsm.Title = V268Spaces(rsm.Title);
            if (!string.IsNullOrEmpty(rsm.SongName))
                rsm.SongName = V268Spaces(rsm.SongName);
        }
        // a MIDI file's name as a title: underscores as spaces, one space between words (as MidiToAims's DefaultSong)
        private static string V268Spaces(string? title)
        {
            return string.Join(" ", (title ?? "").Replace('_', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }
        #endregion PatchV268
        #region PatchV269
        private static int? PatchV269(int patchid)
        {
            // Upheaval only, and only where shopkeepers can be killed: before Publish 4 they're invulnerable
            //  (Core.RuleSets.BaseVendorInvulnerability), so a banker's head can't be had.
            //
            // NOTE for the reviewer: Publish 4 also says "if a shopkeeper is killed, a new shopkeeper will appear as soon as
            //  another player approaches", which would undo a long respawn. It doesn't apply here: BaseVendor.OnDeath skips it
            //  under MortalisStyleRules (Upheaval among them), and the spawner's memory for it (Spawner.BadGuys) exists only on
            //  Siege (PUBLISH_4_SIEGE). If either changes, bankers come back early and banker heads lose their pace.
            if (LoginServer(quiet: true) || !Upheaval(quiet: true) || PublishInfo.Publish < 4)     // Upheaval's world (never the Music Conservatory's)
                return null;

            // the districts are known once the territory system has loaded; until then, try again at the next start
            if (!TerritoryConfig.Enabled || !TerritorySystem.Initialized)
                return null;

            int patched = 0;
            #region Begin Implementation

            // the bankers' pace, district by district (Patches201_300\BankerPace.cs: running banker spawners x 1 hour)
            foreach (string line in BankerPace.Apply(apply: true, out patched))
                EchoOut("PatchV269: " + line, ConsoleColor.Magenta);

            // and the bankers standing in the world replaced by bankers born armed (11/10/26: Upheaval's bankers fight)
            List<string> rearmed = new List<string>();
            patched += BankerPace.Rearm(rearmed);
            foreach (string line in rearmed)
                EchoOut("PatchV269: " + line, ConsoleColor.Magenta);

            #endregion End Implementation
            return patched;
        }
        #endregion PatchV269
        #region PatchV270
        private static int? PatchV270(int patchid)
        {
            // Where each song was composed (11/14/26): Songs.origin in the shared music database, for the website's music
            //  catalog ("composed on"; a song's home is untouched). Once, from the login server: the database is every
            //  shard's, so no shard's world is involved, and the login server is the one that publishes the catalog.
            //  The rule is [MusicShare origins' (MusicShare.ChooseOrigins): the oldest shard in the lineage (Angel Island ->
            //  Siege Perilous -> Mortalis -> Seasons -> Upheaval: each shard's world began as a copy of the one before) whose
            //  library collected at seeding (Candidates) held the song; a song collected nowhere was composed at its home.
            //  Reviewed against a copy of the database 11/14/26 (Angel Island 27, Siege Perilous 88, Mortalis 8, Upheaval
            //  9). Only origins that differ from the rule are written, so a second run changes nothing.
            //  Without a seeded database, or with no collected libraries (the rule would give every song its home), it
            //  does nothing and tries again at the next start.
            if (!LoginServer(quiet: true))
                return null;

            bool? seeded = MusicShareDatabase.IsSeeded();
            List<SongRow>? songs = seeded == true ? MusicShareDatabase.GetSongs() : null;
            List<(string Shard, SongRow Row, long LastLogin)>? candidates = seeded == true ? MusicShareDatabase.GetCandidates() : null;
            if (songs == null || candidates == null || candidates.Count == 0)
            {
                EchoOut(string.Format("PatchV270: {0}; songs' origins not set (next start).",
                    seeded == null ? "no shared music database at " + MusicShareDatabase.DatabasePath
                    : seeded == false ? "the shared music database isn't seeded"
                    : songs == null || candidates == null ? "the shared music database couldn't be read"
                    : "the shared music database has no collected libraries (Candidates)"), ConsoleColor.Yellow);
                return null;
            }

            int patched = 0;
            #region Begin Implementation

            List<(SongRow Row, string Origin, string Why)> choices = MusicShare.ChooseOrigins(songs, candidates);
            List<(int, string)> changed = choices.Where(c => c.Row.Origin != c.Origin).Select(c => (c.Row.Hash, c.Origin)).ToList();
            if (changed.Count > 0)
            {
                patched = MusicShareDatabase.SetOrigins(changed);
                if (patched < 0)
                {
                    EchoOut("PatchV270: the shared music database couldn't be written; songs' origins not set (next start).", ConsoleColor.Red);
                    return null;
                }
            }
            string summary = string.Format("PatchV270: where each song was composed: {0} songs ({1}); {2} set.", choices.Count,
                string.Join(", ", choices.GroupBy(c => c.Origin).Select(g => MusicShare.ShardName(g.Key) + " " + g.Count())), patched);
            EchoOut(summary, ConsoleColor.Magenta);
            AimsHost.Current.WriteLog(MusicShare.LogFile, null, new object[] { summary });

            #endregion End Implementation
            return patched;
        }
        #endregion PatchV270
        #region PatchV271
        private static int? PatchV271(int patchid)
        {
            // Server list visibility, the same on every shard (11/17/26): the login server's bits decide what players are
            //  offered, and every shard keeps the same settings so any of them can serve the list. Every game shard is
            //  visible, the Angel Island Music Conservatory among them; Test Center is hidden (-uotc stays available, it is
            //  just not advertised). Administrative has no visibility bit: it stays Owner only, as it always was
            //  (ServerList.EventSink_ServerList). Owner accounts see every shard whatever the bits say.
            //  Replaces PatchV242's starting settings (Test Center and Upheaval hidden) on shards where it ran.
            if (!AllShards())
                return null;

            int patched = 0;
            #region Begin Implementation

            CoreAI.FeatureBits[] visible =
            {
                CoreAI.FeatureBits.AngelIslandVisible,
                CoreAI.FeatureBits.SiegePerilousVisible,
                CoreAI.FeatureBits.MortalisVisible,
                CoreAI.FeatureBits.SeasonsVisible,
                CoreAI.FeatureBits.UpheavalVisible,
                CoreAI.FeatureBits.MusicConservatoryVisible,
            };
            foreach (CoreAI.FeatureBits bit in visible)
            {
                if (!CoreAI.IsDynamicFeatureSet(bit))
                {
                    CoreAI.SetDynamicFeature(bit);
                    patched++;
                }
            }
            if (CoreAI.IsDynamicFeatureSet(CoreAI.FeatureBits.TestCenterVisible))
            {
                CoreAI.ClearDynamicFeature(CoreAI.FeatureBits.TestCenterVisible);
                patched++;
            }

            EchoOut(string.Format("PatchV271: server list visibility: Angel Island, Siege Perilous, Mortalis, UO Seasons, " +
                "Upheaval and the Angel Island Music Conservatory visible; Test Center hidden; Administrative Owner only " +
                "({0} changed).", patched), ConsoleColor.Magenta);

            #endregion End Implementation
            return patched;
        }
        #endregion PatchV271
        #region PatchV272
        private static int? PatchV272(int patchid)
        {
            // Family-wide names (11/17/26): the shared registry (NameRegistry, C:\AIDB\names.db) starts with the names as
            //  they are, every owner keeping its own, even where several accounts have the same name (grandfathered). Each
            //  player shard adds its own (its accounts' characters and reserved names); the Login Server adds the player
            //  history archive's (old players, owner unknown: nobody may take those names until staff assign them). The
            //  placeholder ("Generic Player") and the junk Adam approved are left out. Test Center and event shards don't
            //  take part. A registry that can't be written: not done, tried at the next start (new names are refused
            //  meanwhile: the check fails closed).
            List<NameRegistry.AuditRow> rows;
            string from;
            if (LoginServer(quiet: true))
            {
                rows = NameRegistry.ArchiveNames();
                from = "the player history archive";
            }
            else if (NameRegistry.Enforced)
            {
                rows = NameRegistry.ShardNames();
                from = Core.Server;
            }
            else
                return null;

            #region Begin Implementation
            int added = NameRegistry.Seed(rows);
            if (added < 0)
            {
                EchoOut(string.Format("PatchV272: the name registry ({0}) couldn't be written: names not seeded (next start).", NameRegistry.DatabasePath), ConsoleColor.Red);
                return null;
            }
            EchoOut(string.Format("PatchV272: family-wide names: {0} name rows from {1} added to {2} ({3} seen; the placeholder and junk left out).",
                added, from, NameRegistry.DatabasePath, rows.Count), ConsoleColor.Magenta);
            #endregion End Implementation
            return added;
        }
        #endregion PatchV272
        #region PatchV273
        private static int? PatchV273(int patchid)
        {
            // The Music Conservatory's opening (11/18/26): its world is a copy of Siege Perilous's, and its players' banks
            //  are full, so the composer's kit (CharacterCreation.FillBankbox, what a new character gets here) wouldn't
            //  fit. Each player's bank (staff skipped, and any bank box not worn by its player) goes, as it is, into a
            //  crate held in internal storage (IsIntMapStorage: the cron's cleanup leaves it alone), a claim ticket for
            //  it goes in the backpack, and the bank gets the kit. The ticket, used inside a house its owner owns or
            //  co-owns, delivers the crate there (ClaimTicket). Each crate is logged (Bank Claims.log).
            if (!MusicConservatory())
                return null;

            int patched = 0;
            #region Begin Implementation
            int crates = 0, items = 0;
            using (LogHelper logger = new LogHelper(ClaimTicket.LogName, false, true))
            {
                foreach (Mobile m in World.Mobiles.Values.ToArray())
                {
                    if (m is not PlayerMobile pm || pm.Deleted || pm.AccessLevel > AccessLevel.Player)
                        continue;
                    if (pm.FindItemOnLayer(Layer.Bank) is not BankBox bank || bank.Parent != pm)
                        continue;

                    if (bank.Items.Count > 0)
                    {
                        LargeCrate crate = new LargeCrate();
                        crate.Name = string.Format("the contents of {0}'s bank", pm.Name);
                        foreach (Item item in bank.Items.ToArray())
                            crate.DropItem(item);
                        crate.MoveToIntStorage();

                        ClaimTicket ticket = new ClaimTicket(pm, crate);
                        if (pm.Backpack != null)
                            pm.Backpack.DropItem(ticket);
                        else
                            pm.AddToBackpack(ticket);

                        crates++;
                        items += crate.TotalItems;
                        logger.Log(LogType.Text, string.Format("PatchV273: {0} ({1}): {2} items into crate {3}, ticket {4}",
                            pm.Name, (pm.Account as Account)?.Username ?? "no account",
                            crate.TotalItems, crate.Serial, ticket.Serial));
                    }

                    CharacterCreation.FillBankbox(pm);
                    patched++;
                }
            }
            EchoOut(string.Format("PatchV273: Music Conservatory banks: {0} players given the composer's kit; {1} banks ({2} items) " +
                "held in claim crates, a claim ticket in each backpack (log: {3}).", patched, crates, items, ClaimTicket.LogName), ConsoleColor.Magenta);
            #endregion End Implementation
            return patched;
        }
        #endregion PatchV273
        #region PatchV274
        private static int? PatchV274(int patchid)
        {
            // Before the world loads (11/18/26): the Music Conservatory's world is a copy of Siege Perilous's, and so is
            //  its folder: it starts without Siege's logs. Logs is emptied, PatchHistory.log kept (the readable record of
            //  the patches this world has had; the patch state itself is in CoreAI.xml), and LogArchiveQueue (production's
            //  log rotation) too. Runs before PatchV273, so its Bank Claims.log stays. Production only: never on a
            //  development machine (Core.Development).
            if (Core.Development || !MusicConservatory())
                return null;

            int patched = 0;
            #region Begin Implementation
            string[] keep = { "PatchHistory.log" };
            foreach (string folder in new[] { Core.LogsDirectory, Path.Combine(Core.ExeDirectory, "LogArchiveQueue") })
            {
                int files = 0, skipped = 0;
                long bytes = 0;
                if (Directory.Exists(folder))
                {
                    foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories))
                    {
                        if (string.Equals(Path.GetDirectoryName(file), folder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)
                            && keep.Contains(Path.GetFileName(file), StringComparer.OrdinalIgnoreCase))
                            continue;
                        try
                        {
                            long size = new FileInfo(file).Length;
                            File.Delete(file);
                            files++;
                            bytes += size;
                        }
                        catch (Exception)
                        {
                            skipped++;      // held open by the server
                        }
                    }
                    // the emptied subfolders (deepest first)
                    foreach (string dir in Directory.GetDirectories(folder, "*", SearchOption.AllDirectories).OrderByDescending(d => d.Length))
                    {
                        try
                        {
                            if (!Directory.EnumerateFileSystemEntries(dir).Any())
                                Directory.Delete(dir);
                        }
                        catch (Exception) { }
                    }
                }
                patched += files;
                EchoOut(string.Format("PatchV274: {0}: {1} files deleted ({2:N1} MB){3}.", folder, files, bytes / 1048576.0,
                    skipped > 0 ? string.Format(", {0} held open and skipped", skipped) : ""), ConsoleColor.Magenta);
            }
            #endregion End Implementation
            return patched;
        }
        #endregion PatchV274
        #region PatchV275
        private static int? PatchV275(int patchid)
        {
            // Names cleanup (11/18/26): the family-wide registry (NameRegistry, C:/AIDB/names.db) is the only list of
            //  names. The per-shard Reserved Names (ReservedNames.cs) is no longer loaded, saved or asked, and PatchV272
            //  already copied every entry into the registry. Its file is renamed, not deleted, so it can be read again.
            if (!AllShards())
                return null;

            int patched = 0;
            #region Begin Implementation
            string folder = Path.Combine(Core.ExeDirectory, "Saves", "Accounts");
            string file = Path.Combine(folder, "Reserved Names.json");
            if (File.Exists(file))
            {
                string retired = Path.Combine(folder, "Reserved Names.retired.json");
                if (File.Exists(retired))
                    retired = Path.Combine(folder, string.Format("Reserved Names.retired-{0:yyyyMMdd-HHmmss}.json", DateTime.UtcNow));
                long bytes = new FileInfo(file).Length;
                File.Move(file, retired);
                patched = 1;
                EchoOut(string.Format("PatchV275: the per-shard Reserved Names is retired: {0} ({1:N0} bytes) renamed {2}; names are kept family-wide.",
                    file, bytes, Path.GetFileName(retired)), ConsoleColor.Magenta);
            }
            else
                EchoOut("PatchV275: no per-shard Reserved Names here; names are kept family-wide.", ConsoleColor.Magenta);
            #endregion End Implementation
            return patched;
        }
        #endregion PatchV275
        #region PatchV276
#pragma warning disable CS0618 // the old ban flag and tags: read here once, never again
        private static int? PatchV276(int patchid)
        {
            // Account restrictions (11/18/26): what each shard kept for itself becomes rows in the shared Restrictions table
            //  (Engines/Restrictions). It runs before the world can save, because the server no longer writes the old ban
            //  flag: a save first would lose this shard's bans. Test Center and event shards are copies: they import nothing.
            if (Core.GMNTC_CFG || Core.GMNEV_CFG || !AllShards())
                return null;

            int patched = 0;
            #region Begin Implementation
            string here = Restrictions.ThisShard, by = "PatchV276";
            int bans = 0, firewall = 0, ipex = 0, client = 0, failed = 0;
            DateTime now = DateTime.UtcNow;
            foreach (Account acct in Accounts.Table.Values.OfType<Account>())
            {
                if (!acct.LegacyBanFlag || Restrictions.IsBanned(acct.Username))
                    continue;
                DateTime? expires = null;
                if (acct.GetLegacyBanTags(out DateTime start, out TimeSpan duration) && duration != TimeSpan.MaxValue)
                {
                    if (start + duration <= now)
                        continue;       // already over
                    expires = start + duration;
                }
                string dealer = acct.GetTag("BanDealer") ?? "";
                if (Restrictions.Add(Restrictions.Kind.Ban, acct.Username, here, 0, "from accounts.xml" + (dealer.Length > 0 ? ", banned by " + dealer : ""), by, expires) != null)
                    bans++;
                else
                    failed++;
            }
            foreach (string ip in Firewall.List.Concat(FirewallDatabase.GetAll().Cast<object>().Select(o => o?.ToString() ?? "")).Where(s => s.Length > 0).Distinct())
                if (!Restrictions.IsFirewalled(ip))
                {
                    if (Restrictions.Add(Restrictions.Kind.Firewall, ip, Restrictions.All, 0, "from the old firewall", by, null) != null)
                        firewall++;
                    else
                        failed++;
                }
            foreach (KeyValuePair<string, int> kv in IPException.Table)
                if (kv.Value > 0)
                {
                    if (Restrictions.Add(Restrictions.Kind.IpException, kv.Key, here, kv.Value, "from ipexception.xml", by, null) != null)
                        ipex++;
                    else
                        failed++;
                }
            foreach (string ip in ClientException.Table.Distinct())
                if (Restrictions.Add(Restrictions.Kind.ClientException, ip, here, 0, "from ClientException.xml", by, null) != null)
                    client++;
                else
                    failed++;
            foreach (string account in new[] { "databreaker", "Demonous", "alupton", "cooper144" })
                if (Restrictions.Add(Restrictions.Kind.ClientException, account, Restrictions.All, 0, "Mac player (was hard-coded)", by, null) != null)
                    client++;
                else
                    failed++;
            if (failed > 0)
            {
                // the accounts database couldn't take everything: keep the old flag, tags and files, and try again at the next
                //  start (null: not complete). What did go in is renewed, not doubled, by the next run.
                Account.KeepLegacyBans = true;
                EchoOut(string.Format("PatchV276: {0} restriction(s) could not be written to the accounts database. The old bans and files are kept; PatchV276 runs again at the next start.",
                    failed), ConsoleColor.Red);
                return null;
            }
            foreach (string file in new[] { "firewall.cfg", Path.Combine("Saves", "Accounts", "ipexception.xml"), Path.Combine("Saves", "Accounts", "ClientException.xml") })
                try
                {
                    if (File.Exists(file) && !File.Exists(file + ".retired"))
                        File.Move(file, file + ".retired");
                }
                catch (Exception ex) { LogHelper.LogException(ex, "PatchV276 " + file); }
            patched = bans + firewall + ipex + client;
            EchoOut(string.Format("PatchV276: account restrictions moved in: {0} bans (this shard), {1} firewalled addresses (every shard), {2} IP exceptions, {3} client exceptions; old files .retired. [restrictions report shows what's in force.",
                bans, firewall, ipex, client), ConsoleColor.Magenta);
            #endregion End Implementation
            return patched;
        }
#pragma warning restore CS0618
        #endregion PatchV276
        #region PatchV277
        private static int? PatchV277(int patchid)
        {
            // Owner access level (11/24/26): when the owner-IP backdoor was removed (ServerList.cs 11/8/26) the shard list
            //  began gating on the account's AccessLevel instead of the connecting IP. The <accessLevel>Owner> tag was
            //  hand-added to Adam Ant but not to Lucanis, and a missing tag loads as Player (Account.cs), so the login
            //  server sent Lucanis the public shard list (no Administrative, no Test Center). This runs before the world
            //  loads, so Accounts.Load reads the edit the same start. The AccessLevel command-property setter refuses
            //  Owner by design, which is why the fix is made in the file. Every shard, the login server included.
            if (!AllShards())
                return null;

            int patched = 0;
            #region Begin Implementation
            string[] owners = { "lucanis", "adam ant" };
            string path = Path.Combine(Core.ExeDirectory, "Saves", "Accounts", "accounts.xml");
            if (!File.Exists(path))
            {
                EchoOut("PatchV277: no accounts.xml here; nothing to do.", ConsoleColor.Magenta);
                return patched;
            }

            XmlDocument doc = new XmlDocument();
            doc.PreserveWhitespace = true;
            doc.Load(path);

            List<string> fixedUp = new();
            foreach (XmlNode accountNode in doc.GetElementsByTagName("account"))
            {
                if (accountNode is not XmlElement account)
                    continue;
                string username = account["username"]?.InnerText?.Trim() ?? "";
                if (!owners.Any(o => string.Equals(o, username, StringComparison.OrdinalIgnoreCase)))
                    continue;

                XmlElement? level = account["accessLevel"];
                if (level == null)
                {
                    level = doc.CreateElement("accessLevel");
                    level.InnerText = "Owner";
                    account.AppendChild(level);
                    fixedUp.Add(username + " (added)");
                    patched++;
                }
                else if (!string.Equals(level.InnerText.Trim(), "Owner", StringComparison.OrdinalIgnoreCase))
                {
                    string was = level.InnerText.Trim();
                    level.InnerText = "Owner";
                    fixedUp.Add(string.Format("{0} ({1} -> Owner)", username, was.Length > 0 ? was : "empty"));
                    patched++;
                }
            }

            if (patched > 0)
                doc.Save(path);

            EchoOut(patched > 0
                ? string.Format("PatchV277: owner access level ensured in accounts.xml: {0}.", string.Join(", ", fixedUp))
                : "PatchV277: owner accounts already carry <accessLevel>Owner>; nothing to do.", ConsoleColor.Magenta);
            #endregion End Implementation
            return patched;
        }
        #endregion PatchV277

        #region PatchV278
        private static int? PatchV278(int patchid)
        {
            if (World.Loaded || World.Loading || World.Saving)
                throw new InvalidOperationException("PatchV278 requires a cold world. Restart the shard to run it.");

            return FreezeDryCaptureMigration.Run(WorldScrubber.DefaultSavesDirectory, Console.WriteLine);
        }
        #endregion PatchV278

        #region PatchV279
        private static int? PatchV279(int patchid)
        {
            if (Core.ServerID is not (ServerID.SiegePerilous or ServerID.MusicConservatory))
                return null;

            return LegacyFreezeDryAdoption.Run();
        }
        #endregion PatchV279

        #region PatchV280
        private static int? PatchV280(int patchid)
        {
            if (Core.ServerID == ServerID.LoginServer)
                return null;

            return Xmas2023Cleanup.Run();
        }
        #endregion PatchV280

        #region PatchV282
        private static int? PatchV282(int patchid)
        {
            if (Core.ServerID == ServerID.LoginServer)
                return null;

            if (!World.Loaded || World.Loading || World.Saving)
                throw new InvalidOperationException("PatchV282 requires a loaded world.");

            // These are the July 9 Felucca test placements shared by the cloned saves.
            int removed = RemoveJulyForgeProp((Serial)0x4029B9E0, typeof(DragonglassForgeAddon),
                639192090129609950L, new Point3D(4045, 443, 3));
            removed += RemoveJulyForgeProp((Serial)0x4029B7F9, typeof(Anvil),
                639192089149746671L, new Point3D(4045, 440, 3));
            return removed;
        }

        private static int RemoveJulyForgeProp(Serial serial, Type type, long createdTicks, Point3D location)
        {
            Item? item = World.FindItem(serial);
            if (item == null || item.Deleted)
                return 0;

            if (item.GetType() != type || item.Created.Ticks != createdTicks || item.Map != Map.Felucca ||
                item.Location != location || item.Parent != null || item.IsIntMapStorage)
            {
                Utility.Monitor.WriteLine($"PatchV282 skipped {serial}. It differs from the reviewed Felucca placement.");
                return 0;
            }

            if (World.Items.Values.OfType<FreezeDryPackage.Receipt>()
                .Any(receipt => !receipt.Deleted && receipt.Members.Contains(item)))
            {
                Utility.Monitor.WriteLine($"PatchV282 skipped {serial}. A FreezeDry receipt manages this item.");
                return 0;
            }

            item.Delete();
            if (!item.Deleted)
                throw new InvalidOperationException($"PatchV282 could not delete {serial}.");

            Utility.Monitor.WriteLine($"PatchV282 removed {type.Name} {serial} at {location} on Felucca.");
            return 1;
        }
        #endregion PatchV282

        #region PatchV283
        private static int? PatchV283(int patchid)
        {
            if (Core.ServerID == ServerID.LoginServer)
                return null;

            return LegacyWrongAdoption.Run();
        }
        #endregion PatchV283

        #region PatchV284
        private static int? PatchV284(int patchid)
        {
            return LegacyConsoleMigration.Run(WorldScrubber.DefaultSavesDirectory, Console.WriteLine);
        }
        #endregion PatchV284

        #region PatchV285
        // Test Center teleporter platforms -- finish the stuck FeluccaToTrammel migration. The old mirror flattened the
        // TeleporterAndSignAddon's components into loose Static items; the newer mirror keeps the real addon, so the
        // world ended up with both. Delete the flattened duplicate (loose Statics whose ItemID is one of the addon's
        // own component graphics, next to a TestCenterTeleporter) and the separate hand-placed "Felucca" sign stacked
        // with it, keep the addon, and set the addon's sign by facet (Felucca "Test Center", Trammel "Felucca"). The
        // graphic test cannot touch the natural island statics (different graphics) or the addon itself (its pieces are
        // AddonComponents, not Static). Every game shard (not the Login Server), both facets, rerun-safe.
        private static int? PatchV285(int patchid)
        {
            if (Core.ServerID == ServerID.LoginServer)
                return null;

            if (!World.Loaded || World.Loading || World.Saving)
                throw new InvalidOperationException("PatchV285 requires a loaded world.");

            const int SignItemID = 7977; // the sign component of TeleporterAndSignAddon

            // Collect the live addons and the exact set of graphics the old mirror would have flattened to Statics.
            List<TeleporterAndSignAddon> addons = new List<TeleporterAndSignAddon>();
            HashSet<int> addonGraphics = new HashSet<int>();
            foreach (Item item in World.Items.Values)
            {
                if (item is TeleporterAndSignAddon addon && !addon.Deleted)
                {
                    addons.Add(addon);
                    foreach (AddonComponent c in addon.Components)
                        if (c != null && !c.Deleted)
                            addonGraphics.Add(c.ItemID);
                }
            }

            int changed = 0;

            // 1. Set each addon's sign name by facet.
            foreach (TeleporterAndSignAddon addon in addons)
            {
                string want = (addon.Map == Map.Felucca) ? "Test Center"
                            : (addon.Map == Map.TestCenter) ? "Felucca"
                            : null;
                if (want == null)
                    continue;

                foreach (AddonComponent c in addon.Components)
                {
                    if (c == null || c.Deleted || c.ItemID != SignItemID)
                        continue;

                    if (c.Name != want)
                    {
                        c.Name = want;
                        changed++;
                        Utility.Monitor.WriteLine($"PatchV285 set the {addon.Map} addon sign to \"{want}\".");
                    }
                }
            }

            // 2. Delete the flattened duplicate statics around each TestCenterTeleporter. Collect first, delete after
            //    (never delete while enumerating a pooled range).
            if (addonGraphics.Count > 0)
            {
                List<Item> doomed = new List<Item>();
                foreach (Item item in World.Items.Values)
                {
                    if (!(item is TestCenterTeleporter tp) || tp.Deleted || tp.Map == null || tp.Map == Map.Internal)
                        continue;

                    IPooledEnumerable eable = tp.Map.GetItemsInRange(tp.Location, 4);
                    try
                    {
                        foreach (Item near in eable)
                        {
                            if (near is Static && !near.Deleted && near.Parent == null &&
                                addonGraphics.Contains(near.ItemID) && !doomed.Contains(near))
                            {
                                doomed.Add(near);
                            }
                        }
                    }
                    finally
                    {
                        eable.Free();
                    }
                }

                foreach (Item item in doomed)
                {
                    Serial serial = item.Serial;
                    int id = item.ItemID;
                    Point3D loc = item.Location;
                    Map map = item.Map;

                    item.Delete();
                    if (!item.Deleted)
                        throw new InvalidOperationException($"PatchV285 could not delete {serial}.");

                    changed++;
                    Utility.Monitor.WriteLine($"PatchV285 removed flattened static {serial} (0x{id:X}) at {loc} on {map}.");
                }
            }

            return changed;
        }
        #endregion PatchV285

        #region PatchV286
        private static int? PatchV286(int patchid)
        {
            if (Core.ServerID == ServerID.LoginServer)
                return null;

            if (!World.Loaded || World.Loading || World.Saving)
                throw new InvalidOperationException("PatchV286 requires a loaded world.");

            const int guardGraphic = 0x200E;
            const int bonesGraphic = 0x0ECA;
            Dictionary<Point3D, string> namesByLocation = new();
            int changed = 0;

            foreach (Item item in World.Items.Values)
            {
                if (item is not BoneContainer { Deleted: false, ItemID: guardGraphic } bones)
                    continue;

                // Legacy mirror adoption uses the name to match copies at the same location.
                if (!namesByLocation.TryGetValue(bones.Location, out string? guardName))
                {
                    string name = NameList.RandomName("male");
                    guardName = string.IsNullOrEmpty(name) ? "the guard" : name + " the guard";
                    namesByLocation.Add(bones.Location, guardName);
                }

                bones.Name = guardName;
                bones.Amount = 1;
                bones.ItemID = bonesGraphic;
                changed++;
            }

            return changed;
        }
        #endregion PatchV286

        #region PatchV287
        private static int? PatchV287(int patchid)
        {
            if (CoreAI.IsDynamicFeatureSet(CoreAI.FeatureBits.TestCenterVisible))
                return 0;

            CoreAI.SetDynamicFeature(CoreAI.FeatureBits.TestCenterVisible);
            return 1;
        }
        #endregion PatchV287

        #region PatchV288
        private static int? PatchV288(int patchid)
        {
            ScrubReport report = WorldScrubber.Scrub(new[] { "Server.Ethics.ReservedSerialConsole", "Server.Items.ReservedSerialConsole" });
            return report.Types.Sum(type => type.ItemRecordsRemoved + type.MobileRecordsRemoved);
        }
        #endregion PatchV288

        #region PatchV289
        private static int? PatchV289(int patchid)
        {
            if (Core.ServerID is ServerID.LoginServer or ServerID.MusicConservatory)
                return null;

            if (!World.Loaded || World.Loading || World.Saving)
                throw new InvalidOperationException("PatchV289 requires a loaded world.");

            return ApplyConservatoryLayout(patchid);
        }
        #endregion PatchV289

        #region PatchV290
        private static int? PatchV290(int patchid)
        {
            if (Core.ServerID == ServerID.LoginServer)
                return null;

            if (!World.Loaded || World.Loading || World.Saving)
                throw new InvalidOperationException("PatchV290 requires a loaded world.");

            // MC skipped PatchV289. Apply its original layout before adding the new fixtures.
            int changed = Core.ServerID == ServerID.MusicConservatory ? ApplyConservatoryLayout(patchid) : 0;
            const int signItemID = 3023;
            const string signName = "Quiet Room";
            Point3D signLocation = new Point3D(1458, 1554, 30);

            foreach (Map map in new[] { Map.Felucca, Map.TestCenter })
            {
                changed += ConfigureConservatoryBox(map, new Point3D(1460, 1550, 30), MusicBox.BoxAudience.Listener, range: 0);
                changed += ConfigureConservatoryBox(map, new Point3D(1450, 1552, 30), MusicBox.BoxAudience.Listener, range: 0);

                Item? sign = ConservatoryItemsAt(map, signLocation).FirstOrDefault(item => item.ItemID == signItemID);
                if (sign == null)
                {
                    new Sign(signItemID) { Name = signName, Movable = false }.MoveToWorld(signLocation, map);
                    changed++;
                }
                else if (sign.Name != signName || sign.Movable)
                {
                    sign.Name = signName;
                    sign.Movable = false;
                    changed++;
                }
            }

            return changed;
        }
        #endregion PatchV290

        #region PatchV291
        private static int? PatchV291(int patchid)
        {
            if (Core.ServerID == ServerID.LoginServer)
                return null;

            if (!World.Loaded || World.Loading || World.Saving)
                throw new InvalidOperationException("PatchV291 requires a loaded world.");

            Rectangle3D area = new Rectangle3D(new Point3D(1448, 1547, -128), new Point3D(1463, 1553, 128));
            return RegisterQuietRoom(Map.Felucca, area) + RegisterQuietRoom(Map.TestCenter, area);
        }
        #endregion PatchV291

        #region PatchV292
        private static int? PatchV292(int patchid)
        {
            if (Core.ServerID == ServerID.LoginServer)
                return null;

            if (!World.Loaded || World.Loading || World.Saving)
                throw new InvalidOperationException("PatchV292 requires a loaded world.");

            // The Quiet Room boxes run from left to right, followed by the concert room box.
            (Point3D Location, string Name)[] fixtures =
            {
                (new Point3D(1450, 1552, 30), "muse1"),
                (new Point3D(1456, 1550, 30), "muse2"),
                (new Point3D(1458, 1550, 30), "muse3"),
                (new Point3D(1460, 1550, 30), "muse4"),
                (new Point3D(1469, 1550, 32), "alexa"),
            };

            int renamed = 0;
            foreach (Map map in new[] { Map.Felucca, Map.TestCenter })
            {
                foreach ((Point3D location, string name) in fixtures)
                {
                    MusicBox? box = ConservatoryItemsAt(map, location).OfType<MusicBox>().FirstOrDefault();
                    if (box == null)
                    {
                        EchoOut($"PatchV{patchid}: music box for {name} was not found at {location} on {map}.", ConsoleColor.Yellow);
                        continue;
                    }

                    if (box.Name == name)
                        continue;

                    box.Name = name;
                    renamed++;
                }
            }

            return renamed;
        }
        #endregion PatchV292

        #region Conservatory layout
        private static int ApplyConservatoryLayout(int patchid)
        {
            const string conservatoryName = "Le Conservatoire du Galois";
            Point3D signLocation = new Point3D(1454, 1561, 30);
            Rectangle3D area = new Rectangle3D(new Point3D(1453, 1548, -128), new Point3D(1462, 1552, 128));
            int changed = 0;

            foreach (Map map in new[] { Map.Felucca, Map.TestCenter })
            {
                Item[] signs = ConservatoryItemsAt(map, signLocation).Where(item => item.ItemID == 0xBBC).ToArray();
                if (signs.Length == 0)
                    EchoOut($"PatchV{patchid}: conservatory sign 0xBBC was not found at {signLocation} on {map}.", ConsoleColor.Yellow);

                foreach (Item sign in signs)
                {
                    if (sign.Name == conservatoryName)
                        continue;

                    sign.Name = conservatoryName;
                    changed++;
                }

                changed += ConfigureConservatoryBox(map, new Point3D(1456, 1550, 30), MusicBox.BoxAudience.Listener, range: 0);
                changed += ConfigureConservatoryBox(map, new Point3D(1458, 1550, 30), MusicBox.BoxAudience.Listener, range: 0);

                // Make the wooden chair immovable before deleting the bamboo chair beneath it.
                changed += PlaceChair(map, new Point3D(1469, 1548, 32));
                changed += RemoveDecoration(map, new Point3D(1469, 1549, 32), 3761);
                changed += RemoveDecoration(map, new Point3D(1469, 1548, 30), 2907);
                changed += ConfigureConservatoryBox(map, new Point3D(1469, 1550, 32), MusicBox.BoxAudience.Room, range: 4);

                changed += RegisterQuietRoom(map, area);
            }

            return changed;

            int RemoveDecoration(Map map, Point3D location, int itemID)
            {
                int removed = 0;
                foreach (Item item in ConservatoryItemsAt(map, location))
                {
                    if (item.ItemID != itemID)
                        continue;

                    item.Delete();
                    if (!item.Deleted)
                        throw new InvalidOperationException($"PatchV{patchid} could not delete {item.Serial} at {location} on {map}.");

                    removed++;
                }

                return removed;
            }

            static int PlaceChair(Map map, Point3D location)
            {
                const int defaultFacing = 0xB57;
                WoodenChair? chair = ConservatoryItemsAt(map, location).OfType<WoodenChair>().FirstOrDefault();
                if (chair == null)
                {
                    new WoodenChair { Movable = false }.MoveToWorld(location, map);
                    return 1;
                }

                if (chair.ItemID == defaultFacing && !chair.Movable)
                    return 0;

                chair.ItemID = defaultFacing;
                chair.Movable = false;
                return 1;
            }
        }

        private static int RegisterQuietRoom(Map map, Rectangle3D area)
        {
            const string regionName = "Quiet Room";
            Point3D location = new Point3D(1453, 1548, 30);
            CustomRegionControl? control = ConservatoryItemsAt(map, location).OfType<CustomRegionControl>()
                .FirstOrDefault(item => item.GetType() == typeof(CustomRegionControl) && item.CustomRegion.Name == regionName);

            bool create = control == null;
            control ??= new CustomRegionControl();
            CustomRegion region = control.CustomRegion;
            if (control.Registered && !control.Movable && region.Map == map && region.LocalSound &&
                region.Coords.Count == 1 && region.Coords[0].Start == area.Start && region.Coords[0].End == area.End)
                return 0;

            // The region is indexed by its map and rectangles when it is registered.
            control.Registered = false;
            control.Movable = false;
            region.Name = regionName;
            region.Map = map;
            region.Coords = new List<Rectangle3D> { area };
            region.LocalSound = true;
            if (create)
                control.MoveToWorld(location, map);

            control.Registered = true;
            return 1;
        }

        private static Item[] ConservatoryItemsAt(Map map, Point3D location)
        {
            IPooledEnumerable items = map.GetItemsInRange(location, 0);
            try
            {
                return items.OfType<Item>()
                    .Where(item => !item.Deleted && item.Parent == null && item.Location == location)
                    .ToArray();
            }
            finally
            {
                items.Free();
            }
        }

        private static int ConfigureConservatoryBox(Map map, Point3D location, MusicBox.BoxAudience audience, int range)
        {
            MusicBox? box = ConservatoryItemsAt(map, location).OfType<MusicBox>().FirstOrDefault();
            bool create = box == null;
            if (box != null && box.Audience == audience && box.Range == range &&
                box.Level == SecureLevel.Anyone && box.Public && !box.Movable)
                return 0;

            box ??= new MusicBox();
            box.Audience = audience;
            box.Range = range;
            box.Level = SecureLevel.Anyone;
            box.Public = true;
            box.Movable = false;
            if (create)
                box.MoveToWorld(location, map);

            return 1;
        }

        #endregion Conservatory layout

        #region Helpers
        #region PatchV212
        private static bool HasLeadingOrTrailingWhitespace(string s)
        {
            if (string.IsNullOrEmpty(s))
                return false;

            return char.IsWhiteSpace(s[0]) || char.IsWhiteSpace(s[^1]);
        }
        #endregion PatchV212
        #region PatchV207
        private static bool ChangeName(Serial serial, string newName)
        {
            Item item = World.FindItem(serial);

            if (item == null || item.Deleted)
                return false;

            item.Name = newName;
            return true;
        }
        #endregion PatchV207
        private static bool HasNearbyGypsySeerSpawner(Point3D location, Map map, int range)
        {
            IPooledEnumerable eable = map.GetItemsInRange(location, range);

            try
            {
                foreach (Item item in eable)
                {
                    if (item is Spawner spawner &&
                        !spawner.Deleted &&
                        spawner.Spawns("GypsySeer"))
                    {
                        return true;
                    }
                }
            }
            finally
            {
                eable.Free();
            }

            return false;
        }
        private static Point3D FindNearbySpawnLocation(Point3D center, Map map, int range)
        {
            for (int i = 0; i < 25; i++)
            {
                int x = center.X + Utility.RandomMinMax(-range, range);
                int y = center.Y + Utility.RandomMinMax(-range, range);
                int z = map.GetAverageZ(x, y);

                if (map.CanSpawnLandMobile(x, y, z))
                    return new Point3D(x, y, z);
            }

            // Safe fallback: place it directly on the existing TownCrier spawner.
            return center;
        }
        #endregion Helpers

    }
}
