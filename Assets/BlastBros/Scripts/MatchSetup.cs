using System.Collections.Generic;
using UnityEngine;

namespace BlastBros
{
    public partial class GameLoop
    {
        internal const int MaxFighters = 16;
        internal const int MinScoreCap = 1, MaxScoreCap = 100;
        const string ScoreCapKey = "BlastBros.ScoreCap";
        const string FighterKey = "BlastBros.Fighters", TeamKey = "BlastBros.Teams";
        internal int FighterCount { get; private set; } = 6;
        internal int TeamCount { get; private set; }
        internal int MinimumFighters => Mathf.Max(2, TeamCount);
        internal static readonly string[] TeamNames = { "BLUE", "PINK", "GOLD", "GREEN" };
        static readonly int[] uniforms = { 1, 0, 2, 3 };
        static readonly string[] newNames = { "Gizmo", "Toast", "Peaches", "Taco", "Biscuit",
            "Bonkers", "Pogo", "Sprout", "Moose", "Fizz" };
        readonly List<Vector3> extraSpawns = new List<Vector3>();
        [SerializeField, HideInInspector] int[] teamScores = new int[4];
        Bro template;

        internal static Color TeamColor(int i) => Palette.Outfit[uniforms[i]];
        internal int TeamScore(int i) => teamScores[i];
        internal int ScoreFor(Bro b) => TeamCount > 0 ? TeamScore(b.Team) : b.Score;

        internal void ConfigureMatch(int fighters, int teams)
        {
            if (State != RunState.Ready) return;
            TeamCount = teams < 2 ? 0 : Mathf.Min(teams, TeamNames.Length);
            FighterCount = Mathf.Clamp(fighters, MinimumFighters, MaxFighters);
        }

        internal void SetScoreCap(int points)
        {
            if (State == RunState.Ready)
                ringOutGoal = Mathf.Clamp(points, MinScoreCap, MaxScoreCap);
        }

        void PrepareRoster()
        {
            ConfigureMatch(PlayerPrefs.GetInt(FighterKey, 6), PlayerPrefs.GetInt(TeamKey, 0));
            SetScoreCap(PlayerPrefs.GetInt(ScoreCapKey, ringOutGoal));
            // Clone before the procedural model is built, so an extra bro never
            // inherits a live bot's geometry, velocity or target.
            template = Instantiate(bots[0], transform);
            template.gameObject.SetActive(false);
            template.name = "Bot template";
        }

        void SaveRules()
        {
            PlayerPrefs.SetInt(FighterKey, FighterCount);
            PlayerPrefs.SetInt(TeamKey, TeamCount);
            PlayerPrefs.SetInt(ScoreCapKey, ringOutGoal);
        }

        void AssembleRoster()
        {
            System.Array.Clear(teamScores, 0, teamScores.Length);
            while (bots.Count > FighterCount - 1)
            {
                int last = bots.Count - 1;
                bots[last].gameObject.SetActive(false);
                bots.RemoveAt(last);
            }

            int added = 0;
            while (bots.Count < FighterCount - 1)
            {
                var b = Instantiate(template);
                b.name = b.displayName = newNames[added++];
                b.GetComponent<BotBrain>().skill = .35f + .05f * (added % 6);
                b.model.outfit = new Outfit
                {
                    body = (bots.Count * 3 + 2) % Palette.Outfit.Length,
                    accent = (bots.Count * 3 + 6) % Palette.Outfit.Length,
                    hat = (bots.Count + 1) % BroModel.Hats.Length,
                    face = bots.Count % BroModel.Faces.Length,
                    extra = added % BroModel.Extras.Length
                };
                bots.Add(b);
                b.gameObject.SetActive(true);
            }

            // Team colors and ally markers use the same seat order on every machine.
            int local = Network?.LocalSeat ?? 0;
            player.Team = TeamCount == 0 ? -1 : local % TeamCount;
            for (int i = 0; i < bots.Count; i++)
            {
                var b = bots[i];
                int seat = Network?.Seat(i + 1) ?? i + 1;
                b.Team = TeamCount == 0 ? -1 : seat % TeamCount;
                bool human = Network?.Human(seat) == true;
                if (IsGuest || human) b.GetComponent<BotBrain>().enabled = false;
                if (human) b.displayName = "P" + (seat + 1);
                if (TeamCount == 0 && !human) continue;
                var look = human ? Network.Look(seat) : b.model.outfit;
                if (TeamCount > 0)
                {
                    look.body = uniforms[b.Team];
                    if (look.accent == look.body) look.accent = 7;
                }
                b.model.outfit = look;
                b.model.Build();
                if (b.AlliedWith(player))
                {
                    var ally = MeshUtil.ConeObject(b.model.transform, MaterialCache.Toon(Palette.SkyHorizon), "Ally marker");
                    ally.transform.localPosition = Vector3.up * 2.14f;
                    ally.transform.localScale = new Vector3(.32f, .28f, .32f);
                    ally.transform.localRotation = Quaternion.Euler(180, 0, 0);
                }
            }
            // Don't count stale positions from the title brawl as occupied.
            foreach (var b in AllBros()) b.Controller.enabled = false;
            Physics.SyncTransforms();
            ExpandSpawns();
        }

        void ExpandSpawns()
        {
            extraSpawns.Clear();
            if (activeSpawns.Length >= FighterCount) return;
            var pads = Object.FindObjectsByType<JumpPad>();
            // Try open ground around the existing spawn points before using the
            // four corners within a 4 m editor tile on very small custom maps.
            foreach (float radius in new[] { 3.4f, 1.65f })
            {
                for (int k = 0; k < 8; k++)
                    foreach (var anchor in activeSpawns)
                    {
                        var step = Quaternion.Euler(0, (k * 3 + 1) * 45, 0) * Vector3.forward * radius;
                        Vector3 p = anchor.position + step;
                        if (!Physics.Raycast(p + Vector3.up * .4f, Vector3.down, out var ground, .8f,
                            ~0, QueryTriggerInteraction.Ignore) || ground.normal.y < .95f) continue;
                        p = ground.point + Vector3.up * .1f;
                        if (Physics.CheckCapsule(p + Vector3.up * .4f, p + Vector3.up * 1.4f,
                            .43f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        bool clear = true;
                        foreach (var pad in pads) if (Vector3.Distance(pad.transform.position, p) < 2) clear = false;
                        foreach (var point in activeSpawns) if (Vector3.Distance(point.position, p) < 1.5f) clear = false;
                        foreach (var point in extraSpawns) if (Vector3.Distance(point, p) < 1.5f) clear = false;
                        if (clear) extraSpawns.Add(p);
                    }
                if (activeSpawns.Length + extraSpawns.Count >= FighterCount) break;
            }
        }

        bool AheadAtTimeout()
        {
            if (TeamCount == 0)
            {
                foreach (var b in bots) if (b.Score >= player.Score) return false;
            }
            else
            {
                for (int i = 0; i < TeamCount; i++)
                    if (i != player.Team && teamScores[i] >= teamScores[player.Team]) return false;
            }
            return true;
        }
    }
}
