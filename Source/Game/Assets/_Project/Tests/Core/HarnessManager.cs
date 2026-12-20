using System.Linq;
using Game.Core.State;
using Game.Core.Systems;

namespace Game.Core.Tests
{
    /// <summary>
    /// Jogador automático simples, só para o harness de balanceamento: contrata quando o backlog passa
    /// da capacidade e o caixa aguenta, muda de escritório quando lota, demite quando o caixa aperta.
    /// Não é a IA do jogo; serve para medir se a economia comporta crescimento.
    /// </summary>
    internal sealed class HarnessManager
    {
        /// <summary>Meses de custo fixo que o gestor quer em caixa antes de aumentar a folha.</summary>
        private const int RunwayMonthsToGrow = 3;
        private const int RunwayMonthsToCut = 1;

        public int Hires { get; private set; }
        public int Fires { get; private set; }
        public int Upgrades { get; private set; }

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
