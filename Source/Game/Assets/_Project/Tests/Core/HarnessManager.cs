using System.Linq;
using Game.Core.Kernel;
using Game.Core.State;
using Game.Core.Systems;

namespace Game.Core.Tests
{
    /// <summary>
    /// Jogador automático simples, só para o harness de balanceamento: contrata quando o backlog passa
    /// da capacidade e o caixa aguenta, muda de escritório quando lota, demite quando o caixa aperta.
    /// Com folga de caixa, investe: infraestrutura antes de lotar, linhas de produto, marketing e treinamento.
    /// Não é a IA do jogo; serve para medir se a economia comporta crescimento e se os investimentos se pagam.
    /// </summary>
    internal sealed class HarnessManager
    {
        /// <summary>Meses de custo fixo que o gestor quer em caixa antes de aumentar a folha.</summary>
        private const int RunwayMonthsToGrow = 3;
        /// <summary>Meses de prejuízo no ritmo atual que o caixa ainda cobre; abaixo disso, corta a folha.</summary>
        private const int LossMonthsToCut = 2;
        /// <summary>Meses de custo fixo que precisam sobrar em gastos obrigatórios (infraestrutura, contratação que já se paga).</summary>
        private const int MinRunwayMonths = 1;
        /// <summary>Meses de custo fixo que precisam sobrar depois de um investimento opcional.</summary>
        private const int RunwayMonthsAfterInvestment = 4;
        /// <summary>Fração da capacidade da infraestrutura em que o gestor já migra.</summary>
        private const double InfraHeadroom = 0.85;

        public bool Invests { get; }
        public int Hires { get; private set; }
        public int Fires { get; private set; }
        public int Upgrades { get; private set; }
        public int Lines { get; private set; }
        public int FairsJoined { get; private set; }
        public int Trainings { get; private set; }
        public int InfraUpgrades { get; private set; }
        public int OperationProjects { get; private set; }
        /// <summary>Carteira mínima para valer a pena investir em operação.</summary>
        private const int MinClientsForOperations = 15;

        /// <summary>Usa as alavancas do começo (foco do fundador, limite de vendas, estágio, freelancer, empréstimo).</summary>
        public bool UsesLevers { get; }
        public int Loans { get; private set; }
        public int Outsourced { get; private set; }
        public int InternsHired { get; private set; }

        /// <summary>Carga acima da qual o gestor fecha as vendas do mês e abaixo da qual reabre.</summary>
        private const double CapLoad = 1.0;
        private const double UncapLoad = 0.85;
        /// <summary>Carga a partir da qual vale contratar, antes de afogar.</summary>
        private const double HireLoad = 0.8;
        private const int CappedSignupsPerMonth = 3;
        /// <summary>Dias antes da vigência em que uma NT atrasada vai para freelancer.</summary>
        private const int NoteRescueDays = 12;

        public HarnessManager(bool invests = true, bool usesLevers = true)
        {
            Invests = invests;
            UsesLevers = usesLevers;
        }

        /// <summary>
        /// Gestor competente no começo de jogo: mantém o fundador no suporte quando os chamados acumulam,
        /// fecha as vendas quando a carga passa de 100%, terceiriza NT que não vai sair no prazo e
        /// pega empréstimo para contratar antes de afogar.
        /// </summary>
        private void UseEarlyLevers(Simulation sim)
        {
            var s = sim.State;
            var config = sim.Config;
            if (!s.Product.IsMarketReady) return;
            double load = Workload.Load(config, s, sim.Now);

            int openTickets = s.Tasks.Count(t => t.Kind == TaskKind.Support && t.Status != TaskStatus.Done);
            var focus = openTickets >= 3 && s.Employees.Count <= 2 ? FounderFocus.Support : FounderFocus.Development;
            sim.Execute(new SetFounderFocusCommand(focus));

            if (load > CapLoad && s.MonthlySignupLimit == 0) sim.Execute(new SetSignupLimitCommand(CappedSignupsPerMonth));
            else if (load < UncapLoad && s.MonthlySignupLimit != 0) sim.Execute(new SetSignupLimitCommand(0));

            // NT em risco: o que falta não cabe na capacidade até a vigência.
            double weekly = Workload.WeeklyCapacity(config, s, sim.Now);
            foreach (var note in s.TechnicalNotes.Where(n => n.Status == TechnicalNoteStatus.Pending))
            {
                var task = Backlog.Find(s, note.TaskId);
                if (task == null || task.Status == TaskStatus.Done || task.OutsourcedUntilMinutes != 0) continue;
                double daysLeft = (note.EffectiveAtMinutes - s.NowMinutes) / (double)GameTime.MinutesPerDay;
                double remaining = task.EffortPoints - task.Progress;
                bool atRisk = daysLeft < NoteRescueDays || remaining > weekly * daysLeft / 7.0 * 0.5;
                if (!atRisk) continue;
                var (cost, _) = Simulation.FreelanceQuote(config, task);
                if (s.CashCents - cost < FinanceSystem.ProjectedMonthlyCosts(config, s).Cents) continue;
                if (sim.Execute(new OutsourceTaskCommand(task.Id)).Success) Outsourced++;
            }

            // Carga alta e sem caixa para contratar: capital de giro.
            if (load > HireLoad && s.LoanInstallmentsLeft == 0 && s.Clients.Count > 0)
            {
                long limit = FinanceSystem.LoanLimitCents(config, s);
                if (limit >= config.LoanMinAmountCents && sim.Execute(new TakeLoanCommand(limit)).Success) Loans++;
            }
        }

