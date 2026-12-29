// Cross-play: joining a host whose room fingerprint differs from ours, such as a Quest running the Condiment port
// (https://github.com/cyclone018/Condiment-Coop) when this is a PC, or the other way round.
// The fingerprint (PresencePlugin's room build) hashes the game build and the plugin build, so a PC and a Quest never
// match by themselves. A host still answers with its own fingerprint when it refuses, so it can be learned: with
// "Match the host" on, the next join attempt uses the host's value instead of ours (and a room this game opens uses
// it too, so players with that build can join). Only the check is passed this way: where the two games really
// differ, expect desyncs.
// Settings: BepInEx/config/condiment.retubedcoop.crossplay.cfg (the same file and keys as the Quest port).
using System;
using System.Globalization;
using System.IO;
using System.Net;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;

namespace RetubedCoop
{
    internal static class CrossPlay
    {
        private static ConfigFile file;
        private static ConfigEntry<bool> match;
        private static ConfigEntry<string> host, lanHost;
        private static ManualLogSource log;
        private static uint loggedOwn, loggedTheirs;

        private static void Init()
        {
            if (file != null) return;
            log = Logger.CreateLogSource("Cross-play");
            file = new ConfigFile(Path.Combine(Paths.ConfigPath, "condiment.retubedcoop.crossplay.cfg"), true);
            match = file.Bind("Cross-play", "Match the host", false,
                "Use the host's room fingerprint instead of this game's, to join a host with another game or mod build " +
                "(e.g. a Quest on the Condiment port, or a PC). Only gets past the check: where the games differ, expect desyncs.");
            host = file.Bind("Cross-play", "Host build", "",
                "The host's fingerprint (8 hex digits). Filled in when a host refuses this game for another build; " +
                "join again afterwards. Empty: not learned yet.");
            lanHost = file.Bind("Cross-play", "LAN host address", "",
                "Joining on LAN asks the whole network (broadcast). Some firewalls drop the answers: put the host's IP " +
                "address here (e.g. 192.168.1.20) to ask it directly. Empty: broadcast.");
        }

        /// True while this game uses another build's fingerprint. Such a player never takes the room over (best host):
        /// a room moved onto it would carry the borrowed build, and the move fails.
        internal static bool Matching { get; private set; }

        /// The "Match the host" switch, for the Co-op settings page.
        internal static ConfigEntry<bool> Match { get { Init(); return match; } }

        /// Where a LAN join asks: the set host address, or null for broadcast.
        internal static IPAddress LanTarget
        {
            get
            {
                try { Init(); return IPAddress.TryParse(lanHost.Value.Trim(), out var a) ? a : null; }
                catch { return null; }
            }
        }

        /// The fingerprint to use: ours, or the learned host's with "Match the host" on.
        internal static uint Apply(uint own)
        {
            try
            {
                Init();
                if (own != loggedOwn) { loggedOwn = own; log.LogInfo($"this game's room fingerprint is {own:X8}"); }
                uint theirs = 0;
                Matching = match.Value && uint.TryParse(host.Value.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out theirs) && theirs != 0 && theirs != own;
                if (Matching) return theirs;
            }
            catch (Exception e) { log?.LogWarning("cross-play: " + e.Message); }
            return own;
        }

        /// A host answered with another fingerprint (`ours` is what we sent).
        internal static void Learn(uint theirs, uint ours)
        {
            try
            {
                Init();
                if (theirs == 0 || theirs == ours || theirs == loggedTheirs) return;
                loggedTheirs = theirs;
                string hex = theirs.ToString("X8", CultureInfo.InvariantCulture);
                host.Value = hex;
                if (!match.Value)
                {
                    log.LogInfo($"a host has fingerprint {hex} (ours {ours:X8}); turn on Co-op settings > Cross-play to join it");
                    return;
                }
                file.Save();
                log.LogInfo($"matched the host's fingerprint {hex}; join again");
            }
            catch (Exception e) { log?.LogWarning("cross-play: " + e.Message); }
        }
    }
}
