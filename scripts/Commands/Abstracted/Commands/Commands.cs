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

/* Scripts/Commands/Abstracted/Commands/Commands.cs
 * CHANGELOG
 *  12/9/2026, Adam (Bulk delete events)
 *      Report one staff event for a confirmed delete batch with the actual count and example targets.
 *  12/8/2026, Adam (Admin events)
 *      Report items removed by the staff Delete command to the console monitor.
 *  11/29/2026, Adam (Door duplication)
 *      Target a house-door addon through its visible door for functional or static copies.
 *  11/28/2026, Adam
 *      Report how many item copies succeeded and identify an unsupported copy.
 *  11/27/2026, Adam
 *      Teleport to a capture area on the current facet, or to the first area when visiting from elsewhere.
 *  11/25/26, Adam (FreezeDry retirement)
 *      Keep FDRegionControl targets working after the legacy FDFile class is retired.
 *  11/24/26, Adam ([dupe: addon-aware)
 *      [Dupe now recognizes an addon (or a component you target, since addons are invisible) and dupes the
 *      whole, functional addon to your feet via BaseAddon.Dupe() -- clicking a spinning wheel no longer
 *      yields a single dead static floor tile. The new 'static' argument opts into deco flattening (one
 *      Static per component, via the shared DupeUtility.FlattenAddonToStatics). inbag is ignored for addons
 *      (a multi-tile structure can't go in a bag). Ordinary item/static dupe is unchanged. Single target for
 *      now (area/all-items addon-dedup deferred). The short-lived standalone [DupeAddon test command is
 *      folded into this and removed.
 *  11/24/26, Adam ([dupe argument parsing)
 *      [Dupe now parses its arguments in any order and tolerates the natural forms: an optional count
 *      plus deep/-deep and inbag/-inbag flags (legacy "[dupe N true" still works). Previously 'deep' was
 *      only read as a positional second argument after an explicit amount, so "[dupe -deep" parsed the
 *      amount as 0 and silently duped nothing. Amount is now validated (1..DupeArgs.MaxAmount) with a
 *      clear error instead of a silent no-op, and the previously-dead inbag flag is wired in. The shared
 *      DupeArgs.Parse also robustifies [DupeToClipboard's deep flag.
 *  11/18/26, Adam (account restrictions)
 *      [ban and [firewall are registered by Engines/Restrictions now (shared, scoped, name forms); KickCommand(true)
 *      and FirewallCommand are no longer registered.
 *  11/18/26, Adam (names: take from [set name)
 *      [set name refused because another account holds the name: an Owner gets a confirmation (who owns it, last login,
 *      the characters here that would be renamed); Yes takes it for the player's account (NameRegistry.ConfirmTake).
 *  11/17/26, Adam (family-wide names)
 *      [set name on a player claims the name for the player's account in the family-wide registry (NameRegistry), after
 *      the usual conflict check (now every game shard: Core.RuleSets.UsesReservedNames).
 *  5/6/2024, Adam (Tele)
 *      Add FDRegionControls as targets for [tele.
 *      Doing so takes you either to the regions 'go location', and if that's not set, to the center of the first defined rectangle.
 *  4/10/2024, Adam, (Delete)
 *      Restrict staff from deleting core shard elements: spawners, teleporters, etc.
 *  12/28/2023, Adam ("AddToPack", "AddToCont")
 *      Now adds a backpack if one does not exist
 *  12/3/22, Adam ([tele)
 *      Set the map when tele'ing to a recall rune or treasure map.
 *  10/16/22, Adam
 *      [tele now supports moongates and teleporters as targets 
 *      (as well as recall runes and treasure maps from a previous patch.)
 *  9/5/22, Adam (CopyCommand)
 *      Works like [get, but copies the result to the clipboard.
 *  8/28/22, Yoar
 *      Added faction commands
 *  12/8/21, Adam ([cat command)
 *      Cat <propertyName> concatenates the property value with what's already on the clipboard.
 *      Example: call 5 times [cat location <target>
 *      Result: (5828, 529, 0), (5828, 530, 0), (5828, 530, 0), (5829, 531, 0), (5819, 528, 0)
 *  10/20/21, Adam (Execute)
 *      In execute change val.TrimEnd(); to val = val.TrimEnd();
 *      The removal of trailing spaces wasn't getting saved.
 *	3/8/2016, Adam 
 *			Fix the argument parser in Execute to take a second argument of 1 OR MORE parts. 
 *			The old implementation assumed a value would only have one part to the argument. 
 *			But something like a time value can have two and maybe three. I.e., 3/6/2016 08:00:00
 *	5/7/10, Adam
 *		New [Dupe implementation that allows the area modifier, i.e., [area dupe
 *	7/8/08, Adam
 *		Have AddToPackCommand check to see that there is at least one supplied argument (an item)
 *	6/7/2007, Pix
 *		Added possibility of using 1 token in the value param of [set prop value
 *	07/21/06, Rhiannon
 *		Set access level for [tele and [hide/unhide to Reporter.
 *	02/28/05, erlein
 *		Added check in delete command for ChestItemSpawner or Spawner
 *		Item types. Records mobile deleting in respective objects if matched.
 *  6/5/04, Pix
 *		Merged in 1.0RC0 code.
 */

using Server.Accounting;
using Server.Diagnostics;
using Server.Gumps;
using Server.Items;
using Server.Misc;
using Server.Mobiles;
using Server.Network;
using Server.Spells;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using TextCopy;
using static Server.DupeUtility;

namespace Server.Commands
{
    public class TargetCommands
    {
        public static void Initialize()
        {
            Register(new KillCommand(true));
            Register(new KillCommand(false));
            Register(new HideCommand(true));
            Register(new HideCommand(false));
            // [ban is Engines/Restrictions (RestrictionsCommands) since 11/18/26: shared, scoped, with a name form
            Register(new KickCommand(false));
            // [firewall is Engines/Restrictions (RestrictionsCommands) since 11/18/26
            Register(new TeleCommand());
            Register(new SetCommand());
            Register(new CatCommand()); // like Set, but concatenates the strings
            Register(new AliasedSetCommand(AccessLevel.GameMaster, "Immortal", "blessed", "true", ObjectTypes.Mobiles));
            Register(new AliasedSetCommand(AccessLevel.GameMaster, "Invul", "blessed", "true", ObjectTypes.Mobiles));
            Register(new AliasedSetCommand(AccessLevel.GameMaster, "Mortal", "blessed", "false", ObjectTypes.Mobiles));
            Register(new AliasedSetCommand(AccessLevel.GameMaster, "NoInvul", "blessed", "false", ObjectTypes.Mobiles));
            Register(new AliasedSetCommand(AccessLevel.GameMaster, "Squelch", "squelched", "true", ObjectTypes.Mobiles));
            Register(new AliasedSetCommand(AccessLevel.GameMaster, "Unsquelch", "squelched", "false", ObjectTypes.Mobiles));
            Register(new GetCommand());
            Register(new CopyCommand());
            Register(new GetTypeCommand());
            Register(new DeleteCommand());
            Register(new RestockCommand());
            Register(new DismountCommand());
            Register(new AddCommand());
            Register(new AddToPackCommand());
            Register(new TellCommand());
            Register(new PrivSoundCommand());
            Register(new IncreaseCommand());
            Register(new OpenBrowserCommand());
            Register(new CountCommand());
            Register(new InterfaceCommand());
            Register(new DupeCommand());                // adam: convert to area aware
            Register(new DupeToClipboardCommand());     // adam: Dupe item(s) to xml and place on the clipboard
            Register(new DupeFromClipboardCommand());   // adam: Take xml from clipboard and reconstruct item(s)
            Register(new DupeMobileCommand());

            Register(new Factions.FactionKickCommand(Factions.FactionKickType.Kick));
            Register(new Factions.FactionKickCommand(Factions.FactionKickType.Ban));
            Register(new Factions.FactionKickCommand(Factions.FactionKickType.Unban));
            Register(new Factions.FactionStateCommand());
        }

