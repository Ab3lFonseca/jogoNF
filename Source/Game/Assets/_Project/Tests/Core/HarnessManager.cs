using System.Linq;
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
        private const int RunwayMonthsToCut = 1;
        /// <summary>Meses de custo fixo que precisam sobrar depois de um investimento opcional.</summary>
        private const int RunwayMonthsAfterInvestment = 4;
        /// <summary>Fração da capacidade da infraestrutura em que o gestor já migra.</summary>
        private const double InfraHeadroom = 0.85;

        public bool Invests { get; }
        public int Hires { get; private set; }
        public int Fires { get; private set; }
        public int Upgrades { get; private set; }
        public int Lines { get; private set; }
        public int Campaigns { get; private set; }
        public int Trainings { get; private set; }
        public int InfraUpgrades { get; private set; }

        public HarnessManager(bool invests = true) => Invests = invests;

        public void Act(Simulation sim)
        {
            var s = sim.State;
            var config = sim.Config;
            long monthly = FinanceSystem.ProjectedMonthlyCosts(config, s).Cents;

            if (s.CashCents < monthly * RunwayMonthsToCut)
            {
                var weakest = s.Employees.Where(e => !e.IsFounder).OrderBy(e => e.Skill).FirstOrDefault();
                if (weakest != null && sim.Execute(new FireEmployeeCommand(weakest.Id)).Success) Fires++;
                return;
            }

            // Infraestrutura é obrigatória para crescer: vem antes de qualquer outro gasto.
            if (Invests) TryUpgradeInfra(sim, monthly);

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

            if (ClientSystem.ActiveCampaign(config, s, sim.Now) == null && s.Product.IsMarketReady)
            {
                var campaign = config.MarketingCampaigns.Where(c => s.CashCents - c.CostCents >= reserve * 2)
                    .OrderByDescending(c => c.CostCents).FirstOrDefault();
                if (campaign != null && sim.Execute(new LaunchMarketingCommand(campaign.Id)).Success) Campaigns++;
            }

            foreach (var e in s.Employees.Where(e => e.Skill < 90 && sim.CanTrainNow(e)).OrderBy(e => e.Skill))
            {
                if (s.CashCents - config.TrainingCostCents < reserve) break;
                if (sim.Execute(new TrainEmployeeCommand(e.Id)).Success) Trainings++;
            }
        }

        private void TryUpgradeInfra(Simulation sim, long monthly)
        {
            var s = sim.State;
            var config = sim.Config;
            int next = s.InfraLevel + 1;
            if (next >= config.InfraLevels.Count) return;
            if (s.Clients.Count < InfrastructureSystem.Level(config, s).ClientCapacity * InfraHeadroom) return;
            if (s.CashCents < config.InfraLevels[next].UpgradeCostCents + monthly * RunwayMonthsToCut) return;
            if (sim.Execute(new UpgradeInfraCommand()).Success) InfraUpgrades++;
        }

        private void TryHire(Simulation sim, long monthly)
        {
            var s = sim.State;
            var config = sim.Config;
            double backlog = s.Tasks.Where(t => t.Status != TaskStatus.Done).Sum(t => t.EffortPoints - t.Progress);
            // Pontos por semana: 9 h × 60 min × 5 dias × habilidade × ~0,75 de energia média.
            double weeklyCapacity = s.Employees.Sum(e => 2_700 * 0.75 * e.Skill / 100.0);
            if (backlog <= weeklyCapacity * 1.5) return;

            var best = s.Candidates.OrderByDescending(c => c.Skill / (double)c.MonthlySalaryCents).FirstOrDefault();
            if (best == null) return;
            long costAfter = monthly + (long)(best.MonthlySalaryCents * (1 + config.PayrollChargesRate)) + config.EmployeeOverheadMonthlyCents;
            if (s.CashCents < costAfter * RunwayMonthsToGrow + config.RecruitmentCostCents) return;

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

            if (sim.Execute(new HireCandidateCommand(best.Id)).Success) Hires++;
        }
    }
}
