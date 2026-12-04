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

/***************************************************************************
 * We use GeoLite2 Free Geolocation Data from MaxMind
 * https://dev.maxmind.com/geoip/geolite2-free-geolocation-data
 * EditionIDs GeoLite2-ASN GeoLite2-City GeoLite2-Country
 * 
 * We use this web service to lookup login IP Addresses and tell us the following:
 * 1. Hosting Provider/Data Center, 
 * 2. VPN, 
 * 3. Residential Proxy, 
 * 4. Tor Exit Node, 
 * 5. and Public Proxy.
 * 
 * With this knowledge, and other tools, we can reasonably determine if a user is using some sort of proxy 
 * to get around our MAX CONNECTIONS limits.
 * 
 * You'll want to visit the URL above and sign up for the free GeoLite2.
 * You will get an AccountID and LicenseKey. 
 * 
 * See usage in this file: AcquireIpInfo()
 ***************************************************************************/

/* Scripts/Accounting/AccountHandler.cs
 * ChangeLog:
 *  11/23/26, Adam (game login: who you are comes first; a full review)
 *      Fixed: a game login that broke an IP rule (too many connections or accounts on the IP, or the IP still hot) was
 *      let in without its password, access or ban being looked at: the IP checks came first, and only the first
 *      failure counted. Now the account's access, password and ban are checked first and always refuse; only a login
 *      that passes them is judged by the IP and machine rules (prison, or the machine limit's refusal), as before.
 *      Fixed: BlockedLogin used && across three statuses, so it was never true: with JailLogin a refused password,
 *      access or ban still went through the login bookkeeping (access logged, LastLogin, the GUID).
 *      Fixed: a game login refused before it had an account (an invalid username; an account from the database that
 *      fails its access check) was left accepted, or threw on the missing account. It's refused now. On both logins,
 *      every refusal now counts as an invalid access (AccountAttackLimiter): one from the accounts database didn't.
 *      Fixed: deleting a house owner looked for the heir among the first Count slots, not every slot, so an account
 *      whose characters weren't in the first slots could fail the "sanity check" and refuse the delete.
 *      Review: both logins find or create the account in one place (FindAccount); the game login reads as its rules
 *      (who you are, then the login rules, then the jail sentence); the dead invalid-client and Tor branches (never
 *      reached since 8/26/23: valid_client was always true), the commented-out code and the unused parameters are gone;
 *      UnFuck is DecodeOldClassicUOCredentials; the new-account audit email is one function (one subject); [AccountAccess
 *      lists every limiter it takes; the unused Haven cities are gone. Otherwise behaviour is unchanged: every check
 *      still runs, in the same order, before anything is decided.
 *  11/19/26, Adam (cached ban checks)
 *      Both logins ask Restrictions.IsBannedNow (a fresh read); other ban checks use the cached copy.
 *  11/18/26, Adam (account restrictions)
 *      The account login (the login server's too) refuses a banned account: a ban for every shard stops it at the
 *      login screen. Bans are Engines/Restrictions.
 *  11/18/26, Adam (one account, any capitalisation)
 *      GetBestUNMatch is gone: the accounts database matches usernames in any capitalisation (AccountsDatabase), so
 *      there is no spelling to guess.
 *  8/26/2024, Adam
 *      Console color Yellow for all client login/out etc. actions.
 *  8/15/2024, Adam (GetBestUNMatch)
 *      unfortunately, SQLite database is case-sensitive.
 *      Example: Create the "Adam Ant" account. Next login is with "adam ant". SQLite won't recognize "adam ant"
 *      We will look for the best match here
 *  9/29/2023, Adam (Delete Character and Tor Exit Node)
 *      If a player entered our shard via a Tor Exit Node, the likelihood that they are a bad actor is very high.
 *      Don't know what they are up to, but we have sent them to prison, and disallow them from deleting their character
 *      (so they can start again.)
 *  8/27/2023, Adam (MaxMind.GeoIP2)
 *      Implement IP lookup/analysis to determine many aspects of an IP address. Like for instance, is it a VPN
 *      See also: AccountIPManager.cs
 *  5/4/23, Adam (encrypted credentials)
 *      Our version of CUO (GMNCUO) now user encrypts credentials for EventSink_GameLogin only.
 *      If EventSink_GameLogin detects encrypted credentials, it marks the account as using a valid client,
 *          otherwise it marks the client as using an invalid client.
 *      Currently CoreAI.GMNCUOPolicy is Warn: an invalid client is warned about but still let in. Set it to
 *          Kick to disconnect such logins a short time after they connect.
 *  5/1/23, Yoar (CharDeleteUnrestricted)
 *      Added CoreAI.CharDeleteUnrestricted: Toggle on/off char deletion restriction
 *  4/30/23: Adam (EventSink_GameLogin)
 *      We no longer block players from entering the shard if they have break a login rule, like too many IP addresses.
 *      We now take them out of society by tossing their cheating asses in Prison.
 *      See also: EventSink_Connected in PlayerMobile.cs
 * 12/16/22, Adam (EventSink_AccountLogin)
 *  We no longer make IP checks or hardware checks if this is the LoginServer, that responsibility is passed to
 *      the game-server.
 *  Also, add a [AccountAccess command for selectively turning off/on one or more of the following for testing:
 *      AccountConcurrentIPLimiter, AccountTotalIPLimiter, and AccountHardwareLimiter
 *      PS. the only way to test the AccountHardwareLimiter is to turn off the AccountTotalIPLimiter.
 * 9/6/22, Yoar
 *      Added publish-based Starting City patch in Initialize.
 *      But, I've disabled the publish checks so that all starting cities are in Felucca.
 * 9/4/22, Yoar (WorldZone)
 *      Added support for world zone starting cities.
 * 8/5/22, Adam
 *      When AccountLimiter declines a login, show the connected accounts via DisplayAccountsByIP()
 *      Add the notion of GrandfatheredAccount(bool newAccount). This is because we don't support IPExceptioms any longer
 *      and an existing account was likely allowed via IPException, or admin created.
 * 8/5/22, Adam
 *      Overhaul of EventSink_AccountLogin and EventSink_GameLogin
 *      - EventSink_AccountLogin and EventSink_GameLogin are now nearly identical.
 *      - CreateAccount() no longer adds the account. the temp account must pass all tests before it is added
 *          a. Remove all access checks, those are now post (temp) account creation.
 *      - New: CreateAccountFromDB() Works like CreateAccount(), but creates an account from database knowledge
 *      - New: AccountLimiter.Verify() checks number if accounts associated with the IP
 *      - Fix e.Accepted usage (was setting accepted to true if an account was created, but before any of the validity checks.)
 *      - Add SyncAccountToDB(). When an new account is created via CreateAccount, it is immediately synced to the database
 * 8/4/22, Adam (HardwareLimiter.Verify(acct))
 *  The problem with our system is that via seeding, we create more accounts than what should be allowed. 1 on Mortalis/SP for instance.
 *  Until I can figure this out, I ban the second account attempting to login when the HardwareLimiter detects as second account.
 *  The banning is necessary since HardwareLimiter only blocks concurrent connections, but doesn't stop players from simply switching accounts.
 *  I.e., they will have 3 accounts on Mortalis to chose from.
 *  This is still in development.
 * 8/1/22, Yoar
 *      Now ignoring staff accounts when checking the IP-based account limit.
 * 8/1/22, Adam
 *      Yellow text for networking messages
 * 7/30/22, Adam
 *      Weave in new HardwareLimiter checks. 
 *      Prevents players from connecting more than one account to a particular machine.
 *      (Wobbly. The client only randomly sends Spy On Client (packet 0xD9), so we don't always have HardwareInfo. I.e., won't always catch it.)
 *      New logging
 * 1/13/22, Pix
 *  Now set acct.LastLogin during game login.
 * 8/16/21, adam
 *  New implementation moves back to the far simpler RunUO model with some of our IPNotify logic for telling 2nd, 3rd, etc accounts why Nth account couldn't connect.
 *      New model in a nutshell: 
 *      1) Each shard manages it's own account database independently.
 *      2) There is no attempt to sync passwords across shards.
 *      3) The LoginServer does only that - field requests for a game-server, do some core tests of name and password fitness, then passes the real work to the game-server.
 * 3/15/16, Adam
 *		Reverse changes of 2/8/08
 *		Turn IPException code back on. This is because the IPException logic is per IP whereas the MaxAccountsPerIP
 *			functionality is global.
 *	12/15/10, adam
 *		Add a new LoginServer variable to the core used in determining when we are a login server and when we are not.
 *		This saves us from trying to explicitly name all the servers we may be running (see AccountHandler.cs)
 *		History: I was getting complaints that auto creation on Test Center wasn't working. This was because we were incorrectly
 *		enumerating the non-primary (login) servers. This new varible should alleviate that problem.
 *  11/13/10, Adam
 *      Re allow AutoAccountCreation untill we enter ALPHA
 *	11/26/08, Adam
 *		During login, call IPLimiter.Notify() to tell other accounts on this IP why they cannot connect.
 *	11/25/08, Adam
 *		In Account logon and game logon call IPLimiter.IPStillTooHot() to see if the player is attempting a hot-swap of accounts.
 *		Account hot-swap prevention is only really effective if IPLimiter.MaxAddresses == 1
 *	2/18/08, Adam
 *		- We now allow 3 accounts per household - IPException logic no longer needed
 *		- Make MaxAccountsPerIP a console value (move to CoreAI)
 *  2/26/07, Adam
 *      Check for parameters > 1 passed to [password reset and handle with usage message
 *	11/06/06, Pix
 *		Removed AccountActivation stuff, because now it is handled without changing passwords
 *		purely with the profile gump.
 *	2/27/06, Pix
 *		Changes for IPLimiter.
 *	9/15/05, Adam
 *		convert MaxAccountsPerIP to a property so that it can be set
 *		in TestCenter.cs
 *	7/25/05, Pix
 *		Fixed to check ALL the IPs an account has logged in from, not just the first one.
 *	7/7/05, Pix
 *		Added Audit Email for Auto-account creation.
 * 6/28/05, Pix
 *	Reworked Password_OnCommand to use 'reset password' functionality gump.
 * 6/15/05, Pix
 *	Enabled AutoAccount, which now uses new IPException class.
 *  Removed functionality of [password command - now just directs player to [profile
 * 2/23/05, Pix
 *	Now if you delete a houseowner, the house will transfer to the first available 
 *	character on the account.  If you try to delete a houseowner and it is the last
 *	character on the account, the delete will fail.
 * 7/15/04, Pix
 *	Removed IP check from password changing with [password
 *	Logged IP when changing password.
 * 6/5/04, Pix
 * Merged in 1.0RC0 code.
 * 5/17/04, Pixie 
 *	Enabled password changing.
 *	Added use of new PasswordGump.
 *	User must enter current password.
 * 4/5/04 code changes by Pixie
 *	Changed the number of accounts per IP to 2 for ALPHA testing.
 * 4/24/04 code changes by adam
 *	Change AutoAccountCreation from true to false
 */

