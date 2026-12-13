using UnityEngine;
using UnityEngine.InputSystem;

namespace BlastBros
{
    // Reads the project's input actions and drives the player's Bro.
    // Gameplay reads actions only, never devices, so other control schemes can be bound later.
    [RequireComponent(typeof(Bro))]
    public class PlayerBrain : MonoBehaviour
    {
        public float mouseSensitivity = 0.09f;   // degrees per pixel
        public float stickSensitivity = 180f;    // degrees per second at full tilt
        public Transform viewModel;              // launcher held in front of the camera

        Bro bro;
        InputAction move, look, attack, jump, next, previous, slot, scroll;
        Vector2 mouseLook, stickLook;
        bool fireHeld, firePressed;
        internal bool ReadFire()
        {
            bool fire = fireHeld || firePressed;
            firePressed = false;
            return fire;
        }
        internal void Recoil() => kick = 1f;
        float kick;

        void Awake() { bro = GetComponent<Bro>(); }

        void OnEnable()
        {
            var actions = InputSystem.actions;
            move = actions.FindAction("Player/Move");
            look = actions.FindAction("Player/Look");
            attack = actions.FindAction("Player/Attack");
            jump = actions.FindAction("Player/Jump");
            next = actions.FindAction("Player/Next");
            previous = actions.FindAction("Player/Previous");
            slot = actions.FindAction("Player/RocketSlot");
            scroll = actions.FindAction("Player/RocketScroll");

            Sub(move, OnMove);
            Sub(look, OnLook);
            Sub(attack, OnAttack);
            Sub(jump, OnJump);
            if (next != null) next.performed += OnNext;
            if (previous != null) previous.performed += OnPrevious;
            if (slot != null) slot.performed += OnSlot;
            if (scroll != null) scroll.performed += OnScroll;
        }

        void OnDisable()
        {
            Unsub(move, OnMove);
            Unsub(look, OnLook);
            Unsub(attack, OnAttack);
            Unsub(jump, OnJump);
            if (next != null) next.performed -= OnNext;
            if (previous != null) previous.performed -= OnPrevious;
            if (slot != null) slot.performed -= OnSlot;
            if (scroll != null) scroll.performed -= OnScroll;
            bro.moveInput = Vector2.zero;
            bro.jumpHeld = false;
            fireHeld = false;
        }

        static void Sub(InputAction a, System.Action<InputAction.CallbackContext> f)
        {
            if (a == null) return;
            a.performed += f;
            a.canceled += f;
        }

        static void Unsub(InputAction a, System.Action<InputAction.CallbackContext> f)
        {
            if (a == null) return;
            a.performed -= f;
            a.canceled -= f;
        }

        void OnMove(InputAction.CallbackContext c) => bro.moveInput = c.ReadValue<Vector2>();
        void OnJump(InputAction.CallbackContext c) => bro.jumpHeld = c.ReadValueAsButton();
        void OnAttack(InputAction.CallbackContext c)
        {
            fireHeld = c.ReadValueAsButton();
            if (fireHeld && GameLoop.Instance && GameLoop.Instance.IsGuest) firePressed = true;
        }

        void OnLook(InputAction.CallbackContext c)
        {
            var v = c.ReadValue<Vector2>();
            // Pointer deltas arrive as pixels per event; sticks as a held value.
            if (c.control != null && c.control.device is Pointer) { if (c.performed) mouseLook += v; }
            else stickLook = v;
        }

        void OnNext(InputAction.CallbackContext c) => Cycle(1);
        void OnPrevious(InputAction.CallbackContext c) => Cycle(-1);
        void OnScroll(InputAction.CallbackContext c)
        {
            float v = c.ReadValue<float>();
            if (Mathf.Abs(v) > 0.01f) Cycle(v > 0 ? -1 : 1);
        }

        void OnSlot(InputAction.CallbackContext c)
        {
            if (c.control != null && int.TryParse(c.control.name, out int n) && n >= 1 && n <= Rockets.All.Length) Select(n - 1);
        }

        public void Cycle(int dir)
        {
            int n = Rockets.All.Length;
            int next = (bro.RocketIndex + dir + n) % n;
            if (next == Rockets.Clingy && !bro.HasClingy) next = (next + dir + n) % n;
            Select(next);
        }

        public void Select(int index)
        {
            var loop = GameLoop.Instance;
            if (!loop || loop.MenuOpen || loop.State != RunState.Running) return;
            if (index == Rockets.Clingy && !bro.HasClingy)
            {
                if (Hud.Instance) Hud.Instance.Show("FIND CLINGY!", Palette.PlatformDark);
                return;
            }
            if (index == bro.RocketIndex) return;
            bro.RocketIndex = index;
            Sfx.Play(Cue.Swap, transform.position, .5f, local: true);
        }

        void Update()
        {
            var loop = GameLoop.Instance;
            bool playing = loop != null && loop.State == RunState.Running && !loop.MenuOpen;
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;

            if (!playing)
            {
                firePressed = false;
                if (loop && loop.MenuOpen && !loop.Paused)
                {
                    bro.moveInput = Vector2.zero;
                    bro.jumpHeld = false;
                    fireHeld = false;
                }
                mouseLook = Vector2.zero;
                return;
            }

            Vector2 delta = mouseLook * mouseSensitivity + stickLook * stickSensitivity * Time.deltaTime;
            mouseLook = Vector2.zero;
            delta *= Options.Sensitivity * .01f;
            if (Options.Invert) delta.y = -delta.y;
            bro.yaw += delta.x;
            bro.pitch = Mathf.Clamp(bro.pitch - delta.y, -88f, 88f);

            if (fireHeld && bro.Alive && !loop.IsGuest)
            {
                var cam = Camera.main;
                Vector3 origin = cam ? cam.transform.position : bro.EyePosition;
                Vector3 dir = cam ? cam.transform.forward : bro.AimDirection;
                if (Launcher.TryFire(bro, Launcher.AimPoint(bro, origin, dir))) kick = 1f;
            }

            if (viewModel)
            {
                kick = Mathf.MoveTowards(kick, 0, Time.deltaTime * 5f);
                float bob = bro.Grounded ? Mathf.Sin(Time.time * 11f) * 0.012f * Mathf.Clamp01(new Vector2(bro.velocity.x, bro.velocity.z).magnitude / 9.5f) : 0f;
                viewModel.localPosition = new Vector3(0.24f, -0.22f + bob, 0.5f - kick * 0.08f);
                viewModel.localRotation = Quaternion.Euler(-kick * 14f, -4f, 0);
                viewModel.gameObject.SetActive(bro.Alive);
            }
        }
    }
}
