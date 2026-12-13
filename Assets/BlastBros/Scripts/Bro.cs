using System.Collections.Generic;
using UnityEngine;

namespace BlastBros
{
    // A bro: Quake-style movement, platform-fighter knockback (damage % makes you fly farther),
    // and ring-outs. A PlayerBrain or BotBrain fills in the input fields each frame.
    [RequireComponent(typeof(CharacterController))]
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public partial class Bro : MonoBehaviour
    {
        public static readonly List<Bro> All = new List<Bro>();

        [Header("Identity")]
        public string displayName = "Bro";
        public bool isPlayer;
        public int Team { get; internal set; } = -1;
        public bool AlliedWith(Bro other) => Team >= 0 && other && other != this && Team == other.Team;
        public BroModel model;
        public Transform head;              // eye pivot: pitch lives here

        [Header("Movement (prototype values)")]
        public float gravity = 22f;
        public float jumpSpeed = 8.2f;
        public float maxSpeed = 9.5f;
        public float groundAccel = 10f;
        public float airAccel = 12f;
        public float airCap = 0.9f;
        public float friction = 6f;
        public float stopSpeed = 3f;

        [Header("Ring-out bounds")]
        public float fallY = -30f;
        public float ceilingY = 95f;
        public float maxRadius = 140f;

        // Input written by the brain.
        [System.NonSerialized] public Vector2 moveInput;
        [System.NonSerialized] public bool jumpHeld;
        [System.NonSerialized] public float yaw;
        [System.NonSerialized] public float pitch;

        // State.
        [System.NonSerialized] public Vector3 velocity;
        public float Percent { get; set; }
        public int Score { get; set; }
        public int Falls { get; set; }
        public int FallPenalties { get; internal set; }
        public int Yeets => Score + FallPenalties;
        public float Stun { get; private set; }
        public bool Grounded { get; private set; }
        public bool Alive { get; private set; } = true;
        public Bro LastHitBy { get; private set; }
        public float LastHitTime { get; private set; } = -99f;
        public float NextFireTime { get; set; }
        int normalSlot;
        bool clingySelected;
        public int RocketIndex
        {
            get => clingySelected && HasClingy ? Rockets.Clingy : normalSlot;
            set
            {
                if (value == Rockets.Clingy) { clingySelected = HasClingy; return; }
                normalSlot = value;
                clingySelected = false;
            }
        }
        public bool HasClingy { get; private set; }
        public float SpeedUntil { get; private set; }
        public float ShieldUntil { get; private set; }
        public float LastCooldown { get; set; }
        internal void SpendClingy() => HasClingy = clingySelected = false;

        internal bool Collect(Reward item)
        {
            if (!Alive) return false;
            switch (item)
            {
                case Reward.Clingy:
                    if (HasClingy) return false;
                    HasClingy = true;
                    break;
                case Reward.Speed:
                    if (SpeedUntil > Time.time) return false;
                    SpeedUntil = Time.time + 8f;
                    break;
                case Reward.Shield:
                    if (ShieldUntil > Time.time) return false;
                    ShieldUntil = Time.time + 12f;
                    break;
                case Reward.Heal:
                    if (Percent <= 0) return false;
                    Percent = Mathf.Max(0, Percent - 30);
                    break;
                default: return false;
            }
            return true;
        }

        void ClearRewards()
        {
            SpendClingy();
            SpeedUntil = ShieldUntil = 0;
        }
        public bool InLowGravity { get; private set; }

        public event System.Action Jumped, Landed, Launched;

        CharacterController cc;
        bool wasGrounded;
        internal const float RespawnDelay = 1.6f;
        internal float RespawnRemaining => Mathf.Max(0f, respawnAt - Time.time);
        float respawnAt = -1f;

        public CharacterController Controller => cc;
        public Vector3 Center => transform.position + Vector3.up * 0.9f;
        public Vector3 EyePosition => head ? head.position : transform.position + Vector3.up * 1.55f;
        public Vector3 AimDirection => Quaternion.Euler(pitch, yaw, 0) * Vector3.forward;

        void Awake() { cc = GetComponent<CharacterController>(); }
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Update()
        {
            var loop = GameLoop.Instance;
            if (loop != null && loop.IsGuest) { FollowHost(); return; }
            if (loop != null && loop.Paused) return;

            if (!Alive)
            {
                if (respawnAt > 0 && Time.time >= respawnAt)
                {
                    Respawn();
                    if (isPlayer) Sfx.Play(Cue.Return, transform.position, .55f, local: true);
                }
                return;
            }

            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            if (head) head.localRotation = Quaternion.Euler(pitch, 0, 0);

            Stun = Mathf.Max(0, Stun - dt);
            InLowGravity = LowGravityZone.Contains(Center);
            Step(dt);

            Vector3 p = transform.position;
            if (p.y < fallY || p.y > ceilingY || new Vector2(p.x, p.z).magnitude > maxRadius) RingOut();
        }

        void Step(float dt)
        {
            Vector3 wish = Quaternion.Euler(0, yaw, 0) * new Vector3(moveInput.x, 0, moveInput.y);
            float wishSpeed = Mathf.Clamp01(wish.magnitude) * maxSpeed * (Time.time < SpeedUntil ? 1.4f : 1f);
            if (wish.sqrMagnitude > 1e-4f) wish.Normalize();
            bool canControl = Stun <= 0;

            if (Grounded && jumpHeld && canControl)
            {
                // Jump before friction: holding jump bunny-hops without losing speed.
                velocity.y = jumpSpeed;
                Grounded = false;
                if (isPlayer) Sfx.Play(Cue.Jump, transform.position, 0.5f);
                Jumped?.Invoke();
            }

            if (Grounded)
            {
                ApplyFriction(dt);
                if (canControl) Accelerate(wish, wishSpeed, groundAccel, dt);
            }
            else if (canControl)
            {
                Accelerate(wish, Mathf.Min(wishSpeed, airCap), airAccel, dt);
            }

            velocity.y -= gravity * (InLowGravity ? 0.18f : 1f) * dt;
            if (Grounded && velocity.y < 0) velocity.y = -2f; // keep contact on slopes and steps

            JumpPad.Check(this);

            var flags = cc.Move(velocity * dt);
            bool groundedNow = (flags & CollisionFlags.Below) != 0;
            if ((flags & CollisionFlags.Above) != 0 && velocity.y > 0) velocity.y = 0;

            if (groundedNow && !wasGrounded)
            {
                if (Stun > 0 && velocity.y < -5f) { velocity.y = -velocity.y * 0.4f; groundedNow = false; }
                else
                {
                    if (isPlayer && velocity.y < -5f)
                        Sfx.Play(Cue.Land, transform.position, Mathf.InverseLerp(4f, 20f, -velocity.y) * 0.7f);
                    Landed?.Invoke();
                }
            }
            Grounded = groundedNow;
            wasGrounded = groundedNow;
        }

        void Accelerate(Vector3 wishDir, float wishSpeed, float accel, float dt)
        {
            float current = Vector3.Dot(velocity, wishDir);
            float add = wishSpeed - current;
            if (add <= 0) return;
            float step = Mathf.Min(accel * maxSpeed * dt, add);
            velocity += wishDir * step;
        }

        void ApplyFriction(float dt)
        {
            var h = new Vector3(velocity.x, 0, velocity.z);
            float speed = h.magnitude;
            if (speed < 0.01f) { velocity.x = velocity.z = 0; return; }
            float drop = Mathf.Max(speed, stopSpeed) * friction * dt;
            float scale = Mathf.Max(speed - drop, 0) / speed;
            velocity.x *= scale;
            velocity.z *= scale;
        }

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
            {
                hit.rigidbody.AddForce(hit.moveDirection * Mathf.Max(3f, velocity.magnitude * 0.6f), ForceMode.VelocityChange);
                return;
            }
            // Pinball: a stunned bro bounces off walls.
            if (Stun > 0 && Mathf.Abs(hit.normal.y) < 0.5f)
            {
                var n = new Vector3(hit.normal.x, 0, hit.normal.z).normalized;
                float into = Vector3.Dot(velocity, n);
                if (into < -2f)
                {
                    velocity -= n * into * 1.7f;
                    Sfx.Play(Cue.Bonk, hit.point, 0.6f);
                }
            }
        }