using Server.Accounting;
using Server.Multis;
using Server.Network;
using System;
using System.Collections;
using System.Net;
using System.Threading.Tasks;
using static Server.Accounting.AccountIPManager;

namespace Server.Misc
{
    /// <summary>
    /// Logins and characters: the account login (at the login server), the game login (at a shard, where the player
    /// picks a character), character deletion, and the [Password and [AccountAccess commands.
    /// </summary>
    public class AccountHandler
    {
        #region Settings
        /// <summary>A username this shard doesn't know becomes a new account (from the accounts database, or created).</summary>
        private static bool AutoAccountCreation = true;

        /// <summary>A character can't be deleted until it's this old (unless CharDeleteUnrestricted is set).</summary>
        private static readonly TimeSpan DeleteDelay = TimeSpan.FromDays(7.0);

        public static bool RestrictDeletion => !CoreAI.IsDynamicFeatureSet(CoreAI.FeatureBits.CharDeleteUnrestricted);

        public static bool ProtectPasswords = true;

        public static AccessLevel LockdownLevel
        {
            get { return CoreAI.LockdownLevel; }
            set { CoreAI.LockdownLevel = value; }
        }

        public static int MaxAccountsPerIP
        {
            get { return CoreAI.MaxAccountsPerIP; }
            set { CoreAI.MaxAccountsPerIP = value; }
        }
        #endregion Settings

