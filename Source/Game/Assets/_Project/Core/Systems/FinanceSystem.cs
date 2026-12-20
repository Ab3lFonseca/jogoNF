using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Fechamento mensal no primeiro minuto de cada mês: recebe as mensalidades e paga imposto sobre a
    /// receita, aluguel do escritório, infraestrutura, salários, encargos dos contratados e custo por funcionário.
    /// Três meses seguidos com caixa negativo levam à falência. Empréstimos e pro rata ficam para depois.
    /// </summary>
    public sealed class FinanceSystem : ISimulationSystem
    {
        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;
        private readonly ISimulationLogger _logger;

        public FinanceSystem(GameState state, SimulationConfig config, EventBus bus, ISimulationLogger logger)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _logger = logger ?? NullSimulationLogger.Instance;
        }

        /// <summary>Custo mensal de uma pessoa: salário, encargos (exceto pró-labore do fundador) e custo fixo por cabeça.</summary>
        public static Money MonthlyCost(SimulationConfig config, EmployeeState employee)
        {
            long charges = employee.IsFounder ? 0 : RoundCents(employee.MonthlySalaryCents * config.PayrollChargesRate);
            return new Money(employee.MonthlySalaryCents + charges + config.EmployeeOverheadMonthlyCents);
        }

        /// <summary>Folha e custos fixos previstos para o próximo fechamento, sem imposto (a receita ainda não é conhecida).</summary>
        public static Money ProjectedMonthlyCosts(SimulationConfig config, GameState state)
        {
            var total = new Money(config.OfficeTiers[ClampTier(config, state.OfficeTier)].MonthlyRentCents
                + InfrastructureSystem.Level(config, state).MonthlyCostCents);
            foreach (var e in state.Employees) total += MonthlyCost(config, e);
            return total;
        }

        internal static long RoundCents(double cents) => (long)Math.Round(cents, MidpointRounding.AwayFromZero);

        private int ClampTier(int tier) => ClampTier(_config, tier);

        private static int ClampTier(SimulationConfig config, int tier) => Math.Max(0, Math.Min(config.OfficeTiers.Count - 1, tier));

        public void Tick(in TickContext context)
        {
            if (!context.Now.IsStartOfMonth || _state.IsBankrupt) return;

            var closedMonth = context.Now.AddMinutes(-1);
            var revenue = Money.Zero;
            foreach (var client in _state.Clients)
            {
                if (client.SignedAtMinutes < context.Now.TotalMinutes) revenue += new Money(client.MonthlyFeeCents);
            }

            var taxes = new Money(RoundCents(revenue.Cents * _config.RevenueTaxRate));
            var expenses = taxes + new Money(_config.OfficeTiers[ClampTier(_state.OfficeTier)].MonthlyRentCents)
                + new Money(InfrastructureSystem.Level(_config, _state).MonthlyCostCents);
            foreach (var employee in _state.Employees) expenses += MonthlyCost(_config, employee);

            var cash = new Money(_state.CashCents) + revenue - expenses;
            _state.CashCents = cash.Cents;
            _state.ConsecutiveNegativeMonths = cash.IsNegative ? _state.ConsecutiveNegativeMonths + 1 : 0;

            _bus.Publish(new MonthClosed(context.Now, closedMonth.Year, closedMonth.Month, revenue, expenses, cash, taxes));
            _logger.Info($"[Financeiro] {closedMonth.Year}-{closedMonth.Month:00}: receita {revenue}, despesas {expenses}, caixa {cash}");

            if (_state.ConsecutiveNegativeMonths >= _config.BankruptcyAfterNegativeMonths)
            {
                _state.IsBankrupt = true;
                _bus.Publish(new BankruptcyDeclared(context.Now, cash));
                _logger.Warning($"[Financeiro] Falência declarada em {context.Now} com caixa {cash}.");
            }
        }
    }
}
