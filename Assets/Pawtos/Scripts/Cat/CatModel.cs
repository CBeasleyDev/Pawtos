using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pawtos
{
    /// <summary>What the controller tells the model each frame so it can pose itself.</summary>
    public struct CatPose
    {
        public float speed;          // horizontal speed m/s
        public bool grounded;
        public bool climbing;
        public bool swimming;
        public bool mantling;
        public float verticalVelocity;
        public float crouch;         // 0..1 (sneak or charging a jump)
        public float charge;         // 0..1 jump charge
        public float climbSpeed;     // signed
    }

    /// <summary>
    /// Procedural low-poly cat built from primitives, with a fully procedural animation rig:
    /// trot / gallop gait, crouch + charged jump, leap stretch, climbing, swimming paddles,
    /// paw swat, meow head-tilt, tail sway and an idle "loaf" pose.
    /// </summary>
    public class CatModel : MonoBehaviour
    {
        Transform torso, head, swatPaw;
        readonly List<Transform> legs = new List<Transform>();      // FL, FR, BL, BR
        readonly List<Transform> tail = new List<Transform>();
        readonly List<Renderer> renderers = new List<Renderer>();
        Vector3 torsoBase;
        float gaitPhase, idleTime, swatTimer, meowTimer, landSquash, earTwitch;
        Quaternion[] tailBase;

        public Transform Head => head;

        public static CatModel Build(Transform parent, Color fur, Color stripes, Color accent, Color eyes, float scale = 1f)
        {
            var root = new GameObject("Cat Model").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * scale;
            var model = root.gameObject.AddComponent<CatModel>();
            model.Construct(fur, stripes, accent, eyes);
            return model;
        }

        void Construct(Color furC, Color stripeC, Color accentC, Color eyeC)
        {
            Material fur = Proc.Mat(furC, .18f);
            Material stripe = Proc.Mat(stripeC, .15f);
            Material accent = Proc.Mat(accentC, .15f);
            Material pink = Proc.Mat(new Color(.9f, .5f, .55f), .3f);
            Material eye = Proc.Mat(eyeC, .8f, 0, .25f);
            Material dark = Proc.Mat(new Color(.03f, .03f, .03f), .9f);

            // Torso pivot sits mid-body so it can pitch for climbing.
            torso = Proc.Pivot(transform, "Torso", new Vector3(0, .30f, 0));
            torsoBase = torso.localPosition;
            Proc.Part(torso, PrimitiveType.Sphere, "Body", new Vector3(0, 0, -.02f), new Vector3(.32f, .29f, .62f), fur);
            Proc.Part(torso, PrimitiveType.Sphere, "Chest", new Vector3(0, .01f, .19f), new Vector3(.29f, .29f, .30f), fur);
            Proc.Part(torso, PrimitiveType.Sphere, "Haunch", new Vector3(0, .0f, -.2f), new Vector3(.31f, .28f, .30f), fur);
            Proc.Part(torso, PrimitiveType.Sphere, "Belly", new Vector3(0, -.06f, .04f), new Vector3(.25f, .19f, .46f), accent);
            Proc.Part(torso, PrimitiveType.Sphere, "Bib", new Vector3(0, -.02f, .29f), new Vector3(.19f, .22f, .1f), accent);
            for (int i = 0; i < 5; i++)
                Proc.Part(torso, PrimitiveType.Sphere, "Stripe", new Vector3(0, .128f, -.27f + i * .12f), new Vector3(.17f, .03f, .045f), stripe);

            // Head
            head = Proc.Pivot(torso, "Head Pivot", new Vector3(0, .15f, .31f));
            Proc.Part(head, PrimitiveType.Sphere, "Head", new Vector3(0, .02f, .04f), new Vector3(.27f, .24f, .25f), fur);
            Proc.Part(head, PrimitiveType.Sphere, "Cheeks", new Vector3(0, -.025f, .07f), new Vector3(.3f, .16f, .2f), fur);
            Proc.Part(head, PrimitiveType.Sphere, "Muzzle", new Vector3(0, -.035f, .15f), new Vector3(.13f, .085f, .09f), accent);
            Proc.Part(head, PrimitiveType.Sphere, "Nose", new Vector3(0, -.005f, .19f), new Vector3(.035f, .025f, .025f), pink);
            Proc.Part(head, PrimitiveType.Sphere, "Forehead Stripe", new Vector3(0, .115f, .07f), new Vector3(.05f, .03f, .12f), stripe);
            for (int s = -1; s <= 1; s += 2)
            {
                Proc.Part(head, PrimitiveType.Sphere, "Eye", new Vector3(s * .062f, .035f, .145f), new Vector3(.06f, .065f, .03f), eye);
                Proc.Part(head, PrimitiveType.Sphere, "Pupil", new Vector3(s * .062f, .035f, .16f), new Vector3(.018f, .05f, .012f), dark);
                var ear = new GameObject(s < 0 ? "Left Ear" : "Right Ear");
                ear.transform.SetParent(head, false);
                ear.transform.localPosition = new Vector3(s * .075f, .1f, .03f);
                ear.transform.localEulerAngles = new Vector3(-8, s * -12, s * -18);
                ear.transform.localScale = new Vector3(.1f, .12f, .1f);
                ear.AddComponent<MeshFilter>().sharedMesh = Proc.Ear;
                ear.AddComponent<MeshRenderer>().sharedMaterial = fur;
                var inner = new GameObject("Inner Ear");
                inner.transform.SetParent(ear.transform, false);
                inner.transform.localPosition = new Vector3(0, .1f, .06f);
                inner.transform.localScale = new Vector3(.6f, .7f, .3f);
                inner.AddComponent<MeshFilter>().sharedMesh = Proc.Ear;
                inner.AddComponent<MeshRenderer>().sharedMaterial = pink;
                for (int w = 0; w < 2; w++)
                    Proc.Part(head, PrimitiveType.Cylinder, "Whisker", new Vector3(s * .1f, -.03f - w * .015f, .15f),
                        new Vector3(.004f, .07f, .004f), accent, new Vector3(0, 0, s * (80 + w * 8)));
            }

            // Legs: pivot at shoulder / hip, leg hangs down to y = 0.
            Vector3[] hips = { new Vector3(-.085f, -.04f, .2f), new Vector3(.085f, -.04f, .2f), new Vector3(-.085f, -.04f, -.21f), new Vector3(.085f, -.04f, -.21f) };
            string[] names = { "Front Left", "Front Right", "Back Left", "Back Right" };
            for (int i = 0; i < 4; i++)
            {
                Transform leg = Proc.Pivot(torso, names[i] + " Leg", hips[i]);
                bool back = i >= 2;
                Proc.Part(leg, PrimitiveType.Capsule, "Upper", new Vector3(0, -.08f, back ? -.015f : 0), new Vector3(back ? .1f : .085f, .1f, back ? .12f : .085f), fur);
                Proc.Part(leg, PrimitiveType.Capsule, "Lower", new Vector3(0, -.17f, 0), new Vector3(.07f, .08f, .07f), fur);
                Proc.Part(leg, PrimitiveType.Sphere, "Paw", new Vector3(0, -.245f, .02f), new Vector3(.085f, .05f, .1f), accent);
                legs.Add(leg);
            }
            swatPaw = legs[1];

            // Tail: chain of pivots so it can curve and sway.
            Transform prev = torso;
            Vector3 offset = new Vector3(0, .07f, -.32f);
            tailBase = new Quaternion[7];
            for (int i = 0; i < 7; i++)
            {
                Transform seg = Proc.Pivot(prev, "Tail " + i, offset);
                seg.localEulerAngles = i == 0 ? new Vector3(-35, 0, 0) : new Vector3(-9, 0, 0);
                tailBase[i] = seg.localRotation;
                float w = Mathf.Lerp(.07f, .045f, i / 6f);
                Proc.Part(seg, PrimitiveType.Sphere, "Tail Segment", new Vector3(0, 0, -.05f), new Vector3(w, w, .12f), i % 2 == 0 ? fur : stripe);
                tail.Add(seg);
                prev = seg;
                offset = new Vector3(0, 0, -.09f);
            }

            GetComponentsInChildren(true, renderers);
            foreach (Renderer r in renderers) r.shadowCastingMode = ShadowCastingMode.On;
        }

        /// <summary>First person: keep the cat's shadow but hide the body from the camera.</summary>
        public void SetHidden(bool hidden)
        {
            foreach (Renderer r in renderers)
                r.shadowCastingMode = hidden ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        public void Swat() { swatTimer = .32f; idleTime = 0; }
        public void MeowAnim() { meowTimer = .6f; idleTime = 0; }
        public void Land(float impact) { landSquash = Mathf.Clamp01(impact / 14f) * .35f; }

        public void Animate(CatPose p, float dt)
        {
            bool moving = p.speed > .25f;
            idleTime = moving || !p.grounded || p.climbing || p.swimming || p.crouch > .1f ? 0 : idleTime + dt;
            float loaf = Mathf.Clamp01((idleTime - 6f) / .8f);   // settle into a loaf after 6s idle

            float run = Mathf.Clamp01(p.speed / 7f);
            float stride = Mathf.Clamp01(p.speed / 2.5f);
            gaitPhase += dt * Mathf.Lerp(7f, 15f, run) * (moving || p.swimming || p.climbing ? 1 : 0);
            if (p.swimming) gaitPhase += dt * 6f;
            if (p.climbing) gaitPhase += dt * Mathf.Abs(p.climbSpeed) * 3f;

            swatTimer = Mathf.Max(0, swatTimer - dt);
            meowTimer = Mathf.Max(0, meowTimer - dt);
            landSquash = Mathf.MoveTowards(landSquash, 0, dt * 1.6f);
            earTwitch -= dt;

            // ---- torso
            float bob = p.grounded ? Mathf.Abs(Mathf.Sin(gaitPhase)) * .025f * stride : 0f;
            float crouch = Mathf.Max(p.crouch, landSquash * 2f);
            Vector3 tPos = torsoBase + Vector3.up * (bob - crouch * .09f - loaf * .14f);
            float pitch = 0f;
            if (!p.grounded && !p.climbing && !p.swimming && !p.mantling) pitch = Mathf.Clamp(-p.verticalVelocity * 3.2f, -25f, 30f);
            if (p.climbing) { pitch = -72f; tPos += new Vector3(0, .12f, -.05f); }
            if (p.mantling) pitch = -35f;
            if (p.swimming) { pitch = -12f; tPos += Vector3.down * .05f + Vector3.up * Mathf.Sin(Time.time * 4f) * .02f; }
            pitch += Mathf.Sin(gaitPhase * 2f) * 3f * run;
            torso.localPosition = Vector3.Lerp(torso.localPosition, tPos, dt * 14f);
            torso.localRotation = Quaternion.Slerp(torso.localRotation, Quaternion.Euler(pitch, 0, 0), dt * 12f);
            float squash = 1f - landSquash * .5f + p.charge * -.08f;
            torso.localScale = Vector3.Lerp(torso.localScale, new Vector3(1f + (1 - squash) * .5f, squash, 1f + (1 - squash) * .3f), dt * 18f);

            // ---- legs
            for (int i = 0; i < 4; i++)
            {
                bool back = i >= 2;
                float angle = 0f;
                if (p.climbing)
                    angle = Mathf.Sin(gaitPhase + i * Mathf.PI * .5f) * 35f + (back ? 30f : -40f);
                else if (p.swimming)
                    angle = Mathf.Sin(gaitPhase * 1.6f + (i % 2) * Mathf.PI) * 45f + (back ? 25f : -10f);
                else if (!p.grounded || p.mantling)
                {
                    // Leap: front legs reach forward, back legs stretch out behind; tuck when falling.
                    float up = Mathf.Clamp01(p.verticalVelocity / 5f);
                    angle = back ? Mathf.Lerp(-15f, 55f, up) : Mathf.Lerp(30f, -60f, up);
                }
                else
                {
                    // Trot at low speed (diagonal pairs) blending into a gallop (front pair / back pair).
                    float trot = (i == 0 || i == 3) ? 0f : Mathf.PI;
                    float gallop = back ? Mathf.PI + (i == 2 ? .4f : 0) : (i == 0 ? .4f : 0);
                    float offset = Mathf.Lerp(trot, gallop, run);
                    angle = Mathf.Sin(gaitPhase + offset) * Mathf.Lerp(28f, 50f, run) * stride;
                }

                if (i == 1 && swatTimer > 0)
                {
                    float k = Mathf.Sin((1f - swatTimer / .32f) * Mathf.PI);
                    angle = Mathf.Lerp(angle, -110f, k);
                }

                Quaternion target = Quaternion.Euler(angle, 0, 0);
                legs[i].localRotation = Quaternion.Slerp(legs[i].localRotation, target, dt * 20f);
                float legScale = Mathf.Lerp(1f, .3f, loaf) * (1f - crouch * .3f);
                legs[i].localScale = Vector3.Lerp(legs[i].localScale, new Vector3(1, legScale, 1), dt * 10f);
            }

            // ---- head: counter the torso pitch, look around when idle, tilt up when meowing.
            float headPitch = -pitch * .6f;
            float headYaw = 0f;
            if (idleTime > 1.5f) { headYaw = Mathf.Sin(Time.time * .7f) * 30f * (1 - loaf * .6f); headPitch += Mathf.Sin(Time.time * .45f) * 6f; }
            if (meowTimer > 0) headPitch -= Mathf.Sin(meowTimer / .6f * Mathf.PI) * 22f;
            if (p.swimming) headPitch -= 18f;
            headPitch += loaf * 8f;
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(headPitch, headYaw, 0), dt * 8f);
            float meowPulse = meowTimer > 0 ? 1f + Mathf.Sin(meowTimer / .6f * Mathf.PI) * .06f : 1f;
            head.localScale = Vector3.one * meowPulse;

            // ---- tail: swish, held high when walking, flicked when charging, curled in a loaf.
            for (int i = 0; i < tail.Count; i++)
            {
                float sway = Mathf.Sin(Time.time * (moving ? 5f : 1.6f) - i * .55f) * (moving ? 7f : 10f) * (i + 1) * .35f;
                float lift = (moving ? -6f : 2f) - p.charge * 8f;
                if (p.swimming) lift = 10f;
                float curl = loaf * (i == 0 ? 60f : 0f);
                float side = loaf * 22f;
                tail[i].localRotation = Quaternion.Slerp(tail[i].localRotation,
                    tailBase[i] * Quaternion.Euler(lift + curl, sway + side, 0), dt * 10f);
            }
        }
    }
}
