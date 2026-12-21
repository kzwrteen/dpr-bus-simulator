using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DprBus.Map
{
    // Geometry-only preview of sourced roads. No model or route is inferred here.
    public sealed class OsmMapPreview : MonoBehaviour
    {
        [Serializable] public sealed class Point { public float x, z; }
        [Serializable] public sealed class Road {
            public string id, name, highway;
            public float widthM;
            public int lanes, part;
            public Point[] points;
        }
        [Serializable] public sealed class Data {
            public string schema, attribution;
            public Road[] roads;
        }
        private struct Chunk
        {
            public List<Vector3> vertices;
            public List<int> indices;
        }
        private Camera view;
        private readonly List<Material> createdMaterials = new List<Material>();
        private Vector3 center;
        private float height = 380f;
        private string note;
        private bool freeCamera = true;
        private Mesh mapMesh;

        public void SetFreeCamera(bool enabled) => freeCamera = enabled;

        private void Start()
        {
            var json = Resources.Load<TextAsset>("DebaltsevoRoads");
            if (json == null) { note = "Нет файла картографической выгрузки."; return; }
            var data = JsonUtility.FromJson<Data>(json.text);
            if (data == null || data.schema != "dprbus-osm-local-v1" || data.roads == null)
            { note = "Неизвестный формат картографической выгрузки."; return; }
            note = "Дебальцево — дорожная основа 1:1 • без высот и маршрута\n"
                 + data.attribution + " | W A S D — перемещение  ·  колесо — масштаб";
            RenderRoads(data.roads);
        }

        private void RenderRoads(Road[] roads)
        {
            var chunks = new SortedDictionary<int, Chunk>();
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            int segmentCount = 0;
            foreach (Road road in roads)
            {
                if (road == null || road.points == null || road.points.Length < 2) continue;
                float width = Width(road);
                if (width <= 0f) continue;
                int cls = road.highway == "trunk" || road.highway == "primary" ? 2 :
                    road.highway == "secondary" || road.highway == "tertiary" ? 1 : 0;
                if (!chunks.TryGetValue(cls, out Chunk c))
                {
                    c = new Chunk {vertices = new List<Vector3>(), indices = new List<int>()};
                    chunks.Add(cls, c);
                }
                float y = .018f + cls * .015f;
                for (int i = 1; i < road.points.Length; i++)
                {
                    Point pa = road.points[i - 1], pb = road.points[i];
                    if (pa == null || pb == null) continue;
                    Vector2 a = new Vector2(pa.x, pa.z), b = new Vector2(pb.x, pb.z);
                    if (float.IsNaN(a.x) || float.IsNaN(a.y) || float.IsNaN(b.x) || float.IsNaN(b.y)) continue;
                    Vector2 delta = b - a;
                    if (delta.sqrMagnitude < .0001f) continue;
                    min = Vector2.Min(min, Vector2.Min(a, b));
                    max = Vector2.Max(max, Vector2.Max(a, b));
                    Vector2 fwd = delta.normalized;
                    Vector2 side = new Vector2(-fwd.y, fwd.x) * (width * .5f);
                    // Tiny overlapping end caps avoid gaps at polyline vertices. This is a preview, not lane geometry.
                    a -= fwd * width * .30f;
                    b += fwd * width * .30f;
                    int first = c.vertices.Count;
                    c.vertices.Add(new Vector3(a.x + side.x, y, a.y + side.y));
                    c.vertices.Add(new Vector3(a.x - side.x, y, a.y - side.y));
                    c.vertices.Add(new Vector3(b.x + side.x, y, b.y + side.y));
                    c.vertices.Add(new Vector3(b.x - side.x, y, b.y - side.y));
                    c.indices.Add(first); c.indices.Add(first + 2); c.indices.Add(first + 1);
                    c.indices.Add(first + 1); c.indices.Add(first + 2); c.indices.Add(first + 3);
                    segmentCount++;
                }
            }
            if (segmentCount == 0) { note = "Выгрузка не содержит подходящих автомобильных дорог."; return; }
            var vertices = new List<Vector3>();
            var submeshes = new List<int[]>();
            var materials = new List<Material>();
            string[] colors = { "#656668", "#73716E", "#86807B" };
            foreach (KeyValuePair<int,Chunk> member in chunks)
            {
                Chunk chunk = member.Value;
                int start = vertices.Count;
                vertices.AddRange(chunk.vertices);
                for (int i = 0; i < chunk.indices.Count; i++) chunk.indices[i] += start;
                submeshes.Add(chunk.indices.ToArray());
                materials.Add(MaterialOf(colors[member.Key]));
            }
            var roadObject = new GameObject("OSM road centerlines (visual widths)");
            roadObject.transform.SetParent(transform, false);
            mapMesh = new Mesh { name = "DPR Bus OSM roads v1", indexFormat = IndexFormat.UInt32 };
            mapMesh.SetVertices(vertices);
            mapMesh.subMeshCount = submeshes.Count;
            for (int i = 0; i < submeshes.Count; i++) mapMesh.SetTriangles(submeshes[i], i);
            mapMesh.RecalculateNormals();
            mapMesh.RecalculateBounds();
            roadObject.AddComponent<MeshFilter>().sharedMesh = mapMesh;
            var renderer = roadObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials.ToArray();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            center = new Vector3((min.x + max.x) * .5f, 0, (min.y + max.y) * .5f);
            var grass = GameObject.CreatePrimitive(PrimitiveType.Cube);
            grass.name = "Flat placeholder ground (no height data)";
            grass.transform.SetParent(transform, false);
            grass.transform.localPosition = center - Vector3.up * .5f;
            grass.transform.localScale = new Vector3(max.x - min.x + 450f, 1, max.y - min.y + 450f);
            grass.GetComponent<Renderer>().sharedMaterial = MaterialOf("#4C5748");
            if (!freeCamera) return;
            view = new GameObject("OSM preview camera").AddComponent<Camera>();
            view.orthographic = true;
            view.nearClipPlane = .25f;
            view.farClipPlane = 800f;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(.2f, .22f, .23f);
            height = Mathf.Max(max.x - min.x, max.y - min.y) * .37f;
            PlaceView();
        }

        // Width is tagged data when present; estimated only for drawing the preview.
        private static float Width(Road r)
        {
            switch (r.highway)
            {
                case "motorway": case "motorway_link": case "trunk": case "trunk_link":
                case "primary": case "primary_link": case "secondary": case "secondary_link":
                case "tertiary": case "tertiary_link": case "residential": case "unclassified":
                case "service": case "living_street": case "road": break;
                default: return 0f;
            }
            if (r.widthM >= 2.2f && r.widthM <= 45) return r.widthM;
            if (r.lanes >= 1 && r.lanes <= 8) return Mathf.Max(3.2f, 3.15f * r.lanes);
            switch (r.highway)
            {
                case "trunk": case "primary": return 7.3f;
                case "secondary": case "tertiary": return 6.3f;
                case "service": return 3.25f;
                default: return 5.2f;
            }
        }

        private Material MaterialOf(string color)
        {
            Shader shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Legacy Shaders/Diffuse");
            ColorUtility.TryParseHtmlString(color, out Color tint);
            var material = new Material(shader) { color = tint };
            createdMaterials.Add(material);
            return material;
        }

        private void Update()
        {
            if (view == null) return;
            float dx = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
            float dz = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
            center += new Vector3(dx, 0, dz).normalized * (Time.deltaTime * height);
            height = Mathf.Clamp(height * Mathf.Exp(-Input.mouseScrollDelta.y * .17f), 40f, 3700f);
            PlaceView();
        }

        private void PlaceView()
        {
            view.orthographicSize = height;
            view.transform.SetPositionAndRotation(center + Vector3.up * 225f, Quaternion.Euler(90f, 0, 0));
        }

        private void OnGUI()
        {
            if (!freeCamera || note == null || Application.isBatchMode) return;
            GUI.Box(new Rect(12, 12, 492, 52), note);
        }

        private void OnDestroy()
        {
            if (mapMesh != null) Destroy(mapMesh);
            foreach (Material material in createdMaterials) if (material != null) Destroy(material);
        }
    }
}
