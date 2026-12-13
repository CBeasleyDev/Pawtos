using System.Collections.Generic;
using UnityEngine;

namespace Pawtos
{
    /// <summary>Everything the game needs to know about the island once it's built.</summary>
    public class IslandLayout
    {
        public Terrain terrain;
        public Vector3 spawn;
        public float spawnYaw;
        public readonly List<Vector3> coinSpots = new List<Vector3>();
        public readonly List<Fisherman> fishermen = new List<Fisherman>();
        public readonly List<Seagull> seagulls = new List<Seagull>();
        public readonly List<IslandCat> islandCats = new List<IslandCat>();
        public Vector3 harbor, windmill, village;
        public KittenClue clue;
        public float mapExtent = 150f;
    }

    /// <summary>
    /// Builds a small Cycladic-style Greek island at runtime: sculpted terrain with painted beaches, meadows,
    /// rocks and dirt paths; a whitewashed village with blue domes; a harbor with the fishermen's caïque;
    /// a taverna; a windmill on the hill; climbable olive and pine trees; and evil eye coin spots.
    /// </summary>
    public static class IslandBuilder
    {
        public const float TerrainSize = 400f, TerrainHeight = 60f;
        static float Sea => PawtosGame.SeaLevel;

        static readonly Vector2 VillageCenter = new Vector2(-15f, -62f);
        const float VillageRadius = 30f;
        static float VillageY => Sea + 3.2f;
        static readonly Vector2 Peak = new Vector2(35f, 45f);
        static readonly Vector2 Ridge = new Vector2(-62f, 28f);
        static readonly Vector2 ChurchSpot = new Vector2(-29f, -50f);
        static readonly Vector2 TavernaSpot = new Vector2(-31f, -84f);

        static Vector2[][] paths;
        static System.Random rng;
        static Terrain terrain;
        static Transform staticRoot, dynamicRoot;
        static IslandLayout layout;

        // Shared materials
        static Material whitewash, whitewash2, blueDoor, blueDome, stone, wood, darkWood, terracotta, leaves, oliveLeaves,
            pineLeaves, cypressLeaves, bark, rock, rope, red, bougainvillea, linen, umbrella;

        // ------------------------------------------------------------------ public entry

        public static IslandLayout Build()
        {
            rng = new System.Random(1821);
            layout = new IslandLayout();
            staticRoot = new GameObject("Island (static)").transform;
            dynamicRoot = new GameObject("Island (dynamic)").transform;
            CreateMaterials();

            paths = new[]
            {
                new[] { VillageCenter + new Vector2(0, 6), new Vector2(-8, -35), new Vector2(5, -12), new Vector2(20, 8), new Vector2(30, 28), Peak + new Vector2(0, -6) },
                new[] { new Vector2(-8, -35), new Vector2(-35, -10), new Vector2(-52, 12), Ridge + new Vector2(4, -4) },
                new[] { VillageCenter, new Vector2(VillageCenter.x, -125f) },
            };

            BuildTerrain();
            BuildSea();
            BuildHarbor();
            BuildVillage();
            BuildChurch();
            BuildWindmill();
            BuildChapel();
            BuildTrees();
            BuildRocksAndWalls();
            BuildCoinTrails();
            BuildWildlife();

            // Static batching drastically cuts draw calls for the hundreds of primitives.
            StaticBatchingUtility.Combine(staticRoot.gameObject);
            return layout;
        }

        // ------------------------------------------------------------------ height field

        static float Fbm(float x, float z, int octaves)
        {
            float sum = 0, amp = .5f, freq = 1f;
            for (int i = 0; i < octaves; i++) { sum += Mathf.PerlinNoise(x * freq + 31.7f * i, z * freq - 11.3f * i) * amp; amp *= .5f; freq *= 2.03f; }
            return sum;
        }

        static float Gauss(float x, float z, Vector2 c, float sigma) =>
            Mathf.Exp(-((x - c.x) * (x - c.x) + (z - c.y) * (z - c.y)) / (2f * sigma * sigma));

        public static float CoastRadius(float angle) =>
            122f + 16f * Mathf.Sin(2f * angle + .7f) + 9f * Mathf.Sin(5f * angle + 2.1f) +
            22f * (Mathf.PerlinNoise(Mathf.Cos(angle) * 1.3f + 5f, Mathf.Sin(angle) * 1.3f + 5f) - .5f);

