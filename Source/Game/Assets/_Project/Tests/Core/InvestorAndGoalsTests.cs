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
    /// <summary>Investidor opcional, pressão por metas, perda do comando e metas por fase (esquema v9).</summary>
    public class InvestorAndGoalsTests
    {
        private const string Angel = "rodada.anjo";
        private const string Seed = "rodada.seed";
        /// <summary>De 04/01/2027 ao primeiro minuto de 01/04/2027.</summary>
        private const int DaysToFirstQuarter = 87;

        /// <summary>Carteira parada: nada entra, sai ou quebra. As metas só mudam quando o teste muda algo.</summary>
        private static SimulationConfig Quiet(bool stages = false)
        {
            var config = new SimulationConfig
            {
                BaseDailyLeadChance = 0,
                LeadChancePerReputation = 0,
                AdMaxLeadsPerDay = 0,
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
            if (!stages) config.Stages.Clear();
            return config;
        }

        private static Simulation MarketReady(SimulationConfig config, out GameState state, int clients)
        {
            state = NewGameFactory.Create(config, 77, "Fiscal Tech", "Fundador");
            state.Product.IsMarketReady = true;
            state.CashCents = Money.FromReais(1_000_000).Cents;
            state.Reputation = 60;
            state.OfficeTier = 2;
            foreach (var t in state.Tasks) { t.Status = TaskStatus.Done; t.Progress = t.EffortPoints; t.CompletedAtMinutes = 1; }
            AddClients(state, clients);
            return new Simulation(state, config);
        }

        private static void AddClients(GameState s, int count)
        {
            for (int i = 0; i < count; i++)
                s.Clients.Add(new ClientState { Id = s.AllocateId(), Name = "C" + s.NextId, MonthlyFeeCents = 500_00, SignedAtMinutes = 0, Satisfaction = 90 });
        }

        private static InvestorRoundDefinition Round(SimulationConfig config, string id) => Investors.Find(config, id);

        // ---------- rodadas ----------

        [Test]
        public void Accept_AddsCash_GivesEquity_AndSetsTheFirstGoal()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s, 20);
            long cash = s.CashCents, offer = Investors.OfferCents(Round(config, Angel), s);
            InvestmentAccepted accepted = null;
            sim.Events.Subscribe<InvestmentAccepted>(e => accepted = e);

            Assert.That(sim.Execute(new AcceptInvestmentCommand(Angel)).Success, Is.True);

            Assert.That(offer, Is.EqualTo(Money.FromReais(120_000).Cents), "12 × R$ 10.000.");
            Assert.That(s.CashCents, Is.EqualTo(cash + offer));
            Assert.That(s.Investor.Equity, Is.EqualTo(0.15).Within(1e-9));
            Assert.That(s.Investor.GoalRevenueCents, Is.GreaterThan(s.Investor.BaselineRevenueCents));
            Assert.That(new GameTime(s.Investor.GoalEndsAtMinutes).ToDateTime(), Is.EqualTo(new DateTime(2027, 4, 1)));
            Assert.That(accepted.Amount.Cents, Is.EqualTo(offer));
            Assert.That(sim.Execute(new AcceptInvestmentCommand(Angel)).ErrorCode, Is.EqualTo("investor.round_taken"));
        }

        [Test]
        public void Accept_LateInTheQuarter_SkipsToTheNextOne()
        {
            var sim = MarketReady(Quiet(), out var s, 20);
            sim.AdvanceDays(28); // 01/02: faltam 59 dias
            sim.Execute(new AcceptInvestmentCommand(Angel));
            Assert.That(new GameTime(s.Investor.GoalEndsAtMinutes).ToDateTime(), Is.EqualTo(new DateTime(2027, 7, 1)));
        }

        [Test]
        public void Offer_RespectsFloorAndCeiling()
        {
            var config = Quiet();
            MarketReady(config, out var s, 1);
            var round = Round(config, Angel);
            Assert.That(Investors.OfferCents(round, s), Is.EqualTo(round.MinAmountCents));
            AddClients(s, 500);
            Assert.That(Investors.OfferCents(round, s), Is.EqualTo(round.MaxAmountCents));
        }

        [Test]
        public void Accept_IsBlocked_ByEachRequirement()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s, 7);
            Assert.That(sim.Execute(new AcceptInvestmentCommand("rodada.x")).ErrorCode, Is.EqualTo("investor.unknown_round"));
            Assert.That(sim.Execute(new AcceptInvestmentCommand(Angel)).ErrorCode, Is.EqualTo("investor.clients_required"));
            AddClients(s, 200);
            s.Reputation = 49;
            Assert.That(sim.Execute(new AcceptInvestmentCommand(Seed)).ErrorCode, Is.EqualTo("investor.reputation_required"));
            s.Reputation = 60;
            foreach (var c in s.Clients) c.MonthlyFeeCents = 100_00;
            Assert.That(sim.Execute(new AcceptInvestmentCommand(Seed)).ErrorCode, Is.EqualTo("investor.revenue_required"));
            s.Product.IsMarketReady = false;
            Assert.That(sim.Execute(new AcceptInvestmentCommand(Angel)).ErrorCode, Is.EqualTo("product.not_ready"));
            s.Product.IsMarketReady = true;
            sim.Execute(new AcceptInvestmentCommand(Angel));
            foreach (var c in s.Clients) c.MonthlyFeeCents = 500_00;
            s.Investor.Pressure = 1;
            Assert.That(sim.Execute(new AcceptInvestmentCommand(Seed)).ErrorCode, Is.EqualTo("investor.under_pressure"));
        }

        [Test]
        public void GrowthTarget_ShrinksAsTheCompanyGrows_DownToTheFloor()
        {
            var config = Quiet();
            MarketReady(config, out var s, 0);
            s.Investor.RoundsTaken.Add(Angel);
            double small = Investors.GrowthTarget(config, s, Money.FromReais(10_000).Cents);
            double big = Investors.GrowthTarget(config, s, Money.FromReais(500_000).Cents);
            Assert.That(small, Is.GreaterThan(big));
            Assert.That(Investors.GrowthTarget(config, s, Money.FromReais(1_000_000_000).Cents), Is.EqualTo(config.InvestorMinQuarterlyGrowth));
            s.Investor.RoundsTaken.Add(Seed);
            Assert.That(Investors.GrowthTarget(config, s, Money.FromReais(10_000).Cents), Is.GreaterThan(small), "A rodada mais exigente vale.");
        }

        // ---------- sem investidor ----------

        [Test]
        public void WithoutInvestor_NothingIsChargedOrDistributed()
        {
            var sim = MarketReady(Quiet(), out var s, 100);
            var closings = new List<InvestorQuarterClosed>();
            sim.Events.Subscribe<InvestorQuarterClosed>(closings.Add);
            sim.AdvanceDays(400);
            Assert.That(closings, Is.Empty);
            Assert.That(s.Investor.DistributedCents, Is.Zero);
            Assert.That(sim.IsGameOver, Is.False);
            Assert.That(sim.Execute(new BuyOutInvestorCommand()).ErrorCode, Is.EqualTo("investor.none"));
            Assert.That(sim.Execute(new RespondToInvestorCommand(true)).ErrorCode, Is.EqualTo("investor.no_demand"));
        }

        // ---------- distribuição ----------

        [Test]
        public void MonthClosing_DistributesProfitByEquity()
        {
            var config = Quiet();
            var with = MarketReady(config, out var a, 100);
            var without = MarketReady(config, out var b, 100);
            with.Execute(new AcceptInvestmentCommand(Angel));
            long offer = a.CashCents - b.CashCents;
            MonthClosed month = null;
            without.Events.Subscribe<MonthClosed>(e => month = e);

            with.AdvanceDays(28);
            without.AdvanceDays(28);

            long profit = month.Revenue.Cents - month.Expenses.Cents;
            Assert.That(profit, Is.GreaterThan(0));
            long share = (long)Math.Round(profit * 0.15, MidpointRounding.AwayFromZero);
            Assert.That(a.Investor.DistributedCents, Is.EqualTo(share));
            Assert.That(a.CashCents, Is.EqualTo(b.CashCents + offer - share));
        }

        [Test]
        public void Distribution_IsZero_OnLossOrNegativeCash_AndLimitedByCash()
        {
            MarketReady(Quiet(), out var s, 0);
            s.Investor.Equity = 0.2;
            Assert.That(Investors.DistributionCents(s, -100, 5_000), Is.Zero);
            Assert.That(Investors.DistributionCents(s, 1_000, -1), Is.Zero);
            Assert.That(Investors.DistributionCents(s, 1_000, 500), Is.EqualTo(100));
            Assert.That(Investors.DistributionCents(s, 1_000, 5_000), Is.EqualTo(200));
        }

        // ---------- metas e pressão ----------

        [Test]
        public void MeetingTheGoal_ClearsPressure_AndGivesReputation()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s, 20);
            sim.Execute(new AcceptInvestmentCommand(Angel));
            s.Investor.Pressure = 2;
            AddClients(s, 40);
            sim.AdvanceDays(DaysToFirstQuarter - 1);
            int reputation = s.Reputation + 1; // a satisfação alta rende 1 na virada do mês
            sim.AdvanceDays(1);
            Assert.That(s.Investor.GoalsMet, Is.EqualTo(1));
            Assert.That(s.Investor.Pressure, Is.Zero);
            Assert.That(s.Reputation, Is.EqualTo(reputation + config.InvestorReputationPerGoal));
            Assert.That(s.Investor.BaselineRevenueCents, Is.EqualTo(Investors.MonthlyRevenueCents(s)), "Nova linha de base.");
        }

        [Test]
        public void MissingGoals_Escalates_Warning_Demand_ThenFounderIsOusted()
        {
            var sim = MarketReady(Quiet(), out var s, 20);
            sim.Execute(new AcceptInvestmentCommand(Angel));
            var pressures = new List<int>();
            int ousted = 0;
            sim.Events.Subscribe<InvestorQuarterClosed>(e => pressures.Add(e.Pressure));
            sim.Events.Subscribe<FounderOusted>(_ => ousted++);

            sim.AdvanceDays(DaysToFirstQuarter);
            Assert.That(s.Investor.Pressure, Is.EqualTo(1));
            Assert.That(Investors.AwaitsResponse(s), Is.False, "O primeiro é só aviso.");

            sim.AdvanceDays(91); // 01/07
            Assert.That(s.Investor.Pressure, Is.EqualTo(2));
            Assert.That(Investors.AwaitsResponse(s), Is.True);
            Assert.That(sim.IsGameOver, Is.False);

            sim.AdvanceDays(200);
            Assert.That(pressures, Is.EqualTo(new[] { 1, 2, 3 }));
            Assert.That(ousted, Is.EqualTo(1));
            Assert.That(s.IsFounderOusted, Is.True);
            Assert.That(s.IsBankrupt, Is.False);
            Assert.That(sim.IsGameOver, Is.True);
            Assert.That(sim.Now.ToDateTime().Date, Is.EqualTo(new DateTime(2027, 10, 1)), "A simulação para no fim de jogo.");
            Assert.That(sim.Execute(new BuyOutInvestorCommand()).ErrorCode, Is.EqualTo("game.over"));
            Assert.That(sim.Execute(new SetFounderFocusCommand(FounderFocus.Sales)).ErrorCode, Is.EqualTo("game.over"));
        }

        [Test]
        public void LowSatisfaction_FailsTheGoal_EvenWithRevenue()
        {
            var config = Quiet();
            MarketReady(config, out var s, 20);
            s.Investor.GoalRevenueCents = 1;
            Assert.That(Investors.IsOnTarget(config, s), Is.True);
            foreach (var c in s.Clients) c.Satisfaction = config.InvestorMinSatisfaction - 1;
            Assert.That(Investors.IsOnTarget(config, s), Is.False);
        }

        private static Simulation AtDemand(SimulationConfig config, out GameState s)
        {
            var sim = MarketReady(config, out s, 60);
            sim.Execute(new SetAdBudgetCommand(1));
            sim.Execute(new AcceptInvestmentCommand(Angel));
            sim.AdvanceDays(DaysToFirstQuarter + 91);
            Assert.That(Investors.AwaitsResponse(s), Is.True);
            return sim;
        }

        [Test]
        public void Austerity_StopsHiringAndMarketing_AndSavesTheFounderWithoutLoss()
        {
            var config = Quiet();
            var sim = AtDemand(config, out var s);
            Assert.That(sim.Execute(new RespondToInvestorCommand(true)).Success, Is.True);
            Assert.That(s.AdBudgetLevel, Is.Zero);
            Assert.That(sim.Execute(new SetAdBudgetCommand(1)).ErrorCode, Is.EqualTo("investor.austerity"));
            Assert.That(sim.Execute(new SetAccountantPartnershipCommand(true)).ErrorCode, Is.EqualTo("investor.austerity"));
            Assert.That(sim.Execute(new RegisterFairCommand("feira.varejo")).ErrorCode, Is.EqualTo("investor.austerity"));
            s.Candidates.Add(new CandidateState { Id = s.AllocateId(), Name = "Bia", Skill = 40, MonthlySalaryCents = 1, ExpiresAtMinutes = long.MaxValue });
            Assert.That(sim.Execute(new HireCandidateCommand(s.Candidates.Last().Id)).ErrorCode, Is.EqualTo("investor.austerity"));
            Assert.That(sim.Execute(new RespondToInvestorCommand(false)).ErrorCode, Is.EqualTo("investor.no_demand"));

            sim.AdvanceDays(92); // 01/10
            Assert.That(s.IsFounderOusted, Is.False);
            Assert.That(s.Investor.Pressure, Is.EqualTo(1), "O corte ganha tempo, não zera a pressão.");
            Assert.That(s.Investor.Austerity, Is.False, "O plano de cortes dura um trimestre.");
            Assert.That(sim.Execute(new SetAdBudgetCommand(1)).Success, Is.True);
        }

        [Test]
        public void Demand_ExpiresIntoTheFullGoal()
        {
            var config = Quiet();
            var sim = AtDemand(config, out var s);
            sim.AdvanceDays(config.InvestorResponseDays);
            Assert.That(Investors.AwaitsResponse(s), Is.False);
            Assert.That(sim.Execute(new RespondToInvestorCommand(true)).ErrorCode, Is.EqualTo("investor.no_demand"));
            sim.AdvanceDays(92 - config.InvestorResponseDays);
            Assert.That(s.IsFounderOusted, Is.True);
        }

        // ---------- recompra ----------

        [Test]
        public void BuyOut_EndsGoalsAndDistribution_AndRoundDoesNotReturn()
        {
            var config = Quiet();
            var sim = MarketReady(config, out var s, 20);
            sim.Execute(new AcceptInvestmentCommand(Angel));
            long price = Investors.BuybackCents(config, s);
            Assert.That(price, Is.EqualTo((long)(s.Investor.InvestedCents * config.InvestorMinBuybackMultiple)), "Piso: recomprar na hora dá prejuízo.");
            long cash = s.CashCents;

            s.CashCents = price - 1;
            Assert.That(sim.Execute(new BuyOutInvestorCommand()).ErrorCode, Is.EqualTo("cash.insufficient"));
            s.CashCents = cash;
            Assert.That(sim.Execute(new BuyOutInvestorCommand()).Success, Is.True);

            Assert.That(s.CashCents, Is.EqualTo(cash - price));
            Assert.That(Investors.IsActive(s), Is.False);
            Assert.That(sim.Execute(new AcceptInvestmentCommand(Angel)).ErrorCode, Is.EqualTo("investor.round_taken"));
            sim.AdvanceDays(400);
            Assert.That(s.IsFounderOusted, Is.False);
            Assert.That(s.Investor.DistributedCents, Is.Zero);
        }

        // ---------- metas por fase ----------

        [Test]
        public void StageGoals_RewardOnce_AndOnlyUpToTheCurrentOffice()
        {
            var config = Quiet(stages: true);
            var sim = MarketReady(config, out var s, 60);
            s.OfficeTier = 0;
            int reputation = s.Reputation;
            var goals = new List<string>();
            var stages = new List<string>();
            sim.Events.Subscribe<CompanyGoalCompleted>(e => goals.Add(e.GoalId));
            sim.Events.Subscribe<CompanyStageCompleted>(e => stages.Add(e.StageId));

            sim.AdvanceDays(3);
            Assert.That(goals, Is.EquivalentTo(new[] { "meta.lancar", "meta.clientes_10" }), "50 clientes é meta da sala.");
            Assert.That(s.Reputation, Is.EqualTo(reputation + 2 * config.ReputationPerGoal));

            s.TechnicalNotes.Add(new TechnicalNoteState { Id = s.AllocateId(), Code = "2027.001", Status = TechnicalNoteStatus.Delivered });
            sim.AdvanceDays(1);
            Assert.That(stages, Is.EqualTo(new[] { "fase.garagem" }));
            Assert.That(s.Reputation, Is.EqualTo(reputation + 3 * config.ReputationPerGoal + config.ReputationPerStage));

            s.OfficeTier = 1;
            sim.AdvanceDays(1);
            Assert.That(goals, Has.Member("meta.clientes_50"));
            int total = goals.Count;
            s.Clients.Clear();
            sim.AdvanceDays(5);
            Assert.That(goals.Count, Is.EqualTo(total), "Não se perde nem se repete.");
            Assert.That(CompanyGoals.IsDone(s, config.Stages[1].Goals[0]), Is.True);
        }

        [Test]
        public void EveryMetric_CanBeRead_AndEveryOfficeHasAStage()
        {
            var config = new SimulationConfig();
            MarketReady(config, out var s, 3);
            foreach (GoalMetric m in Enum.GetValues(typeof(GoalMetric)))
                Assert.That(CompanyGoals.Current(config, s, m), Is.GreaterThanOrEqualTo(0), m.ToString());
            Assert.That(config.Stages.Count, Is.EqualTo(config.OfficeTiers.Count));
            foreach (var stage in config.Stages) Assert.That(stage.Goals.Count, Is.InRange(3, 4), stage.Id);
        }

        [Test]
        public void Config_WithInvalidRoundsOrGoals_IsRejected()
        {
            var config = new SimulationConfig();
            config.InvestorRounds[0].Equity = 0.9;
            Assert.Throws<InvalidOperationException>(() => config.Validate());
            config = new SimulationConfig { InvestorMissesToOust = 1 };
            Assert.Throws<InvalidOperationException>(() => config.Validate());
            config = new SimulationConfig();
            config.Stages[1].Goals[0].Id = config.Stages[0].Goals[0].Id;
            Assert.Throws<InvalidOperationException>(() => config.Validate());
        }

        // ---------- save ----------

        [Test]
        public void Save_RoundTrip_KeepsInvestorAndGoals_AndContinuesTheSame()
        {
            var config = new SimulationConfig();
            var sim = MarketReady(config, out var s, 30);
            sim.Execute(new AcceptInvestmentCommand(Angel));
            sim.AdvanceDays(100);
            var serializer = new JsonSaveSerializer();
            var copy = serializer.Deserialize(serializer.Serialize(new SaveGame { State = s })).State;
            Assert.That(copy.Investor.RoundsTaken, Is.EqualTo(s.Investor.RoundsTaken));
            Assert.That(copy.Investor.GoalEndsAtMinutes, Is.EqualTo(s.Investor.GoalEndsAtMinutes));
            Assert.That(copy.CompletedGoals, Is.EqualTo(s.CompletedGoals));

            sim.AdvanceDays(120);
            new Simulation(copy, config).AdvanceDays(120);
            Assert.That(serializer.Serialize(new SaveGame { State = copy }), Is.EqualTo(serializer.Serialize(new SaveGame { State = s })));
        }

        [Test]
        public void SaveV8_IsMigrated_WithoutInvestorOrGoals()
        {
            const string v8 = @"{
  ""SchemaVersion"": 8, ""GameVersion"": ""0.1.0"", ""SavedAtUtc"": ""2026-12-20T18:00:00.0000000Z"",
  ""State"": {
    ""CompanyName"": ""Fiscal Tech"", ""NowMinutes"": 300000, ""RngState"": 123456789, ""NextId"": 12, ""CashCents"": 4000000, ""Reputation"": 25,
    ""Product"": { ""Name"": ""emissor_nfe"", ""Version"": 2, ""IsMarketReady"": true, ""Features"": [ ""nfe.emissao_autorizacao"" ] },
    ""Employees"": [
      { ""Id"": 1, ""Name"": ""Fundador"", ""IsFounder"": true, ""Skill"": 40, ""Energy"": 90.0, ""Morale"": 70.0, ""Role"": ""Developer"", ""MonthlySalaryCents"": 300000, ""HiredAtMinutes"": 0, ""LastTrainedAtMinutes"": -1 }
    ],
    ""Tasks"": [], ""Clients"": [], ""TechnicalNotes"": [], ""NextTechnicalNoteAtMinutes"": 350000, ""OfficeTier"": 1, ""Candidates"": [], ""Benefits"": [],
    ""OfferedPlans"": [ ""plano.basico"" ], ""FairRegistrations"": [], ""ChannelStats"": [], ""Waitlist"": [], ""CompletedProjects"": [],
    ""Operations"": { ""ThisMonth"": {}, ""LastMonth"": {}, ""Total"": {} }
  }
}";
            var save = new JsonSaveSerializer().Deserialize(v8);
            Assert.That(save.SchemaVersion, Is.EqualTo(SaveGame.CurrentSchemaVersion));
            Assert.That(Investors.IsActive(save.State), Is.False);
            Assert.That(save.State.IsFounderOusted, Is.False);
            Assert.That(save.State.CompletedGoals, Is.Empty);
            new Simulation(save.State, new SimulationConfig()).AdvanceDays(2);
            Assert.That(save.State.CompletedGoals, Has.Member("meta.lancar"), "O que já foi alcançado é reconhecido.");
        }

        [Test]
        public void Save_WithInvalidInvestor_IsRejected()
        {
            var serializer = new JsonSaveSerializer();
            MarketReady(new SimulationConfig(), out var s, 1);
            s.Investor.Equity = 1.2;
            string json = serializer.Serialize(new SaveGame { State = s });
            Assert.Throws<SaveFormatException>(() => serializer.Deserialize(json));
        }
    }
}
