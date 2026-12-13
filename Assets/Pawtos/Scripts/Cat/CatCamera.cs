using UnityEngine;

namespace Pawtos
{
    /// <summary>
    /// Third-person orbit camera with wall collision, plus a first-person "cat's eye" view (toggle with V).
    /// Mouse wheel zooms in third person.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CatCamera : MonoBehaviour
    {
        public CatController cat;
        public float sensitivity = 2.2f;
        public float minDistance = 1.2f, maxDistance = 8f;
        public float baseFov = 62f;

        public bool FirstPerson { get; private set; }
        public float Yaw => yaw;
        public Vector3 FlatForward => Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        public Vector3 FlatRight => Quaternion.Euler(0, yaw, 0) * Vector3.right;
        [HideInInspector] public bool inputEnabled = true;

        Camera cam;
        float yaw, pitch = 12f, targetDistance = 3.4f, distance = 3.4f, pivotHeight = .5f;
        readonly RaycastHit[] hits = new RaycastHit[16];

        void Awake()
        {
            cam = GetComponent<Camera>();
            cam.fieldOfView = baseFov;
            cam.nearClipPlane = .05f;
            cam.farClipPlane = 900f;
        }

        public void SnapBehind(float yawDegrees, float pitchDegrees = 12f)
        {
            yaw = yawDegrees; pitch = pitchDegrees;
        }

        public void SetFirstPerson(bool on)
        {
            FirstPerson = on;
            if (on) pitch = Mathf.Clamp(pitch, -10f, 30f);
            if (cat && cat.model) cat.model.SetHidden(on);
        }

        void LateUpdate()
        {
            if (!cat) return;
            float dt = Time.deltaTime;

            if (inputEnabled && Cursor.lockState == CursorLockMode.Locked)
            {
                yaw += Input.GetAxis("Mouse X") * sensitivity;
                pitch -= Input.GetAxis("Mouse Y") * sensitivity;
                if (!FirstPerson) targetDistance = Mathf.Clamp(targetDistance - Input.GetAxis("Mouse ScrollWheel") * 5f, minDistance, maxDistance);
            }
            pitch = FirstPerson ? Mathf.Clamp(pitch, -80f, 80f) : Mathf.Clamp(pitch, -30f, 75f);
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);

            float fov = baseFov + (cat.Speed > 5.5f ? 8f : 0f) + (FirstPerson ? 8f : 0f);
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, dt * 4f);

            if (FirstPerson)
            {
                transform.SetPositionAndRotation(cat.HeadPosition, rot);
                return;
            }

            pivotHeight = Mathf.Lerp(pivotHeight, cat.Sneaking ? .35f : .5f, dt * 8f);
            Vector3 pivot = cat.transform.position + Vector3.up * pivotHeight;
            Vector3 back = rot * Vector3.back;

            // Pull the camera in if something (wall, tree, roof) is between it and the cat.
            float wanted = targetDistance;
            int n = Physics.SphereCastNonAlloc(pivot, .18f, back, hits, targetDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (hits[i].collider.transform.IsChildOf(cat.transform)) continue;
                if (hits[i].distance <= 0f) continue;
                wanted = Mathf.Min(wanted, Mathf.Max(minDistance * .5f, hits[i].distance - .05f));
            }
            distance = wanted < distance ? wanted : Mathf.Lerp(distance, wanted, dt * 5f);

            transform.SetPositionAndRotation(pivot + back * distance, rot);
        }
    }
}
