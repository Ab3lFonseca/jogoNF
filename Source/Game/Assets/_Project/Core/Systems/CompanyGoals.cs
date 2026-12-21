using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>Metas por fase da empresa. A fase é o nível de escritório; nada fica bloqueado por elas.</summary>
    public static class CompanyGoals
    {
        /// <summary>Valor atual da métrica, na mesma unidade do alvo.</summary>
        public static double Current(SimulationConfig config, GameState state, GoalMetric metric)
        {
            switch (metric)
            {
                case GoalMetric.ProductLaunched: return state.Product.IsMarketReady ? 1 : 0;
                case GoalMetric.Clients: return state.Clients.Count;
                case GoalMetric.MonthlyRevenueCents: return Investors.MonthlyRevenueCents(state);
                case GoalMetric.AverageSatisfaction: return Investors.AverageSatisfaction(state);
                case GoalMetric.AverageMorale: return People.AverageMorale(state) ?? 0;
                case GoalMetric.NotesDeliveredOnTime:
                    int onTime = 0;
                    foreach (var n in state.TechnicalNotes) if (n.Status == TechnicalNoteStatus.Delivered) onTime++;
                    return onTime;
                case GoalMetric.ProductLines:
                    int lines = 0;
                    foreach (var l in config.ProductLines) if (ProductLines.IsLaunched(state, l.Id)) lines++;
                    return lines;
                case GoalMetric.OperationProjects: return state.CompletedProjects.Count;
                default: throw new ArgumentOutOfRangeException(nameof(metric), metric, null);
            }
        }

        public static bool IsDone(GameState state, GoalDefinition goal) => state.CompletedGoals.Contains(goal.Id);

        public static bool IsStageDone(GameState state, StageDefinition stage)
        {
            foreach (var g in stage.Goals) if (!IsDone(state, g)) return false;
            return true;
        }
    }

    /// <summary>Confere as metas no início de cada dia e dá reputação por meta e por fase completa.</summary>
    public sealed class CompanyGoalSystem : ISimulationSystem
    {
        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;

        public CompanyGoalSystem(GameState state, SimulationConfig config, EventBus bus)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        }

        public void Tick(in TickContext context)
        {
            if (!context.Now.IsStartOfDay || _state.IsBankrupt || _state.IsFounderOusted) return;
            for (int i = 0; i < _config.Stages.Count && i <= _state.OfficeTier; i++)
            {
                var stage = _config.Stages[i];
                bool completedNow = false;
                foreach (var goal in stage.Goals)
                {
                    if (CompanyGoals.IsDone(_state, goal) || CompanyGoals.Current(_config, _state, goal.Metric) < goal.Target) continue;
                    _state.CompletedGoals.Add(goal.Id);
                    completedNow = true;
                    Reward(_config.ReputationPerGoal);
                    _bus.Publish(new CompanyGoalCompleted(context.Now, goal.Id, _config.ReputationPerGoal));
                }
                if (!completedNow || !CompanyGoals.IsStageDone(_state, stage)) continue;
                Reward(_config.ReputationPerStage);
                _bus.Publish(new CompanyStageCompleted(context.Now, stage.Id, _config.ReputationPerStage));
            }
        }

        private void Reward(int reputation) => _state.Reputation = Math.Min(100, _state.Reputation + reputation);
    }
}
