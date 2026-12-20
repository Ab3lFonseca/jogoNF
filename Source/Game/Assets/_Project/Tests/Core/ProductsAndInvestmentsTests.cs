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
    /// <summary>Linhas de produto, marketing, treinamento e infraestrutura (esquema v4).</summary>
    public class ProductsAndInvestmentsTests
    {
        private const long Rich = 10_000_000_00;

        /// <summary>Campanha com o produto no mercado e o backlog inicial concluído.</summary>
        private static Simulation MarketReady(SimulationConfig config, out GameState state, int clients = 0, double satisfaction = 80)
        {
            state = NewGameFactory.Create(config, 11, "Fiscal Tech", "Fundador");
            state.Product.IsMarketReady = true;
            foreach (var t in state.Tasks) { t.Status = TaskStatus.Done; t.Progress = t.EffortPoints; t.CompletedAtMinutes = 1; }
            for (int i = 0; i < clients; i++)
                state.Clients.Add(new ClientState { Id = state.AllocateId(), Name = "C" + i, MonthlyFeeCents = 200_00, SignedAtMinutes = 0, Satisfaction = satisfaction });
            return new Simulation(state, config);
        }

        private static SimulationConfig QuietConfig()
        {
            // Sem aquisição, bugs, chamados nem NTs: isola o mecanismo testado.
            return new SimulationConfig
            {
                BaseDailyLeadChance = 0,
                LeadChancePerReputation = 0,
                BugBaseDailyChance = 0,
                BugChancePerClient = 0,
                TicketDailyChancePerClient = 0,
                TechnicalNoteFirstMinDays = 900,
                TechnicalNoteFirstMaxDays = 900,
            };
        }

        [Test]
        public void StartProductLine_RequiresMarketOfficeAndCash()
        {
            var config = QuietConfig();
            var fresh = new Simulation(NewGameFactory.Create(config, 1, "X", "F"), config);
            Assert.That(fresh.Execute(new StartProductLineCommand("linha.nfce")).ErrorCode, Is.EqualTo("product.not_ready"));

            var sim = MarketReady(config, out var s);
            Assert.That(sim.Execute(new StartProductLineCommand("linha.inexistente")).ErrorCode, Is.EqualTo("line.unknown"));
            Assert.That(sim.Execute(new StartProductLineCommand("linha.nfce")).ErrorCode, Is.EqualTo("line.office_required"));

            s.OfficeTier = 1;
            s.CashCents = 0;
            Assert.That(sim.Execute(new StartProductLineCommand("linha.nfce")).ErrorCode, Is.EqualTo("cash.insufficient"));

            s.CashCents = Rich;
            var line = ProductLines.Find(config, "linha.nfce");
            Assert.That(sim.Execute(new StartProductLineCommand("linha.nfce")).Success, Is.True);
            Assert.That(s.CashCents, Is.EqualTo(Rich - line.LaunchCostCents));
            var task = s.Tasks.Single(t => t.DefinitionId == "linha.nfce");
            Assert.That(task.Kind, Is.EqualTo(TaskKind.Feature));
            Assert.That(task.UnlocksFeature, Is.EqualTo("linha.nfce"));
            Assert.That(task.EffortPoints, Is.EqualTo(line.DevelopmentEffort));
            Assert.That(sim.Execute(new StartProductLineCommand("linha.nfce")).ErrorCode, Is.EqualTo("line.in_development"));
        }

        [Test]
        public void ProductLine_LaunchesOnCompletion_AndUnlocksDependentLine()
        {
            var config = QuietConfig();
            var sim = MarketReady(config, out var s);
            s.OfficeTier = 2;
            s.CashCents = Rich;
            Assert.That(sim.Execute(new StartProductLineCommand("linha.mdfe")).ErrorCode, Is.EqualTo("line.requires_other"));

            var released = new List<string>();
            sim.Events.Subscribe<FeatureReleased>(e => released.Add(e.FeatureId));
            Assert.That(sim.Execute(new StartProductLineCommand("linha.cte")).Success, Is.True);
            s.Tasks.Single(t => t.DefinitionId == "linha.cte").EffortPoints = 1; // termina no primeiro minuto de trabalho
            sim.AdvanceDays(2);

            Assert.That(ProductLines.IsLaunched(s, "linha.cte"), Is.True);
            Assert.That(released, Does.Contain("linha.cte"));
            Assert.That(sim.Execute(new StartProductLineCommand("linha.cte")).ErrorCode, Is.EqualTo("line.already_launched"));
            Assert.That(sim.Execute(new StartProductLineCommand("linha.mdfe")).Success, Is.True);
        }

        [Test]
        public void LaunchedLine_IsSoldToNewClients_AndAdoptedBySatisfiedOnes()
        {
            var config = QuietConfig();
            config.BaseDailyLeadChance = 1;
            config.AddOnChanceAtSigning = 1;
            config.AddOnDailyAdoptionChance = 1;
            var sim = MarketReady(config, out var s, clients: 2);
            s.Clients[1].Satisfaction = 30; // insatisfeito não compra módulo
            s.Product.Features.Add("linha.nfce");
            var line = ProductLines.Find(config, "linha.nfce");
            int existing = s.Clients.Count;

            sim.AdvanceDays(1);

            Assert.That(s.Clients[0].AddOns, Does.Contain("linha.nfce"));
            Assert.That(s.Clients[0].MonthlyFeeCents, Is.EqualTo(200_00 + line.AddOnFeeCents));
            Assert.That(s.Clients[1].AddOns, Is.Empty);
            Assert.That(s.Clients[1].MonthlyFeeCents, Is.EqualTo(200_00));
            var signed = s.Clients.Skip(existing).ToList();
            Assert.That(signed, Is.Not.Empty);
            Assert.That(signed.All(c => c.AddOns.Contains("linha.nfce") && c.MonthlyFeeCents >= config.MinClientMonthlyFeeCents + line.AddOnFeeCents), Is.True);
            Assert.That(ProductLines.Adopt(s.Clients[0], line), Is.False, "Adoção é idempotente.");
        }

        [Test]
        public void Marketing_AddsLeadsWhileActive_ThenExpires()
        {
            var config = QuietConfig();
            var digital = config.MarketingCampaigns.Single(c => c.Id == "mkt.digital");
            digital.ExtraLeadsPerDay = 2;
            digital.DurationDays = 3;

            var fresh = new Simulation(NewGameFactory.Create(config, 1, "X", "F"), config);
            Assert.That(fresh.Execute(new LaunchMarketingCommand("mkt.digital")).ErrorCode, Is.EqualTo("product.not_ready"));

            var sim = MarketReady(config, out var s);
            s.CashCents = Rich;
            Assert.That(sim.Execute(new LaunchMarketingCommand("mkt.nada")).ErrorCode, Is.EqualTo("campaign.unknown"));
            Assert.That(sim.Execute(new LaunchMarketingCommand("mkt.digital")).Success, Is.True);
            Assert.That(s.CashCents, Is.EqualTo(Rich - digital.CostCents));
            Assert.That(sim.Execute(new LaunchMarketingCommand("mkt.feira")).ErrorCode, Is.EqualTo("campaign.active"));

            int signed = 0;
            bool ended = false;
            int signedAfterEnd = 0;
            sim.Events.Subscribe<ClientSigned>(_ => { signed++; if (ended) signedAfterEnd++; });
            sim.Events.Subscribe<MarketingCampaignEnded>(_ => ended = true);
            sim.AdvanceDays(10);

            Assert.That(ended, Is.True);
            Assert.That(signed, Is.InRange(4, 6), "2 por dia durante a campanha (2 ou 3 viradas de dia).");
            Assert.That(signed % 2, Is.Zero);
            Assert.That(signedAfterEnd, Is.Zero);
            Assert.That(s.MarketingCampaignId, Is.Empty);

            int rep = s.Reputation;
            Assert.That(sim.Execute(new LaunchMarketingCommand("mkt.feira")).Success, Is.True);
            Assert.That(s.Reputation, Is.EqualTo(rep + config.MarketingCampaigns.Single(c => c.Id == "mkt.feira").ReputationGain));
        }

        [Test]
        public void Training_RaisesSkill_WithCooldownAndCap()
        {
            var config = QuietConfig();
            var sim = MarketReady(config, out var s);
            s.CashCents = Rich;
            var founder = s.Employees[0];
            int skill = founder.Skill;

            Assert.That(sim.Execute(new TrainEmployeeCommand(999)).ErrorCode, Is.EqualTo("employee.not_found"));
            Assert.That(sim.Execute(new TrainEmployeeCommand(founder.Id)).Success, Is.True);
            Assert.That(founder.Skill, Is.EqualTo(skill + config.TrainingSkillGain));
            Assert.That(s.CashCents, Is.EqualTo(Rich - config.TrainingCostCents));
            Assert.That(sim.Execute(new TrainEmployeeCommand(founder.Id)).ErrorCode, Is.EqualTo("training.cooldown"));

            sim.AdvanceDays(config.TrainingCooldownDays);
            Assert.That(sim.CanTrainNow(founder), Is.True);
            founder.Skill = 98;
            Assert.That(sim.Execute(new TrainEmployeeCommand(founder.Id)).Success, Is.True);
            Assert.That(founder.Skill, Is.EqualTo(100), "Habilidade tem teto 100.");
            sim.AdvanceDays(config.TrainingCooldownDays);
            Assert.That(sim.Execute(new TrainEmployeeCommand(founder.Id)).ErrorCode, Is.EqualTo("employee.max_skill"));
        }

        [Test]
        public void Infrastructure_OverloadCausesIncidents_UpgradeFixesIt_AndCostsMonthly()
        {
            var config = QuietConfig();
            config.InfraIncidentBaseChance = 1;
            config.InfraIncidentMaxChance = 1;
            int capacity = config.InfraLevels[0].ClientCapacity;
            var sim = MarketReady(config, out var s, clients: capacity + 1, satisfaction: 80);
            s.CashCents = Rich;
            var incidents = new List<InfraIncident>();
            sim.Events.Subscribe<InfraIncident>(incidents.Add);

            sim.AdvanceDays(1);
            Assert.That(incidents.Count, Is.EqualTo(1));
            Assert.That(s.Tasks.Any(t => t.DefinitionId == InfrastructureSystem.IncidentId && t.Kind == TaskKind.Bug), Is.True);
            Assert.That(s.Clients.Average(c => c.Satisfaction), Is.LessThan(80));

            long before = FinanceSystem.ProjectedMonthlyCosts(config, s).Cents;
            Assert.That(sim.Execute(new UpgradeInfraCommand()).Success, Is.True);
            Assert.That(s.InfraLevel, Is.EqualTo(1));
            Assert.That(InfrastructureSystem.IncidentChance(config, s), Is.Zero);
            Assert.That(FinanceSystem.ProjectedMonthlyCosts(config, s).Cents - before,
                Is.EqualTo(config.InfraLevels[1].MonthlyCostCents - config.InfraLevels[0].MonthlyCostCents));
            sim.AdvanceDays(3);
            Assert.That(incidents.Count, Is.EqualTo(1), "Dentro da capacidade, sem incidentes.");

            while (s.InfraLevel < config.InfraLevels.Count - 1) Assert.That(sim.Execute(new UpgradeInfraCommand()).Success, Is.True);
            Assert.That(sim.Execute(new UpgradeInfraCommand()).ErrorCode, Is.EqualTo("infra.max_level"));
        }

        [Test]
        public void Config_RejectsBrokenProductLines()
        {
            var dup = new SimulationConfig();
            dup.ProductLines.Add(new ProductLineDefinition("linha.nfce", 0, null, 10, 0, 0, 0));
            Assert.Throws<InvalidOperationException>(dup.Validate);

            var orphan = new SimulationConfig();
            orphan.ProductLines.Add(new ProductLineDefinition("linha.x", 0, "linha.naoexiste", 10, 0, 0, 0));
            Assert.Throws<InvalidOperationException>(orphan.Validate);
        }

        [Test]
        public void Save_RoundTripsV4Fields()
        {
            var config = new SimulationConfig();
            var sim = MarketReady(config, out var s, clients: 1);
            s.Clients[0].AddOns.Add("linha.nfse");
            s.InfraLevel = 2;
            s.MarketingCampaignId = "mkt.contadores";
            s.MarketingEndsAtMinutes = s.NowMinutes + 100;
            s.Employees[0].LastTrainedAtMinutes = 42;

            var serializer = new JsonSaveSerializer();
            var loaded = serializer.Deserialize(serializer.Serialize(new SaveGame { State = s })).State;

            Assert.That(loaded.Clients[0].AddOns, Is.EqualTo(new[] { "linha.nfse" }));
            Assert.That(loaded.InfraLevel, Is.EqualTo(2));
            Assert.That(loaded.MarketingCampaignId, Is.EqualTo("mkt.contadores"));
            Assert.That(loaded.MarketingEndsAtMinutes, Is.EqualTo(s.MarketingEndsAtMinutes));
            Assert.That(loaded.Employees[0].LastTrainedAtMinutes, Is.EqualTo(42));
        }

        private const string SaveV3 = @"{
  ""SchemaVersion"": 3,
  ""GameVersion"": ""0.1.0"",
  ""SavedAtUtc"": ""2026-12-20T05:00:00.0000000Z"",
  ""State"": {
    ""CompanyName"": ""Fiscal Tech"", ""NowMinutes"": 300000, ""RngState"": 123456789, ""NextId"": 12,
    ""CashCents"": 4000000, ""Reputation"": 25, ""ConsecutiveNegativeMonths"": 0, ""IsBankrupt"": false,
    ""Product"": { ""Name"": ""emissor_nfe"", ""Version"": 2, ""IsMarketReady"": true, ""Features"": [ ""nfe.emissao_autorizacao"" ] },
    ""Employees"": [
      { ""Id"": 1, ""Name"": ""Fundador"", ""IsFounder"": true, ""Skill"": 40, ""Energy"": 90.0, ""MonthlySalaryCents"": 300000, ""CurrentTaskId"": 0, ""HiredAtMinutes"": 0 },
      { ""Id"": 7, ""Name"": ""Ana Lima"", ""IsFounder"": false, ""Skill"": 60, ""Energy"": 80.0, ""MonthlySalaryCents"": 560000, ""CurrentTaskId"": 0, ""HiredAtMinutes"": 250000 }
    ],
    ""Tasks"": [
      { ""Id"": 3, ""DefinitionId"": ""suporte.chamado"", ""Kind"": ""Support"", ""Status"": ""Open"", ""EffortPoints"": 60.0, ""Progress"": 0.0,
        ""AssigneeId"": 0, ""UnlocksFeature"": """", ""MakesProductMarketReady"": false, ""Priority"": 2, ""IsClientRequest"": false,
        ""CreatedAtMinutes"": 299000, ""CompletedAtMinutes"": 0, ""ClientId"": 5 }
    ],
    ""Clients"": [ { ""Id"": 5, ""Name"": ""Mercado Central ME"", ""MonthlyFeeCents"": 25000, ""SignedAtMinutes"": 50000, ""Satisfaction"": 72.0 } ],
    ""TechnicalNotes"": [], ""NextTechnicalNoteAtMinutes"": 350000, ""ChurnedClientsTotal"": 0,
    ""OfficeTier"": 1, ""Candidates"": []
  }
}";

        [Test]
        public void SaveV3_IsMigratedToV4_AndKeepsPlaying()
        {
            var save = new JsonSaveSerializer().Deserialize(SaveV3);

            Assert.That(save.SchemaVersion, Is.EqualTo(SaveGame.CurrentSchemaVersion));
            var s = save.State;
            Assert.That(s.InfraLevel, Is.Zero);
            Assert.That(s.MarketingCampaignId, Is.Empty);
            Assert.That(s.MarketingEndsAtMinutes, Is.Zero);
            Assert.That(s.Employees.All(e => e.LastTrainedAtMinutes == EmployeeState.NeverTrained), Is.True);
            Assert.That(s.Clients[0].AddOns, Is.Empty);
            Assert.That(s.Clients[0].MonthlyFeeCents, Is.EqualTo(25_000), "A mensalidade gravada não muda.");
            Assert.That(s.OfficeTier, Is.EqualTo(1));

            var sim = new Simulation(s, new SimulationConfig());
            sim.AdvanceDays(5);
            Assert.That(sim.IsGameOver, Is.False);
        }
    }
}