        #region Starting cities
        private static readonly CityInfo[] StartingCities = new CityInfo[]
            {
                new CityInfo( "Yew",        "The Empath Abbey",         633,    858,    0  ),
                new CityInfo( "Minoc",      "The Barnacle",             2476,   413,    15 ),
                new CityInfo( "Britain",    "Sweet Dreams Inn",         1496,   1628,   10 ),
                new CityInfo( "Moonglow",   "The Scholars Inn",         4408,   1168,   0  ),
                new CityInfo( "Trinsic",    "The Traveler's Inn",       1845,   2745,   0  ),
                new CityInfo( "Magincia",   "The Great Horns Tavern",   3734,   2222,   20 ),
                new CityInfo( "Jhelom",     "The Mercenary Inn",        1374,   3826,   0  ),
                new CityInfo( "Skara Brae", "The Falconer's Inn",       618,    2234,   0  ),
                new CityInfo( "Vesper",     "The Ironwood Inn",         2771,   976,    0  )
            };

        /// <summary>The cities a new character may start in: the active world zone's, else ours (all in Felucca).</summary>
        public static CityInfo[] GetStartingCities()
        {
            if (WorldZone.ActiveZone != null)
                return WorldZone.ActiveZone.StartingCities;

            return StartingCities;
        }
        #endregion Starting cities

        public static void Initialize()
        {
            EventSink.DeleteRequest += new DeleteRequestEventHandler(EventSink_DeleteRequest);
            EventSink.AccountLogin += new AccountLoginEventHandler(EventSink_AccountLogin);
            EventSink.GameLogin += new GameLoginEventHandler(EventSink_GameLogin);

            CommandSystem.Register("Password", AccessLevel.Player, new CommandEventHandler(Password_OnCommand));
            CommandSystem.Register("AccountAccess", AccessLevel.Administrator, new CommandEventHandler(AccountAccess_OnCommand));

            /*
             * Changes to starting locations:
             * - Publish 44 (ML) / CC 6.0.0.0: Always use New Haven, removed old starting quests
             * - Publish 70 (HS) / CC 7.0.13.0: Re-introduced starting city selection
             *
             * Notes:
             * - Clients prior to 6.0.0.0 have a hardcoded CityInfo[] that may not match ours
             * - Clients between 6.0.0.0 and 7.0.12.1 always send cityIndex 0
             * - Client version is not always available at this point (for example in 6.0.0.0), but in newer clients (7.0?) it is
             * We don't follow the publishes: every starting city is in Felucca.
             */
            foreach (CityInfo city in StartingCities)
                city.Map = Map.Felucca;
        }

