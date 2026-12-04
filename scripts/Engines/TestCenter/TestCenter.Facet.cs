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

/* Scripts\Engines\TestCenter\TestCenter.Facet.cs
 * CHANGELOG
 *	12/3/2026, Adam (DeleteGivingStones)
 *	    Added DeleteGivingStones(Map): delete every "giving stone" (TestCenterStone) on a facet, used by [ftc
 *	    -disable so the item dispenser goes away with the facet. The only legitimate giving stone now lives on
 *	    the Test Center shard (West Brit Bank), not on a facet.
 *	    Preserve the West Brit Bank fixture when disabling a facet on the standalone Test Center.
 *	12/3/2026, Adam (FacetTestCenter / [ftc)
 *	    Facet-wide Test Center is now a runtime toggle instead of being fixed in Configure(). The configured facets
 *	    (default Trammel/Map.TestCenter) live in a mutable set with Enable/Disable, persisted in CoreAI.xml
 *	    (FacetTestCenterFacets; an absent element keeps the Configure() default, so existing shards stay enabled).
 *	    Disable kicks (disconnects) every clone on the facet first -- no jailing fires, and their next login deletes
 *	    the clone and restores the player -- then clears the facet so IsTestCenter() goes false and the entry/exit
 *	    teleporters (TestCenterTeleporter) go inert. The [FacetTestCenter / [ftc command (Owner) is denied on a
 *	    Test Center shard (Core.GMNTC_CFG). See Commands\FacetTestCenter.cs, Teleporter.cs, CoreAI.OnSave/OnLoad.
 *	    The quarantine enforcement (TestCenterPolicy, and the obsolete TestCenterRegion) gates on Enabled /
 *	    IsTestCenter so it toggles with ftc: a player pulled onto a disabled Test Center facet is not jailed,
 *	    and the CJailClones cron (TestCenterPolicy.Sweep) is inert while ftc is off.
 *	5/2/2026, Adam
 *	    first check in
 */

using System.Collections.Generic;
using System.Linq;
using Server.Items;
using Server.Mobiles;
using Server.Network;


namespace Server.Engines
{
    public class TestCenterFacet
    {
        private static readonly HashSet<Map> m_TestCenterMaps = new HashSet<Map>();

        [CallPriority(20)]// must load after map definitions
        public static void Configure()
        {
            // ====================== CONFIGURE TEST CENTER FACETS HERE ======================
            m_TestCenterMaps.Add(Map.TestCenter);
        }

        public static void Initialize()
        {
            EventSink.Speech += new SpeechEventHandler(OnSpeech_Facet);
        }

        private static void OnSpeech_Facet(SpeechEventArgs args)
        {
            TestCenterCommands.TCHelpGump.EventSink_Speech(args, IsTestCenter);
            TestCenterCommands.TCSetSkills.EventSink_Speech(args, IsTestCenter);
        }

        /// <summary>
        /// Returns true if the map is a Test Center facet.
        /// </summary>
        public static bool IsTestCenter(Map map)
        {
            return map != null && m_TestCenterMaps.Contains(map);
        }

        /// <summary>
        /// Returns true if the mobile is currently on a Test Center facet.
        /// </summary>
        public static bool IsTestCenter(Mobile m)
        {
            return m != null && IsTestCenter(m.Map);
        }

        /// <summary>The facets currently configured as Test Center (a snapshot).</summary>
        public static IEnumerable<Map> EnabledFacets => m_TestCenterMaps.ToArray();

        /// <summary>True while any facet is configured as Test Center -- i.e. the quarantine is active somewhere.
        /// The enforcement (TestCenterPolicy) consults this so it tracks the [ftc toggle.</summary>
        public static bool Enabled => m_TestCenterMaps.Count > 0;

        /// <summary>
        /// Enable facet-wide Test Center on a facet. Returns true if it was newly enabled, false if it was
        /// already enabled.
        /// </summary>
        public static bool Enable(Map map)
        {
            return map != null && m_TestCenterMaps.Add(map);
        }

        /// <summary>
        /// Disable facet-wide Test Center on a facet. First kicks (disconnects) every clone on that facet so no
        /// jailing fires -- their next login deletes the clone and restores the player -- then clears the facet so
        /// IsTestCenter() goes false and the entry/exit teleporters (TestCenterTeleporter) go inert.
        /// Returns the number of clones kicked, or -1 if the facet was not enabled.
        /// </summary>
        public static int Disable(Map map)
        {
            if (map == null || !m_TestCenterMaps.Contains(map))
                return -1;

            int kicked = KickClones(map);   // 1. kick the clones
            m_TestCenterMaps.Remove(map);   // 2. close the facet (the teleporters follow IsTestCenter)
            return kicked;
        }

        // Disconnect every online clone standing on the facet (the same mechanism as [kick: NetState.Dispose).
        private static int KickClones(Map map)
        {
            int count = 0;
            foreach (NetState ns in NetState.Instances.ToArray())
            {
                if (ns != null && ns.Mobile is PlayerMobile pm && !pm.Deleted && pm.Clone && pm.Map == map)
                {
                    ns.Dispose();
                    count++;
                }
            }
            return count;
        }

        /// <summary>
        /// Delete giving stones on the selected facet. Keep one West Brit Bank fixture on the standalone Test
        /// Center shard. Returns the number deleted for [ftc -disable.
        /// </summary>
        public static int DeleteGivingStones(Map map)
        {
            if (map == null)
                return 0;

            bool keepFixture = Core.RuleSets.TestCenterRules() && (map == Map.Felucca || map == Map.TestCenter);
            int count = 0;
            foreach (Item item in World.Items.Values.ToArray())
            {
                if (item is not TestCenterStone { Deleted: false } stone || stone.Map != map)
                    continue;

                if (keepFixture && stone.Parent == null && stone.Location == TestCenterStone.WestBritainBankLocation)
                {
                    keepFixture = false;
                    continue;
                }

                stone.Delete();
                count++;
            }
            return count;
        }

        /// <summary>
        /// CoreAI.xml persistence: the configured facets as a comma-separated list of map indices, or "(none)" when
        /// all are disabled (so the all-disabled state round-trips distinctly from an absent element).
        /// </summary>
        public static string SerializeFacets()
        {
            string[] ids = m_TestCenterMaps.Where(m => m != null).Select(m => m.MapIndex.ToString()).ToArray();
            return ids.Length == 0 ? "(none)" : string.Join(",", ids);
        }

        /// <summary>
        /// CoreAI.xml persistence: replace the configured facets from SerializeFacets() text. An absent element
        /// (older CoreAI.xml) must NOT call this, so the Configure() default (Trammel) stays enabled.
        /// </summary>
        public static void RestoreFacets(string value)
        {
            m_TestCenterMaps.Clear();
            if (string.IsNullOrWhiteSpace(value) || Insensitive.Equals(value.Trim(), "(none)"))
                return;

            foreach (string tok in value.Split(','))
            {
                Map map = Map.Parse(tok.Trim());
                if (map != null && map != Map.Internal)
                    m_TestCenterMaps.Add(map);
            }
        }
    }
}
