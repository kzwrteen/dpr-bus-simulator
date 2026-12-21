using UnityEngine;
using UnityEngine.Rendering;

namespace DprBus
{
    // Private prototype dimensions and dynamics, not a manufacturer's engineering model.
    public sealed class PazVehicle : MonoBehaviour
    {
        internal Rigidbody Body { get; private set; }
        internal bool Engine { get; private set; }
        internal bool Reverse { get; private set; }
        internal bool Parking { get; private set; } = true;
        internal bool Headlights { get; private set; }
        internal bool Wipers { get; private set; }
        internal int Signal { get; private set; }
        internal int Gear { get; private set; } = 1;
        internal float Speed => Mathf.Abs(SignedSpeed) * 3.6f;
        internal float SignedSpeed => Vector3.Dot(Body.linearVelocity, transform.forward);
        internal float Rpm { get; private set; }
        internal float Throttle, Brake, Steer;
        internal bool DoorIsOpen(int n) { return doorSwing[n] > 0.8f; }
        internal bool AnyDoorOpen => DoorIsOpen(0) || DoorIsOpen(1);
        internal Vector3 DoorPoint(int n) => transform.TransformPoint(new Vector3(1.34f, 0.83f, DoorZ[n]));

        private static readonly float[] DoorZ = { 2.55f, -2.68f };
        private static readonly float[] UpKmh = { 13f, 27f, 43f, 58f };
        private static readonly float[] Pull = { 1950f, 1610f, 1330f, 1050f, 830f };
        private readonly WheelCollider[] wheels = new WheelCollider[4];
        private readonly Transform[] tires = new Transform[4];
        private readonly Transform[,] hinges = new Transform[2, 2];
        private readonly float[] doorSwing = new float[2];
        private readonly bool[] doorCommand = new bool[2];
        private readonly Renderer[] headFaces = new Renderer[2], brakes = new Renderer[2], backs = new Renderer[2];
        private readonly Renderer[,] turnFaces = new Renderer[2, 2];
        private readonly Light[] beams = new Light[2];
        private readonly Transform[] wiperPivot = new Transform[2];
        private Material paint, blue, trim, dark, chrome, upholstery, glass, amberOff, redOff, creamOff;
        private Material amberOn, redOn, whiteOn;
        private float steered, wiperBeat, shiftTimer;
        private Transform handwheel;
        private float audibleThrottle;
        private volatile float soundGain, soundTone;
        private double phase;
        private int sampleRate;

        internal static PazVehicle Spawn(Transform root, Vector3 road, Quaternion facing)
        {
            var n = BusArt.Node(root, "PAZ-32054-07 • training proxy", road + Vector3.up * 0.14f);
            n.localRotation = facing;
            var vehicle = n.gameObject.AddComponent<PazVehicle>();
            vehicle.Initialize();
            return vehicle;
        }

