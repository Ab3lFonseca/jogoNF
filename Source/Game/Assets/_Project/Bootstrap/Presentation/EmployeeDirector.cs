using System.Collections.Generic;
using Game.Core;
using Game.Core.Kernel;
using Game.Core.State;
using UnityEngine;
using UnityEngine.AI;

namespace Game.Bootstrap.Presentation
{
    /// <summary>Índices dos estados do Animator gerado por PresentationSetup (idle, walk, sit, interact-right, emote-yes).</summary>
    public enum EmployeeAnimState
    {
        Idle = 0,
        Walk = 1,
        Sit = 2,
        Interact = 3,
        Celebrate = 4,
    }

    /// <summary>
    /// Mantém um avatar 3D por funcionário da simulação. A posição é cosmética: o núcleo decide quem
    /// trabalha em quê; aqui só se mostra isso de forma legível (pilar "leitura imediata").
    /// </summary>
    public sealed class EmployeeDirector : MonoBehaviour
    {
        private static readonly string[] FemaleModels = { "character-female-a", "character-female-b", "character-female-c", "character-female-d", "character-female-e", "character-female-f" };
        private static readonly string[] MaleModels = { "character-male-a", "character-male-b", "character-male-c", "character-male-d", "character-male-e", "character-male-f", "character-male-g" };

        private readonly Dictionary<int, EmployeeAvatar> _avatars = new Dictionary<int, EmployeeAvatar>();
        private readonly List<int> _scratch = new List<int>();
        private OfficeLayout _layout;
        private Simulation _sim;

        public void Bind(Simulation sim, OfficeLayout layout)
        {
            _sim = sim;
            _layout = layout;
            foreach (var a in _avatars.Values) if (a != null) Destroy(a.gameObject);
            _avatars.Clear();
        }

        /// <summary>Escritório reconstruído (mudança de nível): avatares recomeçam na porta.</summary>
        public void Relayout(OfficeLayout layout)
        {
            _layout = layout;
            foreach (var a in _avatars.Values) if (a != null) a.Respawn(layout);
        }

        public EmployeeAvatar Find(int employeeId) => _avatars.TryGetValue(employeeId, out var a) ? a : null;

        private void Update()
        {
            if (_sim == null || _layout == null) return;
            var state = _sim.State;
            var now = _sim.Now;
            bool workTime = !now.IsWeekend && now.Hour >= _sim.Config.WorkStartHour && now.Hour < _sim.Config.WorkEndHour;

            for (int i = 0; i < state.Employees.Count; i++)
            {
                var e = state.Employees[i];
                if (!_avatars.TryGetValue(e.Id, out var avatar) || avatar == null)
                {
                    avatar = Spawn(e);
                    _avatars[e.Id] = avatar;
                }
                var task = e.CurrentTaskId != 0 ? FindTask(state, e.CurrentTaskId) : null;
                int seat = i < _layout.Seats.Count ? i : -1;
                avatar.Drive(_layout, workTime, task, e.Energy, seat);
            }

            // Demitidos: saem pela porta e somem.
            _scratch.Clear();
            foreach (var kv in _avatars)
                if (!state.Employees.Exists(e => e.Id == kv.Key)) _scratch.Add(kv.Key);
            foreach (int id in _scratch)
            {
                if (_avatars[id] != null) _avatars[id].Leave(_layout);
                _avatars.Remove(id);
            }
        }

        private EmployeeAvatar Spawn(EmployeeState e)
        {
            string model = PickModel(e);
            var prefab = Resources.Load<GameObject>("Prefabs/Characters/" + model);
            if (prefab == null)
            {
                Debug.LogError($"[Employees] Prefab ausente: {model}");
                prefab = Resources.Load<GameObject>("Prefabs/Characters/character-male-a");
            }
            var go = Instantiate(prefab, transform);
            go.name = $"Employee_{e.Id}_{e.Name}";
            var avatar = go.AddComponent<EmployeeAvatar>();
            avatar.Init(e.Id, e.Name, _layout);
            return avatar;
        }

        /// <summary>Modelo estável por funcionário; nome terminado em "a" usa modelo feminino (heurística dos nomes gerados).</summary>
        private static string PickModel(EmployeeState e)
        {
            string first = (e.Name ?? string.Empty).Trim().Split(' ')[0];
            bool female = first.Length > 1 && char.ToLowerInvariant(first[first.Length - 1]) == 'a';
            var pool = female ? FemaleModels : MaleModels;
            int hash = e.IsFounder ? 0 : (e.Id * 7919) & 0x7fffffff;
            return pool[hash % pool.Length];
        }