        #region Commands
        [Usage("Password reset")]
        [Description("Brings up a gump for reset password.")]
        public static void Password_OnCommand(CommandEventArgs e)
        {
            Mobile from = e.Mobile;

            if (e.Length == 1 && e.GetString(0).Equals("reset", StringComparison.OrdinalIgnoreCase))
            {
                from.SendGump(new Server.Gumps.PasswordGump(from));
                return;
            }

            from.SendMessage("To change your password, use the {0}profile command.", CommandSystem.CommandPrefix);
            from.SendMessage("To reset the password for a friend's account, use {0}password reset", CommandSystem.CommandPrefix);
        }

        [Usage("AccountAccess AccountConcurrentIPLimiter|AccountTotalIPLimiter|AccountHardwareLimiter|All true|false")]
        [Description("Turns login checks off or on, to test the others (the hardware limiter can only be tested with the total IP limiter off).")]
        public static void AccountAccess_OnCommand(CommandEventArgs e)
        {
            Mobile from = e.Mobile;
            string limiter = e.Length == 2 ? e.Arguments[0] : "";
            bool all = limiter.Equals("All", StringComparison.OrdinalIgnoreCase);

            if (e.Length != 2 || !bool.TryParse(e.Arguments[1], out bool enabled))
            {
                SendAccountAccessUsage(from);
                return;
            }

            bool known = false;
            if (all || limiter.Equals("AccountConcurrentIPLimiter", StringComparison.OrdinalIgnoreCase))
            {
                AccountConcurrentIPLimiter.Enabled = enabled;
                from.SendMessage("AccountConcurrentIPLimiter {0}", enabled ? "enabled" : "disabled");
                known = true;
            }
            if (all || limiter.Equals("AccountTotalIPLimiter", StringComparison.OrdinalIgnoreCase))
            {
                AccountTotalIPLimiter.Enabled = enabled;
                from.SendMessage("AccountTotalIPLimiter {0}", enabled ? "enabled" : "disabled");
                known = true;
            }
            if (all || limiter.Equals("AccountHardwareLimiter", StringComparison.OrdinalIgnoreCase))
            {
                AccountHardwareLimiter.Enabled = enabled;
                from.SendMessage("AccountHardwareLimiter {0}", enabled ? "enabled" : "disabled");
                known = true;
            }

            if (!known)
                SendAccountAccessUsage(from);
        }

        private static void SendAccountAccessUsage(Mobile from)
        {
            from.SendMessage("AccountAccess AccountConcurrentIPLimiter|AccountTotalIPLimiter true|false");
            from.SendMessage("AccountAccess AccountHardwareLimiter|All true|false");
        }
        #endregion Commands

        #region Character deletion
        private static void EventSink_DeleteRequest(DeleteRequestEventArgs e)
        {
            NetState state = e.State;
            int index = e.Index;

            if (state.Account is not Account acct)
            {
                state.Dispose();
                return;
            }

            Mobile? m = null;
            DeleteResultType? refused = null;

            if (index < 0 || index >= 5)
                refused = DeleteResultType.BadRequest;
            // a player who came in through a Tor exit node doesn't get to delete their character and start over
            else if (acct.GetFlag(Account.IPFlags.IsTorExitNode, Account.IPFlagsState.Permanent))
                refused = DeleteResultType.BadRequest;
            else if ((m = acct[index]) == null)
                refused = DeleteResultType.CharNotExist;
            else if (m.NetState != null)
                refused = DeleteResultType.CharBeingPlayed;
            else if (RestrictDeletion && DateTime.UtcNow < (m.Created + DeleteDelay))
                refused = DeleteResultType.CharTooYoung;
            else if (!HandOverHouses(acct, index, m))
                refused = DeleteResultType.BadRequest;

            if (refused != null)
                state.Send(new DeleteResult(refused.Value));
            else if (m != null)
            {
                Utility.Monitor.WriteLine(string.Format("Client: {0}: Deleting character {1} (name:{3}) (0x{2:X})", state, index, m.Serial.Value, m.Name), ConsoleColor.Yellow);
                m.Delete();
            }

            state.Send(new CharacterListUpdate(acct));
        }

        /// <summary>
        /// A character about to be deleted hands its houses to another character on the account (the last one found).
        /// False when it can't: it's the account's only character (a house owner can't be deleted then), or there's no
        /// other character to take them.
        /// </summary>
        private static bool HandOverHouses(Account acct, int index, Mobile m)
        {
            if (m is not Server.Mobiles.PlayerMobile pm)
                return true;

            ArrayList houses = BaseHouse.GetHouses(pm);
            if (houses.Count == 0)
                return true;

            if (acct.Count <= 1)
                return false;

            Mobile? heir = null;
            for (int i = 0; i < acct.Length; i++)
                if (i != index && acct[i] != null && !acct[i].Deleted)
                    heir = acct[i];

            if (heir == null)
            {   // can't happen: the account has another character
                Utility.Monitor.WriteLine("Sanity check failed: newOwner == null!", ConsoleColor.Red);
                return false;
            }

            foreach (object o in houses)
                if (o is BaseHouse house && house.Owner == m)
                    house.Owner = heir;

            return true;
        }
        #endregion Character deletion

