using UnityEngine;

namespace BlastBros
{
    [System.Serializable]
    public struct Outfit
    {
        public int body;    // Palette.Outfit index
        public int accent;  // Palette.Outfit index
        public int hat;     // BroModel.Hats index
        public int face;    // BroModel.Faces index
        public int extra;   // BroModel.Extras index

        public static Outfit Random()
        {
            int body = UnityEngine.Random.Range(0, Palette.Outfit.Length);
            int accent = (body + UnityEngine.Random.Range(2, Palette.Outfit.Length - 1)) % Palette.Outfit.Length;
            return new Outfit
            {
                body = body,
                accent = accent,
                hat = UnityEngine.Random.Range(0, BroModel.Hats.Length),
                face = UnityEngine.Random.Range(0, BroModel.Faces.Length),
                extra = UnityEngine.Random.Range(0, BroModel.Extras.Length),
            };
        }
    }

    // A jellybean bro built from primitives, animated procedurally from its Bro's motion:
    // bob and lean while running, squash and stretch on jumps, tumble when launched.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class BroModel : MonoBehaviour
    {
        public static readonly string[] Hats = { "None", "Cap", "Top hat", "Crown", "Traffic cone", "Party hat", "Propeller", "Viking", "Short stack", "Fried egg", "Chef" };
        public static readonly string[] Faces = { "Happy", "Googly", "Shades", "3D specs", "Incognito", "Disco shades" };
        public static readonly string[] Extras = { "None", "Bow tie", "Super cape", "Duck floatie", "Cozy scarf" };

        public Outfit outfit;
        public bool firstPerson;   // the player's own body: casts shadows but stays invisible

        Bro bro;
        Transform body, armL, armR, legL, legR, eyes, propeller;
        Transform pupilL, pupilR, hat;
        GameObject smile;
        float squash, squashVel, walkPhase, tumble, blinkT = 2f;
        Vector3 lastVel;

        void Awake()
        {
            bro = GetComponentInParent<Bro>();
        }

        void Start()
        {
            if (!body) Build();
            if (bro != null)
            {
                bro.Jumped += () => Kick(0.22f);
                bro.Landed += () => Kick(-0.3f);
                bro.Launched += () => Kick(0.35f);
            }
        }

        public void Kick(float amount) => squashVel += amount * 14f;

        public void Build()
        {
            if (body)
            {
                body.gameObject.SetActive(false);
                Destroy(body.gameObject);
            }
            propeller = pupilL = pupilR = null;
            smile = null;

            Color main = Palette.Outfit[outfit.body % Palette.Outfit.Length];
            Color accent = Palette.Outfit[outfit.accent % Palette.Outfit.Length];
            const float o = 0.0045f;

            body = new GameObject("Body").transform;
            body.SetParent(transform, false);
            body.localPosition = new Vector3(0, 0.3f, 0);

            // Jellybean torso with a belly patch.
            MeshUtil.Part(PrimitiveType.Capsule, body, main, new Vector3(0, 0.42f, 0), new Vector3(0.84f, 0.52f, 0.78f), default, o);
            MeshUtil.Part(PrimitiveType.Sphere, body, Color.Lerp(main, Palette.Paper, 0.55f), new Vector3(0, 0.28f, 0.2f), new Vector3(0.6f, 0.55f, 0.45f), default, 0);
            // Belt in the accent color.
            MeshUtil.Part(PrimitiveType.Cylinder, body, accent, new Vector3(0, 0.12f, 0), new Vector3(0.86f, 0.05f, 0.8f), default, o);

            legL = Limb(new Vector3(-0.2f, 0.18f, 0), main, accent, true);
            legR = Limb(new Vector3(0.2f, 0.18f, 0), main, accent, true);
            armL = Limb(new Vector3(-0.47f, 0.55f, 0), main, accent, false);
            armR = Limb(new Vector3(0.47f, 0.55f, 0), main, accent, false);

            BuildFace();
            BuildHat(accent, main);
            BuildExtra(accent);

            if (firstPerson)
            {
                foreach (var r in GetComponentsInChildren<Renderer>())
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
        }

        Transform Limb(Vector3 at, Color main, Color accent, bool leg)
        {
            var pivot = new GameObject(leg ? "Leg" : "Arm").transform;
            pivot.SetParent(body, false);
            pivot.localPosition = at;
            if (leg)
            {
                MeshUtil.Part(PrimitiveType.Capsule, pivot, main, new Vector3(0, -0.2f, 0), new Vector3(0.2f, 0.2f, 0.2f), default, 0.004f);
                MeshUtil.Part(PrimitiveType.Sphere, pivot, Palette.Ink, new Vector3(0, -0.4f, 0.06f), new Vector3(0.24f, 0.14f, 0.32f), default, 0);
            }
            else
            {
                MeshUtil.Part(PrimitiveType.Capsule, pivot, main, new Vector3(0, -0.14f, 0), new Vector3(0.15f, 0.16f, 0.15f), new Vector3(0, 0, at.x > 0 ? -12 : 12), 0.004f);
                MeshUtil.Part(PrimitiveType.Sphere, pivot, Palette.Paper, new Vector3(at.x > 0 ? 0.05f : -0.05f, -0.32f, 0), Vector3.one * 0.2f, default, 0.004f);
            }
            return pivot;
        }

        void BuildFace()
        {
            eyes = new GameObject("Eyes").transform;
            eyes.SetParent(body, false);
            eyes.localPosition = new Vector3(0, 0.66f, 0.39f);
            switch (outfit.face % Faces.Length)
            {
                case 1: // googly
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var white = MeshUtil.Part(PrimitiveType.Sphere, eyes, Palette.Paper, new Vector3(0.12f * s, 0, 0.02f), Vector3.one * 0.2f, default, 0.004f);
                        var pupil = MeshUtil.Part(PrimitiveType.Sphere, white.transform, Palette.Ink, new Vector3(0, 0, 0.32f), Vector3.one * 0.45f, default, 0).transform;
                        if (s < 0) pupilL = pupil; else pupilR = pupil;
                    }
                    break;
                case 2: case 3: case 4: case 5:
                    BuildGlasses();
                    break;
                default: // happy dots
                    for (int s = -1; s <= 1; s += 2)
                        MeshUtil.Part(PrimitiveType.Capsule, eyes, Palette.Ink, new Vector3(0.11f * s, 0, 0), new Vector3(0.07f, 0.06f, 0.05f), default, 0);
                    break;
            }
            // Smile.
            if (outfit.face != 4)
                smile = MeshUtil.Part(PrimitiveType.Capsule, eyes, Palette.Ink, new Vector3(0, -0.14f, 0.04f), new Vector3(0.05f, 0.07f, 0.03f), new Vector3(0, 0, 90), 0);
        }

        void BuildGlasses()
        {
            bool cinema = outfit.face == 3, spy = outfit.face == 4, disco = outfit.face == 5;
            Color frame = cinema ? Palette.Paper : disco ? Palette.Sun : Palette.Ink;
            MeshUtil.Part(PrimitiveType.Cube, eyes, frame, Vector3.zero, new Vector3(0.68f, 0.05f, 0.05f), default, 0);
            for (int s = -1; s <= 1; s += 2)
            {
                var shape = cinema || disco ? PrimitiveType.Cube : PrimitiveType.Sphere;
                var at = new Vector3(s * 0.16f, 0, 0.02f);
                var scale = new Vector3(0.28f, spy ? 0.24f : 0.19f, 0.08f);
                MeshUtil.Part(shape, eyes, frame, at, scale, default, 0.002f);
                Color lens = cinema ? (s > 0 ? Palette.Accent : Palette.Outfit[1]) : spy ? Palette.Paper : Palette.Ink;
                MeshUtil.Part(shape, eyes, lens, at + Vector3.forward * 0.036f, scale * 0.81f, default, 0);
                if (spy)
                {
                    MeshUtil.Part(PrimitiveType.Sphere, eyes, Palette.Ink, at + Vector3.forward * 0.07f, Vector3.one * 0.08f, default, 0);
                    MeshUtil.Part(PrimitiveType.Sphere, eyes, Palette.Ink, new Vector3(s * 0.104f, -0.145f, 0.083f),
                        new Vector3(0.26f, 0.105f, 0.1f), new Vector3(0, 0, -s * 20), 0);
                }
                else if (disco)
                {
                    for (int i = -1; i <= 1; i++)
                        MeshUtil.Part(PrimitiveType.Cube, eyes, i == 0 ? Palette.Pad : Palette.Accent,
                            at + new Vector3(0, i * 0.044f, 0.076f), new Vector3(0.225f, 0.021f, 0.01f), default, 0);
                }
                else MeshUtil.Part(PrimitiveType.Cube, eyes, Palette.Paper, at + new Vector3(0.04f, 0.015f, 0.076f),
                    new Vector3(0.029f, 0.093f, 0.01f), new Vector3(0, 0, -28), 0);
            }
            if (spy) MeshUtil.Part(PrimitiveType.Sphere, eyes, Palette.Outfit[5], new Vector3(0, -0.06f, 0.14f), Vector3.one * 0.16f, default, 0.002f);
        }

        void BuildHat(Color accent, Color main)
        {
            hat = new GameObject("Hat").transform;
            hat.SetParent(body, false);
            hat.localPosition = new Vector3(0, 0.92f, 0);
            const float o = 0.004f;
            switch (outfit.hat % Hats.Length)
            {
                case 1: // cap
                    MeshUtil.Part(PrimitiveType.Sphere, hat, accent, new Vector3(0, -0.02f, 0), new Vector3(0.66f, 0.3f, 0.66f), default, o);
                    MeshUtil.Part(PrimitiveType.Cylinder, hat, accent, new Vector3(0, -0.06f, 0.3f), new Vector3(0.42f, 0.02f, 0.36f), default, o);
                    break;
                case 2: // top hat
                    MeshUtil.Part(PrimitiveType.Cylinder, hat, Palette.Ink, new Vector3(0, 0.22f, 0), new Vector3(0.42f, 0.24f, 0.42f), default, o);
                    MeshUtil.Part(PrimitiveType.Cylinder, hat, Palette.Ink, new Vector3(0, -0.01f, 0), new Vector3(0.7f, 0.02f, 0.7f), default, o);
                    MeshUtil.Part(PrimitiveType.Cylinder, hat, accent, new Vector3(0, 0.06f, 0), new Vector3(0.43f, 0.04f, 0.43f), default, 0);
                    break;
                case 3: // crown
                    MeshUtil.Part(PrimitiveType.Cylinder, hat, Palette.Sun, new Vector3(0, 0.05f, 0), new Vector3(0.46f, 0.08f, 0.46f), default, o);
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * Mathf.PI * 2f / 5f;
                        var spike = MeshUtil.ConeObject(hat, MaterialCache.Toon(Palette.Sun, o));
                        spike.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.19f, 0.2f, Mathf.Sin(a) * 0.19f);
                        spike.transform.localScale = new Vector3(0.12f, 0.18f, 0.12f);
                    }
                    break;
                case 4: // traffic cone
                    var cone = MeshUtil.ConeObject(hat, MaterialCache.Toon(Palette.Outfit[5], o));
                    cone.transform.localPosition = new Vector3(0, 0.26f, 0);
                    cone.transform.localScale = new Vector3(0.5f, 0.62f, 0.5f);
                    MeshUtil.Part(PrimitiveType.Cylinder, hat, Palette.Paper, new Vector3(0, 0.3f, 0), new Vector3(0.3f, 0.04f, 0.3f), default, 0);
                    MeshUtil.Part(PrimitiveType.Cube, hat, Palette.Outfit[5], new Vector3(0, -0.02f, 0), new Vector3(0.62f, 0.05f, 0.62f), default, o);
                    break;
                case 5: // party hat
                    var party = MeshUtil.ConeObject(hat, MaterialCache.Toon(accent, o));
                    party.transform.localPosition = new Vector3(0, 0.22f, 0);
                    party.transform.localScale = new Vector3(0.36f, 0.5f, 0.36f);
                    party.transform.localEulerAngles = new Vector3(0, 0, -10);
                    MeshUtil.Part(PrimitiveType.Sphere, hat, Palette.Sun, new Vector3(-0.08f, 0.48f, 0), Vector3.one * 0.12f, default, o);
                    break;
                case 6: // propeller beanie
                    MeshUtil.Part(PrimitiveType.Sphere, hat, accent, new Vector3(0, -0.02f, 0), new Vector3(0.64f, 0.3f, 0.64f), default, o);
                    MeshUtil.Part(PrimitiveType.Cylinder, hat, Palette.Ink, new Vector3(0, 0.15f, 0), new Vector3(0.04f, 0.06f, 0.04f), default, 0);
                    propeller = new GameObject("Propeller").transform;
                    propeller.SetParent(hat, false);
                    propeller.localPosition = new Vector3(0, 0.21f, 0);
                    MeshUtil.Part(PrimitiveType.Cube, propeller, Palette.Sun, Vector3.zero, new Vector3(0.6f, 0.02f, 0.09f), default, o);
                    MeshUtil.Part(PrimitiveType.Cube, propeller, Palette.Accent, Vector3.zero, new Vector3(0.09f, 0.021f, 0.6f), default, o);
                    break;
                case 7: // viking
                    MeshUtil.Part(PrimitiveType.Sphere, hat, Color.Lerp(Palette.Paper, Palette.Shadow, 0.3f), new Vector3(0, 0, 0), new Vector3(0.68f, 0.42f, 0.68f), default, o);
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var horn = MeshUtil.ConeObject(hat, MaterialCache.Toon(Palette.Paper, o));
                        horn.transform.localPosition = new Vector3(0.36f * s, 0.14f, 0);
                        horn.transform.localScale = new Vector3(0.13f, 0.34f, 0.13f);
                        horn.transform.localEulerAngles = new Vector3(0, 0, -38f * s);
                    }
                    break;
                case 8: // Pancakes, syrup and butter.
                    for (int i = 0; i < 3; i++)
                    {
                        var at = new Vector3((i % 2) * 0.04f, 0.03f + i * 0.102f, 0);
                        MeshUtil.Part(PrimitiveType.Cylinder, hat, Palette.Crate, at, new Vector3(0.67f, 0.047f, 0.67f), default, 0.002f);
                        MeshUtil.Part(PrimitiveType.Cylinder, hat, Palette.Clay, at + Vector3.up * 0.05f, new Vector3(0.6f, 0.008f, 0.6f), default, 0);
                    }
                    MeshUtil.Part(PrimitiveType.Cube, hat, Palette.Sun, new Vector3(0, 0.33f, 0), new Vector3(0.2f, 0.08f, 0.18f), new Vector3(0, 30, 0), o);
                    break;
                case 9:
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 2f * Mathf.PI / 5f;
                        MeshUtil.Part(PrimitiveType.Sphere, hat, Palette.Paper, new Vector3(Mathf.Cos(a) * 0.2f, 0, Mathf.Sin(a) * 0.2f),
                            new Vector3(0.51f, 0.12f, 0.45f), default, 0.002f);
                    }
                    MeshUtil.Part(PrimitiveType.Sphere, hat, Palette.Sun, new Vector3(0, 0.065f, 0), new Vector3(0.38f, 0.25f, 0.38f), default, o);
                    break;
                case 10:
                    MeshUtil.Part(PrimitiveType.Cylinder, hat, Palette.Paper, new Vector3(0, 0.13f, 0), new Vector3(0.54f, 0.16f, 0.54f), default, o);
                    for (int s = -1; s <= 1; s++)
                        MeshUtil.Part(PrimitiveType.Sphere, hat, Palette.Paper, new Vector3(s * 0.21f, s == 0 ? 0.38f : 0.3f, 0),
                            new Vector3(0.4f, 0.4f, 0.54f), default, 0.002f);
                    break;
            }
        }

        void BuildExtra(Color accent)
        {
            const float o = 0.003f;
            switch (outfit.extra)
            {
                case 1:
                    for (int s = -1; s <= 1; s += 2)
                        MeshUtil.Part(PrimitiveType.Sphere, body, accent, new Vector3(0.12f * s, 0.39f, 0.42f),
                            new Vector3(0.25f, 0.15f, 0.12f), new Vector3(0, 0, s * 22), o);
                    MeshUtil.Part(PrimitiveType.Sphere, body, Palette.Sun, new Vector3(0, 0.39f, 0.48f), Vector3.one * 0.14f, default, o);
                    break;
                case 2:
                    for (int s = -1; s <= 1; s++)
                        MeshUtil.Part(PrimitiveType.Cube, body, accent, new Vector3(0.29f * s, 0.18f, -0.49f),
                            new Vector3(0.36f, 0.89f, 0.05f), new Vector3(23, s * 8, s * 14), 0.002f);
                    MeshUtil.Part(PrimitiveType.Sphere, body, Palette.Sun, new Vector3(0, 0.39f, 0.43f), Vector3.one * 0.17f, default, o);
                    break;
                case 3:
                    MeshUtil.Part(PrimitiveType.Sphere, body, Palette.Sun, new Vector3(0, 0.09f, 0), new Vector3(1.17f, 0.26f, 1.14f), default, o);
                    MeshUtil.Part(PrimitiveType.Sphere, body, Palette.Sun, new Vector3(0, 0.24f, 0.52f), Vector3.one * 0.32f, default, o);
                    MeshUtil.Part(PrimitiveType.Sphere, body, Palette.Outfit[5], new Vector3(0, 0.21f, 0.68f), new Vector3(0.21f, 0.08f, 0.16f), default, o);
                    for (int s = -1; s <= 1; s += 2)
                        MeshUtil.Part(PrimitiveType.Sphere, body, Palette.Ink, new Vector3(s * 0.064f, 0.28f, 0.66f), Vector3.one * 0.046f, default, 0);
                    break;
                case 4:
                    MeshUtil.Part(PrimitiveType.Cylinder, body, accent, new Vector3(0, 0.37f, 0), new Vector3(0.91f, 0.068f, 0.9f), default, o);
                    MeshUtil.Part(PrimitiveType.Cube, body, accent, new Vector3(-0.21f, 0.21f, 0.42f), new Vector3(0.17f, 0.4f, 0.08f), new Vector3(0, 0, -16), o);
                    break;
            }
        }

        // The portrait is a separate actor. The real bro may already be
        // invisible or have respawned while the reaction plays.
        internal Transform BuildPortrait(Outfit look)
        {
            enabled = false;
            outfit = look;
            Build();
            if (smile) smile.SetActive(false);
            eyes.gameObject.SetActive(look.face >= 2);
            return body;
        }

        internal void PosePortrait(float t, float direction)
        {
            float pop = Ease.OutBack(t / .25f);
            float wave = Mathf.Sin(t * 25);
            float stretch = .12f * Mathf.Sin(t * 22 - 1) * Mathf.Exp(-t * 5);
            body.localScale = new Vector3(1 - stretch * .6f, 1 + stretch, 1);
            body.localRotation = Quaternion.Euler(-7 + 6 * pop, direction * (24 - 29 * pop),
                direction * (6 * wave + 8 * pop - 4));
            armL.localRotation = Quaternion.Euler(0, 0, -95 - 43 * pop + wave * 28);
            armR.localRotation = Quaternion.Euler(0, 0, 95 + 43 * pop + wave * 28);
            hat.localPosition = new Vector3(.04f * direction * wave, .92f + .18f * pop, 0);
            hat.localRotation = Quaternion.Euler(0, 0, direction * pop * 18);
            if (propeller) propeller.localRotation = Quaternion.Euler(0, t * 1200, 0);
            // Frames spring up like a visor, revealing the reaction underneath.
            eyes.localPosition = new Vector3(0, .66f + .32f * pop, .62f - .24f * pop);
            eyes.localRotation = Quaternion.Euler(-26 * pop, 0, -direction * 9 * pop);
        }

        void Update()
        {
            if (body == null) return;
            float dt = bro ? Time.deltaTime : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            Vector3 vel = bro ? bro.velocity : Vector3.zero;
            Vector3 localVel = transform.InverseTransformDirection(vel);
            float speedN = Mathf.Clamp01(new Vector2(vel.x, vel.z).magnitude / 9.5f);
            bool grounded = bro == null || bro.Grounded;
            bool stunned = bro != null && bro.Stun > 0;

            // Squash spring.
            squashVel += (-squash * 180f - squashVel * 14f) * dt;
            squash += squashVel * dt;
            if (!grounded) squash = Mathf.Lerp(squash, Mathf.Clamp(vel.y * 0.012f, -0.12f, 0.12f), dt * 6f);
            float sy = 1f + squash;
            float sxz = 1f / Mathf.Sqrt(Mathf.Max(0.5f, sy));

            walkPhase += dt * (grounded ? speedN * 2.6f : 0.6f) * Mathf.PI * 2f;
            float bob = grounded ? Mathf.Abs(Mathf.Sin(walkPhase)) * 0.06f * speedN : 0f;
            float breathe = Mathf.Sin((bro ? Time.time : Time.unscaledTime) * 2.2f) * 0.012f;

            body.localPosition = new Vector3(0, 0.3f + bob + breathe, 0);
            body.localScale = new Vector3(sxz, sy, sxz);

            if (stunned) tumble += dt * 720f;
            else tumble = Mathf.MoveTowardsAngle(tumble, 0f, dt * 900f);
            float lean = Mathf.Clamp(localVel.z * 1.2f, -10f, 10f);
            float bank = Mathf.Clamp(-localVel.x * 1.0f, -8f, 8f) + Mathf.Sin(walkPhase) * 2f * speedN;
            body.localRotation = Quaternion.Euler(lean + tumble, 0, bank + tumble * 0.4f);

            float swing = Mathf.Sin(walkPhase) * 40f * speedN;
            if (!grounded || stunned)
            {
                float flail = Mathf.Sin(Time.time * 22f) * 35f;
                armL.localRotation = Quaternion.Euler(flail, 0, -110f);
                armR.localRotation = Quaternion.Euler(-flail, 0, 110f);
                legL.localRotation = Quaternion.Euler(-25f + flail * 0.5f, 0, -8f);
                legR.localRotation = Quaternion.Euler(-25f - flail * 0.5f, 0, 8f);
            }
            else
            {
                armL.localRotation = Quaternion.Euler(-swing, 0, -8f);
                armR.localRotation = Quaternion.Euler(swing, 0, 8f);
                legL.localRotation = Quaternion.Euler(swing, 0, 0);
                legR.localRotation = Quaternion.Euler(-swing, 0, 0);
            }

            blinkT -= dt;
            float blink = blinkT < 0.1f ? 0.15f : 1f;
            if (blinkT < 0) blinkT = Random.Range(1.5f, 4f);
            if (eyes && outfit.face < 2) eyes.localScale = new Vector3(1, stunned ? 0.4f : blink, 1);

            if (pupilL)
            {
                var jiggle = new Vector3(Mathf.Sin(Time.time * 17f), Mathf.Cos(Time.time * 13f), 0) * 0.15f * (0.3f + speedN + (stunned ? 1f : 0f));
                pupilL.localPosition = new Vector3(0, 0, 0.32f) + jiggle;
                pupilR.localPosition = new Vector3(0, 0, 0.32f) - jiggle;
            }
            if (propeller) propeller.Rotate(0, dt * (360f + speedN * 1400f + (grounded ? 0 : 900f)), 0, Space.Self);
            lastVel = vel;
        }
    }
}