        /// <summary>Analytic island height in world units.</summary>
        public static float Height(float x, float z)
        {
            float r = Mathf.Sqrt(x * x + z * z);
            float t = r / CoastRadius(Mathf.Atan2(z, x));
            float land = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.8f, 1.07f, t));
            float inland = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.5f, .93f, t));
            float h = Mathf.Lerp(1.5f, Sea + 1.3f, land);
            float hills = Fbm(x * .011f + 50f, z * .011f + 50f, 4) * 16f - 4f;
            float mountain = 25f * Gauss(x, z, Peak, 38f) + 11f * Gauss(x, z, Ridge, 24f);
            h += (Mathf.Max(0f, hills) + mountain) * inland;
            h += (Fbm(x * .08f, z * .08f, 2) - .5f) * .8f * land; // small bumps

            // Flatten the village terrace and the windmill hilltop.
            float dv = Vector2.Distance(new Vector2(x, z), VillageCenter);
            h = Mathf.Lerp(h, VillageY, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(VillageRadius * .65f, VillageRadius, dv)));
            float dp = Vector2.Distance(new Vector2(x, z), Peak);
            float peakY = Sea + 1.3f + 25f + 4f;
            if (dp < 14f) h = Mathf.Lerp(h, Mathf.Min(h, peakY), 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(6f, 14f, dp)));
            // Terrace for the harbor taverna.
            float dTav = Vector2.Distance(new Vector2(x, z), TavernaSpot);
            h = Mathf.Lerp(h, Sea + 2.6f, 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(6f, 9f, dTav)));
            return h;
        }

        static float Ground(Vector3 p) => terrain.SampleHeight(p) + terrain.transform.position.y;
        static Vector3 OnGround(float x, float z, float lift = 0f) { var p = new Vector3(x, 0, z); p.y = Ground(p) + lift; return p; }

        static float PathDistance(Vector2 p)
        {
            float best = float.MaxValue;
            foreach (var path in paths)
                for (int i = 0; i < path.Length - 1; i++)
                {
                    Vector2 a = path[i], b = path[i + 1], ab = b - a;
                    float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    best = Mathf.Min(best, Vector2.Distance(p, a + ab * k));
                }
            return best;
        }

        // ------------------------------------------------------------------ terrain

        static void BuildTerrain()
        {
            var td = new TerrainData { heightmapResolution = 513 };
            td.size = new Vector3(TerrainSize, TerrainHeight, TerrainSize);
            int res = td.heightmapResolution;
            var heights = new float[res, res];
            float origin = -TerrainSize * .5f;
            for (int zi = 0; zi < res; zi++)
            for (int xi = 0; xi < res; xi++)
            {
                float x = origin + xi / (float)(res - 1) * TerrainSize;
                float z = origin + zi / (float)(res - 1) * TerrainSize;
                heights[zi, xi] = Mathf.Clamp01(Height(x, z) / TerrainHeight);
            }
            td.SetHeights(0, 0, heights);

            // Texture layers
            TerrainLayer Layer(string n, Color a, Color b, float scale, int seed, float tile)
            {
                return new TerrainLayer { name = n, diffuseTexture = Proc.NoiseTexture(n, a, b, scale, seed, .18f), tileSize = new Vector2(tile, tile) };
            }
            td.terrainLayers = new[]
            {
                Layer("Sand", new Color(.86f, .76f, .58f), new Color(.95f, .87f, .70f), 9f, 1, 6f),
                Layer("Meadow", new Color(.42f, .52f, .24f), new Color(.60f, .62f, .31f), 6f, 2, 8f),
                Layer("Dry scrub", new Color(.55f, .45f, .30f), new Color(.66f, .60f, .38f), 7f, 3, 7f),
                Layer("Rock", new Color(.50f, .47f, .43f), new Color(.70f, .67f, .61f), 5f, 4, 9f),
                Layer("Path", new Color(.78f, .70f, .56f), new Color(.86f, .80f, .68f), 12f, 5, 4f),
            };

            int ar = 256;
            td.alphamapResolution = ar;
            var alpha = new float[ar, ar, 5];
            for (int zi = 0; zi < ar; zi++)
            for (int xi = 0; xi < ar; xi++)
            {
                float u = xi / (float)(ar - 1), v = zi / (float)(ar - 1);
                float x = origin + u * TerrainSize, z = origin + v * TerrainSize;
                float h = td.GetInterpolatedHeight(u, v);
                float steep = td.GetSteepness(u, v);
                float n = Fbm(x * .03f, z * .03f, 3);
                float sand = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Sea + .7f, Sea + 1.7f, h));
                float rockW = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(24f, 36f, steep)) + Mathf.SmoothStep(0, 1, Mathf.InverseLerp(Sea + 27f, Sea + 33f, h)) * .5f;
                float grass = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.35f, .6f, n));
                float scrub = 1f - grass;
                Vector2 p = new Vector2(x, z);
                float path = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(1.3f, 2.6f, PathDistance(p)));
                float plaza = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(VillageRadius * .6f, VillageRadius * .85f, Vector2.Distance(p, VillageCenter)));
                path = Mathf.Max(path, plaza * (.7f + n * .5f));
                if (h < Sea + 1.6f) path *= .2f;
                float land = 1f - sand;
                float[] w = { sand, grass * land * (1 - rockW), scrub * land * (1 - rockW), rockW * land, path * land * 2.5f };
                float sum = 0; foreach (float f in w) sum += f;
                for (int k = 0; k < 5; k++) alpha[zi, xi, k] = sum > 0 ? w[k] / sum : (k == 0 ? 1 : 0);
            }
            td.SetAlphamaps(0, 0, alpha);

            // Grass tufts on meadow areas.
            var grassTex = GrassTexture();
            td.detailPrototypes = new[]
            {
                new DetailPrototype
                {
                    prototypeTexture = grassTex, renderMode = DetailRenderMode.GrassBillboard, usePrototypeMesh = false,
                    healthyColor = new Color(.62f, .7f, .35f), dryColor = new Color(.78f, .7f, .42f),
                    minWidth = .35f, maxWidth = .7f, minHeight = .25f, maxHeight = .55f, noiseSpread = .4f
                }
            };
            int dr = 512;
            td.SetDetailResolution(dr, 16);
            var detail = new int[dr, dr];
            for (int zi = 0; zi < dr; zi++)
            for (int xi = 0; xi < dr; xi++)
            {
                int ax = Mathf.Min(ar - 1, xi * ar / dr), az = Mathf.Min(ar - 1, zi * ar / dr);
                float g = alpha[az, ax, 1] + alpha[az, ax, 2] * .4f;
                detail[zi, xi] = g > .45f ? (rng.NextDouble() < g * .6f ? 1 + rng.Next(3) : 0) : 0;
            }
            td.SetDetailLayer(0, 0, 0, detail);

            GameObject go = Terrain.CreateTerrainGameObject(td);
            go.name = "Island Terrain";
            go.transform.position = new Vector3(origin, 0, origin);
            terrain = go.GetComponent<Terrain>();
            Shader terrainShader = Shader.Find("Nature/Terrain/Standard");
            if (terrainShader) terrain.materialTemplate = new Material(terrainShader);
            terrain.heightmapPixelError = 4;
            terrain.basemapDistance = 300;
            terrain.detailObjectDistance = 70;
            terrain.detailObjectDensity = 1f;
            terrain.drawInstanced = true;
            layout.terrain = terrain;
            layout.village = OnGround(VillageCenter.x, VillageCenter.y);
        }

        static Texture2D GrassTexture()
        {
            const int s = 64;
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = "Grass tuft", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[s * s];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(.4f, .55f, .25f, 0);
            var r = new System.Random(5);
            for (int blade = 0; blade < 14; blade++)
            {
                float x0 = 8 + (float)r.NextDouble() * 48, lean = ((float)r.NextDouble() - .5f) * 20f, height = 30 + (float)r.NextDouble() * 32;
                for (int y = 0; y < height; y++)
                {
                    float k = y / height;
                    int cx = Mathf.RoundToInt(x0 + lean * k * k);
                    int w = Mathf.Max(1, Mathf.RoundToInt(2.5f * (1 - k)));
                    for (int dx = -w; dx <= w; dx++)
                    {
                        int xx = cx + dx;
                        if (xx < 0 || xx >= s || y >= s) continue;
                        px[y * s + xx] = Color.Lerp(new Color(.25f, .38f, .14f, 1), new Color(.7f, .78f, .42f, 1), k);
                    }
                }
            }
            tex.SetPixels(px); tex.Apply(true);
            return tex;
        }

        static void BuildSea()
        {
            Material sea = new Material(Proc.Standard) { name = "Aegean Sea" };
            sea.color = new Color(.16f, .55f, .72f);
            sea.mainTexture = Proc.NoiseTexture("Sea color", new Color(.10f, .42f, .62f), new Color(.25f, .68f, .80f), 4f, 9, .05f);
            sea.mainTextureScale = new Vector2(60, 60);
            sea.EnableKeyword("_NORMALMAP");
            sea.SetTexture("_BumpMap", Proc.NormalFromNoise("Sea ripples", 10f, 6f, 3));
            sea.SetTextureScale("_BumpMap", new Vector2(90, 90));
            sea.SetFloat("_BumpScale", .6f);
            sea.SetFloat("_Glossiness", .93f);
            sea.SetFloat("_Metallic", .05f);
            var water = Proc.MeshObject("Sea", null, Proc.Grid(8, 1600f, 1f), sea, new Vector3(0, Sea, 0), Vector3.one);
            water.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            water.AddComponent<WaterSurface>();
        }

        // ------------------------------------------------------------------ materials

        static void CreateMaterials()
        {
            Texture2D plaster = Proc.NoiseTexture("Whitewash", new Color(.9f, .9f, .88f), new Color(1f, 1f, .98f), 10f, 11, .06f);
            whitewash = Proc.TexMat("Whitewash", plaster, new Vector2(1, 1), .05f);
            whitewash2 = Proc.Mat(new Color(.95f, .93f, .88f), .05f);
            blueDoor = Proc.Mat(new Color(.05f, .32f, .66f), .35f);
            blueDome = Proc.Mat(new Color(.08f, .33f, .78f), .55f);
            stone = Proc.TexMat("Stone", Proc.NoiseTexture("Stone", new Color(.6f, .56f, .5f), new Color(.8f, .76f, .68f), 7f, 12, .2f), new Vector2(1, 1), .1f);
            wood = Proc.TexMat("Wood", Proc.NoiseTexture("Wood", new Color(.48f, .33f, .2f), new Color(.62f, .45f, .28f), 14f, 13, .15f), new Vector2(1, 3), .15f);
            darkWood = Proc.Mat(new Color(.3f, .2f, .13f), .15f);
            terracotta = Proc.Mat(new Color(.72f, .36f, .22f), .2f);
            leaves = Proc.Mat(new Color(.25f, .42f, .2f), .1f);
            oliveLeaves = Proc.Mat(new Color(.45f, .53f, .36f), .12f);
            pineLeaves = Proc.Mat(new Color(.18f, .34f, .18f), .1f);
            cypressLeaves = Proc.Mat(new Color(.12f, .26f, .16f), .1f);
            bark = Proc.Mat(new Color(.36f, .28f, .2f), .05f);
            rock = Proc.TexMat("Rock", Proc.NoiseTexture("Rock", new Color(.45f, .43f, .4f), new Color(.68f, .65f, .6f), 6f, 14, .25f), new Vector2(1, 1), .15f);
            rope = Proc.Mat(new Color(.75f, .65f, .45f));
            red = Proc.Mat(new Color(.75f, .15f, .12f), .3f);
            bougainvillea = Proc.Mat(new Color(.85f, .2f, .55f), .1f);
            linen = Proc.Mat(new Color(.95f, .95f, .9f));
            umbrella = Proc.Mat(new Color(.95f, .92f, .82f));
        }

        // ------------------------------------------------------------------ small helpers

        static GameObject Solid(Transform parent, PrimitiveType t, string name, Vector3 localPos, Vector3 size, Material m, Vector3? euler = null)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = euler ?? Vector3.zero;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        static Transform Deco(Transform parent, PrimitiveType t, string name, Vector3 localPos, Vector3 size, Material m, Vector3? euler = null) =>
            Proc.Part(parent, t, name, localPos, size, m, euler);

        static Transform Group(string name, Vector3 pos, float yaw, Transform parent = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent ? parent : staticRoot, false);
            t.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            return t;
        }

        static float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);

        static void Knockable(Vector3 pos, PrimitiveType t, Vector3 size, Material m, float mass, string name)
        {
            var go = Proc.Prim(t, name, dynamicRoot, pos, size, m, true);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            rb.Sleep();
            go.AddComponent<KnockableProp>();
        }

        static void Crate(Vector3 pos, float size, float yaw)
        {
            var c = Group("Crate", pos, yaw);
            Solid(c, PrimitiveType.Cube, "Crate", new Vector3(0, size * .5f, 0), Vector3.one * size, wood);
            Deco(c, PrimitiveType.Cube, "Slat", new Vector3(0, size * .5f, size * .51f), new Vector3(size * 1.02f, size * .12f, .02f), darkWood);
            Deco(c, PrimitiveType.Cube, "Slat", new Vector3(0, size * .5f, -size * .51f), new Vector3(size * 1.02f, size * .12f, .02f), darkWood);
        }

        // ------------------------------------------------------------------ harbor

        static void BuildHarbor()
        {
            // March south from the village to find the shoreline.
            float x = VillageCenter.x;
            float z = VillageCenter.y;
            while (z > -190f && Height(x, z) > Sea - .2f) z -= .5f;
            Vector3 shore = new Vector3(x, Sea, z);
            layout.harbor = shore;

            // Pier
            const float pierLength = 24f, pierWidth = 3f, deckY = .85f;
            var pier = Group("Pier", shore + new Vector3(0, 0, 4f), 0);
            Solid(pier, PrimitiveType.Cube, "Deck", new Vector3(0, deckY, -pierLength * .5f), new Vector3(pierWidth, .25f, pierLength + 8f), wood);
            for (float pz = 2f; pz > -pierLength; pz -= 3f)
                for (int s = -1; s <= 1; s += 2)
                    Solid(pier, PrimitiveType.Cylinder, "Post", new Vector3(s * (pierWidth * .5f - .1f), deckY - 2.25f, pz), new Vector3(.3f, 2.2f, .3f), darkWood);
            for (float pz = -2f; pz > -pierLength; pz -= 6f)
                Solid(pier, PrimitiveType.Cylinder, "Bollard", new Vector3(pierWidth * .5f - .3f, deckY + .3f, pz), new Vector3(.25f, .25f, .25f), darkWood);

            // The fishermen's caïque, moored alongside.
            Vector3 boatPos = shore + new Vector3(pierWidth * .5f + 2.1f, 0, -12f);
            BuildCaique(boatPos);
            layout.coinSpots.Add(boatPos + new Vector3(0, 1.25f, 1.5f));
            layout.coinSpots.Add(boatPos + new Vector3(0, 1.25f, -1f));
            layout.coinSpots.Add(boatPos + new Vector3(0, 2.6f, -2.6f)); // on the cabin roof

            // Fishermen on the pier
            Vector3 deck = shore + new Vector3(0, deckY + .13f, 4f);
            layout.fishermen.Add(Fisherman.Build(dynamicRoot, deck + new Vector3(.5f, 0, -10f), 200, "Yiorgos the Fisherman", new Color(.2f, .35f, .6f), new Color(.1f, .12f, .2f)));
            layout.fishermen.Add(Fisherman.Build(dynamicRoot, deck + new Vector3(-.6f, 0, -15f), 120, "Nikos the Fisherman", new Color(.85f, .82f, .7f), new Color(.65f, .2f, .15f)));

            // Fish crates, nets and a knockable fish or two.
            Crate(deck + new Vector3(-.9f, 0, -6f), .7f, 10);
            Crate(deck + new Vector3(-.9f, 0, -7f), .6f, -5);
            Knockable(deck + new Vector3(-.9f, .92f, -6f), PrimitiveType.Capsule, new Vector3(.12f, .18f, .12f), Proc.Mat(new Color(.7f, .75f, .8f), .8f, .5f), .2f, "Sardine");
            Knockable(deck + new Vector3(-.75f, .92f, -6.1f), PrimitiveType.Capsule, new Vector3(.12f, .18f, .12f), Proc.Mat(new Color(.7f, .75f, .8f), .8f, .5f), .2f, "Sardine");
            var net = Group("Net pile", deck + new Vector3(.8f, 0, -3f), 0);
            Deco(net, PrimitiveType.Sphere, "Net", new Vector3(0, .1f, 0), new Vector3(1.2f, .35f, .9f), rope);
            Deco(net, PrimitiveType.Sphere, "Float", new Vector3(.3f, .25f, .2f), Vector3.one * .18f, red);

            // Spawn on the beach just east of the pier, looking at the harbor.
            Vector3 spawn = OnGround(x + 9f, z + 5f, .1f);
            for (float k = 5f; k < 30f && spawn.y < Sea + .6f; k += 1f) spawn = OnGround(x + 9f, z + k, .1f);
            layout.spawn = spawn;
            Vector3 look = deck + new Vector3(0, 0, -10f) - spawn;
            layout.spawnYaw = Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg;

            // Taverna on the terrace above the beach, west of the street.
            Vector3 tav = OnGround(TavernaSpot.x, TavernaSpot.y);
            var taverna = Group("Taverna", tav, 0);
            Solid(taverna, PrimitiveType.Cube, "Kitchen", new Vector3(-5f, 1.5f, 3f), new Vector3(5f, 3f + 2f, 4f), whitewash);
            Deco(taverna, PrimitiveType.Cube, "Door", new Vector3(-5f, .9f, .98f), new Vector3(1f, 1.8f, .08f), blueDoor);
            // Pergola with climbable posts
            for (int i = 0; i < 4; i++)
            {
                var post = Solid(taverna, PrimitiveType.Cylinder, "Pergola Post", new Vector3(-1f + (i % 2) * 6f, 1.3f, -2f + (i / 2) * 5f), new Vector3(.18f, 1.3f, .18f), darkWood);
                post.AddComponent<Climbable>();
            }
            var roof = Solid(taverna, PrimitiveType.Cube, "Pergola Roof", new Vector3(2f, 2.68f, .5f), new Vector3(6.6f, .12f, 5.6f), wood);
            for (int i = 0; i < 6; i++) Deco(taverna, PrimitiveType.Sphere, "Vine", new Vector3(-.6f + i * 1.1f, 2.8f, .5f + Mathf.Sin(i) * 1.5f), new Vector3(1.4f, .35f, 1.1f), leaves);
            layout.coinSpots.Add(tav + new Vector3(2f, 3.2f, .5f));
            for (int i = 0; i < 4; i++)
            {
                Vector3 tp = new Vector3(.3f + (i % 2) * 3.4f, 0, -1f + (i / 2) * 3f);
                Solid(taverna, PrimitiveType.Cylinder, "Table", tp + new Vector3(0, .72f, 0), new Vector3(.9f, .03f, .9f), linen);
                Solid(taverna, PrimitiveType.Cylinder, "Table Leg", tp + new Vector3(0, .36f, 0), new Vector3(.08f, .36f, .08f), darkWood);
                for (int c = 0; c < 2; c++)
                {
                    Vector3 cp = tp + new Vector3(c == 0 ? -.75f : .75f, 0, 0);
                    Solid(taverna, PrimitiveType.Cube, "Chair Seat", cp + new Vector3(0, .45f, 0), new Vector3(.42f, .05f, .42f), blueDoor);
                    Solid(taverna, PrimitiveType.Cube, "Chair Back", cp + new Vector3(c == 0 ? -.2f : .2f, .72f, 0), new Vector3(.05f, .5f, .42f), blueDoor);
                    Deco(taverna, PrimitiveType.Cube, "Chair Legs", cp + new Vector3(0, .22f, 0), new Vector3(.36f, .44f, .36f), darkWood);
                }
                Vector3 world = taverna.TransformPoint(tp);
                Knockable(world + new Vector3(.15f, .82f, 0), PrimitiveType.Cylinder, new Vector3(.09f, .07f, .09f), Proc.Mat(new Color(.95f, .95f, .95f), .7f), .15f, "Coffee Cup");
                Knockable(world + new Vector3(-.2f, .86f, .15f), PrimitiveType.Cylinder, new Vector3(.12f, .12f, .12f), terracotta, .3f, "Little Jug");
            }
        }

        static void BuildCaique(Vector3 pos)
        {
            var boat = Group("Fishing Caique", pos, 0);
            Material hullWhite = Proc.Mat(new Color(.95f, .95f, .93f), .4f);
            Material hullBlue = Proc.Mat(new Color(.1f, .38f, .7f), .4f);
            Deco(boat, PrimitiveType.Sphere, "Hull", new Vector3(0, .25f, 0), new Vector3(2.5f, 1.4f, 7.5f), hullWhite);
            Deco(boat, PrimitiveType.Sphere, "Hull Stripe", new Vector3(0, .5f, 0), new Vector3(2.55f, .3f, 7.55f), hullBlue);
            Deco(boat, PrimitiveType.Sphere, "Keel Band", new Vector3(0, .35f, 0), new Vector3(2.52f, .12f, 7.52f), red);
            Solid(boat, PrimitiveType.Cube, "Deck", new Vector3(0, .95f, 0), new Vector3(2.0f, .12f, 5.8f), wood);
            for (int s = -1; s <= 1; s += 2)
                Solid(boat, PrimitiveType.Cube, "Gunwale", new Vector3(s * 1.05f, 1.15f, 0), new Vector3(.12f, .35f, 5.6f), hullBlue);
            Solid(boat, PrimitiveType.Cube, "Cabin", new Vector3(0, 1.6f, -2.6f + .1f), new Vector3(1.5f, 1.3f, 1.3f), hullWhite);
            Solid(boat, PrimitiveType.Cube, "Cabin Roof", new Vector3(0, 2.3f, -2.5f), new Vector3(1.7f, .1f, 1.5f), hullBlue);
            Deco(boat, PrimitiveType.Cube, "Cabin Window", new Vector3(0, 1.75f, -1.84f), new Vector3(.9f, .4f, .04f), Proc.Mat(new Color(.15f, .2f, .25f), .9f));
            var mast = Solid(boat, PrimitiveType.Cylinder, "Mast", new Vector3(0, 3.2f, 1.2f), new Vector3(.14f, 2.3f, .14f), darkWood);
            mast.AddComponent<Climbable>();
            Deco(boat, PrimitiveType.Cylinder, "Boom", new Vector3(0, 2.2f, 2.2f), new Vector3(.08f, 1f, .08f), darkWood, new Vector3(90, 0, 0));
            Deco(boat, PrimitiveType.Sphere, "Bow Eye", new Vector3(.95f, .75f, 3.1f), new Vector3(.05f, .25f, .35f), blueDome);
            Deco(boat, PrimitiveType.Sphere, "Bow Eye", new Vector3(-.95f, .75f, 3.1f), new Vector3(.05f, .25f, .35f), blueDome);
            Deco(boat, PrimitiveType.Sphere, "Fish Basket", new Vector3(.4f, 1.1f, .3f), new Vector3(.6f, .3f, .6f), rope);
        }

        // ------------------------------------------------------------------ village

        static void BuildVillage()
        {
            // Plaza fountain, plane tree, benches
            Vector3 c = layout.village;
            var plaza = Group("Plaza", c, 0);
            Solid(plaza, PrimitiveType.Cylinder, "Fountain Basin", new Vector3(0, .35f, 0), new Vector3(3.2f, .35f, 3.2f), stone);
            Deco(plaza, PrimitiveType.Cylinder, "Fountain Water", new Vector3(0, .62f, 0), new Vector3(2.8f, .05f, 2.8f), Proc.Mat(new Color(.3f, .65f, .8f), .95f));
            Solid(plaza, PrimitiveType.Cylinder, "Fountain Column", new Vector3(0, 1.1f, 0), new Vector3(.4f, .8f, .4f), stone);
            layout.coinSpots.Add(c + new Vector3(0, 2.3f, 0));
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * .5f + .4f;
                var bench = Group("Bench", c + new Vector3(Mathf.Cos(a) * 5.5f, 0, Mathf.Sin(a) * 5.5f), -a * Mathf.Rad2Deg + 90, plaza);
                Solid(bench, PrimitiveType.Cube, "Seat", new Vector3(0, .45f, 0), new Vector3(1.8f, .1f, .5f), wood);
                Solid(bench, PrimitiveType.Cube, "Legs", new Vector3(0, .2f, 0), new Vector3(1.6f, .4f, .3f), stone);
            }
            BuildTree(c + new Vector3(6.5f, 0, -4.5f), TreeKind.PlaneTree);

            // Houses on a jittered grid around the plaza, leaving streets to the harbor and the hill.
            for (int gx = -3; gx <= 3; gx++)
            for (int gz = -3; gz <= 3; gz++)
            {
                Vector2 p = VillageCenter + new Vector2(gx * 8.5f + Rand(-1.2f, 1.2f), gz * 8.5f + Rand(-1.2f, 1.2f));
                float d = Vector2.Distance(p, VillageCenter);
                if (d < 9f || d > VillageRadius - 3f) continue;
                if (Mathf.Abs(p.x - VillageCenter.x) < 3.8f) continue;               // main street N-S
                if (Vector2.Distance(p, ChurchSpot) < 10f) continue;
                if (PathDistance(p) < 3.5f) continue;
                BuildHouse(p, (rng.Next(4) * 90f) + Rand(-6f, 6f));
            }

            // Island cats
            Vector3 cat1 = c + new Vector3(-3.5f, 0, 2.5f);
            AddIslandCat("Kyria Mavri", cat1, 130f, new Color(.08f, .08f, .09f), new Color(.15f, .15f, .16f), new Color(.95f, .95f, .95f), new Color(.95f, .8f, .2f), new[]
            {
                "Mrrp. A lost kitten? Haven't seen one... but those fishermen at the harbor see everything.",
                "Evil eye coins? Shiny things. Plenty on the rooftops — stack up on the crates to reach them.",
                "Young cats always forget: HOLD Space to crouch and charge a really big leap."
            });
            AddIslandCat("Old Tom", layout.harbor + new Vector3(-4f, 0, 9f) + Vector3.up * (Ground(layout.harbor + new Vector3(-4, 0, 9)) - layout.harbor.y), 40f,
                new Color(.55f, .55f, .58f), new Color(.32f, .32f, .35f), new Color(.92f, .9f, .86f), new Color(.6f, .8f, .3f), new[]
            {
                "Those fishermen tossed you overboard too, eh? They throw me off every Tuesday.",
                "Walk up and press E to talk to them. Swatting them... less effective.",
                "If you fall in the water, swim to a ledge and press Space to scramble out."
            });
            Vector3 p3 = OnGround(-6f, -30f);
            AddIslandCat("Pistachio", p3, 210f, new Color(.95f, .88f, .72f), new Color(.85f, .55f, .25f), new Color(1f, 1f, 1f), new Color(.3f, .6f, .9f), new[]
            {
                "You can climb the olive and pine trees! Jump at the trunk and keep pushing forward.",
                "From the top of a trunk, keep climbing to scramble onto the branches.",
                "I heard a tiny bell jingling up by the old windmill this morning..."
            });
        }

        static void AddIslandCat(string name, Vector3 pos, float yaw, Color fur, Color stripe, Color accent, Color eyes, string[] lines)
        {
            var root = Group(name, pos, yaw, dynamicRoot);
            var model = CatModel.Build(root, fur, stripe, accent, eyes, .95f);
            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, .3f, 0); col.radius = .25f; col.height = .6f; col.direction = 2;
            var cat = root.gameObject.AddComponent<IslandCat>();
            cat.catName = name; cat.lines = lines; cat.model = model; cat.radius = 1.8f;
            layout.islandCats.Add(cat);
        }

        static void BuildHouse(Vector2 p, float yaw)
        {
            float w = Rand(4f, 6.2f), d = Rand(4f, 6f), h = Rand(3f, 4.2f);
            // Sit the house on the lowest corner so it never floats on a slope.
            float baseY = float.MaxValue;
            for (int i = 0; i < 4; i++)
            {
                Vector3 corner = new Vector3(p.x + ((i & 1) == 0 ? -w : w) * .5f, 0, p.y + ((i & 2) == 0 ? -d : d) * .5f);
                baseY = Mathf.Min(baseY, Ground(corner));
            }
            var house = Group("House", new Vector3(p.x, baseY, p.y), yaw);
            Solid(house, PrimitiveType.Cube, "Walls", new Vector3(0, (h - 1.5f) * .5f, 0), new Vector3(w, h + 1.5f, d), whitewash);
            // Parapet around the flat roof.
            Material trim = whitewash2;
            Solid(house, PrimitiveType.Cube, "Parapet", new Vector3(0, h + .15f, d * .5f - .1f), new Vector3(w, .3f, .2f), trim);
            Solid(house, PrimitiveType.Cube, "Parapet", new Vector3(0, h + .15f, -d * .5f + .1f), new Vector3(w, .3f, .2f), trim);
            Solid(house, PrimitiveType.Cube, "Parapet", new Vector3(w * .5f - .1f, h + .15f, 0), new Vector3(.2f, .3f, d), trim);
            Solid(house, PrimitiveType.Cube, "Parapet", new Vector3(-w * .5f + .1f, h + .15f, 0), new Vector3(.2f, .3f, d), trim);
            // Blue door and shutters
            float doorX = Rand(-w * .25f, w * .25f);
            Deco(house, PrimitiveType.Cube, "Door", new Vector3(doorX, .95f, d * .5f + .03f), new Vector3(.95f, 1.9f, .08f), blueDoor);
            Deco(house, PrimitiveType.Cube, "Door Step", new Vector3(doorX, .06f, d * .5f + .25f), new Vector3(1.2f, .12f, .45f), stone);
            float wx = doorX > 0 ? -w * .28f : w * .28f;
            Deco(house, PrimitiveType.Cube, "Window", new Vector3(wx, 1.9f, d * .5f + .03f), new Vector3(.8f, .9f, .06f), blueDoor);
            Deco(house, PrimitiveType.Cube, "Window Sill", new Vector3(wx, 1.42f, d * .5f + .08f), new Vector3(.95f, .07f, .16f), trim);
            Deco(house, PrimitiveType.Cube, "Side Window", new Vector3(w * .5f + .03f, 1.9f, 0), new Vector3(.06f, .8f, .7f), blueDoor);
            Deco(house, PrimitiveType.Cube, "Side Window", new Vector3(-w * .5f - .03f, 1.9f, 0), new Vector3(.06f, .8f, .7f), blueDoor);

            bool dome = rng.NextDouble() < .25;
            if (dome)
            {
                float ds = Mathf.Min(w, d) * .55f;
                Solid(house, PrimitiveType.Cylinder, "Dome Drum", new Vector3(0, h + .25f, 0), new Vector3(ds, .25f, ds), whitewash2);
                Solid(house, PrimitiveType.Sphere, "Blue Dome", new Vector3(0, h + .5f, 0), new Vector3(ds, ds * .9f, ds), blueDome);
            }
            else if (rng.NextDouble() < .5)
            {
                // Rooftop chimney + clothesline
                Solid(house, PrimitiveType.Cube, "Chimney", new Vector3(w * .3f, h + .5f, -d * .3f), new Vector3(.5f, 1f, .5f), whitewash2);
            }

            // Bougainvillea climbing a corner
            if (rng.NextDouble() < .35)
                for (int i = 0; i < 4; i++)
                    Deco(house, PrimitiveType.Sphere, "Bougainvillea", new Vector3(-w * .5f + .2f + i * .25f, h - .4f - i * .5f, d * .5f + .15f), new Vector3(.9f, .7f, .4f), i % 2 == 0 ? bougainvillea : leaves);

            // Ways up: outdoor stairs, or a crate stack for a running leap.
            bool stairs = rng.NextDouble() < .45;
            if (stairs)
            {
                int n = Mathf.CeilToInt(h / .32f);
                float stepDepth = (d - .4f) / n;
                for (int i = 0; i < n; i++)
                {
                    float top = (i + 1) * (h / n);
                    float z = d * .5f - .2f - stepDepth * (i + .5f);
                    Solid(house, PrimitiveType.Cube, "Stair", new Vector3(w * .5f + .5f, (top - 1.5f) * .5f, z), new Vector3(1f, top + 1.5f, stepDepth + .01f), whitewash2);
                }
            }
            else
            {
                Vector3 local = new Vector3(w * .5f + .55f, 0, d * .5f - .6f);
                Crate(house.TransformPoint(local), .8f, yaw + Rand(-10, 10));
                Crate(house.TransformPoint(local + new Vector3(.05f, .8f, .05f)), .6f, yaw + Rand(-20, 20));
                Crate(house.TransformPoint(local + new Vector3(0, 0, -.95f)), .7f, yaw + Rand(-10, 10));
            }

            // Flower pots that can be swatted off the doorstep.
            for (int i = 0; i < 2; i++)
            {
                Vector3 pot = house.TransformPoint(new Vector3(doorX + (i == 0 ? -.85f : .85f), 0f, d * .5f + .35f));
                pot.y = Mathf.Max(pot.y, Ground(pot)) + .22f;
                Knockable(pot, PrimitiveType.Cylinder, new Vector3(.3f, .18f, .3f), terracotta, .5f, "Flower Pot");
            }

            if (rng.NextDouble() < .6)
                layout.coinSpots.Add(house.TransformPoint(new Vector3(dome ? w * .3f : 0, h + .45f, dome ? d * .3f : 0)));
        }

        static void BuildChurch()
        {
            Vector3 pos = OnGround(ChurchSpot.x, ChurchSpot.y) - Vector3.up * .3f;
            var church = Group("Church of Agios Nikolaos", pos, 90);
            Solid(church, PrimitiveType.Cube, "Nave", new Vector3(0, 2.5f, 0), new Vector3(7f, 6f, 10f), whitewash);
            Solid(church, PrimitiveType.Cylinder, "Drum", new Vector3(0, 6f, -.5f), new Vector3(4.2f, .8f, 4.2f), whitewash2);
            Solid(church, PrimitiveType.Sphere, "Great Blue Dome", new Vector3(0, 6.8f, -.5f), new Vector3(4.4f, 4f, 4.4f), blueDome);
            Deco(church, PrimitiveType.Cube, "Cross", new Vector3(0, 9.3f, -.5f), new Vector3(.12f, 1.1f, .12f), whitewash2);
            Deco(church, PrimitiveType.Cube, "Cross Arm", new Vector3(0, 9.5f, -.5f), new Vector3(.6f, .12f, .12f), whitewash2);
            Deco(church, PrimitiveType.Cube, "Doors", new Vector3(0, 1.2f, 5.03f), new Vector3(1.6f, 2.4f, .1f), blueDoor);
            // Bell gable with stairs on its side
            Solid(church, PrimitiveType.Cube, "Bell Gable", new Vector3(0, 6.5f, 4.6f), new Vector3(3f, 2f, .6f), whitewash2);
            Deco(church, PrimitiveType.Sphere, "Bell", new Vector3(0, 6.6f, 4.6f), new Vector3(.6f, .7f, .7f), Proc.Mat(new Color(.8f, .6f, .25f), .8f, .8f));
            for (int i = 0; i < 9; i++)
            {
                float top = (i + 1) * .58f;
                Solid(church, PrimitiveType.Cube, "Church Stair", new Vector3(4.1f, top * .5f - .5f, 4.5f - i * 1.0f), new Vector3(1.2f, top + 1f, 1.01f), whitewash2);
            }
            layout.coinSpots.Add(church.TransformPoint(new Vector3(2.6f, 5.95f, 3.5f)));
            layout.coinSpots.Add(church.TransformPoint(new Vector3(-2.6f, 5.95f, -3.8f)));
            layout.coinSpots.Add(church.TransformPoint(new Vector3(0, 7.9f, 4.6f)));
            BuildTree(church.TransformPoint(new Vector3(-6f, 0, 3f)), TreeKind.Cypress);
            BuildTree(church.TransformPoint(new Vector3(6f, 0, 7f)), TreeKind.Cypress);
        }

        static void BuildWindmill()
        {
            Vector3 pos = OnGround(Peak.x, Peak.y) - Vector3.up * .3f;
            layout.windmill = pos;
            var mill = Group("Old Windmill", pos, 200);
            Solid(mill, PrimitiveType.Cylinder, "Tower", new Vector3(0, 3.5f, 0), new Vector3(5f, 3.8f, 5f), whitewash);
            var roofCone = Proc.MeshObject("Thatched Roof", mill, Proc.Cone, Proc.Mat(new Color(.55f, .4f, .25f)), pos + Vector3.up * 7.2f, new Vector3(5.6f, 2.8f, 5.6f));
            roofCone.transform.SetParent(mill, true);
            Deco(mill, PrimitiveType.Cube, "Door", new Vector3(0, 1.05f, 2.45f), new Vector3(1f, 2.1f, .3f), blueDoor);
            Deco(mill, PrimitiveType.Cube, "Window", new Vector3(0, 5f, 2.45f), new Vector3(.6f, .7f, .3f), blueDoor);
            // A ledge around the tower to stand on (reach it from the hay bales).
            Solid(mill, PrimitiveType.Cylinder, "Balcony", new Vector3(0, 3.6f, 0), new Vector3(6.4f, .1f, 6.4f), wood);

            var hub = new GameObject("Sail Hub").transform;
            hub.SetParent(mill, false);
            hub.localPosition = new Vector3(0, 6.8f, 3f);
            Proc.Part(hub, PrimitiveType.Cylinder, "Axle", Vector3.zero, new Vector3(.4f, .5f, .4f), darkWood, new Vector3(90, 0, 0));
            for (int i = 0; i < 4; i++)
            {
                var arm = Proc.Pivot(hub, "Sail Arm", new Vector3(0, 0, .45f));
                arm.localEulerAngles = new Vector3(0, 0, i * 90f + 20f);
                Proc.Part(arm, PrimitiveType.Cube, "Spar", new Vector3(0, 2.5f, 0), new Vector3(.14f, 5f, .1f), darkWood);
                Proc.Part(arm, PrimitiveType.Cube, "Canvas", new Vector3(.45f, 2.9f, 0), new Vector3(.8f, 3.6f, .03f), linen);
            }
            hub.SetParent(dynamicRoot, true);
            hub.gameObject.AddComponent<Spinner>().speed = 25f;

            // Hay bales / crates around the mill to climb onto the balcony.
            for (int i = 0; i < 3; i++)
            {
                Vector3 local = new Vector3(3.8f - i * 1.1f, 0, -1.8f - i * .9f);
                Solid(mill, PrimitiveType.Cylinder, "Hay Bale", local + new Vector3(0, .5f + i * .55f, 0), new Vector3(1.2f, .5f + i * .55f, 1.2f), Proc.Mat(new Color(.85f, .72f, .4f)));
            }
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI * 2f / 6f;
                layout.coinSpots.Add(mill.TransformPoint(new Vector3(Mathf.Cos(a) * 3f, 4.1f, Mathf.Sin(a) * 3f)));
            }

            // Low dry-stone wall ring with a gap at the front.
            for (int i = 0; i < 14; i++)
            {
                float a = i * Mathf.PI * 2f / 16f + Mathf.PI * .65f;
                Vector3 wp = mill.TransformPoint(new Vector3(Mathf.Cos(a) * 8f, 0, Mathf.Sin(a) * 8f));
                wp.y = Ground(wp) + .3f;
                Proc.Prim(PrimitiveType.Cube, "Dry Stone Wall", staticRoot, wp, new Vector3(3.1f, .7f, .7f), stone, true, Quaternion.Euler(0, -a * Mathf.Rad2Deg + 90f, 0) * Quaternion.Euler(0, 200, 0));
            }

            // The kitten's collar, at the windmill door.
            Vector3 cluePos = mill.TransformPoint(new Vector3(0, 0, 4.2f));
            cluePos.y = Ground(cluePos) + .35f;
            var clue = new GameObject("Kitten's Collar");
            clue.transform.SetParent(dynamicRoot, false);
            clue.transform.position = cluePos;
            Proc.Part(clue.transform, PrimitiveType.Cylinder, "Collar", Vector3.zero, new Vector3(.32f, .03f, .32f), Proc.Mat(new Color(.2f, .55f, 1f), .6f, 0, .8f), new Vector3(70, 0, 0));
            Proc.Part(clue.transform, PrimitiveType.Sphere, "Bell", new Vector3(0, -.14f, .04f), Vector3.one * .1f, Proc.Mat(new Color(.95f, .85f, .45f), .9f, .9f, .6f));
            var light = new GameObject("Clue Glow").AddComponent<Light>();
            light.transform.SetParent(clue.transform, false);
            light.type = LightType.Point; light.range = 3f; light.intensity = 1.5f; light.color = new Color(.5f, .75f, 1f);
            layout.clue = clue.AddComponent<KittenClue>();
            layout.clue.radius = 2f;

            BuildTree(mill.TransformPoint(new Vector3(-6f, 0, -5f)), TreeKind.Pine);
        }

        static void BuildChapel()
        {
            Vector3 pos = OnGround(Ridge.x, Ridge.y) - Vector3.up * .2f;
            var chapel = Group("Hilltop Chapel", pos, 35);
            Solid(chapel, PrimitiveType.Cube, "Chapel", new Vector3(0, 1.3f, 0), new Vector3(3.2f, 3.6f, 4.2f), whitewash);
            Solid(chapel, PrimitiveType.Sphere, "Chapel Dome", new Vector3(0, 3.1f, 0), new Vector3(2.4f, 2.2f, 2.4f), blueDome);
            Deco(chapel, PrimitiveType.Cube, "Chapel Door", new Vector3(0, .9f, 2.13f), new Vector3(.8f, 1.6f, .06f), blueDoor);
            Solid(chapel, PrimitiveType.Cube, "Rubble Step", new Vector3(2.2f, .3f, 1.4f), new Vector3(1f, .9f, 1f), stone);
            Solid(chapel, PrimitiveType.Cube, "Rubble Step", new Vector3(2.2f, .7f, .3f), new Vector3(.9f, 1.6f, .9f), stone);
            layout.coinSpots.Add(chapel.TransformPoint(new Vector3(1.1f, 3.6f, 1.5f)));
            layout.coinSpots.Add(chapel.TransformPoint(new Vector3(0, 4.6f, 0)));
            layout.coinSpots.Add(chapel.TransformPoint(new Vector3(0, .5f, 3.5f)));
        }

        // ------------------------------------------------------------------ vegetation

        enum TreeKind { Olive, Pine, Cypress, PlaneTree }

        static void BuildTree(Vector3 basePos, TreeKind kind)
        {
            var tree = Group(kind + " Tree", basePos - Vector3.up * .1f, Rand(0, 360));
            float s = Rand(.85f, 1.2f);
            switch (kind)
            {
                case TreeKind.Olive:
                {
                    float trunkH = 2.1f * s;
                    var trunk = Solid(tree, PrimitiveType.Cylinder, "Olive Trunk", new Vector3(0, trunkH * .5f, 0), new Vector3(.34f, trunkH * .5f, .34f), bark);
                    trunk.AddComponent<Climbable>();
                    Deco(tree, PrimitiveType.Cylinder, "Branch", new Vector3(.35f, trunkH * .9f, 0), new Vector3(.16f, .6f, .16f), bark, new Vector3(0, 0, -40));
                    Deco(tree, PrimitiveType.Cylinder, "Branch", new Vector3(-.3f, trunkH * .95f, .1f), new Vector3(.14f, .5f, .14f), bark, new Vector3(20, 0, 45));
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 1.05f;
                        Deco(tree, PrimitiveType.Sphere, "Olive Foliage", new Vector3(Mathf.Cos(a) * .9f, trunkH + .45f + (i % 2) * .35f, Mathf.Sin(a) * .9f) * 1f,
                            new Vector3(1.7f, 1.1f, 1.6f) * s, oliveLeaves);
                    }
                    // Hidden perch inside the canopy so the cat can lounge in the branches.
                    var perch = new GameObject("Branch Perch");
                    perch.transform.SetParent(tree, false);
                    perch.transform.localPosition = new Vector3(0, trunkH + .3f, 0);
                    perch.AddComponent<BoxCollider>().size = new Vector3(1.8f, .2f, 1.8f);
                    if (rng.NextDouble() < .07) layout.coinSpots.Add(tree.TransformPoint(new Vector3(.3f, trunkH + .8f, .3f)));
                    break;
                }
                case TreeKind.Pine:
                {
                    float trunkH = 4.2f * s;
                    var trunk = Solid(tree, PrimitiveType.Cylinder, "Pine Trunk", new Vector3(0, trunkH * .5f, 0), new Vector3(.3f, trunkH * .5f, .3f), bark);
                    trunk.AddComponent<Climbable>();
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 1.26f;
                        Deco(tree, PrimitiveType.Sphere, "Pine Canopy", new Vector3(Mathf.Cos(a) * 1.1f, trunkH + .5f + (i % 2) * .3f, Mathf.Sin(a) * 1.1f),
                            new Vector3(2.4f, .9f, 2.2f) * s, pineLeaves);
                    }
                    Deco(tree, PrimitiveType.Sphere, "Pine Crown", new Vector3(0, trunkH + .9f, 0), new Vector3(2.4f, 1f, 2.4f) * s, pineLeaves);
                    var perch = new GameObject("Branch Perch");
                    perch.transform.SetParent(tree, false);
                    perch.transform.localPosition = new Vector3(0, trunkH + .35f, 0);
                    perch.AddComponent<BoxCollider>().size = new Vector3(2.2f, .2f, 2.2f);
                    if (rng.NextDouble() < .14) layout.coinSpots.Add(tree.TransformPoint(new Vector3(.4f, trunkH + .9f, 0)));
                    break;
                }
                case TreeKind.Cypress:
                {
                    Solid(tree, PrimitiveType.Cylinder, "Cypress Trunk", new Vector3(0, .5f, 0), new Vector3(.25f, .5f, .25f), bark);
                    Solid(tree, PrimitiveType.Capsule, "Cypress Foliage", new Vector3(0, 3.5f * s, 0), new Vector3(1.3f, 3f * s, 1.3f) * 1f, cypressLeaves);
                    Deco(tree, PrimitiveType.Sphere, "Cypress Tip", new Vector3(0, 6.3f * s, 0), new Vector3(.7f, 1.4f, .7f), cypressLeaves);
                    break;
                }
                case TreeKind.PlaneTree:
                {
                    var trunk = Solid(tree, PrimitiveType.Cylinder, "Plane Trunk", new Vector3(0, 2.5f, 0), new Vector3(.7f, 2.5f, .7f), Proc.Mat(new Color(.55f, .5f, .4f)));
                    trunk.AddComponent<Climbable>();
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * .79f;
                        Deco(tree, PrimitiveType.Sphere, "Plane Canopy", new Vector3(Mathf.Cos(a) * 2.4f, 5.6f + (i % 3) * .5f, Mathf.Sin(a) * 2.4f), new Vector3(3.6f, 2.4f, 3.4f), leaves);
                    }
                    var perch = new GameObject("Branch Perch");
                    perch.transform.SetParent(tree, false);
                    perch.transform.localPosition = new Vector3(0, 5.25f, 0);
                    perch.AddComponent<BoxCollider>().size = new Vector3(4f, .25f, 4f);
                    layout.coinSpots.Add(tree.TransformPoint(new Vector3(1f, 5.8f, 0)));
                    layout.coinSpots.Add(tree.TransformPoint(new Vector3(-1f, 5.8f, .5f)));
                    break;
                }
            }
        }

        static void BuildTrees()
        {
            int placed = 0;
            for (int attempt = 0; attempt < 900 && placed < 150; attempt++)
            {
                float x = Rand(-150, 150), z = Rand(-150, 150);
                Vector3 p = OnGround(x, z);
                if (p.y < Sea + 2.4f) continue;
                Vector2 flat = new Vector2(x, z);
                if (Vector2.Distance(flat, VillageCenter) < VillageRadius + 2f) continue;
                if (Vector2.Distance(flat, Peak) < 10f || Vector2.Distance(flat, Ridge) < 6f) continue;
                if (PathDistance(flat) < 3f) continue;
                float steep = terrain.terrainData.GetSteepness((x + 200f) / TerrainSize, (z + 200f) / TerrainSize);
                if (steep > 30f) continue;
                float high = Mathf.InverseLerp(Sea + 6f, Sea + 24f, p.y);
                double roll = rng.NextDouble();
                TreeKind kind = roll < .12 ? TreeKind.Cypress : (roll < .12 + high * .7 ? TreeKind.Pine : TreeKind.Olive);
                BuildTree(p, kind);
                placed++;
            }

            // Bushes and wildflowers (decor only) for density.
            Material[] bloom = { Proc.Mat(new Color(.95f, .85f, .3f)), Proc.Mat(new Color(.85f, .3f, .55f)), Proc.Mat(new Color(.95f, .95f, .95f)) };
            for (int i = 0; i < 260; i++)
            {
                float x = Rand(-140, 140), z = Rand(-140, 140);
                Vector3 p = OnGround(x, z);
                if (p.y < Sea + 1.8f || PathDistance(new Vector2(x, z)) < 2f || Vector2.Distance(new Vector2(x, z), VillageCenter) < VillageRadius - 4f) continue;
                if (i % 3 == 0)
                    Proc.Prim(PrimitiveType.Sphere, "Wildflowers", staticRoot, p + Vector3.up * .1f, new Vector3(.5f, .2f, .5f), bloom[i % bloom.Length], false);
                else
                    Proc.Prim(PrimitiveType.Sphere, "Shrub", staticRoot, p + Vector3.up * .2f, new Vector3(Rand(.8f, 1.6f), Rand(.5f, .9f), Rand(.8f, 1.6f)), i % 2 == 0 ? leaves : oliveLeaves, false);
            }
        }

        static void BuildRocksAndWalls()
        {
            // Boulders, mostly around the coast and the hills.
            for (int i = 0; i < 110; i++)
            {
                float a = Rand(0, Mathf.PI * 2f);
                bool coast = i < 70;
                float r = coast ? CoastRadius(a) * Rand(.84f, .97f) : Rand(20f, 110f);
                float x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                Vector2 flat = new Vector2(x, z);
                if (Vector2.Distance(flat, VillageCenter) < VillageRadius || PathDistance(flat) < 2.5f) continue;
                if (Mathf.Abs(x - VillageCenter.x) < 14f && z < VillageCenter.y) continue; // keep harbor clear
                Vector3 p = OnGround(x, z);
                float size = coast ? Rand(1f, 3.2f) : Rand(.8f, 2.4f);
                var boulder = Proc.Prim(PrimitiveType.Sphere, "Boulder", staticRoot, p, new Vector3(size * Rand(.8f, 1.3f), size * Rand(.5f, .9f), size * Rand(.8f, 1.3f)), rock, true,
                    Quaternion.Euler(Rand(-15, 15), Rand(0, 360), Rand(-15, 15)));
                if (!coast && rng.NextDouble() < .2) layout.coinSpots.Add(p + Vector3.up * (size * .45f + .45f));
            }

            // Dry-stone terrace walls along the hill path: good practice for leaping.
            var main = paths[0];
            for (int i = 1; i < main.Length - 1; i++)
            {
                Vector2 a = main[i], b = main[i + 1];
                Vector2 dir = (b - a).normalized, side = new Vector2(-dir.y, dir.x);
                for (float t = .25f; t < .9f; t += .35f)
                {
                    Vector2 c = Vector2.Lerp(a, b, t) + side * (t < .5f ? 3.4f : -3.4f);
                    Vector3 p = OnGround(c.x, c.y, .35f);
                    float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
                    Proc.Prim(PrimitiveType.Cube, "Dry Stone Wall", staticRoot, p, new Vector3(.7f, .9f, 4f), stone, true, Quaternion.Euler(0, yaw, 0));
                }
            }
        }

        static void BuildCoinTrails()
        {
            // Coins along the paths lead the way to the windmill and chapel.
            foreach (var path in paths)
            {
                float carry = 0;
                for (int i = 0; i < path.Length - 1; i++)
                {
                    Vector2 a = path[i], b = path[i + 1];
                    float len = Vector2.Distance(a, b);
                    for (float d = carry; d < len; d += 14f)
                    {
                        Vector2 p = Vector2.Lerp(a, b, d / len);
                        if (Vector2.Distance(p, VillageCenter) < 8f) continue;
                        layout.coinSpots.Add(OnGround(p.x, p.y, .5f));
                    }
                    carry = 14f - (len % 14f);
                }
            }
            // A few on beaches around the island.
            for (int i = 0; i < 10; i++)
            {
                float a = i * Mathf.PI * 2f / 10f + .3f;
                float r = CoastRadius(a);
                // Walk inward until we're on dry sand.
                for (float k = .99f; k > .7f; k -= .01f)
                {
                    Vector3 p = OnGround(Mathf.Cos(a) * r * k, Mathf.Sin(a) * r * k);
                    if (p.y > Sea + .8f) { layout.coinSpots.Add(p + Vector3.up * .45f); break; }
                }
            }
        }

        static void BuildWildlife()
        {
            for (int i = 0; i < 6; i++)
                layout.seagulls.Add(Seagull.Build(dynamicRoot, layout.harbor + new Vector3(0, 0, -6f), 9f + i * 1.5f, 7f + i * .8f, i));
            for (int i = 0; i < 3; i++)
                layout.seagulls.Add(Seagull.Build(dynamicRoot, layout.village, 16f + i * 3f, 12f + i, 10 + i));
        }
    }
}
