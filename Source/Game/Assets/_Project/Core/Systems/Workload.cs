using System;
using Game.Core.Config;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Medidor de carga: demanda semanal esperada (bugs, chamados, pedidos de clientes e Notas Técnicas,
    /// pelas médias da configuração) contra a capacidade semanal da equipe. É uma estimativa de fluxo,
    /// não do backlog acumulado; o backlog entra à parte em <see cref="BacklogWeeks"/>.
    /// </summary>
    public static class Workload
    {
        /// <summary>Limite da busca do ponto de saturação.</summary>
        private const int MaxClientsSearched = 20_000;

        public static double WorkMinutesPerWeek(SimulationConfig config) => (config.WorkEndHour - config.WorkStartHour) * 60.0 * 5.0;

        /// <summary>Pontos por semana que a pessoa entrega hoje (energia média, integração, estágio, foco).</summary>
        public static double WeeklyPoints(SimulationConfig config, GameState state, EmployeeState employee, GameTime now)
        {
            if (employee.IsFounder && state.FounderFocus == FounderFocus.Sales) return 0.0;
            return config.PointsPerMinuteAtFullSkill * (employee.Skill / 100.0) * config.LoadMeterEnergyFactor
                * WorkSystem.OnboardingFactor(config, employee, now) * WorkSystem.ShiftFactor(config, employee)
                * WorkMinutesPerWeek(config);
        }

        public static double WeeklyCapacity(SimulationConfig config, GameState state, GameTime now)
        {
            double total = 0;
            foreach (var e in state.Employees) total += WeeklyPoints(config, state, e, now);
            return total;
        }

        /// <summary>Demanda semanal esperada com <paramref name="clients"/> clientes do perfil da carteira de hoje (segmentos e planos) e o produto atual.</summary>
        public static double WeeklyDemand(SimulationConfig config, GameState state, int clients) =>
            WeeklyDemand(config, state, clients, Operations.Effects(config, state));

        /// <summary>Demanda semanal com um conjunto hipotético de efeitos de operação (para estimar projetos).</summary>
        public static double WeeklyDemand(SimulationConfig config, GameState state, int clients, OperationsEffects ops)
        {
            if (!state.Product.IsMarketReady) return 0.0;
            double avgBug = (config.BugMinEffort + config.BugMaxEffort) / 2.0;
            double avgTicket = (config.TicketMinEffort + config.TicketMaxEffort) / 2.0;
            double avgRequest = (config.GenericRequestMinEffort + config.GenericRequestMaxEffort) / 2.0;
            double avgNote = (config.TechnicalNoteMinEffort + config.TechnicalNoteMaxEffort) / 2.0
                * (1.0 + config.TechnicalNoteEffortPerFeature * state.Product.Features.Count);
            double noteIntervalWeeks = (config.TechnicalNoteIntervalMinDays + config.TechnicalNoteIntervalMaxDays) / 2.0 / 7.0;

            double bugsPerDay = Math.Min(config.BugMaxDailyChance, config.BugBaseDailyChance + config.BugChancePerClient * clients) * ops.BugFactor;
            double ticketsPerDay = Math.Min(config.TicketMaxPerDay, config.TicketDailyChancePerClient * Commercial.AverageTicketFactor(config, state) * ops.TicketFactor * clients);
            double requestsPerWeek = clients >= config.ClientRequestMinClients ? config.ClientRequestMonthlyChance * 12.0 / 52.0 : 0.0;

            // CI/CD acelera features e Notas Técnicas: em pontos da equipe, é demanda menor.
            return 7.0 * (bugsPerDay * avgBug + ticketsPerDay * avgTicket)
                + (requestsPerWeek * avgRequest + avgNote / Math.Max(1.0, noteIntervalWeeks)) / ops.DeliverySpeed;
        }

        /// <summary>Carga atual: demanda ÷ capacidade. 0 sem produto no mercado; infinito sem capacidade.</summary>
        public static double Load(SimulationConfig config, GameState state, GameTime now)
        {
            double demand = WeeklyDemand(config, state, state.Clients.Count);
            if (demand <= 0) return 0.0;
            double capacity = WeeklyCapacity(config, state, now);
            return capacity <= 0 ? double.PositiveInfinity : demand / capacity;
        }

        /// <summary>Menor carteira em que a demanda passa da capacidade atual; -1 se nem a carteira vazia cabe.</summary>
        public static int SaturationClients(SimulationConfig config, GameState state, GameTime now)
        {
            if (!state.Product.IsMarketReady) return -1;
            double capacity = WeeklyCapacity(config, state, now);
            if (WeeklyDemand(config, state, 0) > capacity) return 0;
            // A demanda cresce com a carteira: busca binária.
            int lo = 0, hi = MaxClientsSearched;
            if (WeeklyDemand(config, state, hi) <= capacity) return hi;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (WeeklyDemand(config, state, mid) <= capacity) lo = mid;
                else hi = mid;
            }
            return hi;
        }

        /// <summary>Semanas para zerar o backlog aberto com a capacidade atual (sem contar o que ainda vai chegar).</summary>
        public static double BacklogWeeks(SimulationConfig config, GameState state, GameTime now)
        {
            double open = 0;
            foreach (var t in state.Tasks)
                if (t.Status != TaskStatus.Done && t.OutsourcedUntilMinutes == 0) open += Math.Max(0, t.EffortPoints - t.Progress);
            if (open <= 0) return 0;
            double capacity = WeeklyCapacity(config, state, now);
            return capacity <= 0 ? double.PositiveInfinity : open / capacity;
        }
    }
}
