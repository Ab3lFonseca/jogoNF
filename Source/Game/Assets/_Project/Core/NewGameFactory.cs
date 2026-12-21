using System;
using Game.Core.Config;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core
{
    /// <summary>Cria o estado inicial de uma campanha: garagem, fundador sozinho, backlog do MVP.</summary>
    public static class NewGameFactory
    {
        public static GameState Create(SimulationConfig config, ulong seed, string companyName, string founderName)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (string.IsNullOrWhiteSpace(companyName)) throw new ArgumentException("Nome da empresa obrigatório.", nameof(companyName));
            if (string.IsNullOrWhiteSpace(founderName)) throw new ArgumentException("Nome do fundador obrigatório.", nameof(founderName));
            config.Validate();

            var state = new GameState
            {
                CompanyName = companyName.Trim(),
                NowMinutes = 0,
                RngState = new DeterministicRandom(seed).State,
                CashCents = config.StartingCashCents,
                Reputation = config.StartingReputation,
            };
            state.Product.Name = "emissor_nfe";
            foreach (var plan in config.PricingPlans)
                if (plan.OfferedAtStart) state.OfferedPlans.Add(plan.Id);

            state.Employees.Add(new EmployeeState
            {
                Id = state.AllocateId(),
                Name = founderName.Trim(),
                IsFounder = true,
                Skill = config.FounderSkill,
                Energy = 100,
                MonthlySalaryCents = config.FounderMonthlySalaryCents,
            });

            foreach (var def in config.InitialTasks)
            {
                state.Tasks.Add(new TaskState
                {
                    Id = state.AllocateId(),
                    DefinitionId = def.Id,
                    Kind = def.Kind,
                    Status = TaskStatus.Open,
                    EffortPoints = def.EffortPoints,
                    UnlocksFeature = def.UnlocksFeature ?? string.Empty,
                    MakesProductMarketReady = def.MakesMarketReady,
                    Priority = TaskState.DefaultPriority(def.Kind),
                });
            }

            // Primeira leva de candidatos já no dia 1 (as seguintes chegam às segundas-feiras).
            var rng = new DeterministicRandom(1) { State = state.RngState };
            Systems.RecruitmentSystem.Refresh(state, config, rng, new GameTime(0));
            state.RngState = rng.State;

            return state;
        }
    }
}
