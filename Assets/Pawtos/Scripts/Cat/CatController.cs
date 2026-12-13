using UnityEngine;

namespace Pawtos
{
    /// <summary>
    /// Cat moveset on top of a CharacterController:
    ///  - walk / sprint (Shift) / sneak (Ctrl or C)
    ///  - jump: tap Space for a hop, HOLD Space to crouch and charge a big leap
    ///  - pounce (Right Mouse): long, low lunge forward
    ///  - auto-mantle: jump at a ledge and the cat scrambles up onto it
    ///  - climb trees: jump onto a trunk, W/S climb, A/D circle, Space leaps off
    ///  - swat (Left Mouse): knocks props around (and later, enemies)
    ///  - meow (Q)
    ///  - swim (slowly, grudgingly) when falling in the sea
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class CatController : MonoBehaviour
    {
        [Header("Speeds (m/s)")]
        public float walkSpeed = 3.2f;
        public float sprintSpeed = 7.4f;
        public float sneakSpeed = 1.5f;
        public float swimSpeed = 2.0f;
        public float climbSpeed = 2.4f;

        [Header("Jumping")]
        public float gravity = 24f;
        public float hopVelocity = 5.2f;      // tap jump  (~0.55 m)
        public float leapVelocity = 9.0f;     // full charge (~1.7 m)
        public float chargeTime = .5f;
        public float pounceSpeed = 10f;
        public float pounceUpVelocity = 5f;
        public float maxLedgeReach = 1.6f;    // how far above the feet a ledge can be grabbed

        [Header("World")]
        public float waterLevel = 8f;
        public float worldRadius = 185f;

        [HideInInspector] public bool inputEnabled = true;
        [HideInInspector] public CatCamera cam;
        [HideInInspector] public CatModel model;
        [HideInInspector] public PawtosGame game;

        public bool IsSwimming => swimming;
        public bool IsCharging => charging;
        public float Charge01 => charging ? Mathf.Clamp01(charge / chargeTime) : 0f;
        public float Speed => new Vector3(velocity.x, 0, velocity.z).magnitude;
        public bool Sneaking => sneaking;
        public Vector3 HeadPosition => model && model.Head ? model.Head.position + model.Head.forward * .1f + Vector3.up * .04f : transform.position + Vector3.up * .5f;

        enum State { Normal, Climbing, Mantling }
        State state;
        CharacterController cc;
        Vector3 velocity;            // horizontal
        float vy, coyote, jumpBuffer, charge, swatCooldown, swimExitCooldown, airTime;
        bool charging, pouncing, sneaking, swimming, wasGrounded;
        Vector3 spawnPoint;

        // climbing
        Climbable climbTarget;
        float climbAngle, climbHeight, climbInput;

        // mantling
        Vector3 mantleFrom, mantleTo;
        float mantleT;
        const float MantleDuration = .32f;

        const float StandHeight = .62f, SneakHeight = .4f, Radius = .24f;

        // input snapshot
        Vector2 moveInput;
        bool sprintHeld, sneakHeld, jumpDown, jumpHeld, jumpUp, pounceDown, swatDown, meowDown;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.height = StandHeight;
            cc.radius = Radius;
            cc.center = new Vector3(0, StandHeight * .5f, 0);
            cc.stepOffset = .36f;
            cc.slopeLimit = 52f;
            cc.skinWidth = .03f;
            cc.minMoveDistance = 0f;
            spawnPoint = transform.position;
        }

        public void SetSpawn(Vector3 p) { spawnPoint = p; }

