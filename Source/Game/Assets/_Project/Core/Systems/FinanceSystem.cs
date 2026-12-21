using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Fechamento mensal no primeiro minuto de cada mês: recebe as mensalidades e paga imposto sobre a
    /// receita, aluguel do escritório, infraestrutura, ferramentas dos projetos de operação, anúncios e parceria, benefícios, parcela de empréstimo, salários, encargos dos contratados e custo por funcionário.
    /// Do lucro que sobrar, o investidor leva a parte dele.
    /// Três meses seguidos com caixa negativo levam à falência. Pro rata fica para depois.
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
            // Bolsa de estágio não tem encargos de CLT; o fundador recebe pró-labore.
            if (employee.IsIntern) return new Money(employee.MonthlySalaryCents + config.InternOverheadMonthlyCents);
            long charges = employee.IsFounder ? 0 : RoundCents(employee.MonthlySalaryCents * config.PayrollChargesRate);
            return new Money(employee.MonthlySalaryCents + charges + config.EmployeeOverheadMonthlyCents);
        }

        /// <summary>Limite de crédito hoje: base + k × receita recorrente, com teto, arredondado para R$ 1.000.</summary>
        public static long LoanLimitCents(SimulationConfig config, GameState state)
        {
            long mrr = 0;
            foreach (var c in state.Clients) mrr += c.MonthlyFeeCents;
            double limit = Math.Min(config.LoanMaxLimitCents, config.LoanBaseLimitCents + config.LoanLimitPerMonthlyRevenue * mrr);
            const long step = 1_000_00;
            return (long)Math.Floor(limit / step) * step;
        }

        /// <summary>Parcela fixa da tabela Price.</summary>
        public static long LoanInstallmentCents(SimulationConfig config, long principalCents)
        {
            double i = config.LoanMonthlyInterestRate;
            int n = config.LoanInstallments;
            double pmt = i == 0 ? principalCents / (double)n : principalCents * i / (1.0 - Math.Pow(1.0 + i, -n));
            return (long)Math.Ceiling(pmt);
        }

        /// <summary>Folha e custos fixos previstos para o próximo fechamento, sem imposto (a receita ainda não é conhecida).</summary>
        public static Money ProjectedMonthlyCosts(SimulationConfig config, GameState state)
        {
            var total = new Money(config.OfficeTiers[ClampTier(config, state.OfficeTier)].MonthlyRentCents
                + InfrastructureSystem.Level(config, state).MonthlyCostCents
                + Operations.Effects(config, state).MonthlyCostCents
                + Commercial.MonthlyMarketingCents(config, state)
                + People.MonthlyBenefitsCents(config, state));
            foreach (var e in state.Employees) total += MonthlyCost(config, e);
            if (state.LoanInstallmentsLeft > 0) total += new Money(NextInstallmentCents(config, state));
            return total;
        }

        internal static long RoundCents(double cents) => (long)Math.Round(cents, MidpointRounding.AwayFromZero);

        private int ClampTier(int tier) => ClampTier(_config, tier);

        private static int ClampTier(SimulationConfig config, int tier) => Math.Max(0, Math.Min(config.OfficeTiers.Count - 1, tier));

        /// <summary>Próxima parcela: a fixa, ou o saldo com juros na última (absorve o arredondamento).</summary>
        private static long NextInstallmentCents(SimulationConfig config, GameState state)
        {
            if (state.LoanInstallmentsLeft <= 0) return 0;
            if (state.LoanInstallmentsLeft == 1) return state.LoanBalanceCents + RoundCents(state.LoanBalanceCents * config.LoanMonthlyInterestRate);
            return state.LoanInstallmentCents;
        }

        /// <summary>Amortiza uma parcela: juros sobre o saldo, o resto abate o principal.</summary>
        private long PayInstallment(GameTime now)
        {
            if (_state.LoanInstallmentsLeft <= 0) return 0;
            long payment = NextInstallmentCents(_config, _state);
            long interest = RoundCents(_state.LoanBalanceCents * _config.LoanMonthlyInterestRate);
            _state.LoanBalanceCents = Math.Max(0, _state.LoanBalanceCents - (payment - interest));
            _state.LoanInstallmentsLeft--;
            if (_state.LoanInstallmentsLeft == 0)
            {
                _state.LoanBalanceCents = 0;
                _state.LoanInstallmentCents = 0;
                _bus.Publish(new LoanPaidOff(now, early: false));
            }
            return payment;
        }

        public void Tick(in TickContext context)
        {
            if (!context.Now.IsStartOfMonth || _state.IsBankrupt) return;

            var closedMonth = context.Now.AddMinutes(-1);
            var revenue = Money.Zero;
            foreach (var client in _state.Clients)
            {
                if (client.SignedAtMinutes >= context.Now.TotalMinutes) continue;
                revenue += new Money(client.MonthlyFeeCents);
                Commercial.RecordRevenue(_state, client.ChannelId, client.MonthlyFeeCents);
            }

            var taxes = new Money(RoundCents(revenue.Cents * _config.RevenueTaxRate));
            var expenses = taxes + new Money(_config.OfficeTiers[ClampTier(_state.OfficeTier)].MonthlyRentCents)
                + new Money(InfrastructureSystem.Level(_config, _state).MonthlyCostCents)
                + new Money(Operations.Effects(_config, _state).MonthlyCostCents)
                + new Money(_state.MarketingAccruedCents)
                + new Money(_state.BenefitsAccruedCents);
            _state.MarketingAccruedCents = 0;
            _state.BenefitsAccruedCents = 0;
            foreach (var project in _config.OperationProjects)
                if (project.ChannelLeadsPerDay > 0 && Operations.IsDone(_state, project.Id))
                    Commercial.RecordSpend(_state, project.ChannelId, project.MonthlyCostCents);
            foreach (var employee in _state.Employees)
            {
                var cost = MonthlyCost(_config, employee);
                expenses += cost;
                // A folha de vendas é o custo do canal da equipe de vendas.
                if (!employee.IsFounder && employee.Role == EmployeeRole.Sales) Commercial.RecordSpend(_state, Commercial.SalesTeam, cost.Cents);
            }
            expenses += new Money(PayInstallment(context.Now));

            var cash = new Money(_state.CashCents) + revenue - expenses;
            // Lucro distribuído ao investidor, conforme a participação.
            long distribution = Investors.DistributionCents(_state, (revenue - expenses).Cents, cash.Cents);
            if (distribution > 0)
            {
                _state.Investor.DistributedCents += distribution;
                expenses += new Money(distribution);
                cash -= new Money(distribution);
            }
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
