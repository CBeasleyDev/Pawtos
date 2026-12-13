using System.Collections.Generic;
using UnityEngine;

/// <summary>Visual upgrade for the primitive prototype scene, built from runtime meshes and textures.</summary>
public static class PawtosArtPass
{
    static Material MakeMat(string name, Color color, float gloss = .25f, float metal = 0f)
    {
        var m = new Material(Shader.Find("Standard")) { name = name, color = color };
        m.SetFloat("_Glossiness", gloss); m.SetFloat("_Metallic", metal); return m;
    }

    public static void Apply()
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.56f, .70f, .80f);
        RenderSettings.ambientEquatorColor = new Color(.68f, .66f, .54f);
        RenderSettings.ambientGroundColor = new Color(.30f, .27f, .20f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(.62f, .77f, .83f);
        RenderSettings.fogStartDistance = 45f; RenderSettings.fogEndDistance = 175f;
        Light sun = Object.FindObjectOfType<Light>();
        if (sun) { sun.color = new Color(1f, .88f, .68f); sun.intensity = 1.3f; sun.shadows = LightShadows.Soft; sun.transform.rotation = Quaternion.Euler(38f, -34f, 0f); }
        Texture2D soil = MakeTexture(0);
        Texture2D meadow = MakeTexture(1);
        foreach (Renderer r in Object.FindObjectsOfType<Renderer>())
        {
            if (r.gameObject.name == "Scrubland") { var m = MakeMat("Textured sunlit meadow", Color.white, .12f); m.mainTexture = meadow; m.mainTextureScale = new Vector2(4f, 4f); r.sharedMaterial = m; }
            if (r.gameObject.name.StartsWith("Island |")) { var m = MakeMat("Layered limestone cliff", Color.white, .18f); m.mainTexture = soil; m.mainTextureScale = new Vector2(3f, 2f); r.sharedMaterial = m; }
            if (r.gameObject.name == "Cypress") { r.enabled = false; Collider c = r.GetComponent<Collider>(); if (c) c.enabled = false; }
        }
        BuildTerrainSurfaces(meadow); AddVillageDetails(); AddTreesAndGroundCover(); AddAnimatedWater(); ReplaceCatModel();
    }

    public static float SampleTerrainHeight(Vector3 world, int islandIndex)
    {
        Vector3 center = new Vector3(islandIndex * 90f, 0f, 0f);
        float x = world.x - center.x, z = world.z - center.z;
        float radius = new Vector2(x, z).magnitude;
        float rise = Mathf.SmoothStep(0f, 1f, (radius - 8f) / 6f);
        float fall = 1f - Mathf.SmoothStep(0f, 1f, (radius - 31f) / 7f);
        float envelope = rise * fall;
        float offset = islandIndex * 17f;
        float h1 = Mathf.Exp(-((x + 13f + offset * .08f) * (x + 13f + offset * .08f) / 210f + (z - 18f) * (z - 18f) / 300f));
        float h2 = Mathf.Exp(-((x - 14f) * (x - 14f) / 180f + (z - 24f + offset * .1f) * (z - 24f + offset * .1f) / 260f));
        float noise = Mathf.PerlinNoise((world.x + islandIndex * 37f + 100f) * .075f, (world.z - 48f) * .075f) - .5f;
        return .21f + envelope * (2.5f * Mathf.Max(h1, h2) + noise * .42f);
    }

    static void BuildTerrainSurfaces(Texture2D meadow)
    {
        foreach (Renderer renderer in Object.FindObjectsOfType<Renderer>())
            if (renderer.gameObject.name == "Scrubland") { renderer.enabled = false; Collider c = renderer.GetComponent<Collider>(); if (c) c.enabled = false; }
        const int rings = 30, sides = 96; const float radius = 38f;
        for (int island = 0; island < 3; island++)
        {
            Mesh mesh = new Mesh { name = "Rolling island terrain " + island };
            var vertices = new Vector3[rings * sides]; var uvs = new Vector2[vertices.Length];
            var triangles = new int[(rings - 1) * sides * 6];
            Vector3 center = new Vector3(island * 90f, 0f, 0f);
            for (int ring = 0; ring < rings; ring++)
            for (int seg = 0; seg < sides; seg++)
            {
                float r = ring / (float)(rings - 1), angle = seg * Mathf.PI * 2f / sides;
                float edgeNoise = (Mathf.PerlinNoise(Mathf.Cos(angle) * 2.4f + island * 5f, Mathf.Sin(angle) * 2.4f + island * 9f) - .5f) * .8f;
                float distance = r * (radius + edgeNoise), x = Mathf.Cos(angle) * distance, z = Mathf.Sin(angle) * distance;
                vertices[ring * sides + seg] = new Vector3(x, SampleTerrainHeight(center + new Vector3(x, 0f, z), island), z);
                uvs[ring * sides + seg] = new Vector2(seg / (float)sides, r);
            }
            int ti = 0;
            for (int ring = 0; ring < rings - 1; ring++)
            for (int seg = 0; seg < sides; seg++)
            {
                int next = (seg + 1) % sides, a = ring * sides + seg, b = ring * sides + next, c = (ring + 1) * sides + seg, d = (ring + 1) * sides + next;
                triangles[ti++] = a; triangles[ti++] = d; triangles[ti++] = c;
                triangles[ti++] = a; triangles[ti++] = b; triangles[ti++] = d;
            }
            mesh.vertices = vertices; mesh.uv = uvs; mesh.triangles = triangles; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var land = new GameObject("Rolling terrain collider | island " + island); land.transform.position = center;
            land.AddComponent<MeshFilter>().sharedMesh = mesh;
            Material terrain = MakeMat("Grass and scrub terrain", Color.white, .12f); terrain.mainTexture = meadow; terrain.mainTextureScale = new Vector2(8f, 2f);
            land.AddComponent<MeshRenderer>().sharedMaterial = terrain; land.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
    }

    static Texture2D MakeTexture(int seed)
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGB24, true) { name = seed == 0 ? "Limestone grain" : "Wild meadow texture", wrapMode = TextureWrapMode.Repeat };
        var pixels = new Color[size * size];
        Color low = seed == 0 ? new Color(.43f, .34f, .25f) : new Color(.18f, .29f, .14f);
        Color high = seed == 0 ? new Color(.73f, .61f, .43f) : new Color(.36f, .45f, .23f);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            float n = Mathf.PerlinNoise((x + seed * 51) * .08f, (y + seed * 19) * .08f);
            float fine = Mathf.PerlinNoise(x * .27f + 12, y * .27f + 37);
            pixels[y * size + x] = Color.Lerp(low, high, n) * Mathf.Lerp(.87f, 1.09f, fine);
        }
        texture.SetPixels(pixels); texture.Apply(true, true); return texture;
    }

    static void AddVillageDetails()
    {
        Material deepBlue = MakeMat("Recessed indigo shutters", new Color(.035f, .18f, .30f));
        Material timber = MakeMat("Sun-bleached wood", new Color(.27f, .19f, .12f));
        Material paleStone = MakeMat("Chipped limestone trim", new Color(.86f, .76f, .58f));
        foreach (Transform t in Object.FindObjectsOfType<Transform>())
        {
            if (t.name != "Island house") continue;
            Vector3 p = t.position;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 w = p + new Vector3(side * .82f, .22f, -1.43f);
                MakePrimitive("Deep-set blue window", PrimitiveType.Cube, w, new Vector3(.48f, .55f, .09f), deepBlue, null);
                for (int shutter = -1; shutter <= 1; shutter += 2)
                    MakePrimitive("Wooden window shutter", PrimitiveType.Cube, w + new Vector3(shutter * .32f, 0f, -.035f), new Vector3(.16f, .62f, .12f), timber, null);
                MakePrimitive("Window stone lintel", PrimitiveType.Cube, w + new Vector3(0f, .34f, 0f), new Vector3(.76f, .12f, .15f), paleStone, null);
            }
            MakePrimitive("Recessed front door", PrimitiveType.Cube, p + new Vector3(0f, -.48f, -1.45f), new Vector3(.63f, 1.38f, .12f), deepBlue, null);
            MakePrimitive("Doorstep", PrimitiveType.Cube, p + new Vector3(0f, -1.05f, -1.56f), new Vector3(.9f, .12f, .35f), paleStone, null);
            for (int k = 0; k < 3; k++)
            {
                var pot = MakePrimitive("Terracotta flower pot", PrimitiveType.Cylinder, p + new Vector3(1.55f + k * .18f, -.77f, -1.60f), new Vector3(.22f, .24f, .22f), MakeMat("Pottery", new Color(.54f, .24f, .14f)), null);
                MakePrimitive("Geranium bloom", PrimitiveType.Sphere, pot.transform.position + Vector3.up * .34f, new Vector3(.32f, .23f, .32f), MakeMat("Geranium", new Color(.72f, .14f, .12f)), null);
            }
        }
    }

    static void AddTreesAndGroundCover()
    {
        Material trunk = MakeMat("Olive bark", new Color(.29f, .20f, .12f));
        Material olive = MakeMat("Olive canopy", new Color(.25f, .34f, .17f));
        Material cypress = MakeMat("Cypress green", new Color(.10f, .23f, .18f));
        Material stone = MakeMat("Sea-rounded stone", new Color(.40f, .38f, .31f));
        Material blades = MakeMat("Sunlit grasses", new Color(.31f, .42f, .20f));
        Material bloom = MakeMat("Island wildflowers", new Color(.83f, .67f, .30f));
        for (int island = 0; island < 3; island++)
        {
            Vector3 center = new Vector3(island * 90f, 0f, 0f);
            for (int i = 0; i < 7; i++)
            {
                float a = (i * 137.5f + island * 29f) * Mathf.Deg2Rad;
                float radius = 6.3f + (i % 3) * .85f;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius); p.y = SampleTerrainHeight(p, island);
                if (i % 3 == 0)
                {
                    MakeSolidPrimitive("Cypress trunk", PrimitiveType.Cylinder, p + Vector3.up * .85f, new Vector3(.16f, .85f, .16f), trunk);
                    for (int tier = 0; tier < 4; tier++)
                    {
                        float h = .72f + tier * .53f, width = 1.18f - tier * .22f;
                        MakePrimitive("Cypress boughs", PrimitiveType.Sphere, p + Vector3.up * (h + .36f), new Vector3(width, 1.15f, width), cypress, null);
                    }
                }
                else
                {
                    var branch = MakeSolidPrimitive("Olive tree trunk", PrimitiveType.Cylinder, p + Vector3.up * 1.0f, new Vector3(.22f, 1.0f, .22f), trunk);
                    branch.transform.rotation = Quaternion.Euler(0f, i * 23f, i % 2 == 0 ? 8f : -7f);
                    for (int b = 0; b < 6; b++)
                    {
                        float angle = b * Mathf.PI / 3f;
                        MakePrimitive("Olive leaf canopy", PrimitiveType.Sphere, p + new Vector3(Mathf.Cos(angle) * .58f, 1.75f + (b % 2) * .28f, Mathf.Sin(angle) * .58f), new Vector3(1.25f, .83f, 1.15f), olive, null);
                    }
                }
            }
            // Scatter low rocks along the edge of the island and meadow flowers farther inland.
            for (int i = 0; i < 32; i++)
            {
                float a = i * 2.39996f, r = 35f + (i % 4) * .45f;
                Vector3 p = center + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r); p.y = SampleTerrainHeight(p, island);
                var rock = MakeSolidPrimitive("Rounded shore rock", PrimitiveType.Sphere, p, new Vector3(.55f + (i % 3) * .16f, .30f, .44f + (i % 2) * .19f), stone);
                rock.transform.rotation = Quaternion.Euler(i * 13f, i * 29f, i * 17f);
            }
            Mesh cover = BuildGrassMesh(island);
            var groundCover = new GameObject("Wildflowers and grass | island " + (island + 1));
            groundCover.transform.position = center;
            groundCover.AddComponent<MeshFilter>().sharedMesh = cover;
            groundCover.AddComponent<MeshRenderer>().sharedMaterial = blades;
            // Tiny flower heads add color near paths without turning the whole island into a lawn.
            var random = new System.Random(island * 441 + 7);
            for (int f = 0; f < 42; f++)
            {
                float x = ((float)random.NextDouble() * 2f - 1f) * 9f, z = ((float)random.NextDouble() * 2f - 1f) * 9f;
                if (NearBuilding(x, z, island)) continue;
                Vector3 flower = center + new Vector3(x, 0f, z); flower.y = SampleTerrainHeight(flower, island) + .18f;
                MakePrimitive("Wildflower", PrimitiveType.Sphere, flower, Vector3.one * .10f, bloom, groundCover.transform);
            }
            if (island == 1) BuildDeepForest(center, trunk, olive, cypress);
        }
    }

    static void BuildDeepForest(Vector3 center, Material bark, Material leaves, Material pine)
    {
        var random = new System.Random(92017);
        for (int row = 0; row < 6; row++)
        for (int column = -4; column <= 4; column++)
        {
            if (random.NextDouble() < .16) continue;
            float x = column * 6.8f + ((row % 2) * 2.4f);
            float z = 13.5f + row * 4.6f;
            if (new Vector2(x, z).magnitude > 36f) continue;
            Vector3 p = center + new Vector3(x, 0f, z); p.y = SampleTerrainHeight(p, 1);
            bool isCypress = (row + column + 20) % 3 == 0;
            float treeHeight = 5.5f + (float)random.NextDouble() * 2.6f;
            MakeSolidPrimitive("Forest tree trunk", PrimitiveType.Cylinder, p + Vector3.up * (treeHeight * .32f), new Vector3(.28f, treeHeight * .32f, .28f), bark);
            if (isCypress)
            {
                for (int tier = 0; tier < 5; tier++)
                {
                    float h = .55f + tier * treeHeight * .16f, w = 2.6f - tier * .38f;
                    MakePrimitive("Tall cypress crown", PrimitiveType.Sphere, p + Vector3.up * h, new Vector3(w, 2.2f, w), pine, null);
                }
            }
            else
            {
                for (int b = 0; b < 7; b++)
                {
                    float a = b * Mathf.PI * 2f / 7f;
                    Vector3 crown = p + new Vector3(Mathf.Cos(a) * 1.1f, treeHeight * .62f + (b % 3) * .42f, Mathf.Sin(a) * 1.1f);
                    MakePrimitive("Broad forest canopy", PrimitiveType.Sphere, crown, new Vector3(2.8f, 2.1f, 2.6f), leaves, null);
                }
            }
            if (row % 2 == 0)
                for (int bush = 0; bush < 2; bush++)
                    MakePrimitive("Forest undergrowth", PrimitiveType.Sphere, p + new Vector3(bush == 0 ? -1.4f : 1.4f, .34f, .8f), new Vector3(1.3f, .65f, 1.2f), leaves, null);
        }
        // A sunlit trail of stone markers leads from the cove into the trees.
        for (int i = 0; i < 12; i++)
        {
            Vector3 marker = center + new Vector3(-2f + Mathf.Sin(i * .65f) * 1.7f, 0f, 9f + i * 2.2f); marker.y = SampleTerrainHeight(marker, 1) + .06f;
            MakePrimitive("Forest trail marker", PrimitiveType.Sphere, marker, new Vector3(.35f, .13f, .42f), MakeMat("Trail stone", new Color(.62f, .56f, .42f)), null);
        }
    }

    static Mesh BuildGrassMesh(int seed)
    {
        var vertices = new List<Vector3>(4800); var triangles = new List<int>(4800);
        var random = new System.Random(seed * 911 + 12);
        for (int i = 0; i < 360; i++)
        {
            float x = ((float)random.NextDouble() * 2f - 1f) * 9.6f;
            float z = ((float)random.NextDouble() * 2f - 1f) * 9.6f;
            if (NearBuilding(x, z, seed)) continue;
            float y = SampleTerrainHeight(new Vector3(seed * 90f + x, 0f, z), seed) + .02f + (float)random.NextDouble() * .04f;
            for (int b = 0; b < 3; b++)
            {
                float a = (float)random.NextDouble() * Mathf.PI;
                Vector3 side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * .045f;
                Vector3 tip = new Vector3(Mathf.Cos(a + 1.3f), .20f + (float)random.NextDouble() * .16f, Mathf.Sin(a + 1.3f)) * .09f;
                int n = vertices.Count;
                vertices.Add(new Vector3(x, y, z) - side); vertices.Add(new Vector3(x, y, z) + side); vertices.Add(new Vector3(x, y, z) + tip);
                triangles.Add(n); triangles.Add(n + 2); triangles.Add(n + 1);
                triangles.Add(n); triangles.Add(n + 1); triangles.Add(n + 2);
            }
        }
        var mesh = new Mesh { name = "Batched wild grasses" }; mesh.SetVertices(vertices); mesh.SetTriangles(triangles, 0); mesh.RecalculateNormals(); return mesh;
    }

    static bool NearBuilding(float x, float z, int island)
    {
        for (int j = 0; j < 4; j++)
        {
            float a = (island * 41f + j * 83f) * Mathf.Deg2Rad;
            Vector2 h = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 7f;
            if (Vector2.Distance(new Vector2(x, z), h) < 2.1f) return true;
        }
        return false;
    }

    static void AddAnimatedWater()
    {
        const int side = 54; const float width = 260f;
        var mesh = new Mesh { name = "Water ripples" };
        var vertices = new Vector3[(side + 1) * (side + 1)]; var uvs = new Vector2[vertices.Length]; var tris = new int[side * side * 6];
        for (int z = 0; z <= side; z++) for (int x = 0; x <= side; x++)
        {
            int index = z * (side + 1) + x;
            vertices[index] = new Vector3((x / (float)side - .5f) * width, 0f, (z / (float)side - .5f) * width);
            uvs[index] = new Vector2(x / (float)side, z / (float)side);
        }
        int t = 0;
        for (int z = 0; z < side; z++) for (int x = 0; x < side; x++)
        {
            int a = z * (side + 1) + x, b = a + 1, c = a + side + 1, d = c + 1;
            tris[t++] = a; tris[t++] = c; tris[t++] = b; tris[t++] = b; tris[t++] = c; tris[t++] = d;
        }
        mesh.vertices = vertices; mesh.uv = uvs; mesh.triangles = tris; mesh.RecalculateNormals();
        var water = new GameObject("Glassy animated sea"); water.transform.position = new Vector3(90f, -1.12f, 0f);
        water.AddComponent<MeshFilter>().sharedMesh = mesh;
        Material waterMaterial = MakeMat("Textured turquoise sea", Color.white, .94f, .22f);
        waterMaterial.mainTexture = MakeWaterTexture(); waterMaterial.mainTextureScale = new Vector2(5f, 5f);
        waterMaterial.EnableKeyword("_NORMALMAP"); waterMaterial.SetTexture("_BumpMap", MakeWaterNormal()); waterMaterial.SetFloat("_BumpScale", .28f);
        water.AddComponent<MeshRenderer>().sharedMaterial = waterMaterial;
        water.AddComponent<WaterRipple>();
    }

    static Texture2D MakeWaterTexture()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGB24, true) { name = "Aegean water color variations", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
        var pixels = new Color[size * size];
        Color deep = new Color(.018f, .19f, .30f), shallow = new Color(.10f, .48f, .55f), sunGlint = new Color(.40f, .65f, .61f);
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            float broad = Mathf.PerlinNoise(x * .045f, y * .035f);
            float ripples = Mathf.PerlinNoise(x * .19f + 8f, y * .16f + 21f);
            Color c = Color.Lerp(deep, shallow, broad);
            if (ripples > .71f) c = Color.Lerp(c, sunGlint, (ripples - .71f) * 1.5f);
            pixels[y * size + x] = c;
        }
        texture.SetPixels(pixels); texture.Apply(true, true); return texture;
    }

    static Texture2D MakeWaterNormal()
    {
        const int size = 128;
        var texture = new Texture2D(size, size, TextureFormat.RGB24, true) { name = "Small wind-driven water normals", wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
        {
            float n = Mathf.PerlinNoise(x * .13f, y * .08f);
            float nx = Mathf.PerlinNoise((x + 1) * .13f, y * .08f) - n;
            float ny = Mathf.PerlinNoise(x * .13f, (y + 1) * .08f) - n;
            Vector3 normal = new Vector3(-nx * 12f, 1f, -ny * 12f).normalized;
            pixels[y * size + x] = new Color(normal.x * .5f + .5f, normal.y * .5f + .5f, normal.z * .5f + .5f);
        }
        texture.SetPixels(pixels); texture.Apply(true, true); return texture;
    }

    static void ReplaceCatModel()
    {
        GameObject player = GameObject.Find("Player Cat"); GameObject oldModel = GameObject.Find("Ginger cat");
        if (player && oldModel)
        {
            foreach (Renderer r in oldModel.GetComponentsInChildren<Renderer>()) r.enabled = false;
            Transform art = new GameObject("Detailed ginger tabby").transform; art.SetParent(oldModel.transform, false);
            BuildCat(art, new Color(.81f, .36f, .13f), false);
            CatArtAnimator animator = art.GetComponent<CatArtAnimator>();
            if (animator) animator.SetController(player.GetComponent<CharacterController>());
        }
        GameObject kitten = FindSceneObject("Your kitten");
        if (kitten)
        {
            foreach (Renderer r in kitten.GetComponentsInChildren<Renderer>()) r.enabled = false;
            foreach (Collider c in kitten.GetComponentsInChildren<Collider>()) c.enabled = false;
            kitten.transform.localScale = Vector3.one;
            kitten.transform.position = new Vector3(183f, .22f, 4f);
            Transform art = new GameObject("Little golden kitten").transform; art.SetParent(kitten.transform, false);
            BuildCat(art, new Color(.91f, .65f, .33f), true);
        }
    }

    static GameObject FindSceneObject(string objectName)
    {
        foreach (GameObject candidate in Resources.FindObjectsOfTypeAll<GameObject>())
            if (candidate.name == objectName && candidate.scene.IsValid()) return candidate;
        return null;
    }

    static void BuildCat(Transform root, Color furColor, bool small)
    {
        root.localScale = small ? Vector3.one * .62f : Vector3.one;
        Material fur = MakeMat("Velvety ginger fur", furColor);
        Material stripe = MakeMat("Deep tabby stripes", Color.Lerp(furColor, new Color(.19f, .08f, .025f), .43f));
        Material cream = MakeMat("Cream muzzle", new Color(.94f, .81f, .61f));
        Material pink = MakeMat("Pink nose and ears", new Color(.77f, .31f, .28f));
        Material iris = MakeMat("Bright feline eyes", new Color(.42f, .68f, .22f), .72f);
        Material pupil = MakeMat("Slit pupils", new Color(.035f, .025f, .018f));
        Material glint = MakeMat("Eye sparkle", new Color(1f, .96f, .80f), .8f);
        Part(root, "Long curved torso", PrimitiveType.Sphere, new Vector3(0f, .55f, -.08f), new Vector3(.66f, .52f, 1.12f), fur);
        Part(root, "Shoulder muscles", PrimitiveType.Sphere, new Vector3(0f, .56f, .31f), new Vector3(.70f, .55f, .64f), fur);
        Part(root, "Cream chest patch", PrimitiveType.Sphere, new Vector3(0f, .47f, .48f), new Vector3(.43f, .40f, .36f), cream);
        Transform head = Part(root, "Cat head", PrimitiveType.Sphere, new Vector3(0f, .98f, .60f), new Vector3(.70f, .64f, .68f), fur);
        Part(root, "Left muzzle pad", PrimitiveType.Sphere, new Vector3(-.13f, .80f, .91f), new Vector3(.25f, .18f, .22f), cream);
        Part(root, "Right muzzle pad", PrimitiveType.Sphere, new Vector3(.13f, .80f, .91f), new Vector3(.25f, .18f, .22f), cream);
        Part(root, "Tiny pink nose", PrimitiveType.Sphere, new Vector3(0f, .84f, 1.02f), new Vector3(.085f, .065f, .07f), pink);
        List<Transform> legs = new List<Transform>();
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 eye = new Vector3(side * .18f, 1.055f, .91f);
            Part(root, "Cream eye surround", PrimitiveType.Sphere, eye, new Vector3(.18f, .20f, .095f), cream);
            Part(root, "Green iris", PrimitiveType.Sphere, eye + new Vector3(0f, 0f, .06f), new Vector3(.12f, .15f, .05f), iris);
            Part(root, "Vertical slit pupil", PrimitiveType.Sphere, eye + new Vector3(0f, 0f, .10f), new Vector3(.04f, .115f, .027f), pupil);
            Part(root, "Eye glimmer", PrimitiveType.Sphere, eye + new Vector3(-.035f, .045f, .125f), Vector3.one * .033f, glint);
            Ear(root, side * .23f, 1.30f, .42f, fur, .17f, .40f);
            Ear(root, side * .23f, 1.34f, .47f, pink, .095f, .26f);
            for (int w = 0; w < 3; w++)
            {
                Vector3 a = new Vector3(side * .20f, .79f - w * .045f, .95f);
                Vector3 b = new Vector3(side * (.76f + w * .08f), .79f - w * .10f, .98f);
                Rod(root, a, b, .010f, cream);
            }
            for (int row = 0; row < 2; row++)
            {
                Transform leg = new GameObject(row == 0 ? "Front leg" : "Hind leg").transform;
                leg.SetParent(root, false); leg.localPosition = new Vector3(side * .24f, .42f, row == 0 ? .34f : -.44f); legs.Add(leg);
                Part(leg, "Leg", PrimitiveType.Capsule, new Vector3(0f, -.20f, 0f), new Vector3(.19f, .34f, .20f), fur);
                Part(leg, "Soft paw", PrimitiveType.Sphere, new Vector3(0f, -.39f, .05f), new Vector3(.22f, .12f, .27f), fur);
            }
        }
        for (int i = 0; i < 5; i++)
            Part(root, "Tabby crown stripe", PrimitiveType.Sphere, new Vector3(0f, .91f - Mathf.Abs(i - 2) * .015f, -.52f + i * .22f), new Vector3(.43f, .045f, .06f), stripe);
        for (int i = 0; i < 3; i++)
            Part(root, "Tabby flank marking", PrimitiveType.Sphere, new Vector3(.30f, .70f, -.42f + i * .25f), new Vector3(.055f, .18f, .09f), stripe);
        var tail = root.gameObject.AddComponent<LineRenderer>();
        tail.useWorldSpace = false; tail.positionCount = 5; tail.startWidth = .19f; tail.endWidth = .055f; tail.numCapVertices = 4; tail.numCornerVertices = 4; tail.sharedMaterial = fur;
        tail.SetPositions(new[] { new Vector3(0f,.60f,-.65f), new Vector3(.02f,.82f,-.82f), new Vector3(.07f,1.15f,-.91f), new Vector3(.13f,1.43f,-.78f), new Vector3(.10f,1.58f,-.57f) });
    }

    static void Ear(Transform root, float x, float y, float z, Material material, float width, float height)
    {
        var mesh = new Mesh { name = "Pointed feline ear" };
        mesh.vertices = new[] { new Vector3(-width,0,0), new Vector3(width,0,0), new Vector3(0,height,0), new Vector3(-width,0,.07f), new Vector3(width,0,.07f), new Vector3(0,height,.07f) };
        mesh.triangles = new[] { 0,2,1, 3,4,5, 0,1,4, 0,4,3, 1,2,5, 1,5,4, 2,0,3, 2,3,5 }; mesh.RecalculateNormals();
        var go = new GameObject("Triangular ear"); go.transform.SetParent(root, false); go.transform.localPosition = new Vector3(x,y,z);
        go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = material;
    }

    static void Rod(Transform root, Vector3 a, Vector3 b, float thickness, Material mat)
    {
        Vector3 d = b - a; Transform rod = Part(root, "Whisker", PrimitiveType.Cylinder, (a+b)*.5f, new Vector3(thickness, d.magnitude*.5f, thickness), mat);
        rod.localRotation = Quaternion.FromToRotation(Vector3.up, d.normalized);
    }

    static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 localPosition, Vector3 scale, Material mat)
    {
        GameObject part = GameObject.CreatePrimitive(type); part.name = name; part.transform.SetParent(parent, false); part.transform.localPosition = localPosition; part.transform.localScale = scale;
        Collider col = part.GetComponent<Collider>(); if (col) Object.Destroy(col); part.GetComponent<Renderer>().sharedMaterial = mat; return part.transform;
    }

    static GameObject MakePrimitive(string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material, Transform parent)
    {
        GameObject obj = GameObject.CreatePrimitive(type); obj.name = name;
        if (parent) obj.transform.SetParent(parent, true);
        obj.transform.position = position; obj.transform.localScale = scale; obj.GetComponent<Renderer>().sharedMaterial = material;
        Collider c = obj.GetComponent<Collider>(); if (c) Object.Destroy(c); return obj;
    }

    static GameObject MakeSolidPrimitive(string name, PrimitiveType type, Vector3 position, Vector3 scale, Material material)
    {
        GameObject obj = GameObject.CreatePrimitive(type); obj.name = name; obj.transform.position = position; obj.transform.localScale = scale;
        obj.GetComponent<Renderer>().sharedMaterial = material; return obj;
    }
}

