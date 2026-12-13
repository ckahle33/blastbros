using System;
using System.Net;
using System.Net.Sockets;
using UnityEngine;

namespace BlastBros
{
    // The same desktop build can run unattended on a trusted network. No
    // Steam user, local fighter or graphical input is needed in this mode.
    internal static class DedicatedServer
    {
        public static bool Requested => Application.isBatchMode &&
            Array.IndexOf(Environment.GetCommandLineArgs(), "-bbServer") >= 0;

        public static void Start(GameLoop loop)
        {
            Application.targetFrameRate = 60;
            Application.runInBackground = true;
            var args = Environment.GetCommandLineArgs();
            string Read(string key, string fallback)
            {
                int i = Array.IndexOf(args, key);
                return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
            }
            int Number(string key, int defaultValue) =>
                int.TryParse(Read(key, ""), out int n) ? n : defaultValue;
            try
            {
                if (!IPAddress.TryParse(Read("-bbBind", "127.0.0.1"), out var ip) ||
                    !MatchSession.Addresses().Contains(ip))
                    throw new ArgumentException("Choose loopback or a local private IPv4 address for -bbBind.");
                loop.ConfigureMatch(Number("-bbFighters", 6), Number("-bbTeams", 0));
                loop.SetScoreCap(Number("-bbCap", 10));
                loop.SelectArena(Mathf.Clamp(Number("-bbMap", 1), 1, Arenas.Maps.Length) - 1);
                int minimum = Mathf.Clamp(Number("-bbMin", 2), 1, loop.FighterCount);
                loop.player.GetComponent<PlayerBrain>().enabled = false;
                loop.NewSession().Host(ip, minimum);
                Debug.Log($"Blast Bros listening on {ip}:{LanPeer.Port} · {loop.ArenaName} · waiting for {minimum}");
            }
            catch (Exception e) when (e is SocketException || e is ArgumentException)
            {
                Debug.LogError("Server startup failed. " + e.Message);
                Application.Quit(1);
            }
        }
    }
}