        public void Act(Simulation sim)
        {
            var s = sim.State;
            var config = sim.Config;
            long monthly = FinanceSystem.ProjectedMonthlyCosts(config, s).Cents;

            // Compara com o prejuízo, não com o custo bruto: empresa perto do equilíbrio não precisa demitir.
            long monthlyLoss = monthly - (long)(s.Clients.Sum(c => c.MonthlyFeeCents) * (1.0 - config.RevenueTaxRate));
            if (s.CashCents < monthlyLoss * LossMonthsToCut)
            {
                var weakest = s.Employees.Where(e => !e.IsFounder).OrderBy(e => e.Skill).FirstOrDefault();
                if (weakest != null && sim.Execute(new FireEmployeeCommand(weakest.Id)).Success) Fires++;
                return;
            }

            // Infraestrutura é obrigatória para crescer: vem antes de qualquer outro gasto.
            if (Invests) TryUpgradeInfra(sim, monthly);

            if (UsesLevers) UseEarlyLevers(sim);
            TryHire(sim, monthly);

            if (!Invests) return;
            monthly = FinanceSystem.ProjectedMonthlyCosts(config, s).Cents;
            long reserve = monthly * RunwayMonthsAfterInvestment;

            foreach (var line in config.ProductLines)
            {
                // Mudança de escritório deliberada para destravar a próxima linha, se o caixa sobra com folga.
                if (ProductLines.BlockReason(config, s, line) == "line.office_required" && s.OfficeTier + 1 == line.RequiredOfficeTier)
                {
                    var tier = config.OfficeTiers[s.OfficeTier + 1];
                    if (s.CashCents - tier.UpgradeCostCents - line.LaunchCostCents >= reserve * 2
                        && sim.Execute(new UpgradeOfficeCommand()).Success)
                    {
                        Upgrades++;
                        reserve = FinanceSystem.ProjectedMonthlyCosts(config, s).Cents * RunwayMonthsAfterInvestment;
                    }
                }
                if (ProductLines.BlockReason(config, s, line) != null || s.CashCents - line.LaunchCostCents < reserve) continue;
                if (sim.Execute(new StartProductLineCommand(line.Id)).Success) Lines++;
                break; // uma linha por vez, para não afogar o backlog
            }

            TryStartOperationProject(sim, reserve);

            ManageCommercial(sim, reserve);

            foreach (var e in s.Employees.Where(e => e.Skill < 90 && sim.CanTrainNow(e)).OrderBy(e => e.Skill))
            {
                if (s.CashCents - config.TrainingCostCents < reserve) break;
                if (sim.Execute(new TrainEmployeeCommand(e.Id)).Success) Trainings++;
            }
        }

        /// <summary>
        /// Comercial: com carga alta, corta os anúncios, a parceria e o plano mais barato (receita por ponto de
        /// trabalho); com folga de carga e de caixa, põe até 10% da receita em anúncios, assina a parceria e vai a feiras.
        /// </summary>
        private void ManageCommercial(Simulation sim, long reserve)
        {
            var s = sim.State;
            var config = sim.Config;
            if (!s.Product.IsMarketReady) return;
            double load = Workload.Load(config, s, sim.Now);

            foreach (var plan in config.PricingPlans.Where(p => p.RequiredReputation > 0 && !s.OfferedPlans.Contains(p.Id)).ToList())
                sim.Execute(new SetPlanOfferedCommand(plan.Id, true));
            string cheapest = config.PricingPlans[0].Id;
            if (load > CapLoad) sim.Execute(new SetPlanOfferedCommand(cheapest, false));
            else if (load < UncapLoad) sim.Execute(new SetPlanOfferedCommand(cheapest, true));

            if (load > CapLoad || s.CashCents < reserve)
            {
                sim.Execute(new SetAdBudgetCommand(0));
                sim.Execute(new SetAccountantPartnershipCommand(false));
                return;
            }
            if (load >= UncapLoad) return; // carga no meio: mantém o que está ligado
            long revenue = s.Clients.Sum(c => c.MonthlyFeeCents);
            int level = 0;
            for (int i = 0; i < config.AdMonthlyBudgetsCents.Count; i++)
                if (config.AdMonthlyBudgetsCents[i] <= revenue / 10) level = i;
            sim.Execute(new SetAdBudgetCommand(level));
            if (config.AccountantPartnershipMonthlyCents <= revenue / 10) sim.Execute(new SetAccountantPartnershipCommand(true));
            foreach (var fair in config.Fairs)
            {
                if (s.CashCents - fair.CostCents < reserve * 2) continue;
                // Só reserva perto da data: dinheiro parado meses antes faria falta.
                if (Commercial.NextFairStart(config, fair, sim.Now).TotalMinutes - s.NowMinutes > 45L * GameTime.MinutesPerDay) continue;
                if (sim.Execute(new RegisterFairCommand(fair.Id)).Success) FairsJoined++;
            }
        }

