using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Expediente, energia e progresso das tarefas. Quem está sem tarefa pega a aberta de maior
    /// prioridade (empate: a mais antiga). Contratados recentes rendem menos durante a integração.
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
            // Entregas de freelancer: conferidas de hora em hora (não precisam de precisão de minuto).
            if (context.Now.TotalMinutes % 60 == 0) DeliverOutsourced(context.Now);

            bool working = IsWorkingTime(context.Now);
            foreach (var employee in _state.Employees)
            {
                if (working) Work(employee, context.Now);
                else employee.Energy = Math.Min(100.0, employee.Energy + _config.EnergyRecoveryPerRestMinute);
            }
        }

        private void Work(EmployeeState employee, GameTime now)
        {
            bool founderSelling = employee.IsFounder && _state.FounderFocus == FounderFocus.Sales;
            if (founderSelling)
            {
                // Vendendo: não pega tarefa, mas o dia cansa igual.
                employee.Energy = Math.Max(0.0, employee.Energy - _config.EnergyDrainPerWorkMinute);
                return;
            }

            var task = ResolveTask(employee);
            if (task == null) return; // ocioso: nada no backlog

            double energyFactor = _config.MinEnergyProductivity + (1.0 - _config.MinEnergyProductivity) * (employee.Energy / 100.0);
            double points = _config.PointsPerMinuteAtFullSkill * (employee.Skill / 100.0) * energyFactor
                * OnboardingFactor(_config, employee, now) * ShiftFactor(_config, employee);
            if (employee.IsFounder && _state.FounderFocus == FounderFocus.Support && task.Kind == TaskKind.Support)
                points *= _config.FounderSupportMultiplier;
            if (Operations.BenefitsFromDeliverySpeed(task.Kind) && _state.CompletedProjects.Count > 0)
            {
                double speed = Operations.Effects(_config, _state).DeliverySpeed;
                if (speed > 1.0)
                {
                    Operations.Record(_state, points: points * (speed - 1.0));
                    points *= speed;
                }
            }
            task.Progress += points;
            employee.Energy = Math.Max(0.0, employee.Energy - _config.EnergyDrainPerWorkMinute);

            if (task.Progress >= task.EffortPoints) Complete(task, employee, now);
        }

        /// <summary>Fração do expediente: estagiário trabalha meio período.</summary>
        public static double ShiftFactor(SimulationConfig config, EmployeeState employee) =>
            employee.IsIntern ? config.InternWorkFactor : 1.0;

        private void DeliverOutsourced(GameTime now)
        {
            // Iteração por índice: Complete não altera a lista de tarefas.
            for (int i = 0; i < _state.Tasks.Count; i++)
            {
                var task = _state.Tasks[i];
                if (task.Status == TaskStatus.Done || task.OutsourcedUntilMinutes == 0 || task.OutsourcedUntilMinutes > now.TotalMinutes) continue;
                Complete(task, null, now);
            }
        }

        /// <summary>Fração da produtividade plena durante a integração. O fundador não passa por integração.</summary>
        public static double OnboardingFactor(SimulationConfig config, EmployeeState employee, GameTime now)
        {
            if (employee.IsFounder || config.OnboardingDays == 0) return 1.0;
            double days = (now.TotalMinutes - employee.HiredAtMinutes) / (double)GameTime.MinutesPerDay;
            if (days >= config.OnboardingDays) return 1.0;
            if (days <= 0) return config.OnboardingStartProductivity;
            return config.OnboardingStartProductivity + (1.0 - config.OnboardingStartProductivity) * days / config.OnboardingDays;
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
            // No foco Suporte, o fundador pega chamados antes de qualquer outra coisa.
            bool supportFirst = employee.IsFounder && _state.FounderFocus == FounderFocus.Support;
            TaskState best = null;
            foreach (var task in _state.Tasks)
            {
                if (task.Status == TaskStatus.Done || task.OutsourcedUntilMinutes != 0) continue;
                if (task.AssigneeId != 0 && task.AssigneeId != employee.Id) continue;
                if (best == null || Ranks(task, best, supportFirst)) best = task;
            }
            if (best == null) return null;

            best.AssigneeId = employee.Id;
            best.Status = TaskStatus.InProgress;
            employee.CurrentTaskId = best.Id;
            return best;
        }

        private static bool Ranks(TaskState candidate, TaskState best, bool supportFirst)
        {
            if (supportFirst)
            {
                bool c = candidate.Kind == TaskKind.Support, b = best.Kind == TaskKind.Support;
                if (c != b) return c;
            }
            return candidate.Priority > best.Priority;
        }

        /// <summary>Conclui a tarefa. <paramref name="employee"/> é null quando quem entregou foi um freelancer.</summary>
        private void Complete(TaskState task, EmployeeState employee, GameTime now)
        {
            task.Progress = task.EffortPoints;
            task.Status = TaskStatus.Done;
            task.CompletedAtMinutes = now.TotalMinutes;
            task.AssigneeId = 0;
            if (employee != null) employee.CurrentTaskId = 0;
            _bus.Publish(new TaskCompleted(now, task.Id, task.DefinitionId, employee?.Id ?? 0));

            var product = _state.Product;
            if (!string.IsNullOrEmpty(task.UnlocksFeature) && !product.Features.Contains(task.UnlocksFeature))
            {
                product.Features.Add(task.UnlocksFeature);
                product.Version++;
                _state.Reputation = Math.Min(100, _state.Reputation + _config.ReputationGainPerRelease
                    + Operations.Effects(_config, _state).ReputationPerRelease);
                _bus.Publish(new FeatureReleased(now, task.UnlocksFeature, product.Version));
            }

            var project = Operations.Find(_config, task.DefinitionId);
            if (project != null && Operations.Complete(_state, project.Id))
                _bus.Publish(new OperationProjectCompleted(now, project.Id));

            if (task.MakesProductMarketReady && !product.IsMarketReady)
            {
                product.IsMarketReady = true;
                _bus.Publish(new ProductBecameMarketReady(now));
            }

            if (task.Kind == TaskKind.Support && task.ClientId != 0
                && now.TotalMinutes - task.CreatedAtMinutes <= (long)_config.SupportSlaDays * GameTime.MinutesPerDay)
            {
                var client = _state.Clients.Find(c => c.Id == task.ClientId);
                if (client != null) client.Satisfaction = Math.Min(100.0, client.Satisfaction + _config.SatisfactionBonusPerTicketResolvedInSla);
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
