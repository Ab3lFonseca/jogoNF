using System;
using System.Collections.Generic;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Aquisição de clientes. Uma vez por dia, com o produto no mercado, soma os interessados esperados dos
    /// canais (<see cref="Commercial.Sources"/>), sorteia quantos chegam (parte inteira garantida, fração
    /// sorteada, com teto diário) e, para cada um, o canal, o segmento e o plano. Também vira o mês do
    /// relatório por canal, lança o custo diário de anúncios e parceria e abre e encerra feiras.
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
            UpdateFairs(context.Now);
            if (context.Now.IsStartOfMonth)
            {
                Commercial.RollMonth(_state);
                CloseWaitlistMonth(context.Now);
            }
            if (!_state.Product.IsMarketReady) return;
            Commercial.AccrueDay(_config, _state);

            var sources = Commercial.Sources(_config, _state, context.Now);
            double expected = 0;
            foreach (var source in sources) expected += source.LeadsPerDay;
            int leads = (int)Math.Floor(expected);
            if (_rng.Chance(expected - leads)) leads++;
            leads = Math.Min(leads, _config.MaxLeadsPerDay);
            AdoptAddOns();

            // Quem já esperava entra primeiro quando abre vaga.
            while (_state.Waitlist.Count > 0 && HasRoomThisMonth(_state))
            {
                var waiting = _state.Waitlist[0];
                _state.Waitlist.RemoveAt(0);
                SignClient(context.Now, waiting);
            }
            for (int i = 0; i < leads; i++)
            {
                var lead = DrawLead(sources, expected);
                if (lead == null) continue; // nenhum plano oferecido serviu
                if (HasRoomThisMonth(_state)) SignClient(context.Now, lead);
                else if (_state.Waitlist.Count < _config.WaitlistMax) _state.Waitlist.Add(lead);
                else _state.WaitlistLostAccumulator++; // lista cheia: o interessado vai embora
            }
        }

        private WaitingLeadState DrawLead(List<LeadSource> sources, double totalLeads)
        {
            double roll = _rng.NextDouble() * totalLeads;
            var source = sources[sources.Count - 1];
            foreach (var s in sources)
            {
                roll -= s.LeadsPerDay;
                if (roll < 0) { source = s; break; }
            }
            var segment = Commercial.PickSegment(_config, source.Segments, _rng);
            var plan = Commercial.PickPlan(_config, _state, segment, _rng);
            return plan == null ? null : new WaitingLeadState { ChannelId = source.ChannelId, SegmentId = segment.Id, PlanId = plan.Id };
        }

        /// <summary>No dia da feira, entra a reputação; depois do período de contatos, a inscrição sai do estado.</summary>
        private void UpdateFairs(GameTime now)
        {
            for (int i = _state.FairRegistrations.Count - 1; i >= 0; i--)
            {
                var r = _state.FairRegistrations[i];
                var fair = Commercial.FindFair(_config, r.FairId);
                if (fair == null || now.TotalMinutes >= r.EndsAtMinutes)
                {
                    _state.FairRegistrations.RemoveAt(i);
                    _bus.Publish(new FairEnded(now, r.FairId));
                }
                else if (now.TotalMinutes == r.StartsAtMinutes)
                {
                    _state.Reputation = Math.Min(100, _state.Reputation + fair.ReputationGain);
                    _bus.Publish(new FairOpened(now, fair.Id, fair.ReputationGain, new GameTime(r.EndsAtMinutes)));
                }
            }
        }

        public static bool HasRoomThisMonth(GameState state) =>
            state.MonthlySignupLimit <= 0 || state.SignupsThisMonth < state.MonthlySignupLimit;

        /// <summary>Virada do mês: zera o contador de vendas, parte da fila desiste e as desistências custam reputação.</summary>
        private void CloseWaitlistMonth(GameTime now)
        {
            _state.SignupsThisMonth = 0;
            int gaveUp = (int)Math.Floor(_state.Waitlist.Count * _config.WaitlistMonthlyGiveUpFraction);
            _state.Waitlist.RemoveRange(0, gaveUp); // desiste quem espera há mais tempo
            _state.WaitlistLostAccumulator += gaveUp;
            int lost = _state.WaitlistLostAccumulator / _config.WaitlistGiveUpsPerReputationLoss;
            _state.WaitlistLostAccumulator %= _config.WaitlistGiveUpsPerReputationLoss;
            if (lost > 0) _state.Reputation = Math.Max(0, _state.Reputation - lost);
            if (gaveUp > 0 || lost > 0) _bus.Publish(new WaitlistGaveUp(now, gaveUp, lost));
        }

        /// <summary>Interessados esperados por dia, somando os canais. Nem todos fecham: ver <see cref="Commercial.ExpectedClientsPerDay"/>.</summary>
        public static double ExpectedLeadsPerDay(SimulationConfig config, GameState state, GameTime now)
        {
            double expected = 0;
            foreach (var source in Commercial.Sources(config, state, now)) expected += source.LeadsPerDay;
            return expected;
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
                    double factor = Commercial.AddOnFactor(_config, client, line);
                    if (factor > 0 && _rng.Chance(_config.AddOnDailyAdoptionChance * factor)) ProductLines.Adopt(client, line);
                }
            }
        }

        private void SignClient(GameTime now, WaitingLeadState lead)
        {
            // Mensalidade em reais inteiros: base sorteada na faixa × segmento × plano.
            var segment = Commercial.Segment(_config, lead.SegmentId);
            var plan = Commercial.Plan(_config, lead.PlanId);
            long minReais = _config.MinClientMonthlyFeeCents / 100;
            long maxReais = _config.MaxClientMonthlyFeeCents / 100;
            long baseReais = _rng.NextInt((int)minReais, (int)maxReais + 1);
            long feeReais = Math.Max(1, (long)Math.Round(baseReais * segment.FeeFactor * plan.FeeFactor, MidpointRounding.AwayFromZero));

            var client = new ClientState
            {
                Id = _state.AllocateId(),
                Name = ClientNameGenerator.Generate(_rng, segment.NamePrefixes),
                MonthlyFeeCents = Money.FromReais(feeReais).Cents,
                SignedAtMinutes = now.TotalMinutes,
                SegmentId = segment.Id,
                PlanId = plan.Id,
                ChannelId = lead.ChannelId,
            };
            foreach (var line in _config.ProductLines)
                if (ProductLines.IsLaunched(_state, line.Id) && _rng.Chance(_config.AddOnChanceAtSigning * Commercial.AddOnFactor(_config, client, line)))
                    ProductLines.Adopt(client, line);
            _state.Clients.Add(client);
            _state.SignupsThisMonth++;
            Commercial.RecordClient(_state, lead.ChannelId);
            _bus.Publish(new ClientSigned(now, client.Id, new Money(client.MonthlyFeeCents), client.SegmentId, client.PlanId, client.ChannelId));
        }
    }

    /// <summary>Gera razões sociais fictícias de pequenas empresas brasileiras.</summary>
    public static class ClientNameGenerator
    {
        private static readonly string[] Names =
        {
            "Boa Vista", "São Jorge", "Primavera", "Estrela", "Central", "Horizonte",
            "Aurora", "Santa Rita", "Progresso", "Ipê", "Nova Era", "Serra Azul",
        };

        // EIRELI foi extinta em 2021; não usar.
        private static readonly string[] LegalSuffixes = { "Ltda", "ME", "EPP", "S.A." };

        public static string Generate(DeterministicRandom rng, List<string> prefixes)
        {
            if (rng == null) throw new ArgumentNullException(nameof(rng));
            if (prefixes == null || prefixes.Count == 0) throw new ArgumentException("Sem ramos para gerar o nome.", nameof(prefixes));
            return prefixes[rng.NextInt(0, prefixes.Count)] + " "
                 + Names[rng.NextInt(0, Names.Length)] + " "
                 + LegalSuffixes[rng.NextInt(0, LegalSuffixes.Length)];
        }
    }
}
