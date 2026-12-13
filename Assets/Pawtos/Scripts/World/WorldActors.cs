using UnityEngine;

namespace Pawtos
{
    /// <summary>Something the cat can interact with by pressing E nearby.</summary>
    public abstract class Interactable : MonoBehaviour
    {
        public float radius = 2.2f;
        public abstract string Prompt { get; }
        public virtual bool Available => true;
        public abstract void Interact(PawtosGame game);
    }

    /// <summary>The grumpy fishermen who tossed you off their boat.</summary>
    public class Fisherman : Interactable, ISwattable
    {
        public string fishermanName = "Fisherman";
        Transform body;
        float shoutCooldown, wobble;

        public override string Prompt => "Talk to " + fishermanName;

        public static Fisherman Build(Transform parent, Vector3 pos, float yaw, string name, Color shirt, Color hat)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            Material skin = Proc.Mat(new Color(.78f, .56f, .42f));
            Material trousers = Proc.Mat(new Color(.18f, .2f, .26f));
            Transform body = Proc.Pivot(root, "Body", Vector3.zero);
            Proc.Part(body, PrimitiveType.Capsule, "Legs", new Vector3(0, .45f, 0), new Vector3(.42f, .45f, .32f), trousers);
            Proc.Part(body, PrimitiveType.Capsule, "Torso", new Vector3(0, 1.15f, 0), new Vector3(.55f, .42f, .4f), Proc.Mat(shirt));
            Proc.Part(body, PrimitiveType.Sphere, "Head", new Vector3(0, 1.72f, 0), new Vector3(.3f, .32f, .3f), skin);
            Proc.Part(body, PrimitiveType.Sphere, "Moustache", new Vector3(0, 1.66f, .14f), new Vector3(.16f, .05f, .06f), Proc.Mat(new Color(.25f, .2f, .18f)));
            Proc.Part(body, PrimitiveType.Cylinder, "Cap", new Vector3(0, 1.88f, 0), new Vector3(.32f, .05f, .32f), Proc.Mat(hat));
            Proc.Part(body, PrimitiveType.Cube, "Cap Brim", new Vector3(0, 1.85f, .15f), new Vector3(.28f, .02f, .16f), Proc.Mat(hat));
            Proc.Part(body, PrimitiveType.Capsule, "Arm L", new Vector3(-.33f, 1.1f, 0), new Vector3(.14f, .32f, .14f), Proc.Mat(shirt));
            Proc.Part(body, PrimitiveType.Capsule, "Arm R", new Vector3(.33f, 1.1f, 0), new Vector3(.14f, .32f, .14f), Proc.Mat(shirt));
            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, .95f, 0); col.height = 1.9f; col.radius = .3f;
            var f = root.gameObject.AddComponent<Fisherman>();
            f.fishermanName = name; f.body = body; f.radius = 2.6f;
            return f;
        }

        public override void Interact(PawtosGame game) => game.TalkToFisherman(this);

        public void OnSwatted(CatController cat) { Grumble(PawtosGame.Instance, "Ow! That's it, cat — scat!"); }

        public void Grumble(PawtosGame game, string line)
        {
            if (shoutCooldown > 0 || !game) return;
            shoutCooldown = 2.5f; wobble = .6f;
            game.Hud.ShowMessage(fishermanName, line, 3f);
        }

        void Update()
        {
            shoutCooldown -= Time.deltaTime;
            wobble = Mathf.Max(0, wobble - Time.deltaTime);
            // Idle sway, and an angry shake after being bothered.
            body.localRotation = Quaternion.Euler(0, Mathf.Sin(Time.time * 18f) * wobble * 25f, Mathf.Sin(Time.time * .8f + transform.position.x) * 2f);
            var game = PawtosGame.Instance;
            if (game && game.Cat)
            {
                Vector3 to = game.Cat.transform.position - transform.position; to.y = 0;
                if (to.magnitude < 6f && to.sqrMagnitude > .01f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), Time.deltaTime * 2f);
            }
        }
    }

    /// <summary>A lounging island cat that gives hints.</summary>
    public class IslandCat : Interactable, ISwattable
    {
        public string catName = "Island Cat";
        public string[] lines;
        public CatModel model;
        int next;
        public override string Prompt => "Chat with " + catName;

        void Update()
        {
            if (model) model.Animate(new CatPose { grounded = true }, Time.deltaTime);
        }

        public override void Interact(PawtosGame game)
        {
            if (lines == null || lines.Length == 0) return;
            game.Hud.ShowMessage(catName, lines[next % lines.Length], 5f);
            next++;
            game.PlayMeow(1.35f);
            if (model) model.MeowAnim();
        }

        public void OnSwatted(CatController cat) => PawtosGame.Instance.Hud.ShowMessage(catName, "Hsss! Rude.", 2.5f);
    }

    /// <summary>The story clue: your kitten's little blue collar and bell.</summary>
    public class KittenClue : Interactable
    {
        bool found;
        Vector3 home;
        public override string Prompt => "Sniff the little collar";
        public override bool Available => !found;
        void Start() { home = transform.position; }

        public override void Interact(PawtosGame game)
        {
            found = true;
            game.OnKittenClueFound();
            gameObject.SetActive(false);
        }

        void Update()
        {
            transform.position = home + Vector3.up * (Mathf.Sin(Time.time * 2f) * .05f);
            transform.Rotate(0, 50 * Time.deltaTime, 0);
        }
    }

    /// <summary>A rigidbody prop (pots, cups, fish) that clinks when swatted.</summary>
    public class KnockableProp : MonoBehaviour, ISwattable
    {
        public void OnSwatted(CatController cat) { if (PawtosGame.Instance) PawtosGame.Instance.OnPropKnocked(this); }
    }

    /// <summary>Seagull that circles overhead and scatters when the cat meows nearby.</summary>
    public class Seagull : MonoBehaviour
    {
        Vector3 center; float radius, height, speed, angle, scatter;
        Transform wingL, wingR;

        public static Seagull Build(Transform parent, Vector3 center, float radius, float height, int seed)
        {
            var go = new GameObject("Seagull");
            go.transform.SetParent(parent, false);
            Material white = Proc.Mat(new Color(.95f, .95f, .93f)), grey = Proc.Mat(new Color(.55f, .58f, .62f)), beak = Proc.Mat(new Color(.95f, .7f, .2f));
            Proc.Part(go.transform, PrimitiveType.Capsule, "Body", Vector3.zero, new Vector3(.18f, .2f, .18f), white, new Vector3(90, 0, 0));
            Proc.Part(go.transform, PrimitiveType.Sphere, "Head", new Vector3(0, .05f, .2f), Vector3.one * .13f, white);
            Proc.Part(go.transform, PrimitiveType.Cube, "Beak", new Vector3(0, .04f, .29f), new Vector3(.03f, .03f, .08f), beak);
            var g = go.AddComponent<Seagull>();
            g.wingL = Proc.Pivot(go.transform, "Wing L", new Vector3(-.06f, .03f, 0));
            g.wingR = Proc.Pivot(go.transform, "Wing R", new Vector3(.06f, .03f, 0));
            Proc.Part(g.wingL, PrimitiveType.Cube, "Wing", new Vector3(-.28f, 0, 0), new Vector3(.55f, .02f, .16f), grey);
            Proc.Part(g.wingR, PrimitiveType.Cube, "Wing", new Vector3(.28f, 0, 0), new Vector3(.55f, .02f, .16f), grey);
            var rng = new System.Random(seed);
            g.center = center; g.radius = radius; g.height = height;
            g.speed = .25f + (float)rng.NextDouble() * .2f; g.angle = (float)rng.NextDouble() * 6.28f;
            return g;
        }

        public void Scatter() { scatter = 4f; }

        void Update()
        {
            scatter = Mathf.Max(0, scatter - Time.deltaTime);
            angle += speed * (1 + scatter) * Time.deltaTime;
            float r = radius + scatter * 4f;
            Vector3 p = center + new Vector3(Mathf.Cos(angle) * r, height + scatter * 3f + Mathf.Sin(angle * 3f) * 1.5f, Mathf.Sin(angle) * r);
            Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0, Mathf.Cos(angle));
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(tangent) * Quaternion.Euler(0, 0, 18f));
            float flap = Mathf.Sin(Time.time * (scatter > 0 ? 18f : 5f) + angle) * (scatter > 0 ? 40f : 18f);
            wingL.localRotation = Quaternion.Euler(0, 0, flap);
            wingR.localRotation = Quaternion.Euler(0, 0, -flap);
        }
    }

    public class Spinner : MonoBehaviour
    {
        public Vector3 axis = Vector3.forward; public float speed = 30f;
        void Update() => transform.Rotate(axis, speed * Time.deltaTime, Space.Self);
    }

    /// <summary>Scrolls the sea's normal map for cheap, convincing ripples.</summary>
    public class WaterSurface : MonoBehaviour
    {
        Material mat;
        void Start() { mat = GetComponent<Renderer>().material; }
        void Update()
        {
            float t = Time.time;
            mat.SetTextureOffset("_MainTex", new Vector2(t * .004f, t * .002f));
            mat.SetTextureOffset("_BumpMap", new Vector2(t * .012f, -t * .009f));
            transform.position = new Vector3(transform.position.x, PawtosGame.SeaLevel + Mathf.Sin(t * .6f) * .03f, transform.position.z);
        }
    }

    /// <summary>Disables fog while the map camera renders (built-in render pipeline).</summary>
    public class NoFogCamera : MonoBehaviour
    {
        bool fog;
        void OnPreRender() { fog = RenderSettings.fog; RenderSettings.fog = false; }
        void OnPostRender() { RenderSettings.fog = fog; }
    }
}
