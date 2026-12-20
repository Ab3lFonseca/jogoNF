using System;
using System.Collections.Generic;
using Game.Core.Config;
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
            // trabalho → fisco → geração de backlog → aquisição → satisfação/churn → financeiro.
            // O churn roda antes do fechamento para que quem cancela não pague o mês.
            _systems = new List<ISimulationSystem>
            {
                new WorkSystem(_state, _config, Events),
                new RegulatorySystem(_state, _config, Events, _rng, _logger),
                new BacklogGenerationSystem(_state, _config, Events, _rng),
                new ClientSystem(_state, _config, Events, _rng),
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

        /// <summary>Estado atual, para salvar. Não modificar a instância retornada fora do núcleo.</summary>
        public GameState State => _state;
    }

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
