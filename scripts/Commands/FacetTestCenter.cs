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

/* Scripts\Commands\FacetTestCenter.cs
 * CHANGELOG
 *	12/3/2026, Adam (ftc on a Test Center shard)
 *	    Allow [ftc with no args (list) and -disable on a Test Center shard (Core.GMNTC_CFG); only -enable is denied
 *	    there. -disable now also deletes every "giving stone" (TestCenterStone) on the facet, since the stone's own
 *	    self-delete checks the physical map, not the ftc toggle. See TestCenterFacet.
 *	12/3/2026, Adam
 *	    first check in
 *	    [FacetTestCenter / [ftc (Owner): list, enable, or disable the facet-wide Test Center (TestCenterFacet).
 *	    No arguments lists the configured Test Center facets. -enable [facet] / -disable [facet] toggle a facet
 *	    (default Trammel/Map.TestCenter). -disable kicks every clone on the facet and leaves the entry/exit
 *	    teleporters inert. Denied on a Test Center shard (Core.GMNTC_CFG). State persists in CoreAI.xml.
 */

using Server.Engines;
using System.Linq;

namespace Server.Commands
{
    public class FacetTestCenterCommand
    {
        public static void Initialize()
        {
            CommandSystem.Register("FacetTestCenter", AccessLevel.Owner, new CommandEventHandler(OnCommand));
            CommandSystem.Register("ftc", AccessLevel.Owner, new CommandEventHandler(OnCommand));
        }

        public static void OnCommand(CommandEventArgs e)
        {
            Mobile from = e.Mobile;

            if (e.Length == 0)
            {
                ListFacets(from);
                return;
            }

            string op = e.GetString(0).ToLowerInvariant();
            if (op != "-enable" && op != "-disable")
            {
                from.SendMessage("Usage: {0}FacetTestCenter [-enable | -disable] [facet]", CommandSystem.CommandPrefix);
                return;
            }

            // The facet is optional; default to Trammel (Map.TestCenter), the only facet ever configured as TC.
            Map facet = Map.TestCenter;
            if (e.Length >= 2)
            {
                facet = Map.Parse(e.GetString(1));
                if (facet == null || facet == Map.Internal)
                {
                    from.SendMessage("'{0}' is not a valid facet.", e.GetString(1));
                    return;
                }
            }

            if (op == "-enable")
            {
                // The facet-wide Test Center is meaningless on a server-wide Test Center shard: the whole shard is a
                //  Test Center there. List and -disable (cleanup) are allowed, but enabling is denied.
                if (Core.GMNTC_CFG)
                {
                    from.SendMessage("Facet Test Center cannot be enabled on a Test Center shard.");
                    return;
                }

                if (TestCenterFacet.Enable(facet))
                    from.SendMessage("Facet Test Center enabled on {0}.", facet);
                else
                    from.SendMessage("Facet Test Center was already enabled on {0}.", facet);
            }
            else // -disable
            {
                int kicked = TestCenterFacet.Disable(facet);
                int stones = TestCenterFacet.DeleteGivingStones(facet);
                if (kicked < 0)
                    from.SendMessage("Facet Test Center was already disabled on {0}.{1}", facet,
                        stones > 0 ? string.Format(" Removed {0} giving stone{1}.", stones, stones == 1 ? "" : "s") : "");
                else
                    from.SendMessage("Facet Test Center disabled on {0}. Kicked {1} clone{2}; removed {3} giving stone{4}; the entry/exit teleporters are now inactive.",
                        facet, kicked, kicked == 1 ? "" : "s", stones, stones == 1 ? "" : "s");
            }
        }

        private static void ListFacets(Mobile from)
        {
            Map[] facets = TestCenterFacet.EnabledFacets.ToArray();
            if (facets.Length == 0)
            {
                from.SendMessage("Facet Test Center is disabled (no facets configured).");
                return;
            }

            from.SendMessage("Facet Test Center is enabled on:");
            foreach (Map m in facets)
                from.SendMessage("  {0}", m);
        }
    }
}
