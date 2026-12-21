using System;
using System.Collections.Generic;
using Game.Core.Config;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>Uma origem de interessados hoje: canal, volume esperado e mistura de segmentos.</summary>
    public readonly struct LeadSource
    {
        public readonly string ChannelId;
        public readonly double LeadsPerDay;
        /// <summary>Vazio = pesos do mercado (<c>ClientSegmentDefinition.MarketWeight</c>).</summary>
        public readonly List<SegmentWeight> Segments;

        public LeadSource(string channelId, double leadsPerDay, List<SegmentWeight> segments)
        {
            ChannelId = channelId;
            LeadsPerDay = leadsPerDay;
            Segments = segments;
        }
    }

    /// <summary>
    /// Comercial: canais, segmentos, planos e retorno por canal. Consultas puras sobre o estado; quem sorteia
    /// e assina clientes é o <see cref="ClientSystem"/>. "Interessado" é quem chega; vira cliente se aceitar
    /// um plano oferecido.
    /// </summary>
    public static class Commercial
    {
        public const string Organic = ClientDefaults.ChannelId;
        public const string Referral = "canal.indicacao";
        public const string Ads = "canal.anuncios";
        public const string Accountants = "canal.contadores";
        public const string Fairs = "canal.feiras";
        public const string Erp = "canal.erp";
        public const string Product = "canal.produto";
        public const string FounderSales = "canal.fundador";
        public const string SalesTeam = "canal.vendas";

        public static readonly string[] AllChannels = { Organic, Referral, Ads, Accountants, Fairs, Erp, Product, SalesTeam, FounderSales };

        /// <summary>Base para transformar custo mensal em diário e taxa diária em mensal.</summary>
        public const int DaysPerMonth = 30;

        // ---------- definições ----------

        /// <summary>Segmento por Id; um Id desconhecido (save de outra configuração) cai no padrão.</summary>
        public static ClientSegmentDefinition Segment(SimulationConfig config, string id)
        {
            foreach (var g in config.ClientSegments) if (g.Id == id) return g;
            foreach (var g in config.ClientSegments) if (g.Id == ClientDefaults.SegmentId) return g;
            throw new InvalidOperationException("Segmento padrão ausente.");
        }

        public static PricingPlanDefinition Plan(SimulationConfig config, string id)
        {
            foreach (var p in config.PricingPlans) if (p.Id == id) return p;
            foreach (var p in config.PricingPlans) if (p.Id == ClientDefaults.PlanId) return p;
            throw new InvalidOperationException("Plano padrão ausente.");
        }

        /// <summary>Quanto o cliente usa o suporte em relação à média: segmento × plano.</summary>
        public static double TicketFactor(SimulationConfig config, ClientState client) =>
            Segment(config, client.SegmentId).TicketFactor * Plan(config, client.PlanId).TicketFactor;

        /// <summary>Uso médio do suporte na carteira atual (1 sem clientes).</summary>
        public static double AverageTicketFactor(SimulationConfig config, GameState state)
        {
            if (state.Clients.Count == 0) return 1.0;
            double sum = 0;
            foreach (var c in state.Clients) sum += TicketFactor(config, c);
            return sum / state.Clients.Count;
        }

        /// <summary>Multiplica a chance de contratar a linha; 0 se o plano não aceita módulos.</summary>
        public static double AddOnFactor(SimulationConfig config, ClientState client, ProductLineDefinition line)
        {
            if (!Plan(config, client.PlanId).AllowsAddOns) return 0.0;
            foreach (var w in line.SegmentWeights)
                if (w.SegmentId == client.SegmentId && w.Weight > 0) return config.AddOnFactorTargetSegment;
            return config.AddOnFactorOtherSegment;
        }

        // ---------- canais ----------

        public static long AdBudgetCents(SimulationConfig config, int level) =>
            config.AdMonthlyBudgetsCents[Math.Max(0, Math.Min(config.AdMonthlyBudgetsCents.Count - 1, level))];

        public static double AdLeadsPerDay(SimulationConfig config, int level) =>
            config.AdMaxLeadsPerDay * (1.0 - Math.Exp(-AdBudgetCents(config, level) / (double)config.AdSaturationScaleCents));

        /// <summary>Indicação: cresce com os clientes satisfeitos e satura.</summary>
        public static double ReferralLeadsPerDay(SimulationConfig config, GameState state)
        {
            double weight = 0;
            foreach (var c in state.Clients)
                if (c.Satisfaction >= config.ReferralMinSatisfaction) weight += Segment(config, c.SegmentId).ReferralWeight;
            return config.ReferralMaxLeadsPerDay * (1.0 - Math.Exp(-weight * config.ReferralLeadsPerSatisfiedClient / config.ReferralMaxLeadsPerDay));
        }

        /// <summary>Origens ativas hoje, em ordem fixa (parte do determinismo).</summary>
        public static List<LeadSource> Sources(SimulationConfig config, GameState state, GameTime now)
        {
            var sources = new List<LeadSource>();
            Add(sources, config, Organic, config.BaseDailyLeadChance + state.Reputation * config.LeadChancePerReputation);
            Add(sources, config, Referral, ReferralLeadsPerDay(config, state));
            Add(sources, config, Ads, AdLeadsPerDay(config, state.AdBudgetLevel));
            if (state.AccountantPartnership) Add(sources, config, Accountants, config.AccountantPartnershipLeadsPerDay);
            foreach (var r in state.FairRegistrations)
            {
                var fair = FindFair(config, r.FairId);
                if (fair != null && fair.LeadsPerDay > 0 && now.TotalMinutes >= r.StartsAtMinutes && now.TotalMinutes < r.EndsAtMinutes)
                    sources.Add(new LeadSource(Fairs, fair.LeadsPerDay, fair.SegmentWeights));
            }
            foreach (var p in config.OperationProjects)
                if (p.ChannelLeadsPerDay > 0 && Operations.IsDone(state, p.Id)) Add(sources, config, p.ChannelId, p.ChannelLeadsPerDay);
            foreach (var l in config.ProductLines)
                if (l.LeadBonusPerDay > 0 && ProductLines.IsLaunched(state, l.Id)) sources.Add(new LeadSource(Product, l.LeadBonusPerDay, l.SegmentWeights));
            Add(sources, config, SalesTeam, People.SalesLeadsPerDay(config, state, now));
            if (state.FounderFocus == FounderFocus.Sales) Add(sources, config, FounderSales, config.FounderSalesLeadsPerDay);
            return sources;
        }

        private static void Add(List<LeadSource> sources, SimulationConfig config, string channelId, double leads)
        {
            if (leads > 0) sources.Add(new LeadSource(channelId, leads, ChannelSegments(config, channelId)));
        }

        public static List<SegmentWeight> ChannelSegments(SimulationConfig config, string channelId)
        {
            foreach (var c in config.Channels) if (c.Id == channelId) return c.SegmentWeights;
            throw new InvalidOperationException($"Canal {channelId} sem definição.");
        }

        // ---------- segmentos e planos ----------

        public static ClientSegmentDefinition PickSegment(SimulationConfig config, List<SegmentWeight> weights, DeterministicRandom rng)
        {
            double total = 0;
            foreach (var g in config.ClientSegments) total += WeightOf(g, weights);
            double roll = rng.NextDouble() * total;
            ClientSegmentDefinition last = null;
            foreach (var g in config.ClientSegments)
            {
                double w = WeightOf(g, weights);
                if (w <= 0) continue;
                last = g;
                roll -= w;
                if (roll < 0) return g;
            }
            return last; // arredondamento
        }

        private static double WeightOf(ClientSegmentDefinition segment, List<SegmentWeight> weights)
        {
            if (weights.Count == 0) return segment.MarketWeight;
            foreach (var w in weights)
                if (w.SegmentId == segment.Id) return w.Weight;
            return 0.0;
        }

        /// <summary>
        /// Plano que o interessado contrata, ou null se desiste. Quem não encontra o plano que queria leva o
        /// melhor oferecido abaixo dele; se só há planos mais caros, aceita o primeiro acima, com chance menor a cada degrau.
        /// </summary>
        public static PricingPlanDefinition PickPlan(SimulationConfig config, GameState state, ClientSegmentDefinition segment, DeterministicRandom rng)
        {
            double total = 0;
            foreach (double w in segment.PlanPreferences) total += w;
            double roll = rng.NextDouble() * total;
            int wanted = segment.PlanPreferences.Count - 1;
            for (int i = 0; i < segment.PlanPreferences.Count; i++)
            {
                roll -= segment.PlanPreferences[i];
                if (roll < 0) { wanted = i; break; }
            }
            int sold = OfferFor(config, state, wanted, out double acceptance);
            if (sold < 0) return null;
            return acceptance >= 1.0 || rng.Chance(acceptance) ? config.PricingPlans[sold] : null;
        }

        /// <summary>Índice do plano oferecido a quem queria <paramref name="wanted"/> e a chance de aceite; -1 sem oferta.</summary>
        private static int OfferFor(SimulationConfig config, GameState state, int wanted, out double acceptance)
        {
            acceptance = 1.0;
            for (int i = wanted; i >= 0; i--)
                if (state.OfferedPlans.Contains(config.PricingPlans[i].Id)) return i;
            for (int i = wanted + 1; i < config.PricingPlans.Count; i++)
            {
                acceptance *= config.PlanUpsellAcceptance;
                if (state.OfferedPlans.Contains(config.PricingPlans[i].Id)) return i;
            }
            acceptance = 0.0;
            return -1;
        }

        /// <summary>
        /// Fração dos interessados dessa mistura que fecha com os planos oferecidos, e o fator de mensalidade
        /// médio (segmento × plano) de quem fecha.
        /// </summary>
        public static (double conversion, double averageFeeFactor) Conversion(SimulationConfig config, GameState state, List<SegmentWeight> weights)
        {
            double total = 0, converted = 0, fee = 0;
            foreach (var g in config.ClientSegments)
            {
                double w = WeightOf(g, weights);
                if (w <= 0) continue;
                double preferences = 0;
                foreach (double p in g.PlanPreferences) preferences += p;
                for (int i = 0; i < g.PlanPreferences.Count; i++)
                {
                    double share = w * g.PlanPreferences[i] / preferences;
                    total += share;
                    int sold = OfferFor(config, state, i, out double acceptance);
                    if (sold < 0) continue;
                    converted += share * acceptance;
                    fee += share * acceptance * g.FeeFactor * config.PricingPlans[sold].FeeFactor;
                }
            }
            return total <= 0 || converted <= 0 ? (0.0, 0.0) : (converted / total, fee / converted);
        }

        /// <summary>Clientes por dia esperados com os planos atuais (interessados × conversão, com o teto diário).</summary>
        public static double ExpectedClientsPerDay(SimulationConfig config, GameState state, GameTime now)
        {
            double leads = 0, clients = 0;
            foreach (var source in Sources(config, state, now))
            {
                leads += source.LeadsPerDay;
                clients += source.LeadsPerDay * Conversion(config, state, source.Segments).conversion;
            }
            return leads > config.MaxLeadsPerDay ? clients * config.MaxLeadsPerDay / leads : clients;
        }

        // ---------- custos ----------

        /// <summary>Custo mensal contratado de anúncios e parceria. É consumido por dia (<c>MarketingAccruedCents</c>).</summary>
        public static long MonthlyMarketingCents(SimulationConfig config, GameState state) =>
            AdBudgetCents(config, state.AdBudgetLevel) + (state.AccountantPartnership ? config.AccountantPartnershipMonthlyCents : 0);

        /// <summary>Lança o dia de anúncios e parceria, a pagar no fechamento: desligar na véspera não escapa da conta.</summary>
        public static void AccrueDay(SimulationConfig config, GameState state)
        {
            AccrueDay(state, Ads, AdBudgetCents(config, state.AdBudgetLevel));
            if (state.AccountantPartnership) AccrueDay(state, Accountants, config.AccountantPartnershipMonthlyCents);
        }

        private static void AccrueDay(GameState state, string channelId, long monthlyCents)
        {
            if (monthlyCents <= 0) return;
            long daily = FinanceSystem.RoundCents(monthlyCents / (double)DaysPerMonth);
            state.MarketingAccruedCents += daily;
            RecordSpend(state, channelId, daily);
        }

        // ---------- feiras ----------

        public static FairDefinition FindFair(SimulationConfig config, string fairId)
        {
            foreach (var f in config.Fairs) if (f.Id == fairId) return f;
            return null;
        }

        /// <summary>Próxima edição com inscrição aberta (respeita a antecedência mínima).</summary>
        public static GameTime NextFairStart(SimulationConfig config, FairDefinition fair, GameTime now)
        {
            var earliest = now.ToDateTime().Date.AddDays(config.FairRegistrationDeadlineDays);
            var date = new DateTime(earliest.Year, fair.Month, fair.Day);
            if (date < earliest) date = date.AddYears(1);
            return new GameTime((long)(date - GameTime.Epoch).TotalMinutes);
        }

        public static bool IsRegistered(GameState state, string fairId, GameTime start)
        {
            foreach (var r in state.FairRegistrations)
                if (r.FairId == fairId && r.StartsAtMinutes == start.TotalMinutes) return true;
            return false;
        }

        /// <summary>Por que não dá para se inscrever agora (código de erro estável) ou null se dá.</summary>
        public static string FairBlockReason(SimulationConfig config, GameState state, FairDefinition fair, GameTime now)
        {
            if (fair == null) return "fair.unknown";
            if (!state.Product.IsMarketReady) return "product.not_ready";
            if (IsRegistered(state, fair.Id, NextFairStart(config, fair, now))) return "fair.registered";
            return state.CashCents < fair.CostCents ? "cash.insufficient" : null;
        }

        // ---------- planos ----------

        /// <summary>Por que o plano não pode ser ligado ou desligado (código de erro estável) ou null se pode.</summary>
        public static string PlanBlockReason(SimulationConfig config, GameState state, string planId, bool offered)
        {
            var plan = config.PricingPlans.Find(p => p.Id == planId);
            if (plan == null) return "plan.unknown";
            bool current = state.OfferedPlans.Contains(planId);
            if (offered && !current && state.Reputation < plan.RequiredReputation) return "plan.reputation_required";
            if (!offered && current && state.OfferedPlans.Count == 1) return "plan.last_offered";
            return null;
        }

        // ---------- retorno por canal ----------

        /// <summary>Números do canal, ou null se ele ainda não gastou nem trouxe ninguém.</summary>
        public static ChannelStatsState FindStats(GameState state, string channelId)
        {
            foreach (var s in state.ChannelStats)
                if (s.ChannelId == channelId) return s;
            return null;
        }

        private static ChannelStatsState Stats(GameState state, string channelId)
        {
            var stats = FindStats(state, channelId);
            if (stats != null) return stats;
            stats = new ChannelStatsState { ChannelId = channelId };
            state.ChannelStats.Add(stats);
            return stats;
        }

        public static void RecordClient(GameState state, string channelId)
        {
            var s = Stats(state, channelId);
            s.ClientsThisMonth++;
            s.ClientsTotal++;
        }

        public static void RecordSpend(GameState state, string channelId, long cents)
        {
            if (cents <= 0) return;
            var s = Stats(state, channelId);
            s.SpentThisMonthCents += cents;
            s.SpentTotalCents += cents;
        }

        public static void RecordRevenue(GameState state, string channelId, long cents) => Stats(state, channelId).RevenueTotalCents += cents;

        public static void RollMonth(GameState state)
        {
            foreach (var s in state.ChannelStats)
            {
                s.ClientsLastMonth = s.ClientsThisMonth;
                s.SpentLastMonthCents = s.SpentThisMonthCents;
                s.ClientsThisMonth = 0;
                s.SpentThisMonthCents = 0;
            }
        }

        /// <summary>Custo por cliente (CAC) desde o início; null sem clientes ou sem gasto.</summary>
        public static long? CacCents(ChannelStatsState stats) =>
            stats == null || stats.ClientsTotal == 0 || stats.SpentTotalCents == 0 ? (long?)null : stats.SpentTotalCents / stats.ClientsTotal;

        /// <summary>
        /// Meses de mensalidade (já sem imposto) para pagar o CAC, pela carteira ativa do canal; null sem dados.
        /// Não desconta o custo de atender o cliente.
        /// </summary>
        public static double? PaybackMonths(SimulationConfig config, GameState state, ChannelStatsState stats)
        {
            var cac = CacCents(stats);
            if (cac == null) return null;
            long fees = 0;
            int active = 0;
            foreach (var c in state.Clients)
            {
                if (c.ChannelId != stats.ChannelId) continue;
                fees += c.MonthlyFeeCents;
                active++;
            }
            if (fees <= 0) return null;
            return cac.Value / (fees / (double)active * (1.0 - config.RevenueTaxRate));
        }
    }
}
