using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Fechamento mensal no primeiro minuto de cada mês: recebe as mensalidades, paga
    /// salários e custos fixos. Três meses seguidos com caixa negativo levam à falência.
    /// Impostos, empréstimos e cobrança proporcional (pro rata) entram na Fase 1.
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

        public void Tick(in TickContext context)
        {
            if (!context.Now.IsStartOfMonth || _state.IsBankrupt) return;

            var closedMonth = context.Now.AddMinutes(-1);
            var revenue = Money.Zero;
            foreach (var client in _state.Clients)
            {
                if (client.SignedAtMinutes < context.Now.TotalMinutes) revenue += new Money(client.MonthlyFeeCents);
            }

            var expenses = new Money(_config.FixedMonthlyCostsCents);
            foreach (var employee in _state.Employees) expenses += new Money(employee.MonthlySalaryCents);

            var cash = new Money(_state.CashCents) + revenue - expenses;
            _state.CashCents = cash.Cents;
            _state.ConsecutiveNegativeMonths = cash.IsNegative ? _state.ConsecutiveNegativeMonths + 1 : 0;

            _bus.Publish(new MonthClosed(context.Now, closedMonth.Year, closedMonth.Month, revenue, expenses, cash));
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