        #region Account login (the login server)
        /// <summary>
        /// The account login: the first screen, normally at the login server. Every failure refuses it. The login server
        /// skips the per-shard limits (total accounts and machines on an IP, a hot IP): the shard checks them at game login.
        /// </summary>
        public static void EventSink_AccountLogin(AccountLoginEventArgs e)
        {
            NetState state = e.State;
            IPAddress ip = state.Address;
            string un = AvoidSystemName(e.Username);
            string pw = e.Password;
            bool loginServer = Core.RuleSets.LoginServerRules();
            int count = 0;

            e.Accepted = false;

            Account? acct = FindAccount(state, un, pw, out bool newAccount, out bool grandfathered, out ALRReason reason);
            if (acct == null)
            {
                e.RejectReason = reason;
                LogBlocked("Login: {0}: Failed '{1}': {2}", state, un, e.RejectReason);
            }
            else if (!AccountConcurrentIPLimiter.IsOk(acct, ip))
            {
                LogBlocked("Login: {0}: Past IP limit threshold", state);
                AccountConcurrentIPLimiter.Notify(state.Address);   // tell the other accounts on this IP why
                e.RejectReason = ALRReason.InUse;
            }
            else if (!loginServer && !grandfathered && !AccountTotalIPLimiter.IsOk(acct, ip, ref count))
            {
                LogBlocked("Login: {0}: Account '{1}' blackholed, ip already has {2} account{3}.", state, un, count, count == 1 ? "" : "s");
                AccountTotalIPLimiter.Notify(acct, ip, count);      // tell the other accounts on this IP why
                DisplayAccountsByIP(ip);
                e.RejectReason = ALRReason.Blocked;
            }
            else if (!loginServer && !grandfathered && !AccountHardwareLimiter.IsOk(acct))
            {   // IsOk wrote the full report (BlockedConnection.log)
                LogBlocked("Login: {0}: Past machine limit threshold", state);
                AccountHardwareLimiter.Notify(acct);                // tell the other accounts on this machine why
                e.RejectReason = ALRReason.Blocked;
            }
            else if (!loginServer && AccountConcurrentIPLimiter.IPStillHot(acct, state.Address))
            {
                LogBlocked("Login: {0}: Access denied for '{1}'. IP too hot", state, un);
                e.RejectReason = ALRReason.InUse;
            }
            else if (!acct.HasAccess(state))
            {
                LogBlocked("Login: {0}: Access denied for '{1}'", state, un);
                e.RejectReason = LockdownLevel > AccessLevel.Player ? ALRReason.BadComm : ALRReason.BadPass;
            }
            else if (!acct.CheckPassword(pw))
            {
                LogBlocked("Login: {0}: Invalid password for '{1}'", state, un);
                e.RejectReason = ALRReason.BadPass;
            }
            // a ban here (on the login server: a ban for every shard) is refused at the login screen (11/18/26)
            else if (Server.Engines.Restrictions.IsBannedNow(acct.Username))
            {
                LogBlocked("Login: {0}: Banned account '{1}'", state, un);
                e.RejectReason = ALRReason.Blocked;
            }
            else
            {
                Utility.Monitor.WriteLine(string.Format("Login: {0}: Valid credentials for '{1}'", state, un), ConsoleColor.Yellow);
                state.Account = acct;
                e.Accepted = true;

                acct.LogAccess(state);
                acct.LastLogin = DateTime.UtcNow;

                if (newAccount)
                    Accounts.Table[un] = acct;

                if (loginServer)
                    Utility.Monitor.WriteLine(string.Format("Login: {0}: LoginServer passing account '{1}' to game-server.", state, un), ConsoleColor.Yellow);
                else if (newAccount)
                    AnnounceNewAccount(state, un, pw);
            }

            if (!e.Accepted)
                AccountAttackLimiter.RegisterInvalidAccess(state);
        }
        #endregion Account login (the login server)

        #region Game login (a shard)
        /// <summary>
        /// The game login: the shard's own login, on the way to the character list.
        /// </summary>
        public static void EventSink_GameLogin(GameLoginEventArgs e)
        {
            // credentials from an early version of our ClassicUO's client security
            DecodeOldClassicUOCredentials(e);

            if (!World.IsSystemAcct(e.State.Address) && Core.GeoIPCheck())
            {
                AccountIPManager.UserIPRequest.Enqueue(new UserIPInfo(e.State.Address.ToString(), e.Username));

                // the IP lookup is slow: it runs in the background
                Task.Factory.StartNew(() => AcquireIpInfo());

                // white list this client if need be
                ClientException.ClientExceptionWhiteList(e.Username, e.State);
            }

            Account? acct = GameLogin(e);

            // an invalid client is no longer refused here: it's found (and disconnected) after login
            acct?.SetFlag(Account.AccountFlags.InvalidClient, false);
        }

