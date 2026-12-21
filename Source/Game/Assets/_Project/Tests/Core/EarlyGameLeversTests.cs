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
    /// <summary>Alavancas do começo de jogo (esquema v5): carga, foco do fundador, limite de vendas, estágio, freelancer e empréstimo.</summary>
    public class EarlyGameLeversTests
    {
        private const long Rich = 10_000_000_00;

        private static Simulation MarketReady(SimulationConfig config, out GameState state, int clients = 0)
        {
            state = NewGameFactory.Create(config, 21, "Fiscal Tech", "Fundador");
            state.Product.IsMarketReady = true;
            foreach (var t in state.Tasks) { t.Status = TaskStatus.Done; t.Progress = t.EffortPoints; t.CompletedAtMinutes = 1; }
            for (int i = 0; i < clients; i++)
                state.Clients.Add(new ClientState { Id = state.AllocateId(), Name = "C" + i, MonthlyFeeCents = 200_00, SignedAtMinutes = 0 });
            return new Simulation(state, config);
        }

        /// <summary>Sem aquisição, bugs, chamados, pedidos nem NTs: isola o mecanismo testado.</summary>
        private static SimulationConfig QuietConfig() => new SimulationConfig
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

        private static EmployeeState Founder(GameState s) => s.Employees.Single(e => e.IsFounder);

        // ---------- medidor de carga ----------

        [Test]
        public void Workload_SoloFounderSaturatesAroundThirtyClients()
        {
            var config = new SimulationConfig();
            var sim = MarketReady(config, out var s);

            double capacity = Workload.WeeklyCapacity(config, s, sim.Now);
            Assert.That(capacity, Is.EqualTo(0.4 * config.LoadMeterEnergyFactor * 2_700).Within(0.01));
            int saturation = Workload.SaturationClients(config, s, sim.Now);
            Assert.That(saturation, Is.InRange(25, 32), "A conta do plano: ~27–29 clientes para o fundador sozinho.");
            Assert.That(Workload.WeeklyDemand(config, s, saturation), Is.GreaterThan(capacity));
            Assert.That(Workload.WeeklyDemand(config, s, saturation - 1), Is.LessThanOrEqualTo(capacity));

            for (int i = 0; i < saturation; i++) s.Clients.Add(new ClientState { Id = s.AllocateId(), Name = "X", MonthlyFeeCents = 1 });
            Assert.That(Workload.Load(config, s, sim.Now), Is.GreaterThan(1.0));

            s.FounderFocus = FounderFocus.Sales;
            Assert.That(Workload.WeeklyCapacity(config, s, sim.Now), Is.Zero, "Vendendo, o fundador não entrega pontos.");
            Assert.That(double.IsPositiveInfinity(Workload.Load(config, s, sim.Now)), Is.True);
        }

        [Test]
        public void Workload_IsZeroBeforeMarket()
        {
            var config = new SimulationConfig();
            var state = NewGameFactory.Create(config, 1, "X", "F");
            var sim = new Simulation(state, config);
            Assert.That(Workload.Load(config, state, sim.Now), Is.Zero);
            Assert.That(Workload.SaturationClients(config, state, sim.Now), Is.EqualTo(-1));
            Assert.That(Workload.BacklogWeeks(config, state, sim.Now), Is.GreaterThan(0), "O MVP está no backlog.");
        }

        // ---------- foco do fundador ----------

        [Test]
        public void FounderSupportFocus_TakesTicketsFirst_AndWorksFaster()
        {
            var config = QuietConfig();
            var sim = MarketReady(config, out var s, clients: 1);
            var bug = Backlog.Add(s, sim.Events, sim.Now, BacklogGenerationSystem.BugId, TaskKind.Bug, 5_000);
            bug.Priority = 5;
            var ticket = Backlog.Add(s, sim.Events, sim.Now, BacklogGenerationSystem.TicketId, TaskKind.Support, 5_000, clientId: s.Clients[0].Id);
            ticket.Priority = 0;
            var changes = new List<FounderFocusChanged>();
            sim.Events.Subscribe<FounderFocusChanged>(changes.Add);

            Assert.That(sim.Execute(new SetFounderFocusCommand(FounderFocus.Support)).Success, Is.True);
            Assert.That(changes.Single().Focus, Is.EqualTo(FounderFocus.Support));
            sim.Advance(9 * 60 + 60); // segunda: 1 h de expediente

            Assert.That(Founder(s).CurrentTaskId, Is.EqualTo(ticket.Id));
            Assert.That(bug.Progress, Is.Zero);
            Assert.That(ticket.Progress, Is.GreaterThan(0.4 * 60), "Com 1,5× o fundador passa do teto sem bônus (0,4 pt/min).");
        }

        [Test]
        public void FounderSalesFocus_StopsWork_ReleasesTask_AndBringsLeads()
        {
            var config = QuietConfig();
            var sim = MarketReady(config, out var s);
            var task = Backlog.Add(s, sim.Events, sim.Now, BacklogGenerationSystem.BugId, TaskKind.Bug, 5_000);
            sim.Advance(9 * 60 + 30);
            Assert.That(task.AssigneeId, Is.EqualTo(Founder(s).Id));
            double before = ClientSystem.ExpectedLeadsPerDay(config, s, sim.Now);

            Assert.That(sim.Execute(new SetFounderFocusCommand(FounderFocus.Sales)).Success, Is.True);
            Assert.That(task.AssigneeId, Is.Zero, "A tarefa volta ao backlog com o progresso.");
            Assert.That(task.Status, Is.EqualTo(TaskStatus.Open));
            double progress = task.Progress;
            Assert.That(progress, Is.GreaterThan(0));
            Assert.That(ClientSystem.ExpectedLeadsPerDay(config, s, sim.Now) - before, Is.EqualTo(config.FounderSalesLeadsPerDay).Within(1e-9));

            sim.Advance(120);
            Assert.That(task.Progress, Is.EqualTo(progress));
            Assert.That(sim.Execute(new SetFounderFocusCommand((FounderFocus)9)).ErrorCode, Is.EqualTo("focus.invalid"));
        }

        // ---------- limite de vendas e lista de espera ----------

        [Test]
        public void SignupLimit_FillsWaitlist_AdmitsItFirst_AndGiveUpsCostReputation()
        {
            var config = QuietConfig();
            config.BaseDailyLeadChance = 1; // exatamente 1 interessado por dia
            config.WaitlistMax = 5;
            var sim = MarketReady(config, out var s);
            Assert.That(sim.Execute(new SetSignupLimitCommand(-1)).ErrorCode, Is.EqualTo("signup.invalid_limit"));
            Assert.That(sim.Execute(new SetSignupLimitCommand(2)).Success, Is.True);
            var gaveUp = new List<WaitlistGaveUp>();
            sim.Events.Subscribe<WaitlistGaveUp>(gaveUp.Add);

            sim.AdvanceDays(27); // até 31/01 00:00
            Assert.That(s.Clients.Count, Is.EqualTo(2));
            Assert.That(s.Waitlist.Count, Is.EqualTo(5));
            int lostBefore = s.WaitlistLostAccumulator;
            Assert.That(lostBefore, Is.GreaterThan(0), "Com a fila cheia, os interessados vão embora.");
            Assert.That(gaveUp, Is.Empty, "As perdas só viram reputação na virada do mês.");

            sim.AdvanceDays(1); // 01/02 00:00: virada do mês
            var e = gaveUp.Single();
            Assert.That(e.Count, Is.EqualTo(2), "Metade (arredondada para baixo) de 5 desiste.");
            int per = config.WaitlistGiveUpsPerReputationLoss;
            Assert.That(e.ReputationLost, Is.EqualTo((lostBefore + 2) / per));
            Assert.That(s.WaitlistLostAccumulator, Is.EqualTo((lostBefore + 2) % per));
            Assert.That(s.Clients.Count, Is.EqualTo(4), "A fila entra primeiro: 2 vagas do novo mês.");
            Assert.That(s.SignupsThisMonth, Is.EqualTo(2));
            Assert.That(s.Waitlist.Count, Is.EqualTo(2), "3 que ficaram − 2 admitidos + 1 interessado do dia.");

            Assert.That(sim.Execute(new SetSignupLimitCommand(0)).Success, Is.True);
            sim.AdvanceDays(1);
            Assert.That(s.Waitlist.Count, Is.Zero, "Sem limite, a fila toda entra.");
        }

        // ---------- estágio ----------

        [Test]
        public void Intern_IsCheap_WorksHalf_Grows_AndLeavesAtContractEnd()
        {
            var config = QuietConfig();
            var sim = MarketReady(config, out var s);
            s.CashCents = Rich;
            var candidate = s.Candidates.Single(c => c.IsIntern);
            Assert.That(candidate.Skill, Is.InRange(config.InternMinSkill, config.InternMaxSkill));
            Assert.That(candidate.MonthlySalaryCents, Is.InRange(config.InternMinStipendCents, config.InternMaxStipendCents));

            Assert.That(sim.Execute(new HireCandidateCommand(candidate.Id)).Success, Is.True);
            var intern = s.Employees.Single(e => e.IsIntern);
            Assert.That(intern.ContractEndsAtMinutes, Is.EqualTo((long)config.InternContractDays * GameTime.MinutesPerDay));
            Assert.That(FinanceSystem.MonthlyCost(config, intern).Cents, Is.EqualTo(intern.MonthlySalaryCents + config.InternOverheadMonthlyCents), "Sem encargos de CLT.");

            // Rendimento: metade de alguém com a mesma habilidade.
            var twin = new EmployeeState { Skill = intern.Skill, HiredAtMinutes = intern.HiredAtMinutes, Role = intern.Role, Morale = intern.Morale };
            Assert.That(Workload.WeeklyPoints(config, s, intern, sim.Now), Is.EqualTo(Workload.WeeklyPoints(config, s, twin, sim.Now) * config.InternWorkFactor).Within(1e-9));

            int skill = intern.Skill;
            sim.AdvanceDays(28); // 01/02: cresce
            Assert.That(intern.Skill, Is.EqualTo(System.Math.Min(config.InternMaxSkillFromGrowth, skill + config.InternSkillGainPerMonth)));

            var ended = new List<InternContractEnded>();
            sim.Events.Subscribe<InternContractEnded>(ended.Add);
            sim.AdvanceDays(config.InternContractDays);
            Assert.That(ended.Select(x => x.EmployeeId), Does.Contain(intern.Id));
            Assert.That(s.Employees.Any(e => e.Id == intern.Id), Is.False);
        }

        [Test]
        public void FiringIntern_HasNoSeverance()
        {
            var config = QuietConfig();
            var sim = MarketReady(config, out var s);
            s.CashCents = Rich;
            sim.Execute(new HireCandidateCommand(s.Candidates.Single(c => c.IsIntern).Id));
            long cash = s.CashCents;
            var fired = new List<EmployeeFired>();
            sim.Events.Subscribe<EmployeeFired>(fired.Add);
            Assert.That(sim.Execute(new FireEmployeeCommand(s.Employees.Single(e => e.IsIntern).Id)).Success, Is.True);
            Assert.That(s.CashCents, Is.EqualTo(cash));
            Assert.That(fired.Single().Severance.Cents, Is.Zero);
        }

        // ---------- freelancer ----------

        [Test]
        public void Outsource_PaysUpfront_TeamSkipsIt_AndItIsDeliveredOnTime()
        {
            var config = QuietConfig();
            var sim = MarketReady(config, out var s);
            s.CashCents = Rich;
            var task = Backlog.Add(s, sim.Events, sim.Now, BacklogGenerationSystem.BugId, TaskKind.Bug, 500);
            var (cost, days) = Simulation.FreelanceQuote(config, task);
            Assert.That(cost, Is.EqualTo(500 * config.FreelancePricePerPointCents));
            Assert.That(days, Is.EqualTo(2));
            var completed = new List<TaskCompleted>();
            sim.Events.Subscribe<TaskCompleted>(completed.Add);

            Assert.That(sim.Execute(new OutsourceTaskCommand(task.Id)).Success, Is.True);
            Assert.That(s.CashCents, Is.EqualTo(Rich - cost));
            Assert.That(sim.Execute(new OutsourceTaskCommand(task.Id)).ErrorCode, Is.EqualTo("task.already_outsourced"));

            sim.AdvanceDays(1);
            Assert.That(task.Status, Is.Not.EqualTo(TaskStatus.Done));
            Assert.That(task.AssigneeId, Is.Zero, "A equipe não pega tarefa terceirizada.");
            Assert.That(task.Progress, Is.Zero);
            sim.AdvanceDays(1);
            Assert.That(task.Status, Is.EqualTo(TaskStatus.Done));
            Assert.That(completed.Single(c => c.TaskId == task.Id).CompletedById, Is.Zero);
        }

        [Test]
        public void Outsource_RefusesCoreProduct_AndRespectsLimit()
        {
            var config = QuietConfig();
            config.FreelanceMaxConcurrent = 1;
            var state = NewGameFactory.Create(config, 3, "X", "F");
            var sim = new Simulation(state, config);
            state.CashCents = Rich;
            var mvp = state.Tasks.Single(t => t.MakesProductMarketReady);
            Assert.That(sim.Execute(new OutsourceTaskCommand(mvp.Id)).ErrorCode, Is.EqualTo("task.core_product"));

            var others = state.Tasks.Where(t => !t.MakesProductMarketReady).ToList();
            Assert.That(sim.Execute(new OutsourceTaskCommand(others[0].Id)).Success, Is.True);
            Assert.That(sim.Execute(new OutsourceTaskCommand(others[1].Id)).ErrorCode, Is.EqualTo("freelance.limit"));
            Assert.That(sim.Execute(new OutsourceTaskCommand(999_999)).ErrorCode, Is.EqualTo("task.not_found"));
        }

        // ---------- empréstimo ----------

        [Test]
        public void Loan_PriceTable_IsAmortizedInMonthlyClosings()
        {
            var config = QuietConfig();
            var sim = MarketReady(config, out var s);
            Assert.That(FinanceSystem.LoanLimitCents(config, s), Is.EqualTo(config.LoanBaseLimitCents), "Sem receita, só o limite base.");
            Assert.That(sim.Execute(new TakeLoanCommand(config.LoanBaseLimitCents + 1_000_00)).ErrorCode, Is.EqualTo("loan.over_limit"));
            Assert.That(sim.Execute(new TakeLoanCommand(1_000_00)).ErrorCode, Is.EqualTo("loan.invalid_amount"));

            long cash = s.CashCents;
            Assert.That(sim.Execute(new TakeLoanCommand(20_000_00)).Success, Is.True);
            Assert.That(s.CashCents, Is.EqualTo(cash + 20_000_00));
            Assert.That(s.LoanInstallmentCents, Is.InRange(1_949_00, 1_951_00), "PMT de R$ 20 mil a 2,5% em 12× ≈ R$ 1.949,74.");
            Assert.That(sim.Execute(new TakeLoanCommand(5_000_00)).ErrorCode, Is.EqualTo("loan.active"));
            long projectedBefore = FinanceSystem.ProjectedMonthlyCosts(config, s).Cents;
            s.CashCents = Rich; // sem receita, o teste não pode falir

            var closings = new List<MonthClosed>();
            sim.Events.Subscribe<MonthClosed>(closings.Add);
            var paidOff = new List<LoanPaidOff>();
            sim.Events.Subscribe<LoanPaidOff>(paidOff.Add);
            sim.AdvanceDays(28); // 1º fechamento
            long installment = s.LoanInstallmentCents;
            Assert.That(closings.Single().Expenses.Cents, Is.EqualTo(projectedBefore), "A parcela entra nas despesas do fechamento.");
            Assert.That(s.LoanBalanceCents, Is.EqualTo(20_000_00 - (installment - 500_00)), "Juros de 2,5% sobre R$ 20 mil = R$ 500.");
            Assert.That(s.LoanInstallmentsLeft, Is.EqualTo(config.LoanInstallments - 1));

            sim.AdvanceDays(370);
            Assert.That(s.LoanInstallmentsLeft, Is.Zero);
            Assert.That(s.LoanBalanceCents, Is.Zero);
            Assert.That(paidOff.Single().Early, Is.False);
            Assert.That(FinanceSystem.ProjectedMonthlyCosts(config, s).Cents, Is.EqualTo(projectedBefore - installment));
        }

        [Test]
        public void Loan_LimitGrowsWithRevenue_AndCanBePaidOffEarly()
        {
            var config = QuietConfig();
            var sim = MarketReady(config, out var s, clients: 20); // R$ 4.000 de MRR
            Assert.That(FinanceSystem.LoanLimitCents(config, s), Is.EqualTo(config.LoanBaseLimitCents + 4 * 4_000_00));
            Assert.That(sim.Execute(new PayOffLoanCommand()).ErrorCode, Is.EqualTo("loan.none"));
            sim.Execute(new TakeLoanCommand(10_000_00));
            sim.AdvanceDays(28);
            long balance = s.LoanBalanceCents;
            long cash = s.CashCents;
            var paidOff = new List<LoanPaidOff>();
            sim.Events.Subscribe<LoanPaidOff>(paidOff.Add);

            Assert.That(sim.Execute(new PayOffLoanCommand()).Success, Is.True);
            Assert.That(s.CashCents, Is.EqualTo(cash - balance));
            Assert.That(s.LoanInstallmentsLeft, Is.Zero);
            Assert.That(paidOff.Single().Early, Is.True);
        }

        // ---------- save ----------

        [Test]
        public void Save_RoundTripsV5Fields()
        {
            var config = new SimulationConfig();
            var sim = MarketReady(config, out var s, clients: 1);
            s.CashCents = Rich;
            sim.Execute(new SetFounderFocusCommand(FounderFocus.Support));
            sim.Execute(new SetSignupLimitCommand(7));
            for (int i = 0; i < 3; i++) s.Waitlist.Add(new WaitingLeadState { ChannelId = Commercial.Ads });
            s.WaitlistLostAccumulator = 2;
            sim.Execute(new TakeLoanCommand(15_000_00));
            sim.Execute(new HireCandidateCommand(s.Candidates.Single(c => c.IsIntern).Id));
            var task = Backlog.Add(s, sim.Events, sim.Now, BacklogGenerationSystem.BugId, TaskKind.Bug, 300);
            sim.Execute(new OutsourceTaskCommand(task.Id));

            var serializer = new JsonSaveSerializer();
            var loaded = serializer.Deserialize(serializer.Serialize(new SaveGame { State = s })).State;

            Assert.That(loaded.FounderFocus, Is.EqualTo(FounderFocus.Support));
            Assert.That(loaded.MonthlySignupLimit, Is.EqualTo(7));
            Assert.That(loaded.Waitlist.Count, Is.EqualTo(3));
            Assert.That(loaded.WaitlistLostAccumulator, Is.EqualTo(2));
            Assert.That(loaded.LoanBalanceCents, Is.EqualTo(15_000_00));
            Assert.That(loaded.LoanInstallmentCents, Is.EqualTo(s.LoanInstallmentCents));
            Assert.That(loaded.LoanInstallmentsLeft, Is.EqualTo(config.LoanInstallments));
            var intern = loaded.Employees.Single(e => e.IsIntern);
            Assert.That(intern.ContractEndsAtMinutes, Is.GreaterThan(0));
            Assert.That(loaded.Tasks.Single(t => t.Id == task.Id).OutsourcedUntilMinutes, Is.EqualTo(task.OutsourcedUntilMinutes));
        }

        [Test]
        public void Deserialize_RejectsInconsistentLoan()
        {
            var config = new SimulationConfig();
            var state = NewGameFactory.Create(config, 1, "X", "F");
            state.LoanBalanceCents = 1_000_00; // saldo sem parcelas
            var serializer = new JsonSaveSerializer();
            Assert.Throws<SaveFormatException>(() => serializer.Deserialize(serializer.Serialize(new SaveGame { State = state })));
        }

        private const string SaveV4 = @"{
  ""SchemaVersion"": 4,
  ""GameVersion"": ""0.1.0"",
  ""SavedAtUtc"": ""2026-12-20T06:00:00.0000000Z"",
  ""State"": {
    ""CompanyName"": ""Fiscal Tech"", ""NowMinutes"": 400000, ""RngState"": 55555, ""NextId"": 20,
    ""CashCents"": 6000000, ""Reputation"": 30, ""ConsecutiveNegativeMonths"": 0, ""IsBankrupt"": false,
    ""Product"": { ""Name"": ""emissor_nfe"", ""Version"": 3, ""IsMarketReady"": true, ""Features"": [ ""nfe.emissao_autorizacao"", ""linha.nfce"" ] },
    ""Employees"": [
      { ""Id"": 1, ""Name"": ""Fundador"", ""IsFounder"": true, ""Skill"": 46, ""Energy"": 90.0, ""MonthlySalaryCents"": 300000, ""CurrentTaskId"": 0, ""HiredAtMinutes"": 0, ""LastTrainedAtMinutes"": 300000 }
    ],
    ""Tasks"": [
      { ""Id"": 3, ""DefinitionId"": ""bug.producao"", ""Kind"": ""Bug"", ""Status"": ""Open"", ""EffortPoints"": 100.0, ""Progress"": 0.0,
        ""AssigneeId"": 0, ""UnlocksFeature"": """", ""MakesProductMarketReady"": false, ""Priority"": 2, ""IsClientRequest"": false,
        ""CreatedAtMinutes"": 399000, ""CompletedAtMinutes"": 0, ""ClientId"": 0 }
    ],
    ""Clients"": [ { ""Id"": 5, ""Name"": ""Mercado Central ME"", ""MonthlyFeeCents"": 34000, ""SignedAtMinutes"": 50000, ""Satisfaction"": 72.0, ""AddOns"": [ ""linha.nfce"" ] } ],
    ""TechnicalNotes"": [], ""NextTechnicalNoteAtMinutes"": 450000, ""ChurnedClientsTotal"": 0,
    ""OfficeTier"": 1, ""Candidates"": [ { ""Id"": 9, ""Name"": ""Ana Lima"", ""Skill"": 50, ""MonthlySalaryCents"": 500000, ""ExpiresAtMinutes"": 401000 } ],
    ""InfraLevel"": 1, ""MarketingCampaignId"": """", ""MarketingEndsAtMinutes"": 0
  }
}";

        [Test]
        public void SaveV4_IsMigratedToV5_AndKeepsPlaying()
        {
            var save = new JsonSaveSerializer().Deserialize(SaveV4);

            Assert.That(save.SchemaVersion, Is.EqualTo(SaveGame.CurrentSchemaVersion));
            var s = save.State;
            Assert.That(s.FounderFocus, Is.EqualTo(FounderFocus.Development));
            Assert.That(s.MonthlySignupLimit, Is.Zero);
            Assert.That(s.Waitlist.Count, Is.Zero);
            Assert.That(s.LoanInstallmentsLeft, Is.Zero);
            Assert.That(s.Employees.All(e => !e.IsIntern && e.ContractEndsAtMinutes == 0), Is.True);
            Assert.That(s.Candidates.All(c => !c.IsIntern), Is.True);
            Assert.That(s.Tasks.All(t => t.OutsourcedUntilMinutes == 0), Is.True);
            Assert.That(s.Clients[0].AddOns, Is.EqualTo(new[] { "linha.nfce" }));

            var sim = new Simulation(s, new SimulationConfig());
            sim.AdvanceDays(5);
            Assert.That(sim.IsGameOver, Is.False);
        }
    }
}
