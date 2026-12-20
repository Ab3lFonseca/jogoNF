using System;
using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using Random = System.Random;

namespace Game.Bootstrap
{
    /// <summary>
    /// Stress test técnico da Fase 0 (--stress-test): monta um escritório procedural, gera o NavMesh
    /// em runtime e põe N agentes circulando entre mesas. Mede frame times com vsync desligado e grava
    /// um relatório JSON. Precisa de renderização real: não rode com -nographics.
    /// Saída: 0 se todos os agentes nasceram no NavMesh e navegaram (e o FPS mínimo, se informado,
    /// foi atingido); 1 caso contrário.
    /// </summary>
    public sealed class StressTestRunner : MonoBehaviour
    {
        [Serializable]
        public sealed class Report
        {
            public bool passed;
            public string failure = string.Empty;
            public string buildId = string.Empty;
            public int agentsRequested;
            public int agentsSpawned;
            public int destinationsReached;
            public int agentsWithInvalidPath;
            public int agentsNeverArrived;
            public float warmupSeconds;
            public float measureSeconds;
            public int framesMeasured;
            public float avgFps;
            public float medianFrameMs;
            public float p95FrameMs;
            public float p99FrameMs;
            public float maxFrameMs;
            public float onePercentLowFps;
            public float minFpsRequired;
            public float navMeshBuildMs;
            public string resolution = string.Empty;
            public string cpu = string.Empty;
            public int cpuCores;
            public string gpu = string.Empty;
            public string graphicsApi = string.Empty;
            public int ramMb;
            public int vramMb;
            public string unityVersion = string.Empty;
        }

        private const int DeskColumns = 8;
        private const int DeskRows = 6;
        private const float OfficeWidth = 64f;   // eixo X
        private const float OfficeDepth = 44f;   // eixo Z
        private const float WallHeight = 3f;

        private string _reportPath;
        private int _agentCount = 300;
        private float _warmup = 5f;
        private float _measure = 30f;
        private float _minFps;

        private readonly List<Vector3> _waypoints = new List<Vector3>();
        private readonly List<AgentState> _agents = new List<AgentState>();
        private readonly List<float> _frameTimes = new List<float>(8192);
        private readonly Report _report = new Report();
        private Random _rng;
        private Material _floorMat, _wallMat, _deskMat, _agentMat;
        private float _elapsed;
        private bool _finished;

        private sealed class AgentState
        {
            public NavMeshAgent Agent;
            public float IdleUntil;
            public bool Arrived;
        }

        private string _screenshotPath;

        public void Configure(string reportPath, int agents, float warmupSeconds, float measureSeconds, float minFps, string screenshotPath = null)
        {
            _reportPath = reportPath;
            _screenshotPath = screenshotPath;
            _agentCount = Mathf.Max(1, agents);
            _warmup = Mathf.Max(0f, warmupSeconds);
            _measure = Mathf.Max(1f, measureSeconds);
            _minFps = Mathf.Max(0f, minFps);
        }

        private void Start()
        {
            try
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                _rng = new Random(20270104);

                _report.buildId = BuildInfo.Load().buildId;
                _report.agentsRequested = _agentCount;
                _report.warmupSeconds = _warmup;
                _report.measureSeconds = _measure;
                _report.minFpsRequired = _minFps;

                LoadMaterials();
                var office = BuildOffice();
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var surface = office.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.Children;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
                surface.BuildNavMesh();
                _report.navMeshBuildMs = (float)sw.Elapsed.TotalMilliseconds;
                if (surface.navMeshData == null) throw new InvalidOperationException("NavMesh não foi gerado.");

                SpawnAgents();
                SetupCamera();
                Debug.Log($"[StressTest] {_agents.Count} agentes, {_waypoints.Count} destinos, NavMesh em {_report.navMeshBuildMs:0} ms. " +
                          $"Aquecendo {_warmup:0} s, medindo {_measure:0} s.");
            }
            catch (Exception ex)
            {
                Fail(ex.GetType().Name + ": " + ex.Message);
                Debug.LogError($"[StressTest] {ex}");
            }
        }

