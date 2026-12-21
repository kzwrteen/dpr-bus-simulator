using UnityEngine;

namespace DprBus
{
    internal sealed class TrainingStop
    {
        internal readonly string Name;
        internal readonly Vector3 Target;
        internal readonly float Heading;
        internal readonly int Pickup, Drop, Due;
        internal TrainingStop(string name, float x, float z, float heading, int board, int alight, int due)
        {
            Name = name;
            Target = new Vector3(x, 0f, z);
            Heading = heading;
            Pickup = board;
            Drop = alight;
            Due = due;
        }
        internal Quaternion Facing => Quaternion.Euler(0f, Heading, 0f);
        internal Vector3 Forward => Facing * Vector3.forward;
        internal Vector3 Right => Facing * Vector3.right;
        internal Vector3 Sign => Target + Right * 4.5f + Forward * 4.1f;
        internal Vector3 Wait(int index) => Target + Right * (4.65f + (index % 2) * 0.55f)
            + Forward * (1.55f - index * 0.92f);
        internal bool Aligned(PazVehicle bus)
        {
            Vector3 diff = bus.transform.position - Target;
            return Mathf.Abs(Vector3.Dot(diff, Right)) < 2.45f &&
                   Mathf.Abs(Vector3.Dot(diff, Forward)) < 4.7f &&
                   Vector3.Dot(bus.transform.forward, Forward) > 0.72f;
        }
    }

    // Geometrically synthetic track. The names are training-stop labels, not real streets or transit service.
    internal static class BusTrainingWorld
    {
        internal static readonly Vector3 Spawn = new Vector3(-62f, 0f, -47.25f);
        internal static readonly Quaternion SpawnRotation = Quaternion.Euler(0f, 90f, 0f);
        internal static readonly Vector2[] Map = {
            new Vector2(-82f, -45f), new Vector2(82f, -45f), new Vector2(82f, 45f),
            new Vector2(-82f, 45f), new Vector2(-82f, -45f)
        };
        internal static readonly TrainingStop[] Stops = {
            new TrainingStop("Площадь", -38f, -47.25f, 90f, 4, 0, 35),
            new TrainingStop("Проспект", 84.25f, 2f, 0f, 3, 2, 95),
            new TrainingStop("Сквер", 19f, 47.25f, 270f, 2, 3, 160),
            new TrainingStop("Депо", -84.25f, 2f, 180f, 0, 4, 225)
        };

