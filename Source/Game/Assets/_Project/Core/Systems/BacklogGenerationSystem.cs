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
        public const string TicketId = "suporte.chamado";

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

            var ops = Operations.Effects(_config, _state);
            double rawBugChance = Math.Min(_config.BugMaxDailyChance,
                _config.BugBaseDailyChance + _config.BugChancePerClient * _state.Clients.Count);
            double bugChance = rawBugChance * ops.BugFactor;
            if (ops.BugFactor < 1.0)
            {
                double avoided = rawBugChance - bugChance;
                Operations.Record(_state, bugs: avoided, points: avoided * Operations.AverageBugEffort(_config));
            }
            if (_rng.Chance(bugChance))
                Backlog.Add(_state, _bus, context.Now, BugId, TaskKind.Bug, _rng.NextInt(_config.BugMinEffort, _config.BugMaxEffort + 1));

            OpenTickets(context.Now, ops.TicketFactor);
            if (context.Now.IsStartOfMonth) TryClientRequest(context.Now);
            Backlog.PruneCompleted(_state, context.Now, (long)_config.CompletedTaskRetentionDays * GameTime.MinutesPerDay);
        }

        /// <summary>
        /// Cada cliente pode abrir um chamado por dia, conforme segmento e plano; rejeições de NT vencida multiplicam os chamados.
        /// Base de conhecimento e portal reduzem a chance (o cliente resolve sozinho).
        /// </summary>
        private void OpenTickets(GameTime now, double ticketFactor)
        {
            double extra = RegulatorySystem.IsNonCompliant(_state) ? _config.TicketExtraChanceWhileNonCompliant : 0.0;
            double avoided = 0;
            int opened = 0;
            // Iteração por índice sobre uma contagem fixa: Backlog.Add não altera a lista de clientes.
            int count = _state.Clients.Count;
            for (int i = 0; i < count; i++)
            {
                var client = _state.Clients[i];
                double raw = Math.Min(1.0, _config.TicketDailyChancePerClient * Commercial.TicketFactor(_config, client) + extra);
                double chance = raw * ticketFactor;
                avoided += raw - chance;
                if (opened >= _config.TicketMaxPerDay || !_rng.Chance(chance)) continue;
                Backlog.Add(_state, _bus, now, TicketId, TaskKind.Support,
                    _rng.NextInt(_config.TicketMinEffort, _config.TicketMaxEffort + 1), clientId: client.Id);
                opened++;
            }
            if (avoided > 0) Operations.Record(_state, tickets: avoided, points: avoided * Operations.AverageTicketEffort(_config));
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
                // Tarefas concluídas são podadas depois de um tempo: a feature lançada também conta.
                bool exists = !string.IsNullOrEmpty(def.UnlocksFeature) && _state.Product.Features.Contains(def.UnlocksFeature);
                for (int i = 0; !exists && i < _state.Tasks.Count; i++)
                    if (_state.Tasks[i].DefinitionId == def.Id) exists = true;
                if (!exists) return def;
            }
            return null;
        }
    }
}
