using UnityEngine;

namespace DprBus
{
    // Camera and keyboard adapter for a free-drive scene without route or HUD components.
    internal sealed class DrivingCamera
    {
        private readonly PazVehicle bus;
        internal Camera Camera { get; }
        internal bool Cab { get; private set; }
        private Vector3 cameraVel;
        private float viewYaw, viewPitch;

        internal DrivingCamera(Transform parent, PazVehicle vehicle)
        {
            bus = vehicle;
            Camera = BusArt.Node(parent, "Driving camera", Vector3.zero).gameObject.AddComponent<Camera>();
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.67f, 0.76f, 0.80f);
            Camera.nearClipPlane = 0.07f;
            Camera.farClipPlane = 380f;
            Camera.fieldOfView = 64f;
            Camera.gameObject.AddComponent<AudioListener>();
        }

        internal void Poll()
        {
            if (Input.GetKeyDown(KeyCode.C))
            {
                Cab = !Cab;
                viewYaw = viewPitch = 0f;
                Position(true);
            }
            if (Cursor.lockState == CursorLockMode.Locked)
            {
                viewYaw = Mathf.Clamp(viewYaw + Input.GetAxisRaw("Mouse X") * 3.4f, Cab ? -88f : -145f, Cab ? 88f : 145f);
                viewPitch = Mathf.Clamp(viewPitch - Input.GetAxisRaw("Mouse Y") * 3.4f, Cab ? -31f : -27f, Cab ? 35f : 43f);
            }
        }

        internal void Position(bool snap)
        {
            if (Cab)
            {
                Camera.transform.SetPositionAndRotation(bus.transform.TransformPoint(new Vector3(-0.67f, 2.37f, 2.28f)),
                    bus.transform.rotation * Quaternion.Euler(viewPitch, viewYaw, 0f));
                return;
            }
            Vector3 pivot = bus.transform.position + Vector3.up * 1.94f;
            float bodyYaw = bus.transform.eulerAngles.y;
            Quaternion arm = Quaternion.Euler(12.5f + viewPitch, bodyYaw + viewYaw, 0f);
            Vector3 desired = pivot + arm * (Vector3.back * 10.1f);
            // Skip the vehicle's own shell when the chase camera sees a building.
            foreach (var hit in Physics.SphereCastAll(pivot, 0.23f, (desired - pivot).normalized,
                (desired - pivot).magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(bus.transform)) continue;
                float back = Mathf.Max(hit.distance - 0.24f, 1.15f);
                if (back < (desired - pivot).magnitude) desired = pivot + (desired - pivot).normalized * back;
            }
            float smoothing = Vector3.Distance(pivot, Camera.transform.position) > Vector3.Distance(pivot, desired) + 0.4f ? 0.065f : 0.18f;
            Camera.transform.position = snap ? desired :
                Vector3.SmoothDamp(Camera.transform.position, desired, ref cameraVel, smoothing);
            Camera.transform.rotation = Quaternion.LookRotation(pivot + bus.transform.forward * 2.15f -
                Camera.transform.position, Vector3.up);
            if (snap) cameraVel = Vector3.zero;
        }


    }

    internal static class PazInput
    {
        private static bool Down(KeyCode a, KeyCode b) => Input.GetKey(a) || Input.GetKey(b);

        internal static void Poll(PazVehicle bus)
        {
            if (Input.GetKeyDown(KeyCode.I)) bus.ToggleEngine();
            if (Input.GetKeyDown(KeyCode.Space)) bus.ToggleParking();
            if (Input.GetKeyDown(KeyCode.R)) bus.ToggleReverse();
            if (Input.GetKeyDown(KeyCode.Alpha1)) bus.ToggleDoor(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) bus.ToggleDoor(1);
            if (Input.GetKeyDown(KeyCode.F)) bus.ToggleHeadlights();
            if (Input.GetKeyDown(KeyCode.V)) bus.ToggleWipers();
            if (Input.GetKeyDown(KeyCode.Q)) bus.ToggleSignal(-1);
            if (Input.GetKeyDown(KeyCode.E)) bus.ToggleSignal(1);
            if (Input.GetKeyDown(KeyCode.X)) bus.ToggleSignal(2);
            bus.Throttle = Down(KeyCode.W, KeyCode.UpArrow) ? 1f : 0f;
            bus.Brake = Down(KeyCode.S, KeyCode.DownArrow) ? 1f : 0f;
            bus.Steer = (Down(KeyCode.D, KeyCode.RightArrow) ? 1f : 0f) - (Down(KeyCode.A, KeyCode.LeftArrow) ? 1f : 0f);
        }
    }
}