        private void Update()
        {
            if (_finished) return;
            float now = Time.unscaledTime;
            float dt = Time.unscaledDeltaTime;
            _elapsed += dt;

            foreach (var a in _agents)
            {
                var agent = a.Agent;
                if (agent.pathPending) continue;
                if (a.IdleUntil > 0f)
                {
                    if (now < a.IdleUntil) continue;
                    a.IdleUntil = 0f;
                    agent.SetDestination(RandomWaypoint());
                    continue;
                }
                if (agent.remainingDistance <= agent.stoppingDistance + 0.1f)
                {
                    a.Arrived = true;
                    _report.destinationsReached++;
                    a.IdleUntil = now + 1f + (float)_rng.NextDouble() * 3f; // "trabalhando" na mesa
                }
            }

            if (_elapsed > _warmup) _frameTimes.Add(dt * 1000f);
            if (_elapsed >= _warmup + _measure) Finish();
        }

        private GameObject BuildOffice()
        {
            var root = new GameObject("StressOffice");
            Block(root, _floorMat, "Piso", new Vector3(0, -0.05f, 0), new Vector3(OfficeWidth, 0.1f, OfficeDepth));

            float hw = OfficeWidth / 2f, hd = OfficeDepth / 2f;
            Block(root, _wallMat, "Parede N", new Vector3(0, WallHeight / 2, hd), new Vector3(OfficeWidth, WallHeight, 0.2f));
            Block(root, _wallMat, "Parede S", new Vector3(0, WallHeight / 2, -hd), new Vector3(OfficeWidth, WallHeight, 0.2f));
            Block(root, _wallMat, "Parede L", new Vector3(hw, WallHeight / 2, 0), new Vector3(0.2f, WallHeight, OfficeDepth));
            Block(root, _wallMat, "Parede O", new Vector3(-hw, WallHeight / 2, 0), new Vector3(0.2f, WallHeight, OfficeDepth));

            // Divisória central com três portas de 3 m: separa "Desenvolvimento" de "Suporte/Comercial".
            float doorWidth = 3f;
            float[] doorCenters = { -16f, 0f, 16f };
            float segStart = -hw;
            foreach (float door in doorCenters)
            {
                float segEnd = door - doorWidth / 2f;
                WallSegment(root, _wallMat, segStart, segEnd, 0f);
                segStart = door + doorWidth / 2f;
            }
            WallSegment(root, _wallMat, segStart, hw, 0f);

            // Mesas em grade, metade de cada lado da divisória. Destinos ficam 1,2 m à frente de cada mesa.
            float marginX = 6f, marginZ = 4f;
            float stepX = (OfficeWidth - 2 * marginX) / (DeskColumns - 1);
            float stepZ = (hd - 2 * marginZ) / (DeskRows / 2 - 1);
            for (int c = 0; c < DeskColumns; c++)
            {
                for (int r = 0; r < DeskRows; r++)
                {
                    float x = -hw + marginX + c * stepX;
                    int half = r / (DeskRows / 2);           // 0 = sul, 1 = norte
                    int rowInHalf = r % (DeskRows / 2);
                    float z = (half == 0 ? -hd : 0f) + marginZ + rowInHalf * stepZ;
                    Block(root, _deskMat, $"Mesa {c}-{r}", new Vector3(x, 0.4f, z), new Vector3(2.4f, 0.8f, 1.2f));
                    _waypoints.Add(new Vector3(x, 0f, z - 1.2f));
                }
            }
            // Pontos de convivência (copa, sala de reunião, impressora).
            _waypoints.Add(new Vector3(-hw + 3f, 0f, hd - 3f));
            _waypoints.Add(new Vector3(hw - 3f, 0f, hd - 3f));
            _waypoints.Add(new Vector3(hw - 3f, 0f, -hd + 3f));
            return root;
        }

        /// <summary>
        /// Materiais URP de protótipo (Assets/_Project/Resources/Materials). Sem eles a cena sai magenta
        /// na build, porque o material padrão do pipeline usado por CreatePrimitive é removido no stripping.
        /// </summary>
        private void LoadMaterials()
        {
            _floorMat = LoadMaterial("Proto_Floor");
            _wallMat = LoadMaterial("Proto_Wall");
            _deskMat = LoadMaterial("Proto_Desk");
            _agentMat = LoadMaterial("Proto_Agent");
        }

