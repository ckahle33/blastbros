using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using Steamworks;
using UnityEngine;

namespace BlastBros
{
    // One scene, one match. A seat is a stable index on the host. On each guest
    // we swap seat zero and the guest's seat so the camera stays on loop.player.
    internal sealed partial class MatchSession : IDisposable
    {
        const int Protocol = 0x42424C01;
        enum Message : byte { Hello, Lobby, Ping, Start, Input, World, Sound }
        readonly GameLoop loop;
        readonly List<MatchPeer> peers = new List<MatchPeer>();
        readonly MemoryStream frame = new MemoryStream(MatchPeer.MaxFrame);
        readonly BinaryWriter writer;
        readonly Action<MatchPeer, BinaryReader> receive;
        readonly Outfit[] outfits = new Outfit[GameLoop.MaxFighters];
        Socket listener;
        int humans = 1;
        public bool Dedicated { get; private set; }
        public bool ViaSteam { get; private set; }
        public int StartAt { get; private set; }
        public float StartTime { get; private set; }
        float resetAt;
        float nextLobby;
        bool finished;
        public bool Hosting { get; private set; }
        public bool Live { get; private set; }
        public bool Guest => Live && !Hosting;
        public int LocalSeat { get; private set; }
        public int Count { get; private set; }
        public string Status { get; private set; }
        public bool MenuOpen { get; set; }
        public bool Human(int seat) => (humans & (1 << seat)) != 0;
        public Outfit Look(int seat) => outfits[seat];
        public int Seat(int index) => index == LocalSeat ? 0 : index == 0 ? LocalSeat : index;
        Bro Fighter(int seat) => Seat(seat) == 0 ? loop.player : loop.bots[Seat(seat) - 1];

        public MatchSession(GameLoop loop)
        {
            this.loop = loop;
            writer = new BinaryWriter(frame);
            receive = Read;
        }