        private static TaskState FindTask(GameState s, int id)
        {
            foreach (var t in s.Tasks) if (t.Id == id) return t;
            return null;
        }
    }

    /// <summary>Um funcionário em cena: NavMeshAgent para andar, Animator para a pose, marcador da tarefa sobre a cabeça.</summary>
    public sealed class EmployeeAvatar : MonoBehaviour
    {
        private enum Mode { Outside, Arriving, Working, Wandering, Coffee, Leaving, Fired }

        private static readonly int StateParam = Animator.StringToHash("State");

        public int EmployeeId { get; private set; }
        public string DisplayName { get; private set; }

        private NavMeshAgent _agent;
        private Animator _animator;
        private Transform _marker;
        private Renderer _markerRenderer;
        private Mode _mode = Mode.Outside;
        private Vector3 _target;
        private float _dwellUntil;
        private bool _seated;
        private int _seatIndex = -1;
        private EmployeeAnimState _anim = (EmployeeAnimState)(-1);
        private float _wanderSeed;

        public void Init(int employeeId, string displayName, OfficeLayout layout)
        {
            EmployeeId = employeeId;
            DisplayName = displayName;
            _animator = GetComponentInChildren<Animator>();
            _wanderSeed = (employeeId * 0.6180339f) % 1f;

            _agent = gameObject.AddComponent<NavMeshAgent>();
            _agent.agentTypeID = layout.AgentTypeId;
            _agent.radius = 0.22f;
            _agent.height = 1.5f;
            _agent.speed = 1.6f;
            _agent.angularSpeed = 540f;
            _agent.acceleration = 10f;
            _agent.stoppingDistance = 0.08f;
            _agent.autoBraking = true;
            _agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            _agent.avoidancePriority = 30 + (employeeId % 40);

            _marker = GameObject.CreatePrimitive(PrimitiveType.Cube).transform;
            Destroy(_marker.GetComponent<Collider>());
            _marker.SetParent(transform, false);
            _marker.localPosition = new Vector3(0f, 1.55f, 0f);
            _marker.localRotation = Quaternion.Euler(45f, 0f, 45f);
            _marker.localScale = Vector3.one * 0.14f;
            _markerRenderer = _marker.GetComponent<Renderer>();
            _markerRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Colisor para seleção por clique (camada padrão, gatilho: não interfere na navegação).
            var col = gameObject.AddComponent<CapsuleCollider>();
            col.isTrigger = true;
            col.center = new Vector3(0f, 0.65f, 0f);
            col.height = 1.3f;
            col.radius = 0.35f;

            Respawn(layout);
        }

        public void Respawn(OfficeLayout layout)
        {
            _seated = false;
            _mode = Mode.Outside;
            Warp(layout.Outside);
            SetVisible(false);
        }

        public void Leave(OfficeLayout layout)
        {
            _mode = Mode.Fired;
            Stand();
            SetVisible(true);
            GoTo(layout.Outside);
            _marker.gameObject.SetActive(false);
            Destroy(gameObject, 12f);
        }

        private void Update()
        {
            if (_marker != null && _marker.gameObject.activeSelf)
                _marker.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
            if (_mode == Mode.Fired && Arrived()) Destroy(gameObject);
        }

        public void Drive(OfficeLayout layout, bool workTime, TaskState task, double energy, int seatIndex)
        {
            if (_mode == Mode.Fired) return;
            _seatIndex = seatIndex;
            UpdateMarker(task, workTime);

            if (!workTime)
            {
                if (_mode == Mode.Outside) return;
                if (_mode != Mode.Leaving) { Stand(); _mode = Mode.Leaving; GoTo(layout.Outside); }
                if (Arrived()) { _mode = Mode.Outside; SetVisible(false); }
                else SetAnim(EmployeeAnimState.Walk);
                return;
            }

            if (_mode == Mode.Outside || _mode == Mode.Leaving)
            {
                SetVisible(true);
                if (_mode == Mode.Outside) Warp(layout.Outside);
                _mode = Mode.Arriving;
                GoTo(layout.Door);
            }

            if (_mode == Mode.Arriving)
            {
                if (!Arrived()) { SetAnim(EmployeeAnimState.Walk); return; }
                _mode = Mode.Wandering;
                _dwellUntil = 0f;
            }

            bool tired = energy < 25.0;
            if (task != null && !tired && seatIndex >= 0) WorkAtSeat(layout.Seats[seatIndex]);
            else if (tired && layout.CoffeePoints.Count > 0) CoffeeBreak(layout);
            else Wander(layout);
        }

