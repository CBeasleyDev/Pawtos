using UnityEngine;

namespace Pawtos
{
    /// <summary>
    /// Collectible "mati" (evil eye) coin: gold rim with the classic navy / white / light-blue / black eye
    /// on both faces. Spins, bobs, and is collected by touching it.
    /// </summary>
    public class EvilEyeCoin : MonoBehaviour
    {
        static Material gold, navy, white, sky, black;
        PawtosGame game;
        Vector3 home;
        float phase;
        bool collected;

        public static EvilEyeCoin Spawn(PawtosGame game, Transform parent, Vector3 position)
        {
            if (!gold)
            {
                gold = Proc.Mat(new Color(1f, .78f, .25f), .85f, .9f, .35f);
                navy = Proc.Mat(new Color(.03f, .14f, .55f), .7f, 0f, .25f);
                white = Proc.Mat(new Color(.96f, .96f, 1f), .7f, 0f, .25f);
                sky = Proc.Mat(new Color(.3f, .68f, .98f), .7f, 0f, .35f);
                black = Proc.Mat(new Color(.02f, .02f, .03f), .9f);
            }

            var root = new GameObject("Evil Eye Coin");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            var disc = Proc.Pivot(root.transform, "Disc", Vector3.zero);
            disc.localEulerAngles = new Vector3(90, 0, 0); // cylinder axis -> facing horizontally
            // Each inner ring is a touch thicker so it shows on both faces without z-fighting.
            Proc.Part(disc, PrimitiveType.Cylinder, "Gold Rim", Vector3.zero, new Vector3(.46f, .028f, .46f), gold);
            Proc.Part(disc, PrimitiveType.Cylinder, "Navy", Vector3.zero, new Vector3(.38f, .034f, .38f), navy);
            Proc.Part(disc, PrimitiveType.Cylinder, "White", Vector3.zero, new Vector3(.28f, .039f, .28f), white);
            Proc.Part(disc, PrimitiveType.Cylinder, "Light Blue", Vector3.zero, new Vector3(.19f, .044f, .19f), sky);
            Proc.Part(disc, PrimitiveType.Cylinder, "Pupil", Vector3.zero, new Vector3(.085f, .049f, .085f), black);
            Proc.Part(disc, PrimitiveType.Sphere, "Glint", new Vector3(.025f, .05f, -.025f), new Vector3(.03f, .01f, .03f), white);
            Proc.Part(disc, PrimitiveType.Sphere, "Glint", new Vector3(.025f, -.05f, -.025f), new Vector3(.03f, .01f, .03f), white);

            var coin = root.AddComponent<EvilEyeCoin>();
            coin.game = game;
            coin.home = position;
            coin.phase = position.x * .37f + position.z * .21f;
            return coin;
        }

        public bool Collected => collected;

        void Update()
        {
            if (collected) return;
            float t = Time.time + phase;
            transform.position = home + Vector3.up * (Mathf.Sin(t * 2.4f) * .07f);
            transform.rotation = Quaternion.Euler(0, t * 110f, 0);

            if (game && game.Cat)
            {
                Vector3 catCenter = game.Cat.transform.position + Vector3.up * .3f;
                if ((catCenter - transform.position).sqrMagnitude < .75f * .75f) Collect();
            }
        }

        void Collect()
        {
            collected = true;
            game.OnCoinCollected(this);
            CoinBurst.Spawn(transform.position);
            Destroy(gameObject);
        }
    }

    /// <summary>Little sparkle burst when a coin is picked up.</summary>
    public class CoinBurst : MonoBehaviour
    {
        Transform[] bits; Vector3[] vel; float t;

        public static void Spawn(Vector3 at)
        {
            var go = new GameObject("Coin Sparkle");
            go.transform.position = at;
            var b = go.AddComponent<CoinBurst>();
            b.bits = new Transform[10]; b.vel = new Vector3[10];
            Material m1 = Proc.Mat(new Color(1f, .85f, .35f), .9f, 0, 2f), m2 = Proc.Mat(new Color(.35f, .7f, 1f), .9f, 0, 2f);
            for (int i = 0; i < 10; i++)
            {
                b.bits[i] = Proc.Part(go.transform, PrimitiveType.Cube, "Spark", Vector3.zero, Vector3.one * .06f, i % 2 == 0 ? m1 : m2);
                b.vel[i] = Quaternion.Euler(Random.Range(-70f, -20f), i * 36f, 0) * Vector3.forward * Random.Range(1.5f, 3f);
            }
        }

        void Update()
        {
            t += Time.deltaTime;
            for (int i = 0; i < bits.Length; i++)
            {
                vel[i] += Vector3.down * 6f * Time.deltaTime;
                bits[i].localPosition += vel[i] * Time.deltaTime;
                bits[i].localScale = Vector3.one * .06f * (1f - t / .6f);
                bits[i].Rotate(400 * Time.deltaTime, 300 * Time.deltaTime, 0);
            }
            if (t > .6f) Destroy(gameObject);
        }
    }
}