        private static ArrayList m_AllCommands = new ArrayList();

        public static ArrayList AllCommands { get { return m_AllCommands; } }

        public static void Register(BaseCommand command)
        {
            m_AllCommands.Add(command);

            ArrayList impls = BaseCommandImplementor.Implementors;

            for (int i = 0; i < impls.Count; ++i)
            {
                BaseCommandImplementor? impl = (BaseCommandImplementor?)impls[i];

                if ((command.Supports & impl.SupportRequirement) != 0)
                    impl.Register(command);
            }
        }
    }

    public class CountCommand : BaseCommand
    {
        public CountCommand()
        {
            AccessLevel = AccessLevel.GameMaster;
            Supports = CommandSupport.Complex;
            Commands = new string[] { "Count" };
            ObjectTypes = ObjectTypes.All;
            Usage = "Count";
            Description = "Counts the number of objects that a command modifier would use. Generally used with condition arguments.";
            ListOptimized = true;
        }

        public override void ExecuteList(CommandEventArgs e, ArrayList list)
        {
            if (list.Count == 1)
                AddResponse("There is one matching object.");
            else
                AddResponse(string.Format("There are {0} matching objects.", list.Count));
        }
    }

    public class OpenBrowserCommand : BaseCommand
    {
        public OpenBrowserCommand()
        {
            AccessLevel = AccessLevel.GameMaster;
            Supports = CommandSupport.AllMobiles;
            Commands = new string[] { "OpenBrowser", "OB" };
            ObjectTypes = ObjectTypes.Mobiles;
            Usage = "OpenBrowser <url>";
            Description = "Opens the web browser of a targeted player to a specified url.";
        }

        public static void OpenBrowser_Callback(Mobile from, bool okay, object state)
        {
            object[] states = (object[])state;
            Mobile gm = (Mobile)states[0];
            string url = (string)states[1];

            if (okay)
            {
                gm.SendMessage("{0} : has opened their web browser to : {1}", from.Name, url);
                from.LaunchBrowser(url);
            }
            else
            {
                from.SendMessage("You have chosen not to open your web browser.");
                gm.SendMessage("{0} : has chosen not to open their web browser to : {1}", from.Name, url);
            }
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            if (e.Length == 1)
            {
                Mobile mob = (Mobile)obj;
                Mobile from = e.Mobile;

                if (mob.Player)
                {
                    NetState ns = mob.NetState;

                    if (ns == null)
                    {
                        LogFailure("That player is not online.");
                    }
                    else
                    {
                        string url = e.GetString(0);

                        CommandLogging.WriteLine(from, "{0} {1} requesting to open web browser of {2} to {3}", from.AccessLevel, CommandLogging.Format(from), CommandLogging.Format(mob), url);
                        AddResponse("Awaiting user confirmation...");
                        mob.SendGump(new WarningGump(1060637, 30720, string.Format("A game master is requesting to open your web browser to the following URL:<br>{0}", url), 0xFFC000, 320, 240, new WarningGumpCallback(OpenBrowser_Callback), new object[] { from, url }));
                    }
                }
                else
                {
                    LogFailure("That is not a player.");
                }
            }
            else
            {
                LogFailure("Format: OpenBrowser <url>");
            }
        }
    }

    public class IncreaseCommand : BaseCommand
    {
        public IncreaseCommand()
        {
            AccessLevel = AccessLevel.Counselor;
            Supports = CommandSupport.All;
            Commands = new string[] { "Increase", "Inc" };
            ObjectTypes = ObjectTypes.Both;
            Usage = "Increase {<propertyName> <offset> ...}";
            Description = "Increases the value of a specified property by the specified offset.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            if (obj is BaseMulti)
            {
                LogFailure("This command does not work on multis.");
            }
            else if (e.Length >= 2)
            {
                string result = Properties.IncreaseValue(e.Mobile, obj, e.Arguments);

                if (result == "The property has been increased." || result == "The properties have been increased." || result == "The property has been decreased." || result == "The properties have been decreased." || result == "The properties have been changed.")
                    AddResponse(result);
                else
                    LogFailure(result);
            }
            else
            {
                LogFailure("Format: Increase {<propertyName> <offset> ...}");
            }
        }
    }

    public class PrivSoundCommand : BaseCommand
    {
        public PrivSoundCommand()
        {
            AccessLevel = AccessLevel.GameMaster;
            Supports = CommandSupport.AllMobiles;
            Commands = new string[] { "PrivSound" };
            ObjectTypes = ObjectTypes.Mobiles;
            Usage = "PrivSound <index>";
            Description = "Plays a sound to a given target.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            Mobile from = e.Mobile;

            if (e.Length == 1)
            {
                int index = e.GetInt32(0);
                Mobile mob = (Mobile)obj;

                CommandLogging.WriteLine(from, "{0} {1} playing sound {2} for {3}", from.AccessLevel, CommandLogging.Format(from), index, CommandLogging.Format(mob));
                mob.Send(new PlaySound(index, mob.Location));
            }
            else
            {
                from.SendMessage("Format: PrivSound <index>");
            }
        }
    }

    public class TellCommand : BaseCommand
    {
        public TellCommand()
        {
            AccessLevel = AccessLevel.Counselor;
            Supports = CommandSupport.AllMobiles;
            Commands = new string[] { "Tell" };
            ObjectTypes = ObjectTypes.Mobiles;
            Usage = "Tell \"text\"";
            Description = "Sends a system message to a targeted player.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            Mobile mob = (Mobile)obj;
            Mobile from = e.Mobile;

            CommandLogging.WriteLine(from, "{0} {1} telling {2} \"{3}\"", from.AccessLevel, CommandLogging.Format(from), CommandLogging.Format(mob), e.ArgString);

            mob.SendMessage(e.ArgString);
        }
    }

