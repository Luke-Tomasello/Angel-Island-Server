# FreezeDry packages

The top level holds the current, verified event packages. Each `.fddb` includes the event objects and its reusable capture definition.

- `Obsolete/Legacy Captures/` preserves the original ZIP and RAR archives, the loose captures, and the mobile definitions from Siege.
- `Obsolete/Superseded Packages/` preserves earlier conversions and separate controller packages.
- `Obsolete/Standalone Packages/` holds the Theren recovery and Serpent's Hold capture definition.
- `Obsolete/Siege Records/` holds the Siege restore rosters, both Dagger Isle Internal-map archives, and the old debug launcher.

## Install the current Wrong package

`wrong.fddb` captures the complete Felucca build, including the later controllers, signs, and the third stairway teleporter. Run `[FDCapture wrong` to recreate its capture rectangle. When publishing an updated package, copy it to the Shard.AI working directory before building the installer. The installer puts that copy in the template root.

For a manual install, copy the file to the shard's working directory as `wrong.fddb` and use a current shard build. Keep manual working-directory copies unversioned. If an extracted legacy `wrong.fddb` folder already occupies that name, move the folder aside first.

## Upgrade a legacy Wrong installation

PatchV283 runs after world load. It creates a `wrong` restore receipt for the existing Felucca objects and leaves the dungeon in place. The reviewed roster includes the original 2,112 items and 11 later additions where present. Save the world to keep the receipt. A subsequent `[F2T` can restore a managed copy on Trammel.

If the original roster is incomplete or the placement or ownership differs, startup reports the conflict and leaves adoption pending for review.

## Replace an existing Wrong installation

If PatchV283 issued a receipt, use it in step 3. If an older partial receipt is active, format it first. The preview below can then pick up any remaining legacy items.

1. Run `[FDAdoptLegacy wrong` to preview the serial, type, and creation-time matches on that shard. Review the counts before proceeding. They can differ by shard.
2. Run `[FDAdoptLegacy wrong -apply` to create the local restore receipt. On a local development shard, the command copies the receipt key to the clipboard.
3. Run `[FDFormat <restore ID>` with that key. Format removes the verified installation and preserves the permanent map fixtures.
4. Stand on Felucca and run `[FDRestore wrong`. Test the bust, levers, entrance, and exit.

For a fresh installation, start with step 4.

## Event packages

Copy the event's single `.fddb` file to the shard's working directory.

| Event | Package | Restore facet |
| --- | --- | --- |
| Cove Invasion | `cove_invasion.fddb` | Felucca |
| Dagger Isle Xmas 2023 | `dagger_isle_Xmas_2023.fddb` | Felucca and Trammel under one receipt |
| Game of Thrones | `game_of_thrones.fddb` | Trammel |
| LOTR | `lotr.fddb` | Felucca |
| Pirate Hideout | `pirate_hideout.fddb` | Felucca |
| Serpent's Hold | `serpents_hold.fddb` | Trammel |
| Shroom | `shroom.fddb` | Felucca and Ilshenar under one receipt |
| The Catacombs | `the_catacombs.fddb` | Trammel |
| Wrong | `wrong.fddb` | Felucca |

Use `[FD Game of Thrones -restore` to install, `[FD Game of Thrones -format` to remove, and `[FD Game of Thrones -capture` to capture the area or a reusable FDCapture definition. `[FreezeDry` is the long alias. The standalone FDRestore, FDFormat, and FDBackup commands are also available. Restore and Format accept the displayed title, the package name `game_of_thrones`, or the filename `game_of_thrones.fddb`. The restore confirmation names the intended and destination facets. Use the exact package name if two events share a title. If an earlier Pirate Hideout restore is active under `pirate`, use `[FDFormat pirate` before installing `pirate_hideout`.

Existing packages can be restored directly. Restored addon components can queue an update for nearby clients even if the package was created while an update was pending.

Use `[FDArchive <event name>` to store a restored event on the same shard. Archive uses the restore receipt, so one command covers events such as Shroom that span multiple facets. `[FDUnArchive <event name>` returns the same objects to their original positions. Save the world to persist the archive with its return positions on the receipt. Older `FreezeDryArchives/` rosters are read when unarchiving and then travel with the receipt on the next save.