        private static Material LoadMaterial(string name)
        {
            var mat = Resources.Load<Material>("Materials/" + name);
            if (mat == null) throw new InvalidOperationException($"Material '{name}' não encontrado em Resources/Materials.");
            if (mat.shader == null || !mat.shader.isSupported)
                throw new InvalidOperationException($"Shader do material '{name}' ausente ou não suportado ({mat.shader?.name}).");
            return mat;
        }

        private static void WallSegment(GameObject root, Material material, float xFrom, float xTo, float z)
        {
            float length = xTo - xFrom;
            if (length <= 0.01f) return;
            Block(root, material, "Divisória", new Vector3((xFrom + xTo) / 2f, WallHeight / 2f, z), new Vector3(length, WallHeight, 0.2f));
        }

        private static void Block(GameObject root, Material material, string name, Vector3 position, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(root.transform, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            go.isStatic = true;
            go.GetComponent<Renderer>().sharedMaterial = material;
        }

        private void SpawnAgents()
        {
            // Snap dos destinos ao NavMesh; descarta os que não caem nele.
            for (int i = _waypoints.Count - 1; i >= 0; i--)
            {
                if (NavMesh.SamplePosition(_waypoints[i], out var hit, 1.5f, NavMesh.AllAreas)) _waypoints[i] = hit.position;
                else _waypoints.RemoveAt(i);
            }
            if (_waypoints.Count < 2) throw new InvalidOperationException($"Destinos válidos insuficientes no NavMesh: {_waypoints.Count}.");

            for (int i = 0; i < _agentCount; i++)
            {
                Vector3 candidate = new Vector3(
                    (float)(_rng.NextDouble() - 0.5) * (OfficeWidth - 4f), 0f,
                    (float)(_rng.NextDouble() - 0.5) * (OfficeDepth - 4f));
                if (!NavMesh.SamplePosition(candidate, out var hit, 3f, NavMesh.AllAreas)) continue;

                var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.name = "Agente " + i;
                Destroy(go.GetComponent<Collider>());
                go.GetComponent<Renderer>().sharedMaterial = _agentMat;
                go.transform.localScale = new Vector3(0.6f, 0.9f, 0.6f);
                go.transform.position = hit.position + Vector3.up * 0.9f;

                var agent = go.AddComponent<NavMeshAgent>();
                agent.radius = 0.35f;
                agent.height = 1.8f;
                agent.baseOffset = 0.9f;
                agent.speed = 1.4f + (float)_rng.NextDouble() * 0.6f;
                agent.angularSpeed = 360f;
                agent.acceleration = 8f;
                agent.stoppingDistance = 0.3f;
                agent.obstacleAvoidanceType = ObstacleAvoidanceType.MedQualityObstacleAvoidance;
                agent.avoidancePriority = _rng.Next(30, 70);
                if (!agent.Warp(hit.position) || !agent.isOnNavMesh) { Destroy(go); continue; }

                agent.SetDestination(RandomWaypoint());
                _agents.Add(new AgentState { Agent = agent });
            }
            _report.agentsSpawned = _agents.Count;
        }

        private Vector3 RandomWaypoint() => _waypoints[_rng.Next(_waypoints.Count)];

        private static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null) cam = new GameObject("Camera").AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 42f, -40f);
            cam.transform.rotation = Quaternion.Euler(50f, 0f, 0f);
            cam.fieldOfView = 55f;
            cam.farClipPlane = 300f;
        }

        private void Finish()
        {
            _finished = true;
            try
            {
                foreach (var a in _agents)
                {
                    if (a.Agent.pathStatus == NavMeshPathStatus.PathInvalid) _report.agentsWithInvalidPath++;
                    if (!a.Arrived) _report.agentsNeverArrived++;
                }
                FillFrameStats();
                FillHardware();

                var problems = new List<string>();
                if (_report.agentsSpawned < _report.agentsRequested)
                    problems.Add($"só {_report.agentsSpawned}/{_report.agentsRequested} agentes nasceram no NavMesh");
                if (_report.agentsWithInvalidPath > 0) problems.Add($"{_report.agentsWithInvalidPath} agentes com caminho inválido");
                if (_report.destinationsReached == 0) problems.Add("nenhum agente chegou a um destino");
                if (_minFps > 0f && _report.avgFps < _minFps) problems.Add($"FPS médio {_report.avgFps:0.0} abaixo do mínimo {_minFps:0.0}");

                if (string.IsNullOrEmpty(_report.failure))
                {
                    _report.passed = problems.Count == 0;
                    _report.failure = string.Join("; ", problems);
                }
            }
            catch (Exception ex)
            {
                Fail(ex.GetType().Name + ": " + ex.Message);
                Debug.LogError($"[StressTest] {ex}");
            }
            WriteReportAndQuit();
        }

        private void FillFrameStats()
        {
            _report.framesMeasured = _frameTimes.Count;
            if (_frameTimes.Count == 0) return;
            var sorted = new List<float>(_frameTimes);
            sorted.Sort();
            double total = 0;
            foreach (float t in sorted) total += t;
            _report.avgFps = (float)(1000.0 * sorted.Count / total);
            _report.medianFrameMs = Percentile(sorted, 0.50f);
            _report.p95FrameMs = Percentile(sorted, 0.95f);
            _report.p99FrameMs = Percentile(sorted, 0.99f);
            _report.maxFrameMs = sorted[sorted.Count - 1];

            // 1% low: FPS médio do 1% de frames mais lentos.
            int worst = Mathf.Max(1, sorted.Count / 100);
            double worstTotal = 0;
            for (int i = sorted.Count - worst; i < sorted.Count; i++) worstTotal += sorted[i];
            _report.onePercentLowFps = (float)(1000.0 * worst / worstTotal);
        }

        private static float Percentile(List<float> sorted, float p)
        {
            int index = Mathf.Clamp(Mathf.CeilToInt(p * sorted.Count) - 1, 0, sorted.Count - 1);
            return sorted[index];
        }

        private void FillHardware()
        {
            _report.resolution = $"{Screen.width}x{Screen.height}";
            _report.cpu = SystemInfo.processorType;
            _report.cpuCores = SystemInfo.processorCount;
            _report.gpu = SystemInfo.graphicsDeviceName;
            _report.graphicsApi = SystemInfo.graphicsDeviceVersion;
            _report.ramMb = SystemInfo.systemMemorySize;
            _report.vramMb = SystemInfo.graphicsMemorySize;
            _report.unityVersion = Application.unityVersion;
        }

        private void Fail(string message)
        {
            _report.passed = false;
            _report.failure = message;
            if (!_finished) { _finished = true; FillHardware(); WriteReportAndQuit(); }
        }

        private void WriteReportAndQuit()
        {
            string path = string.IsNullOrWhiteSpace(_reportPath)
                ? Path.Combine(Application.persistentDataPath, "stress-report.json")
                : _reportPath;
            try
            {
                string dir = Path.GetDirectoryName(Path.GetFullPath(path));
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, JsonUtility.ToJson(_report, prettyPrint: true));
            }
            catch (Exception ex)
            {
                Debug.LogError($"[StressTest] Não foi possível gravar o relatório em {path}: {ex.Message}");
            }
            Debug.Log($"[StressTest] {(_report.passed ? "APROVADO" : "REPROVADO")}: {_report.agentsSpawned} agentes, " +
                      $"FPS médio {_report.avgFps:0.0}, 1% low {_report.onePercentLowFps:0.0}, p99 {_report.p99FrameMs:0.0} ms. {_report.failure}");

            // Captura depois da medição (não afeta os números); a gravação ocorre no fim do frame.
            if (!string.IsNullOrWhiteSpace(_screenshotPath))
            {
                try
                {
                    string dir = Path.GetDirectoryName(Path.GetFullPath(_screenshotPath));
                    if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                    ScreenCapture.CaptureScreenshot(_screenshotPath);
                    StartCoroutine(QuitAfterFrames(5));
                    return;
                }
                catch (Exception ex)
                {
                    Debug.LogError($"[StressTest] Falha na captura de tela: {ex.Message}");
                }
            }
            Quit();
        }

        private System.Collections.IEnumerator QuitAfterFrames(int frames)
        {
            for (int i = 0; i < frames; i++) yield return null;
            Quit();
        }

        private void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(_report.passed ? 0 : 1);
#endif
        }
    }
}