        internal static Light Build(Transform parent)
        {
            var land = BusArt.Matte(0x69745a);
            var grass = BusArt.Matte(0x748162);
            var asphalt = BusArt.Matte(0x42494b);
            var sidewalk = BusArt.Matte(0x99978a);
            var curb = BusArt.Matte(0xbcb9a5);
            var roadWhite = BusArt.Matte(0xd7d4be);
            var stopGold = BusArt.Glow(0xe4b65d);
            var depot = BusArt.Matte(0x54645d);
            var window = BusArt.Matte(0x748889);
            var roof = BusArt.Matte(0x56514a);
            var pole = BusArt.Matte(0x434d4d);
            var treeBark = BusArt.Matte(0x51453b);
            var leaves = new [] {BusArt.Matte(0x577657), BusArt.Matte(0x5c8064), BusArt.Matte(0x677c50)};
            var facades = new [] {BusArt.Matte(0xc2b7a0), BusArt.Matte(0xa79d89), BusArt.Matte(0xc7aa8c), BusArt.Matte(0x9ca6a0)};
            var scene = BusArt.Node(parent, "Synthetic training track", Vector3.zero);
            float sx = 0.0f;
            Box(scene, "Ground collision", sx, -0.65f, 0f, 430f, 1.30f, 410f, land, true);
            Box(scene, "Central greenspace", sx, 0.018f, 0f, 145f, 0.026f, 72f, grass);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(scene, "Horizontal road", 0f, 0.028f, s * 45f, 175f, 0.031f, 11f, asphalt);
                Box(scene, "Vertical road", s * 82f, 0.028f, 0f, 11f, 0.031f, 101f, asphalt);
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(scene, "Sidewalk X", 0f, 0.076f, s * 45f + side * 6.85f, 150f, 0.13f, 2.58f, sidewalk);
                    Box(scene, "Sidewalk Z", s * 82f + side * 6.85f, 0.076f, 0f, 2.58f, 0.13f, 76f, sidewalk);
                    Box(scene, "Kerb X", 0f, 0.087f, s * 45f + side * 5.57f, 150f, 0.15f, 0.18f, curb);
                    Box(scene, "Kerb Z", s * 82f + side * 5.57f, 0.087f, 0f, 0.18f, 0.15f, 76f, curb);
                }
                for (int x = -70; x <= 70; x += 8)
                    Box(scene, "Lane mark", x, 0.049f, s * 45f, 3.8f, 0.010f, 0.13f, roadWhite);
                for (int z = -32; z <= 32; z += 8)
                    Box(scene, "Lane mark", s * 82f, 0.049f, z, 0.13f, 0.010f, 3.8f, roadWhite);
            }
            foreach (var stop in Stops)
            {
                var stage = BusArt.Node(scene, "Stop " + stop.Name, stop.Target);
                stage.localRotation = stop.Facing;
                for (int j = -2; j <= 2; j++)
                    Box(stage, "Passenger pickup zone", 2.73f, 0.056f, j * 2.45f, 0.13f, 0.015f, 1.5f, stopGold);
                Box(stage, "Passenger pickup zone", 1.35f, 0.056f, -6.1f, 2.72f, 0.014f, 0.13f, stopGold);
                Box(stage, "Passenger pickup zone", 1.35f, 0.056f, 6.1f, 2.72f, 0.014f, 0.13f, stopGold);
                Box(stage, "Stop pole", 4.5f, 1.43f, 4.1f, 0.078f, 2.8f, 0.078f, pole);
                Box(stage, "Stop plate", 4.5f, 2.60f, 4.05f, 0.82f, 0.43f, 0.084f, depot);
                Box(stage, "Shelter bench", 5.72f, 0.57f, -0.5f, 0.46f, 0.11f, 3.5f, pole);
                Box(stage, "Shelter back", 6.18f, 1.52f, -0.5f, 0.12f, 2.64f, 3.7f, depot);
                Box(stage, "Shelter roof", 5.55f, 2.92f, -0.50f, 1.45f, 0.12f, 4.08f, depot);
                for (int s = -1; s <= 1; s += 2)
                    Box(stage, "Shelter post", 4.94f, 1.52f, -0.50f + s * 1.85f, 0.078f, 2.8f, 0.079f, pole);
            }
            for (int i = 0; i < 10; i++)
            {
                float x = -68f + (i % 5) * 33.2f, z = (i < 5 ? -1f : 1f) * (67f + i % 2 * 4f);
                float w = 12f + (i % 3) * 3.4f, d = 9f + i % 3, h = 5.5f + i % 4 * 2.7f;
                Box(scene, "Illustrative building", x, h * 0.5f, z, w, h, d, facades[i % facades.Length], true);
                Box(scene, "Roof cap", x, h + 0.22f, z, w + 0.65f, 0.45f, d + 0.65f, roof);
                for (int level = 0; level < Mathf.FloorToInt(h / 2.65f); level++)
                    for (int col = -2; col <= 2; col++)
                        Box(scene, "Window", x + col * (w / 6f), 1.65f + level * 2.7f, z - Mathf.Sign(z) * (d / 2f + 0.031f),
                            1.17f, 1.31f, 0.06f, window);
            }
            for (int i = 0; i < 32; i++)
            {
                float x, z;
                if (i < 16) { x = -67f + i % 8 * 19f; z = (i < 8 ? -1f : 1f) * (32f - (i % 3) * 4f); }
                else { x = (i % 2 == 0 ? -1f : 1f) * (95f + i % 5 * 4.6f); z = -48f + ((i - 16) / 2) * 12f; }
                float h = 2.9f + (i % 4) * 0.42f;
                Box(scene, "Tree trunk", x, h * 0.5f, z, 0.28f, h, 0.28f, treeBark);
                BusArt.Shape(PrimitiveType.Sphere, scene, "Tree crown", new Vector3(x, h + 0.44f, z),
                    new Vector3(3.2f + i % 3 * 0.44f, 3.9f, 3.2f), leaves[i % leaves.Length]);
            }
            for (int i = 0; i < 12; i++)
            {
                float x = -68f + i % 6 * 27.1f, z = i < 6 ? -56.2f : 56.2f;
                Box(scene, "Streetlight", x, 2.82f, z, 0.12f, 5.64f, 0.12f, pole);
                Box(scene, "Streetlight arm", x, 5.61f, z - Mathf.Sign(z) * 0.56f, 0.126f, 0.12f, 1.23f, pole);
                Box(scene, "Streetlight housing", x, 5.54f, z - Mathf.Sign(z) * 1.06f, 0.42f, 0.11f, 0.32f, curb);
            }
            var sunlight = BusArt.Node(scene, "Sun", Vector3.zero);
            var sun = sunlight.gameObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Hard;
            sun.shadowStrength = 0.74f;
            return sun;
        }

        private static void Box(Transform root, string name, float x, float y, float z, float w, float h, float l, Material m, bool collision = false)
            => BusArt.Cube(root, name, new Vector3(x, y, z), new Vector3(w, h, l), m, collision);
    }
}
