using System.IO;
using BlastBros;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BlastBros.EditorTools
{
    // Builds the Arena scene from scratch: island, props, bros, cameras, lighting and HUD.
    // Menu: Blast Bros > Rebuild Arena Scene. Safe to run again; it overwrites the scene and materials.
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class ArenaBuilder
    {
        const string Root = "Assets/BlastBros";
        const string MatDir = Root + "/Materials";
        const string ScenePath = Root + "/Scenes/Arena.unity";

        static Shader toon, puff, sky, gravityRing;

        [MenuItem("Blast Bros/Rebuild Arena Scene")]
        public static string Build()
        {
            toon = Shader.Find("BlastBros/Toon");
            puff = Shader.Find("BlastBros/FlatPuff");
            sky = Shader.Find("BlastBros/SkyGradient");
            gravityRing = Shader.Find("BlastBros/GravityRing");
            if (toon == null || puff == null || sky == null || gravityRing == null) throw new System.Exception("Blast Bros shaders not found (check the console for shader errors).");

            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Settings");
            Directory.CreateDirectory(Root + "/Meshes");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Lighting();
            var cone = ConeAsset();
            var arena = new GameObject("Arena").transform;
            BuildIsland(arena, cone);
            var spawns = Spawns();
            var (player, bots) = Bros();
            var titleCam = Cameras(player);
            Systems(player, bots, spawns, titleCam, arena.gameObject);

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            return "Built " + ScenePath;
        }

        // Adds rocket selection actions (number keys and mouse wheel) to the project-wide actions.
        public static string AddRocketActions()
        {
            var asset = InputSystem.actions;
            if (asset == null) return "No project-wide actions asset";
            string path = AssetDatabase.GetAssetPath(asset);
            var copy = InputActionAsset.FromJson(File.ReadAllText(path));
            var map = copy.FindActionMap("Player", true);
            bool changed = false;
            if (map.FindAction("RocketSlot") == null)
            {
                var slot = map.AddAction("RocketSlot", InputActionType.Button);
                for (int i = 1; i <= 7; i++) slot.AddBinding("<Keyboard>/" + i, groups: "Keyboard&Mouse");
                changed = true;
            }
            if (map.FindAction("RocketScroll") == null)
            {
                var scroll = map.AddAction("RocketScroll", InputActionType.Value, expectedControlLayout: "Axis");
                scroll.AddBinding("<Mouse>/scroll/y", groups: "Keyboard&Mouse");
                changed = true;
            }
            if (!changed) return "Rocket actions already present in " + path;
            File.WriteAllText(path, copy.ToJson());
            AssetDatabase.ImportAsset(path);
            return "Added RocketSlot and RocketScroll to " + path;
        }

        // ---------- materials & meshes ----------

        static Material Toon(string name, Color c, float outline = -1)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(toon); AssetDatabase.CreateAsset(m, path); }
            m.shader = toon;
            m.SetColor("_BaseColor", c);
            m.SetColor("_ShadowTint", Palette.ShadowFor(c));
            m.SetColor("_OutlineColor", Palette.Ink);
            m.SetFloat("_OutlineWidth", outline >= 0 ? outline : 0.0045f);
            m.SetFloat("_Checker", 0f);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Tiled(string name, Color side, Color light, Color dark, float outline)
        {
            var mat = Toon(name, side, outline);
            mat.SetFloat("_Checker", 1f);
            mat.SetFloat("_CheckerScale", 1.5f);
            mat.SetColor("_TileLight", light);
            mat.SetColor("_TileDark", dark);
            return mat;
        }

        static Material Puff(string name, Color c, Color rim)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(puff); AssetDatabase.CreateAsset(m, path); }
            m.shader = puff;
            m.SetColor("_BaseColor", c);
            m.SetColor("_RimColor", rim);
            m.SetColor("_OutlineColor", Palette.Ink);
            EditorUtility.SetDirty(m);
            return m;
        }

        static Mesh ConeAsset()
        {
            string path = Root + "/Meshes/Cone.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            var mesh = Object.Instantiate(MeshUtil.Cone);
            mesh.name = "Cone";
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // ---------- lighting & post ----------

        static void Lighting()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = Palette.KeyLight;
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.transform.rotation = Quaternion.Euler(48f, -35f, 0f);
            RenderSettings.sun = sun;

            var skyMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Sky.mat");
            if (skyMat == null) { skyMat = new Material(sky); AssetDatabase.CreateAsset(skyMat, MatDir + "/Sky.mat"); }
            skyMat.shader = sky;
            skyMat.SetColor("_TopColor", Palette.SkyTop);
            skyMat.SetColor("_HorizonColor", Palette.SkyHorizon);
            skyMat.SetColor("_BottomColor", Palette.SkyBottom);
            skyMat.SetColor("_SunColor", Palette.Paper);
            EditorUtility.SetDirty(skyMat);
            RenderSettings.skybox = skyMat;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Palette.AmbientSky;
            RenderSettings.ambientEquatorColor = Palette.AmbientEquator;
            RenderSettings.ambientGroundColor = Palette.AmbientGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.SkyHorizon;
            RenderSettings.fogStartDistance = 80f;
            RenderSettings.fogEndDistance = 280f;

            // Keep the paper and pastel tiles distinct in direct sunlight.
            string profilePath = Root + "/Settings/ArenaVolume.asset";
            AssetDatabase.DeleteAsset(profilePath);
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, profilePath);
            var tone = profile.Add<Tonemapping>(true);
            // No tonemapping: flat cel colors stay exactly the palette's colors.
            tone.mode.Override(TonemappingMode.None);
            var bloom = profile.Add<Bloom>(true);
            bloom.intensity.Override(0.08f);
            bloom.threshold.Override(1.1f);
            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.14f);
            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.saturation.Override(-8f);
            adjust.contrast.Override(-2f);
            foreach (var comp in profile.components) AssetDatabase.AddObjectToAsset(comp, profile);
            EditorUtility.SetDirty(profile);

            var volume = new GameObject("Global Volume").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        // ---------- the island ----------

        static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material mat, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.isStatic = collider;
            return go;
        }

        static GameObject ConeGo(string name, Transform parent, Mesh mesh, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Ball(string name, Transform parent, Vector3 pos, float size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = Vector3.one * size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static void BuildIsland(Transform arena, Mesh cone)
        {
            // Retain the existing material paths so saved scenes keep their references.
            var grass = Tiled("Grass", Palette.FloorSide, Palette.FloorLight, Palette.FloorDark, 0.003f);
            var stone = Tiled("Stone", Palette.PlatformSide, Palette.PlatformLight, Palette.PlatformDark, 0.004f);
            var clay = Toon("Clay", Palette.Clay, 0.003f);
            var crate = Toon("Crate", Palette.Crate, 0.0045f);
            var pad = Toon("Pad", Palette.Pad, 0.004f);
            var accent = Toon("Accent", Palette.Accent, 0.004f);
            var sun = Toon("SunYellow", Palette.Sun, 0.004f);
            var cloud = Puff("Cloud", Palette.Paper, Color.Lerp(Palette.Paper, Palette.SkyTop, 0.35f));

            // Cross-shaped floor, top at y = 0.
            Box("Floor_Main", arena, new Vector3(0, -2, 0), new Vector3(48, 4, 30), grass);
            Box("Floor_ArmNorth", arena, new Vector3(0, -2, 22.5f), new Vector3(9, 4, 15), grass);
            Box("Floor_ArmSouth", arena, new Vector3(0, -2, -22.5f), new Vector3(9, 4, 15), grass);
            ConeGo("Rock_Under", arena, cone, new Vector3(0, -15, 0), new Vector3(46, 22, 32), new Vector3(180, 0, 0), clay);
            ConeGo("Rock_UnderNorth", arena, cone, new Vector3(0, -9, 24), new Vector3(9, 10, 13), new Vector3(180, 0, 0), clay);
            ConeGo("Rock_UnderSouth", arena, cone, new Vector3(0, -9, -24), new Vector3(9, 10, 13), new Vector3(180, 0, 0), clay);

            // Central keep with steps on all four sides and a launch pad on top.
            Box("Keep", arena, new Vector3(0, 1.2f, 0), new Vector3(10, 2.4f, 10), stone);
            Box("Step_N", arena, new Vector3(0, 0.6f, 6.5f), new Vector3(4, 1.2f, 3), stone);
            Box("Step_S", arena, new Vector3(0, 0.6f, -6.5f), new Vector3(4, 1.2f, 3), stone);
            Box("Step_E", arena, new Vector3(6.5f, 0.6f, 0), new Vector3(3, 1.2f, 4), stone);
            Box("Step_W", arena, new Vector3(-6.5f, 0.6f, 0), new Vector3(3, 1.2f, 4), stone);
            JumpPadGo(arena, new Vector3(0, 2.42f, 0), new Vector3(0, 23, 0), pad);

            // Towers at the east and west ends.
            foreach (int s in new[] { -1, 1 })
            {
                Box("Tower", arena, new Vector3(21 * s, 3, 0), new Vector3(4, 6, 4), stone);
                Box("TowerCap", arena, new Vector3(21 * s, 6.15f, 0), new Vector3(4.6f, 0.3f, 4.6f), accent);
            }

            // Floating corner platforms, reached by the corner jump pads.
            foreach (int sx in new[] { -1, 1 })
            foreach (int sz in new[] { -1, 1 })
            {
                Box("FloatPlatform", arena, new Vector3(18 * sx, 5.5f, 18 * sz), new Vector3(6, 1, 6), stone);
                ConeGo("FloatRock", arena, cone, new Vector3(18 * sx, 2.5f, 18 * sz), new Vector3(5, 5, 5), new Vector3(180, 0, 0), clay);
                JumpPadGo(arena, new Vector3(11 * sx, 0.02f, 11 * sz), new Vector3(6 * sx, 18, 6 * sz), pad);
            }

            // Crates for cover and rocket-jump practice.
            Vector3[] crates = { new Vector3(8, 0.8f, -9), new Vector3(-9, 0.8f, 8), new Vector3(14, 0.8f, 7), new Vector3(-15, 0.8f, -6), new Vector3(3, 0.8f, 11), new Vector3(-3.5f, 0.8f, -12) };
            foreach (var c in crates)
            {
                var box = Box("Crate", arena, c, Vector3.one * 1.6f, crate);
                box.transform.localEulerAngles = new Vector3(0, Random.Range(-20f, 20f), 0);
            }
            Box("Crate", arena, new Vector3(14, 2.4f, 7), Vector3.one * 1.6f, crate);

            // Beach balls.
            var bouncy = new PhysicsMaterial("Bouncy") { bounciness = 0.8f, dynamicFriction = 0.3f, staticFriction = 0.3f, bounceCombine = PhysicsMaterialCombine.Maximum };
            AssetDatabase.CreateAsset(bouncy, Root + "/Settings/Bouncy.physicMaterial");
            var ballMat = Toon("BeachBall", Palette.Paper, 0.005f);
            Vector3[] balls = { new Vector3(6, 2, 4), new Vector3(-7, 2, -4), new Vector3(16, 2, -10), new Vector3(-16, 2, 10), new Vector3(0, 2, 20), new Vector3(0, 2, -20) };
            for (int i = 0; i < balls.Length; i++)
            {
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ball.name = "BeachBall";
                ball.transform.SetParent(arena, false);
                ball.transform.localPosition = balls[i];
                ball.transform.localScale = Vector3.one * 1.3f;
                ball.GetComponent<Renderer>().sharedMaterial = ballMat;
                ball.GetComponent<Collider>().sharedMaterial = bouncy;
                var band = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(band.GetComponent<Collider>());
                band.transform.SetParent(ball.transform, false);
                band.transform.localScale = new Vector3(1.02f, 0.18f, 1.02f);
                band.GetComponent<Renderer>().sharedMaterial = Toon("BallBand" + i % 3, Palette.Outfit[(i * 3) % Palette.Outfit.Length], 0f);
                var rb = ball.AddComponent<Rigidbody>();
                rb.mass = 0.3f;
                rb.linearDamping = 0.15f;
                rb.angularDamping = 0.3f;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                ball.AddComponent<BeachBall>();
            }

            // Sky dressing: clouds and far-off islands (no colliders).
            var sky = new GameObject("Sky").transform;
            for (int i = 0; i < 14; i++)
            {
                float a = i / 14f * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                float r = Random.Range(55f, 95f);
                var c = new GameObject("Cloud").transform;
                c.SetParent(sky, false);
                c.position = new Vector3(Mathf.Cos(a) * r, Random.Range(-6f, 24f), Mathf.Sin(a) * r);
                int puffs = Random.Range(3, 6);
                for (int p = 0; p < puffs; p++)
                    Ball("Puff", c, new Vector3(p * 2.6f - puffs * 1.3f, Random.Range(-0.5f, 0.8f), Random.Range(-1f, 1f)), Random.Range(3f, 5.5f), cloud);
                var drift = c.gameObject.AddComponent<Drift>();
                drift.bob = Random.Range(0.3f, 0.9f);
                drift.speed = Random.Range(0.15f, 0.35f);
            }
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f + 0.4f;
                var isl = new GameObject("FarIsland").transform;
                isl.SetParent(sky, false);
                isl.position = new Vector3(Mathf.Cos(a) * 150f, Random.Range(-25f, 5f), Mathf.Sin(a) * 150f);
                float w = Random.Range(10f, 20f);
                var top = Box("Top", isl, Vector3.zero, new Vector3(w, 2, w * 0.7f), grass, false);
                top.isStatic = false;
                ConeGo("Rock", isl, cone, new Vector3(0, -w * 0.4f - 1, 0), new Vector3(w, w * 0.8f, w * 0.7f), new Vector3(180, 0, 0), clay);
                isl.gameObject.AddComponent<Drift>().bob = 1.2f;
            }
        }

        static void JumpPadGo(Transform parent, Vector3 pos, Vector3 launch, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = "JumpPad";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = new Vector3(2.8f, 0.06f, 2.8f);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var jp = go.AddComponent<JumpPad>();
            jp.launchVelocity = launch;
            jp.radius = 1.4f;
        }

        static Transform[] Spawns()
        {
            var root = new GameObject("SpawnPoints").transform;
            Vector3[] pts =
            {
                new Vector3(16, 0.1f, 9), new Vector3(-16, 0.1f, 9), new Vector3(16, 0.1f, -9), new Vector3(-16, 0.1f, -9),
                new Vector3(7, 0.1f, 12), new Vector3(-7, 0.1f, -12), new Vector3(0, 0.1f, 24), new Vector3(0, 0.1f, -24),
                new Vector3(0, 2.5f, 3), new Vector3(20, 0.1f, 3),
            };
            var result = new Transform[pts.Length];
            for (int i = 0; i < pts.Length; i++)
            {
                var t = new GameObject("Spawn" + i).transform;
                t.SetParent(root, false);
                t.position = pts[i];
                result[i] = t;
            }
            return result;
        }

        // ---------- bros ----------

        static Bro MakeBro(string name, Vector3 pos, Outfit outfit, bool player)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.4f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.45f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;
            cc.minMoveDistance = 0f;

            var bro = go.AddComponent<Bro>();
            bro.displayName = name;
            bro.isPlayer = player;

            var head = new GameObject("Head").transform;
            head.SetParent(go.transform, false);
            head.localPosition = new Vector3(0, 1.55f, 0);
            bro.head = head;

            var modelGo = new GameObject("Model");
            modelGo.transform.SetParent(go.transform, false);
            modelGo.transform.localScale = Vector3.one * 1.25f;
            var model = modelGo.AddComponent<BroModel>();
            model.outfit = outfit;
            model.firstPerson = player;
            bro.model = model;
            return bro;
        }

        static (Bro, Bro[]) Bros()
        {
            var player = MakeBro("You", new Vector3(16, 0.1f, 9), new Outfit { body = 1, accent = 2, hat = 6, face = 1 }, true);
            var brain = player.gameObject.AddComponent<PlayerBrain>();

            // Launcher held in front of the camera.
            var vm = new GameObject("ViewModel").transform;
            vm.SetParent(player.head, false);
            vm.localPosition = new Vector3(0.24f, -0.22f, 0.5f);
            vm.localScale = Vector3.one * 0.6f;
            var tubeMat = Toon("Launcher", Palette.Accent, 0.0035f);
            var inkMat = Toon("LauncherInk", Palette.Ink, 0f);
            var sunMat = Toon("LauncherBand", Palette.Sun, 0.0035f);
            Part(vm, PrimitiveType.Cylinder, tubeMat, new Vector3(0, 0, 0.1f), new Vector3(0.17f, 0.36f, 0.17f), new Vector3(90, 0, 0));
            Part(vm, PrimitiveType.Cylinder, inkMat, new Vector3(0, 0, 0.46f), new Vector3(0.2f, 0.03f, 0.2f), new Vector3(90, 0, 0));
            Part(vm, PrimitiveType.Cylinder, sunMat, new Vector3(0, 0, -0.05f), new Vector3(0.19f, 0.04f, 0.19f), new Vector3(90, 0, 0));
            Part(vm, PrimitiveType.Cube, inkMat, new Vector3(0, -0.13f, -0.05f), new Vector3(0.06f, 0.16f, 0.08f), new Vector3(15, 0, 0));
            foreach (var r in vm.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            brain.viewModel = vm;

            string[] names = { "Chonk", "Noodle", "Bubbles", "Pickles", "Waffles" };
            float[] skills = { 0.35f, 0.5f, 0.45f, 0.6f, 0.4f };
            var bots = new Bro[names.Length];
            var rng = new System.Random(42);
            for (int i = 0; i < names.Length; i++)
            {
                int body = (i * 3 + 2) % Palette.Outfit.Length;
                var outfit = new Outfit { body = body, accent = (body + 4) % Palette.Outfit.Length, hat = (i + 1) % BroModel.Hats.Length, face = i % BroModel.Faces.Length };
                var b = MakeBro(names[i], new Vector3(rng.Next(-15, 15), 0.1f, rng.Next(-10, 10)), outfit, false);
                var ai = b.gameObject.AddComponent<BotBrain>();
                ai.skill = skills[i];
                bots[i] = b;
            }
            return (player, bots);
        }

        static void Part(Transform parent, PrimitiveType type, Material mat, Vector3 pos, Vector3 scale, Vector3 euler)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = mat;
        }

        // ---------- cameras ----------

        static CinemachineCamera Cameras(Bro player)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 600f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.AddComponent<AudioListener>();
            camGo.AddComponent<CinemachineBrain>();

            var fps = new GameObject("PlayerCam").AddComponent<CinemachineCamera>();
            fps.Follow = player.head;
            var lens = fps.Lens;
            lens.FieldOfView = 78f;
            lens.NearClipPlane = 0.05f;
            lens.FarClipPlane = 600f;
            fps.Lens = lens;
            fps.Priority = 10;
            fps.gameObject.AddComponent<CinemachineHardLockToTarget>();
            fps.gameObject.AddComponent<CinemachineRotateWithFollowTarget>();
            fps.gameObject.AddComponent<CinemachineImpulseListener>();

            var title = new GameObject("TitleCam").AddComponent<CinemachineCamera>();
            var tlens = title.Lens;
            tlens.FieldOfView = 50f;
            tlens.FarClipPlane = 600f;
            title.Lens = tlens;
            title.Priority = 20;
            title.gameObject.AddComponent<TitleOrbit>();
            title.gameObject.AddComponent<CinemachineImpulseListener>();
            title.transform.position = new Vector3(20, 16, 30);
            title.transform.LookAt(Vector3.up * 3f);
            return title;
        }

        // ---------- game systems & UI ----------

        static void Systems(Bro player, Bro[] bots, Transform[] spawns, CinemachineCamera titleCam, GameObject arena)
        {
            var gameGo = new GameObject("Game");
            var loop = gameGo.AddComponent<GameLoop>();
            loop.player = player;
            loop.originalArena = arena;
            loop.bots.AddRange(bots);
            loop.spawnPoints = spawns;
            loop.titleCamera = titleCam;
            loop.toonShader = toon;
            loop.puffShader = puff;
            loop.gravityRingShader = gravityRing;

            var fxGo = new GameObject("Fx");
            var fx = fxGo.AddComponent<Fx>();
            var impulse = fxGo.AddComponent<CinemachineImpulseSource>();
            fx.impulse = impulse;

            new GameObject("Sfx").AddComponent<Sfx>();

            var hudGo = new GameObject("HUD", typeof(RectTransform));
            var hud = hudGo.AddComponent<Hud>();
            hud.displayTypeface = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Fonts/LilitaOne-Regular.ttf");
            hud.labelTypeface = AssetDatabase.LoadAssetAtPath<Font>(Root + "/Fonts/Nunito-ExtraBold.ttf");

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }
    }
}
