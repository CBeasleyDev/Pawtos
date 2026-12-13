using System.Collections.Generic;
using UnityEngine;

namespace Pawtos
{
    /// <summary>
    /// Procedural helpers: materials, primitives, meshes, textures and synthesized sounds.
    /// Everything in the prototype is generated at runtime, so no art assets are required.
    /// Swap these out for authored models/textures later.
    /// </summary>
    public static class Proc
    {
        static readonly Dictionary<string, Material> matCache = new Dictionary<string, Material>();
        static Shader standard;

        public static Shader Standard
        {
            get
            {
                if (!standard) standard = Shader.Find("Standard");
                if (!standard) standard = Shader.Find("Legacy Shaders/Diffuse");
                return standard;
            }
        }

        // ------------------------------------------------------------------ materials

        public static Material Mat(Color c, float gloss = 0.12f, float metal = 0f, float emission = 0f)
        {
            string key = ColorUtility.ToHtmlStringRGBA(c) + "|" + gloss + "|" + metal + "|" + emission;
            if (matCache.TryGetValue(key, out Material cached) && cached) return cached;
            var m = new Material(Standard) { name = "Pawtos " + key, color = c };
            m.SetFloat("_Glossiness", gloss);
            m.SetFloat("_Metallic", metal);
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * emission);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            matCache[key] = m;
            return m;
        }

        public static Material TexMat(string name, Texture2D tex, Vector2 tiling, float gloss = 0.08f)
        {
            var m = new Material(Standard) { name = name, color = Color.white, mainTexture = tex };
            m.mainTextureScale = tiling;
            m.SetFloat("_Glossiness", gloss);
            return m;
        }

        // ------------------------------------------------------------------ primitives

