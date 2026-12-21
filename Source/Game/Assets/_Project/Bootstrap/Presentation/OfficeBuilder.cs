using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace Game.Bootstrap.Presentation
{
    /// <summary>Lugar de trabalho: onde o funcionário para em pé, onde senta e para onde olha.</summary>
    public sealed class Seat
    {
        public Vector3 StandPoint;
        public Vector3 SitPoint;
        public Quaternion Facing;
    }

    /// <summary>Resultado da montagem: pontos que os funcionários usam e limites para a câmera.</summary>
    public sealed class OfficeLayout
    {
        public readonly List<Seat> Seats = new List<Seat>();
        public readonly List<Vector3> CoffeePoints = new List<Vector3>();
        public readonly List<Vector3> LoungePoints = new List<Vector3>();
        public Vector3 Door;
        public Vector3 Outside;
        public Bounds Bounds;
        public int AgentTypeId;
        public TextMesh Whiteboard;
        public TextMesh Sign;
    }

    /// <summary>
    /// Monta o escritório do nível atual a partir dos prefabs gerados por PresentationSetup.
    /// Tudo em metros, com o canto (0, 0, 0) no fundo-esquerda; a câmera olha de -Z para +Z.
    /// Paredes do fundo e da esquerda são inteiras; as da frente e da direita são rodapés (corte),
    /// para a visão de deus enxergar o interior.
    /// </summary>
    public static class OfficeBuilder
    {
        private const float CellWidth = 2.0f;
        private const float CellDepth = 2.6f;
        private const float WallHeight = 2.6f;
        private const float SideMargin = 1.2f;
        private const float LoungeWidth = 4.6f;
        private const float FrontMargin = 2.4f;
        private const float BackMargin = 1.4f;
        private const int MaxRenderedDesks = 200;

        private static readonly Dictionary<string, GameObject> PrefabCache = new Dictionary<string, GameObject>();
        private static int _agentTypeId = -1;

        /// <summary>Tipo de agente com raio pequeno, para caber entre as baias (o padrão tem 0,5 m).</summary>
        public static int AgentTypeId
        {
            get
            {
                if (_agentTypeId >= 0) return _agentTypeId;
                var settings = NavMesh.CreateSettings();
                settings.agentRadius = 0.22f;
                settings.agentHeight = 1.6f;
                settings.agentClimb = 0.2f;
                settings.agentSlope = 30f;
                _agentTypeId = settings.agentTypeID;
                return _agentTypeId;
            }
        }

        public static OfficeLayout Build(Transform parent, int tier, int capacity, string companyName)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            // Desativar antes de destruir: o NavMeshSurface antigo sai do NavMesh já, não no fim do quadro.
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var old = parent.GetChild(i).gameObject;
                old.SetActive(false);
                Object.Destroy(old);
            }

            var root = new GameObject($"Office_T{tier}").transform;
            root.SetParent(parent, false);
            var layout = new OfficeLayout { AgentTypeId = AgentTypeId };

            int desks = Mathf.Clamp(capacity, 1, MaxRenderedDesks);
            int cols = Mathf.Max(2, Mathf.CeilToInt(Mathf.Sqrt(desks * 1.8f)));
            int rows = Mathf.CeilToInt(desks / (float)cols);
            // Ilhas: linhas em pares, frente a frente; arredonda para par quando há mais de uma linha.
            if (rows > 1 && rows % 2 == 1) rows++;

            float workW = cols * CellWidth;
            float workD = rows * CellDepth;
            float sizeX = Mathf.Max(8f, SideMargin + workW + LoungeWidth);
            float sizeZ = Mathf.Max(7f, FrontMargin + workD + BackMargin);
            layout.Bounds = new Bounds(new Vector3(sizeX / 2f, 1f, sizeZ / 2f), new Vector3(sizeX, 2f, sizeZ));

            bool garage = tier == 0;
            BuildShell(root, sizeX, sizeZ, garage);
            BuildDesks(root, layout, desks, cols);
            BuildKitchen(root, layout, sizeX, sizeZ);
            BuildLounge(root, layout, sizeX, sizeZ);
            BuildDecor(root, layout, sizeX, sizeZ, garage, companyName);

            layout.Door = new Vector3(1.6f, 0f, 0.6f);
            layout.Outside = new Vector3(1.6f, 0f, -2.5f);

            var surface = root.gameObject.AddComponent<NavMeshSurface>();
            surface.agentTypeID = layout.AgentTypeId;
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            return layout;
        }

        // ---------- casca: piso, paredes, exterior ----------

        private static void BuildShell(Transform root, float sizeX, float sizeZ, bool garage)
        {
            var ground = Box(root, "Ground", new Vector3(sizeX / 2f, -0.06f, sizeZ / 2f - 3f), new Vector3(sizeX + 40f, 0.1f, sizeZ + 40f),
                Palette.Tint("Proto_Floor", garage ? new Color(0.30f, 0.33f, 0.27f) : new Color(0.24f, 0.26f, 0.28f)));
            ground.layer = 0;
            // Calçada na frente (o NavMesh precisa dela para o caminho até a porta).
            Box(root, "Sidewalk", new Vector3(sizeX / 2f, -0.04f, -2.2f), new Vector3(sizeX + 6f, 0.1f, 4.4f),
                Palette.Tint("Proto_Floor", new Color(0.62f, 0.61f, 0.58f)));
            Box(root, "Floor", new Vector3(sizeX / 2f, -0.05f, sizeZ / 2f), new Vector3(sizeX, 0.1f, sizeZ),
                Palette.Tint("Proto_Floor", garage ? new Color(0.56f, 0.56f, 0.54f) : new Color(0.84f, 0.82f, 0.78f)));

            // Fundo com janelas, esquerda inteira.
            WallRun(root, new Vector3(0f, 0f, sizeZ), Vector3.right, sizeX, garage ? "wall" : "wallWindow", alternate: !garage);
            WallRun(root, new Vector3(0f, 0f, 0f), Vector3.forward, sizeZ, "wall", alternate: false);
            // Rodapés de corte na frente e na direita (com vão de porta na frente).
            var baseboard = Palette.Tint("Proto_Wall", new Color(0.92f, 0.91f, 0.88f));
            Box(root, "BaseFrontL", new Vector3(0.6f, 0.08f, 0f), new Vector3(1.2f, 0.16f, 0.12f), baseboard);
            Box(root, "BaseFrontR", new Vector3((2.0f + sizeX) / 2f, 0.08f, 0f), new Vector3(sizeX - 2.0f, 0.16f, 0.12f), baseboard);
            Box(root, "BaseRight", new Vector3(sizeX, 0.08f, sizeZ / 2f), new Vector3(0.12f, 0.16f, sizeZ), baseboard);
            Place(root, "rugDoormat", new Vector3(1.6f, 0.01f, 0.45f), 0f, 0.6f);
        }

        /// <summary>Parede em segmentos de 2 m (o último é escalado para fechar o comprimento).</summary>
        private static void WallRun(Transform root, Vector3 start, Vector3 dir, float length, string prefab, bool alternate)
        {
            const float segment = 2.0f;
            int count = Mathf.CeilToInt(length / segment - 0.01f);
            float yaw = dir == Vector3.right ? 0f : 90f;
            for (int i = 0; i < count; i++)
            {
                float w = Mathf.Min(segment, length - i * segment);
                string name = alternate && i % 2 == 1 && w > 1.9f ? "wallWindow" : (alternate ? "wall" : prefab);
                if (!alternate) name = prefab;
                var go = Place(root, name, start + dir * (i * segment + w / 2f), yaw, 1f);
                if (go != null && w < segment) go.transform.localScale = new Vector3(w / segment, 1f, 1f);
            }
        }

        // ---------- baias ----------

        private static void BuildDesks(Transform root, OfficeLayout layout, int desks, int cols)
        {
            for (int i = 0; i < desks; i++)
            {
                int col = i % cols;
                int row = i / cols;
                float x = SideMargin + col * CellWidth + CellWidth / 2f;
                // Linhas em pares: a linha par olha para o fundo (+Z), a ímpar para a frente (-Z), mesas encostadas.
                int pair = row / 2;
                bool facingBack = row % 2 == 0;
                float pairCenter = FrontMargin + pair * CellDepth * 2f + CellDepth;
                float deskZ = pairCenter + (facingBack ? -0.42f : 0.42f);
                float yaw = facingBack ? 0f : 180f;
                var rot = Quaternion.Euler(0f, yaw, 0f);
                var deskPos = new Vector3(x, 0f, deskZ);

                Place(root, "desk", deskPos, yaw, 1f);
                Place(root, "computerScreen", deskPos + rot * new Vector3(0f, 0.77f, 0.12f), yaw + 180f, 1f);
                Place(root, "computerKeyboard", deskPos + rot * new Vector3(0f, 0.77f, -0.18f), yaw + 180f, 1f);
                Place(root, "computerMouse", deskPos + rot * new Vector3(0.38f, 0.77f, -0.18f), yaw + 180f, 1f);
                Place(root, "chairDesk", deskPos + rot * new Vector3(0f, 0f, -0.78f), yaw + 180f, 1f);
                if (i % 3 == 1) Place(root, "plantSmall2", deskPos + rot * new Vector3(-0.58f, 0.77f, 0.18f), yaw, 1f);

                layout.Seats.Add(new Seat
                {
                    StandPoint = deskPos + rot * new Vector3(0f, 0f, -1.30f),
                    SitPoint = deskPos + rot * new Vector3(0f, 0.12f, -0.72f),
                    Facing = rot,
                });
            }
        }

        // ---------- copa e descanso ----------

        private static void BuildKitchen(Transform root, OfficeLayout layout, float sizeX, float sizeZ)
        {
            float x0 = sizeX - LoungeWidth + 0.5f;
            float z = sizeZ - 0.48f;
            Place(root, "kitchenCabinet", new Vector3(x0 + 0.45f, 0f, z), 180f, 1f);
            Place(root, "kitchenSink", new Vector3(x0 + 1.35f, 0f, z), 180f, 1f);
            Place(root, "kitchenFridge", new Vector3(x0 + 2.30f, 0f, z + 0.15f), 180f, 1f);
            Place(root, "kitchenCoffeeMachine", new Vector3(x0 + 0.45f, 0.9f, z + 0.05f), 180f, 1f);
            Place(root, "kitchenMicrowave", new Vector3(x0 + 1.40f, 0.98f, z + 0.10f), 180f, 1f);
            // Garrafa térmica de café: item obrigatório de escritório brasileiro.
            var thermos = Cylinder(root, "Thermos", new Vector3(x0 + 0.85f, 1.02f, z), new Vector3(0.11f, 0.12f, 0.11f), Palette.Tint("Proto_Agent", new Color(0.70f, 0.10f, 0.12f)));
            Cylinder(thermos.transform, "Cap", new Vector3(0f, 1.15f, 0f), new Vector3(0.9f, 0.2f, 0.9f), Palette.Tint("Proto_Agent", new Color(0.12f, 0.12f, 0.12f)), local: true);
            layout.CoffeePoints.Add(new Vector3(x0 + 0.45f, 0f, z - 0.75f));
            layout.CoffeePoints.Add(new Vector3(x0 + 1.10f, 0f, z - 0.80f));
            layout.CoffeePoints.Add(new Vector3(x0 + 1.70f, 0f, z - 0.85f));
            Place(root, "trashcan", new Vector3(x0 + 3.1f, 0f, z), 0f, 1f);
        }

        private static void BuildLounge(Transform root, OfficeLayout layout, float sizeX, float sizeZ)
        {
            float cx = sizeX - LoungeWidth / 2f + 0.3f;
            float cz = Mathf.Min(sizeZ - 3.2f, FrontMargin + 2.2f);
            Place(root, "rugRounded", new Vector3(cx, 0.005f, cz), 0f, 0.75f);
            Place(root, "loungeSofa", new Vector3(cx, 0f, cz + 1.0f), 180f, 1f);
            Place(root, "tableCoffee", new Vector3(cx + 0.25f, 0f, cz), 0f, 1f);
            Place(root, "loungeChair", new Vector3(cx - 1.55f, 0f, cz), 90f, 1f);
            layout.LoungePoints.Add(new Vector3(cx - 0.6f, 0f, cz + 0.45f));
            layout.LoungePoints.Add(new Vector3(cx + 0.6f, 0f, cz + 0.45f));
            layout.LoungePoints.Add(new Vector3(cx - 0.9f, 0f, cz - 0.7f));
            layout.LoungePoints.Add(new Vector3(cx + 1.2f, 0f, cz - 0.6f));
        }

        // ---------- decoração e identidade ----------

        private static void BuildDecor(Transform root, OfficeLayout layout, float sizeX, float sizeZ, bool garage, string companyName)
        {
            Place(root, "pottedPlant", new Vector3(0.45f, 0f, sizeZ - 0.45f), 0f, 1f);
            Place(root, "pottedPlant", new Vector3(sizeX - 0.45f, 0f, 0.6f), 0f, 1f);
            Place(root, "bookcaseOpen", new Vector3(0.32f, 0f, sizeZ - 1.6f), 90f, 1f);
            Place(root, "coatRackStanding", new Vector3(0.4f, 0f, 1.4f), 0f, 1f);
            if (garage)
            {
                Place(root, "cardboardBoxClosed", new Vector3(sizeX - 0.6f, 0f, 1.6f), 15f, 1f);
                Place(root, "cardboardBoxOpen", new Vector3(sizeX - 0.7f, 0f, 2.3f), -10f, 1f);
                Place(root, "cardboardBoxClosed", new Vector3(sizeX - 0.55f, 0.56f, 1.65f), 40f, 1f);
            }

            // Quadro branco na parede da esquerda: mostra a Nota Técnica da vez.
            float boardZ = Mathf.Clamp(sizeZ / 2f, 2.6f, sizeZ - 2.8f);
            var board = Box(root, "Whiteboard", new Vector3(0.09f, 1.45f, boardZ), new Vector3(0.04f, 0.95f, 1.7f), Palette.Tint("Proto_Wall", Color.white));
            Box(root, "WhiteboardFrame", new Vector3(0.085f, 1.45f, boardZ), new Vector3(0.03f, 1.01f, 1.76f), Palette.Tint("Proto_Agent", new Color(0.55f, 0.57f, 0.60f)));
            board.transform.SetAsLastSibling();
            layout.Whiteboard = Text(root, "WhiteboardText", new Vector3(0.115f, 1.84f, boardZ - 0.80f), Quaternion.Euler(0f, -90f, 0f), 0.045f, new Color(0.10f, 0.20f, 0.45f), TextAnchor.UpperLeft);

            // Letreiro com o nome da empresa na parede do fundo.
            layout.Sign = Text(root, "Sign", new Vector3(sizeX / 2f, 2.15f, sizeZ - 0.07f), Quaternion.identity, 0.055f, new Color(0.07f, 0.42f, 0.40f), TextAnchor.MiddleCenter);
            layout.Sign.text = companyName;
        }

        // ---------- utilitários ----------

        public static GameObject Place(Transform parent, string prefab, Vector3 position, float yaw, float scale)
        {
            if (!PrefabCache.TryGetValue(prefab, out var source))
            {
                source = Resources.Load<GameObject>("Prefabs/Furniture/" + prefab);
                if (source == null) Debug.LogError($"[Office] Prefab ausente: Prefabs/Furniture/{prefab}");
                PrefabCache[prefab] = source;
            }
            if (source == null) return null;
            var go = Object.Instantiate(source, parent);
            go.transform.localPosition = position;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (!Mathf.Approximately(scale, 1f)) go.transform.localScale = Vector3.one * scale;
            go.isStatic = true;
            return go;
        }

        private static GameObject Box(Transform parent, string name, Vector3 center, Vector3 size, Material material)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.isStatic = true;
            return go;
        }

        private static GameObject Cylinder(Transform parent, string name, Vector3 position, Vector3 scale, Material material, bool local = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        private static TextMesh Text(Transform parent, string name, Vector3 position, Quaternion rotation, float size, Color color, TextAnchor anchor)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            var text = go.AddComponent<TextMesh>();
            text.font = Palette.Font;
            text.GetComponent<MeshRenderer>().sharedMaterial = Palette.Font.material;
            text.fontSize = 64;
            text.characterSize = size;
            text.anchor = anchor;
            text.alignment = anchor == TextAnchor.MiddleCenter ? TextAlignment.Center : TextAlignment.Left;
            text.color = color;
            return text;
        }
    }

    /// <summary>Materiais de runtime derivados dos materiais explícitos em Resources (o padrão do pipeline é removido da build).</summary>
    public static class Palette
    {
        private static readonly Dictionary<(string, Color), Material> Cache = new Dictionary<(string, Color), Material>();
        private static Font _font;

        public static Font Font
        {
            get
            {
                if (_font == null) _font = Resources.Load<Font>("Fonts/Inter-SemiBold")
                    ?? throw new InvalidOperationException("Fonte ausente: Resources/Fonts/Inter-SemiBold");
                return _font;
            }
        }

        public static Material Tint(string baseMaterial, Color color, float emission = 0f)
        {
            var key = (baseMaterial, color);
            if (Cache.TryGetValue(key, out var m) && m != null) return m;
            var source = Resources.Load<Material>("Materials/" + baseMaterial);
            if (source == null) throw new InvalidOperationException($"Material ausente: Resources/Materials/{baseMaterial}");
            m = new Material(source) { name = $"{baseMaterial}_{ColorUtility.ToHtmlStringRGB(color)}" };
            m.SetColor("_BaseColor", color);
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color * emission);
            }
            Cache[key] = m;
            return m;
        }
    }
}