    public class AddToPackCommand : BaseCommand
    {
        public AddToPackCommand()
        {
            AccessLevel = AccessLevel.GameMaster;
            Supports = CommandSupport.All;
            Commands = new string[] { "AddToPack", "AddToCont" };
            ObjectTypes = ObjectTypes.Both;
            ListOptimized = true;
            Usage = "AddToPack <name> [params] [set {<propertyName> <value> ...}]";
            Description = "Adds an item by name to the backpack of a targeted player or npc, or a targeted container. Optional constructor parameters. Optional set property list.";
        }

        public override void ExecuteList(CommandEventArgs e, ArrayList list)
        {
            if (e.Arguments.Length < 1)
            {   // make sure we have at least an item
                LogFailure(Usage);
                return;
            }

            ArrayList packs = new ArrayList(list.Count);

            for (int i = 0; i < list.Count; ++i)
            {
                object? obj = list[i];
                Container? cont = null;

                if (obj is Mobile)
                {
                    if (((Mobile)obj).Backpack == null)
                    {   // add a backpack
                        Backpack bp = new Backpack();
                        bp.Movable = false;
                        ((Mobile)obj).AddItem(bp);
                    }
                    cont = ((Mobile)obj).Backpack;

                }
                else if (obj is Container)
                    cont = (Container)obj;

                if (cont != null)
                    packs.Add(cont);
                else
                    LogFailure("That is not a container.");
            }

            Add.Invoke(e.Mobile, e.Mobile.Location, e.Mobile.Location, e.Arguments, packs);
        }
    }

    public class AddCommand : BaseCommand
    {
        public AddCommand()
        {
            AccessLevel = AccessLevel.GameMaster;
            Supports = CommandSupport.Simple | CommandSupport.Self;
            Commands = new string[] { "Add" };
            ObjectTypes = ObjectTypes.All;
            Usage = "Add [<name> [params] [set {<propertyName> <value> ...}]]";
            Description = "Adds an item or npc by name to a targeted location. Optional constructor parameters. Optional set property list. If no arguments are specified, this brings up a categorized add menu.";
        }
        public override bool ValidateArgs(BaseCommandImplementor impl, CommandEventArgs e)
        {
            if (e.Length >= 1)
            {
                Type? t = ScriptCompiler.FindTypeByName(e.GetString(0));

                if (t == null)
                {
                    e.Mobile.SendMessage("No type with that name was found.");

                    string match = e.GetString(0).Trim();

                    if (match.Length < 3)
                    {
                        e.Mobile.SendMessage("Invalid search string.");
                        e.Mobile.SendGump(new Server.Gumps.AddGump(e.Mobile, match, 0, Type.EmptyTypes, false));
                    }
                    else
                    {
                        e.Mobile.SendGump(new Server.Gumps.AddGump(e.Mobile, match, 0, (Type[])Server.Gumps.AddGump.Match(match).ToArray(typeof(Type)), true));
                    }
                }
                else
                {
                    return true;
                }
            }
            else
            {
                e.Mobile.SendGump(new Server.Gumps.CategorizedAddGump(e.Mobile));
            }

            return false;
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            IPoint3D? p = obj as IPoint3D;

            if (p == null)
                return;

            if (p is Item)
                p = ((Item)p).GetWorldTop();
            else if (p is Mobile)
                p = ((Mobile)p).Location;

            Add.Invoke(e.Mobile, new Point3D(p), new Point3D(p), e.Arguments);
        }
    }

    public class TeleCommand : BaseCommand
    {
        public TeleCommand()
        {
            AccessLevel = AccessLevel.Reporter;
            Supports = CommandSupport.Simple;
            Commands = new string[] { "Teleport", "Tele" };
            ObjectTypes = ObjectTypes.All;
            Usage = "Teleport";
            Description = "Teleports your character to a targeted location.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            IPoint3D? p = obj as IPoint3D;
            Mobile from = e.Mobile;

            if (obj is VendorCourierItem vci)
            {
                Mobile m = vci.DestinationVendor;
                if (m != null)
                {
                    p = m.Location;
                    from.Map = m.Map;
                }
            }

            if (obj is FDCapture capture && capture.Areas.Count > 0)
            {
                FDCapture.Area area = capture.Areas.FirstOrDefault(area => area.Facet == from.Map) ?? capture.Areas[0];
                Point2D xy = area.GoLocation == Point3D.Zero ? area.Bounds.Center : new Point2D(area.GoLocation);
                p = new Point3D(xy.X, xy.Y, area.Facet.GetAverageZ(xy.X, xy.Y));
                from.Map = area.Facet;
            }

            if (obj is ResourceMap rmap)
            {
                p = new Point3D(rmap.BankLocation.X, rmap.BankLocation.Y, rmap.BankMap.GetAverageZ(rmap.BankLocation.X, rmap.BankLocation.Y));
                from.Map = rmap.BankMap;
            }

            // 4/2/2024, Adam allow teleporting down a GreenThornTile (even if it's blocked)
            if (obj is GreenThornTile tile)
            {
                p = GreenThornTile.PointDestination;
                from.Map = GreenThornTile.MapDestination != null && GreenThornTile.MapDestination != Map.Internal ? GreenThornTile.MapDestination : from.Map;
            }

            // 5/26/2021, Adam: allow teleporting to a recall rune destination (even if it's blocked)
            if (obj is RecallRune rune)
            {
                p = (obj as RecallRune).Target;
                from.Map = rune.TargetMap != null && rune.TargetMap != Map.Internal ? rune.TargetMap : from.Map;
            }

            // 5/26/2021, Adam: allow teleporting to a TreasureMap destination (even if it's blocked)
            if (obj is TreasureMap tm)
            {
                p = new Point3D((obj as TreasureMap).ChestLocation, e.Mobile.Map.GetAverageZ((obj as TreasureMap).ChestLocation.X, (obj as TreasureMap).ChestLocation.Y));
                from.Map = tm.ChestMap != null && tm.ChestMap != Map.Internal ? tm.ChestMap : from.Map;
            }

            // 10/16/22, Adam: allow teleporting to moongate/teleporter locations
            if (obj is Moongate mg)
            {
                p = mg.PointDest;
                from.Map = mg.MapDest ?? from.Map;
            }
            if (obj is Teleporter tp) // includes Sungates
            {
                p = tp.PointDest;
                from.Map = tp.MapDest ?? from.Map;
            }

            if (p == null)
                return;

            SpellHelper.GetSurfaceTop(ref p);

            CommandLogging.WriteLine(from, "{0} {1} teleporting to {2}", from.AccessLevel, CommandLogging.Format(from), new Point3D(p));

            Point3D fromLoc = from.Location;
            Point3D toLoc = new Point3D(p);

            from.Location = toLoc;
            from.ProcessDelta();

            if (!from.Hidden)
            {
                Effects.SendLocationParticles(EffectItem.Create(fromLoc, from.Map, EffectItem.DefaultDuration), 0x3728, 10, 10, 2023);
                Effects.SendLocationParticles(EffectItem.Create(toLoc, from.Map, EffectItem.DefaultDuration), 0x3728, 10, 10, 5023);

                from.PlaySound(0x1FE);
            }
        }
    }

