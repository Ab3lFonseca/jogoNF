using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Regras do investidor (opcional), em funções puras usadas também pela interface: ofertas, metas trimestrais,
    /// distribuição de lucro e recompra. Sem participação ativa (<see cref="IsActive"/> falso) nada aqui tem efeito.
    /// </summary>
    public static class Investors
    {
        public static bool IsActive(GameState state) => state.Investor.Equity > 0;

        public static long MonthlyRevenueCents(GameState state)
        {
            long total = 0;
            foreach (var c in state.Clients) total += c.MonthlyFeeCents;
            return total;
        }

        public static double AverageSatisfaction(GameState state)
        {
            if (state.Clients.Count == 0) return 0;
            double sum = 0;
            foreach (var c in state.Clients) sum += c.Satisfaction;
            return sum / state.Clients.Count;
        }

        public static InvestorRoundDefinition Find(SimulationConfig config, string roundId) => config.InvestorRounds.Find(r => r.Id == roundId);

        /// <summary>Quanto a rodada põe em caixa hoje: múltiplo da receita recorrente, com piso e teto, em múltiplos de R$ 1.000.</summary>
        public static long OfferCents(InvestorRoundDefinition round, GameState state)
        {
            const long step = 1_000_00;
            double amount = Math.Max(round.MinAmountCents, Math.Min(round.MaxAmountCents, round.RevenueMultiple * MonthlyRevenueCents(state)));
            return (long)Math.Floor(amount / step) * step;
        }

        /// <summary>Código de erro que impede aceitar a rodada, ou null.</summary>
        public static string BlockReason(GameState state, InvestorRoundDefinition round)
        {
            if (round == null) return "investor.unknown_round";
            if (state.Investor.RoundsTaken.Contains(round.Id)) return "investor.round_taken";
            if (!state.Product.IsMarketReady) return "product.not_ready";
            if (state.Investor.Pressure > 0) return "investor.under_pressure";
            if (state.Clients.Count < round.RequiredClients) return "investor.clients_required";
            if (MonthlyRevenueCents(state) < round.RequiredRevenueCents) return "investor.revenue_required";
            if (state.Reputation < round.RequiredReputation) return "investor.reputation_required";
            return null;
        }

        /// <summary>Crescimento trimestral cobrado: o da rodada mais exigente, menor quanto maior a empresa.</summary>
        public static double GrowthTarget(SimulationConfig config, GameState state, long baselineCents)
        {
            double growth = 0;
            foreach (string id in state.Investor.RoundsTaken) growth = Math.Max(growth, Find(config, id)?.QuarterlyGrowth ?? 0);
            double half = config.InvestorGrowthHalfRevenueCents;
            return Math.Max(config.InvestorMinQuarterlyGrowth, growth * half / (half + baselineCents));
        }

        /// <summary>Primeiro dia do próximo trimestre civil.</summary>
        public static GameTime NextQuarterStart(GameTime now)
        {
            var date = now.ToDateTime();
            var start = new DateTime(date.Year, (date.Month - 1) / 3 * 3 + 1, 1).AddMonths(3);
            return new GameTime((long)(start - GameTime.Epoch).TotalMinutes);
        }

        /// <summary>Resultado mensal projetado com a carteira de hoje, depois do imposto e antes da distribuição.</summary>
        public static long ProjectedMonthlyResultCents(SimulationConfig config, GameState state)
        {
            long revenue = MonthlyRevenueCents(state);
            return revenue - FinanceSystem.RoundCents(revenue * config.RevenueTaxRate) - FinanceSystem.ProjectedMonthlyCosts(config, state).Cents;
        }

        /// <summary>Parte do lucro do mês que vai para o investidor. Prejuízo ou caixa negativo não geram distribuição.</summary>
        public static long DistributionCents(GameState state, long monthResultCents, long cashAfterCents)
        {
            long distributable = Math.Min(monthResultCents, cashAfterCents);
            return distributable <= 0 ? 0 : FinanceSystem.RoundCents(distributable * state.Investor.Equity);
        }

        /// <summary>Preço para recomprar toda a participação: valor da empresa × fatia, com piso sobre o que foi investido.</summary>
        public static long BuybackCents(SimulationConfig config, GameState state)
        {
            if (!IsActive(state)) return 0;
            double market = state.Investor.Equity * config.InvestorValuationMultiple * MonthlyRevenueCents(state);
            return FinanceSystem.RoundCents(Math.Max(market, state.Investor.InvestedCents * config.InvestorMinBuybackMultiple));
        }

        public static bool RevenueGoalMet(GameState state) => MonthlyRevenueCents(state) >= state.Investor.GoalRevenueCents;

        public static bool SatisfactionGoalMet(SimulationConfig config, GameState state) => AverageSatisfaction(state) >= config.InvestorMinSatisfaction;

        /// <summary>A meta do trimestre, avaliada com a situação de hoje. No plano de cortes, basta não ter prejuízo.</summary>
        public static bool IsOnTarget(SimulationConfig config, GameState state) => state.Investor.Austerity
            ? ProjectedMonthlyResultCents(config, state) >= 0
            : RevenueGoalMet(state) && SatisfactionGoalMet(config, state);

        /// <summary>O investidor espera o jogador escolher entre plano de cortes e meta cheia.</summary>
        public static bool AwaitsResponse(GameState state) => state.Investor.ResponseUntilMinutes > state.NowMinutes;

        internal static void StartQuarter(SimulationConfig config, GameState state, GameTime endsAt)
        {
            var investor = state.Investor;
            long baseline = MonthlyRevenueCents(state);
            investor.BaselineRevenueCents = baseline;
            investor.GoalRevenueCents = (long)Math.Ceiling(baseline * (1 + GrowthTarget(config, state, baseline)));
            investor.GoalEndsAtMinutes = endsAt.TotalMinutes;
            investor.Austerity = false;
        }
    }

    /// <summary>
    /// Cobra a meta do trimestre no primeiro minuto do seguinte, depois do fechamento. Falhas seguidas escalam:
    /// aviso → exigência (o jogador escolhe a resposta) → o fundador perde o comando. Cumprir a meta cheia zera a pressão;
    /// cumprir o plano de cortes baixa um degrau.
    /// </summary>
    public sealed class InvestorSystem : ISimulationSystem
    {
        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;
        private readonly ISimulationLogger _logger;

        public InvestorSystem(GameState state, SimulationConfig config, EventBus bus, ISimulationLogger logger)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _logger = logger ?? NullSimulationLogger.Instance;
        }

        public void Tick(in TickContext context)
        {
            if (!context.Now.IsStartOfDay || _state.IsBankrupt || !Investors.IsActive(_state)) return;
            var investor = _state.Investor;
            if (context.Now.TotalMinutes < investor.GoalEndsAtMinutes) return;

            bool met = Investors.IsOnTarget(_config, _state);
            investor.ResponseUntilMinutes = 0;
            if (met)
            {
                investor.GoalsMet++;
                // O plano de cortes ganha tempo; só a meta cheia zera a pressão.
                investor.Pressure = investor.Austerity ? Math.Max(0, investor.Pressure - 1) : 0;
                _state.Reputation = Math.Min(100, _state.Reputation + _config.InvestorReputationPerGoal);
            }
            else
            {
                investor.GoalsMissed++;
                investor.Pressure++;
            }
            _bus.Publish(new InvestorQuarterClosed(context.Now, met, investor.Pressure, new Money(investor.BaselineRevenueCents),
                new Money(Investors.MonthlyRevenueCents(_state)), new Money(investor.GoalRevenueCents)));
            _logger.Info($"[Investidor] Trimestre encerrado: meta {(met ? "cumprida" : "descumprida")}, pressão {investor.Pressure}/{_config.InvestorMissesToOust}.");

            if (investor.Pressure >= _config.InvestorMissesToOust)
            {
                _state.IsFounderOusted = true;
                _bus.Publish(new FounderOusted(context.Now));
                _logger.Warning($"[Investidor] O fundador perdeu o comando em {context.Now}.");
                return;
            }

            Investors.StartQuarter(_config, _state, Investors.NextQuarterStart(context.Now));
            // Última etapa antes de perder o comando: o investidor exige uma resposta.
            if (investor.Pressure == _config.InvestorMissesToOust - 1)
                investor.ResponseUntilMinutes = context.Now.TotalMinutes + (long)_config.InvestorResponseDays * GameTime.MinutesPerDay;
        }
    }
}
