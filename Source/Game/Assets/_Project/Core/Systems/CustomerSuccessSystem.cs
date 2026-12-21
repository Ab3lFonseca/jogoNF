using System;
using System.Collections.Generic;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Satisfação e churn. Uma vez por dia, a satisfação de cada cliente recupera um pouco, cai por
    /// bug aberto e despenca enquanto houver Nota Técnica vencida (rejeições). No primeiro minuto do
    /// mês, antes do fechamento financeiro, cada cliente pode cancelar, com chance crescente abaixo do
    /// limiar de satisfação. Quem cancela não paga o mês fechado.
    /// </summary>
    public sealed class CustomerSuccessSystem : ISimulationSystem
    {
        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;
        private readonly DeterministicRandom _rng;
        private readonly ISimulationLogger _logger;

        public CustomerSuccessSystem(GameState state, SimulationConfig config, EventBus bus, DeterministicRandom rng, ISimulationLogger logger)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _logger = logger ?? NullSimulationLogger.Instance;
        }

        public static double ChurnChance(SimulationConfig config, double satisfaction)
        {
            double deficit = Math.Max(0.0, config.ChurnSatisfactionThreshold - satisfaction) / config.ChurnSatisfactionThreshold;
            return Math.Min(1.0, config.BaseMonthlyChurnChance + deficit * config.MaxExtraMonthlyChurnChance);
        }

        public void Tick(in TickContext context)
        {
            if (!context.Now.IsStartOfDay || _state.Clients.Count == 0) return;

            if (context.Now.IsStartOfMonth)
            {
                RollChurn(context.Now);
                WordOfMouth();
            }
            UpdateSatisfaction(context.Now);
        }

        private void UpdateSatisfaction(GameTime now)
        {
            var overdueByClient = CountOverdueTickets(now);
            int openBugs = Backlog.CountOpen(_state, TaskKind.Bug);
            double bugPenalty = Math.Min(_config.MaxSatisfactionPenaltyFromBugsPerDay, openBugs * _config.SatisfactionPenaltyPerOpenBugPerDay);
            double delta = _config.SatisfactionRecoveryPerDay + Operations.Effects(_config, _state).SatisfactionRecoveryBonus - bugPenalty;
            if (RegulatorySystem.IsNonCompliant(_state)) delta -= _config.SatisfactionPenaltyPerDayWhileNonCompliant;

            foreach (var client in _state.Clients)
            {
                double clientDelta = delta;
                if (overdueByClient.TryGetValue(client.Id, out int overdue))
                    clientDelta -= Math.Min(_config.MaxSatisfactionPenaltyFromTicketsPerDay, overdue * _config.SatisfactionPenaltyPerOverdueTicketPerDay)
                        * Commercial.Plan(_config, client.PlanId).SlaPenaltyFactor;
                client.Satisfaction = Math.Max(0.0, Math.Min(100.0, client.Satisfaction + clientDelta));
            }
        }

        /// <summary>Chamados abertos além do SLA, por cliente. O cliente sente o próprio atendimento, não o dos outros.</summary>
        private Dictionary<int, int> CountOverdueTickets(GameTime now)
        {
            _overdueScratch.Clear();
            long sla = (long)_config.SupportSlaDays * GameTime.MinutesPerDay;
            foreach (var t in _state.Tasks)
            {
                if (t.Kind != TaskKind.Support || t.Status == TaskStatus.Done || t.ClientId == 0) continue;
                if (now.TotalMinutes - t.CreatedAtMinutes <= sla) continue;
                _overdueScratch.TryGetValue(t.ClientId, out int n);
                _overdueScratch[t.ClientId] = n + 1;
            }
            return _overdueScratch;
        }

        private readonly Dictionary<int, int> _overdueScratch = new Dictionary<int, int>();

        /// <summary>Carteira satisfeita recomenda o produto: +1 de reputação por mês.</summary>
        private void WordOfMouth()
        {
            if (_state.Clients.Count == 0) return;
            double sum = 0;
            foreach (var c in _state.Clients) sum += c.Satisfaction;
            if (sum / _state.Clients.Count >= _config.ReputationRecoverySatisfaction)
                _state.Reputation = Math.Min(100, _state.Reputation + 1);
        }

        private void RollChurn(GameTime now)
        {
            int reputationLost = 0;
            for (int i = _state.Clients.Count - 1; i >= 0; i--)
            {
                var client = _state.Clients[i];
                // Cliente assinado neste mesmo minuto não tem como ter avaliado o serviço.
                if (client.SignedAtMinutes >= now.TotalMinutes) continue;
                if (!_rng.Chance(ChurnChance(_config, client.Satisfaction))) continue;

                _state.Clients.RemoveAt(i);
                _state.ChurnedClientsTotal++;
                int loss = Math.Min(_config.ReputationLossPerChurn, _config.MaxReputationLossFromChurnPerMonth - reputationLost);
                if (loss > 0)
                {
                    reputationLost += loss;
                    _state.Reputation = Math.Max(0, _state.Reputation - loss);
                }
                _bus.Publish(new ClientChurned(now, client.Id, client.Name, client.Satisfaction));
                _logger.Info($"[Clientes] {client.Name} cancelou (satisfação {client.Satisfaction:0}).");
            }
        }
    }
}
