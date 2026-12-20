using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Expediente, energia e progresso das tarefas de desenvolvimento. Quem está sem tarefa
    /// pega a próxima aberta, na ordem do backlog. A priorização pelo jogador e pelo gerente
    /// de projetos entra na Fase 1.
    /// </summary>
    public sealed class WorkSystem : ISimulationSystem
    {
        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;

        public WorkSystem(GameState state, SimulationConfig config, EventBus bus)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
        }

        public bool IsWorkingTime(GameTime now) =>
            !now.IsWeekend && now.Hour >= _config.WorkStartHour && now.Hour < _config.WorkEndHour;

        public void Tick(in TickContext context)
        {
            bool working = IsWorkingTime(context.Now);
            foreach (var employee in _state.Employees)
            {
                if (working) Work(employee, context.Now);
                else employee.Energy = Math.Min(100.0, employee.Energy + _config.EnergyRecoveryPerRestMinute);
            }
        }

        private void Work(EmployeeState employee, GameTime now)
        {
            var task = ResolveTask(employee);
            if (task == null) return; // ocioso: nada no backlog

            double energyFactor = _config.MinEnergyProductivity + (1.0 - _config.MinEnergyProductivity) * (employee.Energy / 100.0);
            double points = _config.PointsPerMinuteAtFullSkill * (employee.Skill / 100.0) * energyFactor;
            task.Progress += points;
            employee.Energy = Math.Max(0.0, employee.Energy - _config.EnergyDrainPerWorkMinute);

            if (task.Progress >= task.EffortPoints) Complete(task, employee, now);
        }

        private TaskState ResolveTask(EmployeeState employee)
        {
            if (employee.CurrentTaskId != 0)
            {
                var current = FindTask(employee.CurrentTaskId);
                if (current != null && current.Status != TaskStatus.Done) return current;
                employee.CurrentTaskId = 0;
            }

            // Maior prioridade primeiro; empate pela ordem do backlog (mais antiga primeiro).
            TaskState best = null;
            foreach (var task in _state.Tasks)
            {
                if (task.Status == TaskStatus.Done) continue;
                if (task.AssigneeId != 0 && task.AssigneeId != employee.Id) continue;
                if (best == null || task.Priority > best.Priority) best = task;
            }
            if (best == null) return null;

            best.AssigneeId = employee.Id;
            best.Status = TaskStatus.InProgress;
            employee.CurrentTaskId = best.Id;
            return best;
        }

        private void Complete(TaskState task, EmployeeState employee, GameTime now)
        {
            task.Progress = task.EffortPoints;
            task.Status = TaskStatus.Done;
            task.AssigneeId = 0;
            employee.CurrentTaskId = 0;
            _bus.Publish(new TaskCompleted(now, task.Id, task.DefinitionId, employee.Id));

            var product = _state.Product;
            if (!string.IsNullOrEmpty(task.UnlocksFeature) && !product.Features.Contains(task.UnlocksFeature))
            {
                product.Features.Add(task.UnlocksFeature);
                product.Version++;
                _state.Reputation = Math.Min(100, _state.Reputation + _config.ReputationGainPerRelease);
                _bus.Publish(new FeatureReleased(now, task.UnlocksFeature, product.Version));
            }

            if (task.MakesProductMarketReady && !product.IsMarketReady)
            {
                product.IsMarketReady = true;
                _bus.Publish(new ProductBecameMarketReady(now));
            }

            if (task.IsClientRequest)
            {
                foreach (var client in _state.Clients)
                    client.Satisfaction = Math.Min(100.0, client.Satisfaction + _config.SatisfactionBonusPerClientRequest);
            }
        }

        private TaskState FindTask(int id)
        {
            foreach (var t in _state.Tasks)
                if (t.Id == id) return t;
            return null;
        }
    }
}
