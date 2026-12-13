using System.Net;
using System.Net.Sockets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BlastBros
{
    public partial class Hud
    {
        GameObject networkPanel, networkOptions, room;
        RectTransform networkCard;
        TextMeshProUGUI roomTitle, roomStatus, roomDetails, onlineHint, pauseHeading;
        Button createSteam, invite, startOnline;
        TMP_InputField address;

        internal bool CanJoinInvite => (titlePanel.activeInHierarchy || networkPanel && networkPanel.activeSelf) && editor?.IsOpen != true &&
            settings?.IsOpen != true && locker?.IsOpen != true;

        internal void OpenNetwork()
        {
            CommitCap(scoreCap.text);
            if (!networkPanel) BuildNetwork();
            networkPanel.SetActive(true);
            titlePanel.SetActive(false);
            FitTitle();
            NetworkClosed(null);
        }

        void BuildNetwork()
        {
            var mid = Vector2.one * .5f;
            networkPanel = Panel("Multiplayer", .77f);
            networkCard = Card(networkPanel.transform, "Room", Palette.Paper, mid, Vector2.zero,
                new Vector2(1080, 680), 6, 12).rectTransform;
            roomTitle = Text(networkCard, "MULTIPLAYER", 90, mid, new Vector2(0, 237), Palette.Sun);
            Ink(roomTitle, .29f);
            roomDetails = Text(networkCard, "", 28, mid, new Vector2(0, 149), Palette.Ink);
            networkOptions = Rect("Options", networkCard, mid, mid, Vector2.zero, Vector2.zero).gameObject;
            var options = networkOptions.transform;
            var left = Card(options, "Steam", Palette.FloorLight, mid, new Vector2(-250, -11), new Vector2(470, 238), 3, 5);
            var right = Card(options, "Server", Palette.FloorLight, mid, new Vector2(250, -11), new Vector2(470, 238), 3, 5);
            Text(left.transform, "STEAM FRIENDS", 39, mid, new Vector2(0, 76), Palette.Ink);
            Text(left.transform, "Invite friends from the overlay", 23, mid, new Vector2(0, 16), Palette.Ink);
            createSteam = Button(left.transform, "CREATE ROOM", mid, new Vector2(0, -54), new Vector2(372, 73), HostSteam);
            Text(right.transform, "DIRECT SERVER", 39, mid, new Vector2(0, 76), Palette.Ink);
            var box = Card(right.transform, "Server IPv4", Palette.Paper, mid, new Vector2(0, 17), new Vector2(371, 51), 2, 0);
            box.raycastTarget = true;
            var viewport = Rect("Address", box.transform, Vector2.zero, Vector2.one, new Vector2(8, 0), new Vector2(-8, 0));
            viewport.gameObject.AddComponent<RectMask2D>();
            var value = Text(viewport, "", 30, mid, Vector2.zero, Palette.Ink);
            Stretch(value.rectTransform);
            address = box.gameObject.AddComponent<TMP_InputField>();
            address.targetGraphic = box;
            address.textViewport = viewport;
            address.textComponent = value;
            address.characterLimit = 15;
            address.text = "127.0.0.1";
            address.onValidateInput = (s, i, c) => (c >= '0' && c <= '9') || c == '.' ? c : '\0';
            Button(right.transform, "JOIN SERVER", mid, new Vector2(0, -57), new Vector2(372, 69), JoinServer)
                .image.color = Palette.Shadow;

            room = Rect("Waiting room", networkCard, mid, mid, Vector2.zero, Vector2.zero).gameObject;
            roomStatus = Text(room.transform, "", 44, mid, new Vector2(0, 47), Palette.Ink);
            invite = Button(room.transform, "INVITE FRIENDS", mid, new Vector2(-218, -69), new Vector2(405, 81),
                () => loop.Steam.Invite());
            invite.image.color = Palette.Shadow;
            startOnline = Button(room.transform, "START MATCH", mid, new Vector2(218, -69), new Vector2(405, 81),
                () => loop.Network?.StartHost());
            onlineHint = Text(networkCard, "", 25, mid, new Vector2(0, -185), Palette.Ink);
            Button(networkCard, "BACK", mid, new Vector2(0, -263), new Vector2(236, 72), CloseNetwork)
                .image.color = Palette.Shadow;
        }

        void HostSteam()
        {
            if (loop.Network != null || loop.Steam?.Online != true || loop.ArenaIndex >= Arenas.Maps.Length) return;
            loop.NewSession().WaitForSteam();
            loop.Steam.Create();
            RefreshNetwork();
        }

        void JoinServer()
        {
            if (loop.Network != null) return;
            if (!IPAddress.TryParse(address.text, out var ip) || ip.AddressFamily != AddressFamily.InterNetwork ||
                ip.ToString() != address.text)
            {
                onlineHint.text = "Enter the server's IPv4 address.";
                return;
            }
            try { loop.NewSession().Join(ip); RefreshNetwork(); }
            catch (SocketException) { loop.Disconnect("Could not connect to the server."); }
        }

        void CloseNetwork()
        {
            loop.Disconnect();
            networkPanel.SetActive(false);
            titlePanel.SetActive(true);
        }

        internal void NetworkClosed(string error)
        {
            if (!networkPanel) return;
            roomTitle.text = "MULTIPLAYER";
            networkOptions.SetActive(true);
            room.SetActive(false);
            bool builtIn = loop.ArenaIndex < Arenas.Maps.Length;
            createSteam.interactable = builtIn && loop.Steam?.Online == true;
            roomDetails.text = loop.ArenaName.ToUpperInvariant() + "   ·   " + loop.FighterCount +
                " FIGHTERS   ·   " + (loop.TeamCount == 0 ? "FFA" : loop.TeamCount + " TEAMS") +
                "   ·   FIRST TO " + loop.ringOutGoal;
            onlineHint.text = error ?? (!builtIn ? "Choose a built-in arena to host a Steam room." :
                !createSteam.interactable ? "Launch through Steam to invite friends. Direct servers work without Steam." :
                "Accept a Steam invite to join a friend's room.");
        }

        void RefreshNetwork()
        {
            var net = loop.Network;
            if (net == null) return;
            networkOptions.SetActive(false);
            room.SetActive(true);
            invite.gameObject.SetActive(net.Hosting);
            startOnline.gameObject.SetActive(net.Hosting);
            startOnline.interactable = net.Count >= 2;
            roomTitle.text = net.ViaSteam ? "STEAM ROOM" : "DIRECT SERVER";
            if (net.Hosting)
            {
                invite.interactable = loop.Steam.CanInvite;
                roomStatus.text = net.Count + " / " + loop.FighterCount + " PLAYERS";
                onlineHint.text = !invite.interactable ? "Enable the Steam Overlay and restart the game to invite friends." :
                    net.Count < 2 ? "Invite a friend to start. Bots fill open spots." :
                    "Everyone is connected. Bots fill open spots.";
            }
            else
            {
                roomDetails.text = net.Status;
                roomStatus.text = net.Count > 0 ? "WAITING FOR HOST" : "JOINING...";
                onlineHint.text = net.Count > 0 ? "You're player " + (net.LocalSeat + 1) + ". The match will start automatically." :
                    "Back cancels the connection.";
            }
        }
    }
}