Restore and unarchive start automatic event spawners and timed access objects until the next archive. Relay-driven encounters wait for their gameplay triggers. Archive expires the schedules and stops event spawners. Leave trigger controllers' named `Event` properties empty when the receipt controls the event's availability.

Use `[FD <event name> -format` to remove the installation before restoring a fresh copy from the package. Format deletes receipt containers and everything still inside them, including items added after restore. For an active split Shroom install, format `shroom_felucca` and `shroom_ilshenar` before installing the combined package.

Run `[FDCapture <event name>` to create an item with the package's capture areas in your backpack. Use `[FDCaptureArea -list` and target it to review the facets and cutoffs. Run `[FDBackup <name> -capture` and target the item to make a fresh capture. The package includes the definition and its world objects.

The first startup with PatchV278 upgrades legacy capture controls. See [Upgrade FDRegionControl saves](../Development/FreezeDryCaptureUpgrade/README.md) for backup locations and archived worlds.

## Adopt the existing Siege and Music Conservatory builds

PatchV279 runs after world load and before players connect. It verifies the reviewed serial, type, creation time, and ownership of each item, then attaches one restore receipt per event. It leaves the existing event objects in place. A world save persists the receipts and the patch completion flag.

The reviewed November 27 saves share the same roster on both shards. The receipts cover 9,852 Catacombs items, 4,419 Pirate items, 2,836 Shroom items, and 2,636 Cove Invasion items. Cove was matched against dated placements in the package. The roster includes verified event items with reviewed ownership. Theren is a player item recovery capture and remains outside the event migration.

If the world differs from the reviewed roster, the patch reports the conflict before creating receipts. Existing matching receipts are reused on a repeat startup. A later `[FDFormat <event name>` applies to that receipt, so review surviving pieces outside its membership before replacing a build.

## Replace the old Dagger Isle Xmas 2023 installation

The package includes the archived Dagger Isle build on Trammel, its linked Green Acres controls on Felucca, Bryant's recovered spawner definition, and the Misfit Toys room with the S.S. Santa Claus. The restore uses new collection scores and clears historical links to player characters.

The restored Wild Hunt spawner is at Trammel (4072, 439, 3). GMs can use `[Props` on a Wild Hunt captain to inspect its `Army`, start or stop it, and use `Manual_Respawn`. Administrators can adjust army size and hit points on the Winter Event Console.

PatchV280 runs after world load. It uses the verified Siege roster to recognize the old installation across shards. It checks the objects' serials, types, creation times, facets, coordinates, and storage state. Some clones have already lost the 21 reviewed pieces of ordinary crate stock. The patch recognizes those cases and checks for unreviewed ownership before removing anything.

The patch accepts the verified original and expanded `dagger_isle_Xmas_2023.fddb` packages in the shard's working directory or `data/FreezeDry/`. A partial installation, changed object, unrelated contents, or unexpected live controller link defers cleanup. Player reward items stay in the world. Save the world after a successful cleanup to persist it.

From Trammel, use `[FD dagger_isle_Xmas_2023 -restore` and confirm both recorded facets. Use the same name with `[FDArchive` and `[FDUnArchive` to store and reopen the installation.

## Per-shard Trammel mirror

Use `[F2T -mirror` to clear the rebuildable Trammel footprint and copy it afresh from Felucca. Use `[F2T -format` to remove a rostered mirror, including the event copies it installed. `[F2T -roster` identifies unique matches in an older untracked mirror. `[FeluccaToTrammel` is the long alias. Township walls and floors copy as their original types, and live guildstones stay on their own facet. F2T installs the West Britain Bank giving stone on the standalone Test Center shard.

PatchV286 repairs old invisible guard bone containers at startup. It keeps their serials, dates, and contents and gives them visible bone art and a guard name without a quantity prefix. Save the world to preserve the repair.

Use `[EditMirror` for the same object actions on the current mirror. Publish confirms changes to the roster, and a world save persists them. The mirror tracks the separate FreezeDry receipts it creates. Format removes those event copies and the mirror-owned objects, and reverses temporary changes to base-world props.

## Event portals and base-world changes

Test Center creates the type you request with `[add`. Use `[add EventSpawner` or `[add EventTeleporter` when building with scheduled objects. On production shards, staff below Owner get event equivalents for `Spawner`, `Teleporter`, `Moongate`, and `ConfirmationMoongate`. The remap preserves constructor arguments and `set` values. On Test Center, ordinary Add placements by staff below Owner show the event-editing reminder, including a plain `[Add MotionSensor`. Staff below Administrator are directed to ask an Administrator.