        /// <summary>
        /// Um projeto de operação por vez, com carteira suficiente para o efeito aparecer: escolhe o que
        /// mais poupa pontos por semana por ponto de esforço. Projetos sem efeito em pontos (prazo das NTs,
        /// satisfação) entram por último, quando não há outro.
        /// </summary>
        private void TryStartOperationProject(Simulation sim, long reserve)
        {
            var s = sim.State;
            var config = sim.Config;
            if (s.Clients.Count < MinClientsForOperations) return;
            if (config.OperationProjects.Any(p => Operations.IsInDevelopment(s, p.Id))) return;

            var best = config.OperationProjects
                .Where(p => Operations.BlockReason(config, s, p) == null && s.CashCents - p.CostCents >= reserve)
                .Select(p => (p, value: Operations.EstimatedWeeklyPointsSaved(config, s, p) / p.DevelopmentEffort))
                .OrderByDescending(x => x.value)
                .FirstOrDefault();
            if (best.p != null && sim.Execute(new StartOperationProjectCommand(best.p.Id)).Success) OperationProjects++;
        }

        private void TryUpgradeInfra(Simulation sim, long monthly)
        {
            var s = sim.State;
            var config = sim.Config;
            int next = s.InfraLevel + 1;
            if (next >= config.InfraLevels.Count) return;
            if (s.Clients.Count < InfrastructureSystem.Level(config, s).ClientCapacity * InfraHeadroom) return;
            if (s.CashCents < config.InfraLevels[next].UpgradeCostCents + monthly * MinRunwayMonths) return;
            if (sim.Execute(new UpgradeInfraCommand()).Success) InfraUpgrades++;
        }

        private void TryHire(Simulation sim, long monthly)
        {
            var s = sim.State;
            var config = sim.Config;
            double backlog = s.Tasks.Where(t => t.Status != TaskStatus.Done && t.OutsourcedUntilMinutes == 0).Sum(t => t.EffortPoints - t.Progress);
            double weeklyCapacity = Workload.WeeklyCapacity(config, s, sim.Now);
            bool overloaded = UsesLevers && Workload.Load(config, s, sim.Now) > HireLoad;
            if (backlog <= weeklyCapacity * 1.5 && !overloaded) return;

            // Melhor custo-benefício: pontos efetivos (estágio rende metade) por real de custo mensal.
            var best = s.Candidates
                .Where(c => UsesLevers || !c.IsIntern)
                .OrderByDescending(c => c.Skill * (c.IsIntern ? config.InternWorkFactor : 1.0) / CandidateMonthlyCost(config, c))
                .FirstOrDefault();
            if (best == null) return;
            long costAfter = monthly + CandidateMonthlyCost(config, best);
            // Se a receita já paga a folha com a contratação, basta 1 mês de reserva; senão, 3.
            long netRevenue = (long)(s.Clients.Sum(c => c.MonthlyFeeCents) * (1 - config.RevenueTaxRate));
            int runway = UsesLevers && netRevenue >= costAfter ? MinRunwayMonths : RunwayMonthsToGrow;
            if (s.CashCents < costAfter * runway + config.RecruitmentCostCents) return;

            if (s.Employees.Count >= sim.OfficeCapacity)
            {
                int next = s.OfficeTier + 1;
                if (next >= config.OfficeTiers.Count) return;
                var tier = config.OfficeTiers[next];
                long rentDelta = tier.MonthlyRentCents - config.OfficeTiers[s.OfficeTier].MonthlyRentCents;
                if (s.CashCents < tier.UpgradeCostCents + (costAfter + rentDelta) * RunwayMonthsToGrow) return;
                if (sim.Execute(new UpgradeOfficeCommand()).Success) Upgrades++;
                else return;
            }

            if (sim.Execute(new HireCandidateCommand(best.Id)).Success)
            {
                Hires++;
                if (best.IsIntern) InternsHired++;
            }
        }

        private static long CandidateMonthlyCost(Game.Core.Config.SimulationConfig config, CandidateState c) =>
            FinanceSystem.MonthlyCost(config, new EmployeeState { MonthlySalaryCents = c.MonthlySalaryCents, IsIntern = c.IsIntern }).Cents;
    }
}