    public class DismountCommand : BaseCommand
    {
        public DismountCommand()
        {
            AccessLevel = AccessLevel.GameMaster;
            Supports = CommandSupport.AllMobiles;
            Commands = new string[] { "Dismount" };
            ObjectTypes = ObjectTypes.Mobiles;
            Usage = "Dismount";
            Description = "Forcefully dismounts a given target.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            Mobile from = e.Mobile;
            Mobile mob = (Mobile)obj;

            CommandLogging.WriteLine(from, "{0} {1} dismounting {2}", from.AccessLevel, CommandLogging.Format(from), CommandLogging.Format(mob));

            bool takenAction = false;

            for (int i = 0; i < mob.Items.Count; ++i)
            {
                Item item = (Item)mob.Items[i];

                if (item is IMountItem)
                {
                    IMount mount = ((IMountItem)item).Mount;

                    if (mount != null)
                    {
                        mount.Rider = null;
                        takenAction = true;
                    }

                    if (mob.Items.IndexOf(item) == -1)
                        --i;
                }
            }

            for (int i = 0; i < mob.Items.Count; ++i)
            {
                Item item = (Item)mob.Items[i];

                if (item.Layer == Layer.Mount)
                {
                    takenAction = true;
                    item.Delete();
                    --i;
                }
            }

            if (takenAction)
                AddResponse("They have been dismounted.");
            else
                LogFailure("They were not mounted.");
        }
    }

    public class RestockCommand : BaseCommand
    {
        public RestockCommand()
        {
            AccessLevel = AccessLevel.GameMaster;
            Supports = CommandSupport.AllNPCs;
            Commands = new string[] { "Restock" };
            ObjectTypes = ObjectTypes.Mobiles;
            Usage = "Restock";
            Description = "Manually restocks a targeted vendor, refreshing the quantity of every item the vendor sells to the maximum. This also invokes the maximum quantity adjustment algorithms.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            if (obj is BaseVendor)
            {
                CommandLogging.WriteLine(e.Mobile, "{0} {1} restocking {2}", e.Mobile.AccessLevel, CommandLogging.Format(e.Mobile), CommandLogging.Format(obj));

                ((BaseVendor)obj).Restock();
                AddResponse("The vendor has been restocked.");
            }
            else
            {
                AddResponse("That is not a vendor.");
            }
        }
    }

    public class GetTypeCommand : BaseCommand
    {
        public GetTypeCommand()
        {
            AccessLevel = AccessLevel.Counselor;
            Supports = CommandSupport.All;
            Commands = new string[] { "GetType" };
            ObjectTypes = ObjectTypes.All;
            Usage = "GetType";
            Description = "Gets the type name of a targeted object.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            if (obj == null)
            {
                AddResponse("The object is null.");
            }
            else
            {
                Type type = obj.GetType();

                if (type.DeclaringType == null)
                    AddResponse(string.Format("The type of that object is {0}.", type.Name));
                else
                    AddResponse(string.Format("The type of that object is {0}.", type.FullName));
            }
        }
    }

    public class GetCommand : BaseCommand
    {
        public GetCommand()
        {
            AccessLevel = AccessLevel.Counselor;
            Supports = CommandSupport.All;
            Commands = new string[] { "Get" };
            ObjectTypes = ObjectTypes.All;
            Usage = "Get <propertyName>";
            Description = "Gets a property value by name of a targeted object.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            if (e.Length == 1)
            {
                string result = Properties.GetValue(e.Mobile, obj, e.GetString(0));

                if (result == "Property not found." || result == "Property is write only." || result.StartsWith("Getting this property"))
                    LogFailure(result);
                else
                    AddResponse(result);
            }
            else
            {
                LogFailure("Format: Get <propertyName>");
            }
        }
    }
    /// <summary>
    /// Only useful on developer's machines as the developer's/Server's clipboard will be used
    /// </summary>
    public class CopyCommand : BaseCommand
    {
        public CopyCommand()
        {
            AccessLevel = AccessLevel.Counselor;
            Supports = CommandSupport.All;
            Commands = new string[] { "Copy" };
            ObjectTypes = ObjectTypes.All;
            Usage = "Copy <propertyName>";
            Description = "Copies a property value by name of a targeted object to the clipboard.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            string result = string.Empty;
            if (e.Length == 1)
            {
                result = Properties.GetValue(e.Mobile, obj, e.GetString(0));

                if (result == "Property not found." || result == "Property is write only." || result.StartsWith("Getting this property"))
                    LogFailure(result);
                else
                    AddResponse(result);
            }
            else
            {
                LogFailure("Format: Copy <propertyName>");
            }

            if (Responses.Count > 0)
            {
                string[] tokens = result.Split(' ');
                string text = string.Empty;
                bool recording = false;
                for (int i = 0; i < tokens.Length; i++)
                {
                    if (recording == true)
                        text += tokens[i] + " ";
                    else if (recording == false && tokens[i] == "=")
                        recording = true;
                }
                text = text.Trim().Trim('\"');
                ClipboardService.SetText(text);
            }
        }
    }

    public class AliasedSetCommand : BaseCommand
    {
        private string m_Name;
        private string m_Value;

        public AliasedSetCommand(AccessLevel level, string command, string name, string value, ObjectTypes objects)
        {
            m_Name = name;
            m_Value = value;

            AccessLevel = level;

            if (objects == ObjectTypes.Items)
                Supports = CommandSupport.AllItems;
            else if (objects == ObjectTypes.Mobiles)
                Supports = CommandSupport.AllMobiles;
            else
                Supports = CommandSupport.All;

            Commands = new string[] { command };
            ObjectTypes = objects;
            Usage = command;
            Description = string.Format("Sets the {0} property to {1}.", name, value);
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            string result = Properties.SetValue(e.Mobile, obj, m_Name, m_Value);

            if (result == "Property has been set.")
                AddResponse(result);
            else
                LogFailure(result);
        }
    }

    public class SetCommand : BaseCommand
    {
        public SetCommand()
        {
            AccessLevel = AccessLevel.Counselor;
            Supports = CommandSupport.All;
            Commands = new string[] { "Set" };
            ObjectTypes = ObjectTypes.Both;
            Usage = "Set <propertyName> <value>";
            Description = "Sets a property value by name of a targeted object.";
        }

