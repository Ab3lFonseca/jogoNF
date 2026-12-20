using System.Text;
using Game.Core.Config;
using Game.Core.Events;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>
    /// Harness de balanceamento: roda campanhas sem engine e imprime a trajetória.
    /// Não valida números finos (o balanceamento muda); valida invariantes e gera relatório
    /// para análise humana (dotnet test --logger "console;verbosity=detailed").
    /// </summary>
    public class BalanceHarnessTests
    {
        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        public void FirstYear_TrajectoryReport(ulong seed)
        {
            var config = new SimulationConfig();
            var sim = new Simulation(NewGameFactory.Create(config, seed, "Fiscal Tech", "Fundador"), config);
            var report = new StringBuilder();
            report.AppendLine($"seed {seed}");
            sim.Events.Subscribe<ProductBecameMarketReady>(e => report.AppendLine($"  {e.OccurredAt}: produto pronto para o mercado"));
            sim.Events.Subscribe<FeatureReleased>(e => report.AppendLine($"  {e.OccurredAt}: feature {e.FeatureId} (v{e.ProductVersion})"));
            sim.Events.Subscribe<MonthClosed>(e => report.AppendLine(
                $"  {e.Year}-{e.Month:00}: receita {e.Revenue}, despesas {e.Expenses}, caixa {e.CashAfter}, clientes {sim.State.Clients.Count}"));
            sim.Events.Subscribe<BankruptcyDeclared>(e => report.AppendLine($"  {e.OccurredAt}: FALÊNCIA"));

            sim.AdvanceDays(365);
            TestContext.WriteLine(report.ToString());

            Assert.That(sim.State.Product.IsMarketReady, Is.True, "Com a configuração padrão, o MVP precisa sair no primeiro ano.");
            Assert.That(sim.State.Reputation, Is.InRange(0, 100));
        }
    }
}
