using System;
using System.Collections.Generic;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;
using Game.Core.Systems;

namespace Game.Core
{
    /// <summary>
    /// Raiz da simulação: dona do estado, do relógio, do RNG e da ordem dos sistemas.
    /// A apresentação chama <see cref="Advance"/> (a velocidade do jogo decide quantos minutos
    /// por frame), envia comandos por <see cref="Execute"/> e assina <see cref="Events"/>.
    /// </summary>
    public sealed class Simulation
    {
        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly DeterministicRandom _rng;
        private readonly List<ISimulationSystem> _systems;
        private readonly ISimulationLogger _logger;

        public EventBus Events { get; }
        public GameTime Now => new GameTime(_state.NowMinutes);
        public bool IsGameOver => _state.IsBankrupt;

        public Simulation(GameState state, SimulationConfig config, ISimulationLogger logger = null)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _config.Validate();
            _logger = logger ?? NullSimulationLogger.Instance;

            _rng = new DeterministicRandom(1);
            _rng.State = state.RngState != 0 ? state.RngState : throw new ArgumentException("GameState.RngState não inicializado.", nameof(state));

            Events = new EventBus(_logger);

            // A ordem é parte do contrato (e do determinismo):
            // trabalho → fisco → geração de backlog → aquisição → recrutamento → satisfação/churn → financeiro.
            // O churn roda antes do fechamento para que quem cancela não pague o mês.
            _systems = new List<ISimulationSystem>
            {
                new WorkSystem(_state, _config, Events),
                new RegulatorySystem(_state, _config, Events, _rng, _logger),
                new BacklogGenerationSystem(_state, _config, Events, _rng),
                new ClientSystem(_state, _config, Events, _rng),
                new RecruitmentSystem(_state, _config, Events, _rng),
                new CustomerSuccessSystem(_state, _config, Events, _rng, _logger),
                new FinanceSystem(_state, _config, Events, _logger),
            };
        }

        /// <summary>
        /// Avança a simulação minuto a minuto. Para antes do fim se houver falência.
        /// </summary>
        /// <returns>Minutos efetivamente simulados.</returns>
        public long Advance(long minutes)
        {
            if (minutes < 0) throw new ArgumentOutOfRangeException(nameof(minutes));
            long simulated = 0;
            for (; simulated < minutes && !_state.IsBankrupt; simulated++)
            {
                _state.NowMinutes++;
                var context = new TickContext(new GameTime(_state.NowMinutes));
                foreach (var system in _systems) system.Tick(in context);
                _state.RngState = _rng.State;
                Events.Flush();
            }
            return simulated;
        }

        public long AdvanceDays(int days) => Advance((long)days * GameTime.MinutesPerDay);

        /// <summary>Atribui uma tarefa a um funcionário, tirando-a de quem a fazia.</summary>
        public CommandResult Execute(AssignTaskCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (_state.IsBankrupt) return CommandResult.Fail("game.over");

            var task = _state.Tasks.Find(t => t.Id == command.TaskId);
            if (task == null) return CommandResult.Fail("task.not_found", $"Tarefa {command.TaskId}");
            if (task.Status == TaskStatus.Done) return CommandResult.Fail("task.already_done");

            var employee = _state.Employees.Find(e => e.Id == command.EmployeeId);
            if (employee == null) return CommandResult.Fail("employee.not_found", $"Funcionário {command.EmployeeId}");

            if (task.AssigneeId != 0 && task.AssigneeId != employee.Id)
            {
                var previous = _state.Employees.Find(e => e.Id == task.AssigneeId);
                if (previous != null) previous.CurrentTaskId = 0;
            }

            task.AssigneeId = employee.Id;
            task.Status = TaskStatus.InProgress;
            employee.CurrentTaskId = task.Id;
            return CommandResult.Ok();
        }

        /// <summary>Muda a prioridade de uma tarefa aberta. Não interrompe quem já está nela.</summary>
        public CommandResult Execute(SetTaskPriorityCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (_state.IsBankrupt) return CommandResult.Fail("game.over");
            if (command.Priority < SetTaskPriorityCommand.MinPriority || command.Priority > SetTaskPriorityCommand.MaxPriority)
                return CommandResult.Fail("task.invalid_priority", $"Prioridade {command.Priority}");

            var task = _state.Tasks.Find(t => t.Id == command.TaskId);
            if (task == null) return CommandResult.Fail("task.not_found", $"Tarefa {command.TaskId}");
            if (task.Status == TaskStatus.Done) return CommandResult.Fail("task.already_done");

            task.Priority = command.Priority;
            return CommandResult.Ok();
        }