        // [set name refused because another account holds the name: an Owner is offered the take (NameRegistry: the name
        //  becomes the player's account's alone; other accounts' characters with it are renamed 'Generic Player' with a
        //  name change deed, here now and elsewhere at startup or login). False: not offered (the usual refusal).
        private static bool OfferTake(Mobile from, Mobile target, string name)
        {
            if (from.AccessLevel < AccessLevel.Owner || !Server.Engines.NameRegistry.Enforced || target.Account is not Account acct
                || Server.Engines.NameRegistry.Placeholder(name))
                return false;
            from.SendGump(new WarningGump(1060637, 30720, Server.Engines.NameRegistry.TakePreview(name, acct.Username), 0xFFC000, 420, 320,
                new WarningGumpCallback(Server.Engines.NameRegistry.ConfirmTake), new object[] { target, name }));
            from.SendMessage("Names: '{0}' is reserved by another account: confirm or cancel the take.", name);
            return true;
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            if (e.Length >= 2)
            {
                Mobile from = e.Mobile;
                string[] tokens = e.ArgString.Split(' ');
                List<string> restricted_words = new() { "map", "location", "x", "y", "z" };
                List<string> input = new(tokens);
                bool restricted = input.Intersect(restricted_words, StringComparer.OrdinalIgnoreCase).ToList().Count > 0;

                if (obj is Item item && restricted && Utility.IsRestrictedObject(item) && from.AccessLevel < AccessLevel.Owner)
                {
                    string text = string.Format(string.Format("{0}s are not authorized to change core shard assets in this way.", from.AccessLevel));
                    CommandLogging.WriteLine(from, "{0} {1} attempting change map or location {2}", from.AccessLevel, CommandLogging.Format(from), CommandLogging.Format(item));
                    LogFailure(text);
                    return;
                }

                for (int i = 0; (i + 1) < e.Length; i += 2)
                {
                    string propName = e.GetString(i);
                    string propValue = e.GetString(i + 1);

                    // For Mortalis/Seasons, gate [set name <something>] for player mobiles so staff cannot bypass
                    // normal reserved-name conflict rules.
                    if (obj is Mobile targetMobile && Core.RuleSets.UsesReservedNames() &&
                        targetMobile.Player &&
                        string.Equals(propName, "Name", StringComparison.OrdinalIgnoreCase))
                    {
                        bool self;

                        if (NameVerification.IsNameConflict(targetMobile, propValue, out self))
                        {
                            if (self)
                                LogFailure("That account is already using that name.");
                            else if (!OfferTake(from, targetMobile, propValue))
                                LogFailure("That name is already reserved by another account.");

                            continue;
                        }
                        // family-wide: the name is the player's account's from now on (NameRegistry)
                        if (Server.Engines.NameRegistry.Enforced && targetMobile.Account is Server.Accounting.Account targetAccount
                            && Server.Engines.NameRegistry.Claim(propValue, targetAccount.Username) != Server.Engines.NameRegistry.ClaimResult.Claimed)
                        {
                            if (!OfferTake(from, targetMobile, propValue))
                                LogFailure("That name is already reserved by another account.");
                            continue;
                        }
                    }

                    string result = Properties.SetValue(e.Mobile, obj, propName, propValue);

                    if (result == "Property has been set.")
                        AddResponse(result);
                    else
                        LogFailure(result);
                }
            }
            else
            {
                LogFailure("Format: Set <propertyName> <value>");
            }
        }
    }

    public class CatCommand : BaseCommand
    {
        public CatCommand()
        {
            AccessLevel = AccessLevel.Counselor;
            Supports = CommandSupport.All;
            Commands = new string[] { "Cat" };
            ObjectTypes = ObjectTypes.Both;
            Usage = "Cat <property>";
            Description = "Concatenates a freshly [copied property, as string, with the clipboard.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            Clipboard clipboard = new Clipboard();
            string? text = clipboard.GetText();

            if (e.Length == 1)
            {
                string result = Properties.GetValue(e.Mobile, obj, e.GetString(0));

                if (result == "Property not found." || result == "Property is write only." || result.StartsWith("Getting this property"))
                    LogFailure(result);
                else
                {
                    text += ", " + result.Substring(result.IndexOf("=") + 1).Trim();
                    clipboard.SetText(text);
                    AddResponse(text);
                }

            }
            else
            {
                LogFailure("Format: Cat <propertyName>");
            }
        }
    }

    public class DeleteCommand : BaseCommand
    {
        public DeleteCommand()
        {
            AccessLevel = AccessLevel.GameMaster;
            Supports = CommandSupport.AllNPCs | CommandSupport.AllItems;
            Commands = new string[] { "Delete", "Remove" };
            ObjectTypes = ObjectTypes.Both;
            Usage = "Delete";
            Description = "Deletes a targeted item or mobile. Does not delete players.";
        }

        private void OnConfirmCallback(Mobile from, bool okay, object state)
        {
            object[] states = (object[])state;
            CommandEventArgs e = (CommandEventArgs)states[0];
            ArrayList list = (ArrayList)states[1];

            bool flushToLog = false;

            if (okay)
            {
                AddResponse("Delete command confirmed.");
                bool wasLogging = CommandLogging.Enabled;
                flushToLog = list.Count > 20 && wasLogging;
                if (flushToLog)
                    CommandLogging.Enabled = false;

                try
                {
                    DeleteBatch(e, list);
                }
                finally
                {
                    CommandLogging.Enabled = wasLogging;
                }
            }
            else
            {
                AddResponse("Delete command aborted.");
            }

            Flush(from, flushToLog);
        }

        public override void ExecuteList(CommandEventArgs e, ArrayList list)
        {
            if (list.Count > 1)
            {
                e.Mobile.SendGump(new WarningGump(1060637, 30720, string.Format("You are about to delete {0} objects. This cannot be undone without a full server revert.<br><br>Continue?", list.Count), 0xFFC000, 420, 280, new WarningGumpCallback(OnConfirmCallback), new object[] { e, list }));
                AddResponse("Awaiting confirmation...");
            }
            else
            {
                base.ExecuteList(e, list);
            }
        }

        private void DeleteBatch(CommandEventArgs e, ArrayList list)
        {
            const int maxExamples = 3;
            List<string> examples = new(maxExamples);
            int deleted = 0;
            int items = 0;

            foreach (object target in list)
            {
                if (!TryDelete(e, target))
                    continue;

                deleted++;
                if (target is Item)
                    items++;
                if (examples.Count < maxExamples)
                    examples.Add(CommandLogging.Format(target).ToString()!);
            }

            if (deleted == 0)
                return;

            string kind = items == deleted ? "item" : items == 0 ? "mobile" : "object";
            int more = deleted - examples.Count;
            string remainder = more > 0 ? $", ... (+{more} more)" : string.Empty;
            ReportDelete(e.Mobile, $"{deleted} {kind}{(deleted == 1 ? "" : "s")}. {string.Join(", ", examples)}{remainder}");
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            if (TryDelete(e, obj))
                ReportDelete(e.Mobile, $"{CommandLogging.Format(obj)}.");
        }

        private static void ReportDelete(Mobile from, string description)
        {
            Utility.Monitor.WriteLine($"{from.AccessLevel} {CommandLogging.Format(from)} deleted {description}",
                adminEvent: AdminEvent.Commands);
        }

