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
    /// <summary>Segmentos, planos, canais com custo e atribuição, feiras (esquema v7).</summary>
    public class CommercialTests
    {
        private const long Rich = 10_000_000_00;

        private static Simulation MarketReady(SimulationConfig config, out GameState state, int clients = 0)
        {
            state = NewGameFactory.Create(config, 55, "Fiscal Tech", "Fundador");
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
        };

        private static readonly List<SegmentWeight> Market = new List<SegmentWeight>();

        // ---------- planos ----------

        [Test]
        public void Plans_StartWithDefaults_AndRespectReputationAndLastPlan()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            Assert.That(s.OfferedPlans, Is.EqualTo(new[] { "plano.basico", "plano.pro" }));

            Assert.That(sim.Execute(new SetPlanOfferedCommand("plano.x", true)).ErrorCode, Is.EqualTo("plan.unknown"));
            s.Reputation = 29;
            Assert.That(sim.Execute(new SetPlanOfferedCommand("plano.empresarial", true)).ErrorCode, Is.EqualTo("plan.reputation_required"));
            s.Reputation = 30;
            Assert.That(sim.Execute(new SetPlanOfferedCommand("plano.empresarial", true)).Success, Is.True);
            Assert.That(sim.Execute(new SetPlanOfferedCommand("plano.empresarial", true)).Success, Is.True, "Repetir não duplica.");
            Assert.That(s.OfferedPlans.Count(p => p == "plano.empresarial"), Is.EqualTo(1));

            Assert.That(sim.Execute(new SetPlanOfferedCommand("plano.basico", false)).Success, Is.True);
            Assert.That(sim.Execute(new SetPlanOfferedCommand("plano.pro", false)).Success, Is.True);
            Assert.That(sim.Execute(new SetPlanOfferedCommand("plano.empresarial", false)).ErrorCode, Is.EqualTo("plan.last_offered"));
        }

        [Test]
        public void DroppingTheCheapPlan_BringsFewerClients_PayingMore()
        {
            var config = Quiet();
            MarketReady(config, out var s);
            var (all, feeAll) = Commercial.Conversion(config, s, Market);
            Assert.That(all, Is.EqualTo(1.0).Within(1e-9), "Com o plano mais barato à venda, ninguém desiste por preço.");

            s.OfferedPlans.Remove("plano.basico");
            var (some, feeSome) = Commercial.Conversion(config, s, Market);
            double wantBasic = config.ClientSegments.Sum(g => g.MarketWeight * g.PlanPreferences[0]) / config.ClientSegments.Sum(g => g.MarketWeight);
            Assert.That(some, Is.EqualTo(1 - wantBasic * (1 - config.PlanUpsellAcceptance)).Within(1e-9));
            Assert.That(feeSome, Is.GreaterThan(feeAll));
        }

        [Test]
        public void SampledPlans_MatchExpectedConversion()
        {
            var config = Quiet();
            MarketReady(config, out var s);
            s.OfferedPlans.Remove("plano.basico");
            var rng = new DeterministicRandom(9);
            const int n = 20_000;
            int signed = 0;
            for (int i = 0; i < n; i++)
                if (Commercial.PickPlan(config, s, Commercial.PickSegment(config, Market, rng), rng) != null) signed++;
            Assert.That(signed / (double)n, Is.EqualTo(Commercial.Conversion(config, s, Market).conversion).Within(0.015));
        }

        [Test]
        public void BasicPlan_DoesNotBuyModules_AndTargetSegmentBuysMore()
        {
            var config = Quiet();
            var nfce = ProductLines.Find(config, "linha.nfce");
            double F(string segment, string plan) => Commercial.AddOnFactor(config, new ClientState { SegmentId = segment, PlanId = plan }, nfce);
            Assert.That(F("seg.varejo", "plano.basico"), Is.Zero);
            Assert.That(F("seg.varejo", "plano.pro"), Is.EqualTo(config.AddOnFactorTargetSegment));
            Assert.That(F("seg.industria", "plano.pro"), Is.EqualTo(config.AddOnFactorOtherSegment));
        }

        [Test]
        public void SegmentAndPlan_ChangeSupportLoad()
        {
            var config = Quiet();
            config.TicketDailyChancePerClient = 0.02;
            var sim = MarketReady(config, out var s, clients: 50);
            double neutral = Workload.WeeklyDemand(config, s, 50);
            foreach (var c in s.Clients) { c.SegmentId = "seg.industria"; c.PlanId = "plano.empresarial"; }
            double heavy = Workload.WeeklyDemand(config, s, 50);
            double factor = Commercial.Segment(config, "seg.industria").TicketFactor * Commercial.Plan(config, "plano.empresarial").TicketFactor;
            double tickets = 7 * 0.02 * 50 * Operations.AverageTicketEffort(config);
            Assert.That(heavy - neutral, Is.EqualTo(tickets * (factor - 1)).Within(1e-6));

            int opened = 0;
            sim.Events.Subscribe<TaskCreated>(e => { if (e.Kind == TaskKind.Support) opened++; });
            sim.AdvanceDays(200);
            Assert.That(opened, Is.EqualTo(200 * 50 * 0.02 * factor).Within(15).Percent, "Os sorteios seguem a mesma conta do medidor.");
        }

        [Test]
        public void EnterpriseClient_SuffersMoreFromLateTickets()
        {
            var config = Quiet();
            config.SatisfactionRecoveryPerDay = 0;
            var sim = MarketReady(config, out var s, clients: 2);
            s.Clients[1].PlanId = "plano.empresarial";
            s.Employees[0].Skill = 1; // ninguém dá conta
            foreach (var c in s.Clients)
                Backlog.Add(s, sim.Events, sim.Now, BacklogGenerationSystem.TicketId, TaskKind.Support, 100_000, clientId: c.Id);
            sim.AdvanceDays(config.SupportSlaDays + 3);
            double proLoss = 70 - s.Clients[0].Satisfaction, enterpriseLoss = 70 - s.Clients[1].Satisfaction;
            Assert.That(proLoss, Is.GreaterThan(0));
            Assert.That(enterpriseLoss, Is.EqualTo(proLoss * 1.6).Within(1e-9));
        }

        // ---------- canais ----------

        [Test]
        public void Ads_HaveDiminishingReturns_AndAreChargedPerDay()
        {
            var config = Quiet();
            var fresh = new Simulation(NewGameFactory.Create(config, 1, "X", "F"), config);
            Assert.That(fresh.Execute(new SetAdBudgetCommand(1)).ErrorCode, Is.EqualTo("product.not_ready"));

            double previousCac = 0;
            for (int i = 1; i < config.AdMonthlyBudgetsCents.Count; i++)
            {
                double cac = config.AdMonthlyBudgetsCents[i] / (Commercial.AdLeadsPerDay(config, i) * 30);
                Assert.That(cac, Is.GreaterThan(previousCac));
                previousCac = cac;
            }

            config.AdMaxLeadsPerDay = 0; // só o custo interessa aqui
            var sim = MarketReady(config, out var s);
            Assert.That(sim.Execute(new SetAdBudgetCommand(99)).ErrorCode, Is.EqualTo("ads.invalid_level"));
            long costs = FinanceSystem.ProjectedMonthlyCosts(config, s).Cents;
            Assert.That(sim.Execute(new SetAdBudgetCommand(2)).Success, Is.True);
            Assert.That(FinanceSystem.ProjectedMonthlyCosts(config, s).Cents - costs, Is.EqualTo(3_000_00));

            Money expenses = Money.Zero;
            sim.Events.Subscribe<MonthClosed>(e => expenses = e.Expenses);
            sim.AdvanceDays(10);
            sim.Execute(new SetAdBudgetCommand(0));
            Assert.That(s.MarketingAccruedCents, Is.EqualTo(10 * 100_00));
            sim.AdvanceDays(18); // 01/02
            Assert.That(expenses.Cents, Is.EqualTo(costs + 1_000_00), "Desligar antes do fechamento não apaga os dias usados.");
            Assert.That(s.MarketingAccruedCents, Is.Zero);
            var stats = Commercial.FindStats(s, Commercial.Ads);
            Assert.That(stats.SpentTotalCents, Is.EqualTo(1_000_00));
            Assert.That(stats.SpentLastMonthCents, Is.EqualTo(1_000_00));
            Assert.That(stats.SpentThisMonthCents, Is.Zero);
            Assert.That(Commercial.CacCents(stats), Is.Null, "Sem cliente, não há CAC.");
        }

        [Test]
        public void Clients_AreAttributedToTheirChannel_WithCacPaybackAndRevenue()
        {
            var config = Quiet();
            config.AccountantPartnershipLeadsPerDay = 1;
            var sim = MarketReady(config, out var s);
            var signed = new List<ClientSigned>();
            sim.Events.Subscribe<ClientSigned>(signed.Add);
            Assert.That(sim.Execute(new SetAccountantPartnershipCommand(true)).Success, Is.True);
            sim.AdvanceDays(27); // 31/01
            Assert.That(signed.Count, Is.EqualTo(27));
            Assert.That(signed.All(e => e.ChannelId == Commercial.Accountants), Is.True);
            Assert.That(s.Clients.Select(c => c.SegmentId).Distinct().Count(), Is.GreaterThan(1));

            var stats = Commercial.FindStats(s, Commercial.Accountants);
            Assert.That(stats.ClientsTotal, Is.EqualTo(27));
            Assert.That(Commercial.CacCents(stats), Is.EqualTo(stats.SpentTotalCents / 27));
            double fee = s.Clients.Average(c => (double)c.MonthlyFeeCents);
            Assert.That(Commercial.PaybackMonths(config, s, stats), Is.EqualTo(Commercial.CacCents(stats) / (fee * 0.94)).Within(1e-9));

            long mrr = s.Clients.Sum(c => c.MonthlyFeeCents);
            sim.AdvanceDays(1);
            Assert.That(stats.RevenueTotalCents, Is.EqualTo(mrr), "Quem assinou no dia do fechamento ainda não pagou.");
            Assert.That(stats.ClientsLastMonth, Is.EqualTo(27));
        }

        [Test]
        public void Referral_NeedsSatisfiedClients_AccountantsCountMore_AndSaturates()
        {
            var config = new SimulationConfig();
            MarketReady(config, out var s, clients: 10);
            Assert.That(Commercial.ReferralLeadsPerDay(config, s), Is.Zero, "Satisfação 70 não indica.");
            foreach (var c in s.Clients) c.Satisfaction = 80;
            double retail = Commercial.ReferralLeadsPerDay(config, s);
            Assert.That(retail, Is.GreaterThan(0));
            foreach (var c in s.Clients) c.SegmentId = "seg.contabil";
            Assert.That(Commercial.ReferralLeadsPerDay(config, s), Is.GreaterThan(retail * 4));
            for (int i = 0; i < 5_000; i++) s.Clients.Add(new ClientState { Satisfaction = 90 });
            Assert.That(Commercial.ReferralLeadsPerDay(config, s), Is.LessThanOrEqualTo(config.ReferralMaxLeadsPerDay));
        }

        [Test]
        public void ErpIntegration_OpensPermanentChannel_AndTracksCost()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            var erp = Operations.Find(config, "ops.integracao_erp");
            Assert.That(sim.Execute(new StartOperationProjectCommand(erp.Id)).ErrorCode, Is.EqualTo("project.office_required"));
            s.OfficeTier = 2;
            Assert.That(ClientSystem.ExpectedLeadsPerDay(config, s, sim.Now), Is.Zero);
            Assert.That(sim.Execute(new StartOperationProjectCommand(erp.Id)).Success, Is.True);
            Operations.Complete(s, erp.Id);
            Assert.That(ClientSystem.ExpectedLeadsPerDay(config, s, sim.Now), Is.EqualTo(erp.ChannelLeadsPerDay).Within(1e-9));
            sim.AdvanceDays(28);
            Assert.That(Commercial.FindStats(s, Commercial.Erp).SpentTotalCents, Is.EqualTo(erp.CostCents + erp.MonthlyCostCents));
        }

        [Test]
        public void ProductLine_AttractsItsOwnSegment()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s);
            config.ProductLines.Single(l => l.Id == "linha.cte").LeadBonusPerDay = 1;
            s.Product.Features.Add("linha.cte");
            sim.AdvanceDays(20);
            Assert.That(s.Clients.Count, Is.EqualTo(20));
            Assert.That(s.Clients.All(c => c.SegmentId == "seg.transporte" && c.ChannelId == Commercial.Product), Is.True);
        }

        // ---------- feiras ----------

        [Test]
        public void Fair_RespectsDeadline_BringsReputationAndLeads_ThenEnds()
        {
            var config = Quiet();
            var fair = Commercial.FindFair(config, "feira.varejo");
            config.Stages.Clear(); // sem a reputação das metas de fase
            fair.LeadsPerDay = 1;
            fair.LeadDays = 5;
            var sim = MarketReady(config, out var s);
            Assert.That(sim.Execute(new RegisterFairCommand("feira.x")).ErrorCode, Is.EqualTo("fair.unknown"));
            Assert.That(sim.Execute(new RegisterFairCommand(fair.Id)).Success, Is.True);
            Assert.That(s.CashCents, Is.EqualTo(Rich - fair.CostCents));
            Assert.That(sim.Execute(new RegisterFairCommand(fair.Id)).ErrorCode, Is.EqualTo("fair.registered"));
            var start = new GameTime(s.FairRegistrations[0].StartsAtMinutes);
            Assert.That(start.ToDateTime(), Is.EqualTo(new DateTime(2027, 3, 16)));

            int reputation = s.Reputation, opened = 0, ended = 0;
            sim.Events.Subscribe<FairOpened>(_ => opened++);
            sim.Events.Subscribe<FairEnded>(_ => ended++);
            sim.Advance(start.TotalMinutes - s.NowMinutes - 1);
            Assert.That(s.Clients, Is.Empty);
            sim.Advance(1);
            Assert.That(opened, Is.EqualTo(1));
            Assert.That(s.Reputation, Is.EqualTo(reputation + fair.ReputationGain));
            sim.AdvanceDays(10);
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(s.Clients.Count, Is.EqualTo(5));
            Assert.That(s.FairRegistrations, Is.Empty);
        }

        [Test]
        public void NextFair_SkipsToNextYear_InsideTheDeadline()
        {
            var config = Quiet();
            var fair = Commercial.FindFair(config, "feira.varejo"); // 16/03, inscrição até 7 dias antes
            GameTime At(int month, int day) => new GameTime((long)(new DateTime(2027, month, day, 12, 0, 0) - GameTime.Epoch).TotalMinutes);
            Assert.That(Commercial.NextFairStart(config, fair, At(3, 9)).ToDateTime(), Is.EqualTo(new DateTime(2027, 3, 16)));
            Assert.That(Commercial.NextFairStart(config, fair, At(3, 10)).ToDateTime(), Is.EqualTo(new DateTime(2028, 3, 16)));
            Assert.That(Commercial.NextFairStart(config, fair, At(12, 28)).ToDateTime(), Is.EqualTo(new DateTime(2028, 3, 16)));
        }

        // ---------- save e configuração ----------

        [Test]
        public void Config_RejectsInvalidCommercialData()
        {
            var noOffer = new SimulationConfig();
            foreach (var p in noOffer.PricingPlans) p.OfferedAtStart = false;
            Assert.Throws<InvalidOperationException>(noOffer.Validate);
            var preferences = new SimulationConfig();
            preferences.ClientSegments[0].PlanPreferences.RemoveAt(0);
            Assert.Throws<InvalidOperationException>(preferences.Validate);
            var weights = new SimulationConfig();
            weights.Fairs[0].SegmentWeights.Add(new SegmentWeight { SegmentId = "seg.nada", Weight = 1 });
            Assert.Throws<InvalidOperationException>(weights.Validate);
        }

        [Test]
        public void Save_RoundTrip_ContinuesIdentically()
        {
            var config = new SimulationConfig();
            var sim = MarketReady(config, out var s, clients: 10);
            s.Reputation = 50;
            sim.Execute(new SetPlanOfferedCommand("plano.empresarial", true));
            sim.Execute(new SetPlanOfferedCommand("plano.basico", false));
            sim.Execute(new SetAdBudgetCommand(3));
            sim.Execute(new SetAccountantPartnershipCommand(true));
            sim.Execute(new RegisterFairCommand("feira.varejo"));
            sim.Execute(new SetSignupLimitCommand(5));
            sim.AdvanceDays(20);
            Assert.That(s.Waitlist, Is.Not.Empty);

            var serializer = new JsonSaveSerializer();
            var loaded = serializer.Deserialize(serializer.Serialize(new SaveGame { State = s })).State;
            Assert.That(loaded.OfferedPlans, Is.EqualTo(new[] { "plano.pro", "plano.empresarial" }));
            var copy = new Simulation(loaded, config);
            sim.AdvanceDays(90);
            copy.AdvanceDays(90);
            string A(GameState x) => serializer.Serialize(new SaveGame { State = x });
            Assert.That(A(loaded), Is.EqualTo(A(s)));
        }

        private const string SaveV6 = @"{
  ""SchemaVersion"": 6,
  ""GameVersion"": ""0.1.0"",
  ""SavedAtUtc"": ""2026-12-20T18:00:00.0000000Z"",
  ""State"": {
    ""CompanyName"": ""Fiscal Tech"", ""NowMinutes"": 300000, ""RngState"": 123456789, ""NextId"": 12,
    ""CashCents"": 4000000, ""Reputation"": 25, ""ConsecutiveNegativeMonths"": 0, ""IsBankrupt"": false,
    ""Product"": { ""Name"": ""emissor_nfe"", ""Version"": 2, ""IsMarketReady"": true, ""Features"": [ ""nfe.emissao_autorizacao"" ] },
    ""Employees"": [
      { ""Id"": 1, ""Name"": ""Fundador"", ""IsFounder"": true, ""Skill"": 40, ""Energy"": 90.0, ""MonthlySalaryCents"": 300000, ""CurrentTaskId"": 0,
        ""HiredAtMinutes"": 0, ""LastTrainedAtMinutes"": -1, ""IsIntern"": false, ""ContractEndsAtMinutes"": 0 }
    ],
    ""Tasks"": [],
    ""Clients"": [ { ""Id"": 5, ""Name"": ""Mercado Central ME"", ""MonthlyFeeCents"": 25000, ""SignedAtMinutes"": 50000, ""Satisfaction"": 72.0, ""AddOns"": [ ""linha.nfce"" ] } ],
    ""TechnicalNotes"": [], ""NextTechnicalNoteAtMinutes"": 350000, ""ChurnedClientsTotal"": 0,
    ""OfficeTier"": 1, ""Candidates"": [], ""InfraLevel"": 0, ""MarketingCampaignId"": ""mkt.digital"", ""MarketingEndsAtMinutes"": 320000,
    ""FounderFocus"": ""Development"", ""MonthlySignupLimit"": 4, ""SignupsThisMonth"": 4, ""WaitlistCount"": 2, ""WaitlistLostAccumulator"": 1,
    ""LoanBalanceCents"": 0, ""LoanInstallmentCents"": 0, ""LoanInstallmentsLeft"": 0,
    ""CompletedProjects"": [ ""ops.base_conhecimento"" ],
    ""Operations"": { ""ThisMonth"": {}, ""LastMonth"": {}, ""Total"": { ""PointsSaved"": 10.0 } }
  }
}";

        [Test]
        public void SaveV6_IsMigrated_KeepingFeesWaitlistAndPaidCampaign()
        {
            var save = new JsonSaveSerializer().Deserialize(SaveV6);
            Assert.That(save.SchemaVersion, Is.EqualTo(SaveGame.CurrentSchemaVersion));
            var s = save.State;
            var client = s.Clients.Single();
            Assert.That(client.MonthlyFeeCents, Is.EqualTo(250_00));
            Assert.That(new[] { client.SegmentId, client.PlanId, client.ChannelId }, Is.EqualTo(new[] { "seg.varejo", "plano.pro", "canal.organico" }));
            Assert.That(client.AddOns, Is.EqualTo(new[] { "linha.nfce" }));
            Assert.That(s.OfferedPlans, Is.EqualTo(new[] { "plano.basico", "plano.pro" }));
            Assert.That(s.Waitlist.Count, Is.EqualTo(2));
            Assert.That(s.FairRegistrations.Single().EndsAtMinutes, Is.EqualTo(320_000));
            Assert.That(Commercial.FindStats(s, Commercial.Organic).ClientsTotal, Is.EqualTo(1));
            Assert.That(s.CompletedProjects, Is.EqualTo(new[] { "ops.base_conhecimento" }));

            var sim = new Simulation(s, new SimulationConfig());
            Assert.That(Commercial.Sources(sim.Config, s, sim.Now).Any(x => x.ChannelId == Commercial.Fairs), Is.True, "A campanha paga continua rendendo.");
            sim.AdvanceDays(30);
            Assert.That(s.FairRegistrations, Is.Empty);
        }

        [Test]
        public void Save_WithoutOfferedPlans_IsRejected()
        {
            MarketReady(new SimulationConfig(), out var s);
            s.OfferedPlans.Clear();
            var serializer = new JsonSaveSerializer();
            string json = serializer.Serialize(new SaveGame { State = s });
            Assert.Throws<SaveFormatException>(() => serializer.Deserialize(json));
        }
    }
}