        private void WorkAtSeat(Seat seat)
        {
            if (_seated) { SetAnim(EmployeeAnimState.Sit); return; }
            if (_mode != Mode.Working) { _mode = Mode.Working; GoTo(seat.StandPoint); }
            if (!Arrived()) { SetAnim(EmployeeAnimState.Walk); return; }
            Sit(seat);
        }

        private void CoffeeBreak(OfficeLayout layout)
        {
            if (_mode != Mode.Coffee)
            {
                Stand();
                _mode = Mode.Coffee;
                GoTo(layout.CoffeePoints[EmployeeId % layout.CoffeePoints.Count]);
                _dwellUntil = 0f;
            }
            if (!Arrived()) { SetAnim(EmployeeAnimState.Walk); return; }
            FaceTowards(transform.position + Vector3.forward);
            SetAnim(EmployeeAnimState.Interact);
        }

        private void Wander(OfficeLayout layout)
        {
            if (_mode != Mode.Wandering)
            {
                Stand();
                _mode = Mode.Wandering;
                _dwellUntil = 0f;
            }
            if (Time.time >= _dwellUntil && Arrived())
            {
                var pool = layout.LoungePoints.Count > 0 ? layout.LoungePoints : layout.CoffeePoints;
                if (pool.Count == 0) return;
                int pick = Mathf.Abs((int)((Time.time * 0.37f + _wanderSeed) * 1000f)) % pool.Count;
                GoTo(pool[pick]);
                _dwellUntil = Time.time + 4f + 6f * _wanderSeed;
            }
            SetAnim(Arrived() ? EmployeeAnimState.Idle : EmployeeAnimState.Walk);
        }

        private void Sit(Seat seat)
        {
            _seated = true;
            _agent.enabled = false;
            transform.SetPositionAndRotation(seat.SitPoint, seat.Facing);
            SetAnim(EmployeeAnimState.Sit);
        }

        private void Stand()
        {
            if (!_seated) return;
            _seated = false;
            var stand = _seatIndex >= 0 ? transform.position + transform.rotation * new Vector3(0f, 0f, -0.6f) : transform.position;
            stand.y = 0f;
            transform.position = stand;
            _agent.enabled = true;
            _agent.Warp(stand);
        }

        private void GoTo(Vector3 target)
        {
            _target = target;
            if (!_agent.enabled) _agent.enabled = true;
            if (_agent.isOnNavMesh) _agent.SetDestination(target);
        }

        private void Warp(Vector3 position)
        {
            if (!_agent.enabled) _agent.enabled = true;
            if (NavMesh.SamplePosition(position, out var hit, 2f, new NavMeshQueryFilter { agentTypeID = _agent.agentTypeID, areaMask = NavMesh.AllAreas }))
                _agent.Warp(hit.position);
            else
                transform.position = position;
            _target = transform.position;
        }

        private bool Arrived()
        {
            if (!_agent.enabled || !_agent.isOnNavMesh) return true;
            if (_agent.pathPending) return false;
            return _agent.remainingDistance <= _agent.stoppingDistance + 0.05f;
        }

        private void FaceTowards(Vector3 point)
        {
            var dir = point - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.001f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 6f);
        }

        private void SetAnim(EmployeeAnimState state)
        {
            if (_anim == state || _animator == null) return;
            _anim = state;
            _animator.SetInteger(StateParam, (int)state);
        }

        private void SetVisible(bool visible)
        {
            foreach (var r in GetComponentsInChildren<Renderer>(true)) r.enabled = visible;
        }

        private void UpdateMarker(TaskState task, bool workTime)
        {
            bool show = workTime && task != null && _mode != Mode.Outside;
            if (_marker.gameObject.activeSelf != show) _marker.gameObject.SetActive(show);
            if (!show) return;
            _markerRenderer.sharedMaterial = MarkerMaterial(task.Kind);
        }

        public static Color KindColor(TaskKind kind)
        {
            switch (kind)
            {
                case TaskKind.Bug: return new Color(0.90f, 0.25f, 0.22f);
                case TaskKind.Regulatory: return new Color(0.98f, 0.76f, 0.15f);
                case TaskKind.Support: return new Color(0.25f, 0.75f, 0.45f);
                default: return new Color(0.25f, 0.55f, 0.95f);
            }
        }

        private static Material MarkerMaterial(TaskKind kind) => Palette.Tint("Proto_Agent", KindColor(kind), emission: 1.2f);
    }
}
