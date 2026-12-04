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

/* Engines/CoreManagement/ClientManagementConsole.cs
 * ChangeLog
 *  11/23/26, Adam (client enforcement enum; one block)
 *      The four ForceGMN / WarnBadGMN bools are two ClientEnforcement props now, GMNCUOPolicy and GMNRZRPolicy
 *      (Off | Warn | Kick).
 *      The DEBUG and Release copies of these props differed only in the write AccessLevel, so they fold into one
 *      block with a GMNWriteAccess const (Administrator in DEBUG, Owner in Release).
 *  11/21/26, Adam (warnings in Release)
 *      WarnBadGMNCUO and WarnBadGMNRZR exist in Release builds too (they were Debug only, so production's console
 *      couldn't show or change them), marked [ResetAtStartup] like the rest.
 *  11/19/26, Adam (ResetAtStartup)
 *      The settings OwnerTools.ShardInit sets at every start are marked [ResetAtStartup] (ForceGMNCUO, ForceGMNRZR,
 *      WarnBadGMNCUO, WarnBadGMNRZR, the account limits): settable again, to test in game; staff are told a change lasts
 *      until the next restart, and the props gump shows them in yellow.
 *	8/26/2023, Adam
 *		Created.
 *  3/18/26, Luke
 *      Refactored to inherit from BaseConsole.
 */

namespace Server.Engines.Consoles
{
    public class ClientManagementConsole : BaseConsole
    {
        [Constructable]
        public ClientManagementConsole()
            : base("Client Management Console")
        {
        }

        public ClientManagementConsole(Serial serial)
            : base(serial)
        {
        }

        // In a dev build GMs may tweak these; in production they are owner-only.
#if DEBUG
        private const AccessLevel GMNWriteAccess = AccessLevel.Administrator;
#else
        private const AccessLevel GMNWriteAccess = AccessLevel.Owner;
#endif

        // How we treat a client / Razor that isn't our customized build (Off | Warn | Kick; see CoreAI.ClientEnforcement).
        //  OwnerTools.ShardInit resets these at every start, so [ResetAtStartup] tells staff a change here lasts only
        //  until the next restart (the props gump shows them in yellow).
        [CommandProperty(AccessLevel.GameMaster, GMNWriteAccess)]
        [ResetAtStartup("OwnerTools.ShardInit")]
        public static ClientEnforcement GMNCUOPolicy
        {
            get => CoreAI.GMNCUOPolicy;
            set => CoreAI.GMNCUOPolicy = value;
        }

        [CommandProperty(AccessLevel.GameMaster, GMNWriteAccess)]
        [ResetAtStartup("OwnerTools.ShardInit")]
        public static ClientEnforcement GMNRZRPolicy
        {
            get => CoreAI.GMNRZRPolicy;
            set => CoreAI.GMNRZRPolicy = value;
        }

        // Testing aids: pretend the next connection failed the 'Code' test. Not serialized, not reset at startup.
        [CommandProperty(AccessLevel.GameMaster, GMNWriteAccess)]
        public static bool FakeBadGMNCUO
        {
            get => CoreAI.FakeBadGMNCUO;
            set => CoreAI.FakeBadGMNCUO = value;
        }

        [CommandProperty(AccessLevel.GameMaster, GMNWriteAccess)]
        public static bool FakeBadGMNRZR
        {
            get => CoreAI.FakeBadGMNRZR;
            set => CoreAI.FakeBadGMNRZR = value;
        }

        [CommandProperty(AccessLevel.Administrator)]
        public bool IPBinderEnabled
        {
            get => CoreAI.IsDynamicFeatureSet(CoreAI.FeatureBits.IPBinderEnabled);
            set
            {
                if (value)
                    CoreAI.SetDynamicFeature(CoreAI.FeatureBits.IPBinderEnabled);
                else
                    CoreAI.ClearDynamicFeature(CoreAI.FeatureBits.IPBinderEnabled);
            }
        }

        [CommandProperty(AccessLevel.Owner)]
        [ResetAtStartup("OwnerTools.ShardInit")]
        public int MaxConcurrentAddresses
        {
            get => CoreAI.MaxConcurrentAddresses;
            // configured in ShardInit() (a change here lasts until the next restart)
            set => CoreAI.MaxConcurrentAddresses = value;
        }

        [CommandProperty(AccessLevel.Owner)]
        [ResetAtStartup("OwnerTools.ShardInit")]
        public int MaxCharactersPerAccount
        {
            get => CoreAI.MaxCharactersPerAccount;
            // configured in ShardInit() (a change here lasts until the next restart)
            set => CoreAI.MaxCharactersPerAccount = value;
        }
        [CommandProperty(AccessLevel.Administrator)]
        [ResetAtStartup("OwnerTools.ShardInit")]
        public static int MaxAccountsPerIP
        {
            get => CoreAI.MaxAccountsPerIP;
            // configured in ShardInit() (a change here lasts until the next restart)
            set => CoreAI.MaxAccountsPerIP = value;
        }

        [CommandProperty(AccessLevel.Administrator)]
        [ResetAtStartup("OwnerTools.ShardInit")]
        public static int MaxAccountsPerMachine
        {
            get => CoreAI.MaxAccountsPerMachine;
            // configured in ShardInit() (a change here lasts until the next restart)
            set => CoreAI.MaxAccountsPerMachine = value;
        }

        [CommandProperty(AccessLevel.GameMaster, AccessLevel.Administrator)]
        public bool RazorNegFeaturesEnabled
        {
            get => CoreAI.IsDynamicFeatureSet(CoreAI.FeatureBits.RazorNegotiateFeaturesEnabled);
            set
            {
                if (value)
                    CoreAI.SetDynamicFeature(CoreAI.FeatureBits.RazorNegotiateFeaturesEnabled);
                else
                    CoreAI.ClearDynamicFeature(CoreAI.FeatureBits.RazorNegotiateFeaturesEnabled);
            }
        }

        [CommandProperty(AccessLevel.GameMaster, AccessLevel.Administrator)]
        public bool RazorNegWarnAndKick
        {
            get => CoreAI.IsDynamicFeatureSet(CoreAI.FeatureBits.RazorNegotiateWarnAndKick);
            set
            {
                if (value)
                    CoreAI.SetDynamicFeature(CoreAI.FeatureBits.RazorNegotiateWarnAndKick);
                else
                    CoreAI.ClearDynamicFeature(CoreAI.FeatureBits.RazorNegotiateWarnAndKick);
            }
        }

        public override void OnDoubleClick(Mobile from)
        {
            if (from.AccessLevel > AccessLevel.Administrator)
                from.SendGump(new Server.Gumps.PropertiesGump(from, this));
        }
        public override void Serialize(GenericWriter writer)
        {
            base.Serialize(writer);
            writer.Write((int)0); // version
        }

        public override void Deserialize(GenericReader reader)
        {
            base.Deserialize(reader);
            int version = reader.ReadInt();
        }
    }
}