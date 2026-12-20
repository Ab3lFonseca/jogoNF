using System;
using Game.Core.Config;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Backlog contínuo depois do lançamento. Todo dia pode surgir um bug, com chance proporcional
    /// à carteira de clientes. Todo mês, com carteira mínima, pode surgir um pedido de cliente: features
    /// reais da NF-e primeiro, depois melhorias genéricas.
    /// </summary>
    public sealed class BacklogGenerationSystem : ISimulationSystem
    {
        public const string GenericRequestId = "cliente.melhoria";
        public const string BugId = "bug.producao";

        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;
        private readonly DeterministicRandom _rng;

        public BacklogGenerationSystem(GameState state, SimulationConfig config, EventBus bus, DeterministicRandom rng)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        }

        public void Tick(in TickContext context)
        {
            if (!_state.Product.IsMarketReady || !context.Now.IsStartOfDay) return;

            double bugChance = Math.Min(_config.BugMaxDailyChance,
                _config.BugBaseDailyChance + _config.BugChancePerClient * _state.Clients.Count);
            if (_rng.Chance(bugChance))
                Backlog.Add(_state, _bus, context.Now, BugId, TaskKind.Bug, _rng.NextInt(_config.BugMinEffort, _config.BugMaxEffort + 1));

            if (context.Now.IsStartOfMonth) TryClientRequest(context.Now);
        }

        private void TryClientRequest(GameTime now)
        {
            if (_state.Clients.Count < _config.ClientRequestMinClients) return;
            if (CountOpenClientRequests() >= _config.ClientRequestMaxOpen) return;
            if (!_rng.Chance(_config.ClientRequestMonthlyChance)) return;

            var next = NextUnrequestedFeature();
            if (next != null)
                Backlog.Add(_state, _bus, now, next.Id, next.Kind, next.EffortPoints, next.UnlocksFeature, isClientRequest: true);
            else
                Backlog.Add(_state, _bus, now, GenericRequestId, TaskKind.Feature,
                    _rng.NextInt(_config.GenericRequestMinEffort, _config.GenericRequestMaxEffort + 1), isClientRequest: true);
        }

        private int CountOpenClientRequests()
        {
            int n = 0;
            foreach (var t in _state.Tasks)
                if (t.IsClientRequest && t.Status != TaskStatus.Done) n++;
            return n;
        }

        /// <summary>Primeiro item do catálogo que ainda não virou tarefa (ordem do catálogo = ordem de demanda).</summary>
        private TaskDefinition NextUnrequestedFeature()
        {
            foreach (var def in _config.ClientRequestPool)
            {
                bool exists = false;
                foreach (var t in _state.Tasks)
                {
                    if (t.DefinitionId == def.Id) { exists = true; break; }
                }
                if (!exists) return def;
            }
            return null;
        }
    }
}