        private void Initialize()
        {
            paint = BusArt.Matte(0xe4ddbb); blue = BusArt.Matte(0x285e5a);
            trim = BusArt.Matte(0x211c1a); dark = BusArt.Matte(0x333632);
            chrome = BusArt.Matte(0x9ca49a); upholstery = BusArt.Matte(0x6d5442);
            glass = BusArt.Glass();
            amberOff = BusArt.Matte(0x8c4e1f); redOff = BusArt.Matte(0x6d2823); creamOff = BusArt.Matte(0xbbbea9);
            amberOn = BusArt.Glow(0xffa524); redOn = BusArt.Glow(0xff3026); whiteOn = BusArt.Glow(0xfff0cc);
            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = 5150f;
            Body.centerOfMass = new Vector3(0f, 0.89f, -0.10f);
            Body.linearDamping = 0.10f;
            Body.angularDamping = 0.30f;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            Body.solverIterations = 10;
            var shell = gameObject.AddComponent<BoxCollider>();
            shell.center = new Vector3(0f, 1.68f, -0.01f);
            shell.size = new Vector3(2.42f, 2.38f, 6.93f);
            // The closed physics shell is retained when doors animate. Passenger actors are visual only.

            Box("Floor", 0f, 0.78f, 0f, 2.45f, 0.20f, 7.07f, dark);
            Box("Roof", 0f, 2.91f, -0.08f, 2.48f, 0.16f, 6.95f, paint);
            Box("Raised roof", 0f, 3.02f, -0.10f, 2.26f, 0.11f, 6.68f, paint);
            Box("Front apron", 0f, 1.11f, 3.43f, 2.42f, 0.68f, 0.20f, paint);
            Box("Front waist", 0f, 1.50f, 3.47f, 2.4f, 0.16f, 0.16f, blue);
            Box("Bumper", 0f, 0.65f, 3.54f, 2.49f, 0.23f, 0.20f, trim);
            Box("Rear apron", 0f, 1.22f, -3.50f, 2.43f, 1.05f, 0.15f, paint);
            Box("Rear bumper", 0f, 0.66f, -3.58f, 2.49f, 0.25f, 0.16f, trim);
            Box("Rear waist", 0f, 1.70f, -3.57f, 2.44f, 0.20f, 0.05f, blue);
            Box("Rear pane", 0f, 2.27f, -3.51f, 2.23f, 0.84f, 0.03f, glass);
            Box("Front glass left", -0.59f, 2.19f, 3.51f, 1.10f, 0.96f, 0.02f, glass);
            Box("Front glass right", 0.59f, 2.19f, 3.51f, 1.10f, 0.96f, 0.02f, glass);
            foreach (float x in new[] { -1.18f, 0f, 1.18f })
                Box("Windscreen pillar", x, 2.20f, 3.52f, 0.081f, 1.20f, 0.08f, paint);
            Box("Front destination panel", 0f, 2.77f, 3.52f, 2.37f, 0.23f, 0.09f, blue);
            BusArt.Label(transform, "01", new Vector3(0f, 2.77f, 3.572f),
                Quaternion.Euler(0f, 180f, 0f), 0.052f, new Color(1f, 0.83f, 0.48f));
            Box("Front grille", 0f, 1.08f, 3.557f, 1.07f, 0.39f, 0.045f, dark);
            for (int i = 0; i < 5; i++)
                Box("Grille slat", 0f, 0.94f + i * 0.068f, 3.584f, 1.01f, 0.026f, 0.020f, chrome);

            MakeSide(-1f, -3.51f, 3.51f);
            MakeSide(1f, -3.51f, -3.20f);
            MakeSide(1f, -2.16f, 2.03f);
            MakeSide(1f, 3.07f, 3.51f);
            for (int n = 0; n < 2; n++) MakeDoor(n);
            Box("Dashboard", -0.50f, 1.56f, 3.10f, 1.41f, 0.24f, 0.56f, dark);
            Box("Dashboard ledge", -0.03f, 1.52f, 3.23f, 2.40f, 0.18f, 0.38f, dark);
            handwheel = BusArt.Node(transform, "Steering wheel", new Vector3(-0.67f, 1.75f, 2.76f));
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI * 2f / 12f;
                var spoke = BusArt.Cube(handwheel, "Wheel rim", new Vector3(Mathf.Sin(a) * 0.23f, Mathf.Cos(a) * 0.23f, 0f),
                    new Vector3(0.13f, 0.038f, 0.035f), trim);
                spoke.localRotation = Quaternion.Euler(0f, 0f, -a * Mathf.Rad2Deg);
            }
            BusArt.Cube(handwheel, "Crossbar", Vector3.zero, new Vector3(0.43f, 0.050f, 0.04f), trim);
            Seat(-0.68f, 2.22f, true);
            for (int row = 0; row < 5; row++)
            {
                float z = 1.55f - row * 0.83f;
                Seat(-0.78f, z, false);
                if (row > 0 && row < 4) Seat(0.78f, z, false);
            }
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f, x = side * 0.91f;
                headFaces[i] = Box("Headlamp", x, 1.15f, 3.56f, 0.37f, 0.27f, 0.07f, creamOff).GetComponent<Renderer>();
                brakes[i] = Box("Tail lamp", x, 1.20f, -3.60f, 0.20f, 0.18f, 0.05f, redOff).GetComponent<Renderer>();
                backs[i] = Box("Reverse light", x - side * 0.24f, 1.19f, -3.60f, 0.16f, 0.11f, 0.05f, creamOff).GetComponent<Renderer>();
                turnFaces[i, 0] = Box("Front turn indicator", side * 1.08f, 0.89f, 3.59f, 0.19f, 0.10f, 0.06f, amberOff).GetComponent<Renderer>();
                turnFaces[i, 1] = Box("Rear turn indicator", side * 1.05f, 1.47f, -3.60f, 0.21f, 0.14f, 0.06f, amberOff).GetComponent<Renderer>();
                Box("Mirror arm", side * 1.36f, 2.14f, 3.12f, 0.39f, 0.036f, 0.027f, trim);
                Box("Mirror", side * 1.53f, 2.14f, 3.12f, 0.12f, 0.31f, 0.17f, trim);
                Box("Mirror tint", side * 1.534f, 2.14f, 3.029f, 0.095f, 0.27f, 0.012f, chrome);

