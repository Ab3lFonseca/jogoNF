using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Mercado de trabalho simplificado: toda segunda-feira chega uma nova leva de candidatos, que
    /// some depois de <see cref="SimulationConfig.CandidateLifetimeDays"/>. O salário pedido acompanha a
    /// habilidade, com variação. A contratação em si é um comando (<see cref="HireCandidateCommand"/>).
    /// </summary>
    public sealed class RecruitmentSystem : ISimulationSystem
    {
        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;
        private readonly DeterministicRandom _rng;

        public RecruitmentSystem(GameState state, SimulationConfig config, EventBus bus, DeterministicRandom rng)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        }

        public void Tick(in TickContext context)
        {
            if (!context.Now.IsStartOfDay) return;
            long now = context.Now.TotalMinutes;
            _state.Candidates.RemoveAll(c => c.ExpiresAtMinutes <= now);
            EndInternContracts(context.Now);
            if (context.Now.IsStartOfMonth) GrowInterns();
            if (context.Now.DayOfWeek == DayOfWeek.Monday) Refresh(_state, _config, _rng, context.Now, _bus);
        }

        /// <summary>Contrato de estágio vencido: a pessoa sai (sem rescisão) e devolve a tarefa ao backlog.</summary>
        private void EndInternContracts(GameTime now)
        {
            for (int i = _state.Employees.Count - 1; i >= 0; i--)
            {
                var e = _state.Employees[i];
                if (!e.IsIntern || e.ContractEndsAtMinutes == 0 || e.ContractEndsAtMinutes > now.TotalMinutes) continue;
                Staff.ReleaseTasks(_state, e.Id);
                _state.Employees.RemoveAt(i);
                _bus.Publish(new InternContractEnded(now, e.Id, e.Name));
            }
        }

        /// <summary>Estagiário aprende com o tempo: ganha habilidade todo mês, até um teto.</summary>
        private void GrowInterns()
        {
            foreach (var e in _state.Employees)
                if (e.IsIntern && e.Skill < _config.InternMaxSkillFromGrowth)
                    e.Skill = Math.Min(_config.InternMaxSkillFromGrowth, e.Skill + _config.InternSkillGainPerMonth);
        }

        /// <summary>Gera a leva da semana (substitui a anterior). Também usado na criação da campanha.</summary>
        public static void Refresh(GameState state, SimulationConfig config, DeterministicRandom rng, GameTime now, EventBus bus = null)
        {
            state.Candidates.Clear();
            for (int i = 0; i < config.CandidatePoolSize; i++)
            {
                int skill = rng.NextInt(config.CandidateMinSkill, config.CandidateMaxSkill + 1);
                // Sempre há um desenvolvedor na leva: sem ele, o começo de jogo poderia travar.
                var role = i == 0 ? EmployeeRole.Developer : PickRole(config, rng);
                state.Candidates.Add(new CandidateState
                {
                    Id = state.AllocateId(),
                    Name = PersonNameGenerator.Generate(rng),
                    Skill = skill,
                    Role = role,
                    MonthlySalaryCents = AskingSalary(config, rng, skill, role),
                    ExpiresAtMinutes = now.TotalMinutes + (long)config.CandidateLifetimeDays * GameTime.MinutesPerDay,
                });
            }
            for (int i = 0; i < config.InternsPerPool; i++)
            {
                const long step = 50_00;
                long stipend = rng.NextInt((int)(config.InternMinStipendCents / step), (int)(config.InternMaxStipendCents / step) + 1) * step;
                state.Candidates.Add(new CandidateState
                {
                    Id = state.AllocateId(),
                    Name = PersonNameGenerator.Generate(rng),
                    Skill = rng.NextInt(config.InternMinSkill, config.InternMaxSkill + 1),
                    MonthlySalaryCents = stipend,
                    ExpiresAtMinutes = now.TotalMinutes + (long)config.CandidateLifetimeDays * GameTime.MinutesPerDay,
                    IsIntern = true,
                    Role = rng.Chance(0.5) ? EmployeeRole.Developer : EmployeeRole.Support,
                });
            }
            bus?.Publish(new CandidatesRefreshed(now, state.Candidates.Count));
        }

        private static EmployeeRole PickRole(SimulationConfig config, DeterministicRandom rng)
        {
            double total = 0;
            foreach (var r in config.Roles) total += r.CandidateWeight;
            double roll = rng.NextDouble() * total;
            foreach (var r in config.Roles)
            {
                roll -= r.CandidateWeight;
                if (roll < 0) return r.Role;
            }
            return EmployeeRole.Developer; // arredondamento
        }

        /// <summary>Salário pedido: o de mercado para a habilidade e o papel, com variação.</summary>
        public static long AskingSalary(SimulationConfig config, DeterministicRandom rng, int skill, EmployeeRole role)
        {
            double jitter = 1.0 + (rng.NextDouble() * 2.0 - 1.0) * config.SalaryJitter;
            double market = (config.SalaryBaseCents + config.SalaryPerSkillPointCents * (double)skill) * People.Role(config, role).SalaryFactor;
            return People.RoundSalary(market * jitter);
        }
    }

    /// <summary>Operações de equipe compartilhadas entre comandos e sistemas.</summary>
    public static class Staff
    {
        /// <summary>Devolve ao backlog as tarefas da pessoa (o progresso fica na tarefa).</summary>
        public static void ReleaseTasks(GameState state, int employeeId)
        {
            foreach (var task in state.Tasks)
            {
                if (task.AssigneeId != employeeId) continue;
                task.AssigneeId = 0;
                if (task.Status == TaskStatus.InProgress) task.Status = TaskStatus.Open;
            }
            var employee = state.Employees.Find(e => e.Id == employeeId);
            if (employee != null) employee.CurrentTaskId = 0;
        }
    }

    /// <summary>Nomes fictícios de pessoas brasileiras.</summary>
    public static class PersonNameGenerator
    {
        private static readonly string[] FirstNames =
        {
            "Ana", "Bruno", "Camila", "Diego", "Eduarda", "Felipe", "Gabriela", "Henrique", "Isabela", "João",
            "Larissa", "Lucas", "Mariana", "Mateus", "Natália", "Otávio", "Patrícia", "Rafael", "Sabrina", "Thiago",
            "Vanessa", "Vinícius", "Juliana", "Gustavo", "Beatriz", "Rodrigo", "Letícia", "André", "Fernanda", "Caio",
        };

        private static readonly string[] LastNames =
        {
            "Silva", "Santos", "Oliveira", "Souza", "Rodrigues", "Ferreira", "Alves", "Pereira", "Lima", "Gomes",
            "Costa", "Ribeiro", "Martins", "Carvalho", "Almeida", "Lopes", "Soares", "Fernandes", "Vieira", "Barbosa",
        };

        public static string Generate(DeterministicRandom rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            return FirstNames[rng.NextInt(0, FirstNames.Length)] + " " + LastNames[rng.NextInt(0, LastNames.Length)];
        }
    }
}
