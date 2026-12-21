using System;
using System.Collections.Generic;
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
    /// <summary>Papéis, salário de mercado, benefícios, moral e pedidos de demissão (esquema v8).</summary>
    public class PeopleTests
    {
        private static Simulation MarketReady(SimulationConfig config, out GameState state, int clients = 0)
        {
            state = NewGameFactory.Create(config, 77, "Fiscal Tech", "Fundador");
            state.Product.IsMarketReady = true;
            state.CashCents = 10_000_000_00;
            state.OfficeTier = 2;
            foreach (var t in state.Tasks) { t.Status = TaskStatus.Done; t.Progress = t.EffortPoints; t.CompletedAtMinutes = 1; }
            for (int i = 0; i < clients; i++)
                state.Clients.Add(new ClientState { Id = state.AllocateId(), Name = "C" + i, MonthlyFeeCents = 200_00, SignedAtMinutes = 0 });
            return new Simulation(state, config);
        }

        /// <summary>Sem aquisição, bugs, chamados, pedidos nem NTs, e sem integração: isola o mecanismo testado.</summary>
        private static SimulationConfig Quiet() => new SimulationConfig
        {
            BaseDailyLeadChance = 0,
            LeadChancePerReputation = 0,
            ReferralLeadsPerSatisfiedClient = 0,
            BugBaseDailyChance = 0,
            BugChancePerClient = 0,
            TicketDailyChancePerClient = 0,
            ClientRequestMonthlyChance = 0,
            BaseMonthlyChurnChance = 0,
            MaxExtraMonthlyChurnChance = 0,
            TechnicalNoteFirstMinDays = 900,
            TechnicalNoteFirstMaxDays = 900,
            OnboardingDays = 0,
        };

        private static EmployeeState Add(GameState s, SimulationConfig config, EmployeeRole role, int skill = 50)
        {
            var e = new EmployeeState
            {
                Id = s.AllocateId(), Name = role.ToString(), Skill = skill, Role = role, Morale = config.MoraleBase,
                MonthlySalaryCents = People.MarketSalaryCents(config, skill, role),
            };
            s.Employees.Add(e);
            return e;
        }

        private static TaskState AddTask(Simulation sim, TaskKind kind, int priority, string id = BacklogGenerationSystem.BugId, double effort = 50_000)
        {
            var t = Backlog.Add(sim.State, sim.Events, sim.Now, id, kind, effort);
            t.Priority = priority;
            return t;
        }

        // ---------- papéis ----------

        [Test]
        public void EachRole_PicksItsOwnWorkFirst()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            s.FounderFocus = FounderFocus.Sales; // fora da disputa
            var support = Add(s, config, EmployeeRole.Support);
            var ops = Add(s, config, EmployeeRole.DevOps);
            var dev = Add(s, config, EmployeeRole.Developer);
            var sales = Add(s, config, EmployeeRole.Sales);
            var note = AddTask(sim, TaskKind.Regulatory, 5, "nt.x");
            var ticket = AddTask(sim, TaskKind.Support, 0, BacklogGenerationSystem.TicketId);
            var incident = AddTask(sim, TaskKind.Bug, 1, InfrastructureSystem.IncidentId);

            sim.Advance(9 * 60 + 30);

            Assert.That(support.CurrentTaskId, Is.EqualTo(ticket.Id));
            Assert.That(ops.CurrentTaskId, Is.EqualTo(incident.Id));
            Assert.That(dev.CurrentTaskId, Is.EqualTo(note.Id));
            Assert.That(sales.CurrentTaskId, Is.Zero);
            Assert.That(sales.Energy, Is.LessThan(100), "Vender também cansa.");
            Assert.That(sim.Execute(new AssignTaskCommand(note.Id, sales.Id)).ErrorCode, Is.EqualTo("employee.role_no_tasks"));
        }

        [Test]
        public void Support_HelpsWithBugs_ButNeverTakesNotesAlone()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            s.FounderFocus = FounderFocus.Sales;
            var support = Add(s, config, EmployeeRole.Support);
            var note = AddTask(sim, TaskKind.Regulatory, 5, "nt.x");
            sim.Advance(9 * 60 + 5);
            Assert.That(support.CurrentTaskId, Is.Zero);

            var bug = AddTask(sim, TaskKind.Bug, 0);
            sim.Advance(5);
            Assert.That(support.CurrentTaskId, Is.EqualTo(bug.Id));

            Assert.That(sim.Execute(new AssignTaskCommand(note.Id, support.Id)).Success, Is.True, "À mão, pode.");
            sim.Advance(5);
            Assert.That(note.Progress, Is.GreaterThan(0));
        }

        [Test]
        public void SupportRate_IsAppliedToTickets()
        {
            var config = Quiet();
            double Progress(EmployeeRole role)
            {
                var sim = MarketReady(config, out var s);
                s.FounderFocus = FounderFocus.Sales;
                Add(s, config, role);
                var ticket = AddTask(sim, TaskKind.Support, 3, BacklogGenerationSystem.TicketId);
                sim.Advance(11 * 60);
                return ticket.Progress;
            }
            double rate = People.Role(config, EmployeeRole.Support).SupportRate;
            Assert.That(Progress(EmployeeRole.Support), Is.EqualTo(Progress(EmployeeRole.Developer) * rate).Within(1e-6));
        }

        [Test]
        public void ChangingRole_ReleasesTask_RestartsOnboarding_AndKeepsSalary()
        {
            var config = Quiet();
            config.OnboardingDays = 20;
            var sim = MarketReady(config, out var s);
            s.FounderFocus = FounderFocus.Sales;
            var e = Add(s, config, EmployeeRole.Developer);
            var bug = AddTask(sim, TaskKind.Bug, 3);
            sim.AdvanceDays(30);
            sim.Advance(10 * 60);
            Assert.That(WorkSystem.OnboardingFactor(config, e, sim.Now), Is.EqualTo(1.0));
            Assert.That(bug.AssigneeId, Is.EqualTo(e.Id));
            long salary = e.MonthlySalaryCents;
            var changes = new List<EmployeeRoleChanged>();
            sim.Events.Subscribe<EmployeeRoleChanged>(changes.Add);

            Assert.That(sim.Execute(new SetEmployeeRoleCommand(e.Id, EmployeeRole.Developer)).Success, Is.True);
            Assert.That(changes, Is.Empty, "Mesmo papel: nada muda.");
            Assert.That(sim.Execute(new SetEmployeeRoleCommand(e.Id, EmployeeRole.Support)).Success, Is.True);

            Assert.That(changes.Single().Role, Is.EqualTo(EmployeeRole.Support));
            Assert.That(bug.AssigneeId, Is.Zero);
            Assert.That(e.MonthlySalaryCents, Is.EqualTo(salary));
            Assert.That(WorkSystem.OnboardingFactor(config, e, sim.Now), Is.EqualTo(config.OnboardingStartProductivity).Within(1e-9));

            int founder = s.Employees.Single(x => x.IsFounder).Id;
            Assert.That(sim.Execute(new SetEmployeeRoleCommand(founder, EmployeeRole.Sales)).ErrorCode, Is.EqualTo("employee.founder_has_no_role"));
            Assert.That(sim.Execute(new SetEmployeeRoleCommand(e.Id, (EmployeeRole)9)).ErrorCode, Is.EqualTo("role.invalid"));
            Assert.That(sim.Execute(new SetEmployeeRoleCommand(999, EmployeeRole.Sales)).ErrorCode, Is.EqualTo("employee.not_found"));
        }

        [Test]
        public void SalesTeam_BringsAttributedClients_WithDiminishingReturns()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            var seller = Add(s, config, EmployeeRole.Sales, 100);
            double one = People.SalesLeadsPerDay(config, s, sim.Now);
            Add(s, config, EmployeeRole.Sales, 100);
            double two = People.SalesLeadsPerDay(config, s, sim.Now);
            Assert.That(one, Is.GreaterThan(0));
            Assert.That(two, Is.GreaterThan(one).And.LessThan(2 * one));
            Assert.That(two, Is.LessThan(config.SalesMaxLeadsPerDay));

            sim.AdvanceDays(60);
            var stats = Commercial.FindStats(s, Commercial.SalesTeam);
            Assert.That(stats.ClientsTotal, Is.GreaterThan(0));
            Assert.That(stats.SpentTotalCents, Is.EqualTo(2 * 2 * FinanceSystem.MonthlyCost(config, seller).Cents), "Dois fechamentos, dois vendedores.");
            Assert.That(s.Clients.All(c => c.ChannelId == Commercial.SalesTeam), Is.True);
        }

        [Test]
        public void DevOps_StretchesInfrastructure_UpToTheCap()
        {
            var config = Quiet();
            MarketReady(config, out var s);
            int baseline = InfrastructureSystem.ClientCapacity(config, s);
            Assert.That(baseline, Is.EqualTo(config.InfraLevels[0].ClientCapacity));
            Add(s, config, EmployeeRole.DevOps, 50);
            Assert.That(InfrastructureSystem.ClientCapacity(config, s), Is.EqualTo((int)(baseline * 1.2)));
            for (int i = 0; i < 5; i++) Add(s, config, EmployeeRole.DevOps, 100);
            Assert.That(InfrastructureSystem.ClientCapacity(config, s), Is.EqualTo((int)(baseline * (1 + config.DevOpsMaxInfraCapacityBonus))));
        }

        // ---------- carga ----------

        [Test]
        public void Load_SupportHelpsOnlyWhileTicketsAreTheBottleneck()
        {
            var config = new SimulationConfig { OnboardingDays = 0 };
            var sim = MarketReady(config, out var s, clients: 60);
            double alone = Workload.Load(config, s, sim.Now);
            Add(s, config, EmployeeRole.Support, 60);
            double one = Workload.Load(config, s, sim.Now);
            Assert.That(one, Is.LessThan(alone));

            for (int i = 0; i < 10; i++) Add(s, config, EmployeeRole.Support, 60);
            double many = Workload.Load(config, s, sim.Now);
            Add(s, config, EmployeeRole.Support, 60);
            Assert.That(Workload.Load(config, s, sim.Now), Is.EqualTo(many).Within(1e-9), "O gargalo virou desenvolvimento: mais suporte não ajuda.");

            Add(s, config, EmployeeRole.Developer, 60);
            Assert.That(Workload.Load(config, s, sim.Now), Is.LessThan(many));
        }

        // ---------- moral ----------

        [Test]
        public void Morale_MovesGraduallyToTarget_FromSalaryBenefitsAndOverload()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            var e = Add(s, config, EmployeeRole.Developer);
            Assert.That(People.Morale(config, s, e, 0.5).Target, Is.EqualTo(config.MoraleBase));

            Assert.That(sim.Execute(new SetBenefitCommand("benef.plano_saude", true)).Success, Is.True);
            sim.AdvanceDays(3);
            Assert.That(e.Morale, Is.EqualTo(config.MoraleBase + 3 * config.MoraleChangePerDay).Within(1e-9));
            sim.AdvanceDays(30);
            Assert.That(e.Morale, Is.EqualTo(config.MoraleBase + 10).Within(1e-9), "Para no alvo.");

            var overloaded = People.Morale(config, s, e, 1.2);
            Assert.That(overloaded.Overload, Is.EqualTo(-0.2 * config.MoralePerOverload).Within(1e-9));
            Assert.That(People.Morale(config, s, e, double.PositiveInfinity).Overload, Is.EqualTo(-config.MoraleMaxOverloadPenalty));
        }

        [Test]
        public void Training_RaisesMarketSalary_AndAdjustingClosesTheGap()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            var e = Add(s, config, EmployeeRole.Developer);
            Assert.That(sim.Execute(new AdjustSalaryCommand(e.Id)).ErrorCode, Is.EqualTo("salary.at_market"));
            Assert.That(sim.Execute(new TrainEmployeeCommand(e.Id)).Success, Is.True);
            Assert.That(People.SalaryGap(config, e), Is.LessThan(0));
            Assert.That(People.Morale(config, s, e, 0).Salary, Is.LessThan(0));

            Assert.That(sim.Execute(new AdjustSalaryCommand(e.Id)).Success, Is.True);
            Assert.That(e.MonthlySalaryCents, Is.EqualTo(People.MarketSalaryCents(config, e.Skill, e.Role)));
            Assert.That(People.SalaryGap(config, e), Is.Zero);
            Assert.That(sim.Execute(new AdjustSalaryCommand(s.Employees.Single(x => x.IsFounder).Id)).ErrorCode, Is.EqualTo("salary.not_adjustable"));
        }

        [Test]
        public void MoraleFactor_IsNeutralAtBase_AndBounded()
        {
            var config = new SimulationConfig();
            double At(double morale) => People.MoraleFactor(config, new EmployeeState { Morale = morale });
            Assert.That(At(config.MoraleBase), Is.EqualTo(1.0).Within(1e-9));
            Assert.That(At(0), Is.EqualTo(config.MoraleMinProductivity).Within(1e-9));
            Assert.That(At(100), Is.EqualTo(config.MoraleMaxProductivity).Within(1e-9));
            Assert.That(People.MoraleFactor(config, new EmployeeState { IsFounder = true, Morale = 0 }), Is.EqualTo(1.0));
        }

        [Test]
        public void LowMorale_WarnsFirst_ThenEmployeeResigns_WithoutSeverance()
        {
            var config = Quiet();
            config.MoraleBase = 45;
            config.ResignMaxMonthlyChance = 1;
            var sim = MarketReady(config, out var s);
            s.FounderFocus = FounderFocus.Sales;
            var e = Add(s, config, EmployeeRole.Developer);
            e.MonthlySalaryCents /= 2; // muito abaixo do mercado: alvo 15
            var bug = AddTask(sim, TaskKind.Bug, 3);
            var log = new List<IDomainEvent>();
            long cashAtExit = 0, cashBefore = 0;
            sim.Events.Subscribe<EmployeeAtRisk>(log.Add);
            sim.Events.Subscribe<EmployeeResigned>(x => { log.Add(x); cashAtExit = s.CashCents; });

            for (int d = 0; d < 400 && s.Employees.Contains(e); d++)
            {
                cashBefore = s.Now().IsLastDayOfMonth() ? -1 : s.CashCents;
                sim.AdvanceDays(1);
            }

            Assert.That(log.Count, Is.EqualTo(2));
            Assert.That(log[0], Is.TypeOf<EmployeeAtRisk>());
            Assert.That(log[1], Is.TypeOf<EmployeeResigned>());
            Assert.That(log[1].OccurredAt.TotalMinutes, Is.GreaterThanOrEqualTo(log[0].OccurredAt.TotalMinutes));
            Assert.That(bug.AssigneeId, Is.Zero, "A tarefa volta ao backlog.");
            Assert.That(bug.Status, Is.EqualTo(TaskStatus.Open));
            if (cashBefore >= 0) Assert.That(cashAtExit, Is.EqualTo(cashBefore), "Sem rescisão.");
        }

        [Test]
        public void Resignation_CostsReputation_AndShakesColleagues()
        {
            var config = Quiet();
            config.Stages.Clear(); // sem a reputação das metas de fase
            config.ResignMaxMonthlyChance = 1;
            config.ClimateReputationPerMonth = 0;
            var sim = MarketReady(config, out var s);
            var leaving = Add(s, config, EmployeeRole.Developer);
            leaving.MonthlySalaryCents = 1;
            leaving.Morale = 0;
            var stays = Add(s, config, EmployeeRole.Developer);
            s.Reputation = 50;
            double moraleAtExit = -1;
            sim.Events.Subscribe<EmployeeResigned>(_ => moraleAtExit = stays.Morale);
            for (int d = 0; d < 400 && moraleAtExit < 0; d++) sim.AdvanceDays(1);

            Assert.That(s.Employees, Has.No.Member(leaving));
            Assert.That(s.Employees, Has.Member(stays));
            Assert.That(s.Reputation, Is.EqualTo(50 - config.ReputationLossPerResignation));
            Assert.That(moraleAtExit, Is.EqualTo(config.MoraleBase - config.ResignationMoraleShock).Within(1e-9));
        }

        [TestCase(80.0, 3, 2)]
        [TestCase(65.0, 3, 0)]
        [TestCase(50.0, 3, -2)]
        [TestCase(80.0, 2, 0)]
        public void Climate_ChangesReputationAtMonthTurn(double morale, int team, int expected)
        {
            var config = Quiet();
            config.MoraleChangePerDay = 1e-6; // moral praticamente parada
            config.Stages.Clear(); // sem a reputação das metas de fase
            var sim = MarketReady(config, out var s);
            for (int i = 0; i < team; i++) Add(s, config, EmployeeRole.Developer).Morale = morale;
            s.Reputation = 50;
            var changes = new List<TeamClimateChangedReputation>();
            sim.Events.Subscribe<TeamClimateChangedReputation>(changes.Add);

            Assert.That(People.ClimateReputation(config, s), Is.EqualTo(expected));
            sim.AdvanceDays(28); // 01/02
            Assert.That(s.Reputation, Is.EqualTo(50 + expected));
            Assert.That(changes.Sum(c => c.Change), Is.EqualTo(expected));
        }

        [Test]
        public void HealthyMorale_NeverResigns()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            for (int i = 0; i < 5; i++) Add(s, config, EmployeeRole.Developer);
            sim.AdvanceDays(730);
            Assert.That(s.Employees.Count, Is.EqualTo(6));
        }

        // ---------- benefícios ----------

        [Test]
        public void Benefits_AreAccruedDaily_SoCuttingOnTheLastDayStillCosts()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            Add(s, config, EmployeeRole.Developer);
            Add(s, config, EmployeeRole.Support);
            long costs = FinanceSystem.ProjectedMonthlyCosts(config, s).Cents;
            Assert.That(sim.Execute(new SetBenefitCommand("benef.vale_refeicao", true)).Success, Is.True);
            long perPerson = config.Benefits.Single(b => b.Id == "benef.vale_refeicao").MonthlyCostPerPersonCents;
            Assert.That(FinanceSystem.ProjectedMonthlyCosts(config, s).Cents - costs, Is.EqualTo(2 * perPerson), "O fundador não conta.");

            sim.AdvanceDays(10);
            Assert.That(s.BenefitsAccruedCents, Is.EqualTo(10 * (2 * perPerson / 30)));
            double morale = s.Employees[1].Morale;
            Assert.That(sim.Execute(new SetBenefitCommand("benef.vale_refeicao", false)).Success, Is.True);
            Assert.That(s.Employees[1].Morale, Is.EqualTo(morale - config.BenefitCutMoralePenalty).Within(1e-9));
            Assert.That(s.BenefitsAccruedCents, Is.GreaterThan(0));

            long owed = s.BenefitsAccruedCents;
            MonthClosed month = null;
            sim.Events.Subscribe<MonthClosed>(x => month = month ?? x);
            sim.AdvanceDays(25);
            Assert.That(month.Expenses.Cents, Is.EqualTo(costs + owed));
            Assert.That(s.BenefitsAccruedCents, Is.Zero);
            Assert.That(sim.Execute(new SetBenefitCommand("benef.x", true)).ErrorCode, Is.EqualTo("benefit.unknown"));
        }

        [Test]
        public void HomeOffice_TiresHiresLess()
        {
            var config = Quiet();
            double Energy(bool homeOffice)
            {
                var sim = MarketReady(config, out var s);
                s.FounderFocus = FounderFocus.Sales;
                var e = Add(s, config, EmployeeRole.Developer);
                AddTask(sim, TaskKind.Bug, 3);
                if (homeOffice) sim.Execute(new SetBenefitCommand("benef.home_office", true));
                sim.Advance(17 * 60);
                return e.Energy;
            }
            Assert.That(Energy(true), Is.GreaterThan(Energy(false)));
        }

        // ---------- candidatos, configuração e save ----------

        [Test]
        public void Candidates_AlwaysIncludeADeveloper_AndCoverOtherRoles()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            var seen = new HashSet<EmployeeRole>();
            for (int week = 0; week < 60; week++)
            {
                Assert.That(s.Candidates.Any(c => !c.IsIntern && c.Role == EmployeeRole.Developer), Is.True);
                foreach (var c in s.Candidates) seen.Add(c.Role);
                sim.AdvanceDays(7);
            }
            Assert.That(seen.Count, Is.EqualTo(4));

            var pick = s.Candidates[1];
            Assert.That(sim.Execute(new HireCandidateCommand(pick.Id)).Success, Is.True);
            var hired = s.Employees.Last();
            Assert.That(hired.Role, Is.EqualTo(pick.Role));
            Assert.That(hired.Morale, Is.EqualTo(config.MoraleAtHiring));
        }

        [Test]
        public void Validate_RejectsMissingRole_AndDuplicatedBenefit()
        {
            var config = new SimulationConfig();
            config.Roles.RemoveAt(1);
            Assert.Throws<InvalidOperationException>(config.Validate);
            config = new SimulationConfig();
            config.Benefits.Add(config.Benefits[0]);
            Assert.Throws<InvalidOperationException>(config.Validate);
        }

        [Test]
        public void SaveRoundTrip_KeepsPeople_AndDeterminism()
        {
            var config = new SimulationConfig();
            var sim = MarketReady(config, out var s, clients: 40);
            foreach (EmployeeRole role in Enum.GetValues(typeof(EmployeeRole))) Add(s, config, role);
            s.Employees[1].MonthlySalaryCents /= 2; // alguém em risco, para o sorteio de demissão rodar
            sim.Execute(new SetBenefitCommand("benef.home_office", true));
            sim.AdvanceDays(40);

            var serializer = new JsonSaveSerializer();
            string json = serializer.Serialize(new SaveGame { State = s });
            Assert.That(json, Does.Contain("\"DevOps\""));
            var loaded = serializer.Deserialize(json).State;
            var copy = new Simulation(loaded, new SimulationConfig());
            sim.AdvanceDays(120);
            copy.AdvanceDays(120);
            Assert.That(serializer.Serialize(new SaveGame { State = loaded }), Is.EqualTo(serializer.Serialize(new SaveGame { State = s })));
        }

        [Test]
        public void SaveV7_IsMigrated_WithNeutralPeople()
        {
            const string v7 = @"{
  ""SchemaVersion"": 7, ""GameVersion"": ""0.1.0"", ""SavedAtUtc"": ""2026-12-20T18:00:00.0000000Z"",
  ""State"": {
    ""CompanyName"": ""Fiscal Tech"", ""NowMinutes"": 300000, ""RngState"": 123456789, ""NextId"": 12, ""CashCents"": 4000000, ""Reputation"": 25,
    ""Product"": { ""Name"": ""emissor_nfe"", ""Version"": 2, ""IsMarketReady"": true, ""Features"": [ ""nfe.emissao_autorizacao"" ] },
    ""Employees"": [
      { ""Id"": 1, ""Name"": ""Fundador"", ""IsFounder"": true, ""Skill"": 40, ""Energy"": 90.0, ""MonthlySalaryCents"": 300000, ""HiredAtMinutes"": 0, ""LastTrainedAtMinutes"": -1 },
      { ""Id"": 2, ""Name"": ""Ana"", ""IsFounder"": false, ""Skill"": 50, ""Energy"": 80.0, ""MonthlySalaryCents"": 500000, ""HiredAtMinutes"": 1000, ""LastTrainedAtMinutes"": -1 }
    ],
    ""Tasks"": [], ""Clients"": [], ""TechnicalNotes"": [], ""NextTechnicalNoteAtMinutes"": 350000, ""OfficeTier"": 1,
    ""Candidates"": [ { ""Id"": 9, ""Name"": ""Bia"", ""Skill"": 40, ""MonthlySalaryCents"": 440000, ""ExpiresAtMinutes"": 301000, ""IsIntern"": false } ],
    ""OfferedPlans"": [ ""plano.basico"" ], ""FairRegistrations"": [], ""ChannelStats"": [], ""Waitlist"": [], ""CompletedProjects"": [],
    ""Operations"": { ""ThisMonth"": {}, ""LastMonth"": {}, ""Total"": {} }
  }
}";
            var save = new JsonSaveSerializer().Deserialize(v7);
            Assert.That(save.SchemaVersion, Is.EqualTo(SaveGame.CurrentSchemaVersion));
            var s = save.State;
            var ana = s.Employees[1];
            Assert.That(ana.Role, Is.EqualTo(EmployeeRole.Developer));
            Assert.That(ana.Morale, Is.EqualTo(EmployeeState.DefaultMorale));
            Assert.That(People.MoraleFactor(new SimulationConfig(), ana), Is.EqualTo(1.0), "Rende o mesmo que antes da migração.");
            Assert.That(s.Candidates[0].Role, Is.EqualTo(EmployeeRole.Developer));
            Assert.That(s.Benefits, Is.Empty);
            new Simulation(s, new SimulationConfig()).AdvanceDays(30);
        }

        [Test]
        public void Save_WithInvalidMorale_IsRejected()
        {
            MarketReady(new SimulationConfig(), out var s);
            s.Employees[0].Morale = 140;
            var serializer = new JsonSaveSerializer();
            string json = serializer.Serialize(new SaveGame { State = s });
            Assert.Throws<SaveFormatException>(() => serializer.Deserialize(json));
        }
    }

    internal static class PeopleTestTime
    {
        public static GameTime Now(this GameState s) => new GameTime(s.NowMinutes);
        public static bool IsLastDayOfMonth(this GameTime t) => t.ToDateTime().AddDays(1).Month != t.ToDateTime().Month;
    }
}