        private bool TryDelete(CommandEventArgs e, object obj)
        {
            if (obj is Item item)
            {
                if (Utility.IsRestrictedObject(item) && e.Mobile.AccessLevel < AccessLevel.Owner)
                {
                    AddResponse(string.Format("{0}s are not authorized to delete core shard assets.", e.Mobile.AccessLevel));
                    CommandLogging.WriteLine(e.Mobile, "{0} {1} attempting to delete {2}", e.Mobile.AccessLevel, CommandLogging.Format(e.Mobile), CommandLogging.Format(obj));
                    return false;
                }

                CommandLogging.WriteLine(e.Mobile, "{0} {1} deleting {2}", e.Mobile.AccessLevel, CommandLogging.Format(e.Mobile), CommandLogging.Format(obj));

                bool wasDeleted = item.Deleted;
                item.Delete();
                AddResponse("The item has been deleted.");
                return !wasDeleted && item.Deleted;
            }
            else if (obj is Mobile mobile && !mobile.Player)
            {
                CommandLogging.WriteLine(e.Mobile, "{0} {1} deleting {2}", e.Mobile.AccessLevel, CommandLogging.Format(e.Mobile), CommandLogging.Format(obj));
                bool wasDeleted = mobile.Deleted;
                mobile.Delete();
                AddResponse("The mobile has been deleted.");
                return !wasDeleted && mobile.Deleted;
            }

            LogFailure("That cannot be deleted.");
            return false;
        }
    }

    public class KillCommand : BaseCommand
    {
        private bool m_Value;

        public KillCommand(bool value)
        {
            m_Value = value;

            AccessLevel = AccessLevel.GameMaster;
            Supports = CommandSupport.AllMobiles;
            Commands = value ? new string[] { "Kill" } : new string[] { "Resurrect", "Res" };
            ObjectTypes = ObjectTypes.Mobiles;

            if (value)
            {
                Usage = "Kill";
                Description = "Kills a targeted player or npc.";
            }
            else
            {
                Usage = "Resurrect";
                Description = "Resurrects a targeted ghost.";
            }
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            Mobile mob = (Mobile)obj;
            Mobile from = e.Mobile;

            if (m_Value)
            {
                if (!mob.Alive)
                {
                    LogFailure("They are already dead.");
                }
                else if (!mob.CanBeDamaged())
                {
                    LogFailure("They cannot be harmed.");
                }
                else
                {
                    CommandLogging.WriteLine(from, "{0} {1} killing {2}", from.AccessLevel, CommandLogging.Format(from), CommandLogging.Format(mob));
                    mob.Kill();

                    AddResponse("They have been killed.");
                }
            }
            else
            {
                if (mob.IsDeadBondedPet)
                {
                    BaseCreature? bc = mob as BaseCreature;

                    if (bc != null)
                    {
                        CommandLogging.WriteLine(from, "{0} {1} resurrecting {2}", from.AccessLevel, CommandLogging.Format(from), CommandLogging.Format(mob));

                        bc.PlaySound(0x214);
                        bc.FixedEffect(0x376A, 10, 16);

                        bc.ResurrectPet();

                        AddResponse("It has been resurrected.");
                    }
                }
                else if (!mob.Alive)
                {
                    CommandLogging.WriteLine(from, "{0} {1} resurrecting {2}", from.AccessLevel, CommandLogging.Format(from), CommandLogging.Format(mob));

                    mob.PlaySound(0x214);
                    mob.FixedEffect(0x376A, 10, 16);

                    mob.Resurrect();

                    AddResponse("They have been resurrected.");
                }
                else
                {
                    LogFailure("They are not dead.");
                }
            }
        }
    }

    public class HideCommand : BaseCommand
    {
        private bool m_Value;

        public HideCommand(bool value)
        {
            m_Value = value;

            AccessLevel = AccessLevel.Reporter;
            Supports = CommandSupport.AllMobiles;
            Commands = new string[] { value ? "Hide" : "Unhide" };
            ObjectTypes = ObjectTypes.Mobiles;

            if (value)
            {
                Usage = "Hide";
                Description = "Makes a targeted mobile disappear in a puff of smoke.";
            }
            else
            {
                Usage = "Unhide";
                Description = "Makes a targeted mobile appear in a puff of smoke.";
            }
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            Mobile m = (Mobile)obj;

            CommandLogging.WriteLine(e.Mobile, "{0} {1} {2} {3}", e.Mobile.AccessLevel, CommandLogging.Format(e.Mobile), m_Value ? "hiding" : "unhiding", CommandLogging.Format(m));

            Effects.SendLocationEffect(new Point3D(m.X + 1, m.Y, m.Z + 4), m.Map, 0x3728, 13);
            Effects.SendLocationEffect(new Point3D(m.X + 1, m.Y, m.Z), m.Map, 0x3728, 13);
            Effects.SendLocationEffect(new Point3D(m.X + 1, m.Y, m.Z - 4), m.Map, 0x3728, 13);
            Effects.SendLocationEffect(new Point3D(m.X, m.Y + 1, m.Z + 4), m.Map, 0x3728, 13);
            Effects.SendLocationEffect(new Point3D(m.X, m.Y + 1, m.Z), m.Map, 0x3728, 13);
            Effects.SendLocationEffect(new Point3D(m.X, m.Y + 1, m.Z - 4), m.Map, 0x3728, 13);

            Effects.SendLocationEffect(new Point3D(m.X + 1, m.Y + 1, m.Z + 11), m.Map, 0x3728, 13);
            Effects.SendLocationEffect(new Point3D(m.X + 1, m.Y + 1, m.Z + 7), m.Map, 0x3728, 13);
            Effects.SendLocationEffect(new Point3D(m.X + 1, m.Y + 1, m.Z + 3), m.Map, 0x3728, 13);
            Effects.SendLocationEffect(new Point3D(m.X + 1, m.Y + 1, m.Z - 1), m.Map, 0x3728, 13);

            m.PlaySound(0x228);
            m.Hidden = m_Value;

            if (m_Value)
                AddResponse("They have been hidden.");
            else
                AddResponse("They have been revealed.");
        }
    }

    public class FirewallCommand : BaseCommand
    {
        public FirewallCommand()
        {
            AccessLevel = AccessLevel.Administrator;
            Supports = CommandSupport.AllMobiles;
            Commands = new string[] { "Firewall" };
            ObjectTypes = ObjectTypes.Mobiles;
            Usage = "Firewall";
            Description = "Adds a targeted player to the firewall (list of blocked IP addresses). This command does not ban or kick.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            Mobile from = e.Mobile;
            Mobile targ = (Mobile)obj;
            NetState state = targ.NetState;

            if (state != null)
            {
                CommandLogging.WriteLine(from, "{0} {1} firewalling {2}", from.AccessLevel, CommandLogging.Format(from), CommandLogging.Format(targ));

                try
                {
                    Firewall.Add(((IPEndPoint)state.Socket.RemoteEndPoint).Address.ToString());
                    AddResponse("They have been firewalled.");
                }
                catch (Exception ex)
                {
                    LogHelper.LogException(ex);
                    LogFailure(ex.Message);
                }
            }
            else
            {
                LogFailure("They are not online.");
            }
        }
    }

    public class KickCommand : BaseCommand
    {
        private bool m_Ban;