        /// <summary>
        /// The game login's rules, in order:
        ///   1. Who you are: no access (a lockdown), a wrong password or a ban refuses the login, whatever else is wrong.
        ///   2. The login rules: too many connections on the IP, too many accounts on it, too many on the machine, or an IP
        ///      still hot from another account. These don't refuse: the player is let in and sent to prison (InfractionStatus,
        ///      picked up by PlayerMobile's EventSink_Connected), except the machine limit, which refuses when it's the first
        ///      rule broken. A grandfathered account (Angel Island) skips the account and machine limits here.
        ///   3. The jail sentence: the account limit, then the machine limit, outrank the first rule broken (grandfathered or not).
        /// Every check runs every time, in that order, before any of this is decided (some report or notify as they run).
        /// Returns the account, or null when there's none.
        /// </summary>
        private static Account? GameLogin(GameLoginEventArgs e)
        {
            NetState state = e.State;
            IPAddress ip = state.Address;
            string un = AvoidSystemName(e.Username);
            string pw = e.Password;
            int count = 0;

            e.Accepted = false;

            Account? acct = FindAccount(state, un, pw, out bool newAccount, out bool grandfathered, out ALRReason reason);
            if (acct == null)
            {
                e.RejectReason = reason;
                LogBlocked("Login: {0}: Failed '{1}': {2}", state, un, e.RejectReason);
                AccountAttackLimiter.RegisterInvalidAccess(state);
                return null;
            }

            // every check, in order
            acct.InfractionStatus = Account.AccountInfraction.None;
            bool concurrentOk = AccountConcurrentIPLimiter.IsOk(acct, ip, filter_mortal_inmates: true);
            bool totalOk = AccountTotalIPLimiter.IsOk(acct, ip, ref count);
            bool machineOk = AccountHardwareLimiter.IsOk(acct);
            bool ipHot = AccountConcurrentIPLimiter.IPStillHot(acct, state.Address);
            bool hasAccess = acct.HasAccess(state, out string? accessReason);
            if (hasAccess && accessReason != null)
                Utility.Monitor.WriteLine(accessReason, ConsoleColor.Yellow);
            bool passwordOk = acct.CheckPassword(pw);
            bool banned = Server.Engines.Restrictions.IsBannedNow(acct.Username);

            // 1. who you are: refused, whatever else is wrong
            bool credentialsRefused = true;
            if (!hasAccess)
            {
                acct.InfractionStatus = Account.AccountInfraction.HasAccess;
                LogBlocked("Login: {0}: Access denied for '{1}'", state, un);
                e.RejectReason = LockdownLevel > AccessLevel.Player ? ALRReason.BadComm : ALRReason.BadPass;
            }
            else if (!passwordOk)
            {
                acct.InfractionStatus = Account.AccountInfraction.CheckPassword;
                LogBlocked("Login: {0}: Invalid password for '{1}'", state, un);
                e.RejectReason = ALRReason.BadPass;
            }
            else if (banned)
            {
                acct.InfractionStatus = Account.AccountInfraction.Banned;
                LogBlocked("Login: {0}: Banned account '{1}'", state, un);
                e.RejectReason = ALRReason.Blocked;
            }
            else
            {
                credentialsRefused = false;
                e.Accepted = true;

                // 2. the login rules: the first one broken
                if (!concurrentOk)
                {
                    acct.InfractionStatus = Account.AccountInfraction.ConcurrentIpLimiter;
                    e.RejectReason = ALRReason.InUse;
                    LogBlocked("Login: {0}: Past IP limit threshold", state);
                    AccountConcurrentIPLimiter.Notify(state.Address);   // tell the other accounts on this IP why
                }
                else if (!grandfathered && !totalOk)
                {
                    acct.InfractionStatus = Account.AccountInfraction.TotalIpLimiter;
                    LogBlocked("Login: {0}: Account '{1}' blackholed, ip already has {2} account{3}.", state, un, count, count == 1 ? "" : "s");
                    AccountTotalIPLimiter.Notify(acct, ip, count);      // tell the other accounts on this IP why
                    e.RejectReason = ALRReason.Blocked;
                }
                else if (!grandfathered && !machineOk)
                {
                    acct.InfractionStatus = Account.AccountInfraction.TotalHardwareLimiter;
                    LogBlocked("Login: {0}: Past machine limit threshold", state);
                    AccountHardwareLimiter.Notify(acct);                // tell the other accounts on this machine why
                    e.RejectReason = ALRReason.Blocked;
                    e.Accepted = false;
                }
                else if (ipHot)
                {
                    acct.InfractionStatus = Account.AccountInfraction.IPStillHot;
                    LogBlocked("Login: {0}: Access denied for '{1}'. IP too hot", state, un);
                }

                // 3. the jail sentence
                if (!totalOk)
                    acct.InfractionStatus = Account.AccountInfraction.TotalIpLimiter;
                else if (!machineOk)
                    acct.InfractionStatus = Account.AccountInfraction.TotalHardwareLimiter;
            }

            // JailLogin: a login refused by the login rules (the machine limit) still gets the bookkeeping below; one
            //  refused for who you are never does
            bool admit = CoreAI.JailLogin ? !credentialsRefused : e.Accepted;
            if (admit)
            {
                Utility.Monitor.WriteLine(string.Format("Login: {0}: Account '{1}' at character list", state, un), ConsoleColor.Yellow);
                state.Account = acct;
                acct.LogAccess(state);
                acct.LastLogin = DateTime.UtcNow;
                acct.LogGAMELogin(state);
                e.CityInfo = GetStartingCities();
                acct.GUID = Utility.MakeGuid(un, un);   // create/refresh the GUID for this account

                if (newAccount)
                {
                    Accounts.Table[un] = acct;
                    AnnounceNewAccount(state, un, pw);
                }
            }

            if (!e.Accepted)
                AccountAttackLimiter.RegisterInvalidAccess(state);

            return acct;
        }