        // Knockback from a blast. Victims fly farther the higher their damage %.
        public void TakeBlast(Vector3 impulse, float damage, Bro from)
        {
            if (!Alive) return;
            if (Time.time < ShieldUntil)
            {
                ShieldUntil = 0;
                Sfx.Play(Cue.Boing, Center, .65f, local: isPlayer);
                if (isPlayer && Hud.Instance) Hud.Instance.Show("BLOCKED!", Palette.SkyHorizon);
                return;
            }
            if (from != null)
            {
                Percent += damage;
                LastHitBy = from == this || AlliedWith(from) ? null : from;
                LastHitTime = Time.time;
                impulse *= 1f + Percent / 90f;
            }
            velocity += impulse;
            Grounded = false;
            float strength = impulse.magnitude;
            if (strength > 14f)
            {
                Stun = Mathf.Clamp(strength * 0.045f, 0.3f, 2.2f);
                if (isPlayer) Sfx.Play(Cue.Tumble, transform.position, .65f, local: true);
                Launched?.Invoke();
            }
        }

        void RingOut()
        {
            Alive = false;
            ClearRewards();
            var killer = (LastHitBy != null && Time.time - LastHitTime < 8f) ? LastHitBy : null;
            if (model) model.gameObject.SetActive(false);
            cc.enabled = false;
            respawnAt = Time.time + RespawnDelay;
            if (isPlayer) Sfx.Play(Cue.Whistle, transform.position, .7f, local: true);
            else Sfx.Play(Cue.Whistle, transform.position, 0.8f);
            GameLoop.Instance?.ReportRingOut(this, killer);
        }

        public void Respawn()
        {
            ClearRewards();
            moveInput = Vector2.zero;
            jumpHeld = false;
            if (TryGetComponent(out BotBrain bot)) bot.ResetDecisions();
            var spawn = GameLoop.Instance ? GameLoop.Instance.PickSpawn(this) : Vector3.up;
            cc.enabled = false;
            transform.position = spawn;
            cc.enabled = true;
            velocity = Vector3.zero;
            Grounded = wasGrounded = false;
            InLowGravity = false;
            Percent = 0;
            Stun = 0;
            LastHitBy = null;
            Alive = true;
            respawnAt = -1f;
            if (model) model.gameObject.SetActive(true);
            yaw = Quaternion.LookRotation(-new Vector3(spawn.x, 0, spawn.z).normalized + Vector3.forward * 0.001f).eulerAngles.y;
        }

        public void ResetForRun()
        {
            pitch = 0f;
            Score = 0;
            Falls = 0;
            FallPenalties = 0;
            NextFireTime = 0;
            Respawn();
        }
    }
}