        public KickCommand(bool ban)
        {
            m_Ban = ban;

            AccessLevel = (ban ? AccessLevel.Administrator : AccessLevel.GameMaster);
            Supports = CommandSupport.AllMobiles;
            Commands = new string[] { ban ? "Ban" : "Kick" };
            ObjectTypes = ObjectTypes.Mobiles;

            if (ban)
            {
                Usage = "Ban";
                Description = "Bans the account of a targeted player.";
            }
            else
            {
                Usage = "Kick";
                Description = "Disconnects a targeted player.";
            }
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            Mobile from = e.Mobile;
            Mobile targ = (Mobile)obj;

            if (from.AccessLevel > targ.AccessLevel)
            {
                NetState fromState = from.NetState, targState = targ.NetState;

                if (fromState != null && targState != null)
                {
                    Account? fromAccount = fromState.Account as Account;
                    Account? targAccount = targState.Account as Account;

                    if (fromAccount != null && targAccount != null)
                    {
                        CommandLogging.WriteLine(from, "{0} {1} {2} {3}", from.AccessLevel, CommandLogging.Format(from), m_Ban ? "banning" : "kicking", CommandLogging.Format(targ));

                        targ.Say("I've been {0}!", m_Ban ? "banned" : "kicked");

                        AddResponse(string.Format("They have been {0}.", m_Ban ? "banned" : "kicked"));

                        targState.Dispose();

                        if (m_Ban)
                        {
                            targAccount.Banned = true;
                            targAccount.SetUnspecifiedBan(from);
                            from.SendGump(new BanDurationGump(targAccount));
                        }
                    }
                }
                else if (targState == null)
                {
                    LogFailure("They are not online.");
                }
            }
            else
            {
                LogFailure("You do not have the required access level to do this.");
            }
        }
    }

    // Shared, order-independent parser for the dupe-family commands. Pure function (string[] -> out
    //  values) so it can be unit-tested in isolation, unlike a command handler. Accepts an optional
    //  count plus the flags deep/-deep, shallow/-shallow and inbag/-inbag, and the legacy true/false
    //  (which set 'deep', preserving "[dupe N true"). Returns false with 'error' set on an unknown
    //  token, a repeated count, or an out-of-range amount -- callers report that instead of silently
    //  duping nothing (the old bug: a non-numeric first arg parsed to amount 0).
    public static class DupeArgs
    {
        public const int MaxAmount = 100;

        public static bool Parse(string[] args, int defaultAmount, bool defaultDeep,
            out int amount, out bool deep, out bool inBag, out bool flatten, out string error)
        {
            amount = defaultAmount;
            deep = defaultDeep;
            inBag = false;
            flatten = false;
            error = null;
            bool amountSeen = false;

            if (args != null)
            {
                foreach (string raw in args)
                {
                    if (string.IsNullOrWhiteSpace(raw))
                        continue;

                    string tok = raw.Trim();

                    if (int.TryParse(tok, out int n))
                    {
                        if (amountSeen) { error = "Amount specified more than once."; return false; }
                        amount = n;
                        amountSeen = true;
                        continue;
                    }

                    string flag = tok.StartsWith("-") ? tok.Substring(1) : tok;
                    switch (flag.ToLowerInvariant())
                    {
                        case "deep": deep = true; break;
                        case "shallow": deep = false; break;
                        case "inbag": inBag = true; break;
                        case "static": flatten = true; break;   // addons: flatten to deco statics instead of a faithful copy
                        case "true": deep = true; break;    // legacy: [dupe 1 true
                        case "false": deep = false; break;
                        default:
                            error = string.Format("Unknown argument '{0}'.", tok);
                            return false;
                    }
                }
            }

            if (amount < 1) { error = "Amount must be at least 1."; return false; }
            if (amount > MaxAmount) { error = string.Format("Amount too large (max {0}).", MaxAmount); return false; }
            return true;
        }
    }

    public class DupeCommand : BaseCommand
    {
        private bool m_InBag = false;
        private int m_Amount = 1;
        private bool m_Deep = false;
        private bool m_Flatten = false;

        public DupeCommand()
        {
            AccessLevel = AccessLevel.Administrator;
            Supports = CommandSupport.AllItems | CommandSupport.Area | CommandSupport.Single;
            Commands = new string[] { "Dupe" };
            ObjectTypes = ObjectTypes.Items;
            Usage = "Dupe [amount] [deep] [inbag] [static]";
            Description = "Dupes a targeted item. For an addon (or any component you target -- addons are invisible) it dupes the whole, functional addon to your feet; 'static' flattens it to deco statics (one per component) instead. 'deep' = full recursive copy of an item and its contents; 'inbag' drops copies into the source's container (ignored for addons). Args may be given in any order.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            if (!DupeArgs.Parse(e.Arguments, 1, false, out m_Amount, out m_Deep, out m_InBag, out m_Flatten, out string error))
            {
                LogFailure(error + "  Usage: " + Usage);
                return;
            }

            PerItem(e.Mobile, obj);
        }

        private void PerItem(Mobile from, object targ)
        {
            int made = 0;

            if (!(targ is Item))
            {
                LogFailure("You can only dupe items.");
                return;
            }

            Item source = (Item)targ;

            // Addons are invisible, so a GM targets one of its components. Resolve to the owning addon and
            // dupe the whole, functional addon (BaseAddon.Dupe reconstructs live components) -- the GM no
            // longer needs to know they clicked an addon, and no longer gets a single dead static tile.
            // 'static' opts into flattening the addon to deco statics instead.
            BaseAddon? addon = source switch
            {
                BaseAddon owner => owner,
                AddonComponent component => component.Addon,
                BaseHouseDoorComponent door => door.Addon,
                _ => null
            };

            if (addon != null)
            {
                DupeAddon(from, addon);
                return;
            }

            CommandLogging.WriteLine(
                from,
                "{0} {1} duping {2} (inBag={3}; amount={4}; deep={5})",
                from.AccessLevel,
                CommandLogging.Format(from),
                CommandLogging.Format(targ),
                m_InBag,
                m_Amount,
                m_Deep);

            Container? pack;

            if (m_InBag)
            {
                if (source.Parent is Container)
                    pack = (Container)source.Parent;
                else if (source.Parent is Mobile)
                    pack = ((Mobile)source.Parent).Backpack;
                else
                    pack = null;
            }
            else
            {
                pack = from.Backpack;
            }

            try
            {
                DupeFlags flags = DupeFlags.AddonToStatic;

                if (m_Deep)
                    flags |= DupeFlags.Deep;

                for (int i = 0; i < m_Amount; i++)
                {
                    Item? newItem = Server.DupeUtility.Dupe(source, flags);

                    if (newItem == null)
                        continue;

                    if (pack != null)
                        pack.DropItem(newItem);
                    else
                        newItem.MoveToWorld(from.Location, from.Map);

                    made++;
                }
            }
            catch (Exception ex)
            {
                LogFailure(string.Format("{0}", ex));
                return;
            }

            if (made == 0)
                LogFailure($"Could not dupe {source.GetType().Name} {source.Serial}. See DupeUtility.log.");
            else
                AddResponse($"Duped {source.GetType().Name} {made}/{m_Amount}.");
        }