        /// <summary>
        /// Our ClassicUO once shuffled the username and password, each ending in "$g". We remove this after a couple weeks
        /// (written 2023). Such a login is let in: with CoreAI.GMNCUOPolicy = Kick, it's disconnected some time after.
        /// </summary>
        private static void DecodeOldClassicUOCredentials(GameLoginEventArgs e)
        {
            string username = ShuffleExtensions.DeShuffle(e.Username, e.State.m_Seed);
            string password = ShuffleExtensions.DeShuffle(e.Password, e.State.m_Seed);
            if (!HasOldClassicUOMark(username) || !HasOldClassicUOMark(password))
                return;

            e.Username = username.Remove(username.Length - 2, 2);
            e.Password = password.Remove(password.Length - 2, 2);
            Utility.Monitor.WriteLine(string.Format("Login: {0}: Account '{1}' using older ClassicUO", e.State, e.Username), ConsoleColor.Red);
        }

        private static bool HasOldClassicUOMark(string text) =>
            !string.IsNullOrEmpty(text) && text.EndsWith("$g", StringComparison.OrdinalIgnoreCase);
        #endregion Game login (a shard)

        #region Finding or creating the account
        /// <summary>
        /// The account a login names: this shard's own (synced with the accounts database), else the database's (new to this
        /// shard), else a new one (AutoAccountCreation). An account new to the shard must pass its access check now. Null
        /// when there's none, with the reason (logged).
        /// </summary>
        private static Account? FindAccount(NetState state, string un, string pw, out bool newAccount, out bool grandfathered, out ALRReason reason)
        {
            newAccount = false;
            reason = ALRReason.Invalid;

            Account? acct = Accounts.GetAccount(un);

            // an account this shard already has, on Angel Island, is let past the account and machine limits
            grandfathered = IsGrandfathered(acct != null);

            if (acct != null)
            {
                if (Core.UseLoginDB)
                    SyncAccountToFromDB(state.Address, acct);
                return acct;
            }

            if (Core.UseLoginDB)
                state.Account = acct = CreateAccountFromDB(un);

            if (acct == null)
            {
                if (!AutoAccountCreation || un.Trim().Length == 0)
                {
                    LogBlocked("Login: {0}: Invalid username '{1}'", state, un);
                    reason = ALRReason.Invalid;
                    return null;
                }
                state.Account = acct = CreateAccount(un, pw);
            }

            if (acct == null || !acct.CheckAccess(state))
            {
                LogBlocked("Login: {0}: Bad Comm '{1}'", state, un);
                reason = ALRReason.BadComm;
                return null;
            }

            newAccount = true;
            return acct;
        }

        /// <summary>A new account (and in the accounts database). Null when the username or password is empty or not plain ASCII.</summary>
        private static Account? CreateAccount(string un, string pw)
        {
            if (un.Length == 0 || pw.Length == 0 || !IsPlainAscii(un) || !IsPlainAscii(pw))
                return null;

            Account acct = new Account(un, pw);
            if (Core.UseLoginDB)
            {
                AccountsDatabase.SaveAccount(acct);
                AccountsDBEntry? dbAccount = AccountsDatabase.GetAccount(un);
                if (dbAccount != null)
                    CopyFromDB(acct, dbAccount.Value);
            }

            return acct;
        }

        private static bool IsPlainAscii(string text)
        {
            foreach (char c in text)
                if (c < 0x20 || c >= 0x80)
                    return false;
            return true;
        }

        /// <summary>This shard's copy of an account the accounts database has, or null.</summary>
        private static Account? CreateAccountFromDB(string un)
        {
            if (!Core.UseLoginDB)
                return null;

            AccountsDBEntry? dbAccount = AccountsDatabase.GetAccount(un);
            if (dbAccount == null)
                return null;

            Account acct = new Account(un);
            CopyFromDB(acct, dbAccount.Value);
            return acct;
        }

        private static void CopyFromDB(Account acct, AccountsDBEntry dbAccount)
        {
            acct.SetRawCredentials(dbAccount.CryptPassword, dbAccount.PlainPassword, dbAccount.ResetPassword);
            acct.HardwareHashRaw = dbAccount.HardwareHash;
        }

