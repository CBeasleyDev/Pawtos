using System.Collections.Generic;
using UnityEngine;

namespace Pawtos
{
    /// <summary>
    /// Entry point. Drop this on an empty GameObject in a scene (the PawtosIsland scene already has it) and press Play:
    /// it builds the island, the cat, the camera, the HUD, and runs the story intro and objectives.
    /// </summary>
    public class PawtosGame : MonoBehaviour
    {
        public const float SeaLevel = 8f;
        public static PawtosGame Instance { get; private set; }

        [Header("Your cat")]
        public Color furColor = new Color(.93f, .55f, .22f);
        public Color stripeColor = new Color(.68f, .32f, .1f);
        public Color accentColor = new Color(.98f, .94f, .86f);
        public Color eyeColor = new Color(.55f, .85f, .25f);

        [Header("Options")]
        public bool playIntro = true;
        public float mouseSensitivity = 2.2f;

        public CatController Cat { get; private set; }
        public CatCamera CatCam { get; private set; }
        public PawtosHUD Hud { get; private set; }
        public IslandLayout Layout { get; private set; }
        public List<EvilEyeCoin> Coins { get; } = new List<EvilEyeCoin>();

        enum Stage { Intro, FindFishermen, FindWindmill, Explore }
        Stage stage = Stage.Intro;
        int coinsCollected, coinsTotal;
        bool toldWater, toldClimb, allCoinsAnnounced;
        int fishermanTalks;
        AudioSource sfx, ambience;
        AudioClip coinClip, meowClip, jumpClip, swatClip, splashClip, clinkClip;

        public Vector3? ObjectiveTarget
        {
            get
            {
                switch (stage)
                {
                    case Stage.FindFishermen: return Layout.fishermen.Count > 0 ? Layout.fishermen[0].transform.position : (Vector3?)null;
                    case Stage.FindWindmill: return Layout.clue ? Layout.clue.transform.position : (Vector3?)null;
                    default: return null;
                }
            }
        }

        void Awake()
        {
            Instance = this;
            SetupLighting();
            Layout = IslandBuilder.Build();
            SpawnCoins();
            SpawnCat();
            SetupAudio();

            var hudGO = new GameObject("HUD");
            hudGO.transform.SetParent(transform, false);
            Hud = hudGO.AddComponent<PawtosHUD>();
            Hud.Build(this);
            Hud.SetCoins(0, coinsTotal, false);
            Hud.SetViewMode(false);
        }

        void Start()
        {
            if (playIntro)
            {
                SetInput(false);
                Hud.SetObjective("...");
                StartCoroutine(Hud.PlayIntro(new[]
                {
                    "<size=60><b><color=#FFD15A>PAWTOS</color></b></size>\n<size=26>A tale of the Aegean</size>",
                    "One sunny morning on a little Greek island, you and your kitten went looking for breakfast down at the harbor.",
                    "The smell of fresh sardines led you both aboard a fishing boat...",
                    "But the fishermen spotted you! With shouts and a broom they chased you overboard —\nand in the chaos, <color=#FFD15A>your kitten vanished.</color>",
                    "Now you're alone on the island.\n\n<color=#FFD15A>Find your kitten.</color>\nCollect the <color=#7FC4FF>evil eye coins</color> — they keep bad luck away."
                }, BeginPlay));
            }
            else BeginPlay();
        }

        void BeginPlay()
        {
            SetInput(true);
            LockCursor(true);
            stage = Stage.FindFishermen;
            Hud.SetObjective("Confront the fishermen on the harbor pier");
            Hud.ShowMessage("", "You wash up on the beach, soaked and furious. Those fishermen are still on the pier...", 5f);
        }

        // ------------------------------------------------------------------ setup

        void SetupLighting()
        {
            Light sun = FindObjectOfType<Light>();
            if (!sun) sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, .93f, .8f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .8f;
            sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
            RenderSettings.sun = sun;

            Shader skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader)
            {
                var sky = new Material(skyShader);
                sky.SetColor("_SkyTint", new Color(.45f, .62f, .9f));
                sky.SetColor("_GroundColor", new Color(.35f, .5f, .6f));
                sky.SetFloat("_AtmosphereThickness", .85f);
                sky.SetFloat("_Exposure", 1.25f);
                sky.SetFloat("_SunSize", .045f);
                RenderSettings.skybox = sky;
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .74f, .9f);
            RenderSettings.ambientEquatorColor = new Color(.62f, .64f, .6f);
            RenderSettings.ambientGroundColor = new Color(.38f, .34f, .28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.68f, .8f, .9f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 420f;
            QualitySettings.shadowDistance = 80f;
        }