        void ReadInput()
        {
            bool on = inputEnabled && Cursor.lockState == CursorLockMode.Locked;
            moveInput = on ? new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical")) : Vector2.zero;
            if (moveInput.sqrMagnitude > 1f) moveInput.Normalize();
            sprintHeld = on && (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift));
            sneakHeld = on && (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C));
            jumpDown = on && Input.GetKeyDown(KeyCode.Space);
            jumpHeld = on && Input.GetKey(KeyCode.Space);
            jumpUp = Input.GetKeyUp(KeyCode.Space) || (charging && !jumpHeld);
            pounceDown = on && Input.GetMouseButtonDown(1);
            swatDown = on && Input.GetMouseButtonDown(0);
            meowDown = on && Input.GetKeyDown(KeyCode.Q);
        }

        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, 1f / 20f);
            ReadInput();
            swatCooldown -= dt;
            swimExitCooldown -= dt;

            if (meowDown)
            {
                model.MeowAnim();
                if (game) game.OnMeow(transform.position);
            }

            if (swatDown && swatCooldown <= 0 && state == State.Normal) DoSwat();

            switch (state)
            {
                case State.Normal: UpdateNormal(dt); break;
                case State.Climbing: UpdateClimb(dt); break;
                case State.Mantling: UpdateMantle(dt); break;
            }

            KeepInsideWorld();

            if (model)
            {
                model.Animate(new CatPose
                {
                    speed = state == State.Normal ? Speed : 0f,
                    grounded = state == State.Normal ? cc.isGrounded || coyote > .05f : state == State.Mantling,
                    climbing = state == State.Climbing,
                    mantling = state == State.Mantling,
                    swimming = swimming,
                    verticalVelocity = vy,
                    crouch = Mathf.Max(sneaking ? .7f : 0f, Charge01),
                    charge = Charge01,
                    climbSpeed = climbInput
                }, dt);
            }
        }

        // ------------------------------------------------------------------ normal movement

        void UpdateNormal(float dt)
        {
            bool grounded = cc.isGrounded;
            if (grounded) { coyote = .12f; pouncing = false; } else coyote -= dt;

            // Swimming with a bit of hysteresis so the cat doesn't flicker at the shoreline.
            float depth = waterLevel - transform.position.y;
            bool shouldSwim = swimExitCooldown <= 0 && (depth > .34f || (swimming && depth > .24f && !grounded));
            if (shouldSwim && !swimming && game) game.OnEnterWater();
            swimming = shouldSwim;

            // Sneak / crouch with headroom check before standing.
            bool wantSneak = sneakHeld && !swimming;
            if (wantSneak != sneaking)
            {
                if (wantSneak || HasHeadroom()) SetSneak(wantSneak);
            }

            Vector3 wish = cam ? cam.FlatForward * moveInput.y + cam.FlatRight * moveInput.x
                               : transform.forward * moveInput.y + transform.right * moveInput.x;
            if (wish.sqrMagnitude > 1f) wish.Normalize();

            // ---- jump charging
            if ((grounded || coyote > 0) && !swimming)
            {
                if ((jumpDown || jumpBuffer > 0) && !charging) { charging = true; charge = 0f; jumpBuffer = 0; }
            }
            else if (jumpDown) jumpBuffer = .15f;
            jumpBuffer -= dt;

            if (charging)
            {
                if (!grounded && coyote <= 0) charging = false;    // walked off a ledge
                else if (jumpHeld) charge = Mathf.Min(charge + dt, chargeTime);
                if (charging && jumpUp)
                {
                    float k = Mathf.Clamp01((charge - .08f) / (chargeTime - .08f));
                    vy = Mathf.Lerp(hopVelocity, leapVelocity, k * k * (3 - 2 * k));
                    charging = false; coyote = 0; grounded = false;
                    if (game) game.PlayJump(k);
                }
            }

            if (swimming && jumpDown)
            {
                // Paddle-hop: lets the cat scramble onto piers and rocks.
                vy = 4.6f; swimming = false; swimExitCooldown = .45f;
            }

            // ---- pounce
            if (pounceDown && (grounded || coyote > 0) && !swimming && !charging)
            {
                Vector3 dir = wish.sqrMagnitude > .1f ? wish.normalized : transform.forward;
                velocity = dir * pounceSpeed;
                vy = pounceUpVelocity;
                pouncing = true; coyote = 0; grounded = false;
                transform.rotation = Quaternion.LookRotation(dir);
                if (game) game.PlayJump(.4f);
            }

            // ---- horizontal velocity
            float speed = sneaking ? sneakSpeed : sprintHeld ? sprintSpeed : walkSpeed;
            if (charging) speed *= .35f;
            if (swimming) speed = swimSpeed;
            float accel = grounded ? (wish.sqrMagnitude > .01f ? 38f : 30f) : pouncing ? 2.5f : 9f;
            if (swimming) accel = 6f;
            velocity = Vector3.MoveTowards(velocity, wish * speed, accel * dt);

            // ---- vertical
            if (swimming)
            {
                float target = waterLevel - .36f;
                vy = Mathf.Lerp(vy, (target - transform.position.y) * 6f, dt * 8f);
            }
            else if (grounded && vy < 0) vy = -3f;
            else vy = Mathf.Max(vy - gravity * dt, -30f);

            CollisionFlags flags = cc.Move((velocity + Vector3.up * vy) * dt);
            if ((flags & CollisionFlags.Above) != 0 && vy > 0) vy = 0;

            bool nowGrounded = cc.isGrounded;
            if (!nowGrounded) airTime += dt;
            if (nowGrounded && !wasGrounded && airTime > .2f) model.Land(-vy);
            if (nowGrounded) airTime = 0;
            wasGrounded = nowGrounded;

            // ---- facing
            if (cam && cam.FirstPerson)
                transform.rotation = Quaternion.Euler(0, cam.Yaw, 0);
            else if (!pouncing && velocity.sqrMagnitude > .05f && wish.sqrMagnitude > .01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(velocity.x, 0, velocity.z)), dt * 14f);

            // ---- climbing and ledges when airborne (or swimming) and pushing forward
            if ((!nowGrounded || swimming) && wish.sqrMagnitude > .2f)
            {
                Vector3 dir = wish.normalized;
                if (!swimming && TryStartClimb(dir)) return;
                TryMantle(dir, swimming);
            }

            if (transform.position.y < -10f) Respawn();
        }

        void SetSneak(bool on)
        {
            sneaking = on;
            float h = on ? SneakHeight : StandHeight;
            cc.height = h;
            cc.center = new Vector3(0, h * .5f, 0);
            cc.stepOffset = Mathf.Min(.36f, h - .05f);
        }

        bool HasHeadroom()
        {
            Vector3 bottom = transform.position + Vector3.up * (Radius + .05f);
            Vector3 top = transform.position + Vector3.up * (StandHeight - Radius);
            return !Physics.CheckCapsule(bottom, top, Radius * .9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        void KeepInsideWorld()
        {
            Vector3 p = transform.position;
            Vector2 flat = new Vector2(p.x, p.z);
            if (flat.magnitude > worldRadius)
            {
                flat = flat.normalized * worldRadius;
                if (state == State.Normal) { cc.enabled = false; transform.position = new Vector3(flat.x, p.y, flat.y); cc.enabled = true; }
                velocity = -new Vector3(p.x, 0, p.z).normalized * 2f;
                if (game) game.Hud.ShowMessage("", "The open sea is too rough for a little cat. Turn back!", 2.5f);
            }
        }

        public void Respawn()
        {
            cc.enabled = false;
            transform.position = spawnPoint;
            cc.enabled = true;
            velocity = Vector3.zero; vy = 0; state = State.Normal;
        }

        public void Teleport(Vector3 p, float yaw)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0));
            cc.enabled = true;
            velocity = Vector3.zero; vy = 0;
        }

        // ------------------------------------------------------------------ swat

        void DoSwat()
        {
            swatCooldown = .4f;
            model.Swat();
            if (game) game.PlaySwat();
            Vector3 center = transform.position + transform.forward * .45f + Vector3.up * .3f;
            foreach (Collider c in Physics.OverlapSphere(center, .55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
            {
                Rigidbody rb = c.attachedRigidbody;
                if (rb && !rb.isKinematic)
                    rb.AddForce((transform.forward * 3.2f + Vector3.up * 1.6f) * Mathf.Clamp(rb.mass, .2f, 2f), ForceMode.Impulse);
                var s = c.GetComponentInParent<ISwattable>();
                if (s != null) s.OnSwatted(this);
            }
        }

        // ------------------------------------------------------------------ climbing

        bool TryStartClimb(Vector3 dir)
        {
            Vector3 chest = transform.position + Vector3.up * .35f;
            if (!Physics.SphereCast(chest, .15f, dir, out RaycastHit hit, Radius + .35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            var c = hit.collider.GetComponent<Climbable>();
            if (!c || transform.position.y > c.Top - .3f) return false;
            climbTarget = c;
            Vector3 from = transform.position - c.Center;
            climbAngle = Mathf.Atan2(from.z, from.x);
            climbHeight = Mathf.Max(transform.position.y, c.Bottom);
            state = State.Climbing;
            charging = false; pouncing = false; swimming = false;
            vy = 0; velocity = Vector3.zero;
            cc.enabled = false;
            if (game) game.OnFirstClimb();
            return true;
        }

        void UpdateClimb(float dt)
        {
            if (!climbTarget) { ExitClimb(Vector3.zero, 0); return; }
            climbInput = moveInput.y;
            float r = climbTarget.Radius + Radius + .02f;
            climbHeight += moveInput.y * climbSpeed * dt;
            climbAngle -= moveInput.x * (climbSpeed / r) * .8f * dt;

            if (climbHeight >= climbTarget.Top - .25f)
            {
                climbHeight = climbTarget.Top - .25f;
                // Try to scramble onto a perch (tree canopy platform, roof...) above the trunk.
                if (moveInput.y > .1f && TryMantleOntoPerch()) return;
            }
            bool nearGround = Physics.Raycast(transform.position + Vector3.up * .1f, Vector3.down, out RaycastHit below, .3f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) && below.collider.GetComponent<Climbable>() == null;
            if ((nearGround || climbHeight <= climbTarget.Bottom + .02f) && moveInput.y < -.1f)
            {
                Vector3 outward = (transform.position - climbTarget.Center); outward.y = 0;
                ExitClimb(outward.normalized * 1f, 0);
                return;
            }

            Vector3 c = climbTarget.Center;
            Vector3 pos = new Vector3(c.x + Mathf.Cos(climbAngle) * r, climbHeight, c.z + Mathf.Sin(climbAngle) * r);
            transform.position = pos;
            Vector3 toTrunk = new Vector3(c.x - pos.x, 0, c.z - pos.z);
            if (toTrunk.sqrMagnitude > .0001f) transform.rotation = Quaternion.LookRotation(toTrunk);

            if (jumpDown)
            {
                // Leap off, away from the trunk (or toward the camera direction if pushing a direction).
                Vector3 away = -toTrunk.normalized;
                ExitClimb(away * 4.5f, 6f);
                transform.rotation = Quaternion.LookRotation(away);
            }
        }

        void ExitClimb(Vector3 horizontal, float up)
        {
            state = State.Normal;
            climbTarget = null;
            climbInput = 0;
            cc.enabled = true;
            velocity = horizontal; vy = up;
        }

        bool TryMantleOntoPerch()
        {
            Vector3 c = climbTarget.Center;
            Vector3 outward = transform.position - c; outward.y = 0; outward.Normalize();
            for (int i = 0; i < 3; i++)
            {
                Vector3 probe = c + outward * (.15f + i * .2f);
                probe.y = climbTarget.Top + maxLedgeReach + .3f;
                if (Physics.Raycast(probe, Vector3.down, out RaycastHit top, maxLedgeReach + .5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    && top.normal.y > .6f && top.collider.GetComponent<Climbable>() == null && SpaceFree(top.point))
                {
                    BeginMantle(top.point);
                    return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ mantling

        bool TryMantle(Vector3 dir, bool fromWater)
        {
            Vector3 feet = transform.position;
            Vector3 chest = feet + Vector3.up * .3f;
            if (!Physics.SphereCast(chest, .12f, dir, out RaycastHit wall, Radius + .4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            if (Mathf.Abs(wall.normal.y) > .45f) return false;

            Vector3 into = -new Vector3(wall.normal.x, 0, wall.normal.z).normalized;
            Vector3 probe = wall.point + into * .3f;
            float reach = fromWater ? 1.1f : maxLedgeReach;
            probe.y = feet.y + reach + .25f;
            if (!Physics.Raycast(probe, Vector3.down, out RaycastHit top, reach + .2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return false;
            float h = top.point.y - feet.y;
            if (top.normal.y < .65f || h < .25f || h > reach) return false;
            if (!SpaceFree(top.point)) return false;
            BeginMantle(top.point + into * .05f);
            return true;
        }

        bool SpaceFree(Vector3 feet)
        {
            float h = sneaking ? SneakHeight : StandHeight;
            Vector3 a = feet + Vector3.up * (Radius + .06f);
            Vector3 b = feet + Vector3.up * Mathf.Max(Radius + .07f, h - Radius);
            return !Physics.CheckCapsule(a, b, Radius * .9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        void BeginMantle(Vector3 target)
        {
            state = State.Mantling;
            mantleFrom = transform.position;
            mantleTo = target + Vector3.up * .02f;
            mantleT = 0;
            cc.enabled = false;
            charging = false; pouncing = false; swimming = false;
            climbTarget = null;
            Vector3 face = mantleTo - mantleFrom; face.y = 0;
            if (face.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(face);
        }

        void UpdateMantle(float dt)
        {
            mantleT += dt / MantleDuration;
            float t = Mathf.Clamp01(mantleT);
            // Up first, then over the lip: quadratic bezier through a point above the start.
            Vector3 mid = new Vector3(mantleFrom.x, mantleTo.y + .15f, mantleFrom.z);
            Vector3 a = Vector3.Lerp(mantleFrom, mid, t), b = Vector3.Lerp(mid, mantleTo, t);
            transform.position = Vector3.Lerp(a, b, t);
            if (t >= 1f)
            {
                state = State.Normal;
                cc.enabled = true;
                velocity = transform.forward * 1f; vy = 0;
                wasGrounded = true; airTime = 0;
            }
        }
    }

    /// <summary>Anything the cat can affect with a paw swat.</summary>
    public interface ISwattable { void OnSwatted(CatController cat); }

    /// <summary>Marks a vertical trunk/pole the cat can climb. Uses the collider bounds.</summary>
    public class Climbable : MonoBehaviour
    {
        Collider col;
        void Awake() { col = GetComponent<Collider>(); }
        Bounds B => (col ? col : (col = GetComponent<Collider>())).bounds;
        public Vector3 Center => new Vector3(B.center.x, 0, B.center.z);
        public float Radius => Mathf.Min(B.extents.x, B.extents.z);
        public float Top => B.max.y;
        public float Bottom => B.min.y;
    }
}