        /// <summary>
        /// Grandfathered accounts are those that were previously allowed via IPExceptions, but since we no longer have
        /// these exceptions, we allow accounts beyond the max account list assuming they were once allowed.
        /// Only for Angel Island
        /// </summary>
        private static bool IsGrandfathered(bool existingAccount)
        {
            if (!Core.RuleSets.AngelIslandRules())
            {
                if (existingAccount)
                    Utility.Monitor.WriteLine(string.Format($"no grandfathering on {Core.Server}"), ConsoleColor.Red);
                return false;
            }

            // since we can't use IPExceptions, and until we resolve this, we will grandfather in all existing accounts
            //  since they were probably previously allowed via IP exception or Admin created.
            if (existingAccount)
                Utility.Monitor.WriteLine(string.Format("Grandfathered Account detected"), ConsoleColor.Red);

            return existingAccount;
        }
        #endregion Finding or creating the account

        #region The accounts database
        public static void SyncAccountToFromDB(Account acct)
        {
            SyncAccountToFromDB(null, acct);
        }

        /// <summary>
        /// The accounts database has this account (it's added if not), and this shard's copy takes its credentials and
        /// machine from there.
        /// </summary>
        private static void SyncAccountToFromDB(IPAddress? ip, Account acct)
        {
            if (acct == null || !Core.UseLoginDB)
                return;

            if (AccountsDatabase.GetAccount(acct.Username) == null)
                AccountsDatabase.SaveAccount(acct);

            AccountsDBEntry? dbAccount = AccountsDatabase.GetAccount(acct.Username);
            if (dbAccount == null)
            {
                if (ip != null)
                    Utility.Monitor.WriteLine("Login: {0}: Unable to sync local account '{1}' to database", ConsoleColor.Red, ip, acct.Username);
                else
                    Utility.Monitor.WriteLine("Login: Unable to sync local account '{0}' to database", ConsoleColor.Red, acct.Username);
                return;
            }

            CopyFromDB(acct, dbAccount.Value);
            acct.SetHardwareHashAcquired(acct.HardwareHashRaw);

            // sanity check for corrupt or missing, or outdated database: we have a machine for this account, it doesn't
            if (acct.HardwareHashRaw != 0 && dbAccount.Value.HardwareHash == 0)
            {
                Utility.Monitor.WriteLine("Error: corrupt, missing, or outdated database.", ConsoleColor.Red);
                Utility.Monitor.WriteLine(string.Format("we have a local shard HardwareHash for account {0}", acct), ConsoleColor.Red);
                Utility.Monitor.WriteLine("but our database is unaware of this hash", ConsoleColor.Red);
                Utility.Monitor.WriteLine("The database will need to be rebuilt from the local accounts.xml", ConsoleColor.Red);
                // Seeding won't work, we will need a new reverse seeding mechanism: accounts.xml ==> database
            }
        }
        #endregion The accounts database

        #region Helpers
        /// <summary>
        /// "system" names the SYSTEM's actions, so no account may have it: a login as "system" becomes "metsys".
        /// </summary>
        private static string AvoidSystemName(string un) =>
            un.Equals("system", StringComparison.OrdinalIgnoreCase) ? Utility.Reverse(un) : un;

        private static void LogBlocked(string format, params object?[] args)
        {
            Server.Diagnostics.LogHelper.LogBlockedConnection(string.Format(format, args));
        }

        /// <summary>Every account that has logged in from this IP, to the console (an IP over its account limit).</summary>
        private static void DisplayAccountsByIP(IPAddress ip)
        {
            foreach (Account a in Accounts.Table.Values)
                foreach (IPAddress loginIP in a.LoginIPs)
                    if (IPAddress.Equals(loginIP, ip))
                        Utility.Monitor.WriteLine(string.Format("{0}: {1} ({2})",
                            Core.RuleSets.LoginServerRules() ? "LoginServer" : Core.Server,
                            a.Username,
                            a.AccessLevel > AccessLevel.Player ? "staff" : "player"), ConsoleColor.Red);
        }

        /// <summary>The account that has reserved this character name (any capitalisation), or null.</summary>
        public static Account? GetLiveAccountByReservedName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return null;

            string candidate = name.Trim();

            foreach (Account a in Accounts.Table.Values)
                foreach (string reserved in a.GetReservedNames())
                    if (!string.IsNullOrWhiteSpace(reserved) && string.Equals(reserved.Trim(), candidate, StringComparison.OrdinalIgnoreCase))
                        return a;

            return null;
        }

        /// <summary>A new account on this shard: the audit email (AI.EMAIL.ACCOUNTING) and a console line.</summary>
        private static void AnnounceNewAccount(NetState state, string un, string pw)
        {
            try
            {
                string subject = $"Account created dynamically for {Core.Server}";
                string body = "Account created dynamically, auto-account.\n" +
                    "Info: \n" +
                    "\n" +
                    "Account: " + un + "\n" +
                    "IP: " + state.Address + "\n" +
                    "Password: " + pw + "\n" +
                    "\n";
                new Emailer().SendEmail(Environment.GetEnvironmentVariable("AI.EMAIL.ACCOUNTING"), subject, body, false);
            }
            catch (Exception ex) { EventSink.InvokeLogException(new LogExceptionEventArgs(ex)); }

            Utility.Monitor.WriteLine(string.Format("Login: {0}: Creating new account '{1}'", state, un), ConsoleColor.Yellow);
        }
        #endregion Helpers
    }
}