        // Dupe a whole addon. Default: a faithful, functional copy (BaseAddon.Dupe reconstructs the real
        // derived type and its live components) placed at the GM's feet -- a multi-tile structure can't go
        // in a bag, so inbag is ignored. 'static': the old deco behavior, one Static per component laid out
        // at the GM's feet using each component's Offset.
        private void DupeAddon(Mobile from, BaseAddon addon)
        {
            CommandLogging.WriteLine(
                from,
                "{0} {1} dupe-addon {2} ({3}; amount={4}; static={5})",
                from.AccessLevel,
                CommandLogging.Format(from),
                CommandLogging.Format(addon),
                addon.GetType().Name,
                m_Amount,
                m_Flatten);

            try
            {
                int made = 0;
                for (int i = 0; i < m_Amount; i++)
                {
                    if (m_Flatten)
                    {
                        Server.DupeUtility.FlattenAddonToStatics(addon, from.Location, from.Map);   // shared flatten policy
                        made++;
                    }
                    else
                    {
                        Item? copy = Server.DupeUtility.Dupe(addon, DupeFlags.None);   // faithful: BaseAddon.Dupe reconstructs
                        if (copy == null)
                        {
                            LogFailure(string.Format(
                                "Could not dupe {0} (a data-driven addon should supply its own Dupe()).",
                                addon.GetType().Name));
                            return;
                        }
                        copy.MoveToWorld(from.Location, from.Map);                      // addons can't go in a bag
                        made++;
                    }
                }

                AddResponse(string.Format("Duped {0}{1} x{2} at your feet.",
                    addon.GetType().Name, m_Flatten ? " (static deco)" : "", made));
            }
            catch (Exception ex)
            {
                LogFailure(string.Format("{0}", ex));
            }
        }
    }
    public class DupeToClipboardCommand : BaseCommand
    {
        private bool m_Deep = true;

        public DupeToClipboardCommand()
        {
            AccessLevel = AccessLevel.Administrator;
            Supports = CommandSupport.AllItems | CommandSupport.Single;
            Commands = new string[] { "DupeToClipboard" };
            ObjectTypes = ObjectTypes.Items;
            Usage = "DupeToClipboard [deep|shallow]";
            Description = "Exports an item to XML and copies it to the clipboard. Deep (full recursive copy) by default; 'shallow' for the item alone.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            if (!DupeArgs.Parse(e.Arguments, 1, true, out _, out m_Deep, out _, out _, out string error))
            {
                LogFailure(error + "  Usage: " + Usage);
                return;
            }

            PerItem(e.Mobile, obj);
        }

        private void PerItem(Mobile from, object targ)
        {
            if (!(targ is Item item))
            {
                LogFailure("You can only export items.");
                return;
            }

            try
            {
                DupeFlags flags = DupeFlags.AddonToStatic;

                if (m_Deep)
                    flags |= DupeFlags.Deep;

                string? xml = Server.DupeUtility.DupeToXml(item, flags);

                if (string.IsNullOrWhiteSpace(xml))
                {
                    LogFailure("Failed to export item.");
                    return;
                }

                ClipboardService.SetText(xml);

                CommandLogging.WriteLine(
                    from,
                    "{0} {1} exported {2} to clipboard (deep={3})",
                    from.AccessLevel,
                    CommandLogging.Format(from),
                    CommandLogging.Format(item),
                    m_Deep);

                AddResponse("Item copied to clipboard.");
            }
            catch (Exception ex)
            {
                LogFailure(ex.ToString());
            }
        }
    }
    public class DupeFromClipboardCommand : BaseCommand
    {
        public DupeFromClipboardCommand()
        {
            AccessLevel = AccessLevel.Administrator;
            Supports = CommandSupport.AllItems | CommandSupport.Single | CommandSupport.AllMobiles;
            Commands = new string[] { "DupeFromClipboard" };
            ObjectTypes = ObjectTypes.All;
            Usage = "DupeFromClipboard";
            Description = "Creates an item from XML stored in the clipboard.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            Mobile from = e.Mobile;

            try
            {
                string? xml = ClipboardService.GetText();

                if (string.IsNullOrWhiteSpace(xml))
                {
                    LogFailure("Clipboard is empty.");
                    return;
                }

                Item? item = Server.DupeUtility.DupeFromXml(xml);

                if (item == null)
                {
                    LogFailure("Unable to reconstruct item from clipboard XML.");
                    return;
                }

                if (obj is Mobile mob)
                {
                    Container pack = mob.Backpack;

                    if (pack != null)
                        pack.DropItem(item);
                    else
                        item.MoveToWorld(mob.Location, mob.Map);
                }
                else if (obj is Container container)
                {
                    container.DropItem(item);
                }
                else if (obj is IPoint3D p)
                {
                    Map map = from.Map;

                    if (map == null || map == Map.Internal)
                    {
                        item.Delete();
                        LogFailure("Invalid target map.");
                        return;
                    }

                    Point3D loc = new Point3D(p);
                    item.MoveToWorld(loc, map);
                }
                else
                {
                    item.Delete();
                    LogFailure("Target a mobile, container, or location.");
                    return;
                }

                CommandLogging.WriteLine(
                    from,
                    "{0} {1} imported {2} from clipboard to {3}",
                    from.AccessLevel,
                    CommandLogging.Format(from),
                    CommandLogging.Format(item),
                    CommandLogging.Format(obj));

                AddResponse("Item created from clipboard.");
            }
            catch (Exception ex)
            {
                LogFailure(ex.ToString());
            }
        }
    }
    public class DupeMobileCommand : BaseCommand
    {
        public DupeMobileCommand()
        {
            AccessLevel = AccessLevel.Administrator;
            Supports = CommandSupport.AllMobiles | CommandSupport.AllNPCs;// | CommandSupport.Area | CommandSupport.Single;
            Commands = new string[] { "DupeMobile" };
            ObjectTypes = ObjectTypes.Mobiles;
            Usage = "DupeMobile";
            Description = "Dupes a targeted mobile.";
        }

        public override void Execute(CommandEventArgs e, object obj)
        {
            DoDupe(e.Mobile, obj);
        }

        private void DoDupe(Mobile from, object targ)
        {
            bool done = false;
            if (targ is not Mobile)
            {
                LogFailure("You can only dupe mobiles.");
                return;
            }

            CommandLogging.WriteLine(from, "{0} {1} duping {2})",
                from.AccessLevel, CommandLogging.Format(from), CommandLogging.Format(targ));

            Mobile copy = (Mobile)targ;

            try
            {

                Mobile? new_mobile = null;
                new_mobile = Utility.Dupe(copy);
                new_mobile.MoveToWorld(from.Location, from.Map);
                done = true;
            }
            catch (Exception ex)
            {
                LogFailure(string.Format("{0}", ex.ToString()));
                return;
            }

            if (!done)
                LogFailure("Unable to dupe.  Item must have a 0 parameter constructor.");
            else
                AddResponse("Done.");
        }
    }
}