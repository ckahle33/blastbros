using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BlastBros
{
    internal sealed partial class MatchSession
    {
        struct Controls
        {
            public uint sequence;
            public int falls, slot;
            public Vector2 move;
            public float yaw, pitch, time;
            public bool jump, fire;
        }

        readonly Controls[] controls = new Controls[GameLoop.MaxFighters];
        readonly byte[] credited = new byte[GameLoop.MaxFighters];
        readonly int[] previousFalls = new int[GameLoop.MaxFighters];
        readonly List<Rocket> shots = new List<Rocket>();
        readonly Dictionary<int, Transform> visuals = new Dictionary<int, Transform>();
        readonly HashSet<int> expired = new HashSet<int>();
        ArenaPickup[] pickups;
        PlayerBrain brain;
        uint sequence;
        float nextFrame;

        void PrepareWorld()
        {
            brain = loop.player.GetComponent<PlayerBrain>();
            pickups = Object.FindObjectsByType<ArenaPickup>();
            if (Guest)
            {
                foreach (var b in loop.AllBros()) b.Controller.enabled = false;
                foreach (var ball in BeachBall.All) ball.isKinematic = true;
            }
            else loop.RingedOut += RecordFall;
        }

        int Index(Bro b) => b == loop.player ? 0 : loop.bots.IndexOf(b) + 1;

        void RecordFall(Bro victim, Bro attacker) =>
            credited[Index(victim)] = (byte)(attacker ? Index(attacker) + 1 : 0);

        void SendInput()
        {
            if (Time.unscaledTime < nextFrame || peers.Count == 0 || !loop.player.HasFrame) return;
            nextFrame = Time.unscaledTime + 1f / 60f;
            var b = loop.player;
            bool active = !MenuOpen && b.Alive && b.HasFrame;
            bool fire = brain.ReadFire();
            Begin(Message.Input);
            writer.Write(++sequence);
            writer.Write(b.Falls);
            writer.Write(active ? b.moveInput.x : 0);
            writer.Write(active ? b.moveInput.y : 0);
            writer.Write(b.yaw);
            writer.Write(b.pitch);
            writer.Write((byte)b.RocketIndex);
            writer.Write(active && b.jumpHeld);
            writer.Write(active && fire);
            peers[0].Send(frame, false);
        }

        static float Number(BinaryReader reader, float limit = 100000)
        {
            float x = reader.ReadSingle();
            if (float.IsNaN(x) || Mathf.Abs(x) > limit) throw new InvalidDataException();
            return x;
        }

        void ReadInput(MatchPeer peer, BinaryReader r)
        {
            var input = new Controls {
                sequence = r.ReadUInt32(), falls = r.ReadInt32(),
                move = Vector2.ClampMagnitude(new Vector2(Number(r, 2), Number(r, 2)), 1),
                yaw = Number(r, 10000000) % 360f, pitch = Mathf.Clamp(Number(r), -88, 88),
                slot = r.ReadByte(), jump = r.ReadBoolean(), fire = r.ReadBoolean(), time = Time.unscaledTime
            };
            if (input.slot >= Rockets.All.Length) throw new InvalidDataException();
            if (input.sequence <= controls[peer.Seat].sequence) return;
            controls[peer.Seat] = input;
        }

        void ApplyInputs(float now)
        {
            foreach (var p in peers)
            {
                if (!p.Ready) continue;
                Bro b = Fighter(p.Seat);
                Controls c = controls[p.Seat];
                if (!b.Alive || c.sequence == 0 || c.falls != b.Falls || now - c.time > .35f)
                {
                    b.moveInput = Vector2.zero;
                    b.jumpHeld = false;
                    continue;
                }
                b.moveInput = c.move;
                b.jumpHeld = c.jump;
                b.yaw = c.yaw;
                b.pitch = c.pitch;
                if (c.slot != Rockets.Clingy || b.HasClingy) b.RocketIndex = c.slot;
                if (c.fire && Time.time >= b.NextFireTime && (c.slot != Rockets.Clingy || b.HasClingy))
                    Launcher.TryFire(b, Launcher.AimPoint(b, b.EyePosition, b.AimDirection));
            }
        }

        static void Vector(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
        static Vector3 Vector(BinaryReader r) => new Vector3(Number(r), Number(r), Number(r));

        internal void Track(Rocket shot)
        {
            if (!Hosting || !Live || finished || loop.State != RunState.Running) return;
            shots.Add(shot);
            if (shot.def != Rockets.Bomblet) Effect(shot, shot.transform.position, false);
        }

        internal void Impact(Rocket shot, Vector3 position)
        {
            if (shots.Remove(shot) && !finished) Effect(shot, position, true);
        }

        static byte TypeId(RocketDef def) => (byte)(def == Rockets.Bomblet ? Rockets.All.Length : Array.IndexOf(Rockets.All, def));
        static RocketDef Definition(int id) => id == Rockets.All.Length ? Rockets.Bomblet :
            id < Rockets.All.Length ? Rockets.All[id] : throw new InvalidDataException();

        void Effect(Rocket shot, Vector3 at, bool hit)
        {
            Begin(Message.Sound);
            writer.Write(hit);
            writer.Write((byte)Index(shot.owner));
            writer.Write(TypeId(shot.def));
            Vector(writer, at);
            foreach (var peer in peers) if (peer.Ready) peer.Send(frame);
        }

        void ReadEffect(BinaryReader r)
        {
            bool hit = r.ReadBoolean();
            int owner = r.ReadByte();
            if (owner >= loop.FighterCount) throw new InvalidDataException();
            var def = Definition(r.ReadByte());
            Vector3 at = Vector(r);
            if (hit)
            {
                Fx.Explosion(at, def.radius, def.color, Fighter(owner), def.googly);
                Sfx.PlayBlast(at, def);
                if (def.lowGravityZone > 0) LowGravityZone.Spawn(at, 8f, def.lowGravityZone);
            }
            else
            {
                Sfx.Launch(def, at, owner == LocalSeat);
                if (owner == LocalSeat) brain.Recoil();
            }
        }

        void SendWorld()
        {
            bool final = loop.State != RunState.Running;
            if (!final && Time.unscaledTime < nextFrame) return;
            nextFrame = Time.unscaledTime + 1f / 30f;
            Begin(Message.World);
            writer.Write(++sequence);
            writer.Write(final);
            writer.Write(loop.TimeLeft);
            for (int i = 0; i < loop.TeamCount; i++) writer.Write(loop.TeamScore(i));
            for (int i = 0; i < loop.FighterCount; i++)
            {
                var b = Fighter(i);
                Vector(writer, b.transform.position);
                Vector(writer, b.velocity);
                writer.Write(b.yaw);
                writer.Write(b.pitch);
                writer.Write(b.Percent);
                writer.Write(b.Stun);
                writer.Write(b.Alive);
                writer.Write(b.Grounded);
                writer.Write(b.RespawnRemaining);
                writer.Write(b.Score);
                writer.Write(b.Falls);
                writer.Write(b.FallPenalties);
                writer.Write(credited[i]);
                writer.Write(b.HasClingy);
                writer.Write(Mathf.Max(0, b.SpeedUntil - Time.time));
                writer.Write(Mathf.Max(0, b.ShieldUntil - Time.time));
                writer.Write(Mathf.Max(0, b.NextFireTime - Time.time));
                writer.Write(b.LastCooldown);
            }

            byte mask = 0;
            foreach (var pickup in pickups) if (pickup.Visible) mask |= (byte)(1 << (int)pickup.Kind);
            writer.Write(mask);
            writer.Write((byte)BeachBall.All.Count);
            foreach (var ball in BeachBall.All) Vector(writer, ball.position);
            shots.RemoveAll(shot => !shot);
            // Bound the visual budget. All projectiles still simulate on the host.
            int count = Mathf.Min(shots.Count, 255);
            writer.Write((byte)count);
            for (int i = 0; i < count; i++)
            {
                var shot = shots[i];
                writer.Write(shot.GetHashCode());
                writer.Write(TypeId(shot.def));
                Vector(writer, shot.transform.position);
                Vector(writer, shot.transform.forward);
            }
            foreach (var peer in peers) if (peer.Ready) peer.Send(frame, final || sequence == 1);
            finished = final;
            if (finished) resetAt = Time.unscaledTime + 6f;
        }

        uint latest;
        void ReadWorld(BinaryReader r)
        {
            uint tick = r.ReadUInt32();
            if (tick <= latest) throw new InvalidDataException();
            latest = tick;
            bool final = r.ReadBoolean();
            loop.ApplyClock(Number(r, 86400));
            for (int i = 0; i < loop.TeamCount; i++) loop.ApplyTeamScore(i, r.ReadInt32());
            for (int i = 0; i < loop.FighterCount; i++)
            {
                Bro b = Fighter(i);
                previousFalls[i] = b.Falls;
                Vector3 position = Vector(r);
                b.velocity = Vector(r);
                float yaw = Number(r, 10000000), pitch = Number(r);
                b.Percent = Number(r);
                float stun = Number(r);
                bool alive = r.ReadBoolean(), grounded = r.ReadBoolean();
                float remaining = Number(r);
                b.Score = r.ReadInt32();
                b.Falls = r.ReadInt32();
                b.FallPenalties = r.ReadInt32();
                credited[i] = r.ReadByte();
                if (credited[i] > loop.FighterCount) throw new InvalidDataException();
                bool clingy = r.ReadBoolean();
                float speed = Number(r), shield = Number(r);
                b.NextFireTime = Time.time + Number(r);
                b.LastCooldown = Number(r);
                b.AcceptFrame(position, yaw, pitch, stun, alive, grounded, remaining, clingy, speed, shield);
            }
            for (int i = 0; i < loop.FighterCount; i++)
                if (previousFalls[i] < Fighter(i).Falls)
                    loop.RemoteRingOut(Fighter(i), credited[i] == 0 ? null : Fighter(credited[i] - 1));

            byte mask = r.ReadByte();
            foreach (var pickup in pickups) pickup.Visible = (mask & (1 << (int)pickup.Kind)) != 0;
            int balls = r.ReadByte();
            for (int i = 0; i < balls; i++)
            {
                var pos = Vector(r);
                if (i < BeachBall.All.Count) BeachBall.All[i].position = pos;
            }
            int shotsInFlight = r.ReadByte();
            expired.Clear();
            foreach (var id in visuals.Keys) expired.Add(id);
            for (int i = 0; i < shotsInFlight; i++)
            {
                int id = r.ReadInt32();
                var def = Definition(r.ReadByte());
                var at = Vector(r);
                var forward = Vector(r);
                expired.Remove(id);
                if (!visuals.TryGetValue(id, out Transform model))
                {
                    model = Rocket.BuildVisual(loop.transform, def);
                    visuals.Add(id, model);
                }
                model.position = at;
                if (forward.sqrMagnitude > .001f) model.forward = forward;
            }
            foreach (int id in expired)
            {
                Object.Destroy(visuals[id].gameObject);
                visuals.Remove(id);
            }
            if (final)
            {
                finished = true;
                loop.FinishGuest();
            }
        }
    }

    public partial class Bro
    {
        Vector3 targetPosition;
        internal bool HasFrame { get; private set; }

        internal void AcceptFrame(Vector3 position, float heading, float tilt, float stun, bool alive,
            bool grounded, float remaining, bool clingy, float speed, float shield)
        {
            bool snap = !HasFrame || Alive != alive;
            if (!isPlayer || snap) { yaw = heading; pitch = tilt; }
            targetPosition = position;
            if (snap) transform.position = position;
            if (isPlayer && HasFrame)
            {
                if (Alive != alive) Sfx.Play(alive ? Cue.Return : Cue.Whistle, position, .65f, local: true);
                if (alive && stun > Stun + .15f) Sfx.Play(Cue.Tumble, position, .6f, local: true);
                if (alive && ((!HasClingy && clingy) || (speed > 0 && SpeedUntil <= Time.time) ||
                    (shield > 0 && ShieldUntil <= Time.time))) Sfx.PlayUI(Cue.Ding, .6f);
            }
            if (Alive != alive && model) model.gameObject.SetActive(alive);
            HasFrame = true;
            Alive = alive;
            Grounded = grounded;
            Stun = stun;
            respawnAt = Time.time + remaining;
            if (clingy) HasClingy = true; else SpendClingy();
            SpeedUntil = Time.time + speed;
            ShieldUntil = Time.time + shield;
        }

        void FollowHost()
        {
            if (!HasFrame) return;
            transform.position = Vector3.Lerp(transform.position, targetPosition, 1 - Mathf.Exp(-45f * Time.deltaTime));
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (head) head.localRotation = Quaternion.Euler(pitch, 0, 0);
        }
    }
}
