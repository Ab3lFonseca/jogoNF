using System.Linq;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.Save;
using Game.Core.State;
using Game.Core.Systems;
using Game.Infrastructure.Save;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>Contratação, demissão, escritório, integração, encargos, impostos, chamados de suporte e save v3.</summary>
    public class StaffingAndSupportTests
    {
        private static Simulation NewSim(SimulationConfig config, out GameState state, ulong seed = 5)
        {
            state = NewGameFactory.Create(config, seed, "Fiscal Tech", "Fundador");
            return new Simulation(state, config);
        }

        [Test]
        public void NewGame_HasFirstCandidates_WithSalaryFollowingSkill()
        {
            var config = new SimulationConfig();
            NewSim(config, out var state);

            Assert.That(state.Candidates.Count, Is.EqualTo(config.CandidatePoolSize + config.InternsPerPool));
            foreach (var c in state.Candidates.Where(c => !c.IsIntern))
            {
                Assert.That(c.Skill, Is.InRange(config.CandidateMinSkill, config.CandidateMaxSkill));
                double market = (config.SalaryBaseCents + config.SalaryPerSkillPointCents * (double)c.Skill) * People.Role(config, c.Role).SalaryFactor;
                Assert.That(c.MonthlySalaryCents, Is.InRange((long)(market * (1 - config.SalaryJitter)) - 5_000, (long)(market * (1 + config.SalaryJitter)) + 5_000));
                Assert.That(c.MonthlySalaryCents % 5_000, Is.Zero, "Arredondado para R$ 50.");
                Assert.That(c.Name, Does.Contain(" "));
            }
        }

        [Test]
        public void Candidates_ExpireAndRefreshOnMondays()
        {
            var config = new SimulationConfig();
            var sim = NewSim(config, out var state);
            var firstIds = state.Candidates.Select(c => c.Id).ToList();
            int refreshes = 0;
            sim.Events.Subscribe<CandidatesRefreshed>(_ => refreshes++);

            sim.AdvanceDays(7); // segunda 11/01 00:00

            Assert.That(refreshes, Is.EqualTo(1));
            Assert.That(state.Candidates.Count, Is.EqualTo(config.CandidatePoolSize + config.InternsPerPool));
            Assert.That(state.Candidates.Any(c => firstIds.Contains(c.Id)), Is.False, "A leva anterior deveria ter sido substituída.");
        }

        [Test]
        public void Hire_ChargesRecruitment_RespectsCapacity_AndCash()
        {
            var config = new SimulationConfig { CandidatePoolSize = 5 };
            var sim = NewSim(config, out var state);
            long cash = state.CashCents;
            var candidate = state.Candidates[0];
            EmployeeHired hired = null;
            sim.Events.Subscribe<EmployeeHired>(e => hired = e);

            Assert.That(sim.Execute(new HireCandidateCommand(candidate.Id)).Success, Is.True);
            Assert.That(hired, Is.Not.Null);
            Assert.That(state.CashCents, Is.EqualTo(cash - config.RecruitmentCostCents));
            Assert.That(state.Employees.Count, Is.EqualTo(2));
            Assert.That(state.Candidates, Has.None.Matches<CandidateState>(c => c.Id == candidate.Id));
            var employee = state.Employees.Single(e => !e.IsFounder);
            Assert.That(employee.Skill, Is.EqualTo(candidate.Skill));
            Assert.That(employee.MonthlySalaryCents, Is.EqualTo(candidate.MonthlySalaryCents));

            // Garagem: capacidade 2.
            Assert.That(sim.Execute(new HireCandidateCommand(state.Candidates[0].Id)).ErrorCode, Is.EqualTo("office.full"));
            Assert.That(sim.Execute(new HireCandidateCommand(999_999)).ErrorCode, Is.EqualTo("candidate.not_found"));

            Assert.That(sim.Execute(new UpgradeOfficeCommand()).Success, Is.True);
            state.CashCents = config.RecruitmentCostCents - 1;
            Assert.That(sim.Execute(new HireCandidateCommand(state.Candidates[0].Id)).ErrorCode, Is.EqualTo("cash.insufficient"));
        }

        [Test]
        public void UpgradeOffice_ChargesCost_UntilMaxTier()
        {
            var config = new SimulationConfig();
            var sim = NewSim(config, out var state);
            state.CashCents = 10_000_000_00;
            long cash = state.CashCents;

            for (int i = 1; i < config.OfficeTiers.Count; i++)
            {
                Assert.That(sim.Execute(new UpgradeOfficeCommand()).Success, Is.True);
                cash -= config.OfficeTiers[i].UpgradeCostCents;
                Assert.That(state.OfficeTier, Is.EqualTo(i));
                Assert.That(sim.OfficeCapacity, Is.EqualTo(config.OfficeTiers[i].Capacity));
            }
            Assert.That(state.CashCents, Is.EqualTo(cash));
            Assert.That(sim.Execute(new UpgradeOfficeCommand()).ErrorCode, Is.EqualTo("office.max_tier"));

            state.OfficeTier = 0;
            state.CashCents = 0;
            Assert.That(sim.Execute(new UpgradeOfficeCommand()).ErrorCode, Is.EqualTo("cash.insufficient"));
        }

        [Test]
        public void Fire_PaysSeverance_ReleasesTask_AndProtectsFounder()
        {
            var config = new SimulationConfig();
            var sim = NewSim(config, out var state);
            sim.Execute(new HireCandidateCommand(state.Candidates[0].Id));
            var employee = state.Employees.Single(e => !e.IsFounder);
            sim.Advance(GameTime.MinutesPerDay + 10 * 60); // terça 10h: os dois trabalhando
            int taskId = employee.CurrentTaskId;
            Assert.That(taskId, Is.Not.Zero);
            long cash = state.CashCents;

            Assert.That(sim.Execute(new FireEmployeeCommand(state.Employees.Single(e => e.IsFounder).Id)).ErrorCode, Is.EqualTo("employee.is_founder"));
            Assert.That(sim.Execute(new FireEmployeeCommand(employee.Id)).Success, Is.True);

            long severance = (long)System.Math.Round(employee.MonthlySalaryCents * config.SeveranceSalaries, System.MidpointRounding.AwayFromZero);
            Assert.That(state.CashCents, Is.EqualTo(cash - severance));
            var task = state.Tasks.Single(t => t.Id == taskId);
            Assert.That(task.AssigneeId, Is.Zero);
            Assert.That(task.Status, Is.EqualTo(TaskStatus.Open));
            Assert.That(sim.Execute(new FireEmployeeCommand(employee.Id)).ErrorCode, Is.EqualTo("employee.not_found"));
        }

        [Test]
        public void Onboarding_RampsFromStartProductivityToFull()
        {
            var config = new SimulationConfig { OnboardingDays = 20, OnboardingStartProductivity = 0.4 };
            var e = new EmployeeState { HiredAtMinutes = 0 };
            Assert.That(WorkSystem.OnboardingFactor(config, e, new GameTime(0)), Is.EqualTo(0.4).Within(1e-9));
            Assert.That(WorkSystem.OnboardingFactor(config, e, new GameTime(10L * GameTime.MinutesPerDay)), Is.EqualTo(0.7).Within(1e-9));
            Assert.That(WorkSystem.OnboardingFactor(config, e, new GameTime(25L * GameTime.MinutesPerDay)), Is.EqualTo(1.0));
            Assert.That(WorkSystem.OnboardingFactor(config, new EmployeeState { IsFounder = true }, new GameTime(0)), Is.EqualTo(1.0));
        }

        [Test]
        public void Finance_ChargesPayrollTaxesOnHiresOnly_AndRevenueTax()
        {
            var config = new SimulationConfig { BaseDailyLeadChance = 0, LeadChancePerReputation = 0, ReferralLeadsPerSatisfiedClient = 0 };
            var sim = NewSim(config, out var state);
            sim.Execute(new HireCandidateCommand(state.Candidates[0].Id));
            var hire = state.Employees.Single(e => !e.IsFounder);
            state.Clients.Add(new ClientState { Id = state.AllocateId(), Name = "C", MonthlyFeeCents = 1_000_00, SignedAtMinutes = 0 });
            MonthClosed jan = null;
            sim.Events.Subscribe<MonthClosed>(e => jan = e);

            sim.AdvanceDays(28);

            long charges = (long)System.Math.Round(hire.MonthlySalaryCents * config.PayrollChargesRate, System.MidpointRounding.AwayFromZero);
            long expected = 6_000 // 6% de R$ 1.000
                + config.OfficeTiers[0].MonthlyRentCents + config.InfraLevels[0].MonthlyCostCents
                + config.FounderMonthlySalaryCents + config.EmployeeOverheadMonthlyCents
                + hire.MonthlySalaryCents + charges + config.EmployeeOverheadMonthlyCents;
            Assert.That(jan.Taxes.Cents, Is.EqualTo(6_000));
            Assert.That(jan.Expenses.Cents, Is.EqualTo(expected));
            Assert.That(FinanceSystem.ProjectedMonthlyCosts(config, state).Cents, Is.EqualTo(expected - 6_000));
        }

        private static GameState MarketReady(SimulationConfig config, int clients)
        {
            var state = NewGameFactory.Create(config, 9, "Fiscal Tech", "Fundador");
            state.Product.IsMarketReady = true;
            foreach (var t in state.Tasks) { t.Status = TaskStatus.Done; t.Progress = t.EffortPoints; t.CompletedAtMinutes = 1; }
            for (int i = 0; i < clients; i++)
                state.Clients.Add(new ClientState { Id = state.AllocateId(), Name = "C" + i, MonthlyFeeCents = 200_00 });
            return state;
        }

        private static SimulationConfig TicketOnlyConfig(double chance)
        {
            return new SimulationConfig
            {
                BugBaseDailyChance = 0, BugChancePerClient = 0, ClientRequestMonthlyChance = 0,
                BaseMonthlyChurnChance = 0, MaxExtraMonthlyChurnChance = 0, BaseDailyLeadChance = 0, LeadChancePerReputation = 0, ReferralLeadsPerSatisfiedClient = 0,
                TechnicalNoteFirstMinDays = 900, TechnicalNoteFirstMaxDays = 900,
                TicketDailyChancePerClient = chance,
            };
        }

        [Test]
        public void Tickets_BelongToClients_AndOverdueOnesHurtOnlyThatClient()
        {
            var config = TicketOnlyConfig(1.0);
            config.TicketMaxPerDay = 1; // só o primeiro cliente abre chamado
            var state = MarketReady(config, 2);
            state.Employees[0].Skill = 0; // ninguém atende
            var sim = new Simulation(state, config);

            sim.AdvanceDays(10);

            var tickets = state.Tasks.Where(t => t.Kind == TaskKind.Support).ToList();
            Assert.That(tickets, Is.Not.Empty);
            Assert.That(tickets.All(t => t.ClientId == state.Clients[0].Id && t.Priority == 2), Is.True);
            Assert.That(state.Clients[0].Satisfaction, Is.LessThan(ClientDefaults.InitialSatisfaction));
            Assert.That(state.Clients[1].Satisfaction, Is.GreaterThan(ClientDefaults.InitialSatisfaction), "Quem não abriu chamado não sente o SLA estourado.");
        }

        [Test]
        public void Tickets_SpikeWhileNonCompliant()
        {
            var config = TicketOnlyConfig(0.0);
            config.TicketExtraChanceWhileNonCompliant = 0.5;
            var state = MarketReady(config, 20);
            state.Employees[0].Skill = 0;
            var sim = new Simulation(state, config);
            sim.AdvanceDays(5);
            Assert.That(state.Tasks.Count(t => t.Kind == TaskKind.Support), Is.Zero);

            state.TechnicalNotes.Add(new TechnicalNoteState { Id = 1, Code = "NT", Status = TechnicalNoteStatus.Overdue, PublishedAtMinutes = 0, EffectiveAtMinutes = 1 });
            sim.AdvanceDays(5);
            Assert.That(state.Tasks.Count(t => t.Kind == TaskKind.Support), Is.GreaterThan(20));
        }

        [Test]
        public void CompletedTasks_ArePruned_AndReleasedFeaturesAreNotRequestedAgain()
        {
            var config = TicketOnlyConfig(0.0);
            config.ClientRequestMonthlyChance = 1.0;
            config.CompletedTaskRetentionDays = 5;
            var state = MarketReady(config, 5);
            state.Employees[0].Skill = 100;
            var sim = new Simulation(state, config);

            sim.AdvanceDays(200);

            Assert.That(state.Tasks.Where(t => t.Status == TaskStatus.Done)
                .All(t => sim.Now.TotalMinutes - t.CompletedAtMinutes <= 5L * GameTime.MinutesPerDay + GameTime.MinutesPerDay), Is.True);
            var requested = state.Product.Features.Where(f => config.ClientRequestPool.Any(d => d.UnlocksFeature == f)).ToList();
            Assert.That(requested.Count, Is.EqualTo(requested.Distinct().Count()));
            Assert.That(state.Tasks.Count(t => config.ClientRequestPool.Any(d => d.Id == t.DefinitionId && state.Product.Features.Contains(d.UnlocksFeature) && t.Status != TaskStatus.Done)), Is.Zero,
                "Feature já lançada não volta como pedido depois que a tarefa original foi podada.");
        }

        private const string SaveV2 = @"{
  ""SchemaVersion"": 2,
  ""GameVersion"": ""0.1.0"",
  ""SavedAtUtc"": ""2026-12-20T03:00:00.0000000Z"",
  ""State"": {
    ""CompanyName"": ""Fiscal Tech"", ""NowMinutes"": 200000, ""RngState"": 987654321, ""NextId"": 9,
    ""CashCents"": 2500000, ""Reputation"": 20, ""ConsecutiveNegativeMonths"": 0, ""IsBankrupt"": false,
    ""Product"": { ""Name"": ""emissor_nfe"", ""Version"": 2, ""IsMarketReady"": true, ""Features"": [ ""nfe.emissao_autorizacao"" ] },
    ""Employees"": [ { ""Id"": 1, ""Name"": ""Fundador"", ""IsFounder"": true, ""Skill"": 40, ""Energy"": 90.0, ""MonthlySalaryCents"": 300000, ""CurrentTaskId"": 0 } ],
    ""Tasks"": [
      { ""Id"": 2, ""DefinitionId"": ""nfe.mvp"", ""Kind"": ""Feature"", ""Status"": ""Done"", ""EffortPoints"": 3000.0, ""Progress"": 3000.0,
        ""AssigneeId"": 0, ""UnlocksFeature"": ""nfe.emissao_autorizacao"", ""MakesProductMarketReady"": true, ""Priority"": 1, ""IsClientRequest"": false, ""CreatedAtMinutes"": 0 },
      { ""Id"": 3, ""DefinitionId"": ""bug.producao"", ""Kind"": ""Bug"", ""Status"": ""Open"", ""EffortPoints"": 100.0, ""Progress"": 0.0,
        ""AssigneeId"": 0, ""UnlocksFeature"": """", ""MakesProductMarketReady"": false, ""Priority"": 2, ""IsClientRequest"": false, ""CreatedAtMinutes"": 190000 }
    ],
    ""Clients"": [ { ""Id"": 5, ""Name"": ""Mercado Central ME"", ""MonthlyFeeCents"": 20000, ""SignedAtMinutes"": 50000, ""Satisfaction"": 66.5 } ],
    ""TechnicalNotes"": [], ""NextTechnicalNoteAtMinutes"": 250000, ""ChurnedClientsTotal"": 1
  }
}";

        [Test]
        public void SaveV2_IsMigratedToV3_AndKeepsPlaying()
        {
            var save = new JsonSaveSerializer().Deserialize(SaveV2);

            Assert.That(save.SchemaVersion, Is.EqualTo(SaveGame.CurrentSchemaVersion));
            var s = save.State;
            Assert.That(s.OfficeTier, Is.Zero);
            Assert.That(s.Candidates, Is.Empty);
            Assert.That(s.Employees[0].HiredAtMinutes, Is.Zero);
            Assert.That(s.Tasks.Single(t => t.Id == 2).CompletedAtMinutes, Is.EqualTo(200_000), "Concluída recebe a data atual.");
            Assert.That(s.Tasks.Single(t => t.Id == 3).CompletedAtMinutes, Is.Zero);
            Assert.That(s.Tasks.All(t => t.ClientId == 0), Is.True);
            Assert.That(s.Clients[0].Satisfaction, Is.EqualTo(66.5));

            var sim = new Simulation(s, new SimulationConfig());
            sim.AdvanceDays(10);
            Assert.That(s.Candidates, Is.Not.Empty, "A leva de candidatos chega na segunda-feira seguinte.");
        }

        [Test]
        public void Deserialize_RejectsSaveWithoutFounder()
        {
            var config = new SimulationConfig();
            var state = NewGameFactory.Create(config, 1, "Fiscal Tech", "Fundador");
            state.Employees[0].IsFounder = false;
            var serializer = new JsonSaveSerializer();
            Assert.Throws<SaveFormatException>(() => serializer.Deserialize(serializer.Serialize(new SaveGame { State = state })));
        }
    }
}
