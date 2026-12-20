using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Aquisição de clientes. Uma vez por dia, com o produto pronto para o mercado, há
    /// chance de fechar um novo cliente, proporcional à reputação. O funil comercial
    /// completo (leads, propostas, negociação) entra na Fase 1.
    /// </summary>
    public sealed class ClientSystem : ISimulationSystem
    {
        /// <summary>Teto da chance diária, para a reputação nunca garantir cliente todo dia.</summary>
        public const double MaxDailyLeadChance = 0.95;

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
            if (!context.Now.IsStartOfDay || !_state.Product.IsMarketReady) return;

            double chance = Math.Min(MaxDailyLeadChance, _config.BaseDailyLeadChance + _state.Reputation * _config.LeadChancePerReputation);
            if (!_rng.Chance(chance)) return;

            // Mensalidade em reais inteiros, dentro da faixa configurada.
            long minReais = _config.MinClientMonthlyFeeCents / 100;
            long maxReais = _config.MaxClientMonthlyFeeCents / 100;
            long feeReais = _rng.NextInt((int)minReais, (int)maxReais + 1);

            var client = new ClientState
            {
                Id = _state.AllocateId(),
                Name = ClientNameGenerator.Generate(_rng),
                MonthlyFeeCents = Money.FromReais(feeReais).Cents,
                SignedAtMinutes = context.Now.TotalMinutes,
            };
            _state.Clients.Add(client);
            _bus.Publish(new ClientSigned(context.Now, client.Id, new Money(client.MonthlyFeeCents)));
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
