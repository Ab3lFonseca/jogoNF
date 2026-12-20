using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Aquisição de clientes. Uma vez por dia, com o produto pronto para o mercado, fecha em média
    /// <c>base + reputação × k</c> clientes novos (parte inteira garantida, fração sorteada), com teto
    /// diário. O funil comercial completo (leads, propostas, canal de contadores) vem depois.
    /// </summary>
    public sealed class ClientSystem : ISimulationSystem
    {
        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;
        private readonly DeterministicRandom _rng;

        public ClientSystem(GameState state, SimulationConfig config, EventBus bus, DeterministicRandom rng)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
        }

        public void Tick(in TickContext context)
        {
            if (!context.Now.IsStartOfDay) return;
            ExpireMarketing(context.Now);
            if (context.Now.IsStartOfMonth) CloseWaitlistMonth(context.Now);
            if (!_state.Product.IsMarketReady) return;

            double expected = ExpectedLeadsPerDay(_config, _state, context.Now);
            int leads = (int)Math.Floor(expected);
            if (_rng.Chance(expected - leads)) leads++;
            leads = Math.Min(leads, _config.MaxLeadsPerDay);
            AdoptAddOns();

            // Quem já esperava entra primeiro quando abre vaga.
            while (_state.WaitlistCount > 0 && HasRoomThisMonth(_state))
            {
                _state.WaitlistCount--;
                SignClient(context.Now);
            }
            for (int i = 0; i < leads; i++)
            {
                if (HasRoomThisMonth(_state)) SignClient(context.Now);
                else if (_state.WaitlistCount < _config.WaitlistMax) _state.WaitlistCount++;
                else _state.WaitlistLostAccumulator++; // lista cheia: o interessado vai embora
            }
        }

        public static bool HasRoomThisMonth(GameState state) =>
            state.MonthlySignupLimit <= 0 || state.SignupsThisMonth < state.MonthlySignupLimit;

        /// <summary>Virada do mês: zera o contador de vendas, parte da fila desiste e as desistências custam reputação.</summary>
        private void CloseWaitlistMonth(GameTime now)
        {
            _state.SignupsThisMonth = 0;
            int gaveUp = (int)Math.Floor(_state.WaitlistCount * _config.WaitlistMonthlyGiveUpFraction);
            _state.WaitlistCount -= gaveUp;
            _state.WaitlistLostAccumulator += gaveUp;
            int lost = _state.WaitlistLostAccumulator / _config.WaitlistGiveUpsPerReputationLoss;
            _state.WaitlistLostAccumulator %= _config.WaitlistGiveUpsPerReputationLoss;
            if (lost > 0) _state.Reputation = Math.Max(0, _state.Reputation - lost);
            if (gaveUp > 0 || lost > 0) _bus.Publish(new WaitlistGaveUp(now, gaveUp, lost));
        }

        /// <summary>Clientes novos esperados por dia: base + reputação + linhas lançadas + campanha ativa + fundador vendendo.</summary>
        public static double ExpectedLeadsPerDay(SimulationConfig config, GameState state, GameTime now)
        {
            double expected = config.BaseDailyLeadChance + state.Reputation * config.LeadChancePerReputation
                + ProductLines.LeadBonus(config, state);
            var campaign = ActiveCampaign(config, state, now);
            if (campaign != null) expected += campaign.ExtraLeadsPerDay;
            if (state.FounderFocus == FounderFocus.Sales) expected += config.FounderSalesLeadsPerDay;
            return expected;
        }

        public static MarketingCampaignDefinition ActiveCampaign(SimulationConfig config, GameState state, GameTime now)
        {
            if (string.IsNullOrEmpty(state.MarketingCampaignId) || now.TotalMinutes >= state.MarketingEndsAtMinutes) return null;
            foreach (var c in config.MarketingCampaigns)
                if (c.Id == state.MarketingCampaignId) return c;
            return null;
        }

        private void ExpireMarketing(GameTime now)
        {
            if (string.IsNullOrEmpty(_state.MarketingCampaignId) || now.TotalMinutes < _state.MarketingEndsAtMinutes) return;
            string id = _state.MarketingCampaignId;
            _state.MarketingCampaignId = string.Empty;
            _state.MarketingEndsAtMinutes = 0;
            _bus.Publish(new MarketingCampaignEnded(now, id));
        }

        /// <summary>Clientes satisfeitos contratam, aos poucos, os módulos lançados que ainda não têm.</summary>
        private void AdoptAddOns()
        {
            foreach (var line in _config.ProductLines)
            {
                if (!ProductLines.IsLaunched(_state, line.Id)) continue;
                foreach (var client in _state.Clients)
                {
                    if (client.Satisfaction < _config.AddOnMinSatisfaction || client.AddOns.Contains(line.Id)) continue;
                    if (_rng.Chance(_config.AddOnDailyAdoptionChance)) ProductLines.Adopt(client, line);
                }
            }
        }

        private void SignClient(GameTime now)
        {
            // Mensalidade em reais inteiros, dentro da faixa configurada.
            long minReais = _config.MinClientMonthlyFeeCents / 100;
            long maxReais = _config.MaxClientMonthlyFeeCents / 100;
            long feeReais = _rng.NextInt((int)minReais, (int)maxReais + 1);

            var client = new ClientState
            {
                Id = _state.AllocateId(),
                Name = ClientNameGenerator.Generate(_rng),
                MonthlyFeeCents = Money.FromReais(feeReais).Cents,
                SignedAtMinutes = now.TotalMinutes,
            };
            foreach (var line in _config.ProductLines)
                if (ProductLines.IsLaunched(_state, line.Id) && _rng.Chance(_config.AddOnChanceAtSigning))
                    ProductLines.Adopt(client, line);
            _state.Clients.Add(client);
            _state.SignupsThisMonth++;
            _bus.Publish(new ClientSigned(now, client.Id, new Money(client.MonthlyFeeCents)));
        }
    }

    /// <summary>Gera razões sociais fictícias de pequenas empresas brasileiras.</summary>
    public static class ClientNameGenerator
    {
        private static readonly string[] Segments =
        {
            "Mercado", "Distribuidora", "Auto Peças", "Farmácia", "Padaria", "Comercial",
            "Atacado", "Materiais de Construção", "Papelaria", "Ótica", "Agropecuária", "Confecções",
        };

        private static readonly string[] Names =
        {
            "Boa Vista", "São Jorge", "Primavera", "Estrela", "Central", "Horizonte",
            "Aurora", "Santa Rita", "Progresso", "Ipê", "Nova Era", "Serra Azul",
        };

        // EIRELI foi extinta em 2021; não usar.
        private static readonly string[] LegalSuffixes = { "Ltda", "ME", "EPP", "S.A." };

        public static string Generate(DeterministicRandom rng)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            return Segments[rng.NextInt(0, Segments.Length)] + " "
                 + Names[rng.NextInt(0, Names.Length)] + " "
                 + LegalSuffixes[rng.NextInt(0, LegalSuffixes.Length)];
        }
    }
}