public class CatArtAnimator : MonoBehaviour
{
    CharacterController controller; Transform[] legs; LineRenderer tail; Transform head; Vector3[] tailBase;
    public void SetController(CharacterController c) { controller = c; }
    public CatArtAnimator Initialize(List<Transform> l, LineRenderer t, Transform h) { legs = l.ToArray(); tail = t; head = h; tailBase = new Vector3[tail.positionCount]; tail.GetPositions(tailBase); return this; }
    void Update()
    {
        bool moving = controller && controller.velocity.sqrMagnitude > .08f;
        float gait = moving ? Mathf.Sin(Time.time * 11f) * 24f : 0f;
        if (legs != null) for (int i = 0; i < legs.Length; i++) legs[i].localRotation = Quaternion.Euler((i % 2 == 0 ? gait : -gait), 0f, 0f);
        if (tail && tailBase != null) for (int i = 0; i < tailBase.Length; i++) tail.SetPosition(i, tailBase[i] + new Vector3(Mathf.Sin(Time.time * 2f + i * .45f) * .06f * i, 0f, 0f));
        if (head) head.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * (moving ? 9f : .8f)) * (moving ? 2f : 1f), 0f, 0f);
    }
}

public class WaterRipple : MonoBehaviour
{
    Mesh mesh; Vector3[] original;
    void Start() { mesh = GetComponent<MeshFilter>().mesh; original = mesh.vertices; }
    void Update()
    {
        if (!mesh) return;
        Vector3[] v = mesh.vertices;
        for (int i = 0; i < v.Length; i++) v[i].y = Mathf.Sin((original[i].x + Time.time * 1.7f) * .18f) * .075f + Mathf.Cos((original[i].z - Time.time) * .14f) * .06f;
        mesh.vertices = v; mesh.RecalculateNormals();
    }
}