                var beam = BusArt.Node(transform, "Dipped headlight", new Vector3(x, 1.15f, 3.63f));
                beam.localRotation = Quaternion.Euler(6f, -side * 2f, 0f);
                beams[i] = beam.gameObject.AddComponent<Light>();
                beams[i].type = LightType.Spot;
                beams[i].range = 38f;
                beams[i].spotAngle = 36f;
                beams[i].intensity = 4f;
                beams[i].color = new Color(1f, 0.93f, 0.78f);
                beams[i].enabled = false;
                wiperPivot[i] = BusArt.Node(transform, "Wiper pivot", new Vector3(i == 0 ? -0.47f : 0.53f, 1.73f, 3.534f));
                BusArt.Cube(wiperPivot[i], "Wiper arm", new Vector3(0f, 0.26f, 0f), new Vector3(0.026f, 0.54f, 0.022f), trim);
                BusArt.Cube(wiperPivot[i], "Wiper blade", new Vector3(0f, 0.53f, -0.009f), new Vector3(0.045f, 0.48f, 0.018f), trim);
                wiperPivot[i].localRotation = Quaternion.Euler(0f, 0f, i == 0 ? -69f : -67f);
            }

            for (int i = 0; i < wheels.Length; i++)
            {
                bool rear = i >= 2, left = (i & 1) == 0;
                float x = left ? -1.03f : 1.03f, z = rear ? -1.65f : 1.68f;
                var mount = BusArt.Node(transform, "Wheel suspension", new Vector3(x, 0.62f, z));
                var w = wheels[i] = mount.gameObject.AddComponent<WheelCollider>();
                w.radius = 0.43f;
                w.mass = 47f;
                w.suspensionDistance = 0.26f;
                w.forceAppPointDistance = 0.14f;
                w.wheelDampingRate = 0.85f;
                var spring = w.suspensionSpring;
                spring.spring = rear ? 71000f : 65000f;
                spring.damper = 7500f;
                spring.targetPosition = 0.55f;
                w.suspensionSpring = spring;
                var forward = w.forwardFriction;
                forward.stiffness = 1.25f;
                w.forwardFriction = forward;
                var lateral = w.sidewaysFriction;
                lateral.stiffness = 2.1f;
                w.sidewaysFriction = lateral;
                w.ConfigureVehicleSubsteps(5f, 10, 4);
                tires[i] = BusArt.Node(transform, "Wheel hub", mount.localPosition);
                var tread = BusArt.Shape(PrimitiveType.Cylinder, tires[i], "Rubber tyre", Vector3.zero, new Vector3(0.86f, 0.145f, 0.86f), trim);
                tread.localRotation = Quaternion.Euler(0f, 0f, 90f);
                var hub = BusArt.Shape(PrimitiveType.Cylinder, tires[i], "Steel wheel",
                    new Vector3(left ? -0.15f : 0.15f, 0f, 0f), new Vector3(0.53f, 0.016f, 0.53f), chrome);
                hub.localRotation = tread.localRotation;
            }
            sampleRate = AudioSettings.outputSampleRate;
            // Keep the procedural engine source explicitly playing so the audio DSP reaches the source filter.
            AudioSource audio = gameObject.AddComponent<AudioSource>();
            AudioClip silent = AudioClip.Create("Procedural engine clock", 512, 1, sampleRate, false);
            audio.clip = silent;
            audio.loop = true;
            audio.spatialBlend = 0f;
            audio.Play();
        }

        private Transform Box(string name, float x, float y, float z, float w, float h, float l, Material m)
        {
            return BusArt.Cube(transform, name, new Vector3(x, y, z), new Vector3(w, h, l), m);
        }

        private void MakeSide(float side, float from, float to)
        {
            float x = side * 1.215f, z = (from + to) * 0.5f, len = to - from;
            Box("Lower body panel", x, 1.13f, z, 0.091f, 0.62f, len, paint);
            Box("Livery band", x, 1.51f, z, 0.099f, 0.24f, len, blue);
            Box("Window belt", x, 2.18f, z, 0.025f, 0.94f, len, glass);
            Box("Gutter", x, 2.76f, z, 0.10f, 0.18f, len, paint);
            int windows = Mathf.CeilToInt(len / 0.98f);
            for (int i = 0; i <= windows; i++)
                Box("Side pillar", x, 2.19f, Mathf.Lerp(from, to, i / (float)windows), 0.083f, 1.18f, 0.071f, paint);
        }

        private void MakeDoor(int n)
        {
            for (int h = 0; h < 2; h++)
            {
                float sign = h == 0 ? -1f : 1f;
                var pivot = hinges[n, h] = BusArt.Node(transform, "Door hinge", new Vector3(1.23f, 0f, DoorZ[n] + sign * 0.515f));
                float z = -sign * 0.24f;
                BusArt.Cube(pivot, "Door lower panel", new Vector3(0f, 1.125f, z), new Vector3(0.095f, 0.65f, 0.47f), paint);
                BusArt.Cube(pivot, "Door glass", new Vector3(0f, 2.08f, z), new Vector3(0.026f, 1.19f, 0.40f), glass);
                BusArt.Cube(pivot, "Door livery", new Vector3(0f, 1.50f, z), new Vector3(0.095f, 0.18f, 0.47f), blue);
                BusArt.Cube(pivot, "Door top", new Vector3(0f, 2.71f, z), new Vector3(0.091f, 0.14f, 0.47f), paint);
                BusArt.Cube(pivot, "Door edge", new Vector3(0f, 2.11f, z * 1.9f), new Vector3(0.088f, 1.14f, 0.051f), trim);
            }
        }

        private void Seat(float x, float z, bool driver)
        {
            Box("Seat base", x, driver ? 1.17f : 1.05f, z, 0.51f, 0.15f, 0.53f, upholstery);
            Box("Seat back", x, driver ? 1.45f : 1.35f, z - 0.23f, 0.51f, driver ? 0.65f : 0.49f, 0.11f, upholstery);
            Box("Seat pedestal", x, 0.94f, z, 0.21f, 0.27f, 0.24f, dark);
        }

        internal void ToggleEngine()
        {
            Engine = !Engine;
            if (!Engine) Throttle = 0f;
        }
        internal void ToggleParking() { Parking = !Parking; }
        internal void ToggleReverse()
        {
            if (Speed < 1.5f) { Reverse = !Reverse; Gear = 1; shiftTimer = 0.18f; }
        }
        internal void ToggleDoor(int n) { doorCommand[n] = !doorCommand[n]; }
        internal void ToggleHeadlights() { Headlights = !Headlights; }
        internal void ToggleWipers() { Wipers = !Wipers; }
        internal void ToggleSignal(int n) { Signal = Signal == n ? 0 : n; }

        internal void Relocate(Vector3 roadPosition, Quaternion rotation)
        {
            Body.position = roadPosition + Vector3.up * 0.14f;
            Body.rotation = rotation;
            Body.linearVelocity = Vector3.zero;
            Body.angularVelocity = Vector3.zero;
            Gear = 1;
            Reverse = false;
            Parking = true;
        }

        private void FixedUpdate()
        {
            if (Body == null) return;
            float dt = Time.fixedDeltaTime;
            shiftTimer = Mathf.Max(0f, shiftTimer - dt);
            float maxSteer = Mathf.Lerp(36f, 8f, Mathf.InverseLerp(6f, 63f, Speed));
            steered = Mathf.MoveTowards(steered, Mathf.Clamp(Steer, -1f, 1f) * maxSteer, dt * 66f);
            wheels[0].steerAngle = steered;
            wheels[1].steerAngle = steered;
            if (Engine && !Reverse && !Parking && shiftTimer <= 0f)
            {
                int next = Gear;
                if (Gear < Pull.Length && Speed > UpKmh[Gear - 1]) next++;
                else if (Gear > 1 && Speed < UpKmh[Gear - 2] - 4.5f) next--;
                if (next != Gear) { Gear = next; shiftTimer = 0.22f; }
            }
            float pedal = Mathf.Clamp01(Throttle);
            float stopping = Mathf.Clamp01(Brake);
            float velocityLimit = Reverse ? 13f : 70f;
            float speedLimiter = Mathf.InverseLerp(velocityLimit, velocityLimit - 6f, Speed);
            float torque = Engine && !Parking && shiftTimer <= 0f
                ? (Reverse ? -1300f : Pull[Gear - 1]) * pedal * speedLimiter * (1f - stopping) : 0f;
            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i].motorTorque = i >= 2 ? torque : 0f;
                wheels[i].brakeTorque = stopping * 3800f + (Parking && i >= 2 ? 7600f : 0f);
            }
            // Limit wheel unloading at moderate steering without enforcing arcade yaw.
            ApplyAntiRoll(wheels[0], wheels[1]);
            ApplyAntiRoll(wheels[2], wheels[3]);
            float gearMin = !Reverse && Gear > 1 ? UpKmh[Gear - 2] - 4f : 0f;
            float gearMax = Reverse ? 14f : Gear < Pull.Length ? UpKmh[Gear - 1] : 71f;
            audibleThrottle = Mathf.MoveTowards(audibleThrottle, Engine ? pedal : 0, dt * 2.5f);
            float idealRpm = Engine ? 725f + 1500f * Mathf.InverseLerp(gearMin, gearMax, Speed)
                + audibleThrottle * (Parking ? 1300f : 350f) : 0f;
            Rpm = Mathf.MoveTowards(Rpm, idealRpm, dt * (Engine ? 900f : 2000f));
            soundTone = 2.25f * Rpm / 60f;
            soundGain = Mathf.Clamp01(Rpm / 700f) * (0.075f + audibleThrottle * 0.07f);
        }

        private void ApplyAntiRoll(WheelCollider left, WheelCollider right)
        {
            bool lg = left.GetGroundHit(out WheelHit hitL), rg = right.GetGroundHit(out WheelHit hitR);
            float lt = lg ? (-left.transform.InverseTransformPoint(hitL.point).y - left.radius) / left.suspensionDistance : 1f;
            float rt = rg ? (-right.transform.InverseTransformPoint(hitR.point).y - right.radius) / right.suspensionDistance : 1f;
            float force = Mathf.Clamp(lt - rt, -0.9f, 0.9f) * 10000f;
            if (lg) Body.AddForceAtPosition(left.transform.up * -force, left.transform.position);
            if (rg) Body.AddForceAtPosition(right.transform.up * force, right.transform.position);
        }

        private void LateUpdate()
        {
            if (Body == null) return;
            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i].GetWorldPose(out Vector3 position, out Quaternion rotation);
                tires[i].SetPositionAndRotation(position, rotation);
            }
            handwheel.localRotation = Quaternion.Euler(20f, 0f, -steered * 3.2f);
            for (int n = 0; n < 2; n++)
            {
                doorSwing[n] = Mathf.MoveTowards(doorSwing[n], doorCommand[n] ? 1f : 0f, Time.deltaTime * 1.25f);
                hinges[n, 0].localRotation = Quaternion.Euler(0f, 78f * doorSwing[n], 0f);
                hinges[n, 1].localRotation = Quaternion.Euler(0f, -78f * doorSwing[n], 0f);
            }
            if (Wipers) wiperBeat += Time.deltaTime * 4.3f;
            float wipe = Wipers ? (1f - Mathf.Cos(wiperBeat)) * 0.5f : 0f;
            bool blink = Mathf.Repeat(Time.time, 0.86f) < 0.43f;
            for (int i = 0; i < 2; i++)
            {
                beams[i].enabled = Headlights;
                headFaces[i].sharedMaterial = Headlights ? whiteOn : creamOff;
                brakes[i].sharedMaterial = Brake > 0.05f ? redOn : redOff;
                backs[i].sharedMaterial = Reverse ? whiteOn : creamOff;
                bool lit = blink && (Signal == (i == 0 ? -1 : 1) || Signal == 2);
                for (int j = 0; j < 2; j++) turnFaces[i, j].sharedMaterial = lit ? amberOn : amberOff;
                wiperPivot[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(i == 0 ? -69f : -67f, 34f, wipe));
            }
        }

        private void OnAudioFilterRead(float[] buffer, int channels)
        {
            if (sampleRate <= 0 || channels <= 0) return;
            double step = System.Math.Max(1f, soundTone) * (2d * System.Math.PI / sampleRate);
            float gain = soundGain;
            for (int i = 0; i < buffer.Length; i += channels)
            {
                phase += step;
                if (phase > 2d * System.Math.PI) phase -= 2d * System.Math.PI;
                float noise = gain * (float)(0.62d * System.Math.Sin(phase) +
                    0.26d * System.Math.Sin(2d * phase) + 0.08d * System.Math.Sin(4d * phase));
                for (int ch = 0; ch < channels; ch++) buffer[i + ch] += noise;
            }
        }
    }

    internal static class BusArt
    {
        internal static Material Matte(int rgb)
        {
            var m = new Material(Shader.Find("Debaltsevo/Matte") ?? Shader.Find("Standard"));
            m.color = ColorFrom(rgb);
            return m;
        }
        internal static Material Glow(int rgb)
        {
            var m = new Material(Shader.Find("Unlit/Color") ?? Shader.Find("Debaltsevo/Matte"));
            m.color = ColorFrom(rgb);
            return m;
        }
        internal static Material Glass()
        {
            var m = new Material(Shader.Find("DprBus/Glass") ?? Shader.Find("Unlit/Transparent"));
            m.color = new Color(0.24f, 0.43f, 0.47f, 0.24f);
            return m;
        }
        internal static Color ColorFrom(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
        internal static Transform Node(Transform parent, string name, Vector3 pos)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }
        internal static Transform Cube(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collision = false)
            => Shape(PrimitiveType.Cube, parent, name, pos, scale, mat, collision);
        internal static Transform Shape(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 scale, Material mat, bool collision = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localScale = scale;
            var rend = go.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            if (mat != null && mat.renderQueue >= 3000) rend.shadowCastingMode = ShadowCastingMode.Off;
            if (!collision)
            {
                var c = go.GetComponent<Collider>();
                c.enabled = false;
                Object.Destroy(c);
            }
            return t;
        }
        internal static void Label(Transform parent, string content, Vector3 pos, Quaternion rotation, float size, Color color)
        {
            var t = Node(parent, "Label " + content.Split('\n')[0], pos);
            t.localRotation = rotation;
            var label = t.gameObject.AddComponent<TextMesh>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font != null)
            {
                label.font = font;
                t.GetComponent<Renderer>().sharedMaterial = font.material;
            }
            label.text = content;
            label.color = color;
            label.fontSize = 45;
            label.characterSize = size;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
        }
    }
}