        /// <summary>Contrata um candidato da leva atual. Paga o processo seletivo na hora.</summary>
        public CommandResult Execute(HireCandidateCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (_state.IsBankrupt) return CommandResult.Fail("game.over");

            var candidate = _state.Candidates.Find(c => c.Id == command.CandidateId);
            if (candidate == null) return CommandResult.Fail("candidate.not_found", $"Candidato {command.CandidateId}");
            if (_state.Employees.Count >= OfficeCapacity) return CommandResult.Fail("office.full", $"Capacidade {OfficeCapacity}");
            if (_state.CashCents < _config.RecruitmentCostCents) return CommandResult.Fail("cash.insufficient");

            _state.CashCents -= _config.RecruitmentCostCents;
            _state.Candidates.Remove(candidate);
            var employee = new EmployeeState
            {
                Id = _state.AllocateId(),
                Name = candidate.Name,
                Skill = candidate.Skill,
                Energy = 100,
                MonthlySalaryCents = candidate.MonthlySalaryCents,
                HiredAtMinutes = _state.NowMinutes,
            };
            _state.Employees.Add(employee);
            PublishNow(new EmployeeHired(Now, employee.Id, employee.Name, employee.Skill, new Money(employee.MonthlySalaryCents)));
            _logger.Info($"[RH] Contratado(a) {employee.Name}, habilidade {employee.Skill}, salário {new Money(employee.MonthlySalaryCents)}.");
            return CommandResult.Ok();
        }

        /// <summary>Demite um funcionário (nunca o fundador). A rescisão sai do caixa na hora.</summary>
        public CommandResult Execute(FireEmployeeCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (_state.IsBankrupt) return CommandResult.Fail("game.over");

            var employee = _state.Employees.Find(e => e.Id == command.EmployeeId);
            if (employee == null) return CommandResult.Fail("employee.not_found", $"Funcionário {command.EmployeeId}");
            if (employee.IsFounder) return CommandResult.Fail("employee.is_founder");

            foreach (var task in _state.Tasks)
            {
                if (task.AssigneeId != employee.Id) continue;
                task.AssigneeId = 0;
                if (task.Status == TaskStatus.InProgress) task.Status = TaskStatus.Open;
            }

            var severance = new Money(FinanceSystem.RoundCents(employee.MonthlySalaryCents * _config.SeveranceSalaries));
            _state.CashCents -= severance.Cents;
            _state.Employees.Remove(employee);
            PublishNow(new EmployeeFired(Now, employee.Id, employee.Name, severance));
            _logger.Info($"[RH] Demitido(a) {employee.Name}, rescisão {severance}.");
            return CommandResult.Ok();
        }

        /// <summary>Muda para o próximo nível de escritório (mais capacidade, aluguel maior).</summary>
        public CommandResult Execute(UpgradeOfficeCommand command)
        {
            if (command == null) throw new ArgumentNullException(nameof(command));
            if (_state.IsBankrupt) return CommandResult.Fail("game.over");
            int next = _state.OfficeTier + 1;
            if (next >= _config.OfficeTiers.Count) return CommandResult.Fail("office.max_tier");
            var tier = _config.OfficeTiers[next];
            if (_state.CashCents < tier.UpgradeCostCents) return CommandResult.Fail("cash.insufficient");

            _state.CashCents -= tier.UpgradeCostCents;
            _state.OfficeTier = next;
            PublishNow(new OfficeUpgraded(Now, next, tier.Id, new Money(tier.UpgradeCostCents)));
            _logger.Info($"[Escritório] Mudança para {tier.Id} (capacidade {tier.Capacity}).");
            return CommandResult.Ok();
        }

        public int OfficeCapacity => _config.OfficeTiers[Math.Max(0, Math.Min(_config.OfficeTiers.Count - 1, _state.OfficeTier))].Capacity;

        public SimulationConfig Config => _config;

        /// <summary>Comandos rodam fora do tick: o evento é entregue imediatamente.</summary>
        private void PublishNow(IDomainEvent e)
        {
            Events.Publish(e);
            Events.Flush();
        }

        /// <summary>Estado atual, para salvar. Não modificar a instância retornada fora do núcleo.</summary>
        public GameState State => _state;
    }

    public sealed class HireCandidateCommand
    {
        public int CandidateId { get; }
        public HireCandidateCommand(int candidateId) => CandidateId = candidateId;
    }

    public sealed class FireEmployeeCommand
    {
        public int EmployeeId { get; }
        public FireEmployeeCommand(int employeeId) => EmployeeId = employeeId;
    }

    public sealed class UpgradeOfficeCommand { }

    public sealed class SetTaskPriorityCommand
    {
        public const int MinPriority = 0;
        public const int MaxPriority = 5;

        public int TaskId { get; }
        public int Priority { get; }

        public SetTaskPriorityCommand(int taskId, int priority)
        {
            TaskId = taskId;
            Priority = priority;
        }
    }

    public sealed class AssignTaskCommand
    {
        public int TaskId { get; }
        public int EmployeeId { get; }

        public AssignTaskCommand(int taskId, int employeeId)
        {
            TaskId = taskId;
            EmployeeId = employeeId;
        }
    }
}