        /// <summary>World-space primitive. Parent must be unscaled.</summary>
        public static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale,
            Material mat, bool collider = true, Quaternion? rot = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            if (parent) go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot ?? Quaternion.identity);
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        /// <summary>Local-space primitive without a collider (used for character/prop models).</summary>
        public static Transform Part(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 localScale,
            Material mat, Vector3? localEuler = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = localEuler ?? Vector3.zero;
            go.transform.localScale = localScale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        public static Transform Pivot(Transform parent, string name, Vector3 localPos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPos;
            return t;
        }

        public static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material mat, Vector3 pos, Vector3 scale,
            Quaternion? rot = null, bool meshCollider = false)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot ?? Quaternion.identity);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (meshCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        // ------------------------------------------------------------------ meshes

        static Mesh cone, pyramid;

        /// <summary>Unit cone: base radius 0.5 at y=0, tip at y=1.</summary>
        public static Mesh Cone
        {
            get
            {
                if (cone) return cone;
                const int seg = 24;
                var v = new List<Vector3>(); var t = new List<int>();
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i * Mathf.PI * 2f / seg, a1 = (i + 1) * Mathf.PI * 2f / seg;
                    Vector3 p0 = new Vector3(Mathf.Cos(a0) * .5f, 0, Mathf.Sin(a0) * .5f);
                    Vector3 p1 = new Vector3(Mathf.Cos(a1) * .5f, 0, Mathf.Sin(a1) * .5f);
                    int n = v.Count;
                    v.Add(p0); v.Add(Vector3.up); v.Add(p1);   // side
                    t.Add(n); t.Add(n + 1); t.Add(n + 2);
                    n = v.Count;
                    v.Add(p0); v.Add(p1); v.Add(Vector3.zero); // base
                    t.Add(n); t.Add(n + 1); t.Add(n + 2);
                }
                cone = new Mesh { name = "Cone" };
                cone.SetVertices(v); cone.SetTriangles(t, 0); cone.RecalculateNormals(); cone.RecalculateBounds();
                return cone;
            }
        }

        /// <summary>Thin triangular wedge used for cat ears (base width 1, height 1, depth .35).</summary>
        public static Mesh Ear
        {
            get
            {
                if (pyramid) return pyramid;
                var v = new[]
                {
                    new Vector3(-.5f, 0, 0), new Vector3(.5f, 0, 0), new Vector3(0, 1, .05f),
                    new Vector3(-.5f, 0, -.35f), new Vector3(.5f, 0, -.35f), new Vector3(0, 1, -.1f)
                };
                var t = new[] { 0, 2, 1, 3, 4, 5, 0, 3, 5, 0, 5, 2, 1, 2, 5, 1, 5, 4, 0, 1, 4, 0, 4, 3 };
                pyramid = new Mesh { name = "Ear", vertices = v, triangles = t };
                pyramid.RecalculateNormals();
                return pyramid;
            }
        }

        public static Mesh Grid(int cells, float size, float uvTiles)
        {
            var mesh = new Mesh { name = "Grid" };
            int n = cells + 1;
            var v = new Vector3[n * n]; var uv = new Vector2[n * n]; var t = new int[cells * cells * 6];
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                v[z * n + x] = new Vector3((x / (float)cells - .5f) * size, 0, (z / (float)cells - .5f) * size);
                uv[z * n + x] = new Vector2(x / (float)cells, z / (float)cells) * uvTiles;
            }
            int i = 0;
            for (int z = 0; z < cells; z++)
            for (int x = 0; x < cells; x++)
            {
                int a = z * n + x, b = a + 1, c = a + n, d = c + 1;
                t[i++] = a; t[i++] = c; t[i++] = b; t[i++] = b; t[i++] = c; t[i++] = d;
            }
            mesh.vertices = v; mesh.uv = uv; mesh.triangles = t;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------------------------ textures

        public static Texture2D NoiseTexture(string name, Color a, Color b, float scale, int seed, float speckle = .1f, int size = 128)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = name, wrapMode = TextureWrapMode.Repeat, anisoLevel = 4 };
            var px = new Color[size * size];
            var rng = new System.Random(seed);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                // Tileable noise by sampling a torus-like wrap of Perlin noise.
                float n = TileNoise(x, y, size, scale, seed) * .7f + TileNoise(x, y, size, scale * 3f, seed + 31) * .3f;
                Color c = Color.Lerp(a, b, n);
                c *= 1f + ((float)rng.NextDouble() - .5f) * speckle;
                c.a = 1f;
                px[y * size + x] = c;
            }
            tex.SetPixels(px); tex.Apply(true);
            return tex;
        }

        static float TileNoise(int x, int y, int size, float scale, int seed)
        {
            float u = x / (float)size, v = y / (float)size;
            float s = seed * 13.17f;
            // Blend four offset samples so the texture wraps without seams.
            float n00 = Mathf.PerlinNoise(s + u * scale, s + v * scale);
            float n10 = Mathf.PerlinNoise(s + (u - 1) * scale, s + v * scale);
            float n01 = Mathf.PerlinNoise(s + u * scale, s + (v - 1) * scale);
            float n11 = Mathf.PerlinNoise(s + (u - 1) * scale, s + (v - 1) * scale);
            return Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v);
        }

        public static Texture2D NormalFromNoise(string name, float scale, float strength, int seed, int size = 128)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = name, wrapMode = TextureWrapMode.Repeat };
            var h = new float[size, size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) h[x, y] = TileNoise(x, y, size, scale, seed);
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = h[(x + 1) % size, y] - h[(x - 1 + size) % size, y];
                float dy = h[x, (y + 1) % size] - h[x, (y - 1 + size) % size];
                Vector3 n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                px[y * size + x] = new Color(n.x * .5f + .5f, n.y * .5f + .5f, n.z * .5f + .5f, 1);
            }
            tex.SetPixels(px); tex.Apply(true);
            return tex;
        }

        /// <summary>Draws concentric rings: each entry is (radius 0..1, color). Largest first.</summary>
        public static Texture2D Rings(int size, params (float radius, Color color)[] rings)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[size * size];
            float c = (size - 1) * .5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = new Vector2(x - c, y - c).magnitude / c;
                Color col = new Color(0, 0, 0, 0);
                float aa = 1.5f / c;
                foreach (var r in rings)
                {
                    float k = Mathf.Clamp01((r.radius - d) / aa);
                    if (k > 0) col = Color.Lerp(col, r.color, k * r.color.a);
                    col.a = Mathf.Max(col.a, k * r.color.a);
                }
                px[y * size + x] = col;
            }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        public static Texture2D EvilEyeIcon(int size = 128)
        {
            return Rings(size,
                (1.00f, new Color(.62f, .45f, .10f)),
                (0.92f, new Color(.98f, .80f, .30f)),
                (0.80f, new Color(.04f, .16f, .55f)),
                (0.58f, new Color(.97f, .97f, 1f)),
                (0.38f, new Color(.35f, .70f, .97f)),
                (0.17f, new Color(.03f, .03f, .06f)),
                (0.06f, new Color(1f, 1f, 1f)));
        }

        public static Texture2D Arrow(int size = 64)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[size * size];
            Vector2 tip = new Vector2(.5f, .95f), l = new Vector2(.15f, .08f), r = new Vector2(.85f, .08f), notch = new Vector2(.5f, .3f);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + .5f) / size, (y + .5f) / size);
                bool inside = InTri(p, tip, l, notch) || InTri(p, tip, notch, r);
                bool border = !inside && (InTri(p, tip + new Vector2(0, .04f), l + new Vector2(-.05f, -.04f), notch + new Vector2(0, -.06f)) ||
                                           InTri(p, tip + new Vector2(0, .04f), notch + new Vector2(0, -.06f), r + new Vector2(.05f, -.04f)));
                px[y * size + x] = inside ? new Color(1f, .55f, .15f) : border ? new Color(.1f, .05f, 0f, 1f) : new Color(0, 0, 0, 0);
            }
            tex.SetPixels(px); tex.Apply();
            return tex;
        }

        static bool InTri(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d1 = Sign(p, a, b), d2 = Sign(p, b, c), d3 = Sign(p, c, a);
            bool neg = d1 < 0 || d2 < 0 || d3 < 0, pos = d1 > 0 || d2 > 0 || d3 > 0;
            return !(neg && pos);
        }

        static float Sign(Vector2 p1, Vector2 p2, Vector2 p3) => (p1.x - p3.x) * (p2.y - p3.y) - (p2.x - p3.x) * (p1.y - p3.y);

        public static Sprite ToSprite(Texture2D tex) =>
            Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f, .5f), 100f);

        // ------------------------------------------------------------------ audio

        const int Rate = 44100;

        public static AudioClip CoinChime()
        {
            return Synth("Coin chime", .45f, t =>
            {
                float f = t < .08f ? 1318.5f : 1975.5f;
                float env = Mathf.Exp(-(t < .08f ? t : t - .08f) * 9f);
                return (Mathf.Sin(2 * Mathf.PI * f * t) + .3f * Mathf.Sin(4 * Mathf.PI * f * t)) * env * .35f;
            });
        }

        public static AudioClip Meow()
        {
            float phase = 0f;
            return Synth("Meow", .62f, t =>
            {
                float k = t / .62f;
                // "mi-aa-ow": pitch rises then falls, with vowel-ish harmonics.
                float pitch = Mathf.Lerp(560f, 820f, Mathf.Sin(Mathf.Clamp01(k * 1.4f) * Mathf.PI * .5f)) - Mathf.Max(0, k - .55f) * 700f;
                pitch *= 1f + Mathf.Sin(t * 38f) * .015f;
                phase += 2 * Mathf.PI * pitch / Rate;
                float formant = Mathf.Lerp(.25f, .7f, Mathf.Sin(k * Mathf.PI));
                float s = Mathf.Sin(phase) + formant * Mathf.Sin(phase * 2f) + .35f * Mathf.Sin(phase * 3f) + .15f * Mathf.Sin(phase * 4f);
                float env = Mathf.Clamp01(k * 12f) * Mathf.Clamp01((1f - k) * 5f);
                return s * env * .18f;
            });
        }

        public static AudioClip Noise(string name, float length, float decay, float volume, int seed)
        {
            var rng = new System.Random(seed);
            float last = 0;
            return Synth(name, length, t =>
            {
                float n = (float)rng.NextDouble() * 2 - 1;
                last = Mathf.Lerp(last, n, .35f);
                return last * Mathf.Exp(-t * decay) * volume;
            });
        }

        public static AudioClip Blip(string name, float from, float to, float length, float volume)
        {
            float phase = 0;
            return Synth(name, length, t =>
            {
                float k = t / length;
                phase += 2 * Mathf.PI * Mathf.Lerp(from, to, k) / Rate;
                return Mathf.Sin(phase) * (1 - k) * volume;
            });
        }

        /// <summary>Looping soft surf: filtered noise with a slow swell.</summary>
        public static AudioClip Waves()
        {
            var rng = new System.Random(7);
            float a = 0, b = 0;
            const float len = 8f;
            return Synth("Waves", len, t =>
            {
                float n = (float)rng.NextDouble() * 2 - 1;
                a = Mathf.Lerp(a, n, .05f);
                b = Mathf.Lerp(b, a, .2f);
                float swell = .55f + .45f * Mathf.Sin(t / len * Mathf.PI * 2f * 2f);
                float edge = Mathf.Clamp01(t * 2f) * Mathf.Clamp01((len - t) * 2f); // avoid click at loop
                return b * swell * 1.6f * Mathf.Lerp(.6f, 1f, edge);
            });
        }

        static AudioClip Synth(string name, float seconds, System.Func<float, float> f)
        {
            int count = Mathf.CeilToInt(seconds * Rate);
            var data = new float[count];
            for (int i = 0; i < count; i++) data[i] = Mathf.Clamp(f(i / (float)Rate), -1f, 1f);
            var clip = AudioClip.Create(name, count, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
