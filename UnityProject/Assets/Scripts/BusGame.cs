using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace DprBus
{
    [DefaultExecutionOrder(-50)]
    public sealed partial class BusGame : MonoBehaviour
    {
        private TrainingStop Stop => stopIndex < BusTrainingWorld.Stops.Length ? BusTrainingWorld.Stops[stopIndex] : null;
        private PazVehicle bus;
        private DrivingCamera rig;
        private Light sun;
        private bool dusk, paused, map = true, help, smoke, recovered;
        private bool routeStarted, arrived;
        private int stopIndex, waiting, alighting, onboard, totalBoarded, totalAlighted, totalLate;
        private int displayedArrival;
        private float elapsed, dwell;
        private enum Transfer { None, Boarding, Alighting }
        private Transfer transfer;
        private Transform traveler;
        private Transform[] waitingPeople;
        private Vector3 travelerStart, travelerEnd;
        private float travelerProgress;
        private int travelerDoor;
        private const int GraceSeconds = 25;
        private const float MaximumServiceSpeed = 1.0f;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            QualitySettings.shadowDistance = 70f;
            QualitySettings.shadowCascades = 0;
            Application.runInBackground = false;
            Time.timeScale = 1f;

            // Built-in render pipeline only, no URP or external assets required.
            sun = BusTrainingWorld.Build(transform);
            bus = PazVehicle.Spawn(transform, BusTrainingWorld.Spawn, BusTrainingWorld.SpawnRotation);
            rig = new DrivingCamera(transform, bus);
            SetLight(false);
            BeginStop();
            rig.Position(true);
            smoke = System.Array.Exists(System.Environment.GetCommandLineArgs(), arg => arg == "-dprBusSmoke");
            if (smoke)
            {
                Application.runInBackground = true;
                Time.timeScale = 3f;
                StartCoroutine(RunSmoke());
            }
            else CaptureMouse(true);
        }

        private void SetLight(bool evening)
        {
            dusk = evening;
            sun.transform.rotation = Quaternion.Euler(evening ? 11f : 34f, -138f, 0f);
            sun.color = evening ? new Color(1f, 0.58f, 0.37f) : new Color(1f, 0.89f, 0.72f);
            sun.intensity = evening ? 0.43f : 1.12f;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = evening ? new Color(0.25f, 0.25f, 0.33f) : new Color(0.52f, 0.57f, 0.61f);
            rig.Camera.backgroundColor = evening ? new Color(0.30f, 0.29f, 0.40f) : new Color(0.67f, 0.76f, 0.80f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = evening ? 0.008f : 0.005f;
            RenderSettings.fogColor = rig.Camera.backgroundColor;
        }

        private void Update()
        {
            if (!smoke)
            {
                if (Input.GetKeyDown(KeyCode.Escape)) SetPaused(!paused);
                if (paused) return;

                PazInput.Poll(bus);
                if (bus.Engine) routeStarted = true;
                if (Input.GetKeyDown(KeyCode.M)) map = !map;
                if (Input.GetKeyDown(KeyCode.H)) help = !help;
                if (Input.GetKeyDown(KeyCode.T)) SetLight(!dusk);
                if (Input.GetKeyDown(KeyCode.Backspace)) Recover();
                rig.Poll();
            }
            if (routeStarted && Stop != null) elapsed += Time.deltaTime;
            UpdateStop(Time.deltaTime);
        }

        private void LateUpdate()
        {
            if (!paused && !smoke) rig.Position(false);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && !smoke && bus != null) SetPaused(true);
        }

        private void SetPaused(bool value)
        {
            paused = value;
            Time.timeScale = value ? 0f : 1f;
            bus.Throttle = bus.Steer = 0f;
            bus.Brake = value ? 1f : 0f;
            CaptureMouse(!value);
        }

        private static void CaptureMouse(bool capture)
        {
            Cursor.lockState = capture ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !capture;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (!smoke) CaptureMouse(false);
        }

        private void Recover()
        {
            recovered = true;
            CancelTransfer();
            if (Stop != null) bus.Relocate(Stop.Target - Stop.Forward * 8.5f, Stop.Facing);
            else bus.Relocate(BusTrainingWorld.Spawn, BusTrainingWorld.SpawnRotation);
            rig.Position(true);
        }

        private void BeginStop()
        {
            arrived = false;
            dwell = 0f;
            displayedArrival = 0;
            if (Stop == null) return;
            waiting = Stop.Pickup;
            alighting = Mathf.Min(Stop.Drop, onboard);
            waitingPeople = new Transform[waiting];
            for (int i = 0; i < waiting; i++) waitingPeople[i] = MakePerson(Stop.Wait(i), i + stopIndex * 3);
        }

        private void UpdateStop(float dt)
        {
            if (Stop == null || !routeStarted) return;
            bool valid = Stop.Aligned(bus) && bus.Speed < MaximumServiceSpeed;
            if (valid && !arrived)
            {
                arrived = true;
                displayedArrival = Mathf.FloorToInt(elapsed);
                totalLate += Mathf.Max(0, displayedArrival - Stop.Due - GraceSeconds);
            }

            if (transfer != Transfer.None && (!valid || !bus.DoorIsOpen(travelerDoor)))
                CancelTransfer();
            if (!valid || !bus.AnyDoorOpen)
            {
                dwell = 0f;
                return;
            }
            if (transfer == Transfer.None)
            {
                dwell += dt;
                if (dwell < 0.45f) return;
                dwell = 0f;
                if (alighting > 0) StartTransfer(Transfer.Alighting);
                else if (waiting > 0) StartTransfer(Transfer.Boarding);
                else
                {
                    StopTime = displayedArrival - Stop.Due;
                    stopIndex++;
                    BeginStop();
                }
                return;
            }
            // Move a person independently of the bus. Stage a boarder at the curb while doors are closed.
            travelerEnd = transfer == Transfer.Boarding ? bus.DoorPoint(travelerDoor) - Vector3.up * 0.61f : travelerEnd;
            travelerProgress = Mathf.MoveTowards(travelerProgress, 1f, dt * 1.95f / Mathf.Max(1f, Vector3.Distance(travelerStart, travelerEnd)));
            float t = travelerProgress;
            traveler.position = Vector3.Lerp(travelerStart, travelerEnd, t);
            Vector3 heading = travelerEnd - travelerStart;
            heading.y = 0f;
            if (heading.sqrMagnitude > 0.04f) traveler.rotation = Quaternion.LookRotation(heading, Vector3.up);
            if (t < 1f) return;
            if (transfer == Transfer.Boarding)
            {
                waiting--;
                onboard++;
                totalBoarded++;
                waitingPeople[waiting] = null;
                Destroy(traveler.gameObject);
            }
            else
            {
                alighting--;
                onboard--;
                totalAlighted++;
                Destroy(traveler.gameObject, 15f);
            }
            transfer = Transfer.None;
            traveler = null;
        }

        private int StopTime { get; set; }
        private void StartTransfer(Transfer kind)
        {
            transfer = kind;
            travelerDoor = kind == Transfer.Boarding ? (bus.DoorIsOpen(0) ? 0 : 1) : (bus.DoorIsOpen(1) ? 1 : 0);
            Vector3 threshold = bus.DoorPoint(travelerDoor) - Vector3.up * 0.61f;
            int id = stopIndex * 3 + totalBoarded + totalAlighted;
            traveler = kind == Transfer.Boarding ? waitingPeople[waiting - 1] : MakePerson(threshold, id);
            travelerStart = traveler.position;
            travelerEnd = kind == Transfer.Boarding ? threshold : Stop.Wait(alighting - 1) - Stop.Forward * 3f;
            travelerProgress = 0f;
        }

        private void CancelTransfer()
        {
            if (traveler != null)
            {
                if (transfer == Transfer.Boarding && Stop != null) traveler.position = Stop.Wait(waiting - 1);
                else Destroy(traveler.gameObject);
            }
            transfer = Transfer.None;
            traveler = null;
            travelerProgress = 0f;
        }

        private Material[] riderColors, skinColors;
        private Material riderDark;
        private Transform MakePerson(Vector3 at, int i)
        {
            if (riderColors == null)
            {
                riderColors = new[] { BusArt.Matte(0x536d81), BusArt.Matte(0xb38253), BusArt.Matte(0x535f46),
                    BusArt.Matte(0x766879), BusArt.Matte(0x9a704c) };
                skinColors = new[] { BusArt.Matte(0xd0a780), BusArt.Matte(0xa87a57), BusArt.Matte(0xb98866) };
                riderDark = BusArt.Matte(0x383c41);
            }
            var h = BusArt.Node(transform, "Waiting or travelling passenger", at);
            Material jacket = riderColors[i % riderColors.Length];
            BusArt.Cube(h, "Coat", new Vector3(0f, 1.12f, 0f), new Vector3(0.35f, 0.54f, 0.23f), jacket);
            for (int s = -1; s <= 1; s += 2)
            {
                BusArt.Cube(h, "Sleeve", new Vector3(s * 0.225f, 1.10f, 0f), new Vector3(0.10f, 0.51f, 0.115f), jacket);
                BusArt.Cube(h, "Trouser leg", new Vector3(s * 0.106f, 0.49f, 0f), new Vector3(0.135f, 0.75f, 0.14f), riderDark);
            }
            BusArt.Shape(PrimitiveType.Sphere, h, "Head", new Vector3(0f, 1.55f, 0f), new Vector3(0.24f, 0.29f, 0.23f),
                skinColors[i % skinColors.Length]);
            return h;
        }

        private IEnumerator RunSmoke()
        {
            var tick = new WaitForFixedUpdate();
            for (int i = 0; i < 45; i++) yield return tick;
            bool ok = Check(bus.Parking && !bus.Engine && bus.Speed < 2f, "cold start and parking");
            bus.ToggleEngine();
            routeStarted = bus.Engine;
            bus.ToggleHeadlights(); bus.ToggleWipers(); bus.ToggleSignal(-1);
            ok &= Check(bus.Engine && bus.Wipers && bus.Headlights && bus.Signal == -1, "cab switches and ignition");
            bus.ToggleDoor(0);
            for (int i = 0; i < 60; i++) yield return tick;
            ok &= Check(bus.DoorIsOpen(0) && !bus.DoorIsOpen(1), "independent front door");
            bus.ToggleParking();
            bus.Throttle = 1f;
            for (int i = 0; i < 500 && bus.transform.position.x < -43.7f; i++) yield return tick;
            ok &= Check(bus.transform.position.x > -44.2f && bus.Speed > 4f && bus.AnyDoorOpen, "powered travel with open door");
            bus.Throttle = 0f;
            bus.Brake = 1f;
            for (int i = 0; i < 100 && bus.Speed > 0.6f; i++) yield return tick;
            bus.ToggleParking();
            ok &= Check(bus.Speed <= MaximumServiceSpeed, "service braking");
            ok &= Check(Stop == BusTrainingWorld.Stops[0] && Stop.Aligned(bus), "physically reached first stop zone");
            for (int i = 0; i < 1300 && stopIndex == 0; i++) yield return tick;
            ok &= Check(stopIndex == 1 && onboard == 4, "physical first-stop approach, boarding");
            // Direct placements exercise the remaining service/game-state transitions, not vehicle AI or pathfinding.
            for (int n = 1; n < BusTrainingWorld.Stops.Length && stopIndex == n; n++)
            {
                var s = BusTrainingWorld.Stops[n];
                bus.Relocate(s.Target, s.Facing);
                if (bus.DoorIsOpen(0)) bus.ToggleDoor(0);
                if (!bus.DoorIsOpen(1)) bus.ToggleDoor(1);
                for (int i = 0; i < 1600 && stopIndex == n; i++) yield return tick;
                ok &= Check(stopIndex == n + 1, "service transition " + n);
            }
            ok &= Check(Stop == null && totalBoarded == 9 && totalAlighted == 9 && onboard == 0, "route and passenger balance");
            Debug.Log(ok ? "DPR_BUS_SMOKE_PASS" : "DPR_BUS_SMOKE_FAIL");
            Time.timeScale = 1f;
            Application.Quit(ok ? 0 : 1);
        }

        private static bool Check(bool result, string label)
        {
            if (!result) Debug.LogError("DPR_BUS_SMOKE_FAIL: " + label);
            return result;
        }
    }
}