Use `[EditEvent` as an Administrator or higher. The editor opens a single nearby roster on your facet, or lists several in order of distance. With no nearby match, target a roster item. Use `[EditEvent <name or restore ID>` to open a specific package or installation.

- **Add object** creates an item in an installed event. Enter its type and any normal Add arguments next to the button, then target its placement. The receipt tracks the item and its owned parts. Edit properties normally. Undo deletes the addition.
- **Include object** targets an existing item on a facet covered by the installed event. The reply confirms roster membership or names the event that already owns it. Undo Include releases the item back to the world.
- **Move object** targets an item and then a destination. A roster item keeps its membership at the new position. A base-world item returns to its original position on Undo, Archive, or Format.
- **Internalize object** stores a base-world prop that should be out of the way while the event runs. For props with a writable `Running` property, it sets `Running` to false before storage and labels the row **(auto disabled)** if the prop was running. **Undo** restores its original position, facet, and Running state.

The editor shows the newest recorded changes first within the base-world and event roster groups.

Event teleporters use the buckler graphic. Stacked standard teleporters are stopped and stored automatically. Undoing an automatic row records a **Keep in place** rule for the standard teleporter. Undo that rule to reinstate automatic storage.

A world save persists installed edits. **Publish** writes the rules to the `.fddb` and captures the live roster when item edits are published. Closing with unpublished changes shows a system message. A package-only draft is discarded when you close its editor.

Restore applies the published rules. Unarchive applies the rules on its receipt. Archive and Format return the base items to their prior state. Use the restore ID or stand on the intended facet when the same event has Felucca and Trammel receipts.

Use `[EditEvent game_of_thrones` to record the blocker and teleporter changes for the Hodor cave route.

## Locate event controllers

Open the controller visualizer with `[CD` and target a controller. Select a tree row and use **Blink Selected** to mark the item's tile for your client. **Find in Graph** targets a world item and opens its row.

Use the arrows to choose an outgoing link. **Highlight Branch** shows the route in green. Choose a second link and use **Compare Branch** to add it in red. Shared controllers show gold. **Clear Highlights** and closing the gump end the preview.

## Inspect a super addon item

Use `[FDQuery` and target an item, or run `[FDQuery 0x40012345` with its serial. The reply shows the item's creation date and age in server time, even if it has no super addon membership. For a receipt association, it also shows the package, facet, restore ID, and the date it was installed or adopted.

Format removes members and any items still inside a member container. The query identifies base-world items with a temporary EditEvent action so you know which changes Format will reverse.

## Convert another legacy archive

Extract the ZIP or RAR into the shard's working directory as a `<name>.fddb` folder. Run `[FDConvert <name>` to create `<name>-converted.fddb`. Test the new package on Test Center before adding it to the top level of `FreezeDriedAddons`.

Check unresolved references before accepting a conversion. Legacy addon metadata can rebuild component lists, and mobile definitions can rebuild spawner templates. If a loot template sheet saved only a link to its composer, the template upgrade can recover the account identity from that character when available. A spawned creature starts at the spawner's configured waypoint after its template is upgraded. The upgrade clears abandoned pet orders and former handler references from portable definitions made from legacy stored creature templates.

Use backup traces, restore rosters, and matching controller layouts to locate a source shard. Follow the current controller links to verify any missing event objects before adding them to the package. Test the completed event on a restored copy.

## Verified repairs

The Catacombs preserves the repaired two-piece ankh from cat3. Both halves offered resurrection when that section was tested on Test Center.

Pirate preserves the 32-part addon layout that matches the Siege and Music Conservatory saves.

The Theren recovery package preserves completed treasure maps. An unfinished map whose old decoder is unavailable can be decoded again.

Cove Invasion includes both archived champion engines. Its four capture areas use February 1, 2024 at 08:00 UTC as the cutoff. The restored Cove_Orcs engine spawned its first wave and advanced to the next on Test Center. References to individual spawned guards need a separate runtime-binding repair.

## Inspect controllers in the world

As a Seer or higher, use `[CD` and target a controller to open its graph. Select a row and click **Goto** to teleport to its location and facet. Choose an outgoing link and click **Visit Branch** to replace your jump list with the branch's world locations. Use `[next` and `[prev` to visit them.
