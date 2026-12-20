using System.Linq;
using System.Text;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.State;
using NUnit.Framework;

namespace Game.Core.Tests
{
    /// <summary>
    /// Harness de balanceamento: roda campanhas sem engine e imprime a trajetória.
    /// Não valida números finos (o balanceamento muda); valida invariantes e gera relatório
    /// para análise humana (dotnet test --logger "console;verbosity=detailed").
    /// O jogador aqui é passivo: o fundador trabalha sozinho, na ordem de prioridade padrão.
    /// </summary>
    public class BalanceHarnessTests
    {
        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        [TestCase(4UL)]
        [TestCase(5UL)]
        public void TwoYears_TrajectoryReport(ulong seed)
        {
            var config = new SimulationConfig();
            var sim = new Simulation(NewGameFactory.Create(config, seed, "Fiscal Tech", "Fundador"), config);
            var s = sim.State;
            var report = new StringBuilder();
            int bugs = 0, requests = 0, churned = 0;
            report.AppendLine($"seed {seed}");
            sim.Events.Subscribe<ProductBecameMarketReady>(e => report.AppendLine($"  {e.OccurredAt}: produto pronto para o mercado"));
            sim.Events.Subscribe<TaskCreated>(e => { if (e.Kind == TaskKind.Bug) bugs++; else if (e.Kind == TaskKind.Feature) requests++; });
            sim.Events.Subscribe<ClientChurned>(_ => churned++);
            sim.Events.Subscribe<TechnicalNotePublished>(e => report.AppendLine($"  {e.OccurredAt}: {e.Code} publicada, vigência {e.EffectiveAt}"));
            sim.Events.Subscribe<TechnicalNoteDelivered>(e => report.AppendLine(
                $"  {e.OccurredAt}: {e.Code} entregue {(e.Late ? "COM ATRASO" : e.Early ? "antecipada" : "no prazo")}"));
            sim.Events.Subscribe<TechnicalNoteMissed>(e => report.AppendLine($"  {e.OccurredAt}: {e.Code} VENCIDA sem entrega"));
            sim.Events.Subscribe<MonthClosed>(e => report.AppendLine(
                $"  {e.Year}-{e.Month:00}: receita {e.Revenue}, despesas {e.Expenses}, caixa {e.CashAfter}, " +
                $"clientes {s.Clients.Count}, satisf. média {(s.Clients.Count > 0 ? s.Clients.Average(c => c.Satisfaction) : 0):0}, " +
                $"rep {s.Reputation}, bugs abertos {s.Tasks.Count(t => t.Kind == TaskKind.Bug && t.Status != TaskStatus.Done)}, churn acum. {churned}"));
            sim.Events.Subscribe<BankruptcyDeclared>(e => report.AppendLine($"  {e.OccurredAt}: FALÊNCIA"));

            sim.AdvanceDays(730);
            report.AppendLine($"  total: {bugs} bugs, {requests} pedidos/features criados, {churned} cancelamentos, {s.TechnicalNotes.Count} NTs");
            TestContext.WriteLine(report.ToString());

            Assert.That(s.Product.IsMarketReady, Is.True, "Com a configuração padrão, o MVP precisa sair no primeiro ano.");
            Assert.That(s.Reputation, Is.InRange(0, 100));
            Assert.That(s.TechnicalNotes, Is.Not.Empty, "Em dois anos o fisco precisa ter publicado ao menos uma NT.");
            Assert.That(s.Clients.All(c => c.Satisfaction >= 0 && c.Satisfaction <= 100), Is.True);
        }
    }
}
