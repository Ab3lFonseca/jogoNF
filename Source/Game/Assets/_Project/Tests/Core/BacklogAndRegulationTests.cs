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
    /// <summary>Backlog contínuo, prioridade, Nota Técnica, satisfação, churn e migração do save v1 → v2.</summary>
    public class BacklogAndRegulationTests
    {
        /// <summary>Estado com produto já no mercado, backlog inicial concluído e N clientes.</summary>
        private static GameState MarketReadyState(SimulationConfig config, int clients, int founderSkill = 40, ulong seed = 7)
        {
            var state = NewGameFactory.Create(config, seed, "Fiscal Tech", "Fundador");
            state.Product.IsMarketReady = true;
            foreach (var t in state.Tasks) { t.Status = TaskStatus.Done; t.Progress = t.EffortPoints; }
            state.Employees[0].Skill = founderSkill;
            for (int i = 0; i < clients; i++)
            {
                state.Clients.Add(new ClientState
                {
                    Id = state.AllocateId(),
                    Name = "Cliente " + i,
                    MonthlyFeeCents = Money.FromReais(200).Cents,
                    SignedAtMinutes = 0,
                });
            }
            return state;
        }

        /// <summary>Configuração sem ruído: sem bugs, sem pedidos e sem churn base, para isolar o fisco.</summary>
        private static SimulationConfig QuietConfig()
        {
            return new SimulationConfig
            {
                BugBaseDailyChance = 0,
                BugChancePerClient = 0,
                ClientRequestMonthlyChance = 0,
                BaseMonthlyChurnChance = 0,
                BaseDailyLeadChance = 0,
                LeadChancePerReputation = 0, ReferralLeadsPerSatisfiedClient = 0,
            };
        }

        private static SimulationConfig FastNoteConfig(int leadDays, int effort)
        {
            var c = QuietConfig();
            c.TechnicalNoteFirstMinDays = 1;
            c.TechnicalNoteFirstMaxDays = 1;
            c.TechnicalNoteIntervalMinDays = 1000;
            c.TechnicalNoteIntervalMaxDays = 1000;
            c.TechnicalNoteLeadMinDays = leadDays;
            c.TechnicalNoteLeadMaxDays = leadDays;
            c.TechnicalNoteMinEffort = effort;
            c.TechnicalNoteMaxEffort = effort;
            return c;
        }

        [Test]
        public void Worker_PicksHighestPriorityOpenTask_TiesByBacklogOrder()
        {
            var config = QuietConfig();
            var state = MarketReadyState(config, 0);
            var bus = new EventBus(NullSimulationLogger.Instance);
            var low = Backlog.Add(state, bus, new GameTime(0), "a", TaskKind.Feature, 10_000);
            var bugA = Backlog.Add(state, bus, new GameTime(0), "b", TaskKind.Bug, 10_000);
            var bugB = Backlog.Add(state, bus, new GameTime(0), "c", TaskKind.Bug, 10_000);
            var sim = new Simulation(state, config);

            sim.Advance(GameTime.MinutesPerDay + 10 * 60); // segunda 10h

            Assert.That(bugA.AssigneeId, Is.EqualTo(state.Employees[0].Id), "Bug (prioridade 2) antes de feature (1); o mais antigo primeiro.");
            Assert.That(low.AssigneeId, Is.EqualTo(0));
            Assert.That(bugB.AssigneeId, Is.EqualTo(0));
        }

        [Test]
        public void SetTaskPriority_ValidatesAndChangesOrder()
        {
            var config = QuietConfig();
            var state = MarketReadyState(config, 0);
            var bus = new EventBus(NullSimulationLogger.Instance);
            var feature = Backlog.Add(state, bus, new GameTime(0), "a", TaskKind.Feature, 10_000);
            Backlog.Add(state, bus, new GameTime(0), "b", TaskKind.Bug, 10_000);
            var sim = new Simulation(state, config);

            Assert.That(sim.Execute(new SetTaskPriorityCommand(feature.Id, 9)).ErrorCode, Is.EqualTo("task.invalid_priority"));
            Assert.That(sim.Execute(new SetTaskPriorityCommand(999_999, 3)).ErrorCode, Is.EqualTo("task.not_found"));
            Assert.That(sim.Execute(new SetTaskPriorityCommand(feature.Id, 5)).Success, Is.True);

            sim.Advance(GameTime.MinutesPerDay + 10 * 60);
            Assert.That(feature.AssigneeId, Is.EqualTo(state.Employees[0].Id));
        }

        [Test]
        public void Bugs_OnlyAppearAfterLaunch_AndGrowWithClients()
        {
            var config = new SimulationConfig { ClientRequestMonthlyChance = 0, BaseDailyLeadChance = 0, LeadChancePerReputation = 0, ReferralLeadsPerSatisfiedClient = 0 };

            var notLaunched = NewGameFactory.Create(config, 3, "Fiscal Tech", "Fundador");
            notLaunched.Employees[0].Skill = 0; // não lança o MVP
            new Simulation(notLaunched, config).AdvanceDays(60);
            Assert.That(notLaunched.Tasks.Count(t => t.Kind == TaskKind.Bug), Is.Zero);

            var few = MarketReadyState(config, 0, founderSkill: 0, seed: 11);
            var many = MarketReadyState(config, 40, founderSkill: 0, seed: 11);
            new Simulation(few, config).AdvanceDays(90);
            new Simulation(many, config).AdvanceDays(90);
            int bugsFew = few.Tasks.Count(t => t.Kind == TaskKind.Bug);
            int bugsMany = many.Tasks.Count(t => t.Kind == TaskKind.Bug);
            Assert.That(bugsMany, Is.GreaterThan(bugsFew), $"few={bugsFew}, many={bugsMany}");
            Assert.That(many.Tasks.Where(t => t.Kind == TaskKind.Bug).All(t => t.Priority == 2), Is.True);
        }

        [Test]
        public void TechnicalNote_IsPublishedWithCodeDeadlineAndMandatoryTask()
        {
            var config = FastNoteConfig(leadDays: 30, effort: 800);
            var state = MarketReadyState(config, 0, founderSkill: 0);
            var sim = new Simulation(state, config);
            TechnicalNotePublished published = null;
            sim.Events.Subscribe<TechnicalNotePublished>(e => published = e);

            sim.AdvanceDays(3);

            Assert.That(published, Is.Not.Null);
            var note = state.TechnicalNotes.Single();
            Assert.That(note.Code, Is.EqualTo("NT 2027.001"));
            Assert.That(note.EffectiveAtMinutes - note.PublishedAtMinutes, Is.EqualTo(30L * GameTime.MinutesPerDay));
            var task = state.Tasks.Single(t => t.Id == note.TaskId);
            Assert.That(task.Kind, Is.EqualTo(TaskKind.Regulatory));
            Assert.That(task.Priority, Is.EqualTo(3));
            Assert.That(task.EffortPoints, Is.EqualTo(800));
        }

        [Test]
        public void TechnicalNote_EarlyDelivery_GivesReputationBonus()
        {
            var config = FastNoteConfig(leadDays: 60, effort: 100);
            config.Stages.Clear(); // sem a reputação das metas de fase
            var state = MarketReadyState(config, 0, founderSkill: 80);
            int before = state.Reputation;
            var sim = new Simulation(state, config);
            TechnicalNoteDelivered delivered = null;
            sim.Events.Subscribe<TechnicalNoteDelivered>(e => delivered = e);

            sim.AdvanceDays(10);

            Assert.That(delivered, Is.Not.Null);
            Assert.That(delivered.Early, Is.True);
            Assert.That(state.TechnicalNotes.Single().Status, Is.EqualTo(TechnicalNoteStatus.Delivered));
            Assert.That(state.Reputation, Is.EqualTo(before + config.ReputationBonusEarlyDelivery));
        }

        [Test]
        public void TechnicalNote_Missed_CausesRejections_SatisfactionDrop_AndChurn()
        {
            var config = FastNoteConfig(leadDays: 5, effort: 1_000);
            var state = MarketReadyState(config, 20, founderSkill: 0); // ninguém consegue entregar
            int before = state.Reputation;
            var sim = new Simulation(state, config);
            int missed = 0, churned = 0;
            sim.Events.Subscribe<TechnicalNoteMissed>(_ => missed++);
            sim.Events.Subscribe<ClientChurned>(_ => churned++);

            sim.AdvanceDays(70);

            Assert.That(missed, Is.EqualTo(1));
            Assert.That(state.TechnicalNotes.Single().Status, Is.EqualTo(TechnicalNoteStatus.Overdue));
            Assert.That(state.Reputation, Is.LessThan(before - config.ReputationLossOnMiss + 1));
            Assert.That(churned, Is.GreaterThan(0), "Satisfação despencando por rejeições deve gerar churn.");
            Assert.That(state.ChurnedClientsTotal, Is.EqualTo(churned));
            Assert.That(state.Clients.All(c => c.Satisfaction < config.ChurnSatisfactionThreshold), Is.True);
        }

        [Test]
        public void TechnicalNote_LateDelivery_StopsRejections()
        {
            var config = FastNoteConfig(leadDays: 2, effort: 1_000);
            // Sem chamados: com habilidade 0 ninguém os resolveria e o atraso de SLA mascararia a recuperação.
            config.TicketDailyChancePerClient = 0;
            config.TicketExtraChanceWhileNonCompliant = 0;
            var state = MarketReadyState(config, 5, founderSkill: 0);
            var sim = new Simulation(state, config);
            sim.AdvanceDays(6);
            var note = state.TechnicalNotes.Single();
            Assert.That(note.Status, Is.EqualTo(TechnicalNoteStatus.Overdue));

            var task = state.Tasks.Single(t => t.Id == note.TaskId);
            task.Status = TaskStatus.Done; // entrega forçada (como se alguém tivesse terminado)
            task.Progress = task.EffortPoints;
            sim.Advance(1);
            Assert.That(note.Status, Is.EqualTo(TechnicalNoteStatus.DeliveredLate));

            double satisfaction = state.Clients[0].Satisfaction;
            sim.AdvanceDays(5);
            Assert.That(state.Clients[0].Satisfaction, Is.GreaterThan(satisfaction), "Sem rejeições e sem bugs, a satisfação volta a subir.");
        }

        [Test]
        public void ChurnChance_IsBaseAboveThreshold_AndGrowsBelowIt()
        {
            var c = new SimulationConfig();
            Assert.That(CustomerSuccessSystem.ChurnChance(c, 90), Is.EqualTo(c.BaseMonthlyChurnChance).Within(1e-9));
            Assert.That(CustomerSuccessSystem.ChurnChance(c, c.ChurnSatisfactionThreshold), Is.EqualTo(c.BaseMonthlyChurnChance).Within(1e-9));
            Assert.That(CustomerSuccessSystem.ChurnChance(c, 0), Is.EqualTo(c.BaseMonthlyChurnChance + c.MaxExtraMonthlyChurnChance).Within(1e-9));
            Assert.That(CustomerSuccessSystem.ChurnChance(c, 30), Is.GreaterThan(CustomerSuccessSystem.ChurnChance(c, 50)));
        }

        [Test]
        public void ChurnedClient_DoesNotPayTheClosedMonth()
        {
            var config = QuietConfig();
            config.BaseMonthlyChurnChance = 1.0; // todo mundo cancela no fechamento
            config.MaxExtraMonthlyChurnChance = 0;
            var state = MarketReadyState(config, 3, founderSkill: 0);
            var sim = new Simulation(state, config);
            MonthClosed closed = null;
            sim.Events.Subscribe<MonthClosed>(e => closed = e);

            sim.AdvanceDays(29); // fecha janeiro em 01/02

            Assert.That(closed, Is.Not.Null);
            Assert.That(closed.Revenue, Is.EqualTo(Money.Zero));
            Assert.That(state.Clients, Is.Empty);
        }

        [Test]
        public void ClientRequests_FollowCatalogOrder_AndDeliveryRaisesSatisfaction()
        {
            var config = QuietConfig();
            config.ClientRequestMonthlyChance = 1.0;
            var state = MarketReadyState(config, 5, founderSkill: 0);
            var sim = new Simulation(state, config);

            sim.AdvanceDays(29); // 01/02: primeiro pedido
            var request = state.Tasks.Single(t => t.IsClientRequest);
            Assert.That(request.DefinitionId, Is.EqualTo(config.ClientRequestPool[0].Id));
            Assert.That(request.UnlocksFeature, Is.EqualTo(config.ClientRequestPool[0].UnlocksFeature));

            foreach (var c in state.Clients) c.Satisfaction = 50;
            state.Employees[0].Skill = 100;
            sim.AdvanceDays(14);
            Assert.That(request.Status, Is.EqualTo(TaskStatus.Done));
            Assert.That(state.Clients.All(c => c.Satisfaction >= 50 + config.SatisfactionBonusPerClientRequest), Is.True);
            Assert.That(state.Product.Features, Does.Contain(config.ClientRequestPool[0].UnlocksFeature));
        }

        /// <summary>Save real do esquema v1, como a versão 0.1.0 (Fase 0) gravava.</summary>
        private const string SaveV1 = @"{
  ""SchemaVersion"": 1,
  ""GameVersion"": ""0.1.0"",
  ""SavedAtUtc"": ""2026-12-20T03:00:00.0000000Z"",
  ""State"": {
    ""CompanyName"": ""Fiscal Tech"",
    ""NowMinutes"": 129600,
    ""RngState"": 1234567890123,
    ""NextId"": 7,
    ""CashCents"": 1500000,
    ""Reputation"": 16,
    ""ConsecutiveNegativeMonths"": 0,
    ""IsBankrupt"": false,
    ""Product"": { ""Name"": ""emissor_nfe"", ""Version"": 3, ""IsMarketReady"": true,
                   ""Features"": [ ""nfe.emissao_autorizacao"", ""nfe.danfe_pdf"", ""nfe.cancelamento"" ] },
    ""Employees"": [ { ""Id"": 1, ""Name"": ""Fundador"", ""IsFounder"": true, ""Skill"": 40, ""Energy"": 80.5,
                       ""MonthlySalaryCents"": 300000, ""CurrentTaskId"": 0 } ],
    ""Tasks"": [
      { ""Id"": 2, ""DefinitionId"": ""nfe.mvp"", ""Kind"": ""Feature"", ""Status"": ""Done"", ""EffortPoints"": 3000.0,
        ""Progress"": 3000.0, ""AssigneeId"": 0, ""UnlocksFeature"": ""nfe.emissao_autorizacao"", ""MakesProductMarketReady"": true },
      { ""Id"": 3, ""DefinitionId"": ""bug.antigo"", ""Kind"": ""Bug"", ""Status"": ""Open"", ""EffortPoints"": 100.0,
        ""Progress"": 0.0, ""AssigneeId"": 0, ""UnlocksFeature"": """", ""MakesProductMarketReady"": false }
    ],
    ""Clients"": [ { ""Id"": 5, ""Name"": ""Mercado Boa Vista Ltda"", ""MonthlyFeeCents"": 20000, ""SignedAtMinutes"": 50000 } ]
  }
}";

        [Test]
        public void SaveV1_IsMigratedToV2_AndKeepsPlaying()
        {
            var save = new JsonSaveSerializer().Deserialize(SaveV1);

            Assert.That(save.SchemaVersion, Is.EqualTo(SaveGame.CurrentSchemaVersion));
            var s = save.State;
            Assert.That(s.Clients.Single().Satisfaction, Is.EqualTo(ClientDefaults.InitialSatisfaction));
            Assert.That(s.Tasks.Single(t => t.Id == 2).Priority, Is.EqualTo(1));
            Assert.That(s.Tasks.Single(t => t.Id == 3).Priority, Is.EqualTo(2));
            Assert.That(s.TechnicalNotes, Is.Empty);
            Assert.That(s.NextTechnicalNoteAtMinutes, Is.Zero);
            Assert.That(s.ChurnedClientsTotal, Is.Zero);

            var config = new SimulationConfig();
            var sim = new Simulation(s, config);
            sim.AdvanceDays(200);
            Assert.That(s.TechnicalNotes, Is.Not.Empty, "Save migrado passa a receber Notas Técnicas.");
        }

        [Test]
        public void Deserialize_RejectsSatisfactionOutOfRange()
        {
            var config = new SimulationConfig();
            var state = MarketReadyState(config, 1);
            state.Clients[0].Satisfaction = 150;
            var serializer = new JsonSaveSerializer();
            string json = serializer.Serialize(new SaveGame { State = state });
            Assert.Throws<SaveFormatException>(() => serializer.Deserialize(json));
        }
    }
}