        void SpawnCoins()
        {
            var root = new GameObject("Evil Eye Coins").transform;
            foreach (Vector3 spot in Layout.coinSpots)
                Coins.Add(EvilEyeCoin.Spawn(this, root, spot));
            coinsTotal = Coins.Count;
        }

        void SpawnCat()
        {
            var catGO = new GameObject("Player Cat");
            catGO.layer = 2; // Ignore Raycast: keeps the cat out of its own ground/ledge/camera probes
            catGO.transform.SetPositionAndRotation(Layout.spawn, Quaternion.Euler(0, Layout.spawnYaw, 0));
            catGO.AddComponent<CharacterController>();
            Cat = catGO.AddComponent<CatController>();
            Cat.waterLevel = SeaLevel;
            Cat.game = this;
            Cat.model = CatModel.Build(catGO.transform, furColor, stripeColor, accentColor, eyeColor);
            Cat.SetSpawn(Layout.spawn);

            Camera cam = Camera.main;
            if (!cam)
            {
                var camGO = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGO.AddComponent<Camera>();
                camGO.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.Skybox;
            CatCam = cam.gameObject.GetComponent<CatCamera>();
            if (!CatCam) CatCam = cam.gameObject.AddComponent<CatCamera>();
            CatCam.cat = Cat;
            CatCam.sensitivity = mouseSensitivity;
            CatCam.SnapBehind(Layout.spawnYaw);
            Cat.cam = CatCam;
        }

        void SetupAudio()
        {
            sfx = gameObject.AddComponent<AudioSource>();
            sfx.playOnAwake = false;
            ambience = gameObject.AddComponent<AudioSource>();
            ambience.clip = Proc.Waves();
            ambience.loop = true;
            ambience.volume = .18f;
            ambience.Play();
            coinClip = Proc.CoinChime();
            meowClip = Proc.Meow();
            jumpClip = Proc.Blip("Jump", 300f, 520f, .12f, .12f);
            swatClip = Proc.Noise("Swat", .12f, 30f, .3f, 3);
            splashClip = Proc.Noise("Splash", .6f, 6f, .45f, 4);
            clinkClip = Proc.Blip("Clink", 2200f, 1800f, .15f, .15f);
        }

        // ------------------------------------------------------------------ input / per frame

        void SetInput(bool on)
        {
            if (Cat) Cat.inputEnabled = on;
            if (CatCam) CatCam.inputEnabled = on;
        }

        void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        void Update()
        {
            if (stage == Stage.Intro) return;

            if (Input.GetKeyDown(KeyCode.Escape)) LockCursor(false);
            else if (Cursor.lockState != CursorLockMode.Locked && Input.GetMouseButtonDown(0) && !Hud.BigMapOpen) LockCursor(true);

            if (Input.GetKeyDown(KeyCode.V))
            {
                CatCam.SetFirstPerson(!CatCam.FirstPerson);
                Hud.SetViewMode(CatCam.FirstPerson);
            }
            if (Input.GetKeyDown(KeyCode.M)) Hud.ToggleBigMap();
            if (Input.GetKeyDown(KeyCode.H)) Hud.ToggleHelp();
            if (Input.GetKeyDown(KeyCode.R) && Input.GetKey(KeyCode.LeftShift)) Cat.Respawn();

            // Nearest interactable gets a prompt.
            Interactable best = null;
            float bestD = float.MaxValue;
            Vector3 p = Cat.transform.position;
            foreach (Interactable it in FindInteractables())
            {
                if (!it || !it.isActiveAndEnabled || !it.Available) continue;
                float d = Vector3.Distance(p, it.transform.position);
                if (d < it.radius && d < bestD) { best = it; bestD = d; }
            }
            Hud.SetPrompt(best ? best.Prompt : null);
            if (best && Input.GetKeyDown(KeyCode.E) && Cat.inputEnabled) best.Interact(this);
        }

        readonly List<Interactable> interactables = new List<Interactable>();
        float interactableRefresh;
        List<Interactable> FindInteractables()
        {
            if (Time.time > interactableRefresh)
            {
                interactables.Clear();
                interactables.AddRange(FindObjectsOfType<Interactable>());
                interactableRefresh = Time.time + 1f;
            }
            return interactables;
        }

        // ------------------------------------------------------------------ events

        public void OnCoinCollected(EvilEyeCoin coin)
        {
            Coins.Remove(coin);
            coinsCollected++;
            Hud.SetCoins(coinsCollected, coinsTotal, true);
            sfx.pitch = 1f + Mathf.Min(coinsCollected % 8, 7) * .03f;
            sfx.PlayOneShot(coinClip, .7f);
            if (coinsCollected == 1)
                Hud.ShowMessage("", "An evil eye coin! The mati wards off bad luck. Collect them all — check rooftops, trees and the paths.", 5f);
            if (coinsCollected == coinsTotal && !allCoinsAnnounced)
            {
                allCoinsAnnounced = true;
                Hud.ShowMessage("", "Every evil eye coin on the island! Bad luck doesn't stand a chance against you now.", 7f);
            }
        }

        public void TalkToFisherman(Fisherman f)
        {
            fishermanTalks++;
            bool isYiorgos = Layout.fishermen.Count > 0 && f == Layout.fishermen[0];
            if (!isYiorgos)
            {
                string[] nikos =
                {
                    "Ftou, ftou, ftou! A cat on my pier is bad luck! Talk to Yiorgos, not me.",
                    "Don't look at me with those big eyes. I only swung the broom a little.",
                    "If you want to be useful, catch the seagulls stealing our fish."
                };
                f.Grumble(this, nikos[fishermanTalks % nikos.Length]);
                return;
            }

            switch (stage)
            {
                case Stage.FindFishermen:
                    Hud.ShowMessage(f.fishermanName,
                        "You again! You and that little furball were in my sardines! ...Fine, fine. Don't give me that look. " +
                        "The little one leapt ashore and ran up the hill — toward the old windmill. Now shoo!", 9f);
                    stage = Stage.FindWindmill;
                    Hud.SetObjective("Follow the dirt path up the hill to the old windmill");
                    break;
                case Stage.FindWindmill:
                    Hud.ShowMessage(f.fishermanName, "The windmill is up the hill — follow the dirt path. And stay out of my boat!", 4f);
                    break;
                default:
                    Hud.ShowMessage(f.fishermanName, "Found something, did you? Bah. Someone sailed off this morning without a word... Good luck, cat.", 5f);
                    break;
            }
        }

        public void OnKittenClueFound()
        {
            stage = Stage.Explore;
            PlayMeow(.85f);
            Hud.ShowMessage("Your kitten's collar",
                "A tiny blue collar with a silver bell — it's your kitten's! Little pawprints lead to the far shore and vanish, " +
                "as if someone carried your kitten away by boat. Whoever took it won't give it up without a fight...", 10f);
            Hud.SetObjective("End of prototype chapter — explore and collect every evil eye coin!");
        }

        public void OnMeow(Vector3 at)
        {
            PlayMeow(1f);
            foreach (var gull in Layout.seagulls)
                if (gull && Vector3.Distance(at, gull.transform.position) < 25f) gull.Scatter();
            foreach (var f in Layout.fishermen)
                if (f && Vector3.Distance(at, f.transform.position) < 6f) f.Grumble(this, "Psst! Go on, shoo! No more sardines for you!");
            foreach (var c in Layout.islandCats)
                if (c && Vector3.Distance(at, c.transform.position) < 6f && c.model) c.model.MeowAnim();
        }

        public void OnEnterWater()
        {
            sfx.PlayOneShot(splashClip, .8f);
            if (!toldWater)
            {
                toldWater = true;
                Hud.ShowMessage("", "Ugh, water! Cats hate this. Paddle to shore — press Space at a ledge to scramble out.", 5f);
            }
        }

        public void OnFirstClimb()
        {
            if (toldClimb) return;
            toldClimb = true;
            Hud.ShowMessage("", "Claws in! W / S to climb, A / D to circle the trunk, Space to leap off. Climb to the top to reach the branches.", 5f);
        }

        public void OnPropKnocked(KnockableProp prop)
        {
            sfx.PlayOneShot(clinkClip, .6f);
        }

        public void PlayMeow(float pitch)
        {
            sfx.pitch = pitch * Random.Range(.95f, 1.06f);
            sfx.PlayOneShot(meowClip, .8f);
        }

        public void PlayJump(float strength)
        {
            sfx.pitch = 1f + strength * .3f;
            sfx.PlayOneShot(jumpClip, .5f);
        }

        public void PlaySwat()
        {
            sfx.pitch = Random.Range(.9f, 1.15f);
            sfx.PlayOneShot(swatClip, .6f);
        }
    }
}
