using System.Linq;
using System.Text;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>
    /// Harness de balanceamento: roda campanhas sem engine e imprime a trajetória trimestral.
    /// Não valida números finos (o balanceamento muda); valida invariantes e gera relatório
    /// para análise humana (dotnet test --logger "console;verbosity=detailed").
    /// </summary>
    public class BalanceHarnessTests
    {
        private static (GameState state, string report, HarnessManager manager) Run(ulong seed, int days, bool managed)
        {
            var config = new SimulationConfig();
            var sim = new Simulation(NewGameFactory.Create(config, seed, "Fiscal Tech", "Fundador"), config);
            var s = sim.State;
            var manager = new HarnessManager();
            var report = new StringBuilder();
            int bugs = 0, tickets = 0, churned = 0, missed = 0, notes = 0, incidents = 0;
            report.AppendLine($"seed {seed} ({(managed ? "gestor automático" : "passivo")})");
            sim.Events.Subscribe<ProductBecameMarketReady>(e => report.AppendLine($"  {e.OccurredAt}: produto pronto para o mercado"));
            sim.Events.Subscribe<TaskCreated>(e => { if (e.Kind == TaskKind.Bug) bugs++; else if (e.Kind == TaskKind.Support) tickets++; });
            sim.Events.Subscribe<ClientChurned>(_ => churned++);
            sim.Events.Subscribe<TechnicalNotePublished>(_ => notes++);
            sim.Events.Subscribe<TechnicalNoteMissed>(e => { missed++; report.AppendLine($"  {e.OccurredAt}: {e.Code} VENCIDA"); });
            sim.Events.Subscribe<OfficeUpgraded>(e => report.AppendLine($"  {e.OccurredAt}: mudou para {e.TierId}"));
            sim.Events.Subscribe<InfraUpgraded>(e => report.AppendLine($"  {e.OccurredAt}: infraestrutura {e.LevelId}"));
            sim.Events.Subscribe<ProductLineStarted>(e => report.AppendLine($"  {e.OccurredAt}: iniciou {e.LineId}"));
            sim.Events.Subscribe<FeatureReleased>(e => { if (e.FeatureId.StartsWith("linha.")) report.AppendLine($"  {e.OccurredAt}: lançou {e.FeatureId}"); });
            sim.Events.Subscribe<InfraIncident>(_ => incidents++);
            sim.Events.Subscribe<MonthClosed>(e =>
            {
                if (e.Month % 3 != 0) return;
                report.AppendLine(
                    $"  {e.Year}-{e.Month:00}: receita {e.Revenue}, despesas {e.Expenses}, caixa {e.CashAfter}, equipe {s.Employees.Count}, " +
                    $"clientes {s.Clients.Count} (mód. {s.Clients.Sum(c => c.AddOns.Count)}), satisf. {(s.Clients.Count > 0 ? s.Clients.Average(c => c.Satisfaction) : 0):0}, rep {s.Reputation}, " +
                    $"backlog {s.Tasks.Count(t => t.Status != TaskStatus.Done)}, churn {churned}");
            });
            sim.Events.Subscribe<BankruptcyDeclared>(e => report.AppendLine($"  {e.OccurredAt}: FALÊNCIA"));

            for (int d = 0; d < days && !sim.IsGameOver; d++)
            {
                sim.Advance(10 * 60); // 10h
                if (managed && sim.Now.DayOfWeek == System.DayOfWeek.Monday) manager.Act(sim);
                sim.Advance(GameTime.MinutesPerDay - 10 * 60);
            }
            report.AppendLine($"  total: {bugs} bugs, {tickets} chamados, {notes} NTs ({missed} vencidas), {churned} cancelamentos, " +
                              $"{manager.Hires} contratações, {manager.Fires} demissões, {manager.Upgrades} mudanças, tarefas no estado {s.Tasks.Count}");
            report.AppendLine($"  investimentos: {manager.Lines} linhas, {manager.Campaigns} campanhas, {manager.Trainings} treinos, " +
                              $"{manager.InfraUpgrades} upgrades de infra, {incidents} incidentes; caixa final {new Money(s.CashCents)}");
            return (s, report.ToString(), manager);
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        [TestCase(4UL)]
        [TestCase(5UL)]
        public void ThreeYears_Managed_TrajectoryReport(ulong seed)
        {
            var (s, report, _) = Run(seed, 3 * 365, managed: true);
            TestContext.WriteLine(report);

            Assert.That(s.Product.IsMarketReady, Is.True, "Com a configuração padrão, o MVP precisa sair no primeiro ano.");
            Assert.That(s.Reputation, Is.InRange(0, 100));
            Assert.That(s.TechnicalNotes, Is.Not.Empty);
            Assert.That(s.Clients.All(c => c.Satisfaction >= 0 && c.Satisfaction <= 100), Is.True);
            Assert.That(s.Tasks.Count, Is.LessThan(2_000), "A poda precisa manter o estado limitado.");
        }

        [TestCase(1UL)]
        [TestCase(2UL)]
        public void TwoYears_Passive_TrajectoryReport(ulong seed)
        {
            var (s, report, _) = Run(seed, 2 * 365, managed: false);
            TestContext.WriteLine(report);
            Assert.That(s.Product.IsMarketReady, Is.True);
        }
    }
}
