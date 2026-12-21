using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Infraestrutura de emissão. Uma vez por dia, se a carteira passa da capacidade do nível atual,
    /// há chance de incidente: a satisfação de todos cai e um incidente entra no backlog como bug.
    /// O custo mensal do nível entra no fechamento (<see cref="FinanceSystem"/>).
    /// </summary>
    public sealed class InfrastructureSystem : ISimulationSystem
    {
        public const string IncidentId = "infra.incidente";

        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;
        private readonly DeterministicRandom _rng;

        public InfrastructureSystem(GameState state, SimulationConfig config, EventBus bus, DeterministicRandom rng)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        }

        public static InfraLevelDefinition Level(SimulationConfig config, GameState state) =>
            config.InfraLevels[Math.Max(0, Math.Min(config.InfraLevels.Count - 1, state.InfraLevel))];

        /// <summary>Clientes que a infraestrutura aguenta: o nível contratado mais o ganho de quem é DevOps.</summary>
        public static int ClientCapacity(SimulationConfig config, GameState state) =>
            (int)Math.Floor(Level(config, state).ClientCapacity * (1.0 + People.InfraCapacityBonus(config, state)));

        /// <summary>Chance diária de incidente com a carteira atual, já com o monitoramento (0 dentro da capacidade).</summary>
        public static double IncidentChance(SimulationConfig config, GameState state) =>
            RawIncidentChance(config, state) * Operations.Effects(config, state).IncidentChanceFactor;

        /// <summary>Chance diária de incidente sem os projetos de operação.</summary>
        public static double RawIncidentChance(SimulationConfig config, GameState state)
        {
            int capacity = ClientCapacity(config, state);
            int clients = state.Clients.Count;
            if (clients <= capacity) return 0.0;
            double overload = (clients - capacity) / (double)capacity;
            return Math.Min(config.InfraIncidentMaxChance, config.InfraIncidentBaseChance + config.InfraIncidentChancePerOverload * overload);
        }

        public void Tick(in TickContext context)
        {
            if (!context.Now.IsStartOfDay || !_state.Product.IsMarketReady) return;
            double raw = RawIncidentChance(_config, _state);
            if (raw <= 0) return;
            var ops = Operations.Effects(_config, _state);
            double chance = raw * ops.IncidentChanceFactor;
            if (ops.IncidentChanceFactor < 1.0)
            {
                double avoided = raw - chance;
                Operations.Record(_state, incidents: avoided, points: avoided * Operations.AverageIncidentEffort(_config));
            }
            if (!_rng.Chance(chance)) return;

            double penalty = _config.InfraIncidentSatisfactionPenalty * ops.IncidentPenaltyFactor;
            foreach (var client in _state.Clients)
                client.Satisfaction = Math.Max(0.0, client.Satisfaction - penalty);
            var task = Backlog.Add(_state, _bus, context.Now, IncidentId, TaskKind.Bug,
                _rng.NextInt(_config.InfraIncidentMinEffort, _config.InfraIncidentMaxEffort + 1));
            _bus.Publish(new InfraIncident(context.Now, task.Id, _state.Clients.Count, ClientCapacity(_config, _state)));
        }
    }
}
