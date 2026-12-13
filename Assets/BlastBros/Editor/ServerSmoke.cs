#if UNITY_EDITOR_WIN
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace BlastBros.Editor
{
    // Exercise the standalone player without a Steam login or test hooks in the game.
    public static class ServerSmoke
    {
        [MenuItem("Blast Bros/Test dedicated server...")]
        static async void SelectPlayer()
        {
            string path = EditorUtility.OpenFilePanel("Select a Blast Bros Windows build", "Builds", "exe");
            if (string.IsNullOrEmpty(path)) return;
            try { Debug.Log(await Test(path)); }
            catch (Exception e) { Debug.LogException(e); }
        }

        public static Task<string> Test(string executable) => Task.Run(() =>
        {
            var log = Path.Combine(Path.GetTempPath(), $"BlastBros-{Guid.NewGuid():N}.log");
            var start = new ProcessStartInfo(executable,
                "-batchmode -nographics -noaudio -bbServer -bbMap 5 -bbTeams 2 -bbFighters 2 -bbCap 7 -bbMin 2 " +
                "-logFile \"" + log + "\"")
            {
                UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden,
                WorkingDirectory = Path.GetDirectoryName(executable)
            };
            using var game = Process.Start(start);
            try
            {
                using (var first = Join(game, log))
                using (var second = Join(game, log))
                {
                    Require(Packet(first, 3)[5] == 0, "first seat");
                    var match = Packet(second, 3);
                    Require(match[5] == 1 && match[6] == 4 && match[7] == 2 && match[8] == 2 && match[9] == 7,
                        "second seat and match settings");
                    Packet(second, 5);
                    // Fire once from seat 1. The server must broadcast the shot to both seats.
                    using var input = new BinaryWriter(second.GetStream(), System.Text.Encoding.UTF8, true);
                    input.Write((ushort)30);
                    input.Write((byte)4);
                    input.Write(1u);
                    input.Write(0);
                    input.Write(0f); input.Write(0f); input.Write(45f); input.Write(-15f);
                    input.Write((byte)0);
                    input.Write(false); input.Write(true);
                    input.Flush();
                    foreach (var client in new[] { first, second })
                    {
                        var shot = Packet(client, 6);
                        Require(shot[1] == 0 && shot[2] == 1 && shot[3] == 0, "replicated shot");
                    }
                }
                using var fresh = Join(game, log);
                Require(Packet(fresh, 1)[5] == 0, "new round");
                return "Server passed. Two players joined, both received the shot, and a fresh room opened.";
            }
            catch (Exception e) { throw new InvalidOperationException("Server test failed. See " + log, e); }
            finally
            {
                if (!game.HasExited) game.Kill();
                game.WaitForExit(3000);
            }
        });

        static TcpClient Join(Process game, string log)
        {
            for (int attempt = 0; attempt < 200 && !game.HasExited; attempt++)
            {
                // Only connect once this child has confirmed its own bind.
                if (File.Exists(log))
                {
                    using var stream = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    using var text = new StreamReader(stream);
                    if (text.ReadToEnd().Contains("Blast Bros listening on 127.0.0.1:27770"))
                    {
                        var client = new TcpClient { ReceiveTimeout = 12000, NoDelay = true };
                        try
                        {
                            client.Connect(IPAddress.Loopback, 27770);
                            var hello = new byte[] { 12, 0, 0, 1, 76, 66, 66, 0, 1, 0, 0, 0 };
                            client.GetStream().Write(hello, 0, hello.Length);
                            return client;
                        }
                        catch (SocketException) { client.Dispose(); }
                    }
                }
                Thread.Sleep(100);
            }
            throw new TimeoutException("Server did not open its lobby.");
        }

        static byte[] Packet(TcpClient client, int type)
        {
            using var input = new BinaryReader(client.GetStream(), System.Text.Encoding.UTF8, true);
            var timer = Stopwatch.StartNew();
            while (timer.Elapsed.TotalSeconds < 15)
            {
                int length = input.ReadUInt16() - 2;
                Require(length > 0 && length <= 32766, "frame length");
                var data = input.ReadBytes(length);
                Require(data.Length == length, "complete frame");
                if (data[0] == type) return data;
            }
            throw new TimeoutException("Missing server message " + type);
        }

        static void Require(bool ok, string step)
        {
            if (!ok) throw new InvalidDataException("Failed check for " + step);
        }
    }
}
#endif