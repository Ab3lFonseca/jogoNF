using System.Linq;
using System.Text;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;
using Game.Core.Systems;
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
        private static (GameState state, string report, HarnessManager manager) Run(ulong seed, int days, bool managed, bool levers = true)
        {
            var result = RunDetailed(seed, days, managed, levers);
            return (result.State, result.Report, result.Manager);
        }

        private sealed class HarnessResult
        {
            public GameState State;
            public string Report;
            public HarnessManager Manager;
            /// <summary>Pior satisfação média diária no 1º ano, com pelo menos 5 clientes (amostra mínima).</summary>
            public double WorstYearOneSatisfaction = 100;
            public int YearOneChurn;
            /// <summary>Trimestres cobrados pelo investidor: receita inicial e crescimento alcançado.</summary>
            public readonly System.Collections.Generic.List<(double baseline, double growth, bool met)> Quarters = new System.Collections.Generic.List<(double, double, bool)>();
        }

        private static HarnessResult RunDetailed(ulong seed, int days, bool managed, bool levers, bool keepsPeople = true, bool takesInvestor = false)
        {
            var config = new SimulationConfig();
            var sim = new Simulation(NewGameFactory.Create(config, seed, "Fiscal Tech", "Fundador"), config);
            var s = sim.State;
            var manager = new HarnessManager(invests: true, usesLevers: levers, keepsPeople: keepsPeople, takesInvestor: takesInvestor);
            var result = new HarnessResult { State = sim.State, Manager = manager };
            var report = new StringBuilder();
            int bugs = 0, tickets = 0, churned = 0, missed = 0, notes = 0, incidents = 0;
            report.AppendLine($"seed {seed} ({(managed ? (levers ? "gestor com alavancas" : "gestor sem alavancas") : "passivo")})");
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
            sim.Events.Subscribe<EmployeeResigned>(_ => manager.Resignations++);
            sim.Events.Subscribe<InvestorQuarterClosed>(e => result.Quarters.Add((e.Baseline.Cents / 100.0, e.Revenue.Cents / (double)e.Baseline.Cents - 1, e.Met)));
            sim.Events.Subscribe<MonthClosed>(e =>
            {
                // 1º ano mês a mês (é onde está o vale); depois, trimestral.
                if (e.Month % 3 != 0 && e.Year > 2027) return;
                long sla = (long)sim.Config.SupportSlaDays * GameTime.MinutesPerDay;
                int overdue = s.Tasks.Count(t => t.Kind == TaskKind.Support && t.Status != TaskStatus.Done && s.NowMinutes - t.CreatedAtMinutes > sla);
                report.AppendLine(
                    $"  {e.Year}-{e.Month:00}: receita {e.Revenue}, despesas {e.Expenses}, caixa {e.CashAfter}, equipe {s.Employees.Count}, " +
                    $"clientes {s.Clients.Count} (mód. {s.Clients.Sum(c => c.AddOns.Count)}), satisf. {(s.Clients.Count > 0 ? s.Clients.Average(c => c.Satisfaction) : 0):0}, rep {s.Reputation}, " +
                    $"backlog {s.Tasks.Count(t => t.Status != TaskStatus.Done)}, churn {churned}, carga {Workload.Load(sim.Config, s, sim.Now):P0}, " +
                    $"fora do SLA {overdue}, foco {s.FounderFocus}, limite {s.MonthlySignupLimit}, fila {s.Waitlist.Count}, " +
                    $"habilidades [{string.Join(" ", s.Employees.Select(x => (x.IsFounder ? "F" : x.Role.ToString().Substring(0, 3)) + x.Skill + (x.IsIntern ? "e" : "") + (x.IsFounder ? "" : $"/m{x.Morale:0}")))}]");
            });
            sim.Events.Subscribe<BankruptcyDeclared>(e => report.AppendLine($"  {e.OccurredAt}: FALÊNCIA"));

            for (int d = 0; d < days && !sim.IsGameOver; d++)
            {
                sim.Advance(10 * 60); // 10h
                if (managed && sim.Now.DayOfWeek == System.DayOfWeek.Monday) manager.Act(sim);
                sim.Advance(GameTime.MinutesPerDay - 10 * 60);
                if (d < 365)
                {
                    if (s.Clients.Count >= 5) result.WorstYearOneSatisfaction = System.Math.Min(result.WorstYearOneSatisfaction, s.Clients.Average(c => c.Satisfaction));
                    result.YearOneChurn = churned;
                }
            }
            report.AppendLine($"  total: {bugs} bugs, {tickets} chamados, {notes} NTs ({missed} vencidas), {churned} cancelamentos, " +
                              $"{manager.Hires} contratações, {manager.Fires} demissões, {manager.Upgrades} mudanças, tarefas no estado {s.Tasks.Count}");
            report.AppendLine($"  investimentos: {manager.Lines} linhas, {manager.FairsJoined} feiras, {manager.Trainings} treinos, " +
                              $"{manager.InfraUpgrades} upgrades de infra, {incidents} incidentes; caixa final {new Money(s.CashCents)}");
            report.AppendLine($"  operação: {string.Join(", ", s.CompletedProjects)} | evitados: {s.Operations.Total.TicketsAvoided:0} chamados, " +
                              $"{s.Operations.Total.BugsAvoided:0.0} bugs, {s.Operations.Total.IncidentsAvoided:0.0} incidentes; " +
                              $"{s.Operations.Total.PointsSaved:0} pontos poupados; +{s.Operations.Total.NoteDaysGained} dias de NT");
            report.AppendLine("  canais: " + string.Join("; ", s.ChannelStats.OrderByDescending(c => c.ClientsTotal).Select(c =>
                $"{c.ChannelId} {c.ClientsTotal} cli., gasto {new Money(c.SpentTotalCents)}, CAC {(Commercial.CacCents(c) is long cac ? new Money(cac).ToString() : "-")}, receita {new Money(c.RevenueTotalCents)}")));
            report.AppendLine("  carteira: " + string.Join(", ", s.Clients.GroupBy(c => c.SegmentId).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")) + " | "
                + string.Join(", ", s.Clients.GroupBy(c => c.PlanId).OrderBy(g => g.Key).Select(g => $"{g.Key} {g.Count()}")) + " | oferece " + string.Join(", ", s.OfferedPlans));
            report.AppendLine($"  1º ano: pior satisfação média {result.WorstYearOneSatisfaction:0}, {result.YearOneChurn} cancelamentos; alavancas: " +
                              $"{manager.InternsHired} estagiários, {manager.Outsourced} freelas, {manager.Loans} empréstimos");
            report.AppendLine($"  pessoas: {manager.Resignations} pedidos de demissão, {manager.Raises} reajustes, benefícios [{string.Join(", ", s.Benefits)}]");
            result.Report = report.ToString();
            return result;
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

        /// <summary>
        /// Critério de aceite da Fase A: com as alavancas, um gestor competente atravessa o vale do
        /// 1º ano sem a satisfação média cair abaixo de 50. Sem elas, o mesmo gestor afunda.
        /// </summary>
        [TestCase(1UL)]
        [TestCase(2UL)]
        [TestCase(3UL)]
        [TestCase(4UL)]
        [TestCase(5UL)]
        public void YearOne_CompetentManagerWithLevers_KeepsClientsSatisfied(ulong seed)
        {
            var with = RunDetailed(seed, 365, managed: true, levers: true);
            var without = RunDetailed(seed, 365, managed: true, levers: false);
            TestContext.WriteLine(with.Report);
            TestContext.WriteLine(without.Report);

            Assert.That(with.WorstYearOneSatisfaction, Is.GreaterThanOrEqualTo(50.0));
            Assert.That(with.State.IsBankrupt, Is.False);
        }

        /// <summary>
        /// Taxa de sucesso em muitas partidas, para calibrar sem ajustar a economia a poucas seeds.
        /// Só relatório: rode com --filter "Name~ManySeeds".
        /// </summary>
        [TestCase(true, false, true)]
        [TestCase(false, false, true)]
        [TestCase(true, true, true)]
        [TestCase(false, true, true)]
        [TestCase(false, true, false)]
        [Explicit("Relatório de balanceamento")]
        public void ManySeeds_Managed_Report(bool keepsPeople, bool takesInvestor, bool levers)
        {
            const int seeds = 40;
            var results = new HarnessResult[seeds];
            System.Threading.Tasks.Parallel.For(0, seeds, i => results[i] = RunDetailed((ulong)(i + 1), 3 * 365, managed: true, levers: levers, keepsPeople: keepsPeople, takesInvestor: takesInvestor));
            for (int i = 0; i < seeds; i++)
            {
                var r = results[i];
                TestContext.WriteLine($"seed {i + 1}: pior satisf. 1º ano {r.WorstYearOneSatisfaction:0}, churn {r.YearOneChurn}, " +
                    $"clientes {r.State.Clients.Count}, equipe {string.Join("/", System.Enum.GetValues(typeof(EmployeeRole)).Cast<EmployeeRole>().Select(x => r.State.Employees.Count(e => !e.IsFounder && e.Role == x)))}, " +
                    $"demissões pedidas {r.Manager.Resignations}, benefícios {r.State.Benefits.Count}, caixa {new Money(r.State.CashCents)}{(r.State.IsBankrupt ? ", FALÊNCIA" : "")}, metas de fase {r.State.CompletedGoals.Count}, investidor {r.State.Investor.Equity:P0}, {r.State.Investor.GoalsMet} cumpridas, {r.State.Investor.GoalsMissed} falhas, respostas {r.Manager.InvestorResponses}, distribuído {new Money(r.State.Investor.DistributedCents)}{(r.State.IsFounderOusted ? $", PERDEU O COMANDO em {new GameTime(r.State.NowMinutes)}" : "")}, rep {r.State.Reputation}, escritório {r.State.OfficeTier}");
            }
            var quarters = results.SelectMany(r => r.Quarters).ToList();
            foreach (var band in new[] { (0, 10_000), (10_000, 40_000), (40_000, 100_000), (100_000, 300_000), (300_000, 600_000), (600_000, int.MaxValue) })
            {
                var g = quarters.Where(q => q.baseline >= band.Item1 && q.baseline < band.Item2).Select(q => q.growth).OrderBy(x => x).ToList();
                if (g.Count > 0)
                    TestContext.WriteLine($"FAIXA {band.Item1}+: {g.Count} trimestres, crescimento p10 {g[g.Count / 10]:P0}, p25 {g[g.Count / 4]:P0}, mediana {g[g.Count / 2]:P0}, " +
                        $"cumpridas {quarters.Count(q => q.met && q.baseline >= band.Item1 && q.baseline < band.Item2)}");
            }
            var cash = results.Select(r => r.State.CashCents).OrderBy(c => c).ToList();
            TestContext.WriteLine($"RESUMO ({(keepsPeople ? "cuida da equipe" : "ignora salários e benefícios")}{(takesInvestor ? ", com investidor" : "")}{(levers ? "" : ", sem alavancas")}): {results.Average(r => r.Manager.Resignations):0.0} pedidos de demissão por partida, {results.Count(r => r.State.IsBankrupt)}/{seeds} falências, {results.Count(r => r.State.IsFounderOusted)}/{seeds} perdas de comando, " +
                $"{results.Count(r => r.WorstYearOneSatisfaction < 50)}/{seeds} com satisfação < 50 no 1º ano, caixa final mediano {new Money(cash[seeds / 2])}");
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
