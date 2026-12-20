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
            if (context.Now.DayOfWeek == DayOfWeek.Monday) Refresh(_state, _config, _rng, context.Now, _bus);
        }

        /// <summary>Gera a leva da semana (substitui a anterior). Também usado na criação da campanha.</summary>
        public static void Refresh(GameState state, SimulationConfig config, DeterministicRandom rng, GameTime now, EventBus bus = null)
        {
            state.Candidates.Clear();
            for (int i = 0; i < config.CandidatePoolSize; i++)
            {
                int skill = rng.NextInt(config.CandidateMinSkill, config.CandidateMaxSkill + 1);
                state.Candidates.Add(new CandidateState
                {
                    Id = state.AllocateId(),
                    Name = PersonNameGenerator.Generate(rng),
                    Skill = skill,
                    MonthlySalaryCents = AskingSalary(config, rng, skill),
                    ExpiresAtMinutes = now.TotalMinutes + (long)config.CandidateLifetimeDays * GameTime.MinutesPerDay,
                });
            }
            bus?.Publish(new CandidatesRefreshed(now, state.Candidates.Count));
        }

        /// <summary>Salário de mercado pela habilidade, com variação, arredondado para R$ 50.</summary>
        public static long AskingSalary(SimulationConfig config, DeterministicRandom rng, int skill)
        {
            double market = config.SalaryBaseCents + config.SalaryPerSkillPointCents * (double)skill;
            double jitter = 1.0 + (rng.NextDouble() * 2.0 - 1.0) * config.SalaryJitter;
            const long step = 50_00;
            long cents = (long)Math.Round(market * jitter / step, MidpointRounding.AwayFromZero) * step;
            return Math.Max(step, cents);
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
