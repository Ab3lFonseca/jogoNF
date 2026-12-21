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
    /// <summary>Projetos internos de operação (esquema v6): custo, conclusão, efeitos e relatório de retorno.</summary>
    public class OperationProjectsTests
    {
        private const long Rich = 10_000_000_00;

        private static Simulation MarketReady(SimulationConfig config, out GameState state, int clients = 0)
        {
            state = NewGameFactory.Create(config, 33, "Fiscal Tech", "Fundador");
            state.Product.IsMarketReady = true;
            state.CashCents = Rich;
            foreach (var t in state.Tasks) { t.Status = TaskStatus.Done; t.Progress = t.EffortPoints; t.CompletedAtMinutes = 1; }
            for (int i = 0; i < clients; i++)
                state.Clients.Add(new ClientState { Id = state.AllocateId(), Name = "C" + i, MonthlyFeeCents = 200_00, SignedAtMinutes = 0 });
            return new Simulation(state, config);
        }

        private static SimulationConfig Quiet() => new SimulationConfig
        {
            BaseDailyLeadChance = 0,
            LeadChancePerReputation = 0, ReferralLeadsPerSatisfiedClient = 0,
            BugBaseDailyChance = 0,
            BugChancePerClient = 0,
            TicketDailyChancePerClient = 0,
            ClientRequestMonthlyChance = 0,
            TechnicalNoteFirstMinDays = 900,
            TechnicalNoteFirstMaxDays = 900,
        };

        private static OperationProjectDefinition P(SimulationConfig c, string id) => Operations.Find(c, id);

        [Test]
        public void Start_ChargesCash_CreatesTask_AndRespectsRequirements()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            Assert.That(sim.Execute(new StartOperationProjectCommand("ops.nao_existe")).ErrorCode, Is.EqualTo("project.unknown"));
            Assert.That(sim.Execute(new StartOperationProjectCommand("ops.portal_cliente")).ErrorCode, Is.EqualTo("project.office_required"));
            s.OfficeTier = 1;
            Assert.That(sim.Execute(new StartOperationProjectCommand("ops.portal_cliente")).ErrorCode, Is.EqualTo("project.requires_other"));

            var kb = P(config, "ops.base_conhecimento");
            var started = new List<OperationProjectStarted>();
            sim.Events.Subscribe<OperationProjectStarted>(started.Add);
            Assert.That(sim.Execute(new StartOperationProjectCommand(kb.Id)).Success, Is.True);
            Assert.That(s.CashCents, Is.EqualTo(Rich - kb.CostCents));
            var task = s.Tasks.Single(t => t.DefinitionId == kb.Id);
            Assert.That(task.EffortPoints, Is.EqualTo(kb.DevelopmentEffort));
            Assert.That(task.UnlocksFeature, Is.Null.Or.Empty, "Projeto interno não é feature do produto.");
            Assert.That(started.Single().TaskId, Is.EqualTo(task.Id));
            Assert.That(sim.Execute(new StartOperationProjectCommand(kb.Id)).ErrorCode, Is.EqualTo("project.in_development"));

            s.CashCents = 0;
            Assert.That(sim.Execute(new StartOperationProjectCommand("ops.testes_automatizados")).ErrorCode, Is.EqualTo("cash.insufficient"));
        }

        [Test]
        public void Start_RequiresProductOnMarket()
        {
            var config = Quiet();
            var state = NewGameFactory.Create(config, 1, "X", "F");
            var sim = new Simulation(state, config);
            state.CashCents = Rich;
            Assert.That(sim.Execute(new StartOperationProjectCommand("ops.base_conhecimento")).ErrorCode, Is.EqualTo("product.not_ready"));
        }

        [Test]
        public void FinishingTheTask_CompletesProject_WithoutTouchingProductFeatures()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            int features = s.Product.Features.Count;
            int version = s.Product.Version;
            sim.Execute(new StartOperationProjectCommand("ops.base_conhecimento"));
            var task = s.Tasks.Single(t => t.DefinitionId == "ops.base_conhecimento");
            task.Progress = task.EffortPoints - 0.01;
            var completed = new List<OperationProjectCompleted>();
            sim.Events.Subscribe<OperationProjectCompleted>(completed.Add);

            sim.Advance(9 * 60 + 5); // segunda, começo do expediente

            Assert.That(task.Status, Is.EqualTo(TaskStatus.Done));
            Assert.That(s.CompletedProjects, Is.EqualTo(new[] { "ops.base_conhecimento" }));
            Assert.That(completed.Single().ProjectId, Is.EqualTo("ops.base_conhecimento"));
            Assert.That(s.Product.Features.Count, Is.EqualTo(features), "Ferramenta interna não aumenta o esforço das NTs.");
            Assert.That(s.Product.Version, Is.EqualTo(version));
            Assert.That(sim.Execute(new StartOperationProjectCommand("ops.base_conhecimento")).ErrorCode, Is.EqualTo("project.done"));
        }

        [Test]
        public void Effects_CombineByProductAndSum()
        {
            var config = new SimulationConfig();
            var s = NewGameFactory.Create(config, 1, "X", "F");
            Assert.That(Operations.Effects(config, s).TicketFactor, Is.EqualTo(1.0));
            s.CompletedProjects.AddRange(new[] { "ops.base_conhecimento", "ops.portal_cliente", "ops.acompanhamento_fiscal", "ops.monitoramento" });
            var e = Operations.Effects(config, s);
            Assert.That(e.TicketFactor, Is.EqualTo(0.80 * 0.85).Within(1e-12));
            Assert.That(e.NoteExtraLeadDays, Is.EqualTo(20));
            Assert.That(e.MonthlyCostCents, Is.EqualTo(1_200_00 + 600_00 + 300_00));
            Assert.That(e.IncidentChanceFactor, Is.EqualTo(0.5));
        }

        [Test]
        public void KnowledgeBase_ReducesTickets_LoadAndRecordsAvoidedTickets()
        {
            var config = Quiet();
            config.TicketDailyChancePerClient = 0.05;
            var sim = MarketReady(config, out var s, clients: 40);
            var kb = P(config, "ops.base_conhecimento");
            double demandBefore = Workload.WeeklyDemand(config, s, s.Clients.Count);
            double estimate = Operations.EstimatedWeeklyPointsSaved(config, s, kb);
            double expected = 7 * 0.05 * 40 * 0.2 * Operations.AverageTicketEffort(config);
            Assert.That(estimate, Is.EqualTo(expected).Within(1e-6));

            Operations.Complete(s, kb.Id);
            Assert.That(Workload.WeeklyDemand(config, s, s.Clients.Count), Is.EqualTo(demandBefore - expected).Within(1e-6));
            Assert.That(Operations.EstimatedWeeklyPointsSaved(config, s, kb), Is.Zero.Within(1e-9), "Já concluído: nada a mais a ganhar.");

            sim.AdvanceDays(1);
            var month = s.Operations.ThisMonth;
            Assert.That(month.TicketsAvoided, Is.EqualTo(0.05 * 0.2 * 40).Within(1e-9));
            Assert.That(month.PointsSaved, Is.EqualTo(month.TicketsAvoided * Operations.AverageTicketEffort(config)).Within(1e-9));
            Assert.That(s.Operations.Total.TicketsAvoided, Is.EqualTo(month.TicketsAvoided).Within(1e-12));
        }

        [Test]
        public void AutomatedTests_ReduceBugChance()
        {
            var config = Quiet();
            config.BugBaseDailyChance = 0.2;
            var sim = MarketReady(config, out var s);
            Operations.Complete(s, "ops.testes_automatizados");
            sim.AdvanceDays(10);
            Assert.That(s.Operations.ThisMonth.BugsAvoided, Is.EqualTo(10 * 0.2 * 0.25).Within(1e-9));
        }

        [Test]
        public void Monitoring_HalvesIncidentChanceAndPenalty()
        {
            var config = Quiet();
            config.InfraIncidentBaseChance = 1;
            config.InfraIncidentMaxChance = 1;
            config.InfraIncidentSatisfactionPenalty = 4;
            config.SatisfactionRecoveryPerDay = 0;
            config.SatisfactionPenaltyPerOpenBugPerDay = 0; // o incidente abre bug; aqui só a queda conta
            var sim = MarketReady(config, out var s, clients: 70); // VPS aguenta 60
            Assert.That(InfrastructureSystem.IncidentChance(config, s), Is.EqualTo(1.0));
            Operations.Complete(s, "ops.monitoramento");
            Assert.That(InfrastructureSystem.IncidentChance(config, s), Is.EqualTo(0.5));
            Assert.That(InfrastructureSystem.RawIncidentChance(config, s), Is.EqualTo(1.0));

            int incidents = 0;
            sim.Events.Subscribe<InfraIncident>(_ => incidents++);
            sim.AdvanceDays(20);
            Assert.That(s.Operations.ThisMonth.IncidentsAvoided, Is.EqualTo(20 * 0.5).Within(1e-9));
            Assert.That(incidents, Is.InRange(3, 17), "Chance de 50% em 20 dias.");
            Assert.That(s.Clients[0].Satisfaction, Is.EqualTo(System.Math.Max(0, 70 - incidents * 2.0)).Within(1e-9), "Cada queda tira 2 em vez de 4.");
        }

        [Test]
        public void FiscalTracking_GivesMoreDaysBeforeTheNoteTakesEffect()
        {
            var config = Quiet();
            config.TechnicalNoteFirstMinDays = 1;
            config.TechnicalNoteFirstMaxDays = 1;
            config.TechnicalNoteLeadMinDays = 30;
            config.TechnicalNoteLeadMaxDays = 30;
            var sim = MarketReady(config, out var s);
            Operations.Complete(s, "ops.acompanhamento_fiscal");
            sim.AdvanceDays(3);
            var note = s.TechnicalNotes.Single();
            Assert.That((note.EffectiveAtMinutes - note.PublishedAtMinutes) / GameTime.MinutesPerDay, Is.EqualTo(50));
            Assert.That(s.Operations.ThisMonth.NoteDaysGained, Is.EqualTo(20));
        }

        [Test]
        public void CiCd_SpeedsUpFeatures_NotSupport_AndAddsReputationPerRelease()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            var feature = Backlog.Add(s, sim.Events, sim.Now, "nfe.cancelamento", TaskKind.Feature, 100_000, unlocksFeature: "nfe.cancelamento");
            sim.Advance(9 * 60 + 60);
            double plain = feature.Progress;

            var config2 = Quiet();
            var sim2 = MarketReady(config2, out var s2);
            Operations.Complete(s2, "ops.ci_cd");
            var feature2 = Backlog.Add(s2, sim2.Events, sim2.Now, "nfe.cancelamento", TaskKind.Feature, 100_000, unlocksFeature: "nfe.cancelamento");
            sim2.Advance(9 * 60 + 60);
            Assert.That(feature2.Progress, Is.EqualTo(plain * 1.15).Within(1e-6));
            Assert.That(s2.Operations.ThisMonth.PointsSaved, Is.EqualTo(plain * 0.15).Within(1e-6));

            int rep = s2.Reputation;
            feature2.Progress = feature2.EffortPoints - 0.01;
            sim2.Advance(1);
            Assert.That(s2.Reputation, Is.EqualTo(System.Math.Min(100, rep + config2.ReputationGainPerRelease + 1)));
        }

        [Test]
        public void Portal_AddsDailySatisfactionRecovery()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s, clients: 1);
            s.Clients[0].Satisfaction = 50;
            Operations.Complete(s, "ops.base_conhecimento");
            Operations.Complete(s, "ops.portal_cliente");
            sim.AdvanceDays(1);
            Assert.That(s.Clients[0].Satisfaction, Is.EqualTo(50 + config.SatisfactionRecoveryPerDay + 0.1).Within(1e-9));
        }

        [Test]
        public void MonthlyToolCosts_EnterProjectionAndClosing_AndReportRollsOver()
        {
            var config = Quiet();
            config.TicketDailyChancePerClient = 0.05;
            var sim = MarketReady(config, out var s, clients: 10);
            long before = FinanceSystem.ProjectedMonthlyCosts(config, s).Cents;
            Operations.Complete(s, "ops.base_conhecimento");
            Operations.Complete(s, "ops.acompanhamento_fiscal");
            long after = FinanceSystem.ProjectedMonthlyCosts(config, s).Cents;
            Assert.That(after - before, Is.EqualTo(1_200_00));

            var closings = new List<MonthClosed>();
            sim.Events.Subscribe<MonthClosed>(closings.Add);
            sim.AdvanceDays(28); // 01/02
            long taxes = closings.Single().Taxes.Cents;
            Assert.That(closings.Single().Expenses.Cents, Is.EqualTo(after + taxes));
            Assert.That(s.Operations.LastMonth.TicketsAvoided, Is.GreaterThan(0), "O mês fechado vira 'último mês'.");
            Assert.That(s.Operations.ThisMonth.TicketsAvoided, Is.LessThan(s.Operations.LastMonth.TicketsAvoided));
            Assert.That(s.Operations.Total.TicketsAvoided,
                Is.EqualTo(s.Operations.LastMonth.TicketsAvoided + s.Operations.ThisMonth.TicketsAvoided).Within(1e-9));
        }

        [Test]
        public void Save_RoundTripsProjectsAndReport()
        {
            var config = Quiet();
            config.TicketDailyChancePerClient = 0.05;
            var sim = MarketReady(config, out var s, clients: 5);
            Operations.Complete(s, "ops.base_conhecimento");
            sim.Execute(new StartOperationProjectCommand("ops.testes_automatizados"));
            sim.AdvanceDays(2);

            var serializer = new JsonSaveSerializer();
            var loaded = serializer.Deserialize(serializer.Serialize(new SaveGame { State = s })).State;
            Assert.That(loaded.CompletedProjects, Is.EqualTo(new[] { "ops.base_conhecimento" }));
            Assert.That(loaded.Tasks.Any(t => t.DefinitionId == "ops.testes_automatizados" && t.Status != TaskStatus.Done), Is.True);
            Assert.That(loaded.Operations.ThisMonth.TicketsAvoided, Is.EqualTo(s.Operations.ThisMonth.TicketsAvoided).Within(1e-9));
            Assert.That(loaded.Operations.Total.PointsSaved, Is.EqualTo(s.Operations.Total.PointsSaved).Within(1e-9));
        }

        private const string SaveV5 = @"{
  ""SchemaVersion"": 5,
  ""GameVersion"": ""0.1.0"",
  ""SavedAtUtc"": ""2026-12-20T06:00:00.0000000Z"",
  ""State"": {
    ""CompanyName"": ""Fiscal Tech"", ""NowMinutes"": 400000, ""RngState"": 77777, ""NextId"": 20,
    ""CashCents"": 6000000, ""Reputation"": 30, ""ConsecutiveNegativeMonths"": 0, ""IsBankrupt"": false,
    ""Product"": { ""Name"": ""emissor_nfe"", ""Version"": 3, ""IsMarketReady"": true, ""Features"": [ ""nfe.emissao_autorizacao"" ] },
    ""Employees"": [
      { ""Id"": 1, ""Name"": ""Fundador"", ""IsFounder"": true, ""Skill"": 46, ""Energy"": 90.0, ""MonthlySalaryCents"": 300000, ""CurrentTaskId"": 0,
        ""HiredAtMinutes"": 0, ""LastTrainedAtMinutes"": -1, ""IsIntern"": false, ""ContractEndsAtMinutes"": 0 }
    ],
    ""Tasks"": [],
    ""Clients"": [ { ""Id"": 5, ""Name"": ""Mercado Central ME"", ""MonthlyFeeCents"": 25000, ""SignedAtMinutes"": 50000, ""Satisfaction"": 72.0, ""AddOns"": [] } ],
    ""TechnicalNotes"": [], ""NextTechnicalNoteAtMinutes"": 450000, ""ChurnedClientsTotal"": 0,
    ""OfficeTier"": 0, ""Candidates"": [], ""InfraLevel"": 0, ""MarketingCampaignId"": """", ""MarketingEndsAtMinutes"": 0,
    ""FounderFocus"": ""Support"", ""MonthlySignupLimit"": 4, ""SignupsThisMonth"": 1, ""WaitlistCount"": 2, ""WaitlistLostAccumulator"": 1,
    ""LoanBalanceCents"": 0, ""LoanInstallmentCents"": 0, ""LoanInstallmentsLeft"": 0
  }
}";

        [Test]
        public void SaveV5_IsMigratedToV6_AndKeepsPlaying()
        {
            var save = new JsonSaveSerializer().Deserialize(SaveV5);
            Assert.That(save.SchemaVersion, Is.EqualTo(SaveGame.CurrentSchemaVersion));
            var s = save.State;
            Assert.That(s.CompletedProjects, Is.Empty);
            Assert.That(s.Operations.Total.PointsSaved, Is.Zero);
            Assert.That(s.FounderFocus, Is.EqualTo(FounderFocus.Support), "Campos da v5 preservados.");
            Assert.That(s.MonthlySignupLimit, Is.EqualTo(4));

            var sim = new Simulation(s, new SimulationConfig());
            Assert.That(sim.Execute(new StartOperationProjectCommand("ops.base_conhecimento")).Success, Is.True);
            sim.AdvanceDays(5);
            Assert.That(sim.IsGameOver, Is.False);
        }

        [Test]
        public void Deserialize_RejectsMissingOperations()
        {
            var config = new SimulationConfig();
            var state = NewGameFactory.Create(config, 1, "X", "F");
            state.Operations = null;
            var serializer = new JsonSaveSerializer();
            Assert.Throws<SaveFormatException>(() => serializer.Deserialize(serializer.Serialize(new SaveGame { State = state })));
        }
    }
}
