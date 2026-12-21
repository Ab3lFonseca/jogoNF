using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Expediente, energia e progresso das tarefas. Quem está sem tarefa pega a aberta de maior
    /// prioridade entre as que o papel dela aceita (empate: a mais antiga). Contratados recentes rendem menos
    /// durante a integração, e a moral ajusta o rendimento.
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
            double drain = _config.EnergyDrainPerWorkMinute * People.EnergyDrainFactor(_config, _state, employee);
            if (People.IsSelling(_state, employee))
            {
                // Vendendo: não pega tarefa, mas o dia cansa igual.
                employee.Energy = Math.Max(0.0, employee.Energy - drain);
                return;
            }

            var task = ResolveTask(employee);
            if (task == null) return; // ocioso: nada no backlog

            double energyFactor = _config.MinEnergyProductivity + (1.0 - _config.MinEnergyProductivity) * (employee.Energy / 100.0);
            double points = _config.PointsPerMinuteAtFullSkill * energyFactor
                * People.Effectiveness(_config, employee, now) * People.TaskRate(_config, employee, task);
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
            employee.Energy = Math.Max(0.0, employee.Energy - drain);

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

        /// <summary>
        /// Fração da produtividade plena durante a integração, que recomeça numa troca de papel. O fundador não passa por ela.
        /// </summary>
        public static double OnboardingFactor(SimulationConfig config, EmployeeState employee, GameTime now)
        {
            if (employee.IsFounder || config.OnboardingDays == 0) return 1.0;
            double days = (now.TotalMinutes - Math.Max(employee.HiredAtMinutes, employee.RoleSinceMinutes)) / (double)GameTime.MinutesPerDay;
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

            // Primeiro a preferência do papel (ou do foco do fundador), depois a maior prioridade;
            // empate pela ordem do backlog (mais antiga primeiro).
            TaskState best = null;
            int bestPreference = -1;
            foreach (var task in _state.Tasks)
            {
                if (task.Status == TaskStatus.Done || task.OutsourcedUntilMinutes != 0) continue;
                if (task.AssigneeId != 0 && task.AssigneeId != employee.Id) continue;
                int preference = People.TaskPreference(_config, _state, employee, task);
                if (preference < 0 || preference < bestPreference) continue;
                if (preference == bestPreference && task.Priority <= best.Priority) continue;
                best = task;
                bestPreference = preference;
            }
            if (best == null) return null;

            best.AssigneeId = employee.Id;
            best.Status = TaskStatus.InProgress;
            employee.CurrentTaskId = best.Id;
            return best;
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
