using System.Collections.Generic;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;
using Game.Infrastructure.Save;
using NUnit.Framework;

namespace Game.Core.Tests
{
    public class SimulationTests
    {
        private static Simulation NewSimulation(out GameState state, SimulationConfig config = null, ulong seed = 12345)
        {
            config = config ?? new SimulationConfig();
            state = NewGameFactory.Create(config, seed, "Fiscal Tech", "Fundador");
            return new Simulation(state, config);
        }

        [Test]
        public void NewGame_FounderAloneWithMvpBacklog()
        {
            NewSimulation(out var state);
            Assert.That(state.Employees.Count, Is.EqualTo(1));
            Assert.That(state.Employees[0].IsFounder, Is.True);
            Assert.That(state.Tasks.Count, Is.EqualTo(3));
            Assert.That(state.Product.IsMarketReady, Is.False);
            Assert.That(state.Clients, Is.Empty);
        }

        [Test]
        public void Founder_OnlyWorksDuringBusinessHours()
        {
            var sim = NewSimulation(out var state);
            sim.Advance(8 * GameTime.MinutesPerHour); // segunda 00:00 → 08:00
            Assert.That(state.Tasks[0].Progress, Is.EqualTo(0));

            sim.Advance(2 * GameTime.MinutesPerHour); // → 10:00
            Assert.That(state.Tasks[0].Progress, Is.GreaterThan(0));
            Assert.That(state.Tasks[0].Status, Is.EqualTo(TaskStatus.InProgress));
        }

        [Test]
        public void Founder_CompletesMvpAndProductBecomesMarketReady()
        {
            var sim = NewSimulation(out var state);
            var completed = new List<string>();
            bool marketReady = false;
            sim.Events.Subscribe<TaskCompleted>(e => completed.Add(e.DefinitionId));
            sim.Events.Subscribe<ProductBecameMarketReady>(_ => marketReady = true);

            sim.AdvanceDays(60);

            Assert.That(completed, Does.Contain("nfe.mvp"));
            Assert.That(marketReady, Is.True);
            Assert.That(state.Product.Features, Does.Contain("nfe.emissao_autorizacao"));
            Assert.That(state.Product.Version, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void Clients_OnlySignAfterProductIsMarketReady()
        {
            var sim = NewSimulation(out var state);
            long marketReadyAt = -1;
            long firstClientAt = -1;
            sim.Events.Subscribe<ProductBecameMarketReady>(e => marketReadyAt = e.OccurredAt.TotalMinutes);
            sim.Events.Subscribe<ClientSigned>(e => { if (firstClientAt < 0) firstClientAt = e.OccurredAt.TotalMinutes; });

            sim.AdvanceDays(180);

            Assert.That(marketReadyAt, Is.GreaterThan(0));
            Assert.That(state.Clients.Count, Is.GreaterThan(0));
            Assert.That(firstClientAt, Is.GreaterThan(marketReadyAt));
        }

        [Test]
        public void Finance_ClosesMonthWithPayrollAndRevenue()
        {
            var config = new SimulationConfig();
            var sim = NewSimulation(out var state, config);
            var closings = new List<MonthClosed>();
            sim.Events.Subscribe<MonthClosed>(closings.Add);

            sim.AdvanceDays(28); // até 1/fev 00:00, primeiro fechamento

            Assert.That(closings.Count, Is.EqualTo(1));
            var jan = closings[0];
            Assert.That(jan.Year, Is.EqualTo(2027));
            Assert.That(jan.Month, Is.EqualTo(1));
            long expectedTaxes = (long)System.Math.Round(jan.Revenue.Cents * config.RevenueTaxRate, System.MidpointRounding.AwayFromZero);
            Assert.That(jan.Taxes.Cents, Is.EqualTo(expectedTaxes));
            Assert.That(jan.Expenses.Cents, Is.EqualTo(expectedTaxes + config.OfficeTiers[0].MonthlyRentCents
                + config.InfraLevels[0].MonthlyCostCents + config.FounderMonthlySalaryCents + config.EmployeeOverheadMonthlyCents),
                "Fundador: pró-labore + custo por cabeça, sem encargos de CLT.");
            Assert.That(state.CashCents, Is.EqualTo(config.StartingCashCents + jan.Revenue.Cents - jan.Expenses.Cents));
        }

        [Test]
        public void Bankruptcy_AfterConsecutiveNegativeMonths_StopsSimulation()
        {
            var config = new SimulationConfig
            {
                StartingCashCents = 0,
                BaseDailyLeadChance = 0,
                LeadChancePerReputation = 0, ReferralLeadsPerSatisfiedClient = 0,
                BankruptcyAfterNegativeMonths = 2,
            };
            var sim = NewSimulation(out var state, config);
            bool declared = false;
            sim.Events.Subscribe<BankruptcyDeclared>(_ => declared = true);

            long simulated = sim.AdvanceDays(365);

            Assert.That(declared, Is.True);
            Assert.That(sim.IsGameOver, Is.True);
            Assert.That(simulated, Is.LessThan(365L * GameTime.MinutesPerDay), "A simulação deve parar na falência.");
            Assert.That(sim.Execute(new AssignTaskCommand(state.Tasks[0].Id, state.Employees[0].Id)).ErrorCode, Is.EqualTo("game.over"));
        }

        [Test]
        public void Command_AssignTask_ValidatesAndReassigns()
        {
            var sim = NewSimulation(out var state);
            int founder = state.Employees[0].Id;
            int danfe = state.Tasks[1].Id;

            Assert.That(sim.Execute(new AssignTaskCommand(9999, founder)).ErrorCode, Is.EqualTo("task.not_found"));
            Assert.That(sim.Execute(new AssignTaskCommand(danfe, 9999)).ErrorCode, Is.EqualTo("employee.not_found"));

            Assert.That(sim.Execute(new AssignTaskCommand(danfe, founder)).Success, Is.True);
            sim.Advance(10 * GameTime.MinutesPerHour);
            Assert.That(state.Tasks[1].Progress, Is.GreaterThan(0), "O fundador deve trabalhar na tarefa atribuída.");
            Assert.That(state.Tasks[0].Progress, Is.EqualTo(0));
        }

        [Test]
        public void Simulation_IsDeterministicForSameSeed()
        {
            var serializer = new JsonSaveSerializer();
            string RunYear(ulong seed)
            {
                var sim = NewSimulation(out var state, seed: seed);
                sim.AdvanceDays(365);
                return serializer.Serialize(new Core.Save.SaveGame { State = state });
            }

            Assert.That(RunYear(777), Is.EqualTo(RunYear(777)));
            Assert.That(RunYear(777), Is.Not.EqualTo(RunYear(778)));
        }

        [Test]
        public void Config_InvalidValuesAreRejected()
        {
            var config = new SimulationConfig { WorkStartHour = 18, WorkEndHour = 9 };
            Assert.Throws<System.InvalidOperationException>(() => NewGameFactory.Create(config, 1, "X", "Y"));
        }
    }
}