        // Host only on the interface the user picked. Always offer loopback
        // so two copies on one PC work without an external network.
        public static List<IPAddress> Addresses()
        {
            var result = new List<IPAddress>();
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    var props = nic.GetIPProperties();
                    foreach (var address in props.UnicastAddresses)
                    {
                        var ip = address.Address;
                        if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip)) continue;
                        var b = ip.GetAddressBytes();
                        if (b[0] == 10 || b[0] == 192 && b[1] == 168 || b[0] == 172 && b[1] >= 16 && b[1] <= 31)
                            result.Insert(props.GatewayAddresses.Count > 0 ? 0 : result.Count, ip);
                    }
                }
            }
            catch (NetworkInformationException) { }
            result.Add(IPAddress.Loopback);
            return result;
        }

        public void Host(IPAddress ip, int minimum)
        {
            listener = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            listener.Bind(new IPEndPoint(ip, LanPeer.Port));
            listener.Listen(GameLoop.MaxFighters);
            listener.Blocking = false;
            Hosting = true;
            Dedicated = true;
            StartAt = minimum;
            humans = Count = 0;
            Status = ip.ToString();
        }

        public void Join(IPAddress ip)
        {
            peers.Add(new LanPeer(ip, Time.unscaledTime));
            Status = "Connecting to " + ip + "...";
        }

        public void WaitForSteam()
        {
            ViaSteam = true;
            Status = "Connecting to Steam...";
        }

        public void OpenSteamRoom()
        {
            Hosting = true;
            Count = 1;
            outfits[0] = loop.player.model.outfit;
            Status = "Private Steam lobby";
        }

        public void ConnectSteam(CSteamID owner) => peers.Add(loop.Steam.Peer(owner, 0));

        public void ReceiveSteam(CSteamID id, BinaryReader reader, int size)
        {
            if (!ViaSteam || finished) return;
            SteamPeer peer = null;
            foreach (var item in peers)
                if (item is SteamPeer steam && steam.Id == id) { peer = steam; break; }
            if (peer == null)
            {
                if (!Hosting || Live) return;
                int seat = OpenSeat();
                if (seat >= loop.FighterCount) return;
                peer = loop.Steam.Peer(id, seat);
                peers.Add(peer);
            }
            if (peer.Closed) return;
            // Unreliable snapshots can arrive ahead of the reliable start packet.
            if (!Hosting && reader.BaseStream is MemoryStream data && data.GetBuffer()[0] == (byte)Message.World)
            {
                if (!Live || size < 5 || BitConverter.ToUInt32(data.GetBuffer(), 1) <= latest) return;
            }
            try
            {
                Read(peer, reader);
                if (reader.BaseStream.Position != size) throw new InvalidDataException();
                peer.LastPacket = Time.unscaledTime;
            }
            catch (Exception e) when (e is IOException || e is InvalidDataException) { peer.Dispose(); }
        }

        void Begin(Message type)
        {
            frame.Position = 2;
            writer.Write((byte)type);
        }

        void WriteRules()
        {
            writer.Write((byte)loop.ArenaIndex);
            writer.Write((byte)loop.FighterCount);
            writer.Write((byte)loop.TeamCount);
            writer.Write((byte)loop.ringOutGoal);
            writer.Write((ushort)humans);
        }

        void SendRoom(MatchPeer peer, Message type)
        {
            Begin(type);
            writer.Write(Protocol);
            writer.Write((byte)peer.Seat);
            WriteRules();
            if (type == Message.Start)
                for (int i = 0; i < loop.FighterCount; i++) if (Human(i)) WriteOutfit(outfits[i]);
            peer.Send(frame);
        }

        void WriteOutfit(Outfit look)
        {
            writer.Write((byte)look.body);
            writer.Write((byte)look.accent);
            writer.Write((byte)look.hat);
            writer.Write((byte)look.face);
            writer.Write((byte)look.extra);
        }

        static Outfit ReadOutfit(BinaryReader r) => new Outfit
        {
            body = r.ReadByte() % Palette.Outfit.Length, accent = r.ReadByte() % Palette.Outfit.Length,
            hat = r.ReadByte() % BroModel.Hats.Length, face = r.ReadByte() % BroModel.Faces.Length,
            extra = r.ReadByte() % BroModel.Extras.Length
        };

        public void StartHost()
        {
            if (!Hosting || Count < (Dedicated ? StartAt : 2) || Live) return;
            listener?.Dispose();
            listener = null;
            if (ViaSteam) loop.Steam.Lock();
            foreach (var p in peers)
            {
                if (!p.Ready) { p.Dispose(); continue; }
                SendRoom(p, Message.Start);
            }
            StartMatch();
        }

        void StartMatch()
        {
            Live = true;
            loop.StartRun();
            PrepareWorld();
        }

        void Read(MatchPeer peer, BinaryReader r)
        {
            var type = (Message)r.ReadByte();
            if (Hosting)
            {
                if (type == Message.Hello && !peer.Ready && !Live && r.ReadInt32() == Protocol)
                {
                    outfits[peer.Seat] = ReadOutfit(r);
                    humans |= 1 << peer.Seat;
                    Count++;
                    peer.Ready = true;
                    nextLobby = 0;
                }
                else if (type == Message.Input && Live && peer.Ready) ReadInput(peer, r);
                else if (type != Message.Ping || !peer.Ready) throw new InvalidDataException();
            }
            else if (Live && type == Message.World) ReadWorld(r);
            else if (Live && type == Message.Sound) ReadEffect(r);
            else if (!Live && (type == Message.Lobby || type == Message.Start))
            {
                if (r.ReadInt32() != Protocol) throw new InvalidDataException();
                int seat = r.ReadByte(), map = r.ReadByte(), fighters = r.ReadByte();
                int teams = r.ReadByte(), cap = r.ReadByte();
                humans = r.ReadUInt16();
                if (map >= Arenas.Maps.Length || fighters > GameLoop.MaxFighters || fighters < 2 ||
                    seat >= fighters || teams == 1 || teams > 4 || teams > fighters ||
                    cap < GameLoop.MinScoreCap || cap > GameLoop.MaxScoreCap || !Human(seat))
                    throw new InvalidDataException();
                LocalSeat = seat;
                Count = 0;
                for (int i = 0; i < fighters; i++) if (Human(i)) Count++;
                string mode = teams == 0 ? "FFA" : teams + " TEAMS";
                Status = $"{Arenas.Maps[map].name}   ·   {mode}   ·   First to {cap}   ·   {Count}/{fighters} players";
                if (type == Message.Start)
                {
                    for (int i = 0; i < fighters; i++) if (Human(i)) outfits[i] = ReadOutfit(r);
                    loop.ConfigureMatch(fighters, teams);
                    loop.SetScoreCap(cap);
                    loop.SelectArena(map);
                    StartMatch();
                }
            }
            else throw new InvalidDataException();
        }

        int OpenSeat()
        {
            int seat = Dedicated ? 0 : 1;
            while (seat < loop.FighterCount && peers.Exists(p => p.Seat == seat)) seat++;
            return seat;
        }

        void Accept(float now)
        {
            if (listener == null || !listener.Poll(0, SelectMode.SelectRead)) return;
            var socket = listener.Accept();
            int seat = OpenSeat();
            if (seat >= loop.FighterCount) { socket.Dispose(); return; }
            peers.Add(new LanPeer(socket, seat, now));
        }

        public void Tick()
        {
            float now = Time.unscaledTime;
            if (finished)
            {
                if (Dedicated && now >= resetAt) loop.Restart();
                return;
            }
            try { Accept(now); }
            catch (SocketException) { loop.Disconnect("Unable to accept connections."); return; }
            for (int i = peers.Count - 1; i >= 0; i--)
            {
                var p = peers[i];
                try
                {
                    if (!p.Closed && now - p.LastPacket > (ViaSteam ? 16f : 8f)) p.Dispose();
                    if (!p.Closed && !p.Connected()) continue;
                    if (!Hosting && !p.Ready && !p.Closed)
                    {
                        Begin(Message.Hello);
                        writer.Write(Protocol);
                        WriteOutfit(loop.player.model.outfit);
                        p.Send(frame);
                        p.Ready = true;
                    }
                    if (!p.Closed) p.Pump(now, receive);
                }
                catch (Exception e) when (e is SocketException || e is IOException || e is InvalidDataException)
                {
                    p.Dispose();
                }
                if (!p.Closed) continue;
                peers.RemoveAt(i);
                if (!Hosting)
                {
                    if (!finished) loop.Disconnect(Live ? "Host disconnected." : "Could not join. Check the IP and open seats.");
                    return;
                }
                if (!p.Ready) continue;
                humans &= ~(1 << p.Seat);
                Count--;
                nextLobby = 0;
                if (Live)
                {
                    var b = Fighter(p.Seat);
                    b.moveInput = Vector2.zero;
                    b.jumpHeld = false;
                    var brain = b.GetComponent<BotBrain>();
                    if (!brain) brain = b.gameObject.AddComponent<BotBrain>();
                    brain.ResetDecisions();
                    brain.enabled = true;
                    if (Hud.Instance) Hud.Instance.Show(b.displayName.ToUpper() + " LEFT · BOT IN", Palette.Sun);
                }
            }
            if (Live)
            {
                if (Dedicated && Count == 0) { loop.Restart(); return; }
                if (Hosting) ApplyInputs(now);
                return;
            }
            if (Dedicated)
            {
                if (Count < StartAt) StartTime = 0;
                else if (StartTime == 0) StartTime = now + 5f;
                else if (now >= StartTime) { StartHost(); return; }
            }
            if (now < nextLobby) return;
            nextLobby = now + .5f;
            foreach (var peer in peers)
            {
                if (!peer.Ready) continue;
                if (Hosting) SendRoom(peer, Message.Lobby);
                else { Begin(Message.Ping); peer.Send(frame); }
            }
        }

        public void LateTick()
        {
            if (Live && !finished)
            {
                if (Hosting) SendWorld();
                else SendInput();
            }
            foreach (var peer in peers) peer.Flush();
        }

        public void Dispose()
        {
            listener?.Dispose();
            foreach (var p in peers) p.Dispose();
            peers.Clear();
            if (ViaSteam) loop.Steam?.Leave();
            loop.RingedOut -= RecordFall;
            writer.Dispose();
        }
    }
}
