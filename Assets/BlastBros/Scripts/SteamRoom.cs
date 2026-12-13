using System;
using System.IO;
using System.Runtime.InteropServices;
using Steamworks;
using UnityEngine;

namespace BlastBros
{
    // Steam owns identity, private lobby membership and packet delivery. Only
    // the original owner runs the match, even if Steam migrates lobby ownership.
    internal sealed class SteamRoom : IDisposable
    {
        internal const int Channel = 73;
        const string Build = "blastbros-v1";
        readonly GameLoop loop;
        readonly IntPtr[] packets = new IntPtr[64];
        readonly MemoryStream bytes = new MemoryStream(MatchPeer.MaxFrame);
        readonly BinaryReader reader;
        Callback<GameLobbyJoinRequested_t> invitation;
        Callback<SteamNetworkingMessagesSessionRequest_t> request;
        CallResult<LobbyCreated_t> created;
        CallResult<LobbyEnter_t> entered;
        CSteamID lobby, owner, queued;
        float deadline;
        bool initialized, pending, host;
        public bool Online => initialized && SteamUser.BLoggedOn();
        public bool InRoom => initialized && lobby.IsValid() && !pending;

        public SteamRoom(GameLoop loop)
        {
            this.loop = loop;
            reader = new BinaryReader(bytes);
            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("SteamAppId")) &&
                !File.Exists("steam_appid.txt") && !File.Exists(Path.Combine(Application.dataPath, "../steam_appid.txt"))) return;
            try
            {
                if (!SteamAPI.Init()) return;
                initialized = true;
                invitation = Callback<GameLobbyJoinRequested_t>.Create(e => queued = e.m_steamIDLobby);
                request = Callback<SteamNetworkingMessagesSessionRequest_t>.Create(OnRequest);
                created = CallResult<LobbyCreated_t>.Create(OnCreated);
                entered = CallResult<LobbyEnter_t>.Create(OnEntered);
                SteamNetworkingUtils.InitRelayNetworkAccess();
                ReadInvite(Environment.GetCommandLineArgs());
                if (SteamApps.GetLaunchCommandLine(out string command, 4096) > 0)
                    ReadInvite(command.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries));
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException)
            {
                Debug.LogWarning("Steam unavailable. Check the Steamworks native plugin.");
                Dispose();
            }
        }

        void ReadInvite(string[] args)
        {
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "+connect_lobby" && ulong.TryParse(args[i + 1], out ulong id))
                    queued = new CSteamID(id);
        }

        public void Create()
        {
            host = pending = true;
            deadline = Time.unscaledTime + 15f;
            created.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypePrivate, loop.FighterCount));
        }

        void OnCreated(LobbyCreated_t result, bool failed)
        {
            var id = new CSteamID(result.m_ulSteamIDLobby);
            if (!pending || !host) { if (id.IsValid()) SteamMatchmaking.LeaveLobby(id); return; }
            if (failed || result.m_eResult != EResult.k_EResultOK)
            {
                loop.Disconnect("Steam could not create a room.");
                return;
            }
            lobby = id;
            owner = SteamUser.GetSteamID();
            pending = false;
            SteamMatchmaking.SetLobbyData(lobby, "build", Build);
            SteamMatchmaking.SetLobbyData(lobby, "host", owner.m_SteamID.ToString());
            loop.Network.OpenSteamRoom();
        }

        void OnEntered(LobbyEnter_t result, bool failed)
        {
            var id = new CSteamID(result.m_ulSteamIDLobby);
            if (!pending || host) { if (id.IsValid()) SteamMatchmaking.LeaveLobby(id); return; }
            if (failed || result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            {
                loop.Disconnect("Invite expired or the room is full.");
                return;
            }
            lobby = id;
            owner = SteamMatchmaking.GetLobbyOwner(lobby);
            if (SteamMatchmaking.GetLobbyData(lobby, "build") != Build ||
                SteamMatchmaking.GetLobbyData(lobby, "host") != owner.m_SteamID.ToString() || owner == SteamUser.GetSteamID())
            {
                loop.Disconnect("The room closed or the game versions differ.");
                return;
            }
            pending = false;
            loop.Network.ConnectSteam(owner);
        }

        public bool CanInvite => Online && SteamUtils.IsOverlayEnabled();
        public void Invite()
        {
            if (InRoom && CanInvite) SteamFriends.ActivateGameOverlayInviteDialog(lobby);
        }
        public void Lock() => SteamMatchmaking.SetLobbyJoinable(lobby, false);

        bool Allowed(CSteamID id)
        {
            if (!InRoom || id == SteamUser.GetSteamID()) return false;
            if (!host) return id == owner;
            int n = SteamMatchmaking.GetNumLobbyMembers(lobby);
            for (int i = 0; i < n; i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(lobby, i) == id) return true;
            return false;
        }

        void OnRequest(SteamNetworkingMessagesSessionRequest_t e)
        {
            if (Allowed(e.m_identityRemote.GetSteamID()))
                SteamNetworkingMessages.AcceptSessionWithUser(ref e.m_identityRemote);
        }

        public void Tick()
        {
            if (!initialized) return;
            SteamAPI.RunCallbacks();
            if (queued.IsValid() && !pending && loop.State == RunState.Ready && loop.Network == null &&
                Hud.Instance && Hud.Instance.CanJoinInvite)
            {
                Hud.Instance.OpenNetwork();
                loop.NewSession().WaitForSteam();
                pending = true;
                host = false;
                deadline = Time.unscaledTime + 15f;
                entered.Set(SteamMatchmaking.JoinLobby(queued));
                queued = CSteamID.Nil;
            }
            if (pending && Time.unscaledTime > deadline) { loop.Disconnect("Steam timed out."); return; }
            if (!InRoom || loop.Network == null) return;
            int n = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, packets, packets.Length);
            try
            {
                for (int i = 0; i < n; i++)
                {
                    var msg = SteamNetworkingMessage_t.FromIntPtr(packets[i]);
                    var from = msg.m_identityPeer.GetSteamID();
                    if (msg.m_cbSize < 9 || msg.m_cbSize > MatchPeer.MaxFrame || !Allowed(from)) continue;
                    if ((ulong)Marshal.ReadInt64(msg.m_pData) != lobby.m_SteamID) continue;
                    bytes.SetLength(msg.m_cbSize - 8);
                    Marshal.Copy(msg.m_pData + 8, bytes.GetBuffer(), 0, msg.m_cbSize - 8);
                    bytes.Position = 0;
                    loop.Network.ReceiveSteam(from, reader, msg.m_cbSize - 8);
                }
            }
            finally
            {
                for (int i = 0; i < n; i++) SteamNetworkingMessage_t.Release(packets[i]);
            }
        }

        public SteamPeer Peer(CSteamID id, int seat) => new SteamPeer(id, lobby, seat);

        public void Leave()
        {
            pending = host = false;
            if (lobby.IsValid()) SteamMatchmaking.LeaveLobby(lobby);
            lobby = owner = CSteamID.Nil;
        }

        public void Dispose()
        {
            if (!initialized) return;
            Leave();
            invitation?.Dispose();
            request?.Dispose();
            created?.Dispose();
            entered?.Dispose();
            SteamAPI.Shutdown();
            initialized = false;
        }
    }

    internal sealed class SteamPeer : MatchPeer
    {
        public readonly CSteamID Id;
        readonly CSteamID lobby;
        SteamNetworkingIdentity identity;
        readonly IntPtr buffer = Marshal.AllocHGlobal(MaxFrame);

        public SteamPeer(CSteamID id, CSteamID lobby, int seat)
        {
            Id = id;
            this.lobby = lobby;
            identity.SetSteamID(id);
            Seat = seat;
            LastPacket = Time.unscaledTime;
        }

        public override void Send(MemoryStream frame, bool reliable = true)
        {
            if (Closed) return;
            int size = (int)frame.Position - 2;
            if (size + 8 > MaxFrame) { Dispose(); return; }
            Marshal.WriteInt64(buffer, (long)lobby.m_SteamID);
            Marshal.Copy(frame.GetBuffer(), 2, buffer + 8, size);
            int flags = reliable ? Constants.k_nSteamNetworkingSend_ReliableNoNagle :
                Constants.k_nSteamNetworkingSend_UnreliableNoNagle;
            var result = SteamNetworkingMessages.SendMessageToUser(ref identity, buffer, (uint)size + 8, flags, SteamRoom.Channel);
            if (result != EResult.k_EResultOK && reliable) Dispose();
        }

        public override void Dispose()
        {
            if (Closed) return;
            Closed = true;
            SteamNetworkingMessages.CloseSessionWithUser(ref identity);
            Marshal.FreeHGlobal(buffer);
        }
    }
}
