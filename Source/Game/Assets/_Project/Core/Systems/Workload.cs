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
    /// Quem é de suporte só conta para chamados: dois gargalos possíveis, o geral e o de quem programa.
    /// A ajuda do suporte em bugs, quando sobra tempo, fica fora da conta (estimativa conservadora).
    /// </summary>
    public static class Workload
    {
        /// <summary>Limite da busca do ponto de saturação.</summary>
        private const int MaxClientsSearched = 20_000;

        public static double WorkMinutesPerWeek(SimulationConfig config) => (config.WorkEndHour - config.WorkStartHour) * 60.0 * 5.0;

        /// <summary>
        /// Pontos por semana que a pessoa entrega hoje (energia média, integração, estágio, moral, papel e foco).
        /// De quem é de suporte, em chamados; dos demais, em desenvolvimento.
        /// </summary>
        public static double WeeklyPoints(SimulationConfig config, GameState state, EmployeeState employee, GameTime now)
        {
            if (People.IsSelling(state, employee)) return 0.0;
            double rate = 1.0;
            if (!employee.IsFounder)
            {
                var role = People.Role(config, employee.Role);
                rate = employee.Role == EmployeeRole.Support ? role.SupportRate : role.DevelopmentRate;
            }
            return config.PointsPerMinuteAtFullSkill * config.LoadMeterEnergyFactor * People.Effectiveness(config, employee, now)
                * rate * WorkMinutesPerWeek(config);
        }

        /// <summary>Capacidade semanal separada: quem pega qualquer tarefa e quem só atende chamados.</summary>
        public static (double general, double support) CapacitySplit(SimulationConfig config, GameState state, GameTime now)
        {
            double general = 0, support = 0;
            foreach (var e in state.Employees)
            {
                double points = WeeklyPoints(config, state, e, now);
                if (!e.IsFounder && e.Role == EmployeeRole.Support) support += points;
                else general += points;
            }
            return (general, support);
        }

        /// <summary>
        /// Quanto da capacidade o trabalho ocupa. O suporte cobre os chamados e o resto vai para quem programa;
        /// se só o desenvolvimento passa do limite, contratar suporte não resolve, e o número mostra isso.
        /// </summary>
        private static double Utilization(double development, double tickets, (double general, double support) capacity)
        {
            if (development + tickets <= 0) return 0.0;
            if (capacity.general + capacity.support <= 0) return double.PositiveInfinity;
            double overall = (development + tickets) / (capacity.general + capacity.support);
            if (development <= 0) return overall;
            return capacity.general <= 0 ? double.PositiveInfinity : Math.Max(overall, development / capacity.general);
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
            double avgRequest = (config.GenericRequestMinEffort + config.GenericRequestMaxEffort) / 2.0;
            double avgNote = (config.TechnicalNoteMinEffort + config.TechnicalNoteMaxEffort) / 2.0
                * (1.0 + config.TechnicalNoteEffortPerFeature * state.Product.Features.Count);
            double noteIntervalWeeks = (config.TechnicalNoteIntervalMinDays + config.TechnicalNoteIntervalMaxDays) / 2.0 / 7.0;

            double bugsPerDay = Math.Min(config.BugMaxDailyChance, config.BugBaseDailyChance + config.BugChancePerClient * clients) * ops.BugFactor;
            double requestsPerWeek = clients >= config.ClientRequestMinClients ? config.ClientRequestMonthlyChance * 12.0 / 52.0 : 0.0;

            // CI/CD acelera features e Notas Técnicas: em pontos da equipe, é demanda menor.
            return 7.0 * bugsPerDay * avgBug + WeeklyTicketDemand(config, state, clients, ops)
                + (requestsPerWeek * avgRequest + avgNote / Math.Max(1.0, noteIntervalWeeks)) / ops.DeliverySpeed;
        }

        /// <summary>Parte da demanda semanal que são chamados.</summary>
        public static double WeeklyTicketDemand(SimulationConfig config, GameState state, int clients) =>
            WeeklyTicketDemand(config, state, clients, Operations.Effects(config, state));

        private static double WeeklyTicketDemand(SimulationConfig config, GameState state, int clients, OperationsEffects ops)
        {
            if (!state.Product.IsMarketReady) return 0.0;
            double perDay = Math.Min(config.TicketMaxPerDay,
                config.TicketDailyChancePerClient * Commercial.AverageTicketFactor(config, state) * ops.TicketFactor * clients);
            return 7.0 * perDay * (config.TicketMinEffort + config.TicketMaxEffort) / 2.0;
        }

        /// <summary>Carga atual: demanda ÷ capacidade, no gargalo mais apertado. 0 sem produto no mercado; infinito sem capacidade.</summary>
        public static double Load(SimulationConfig config, GameState state, GameTime now) =>
            LoadWith(config, state, state.Clients.Count, CapacitySplit(config, state, now));

        private static double LoadWith(SimulationConfig config, GameState state, int clients, (double general, double support) capacity)
        {
            double tickets = WeeklyTicketDemand(config, state, clients);
            return Utilization(WeeklyDemand(config, state, clients) - tickets, tickets, capacity);
        }

        /// <summary>Menor carteira em que a demanda passa da capacidade atual; -1 se nem a carteira vazia cabe.</summary>
        public static int SaturationClients(SimulationConfig config, GameState state, GameTime now)
        {
            if (!state.Product.IsMarketReady) return -1;
            var capacity = CapacitySplit(config, state, now);
            if (LoadWith(config, state, 0, capacity) > 1.0) return 0;
            // A demanda cresce com a carteira: busca binária.
            int lo = 0, hi = MaxClientsSearched;
            if (LoadWith(config, state, hi, capacity) <= 1.0) return hi;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) / 2;
                if (LoadWith(config, state, mid, capacity) <= 1.0) lo = mid;
                else hi = mid;
            }
            return hi;
        }

        /// <summary>Semanas para zerar o backlog aberto com a capacidade atual (sem contar o que ainda vai chegar).</summary>
        public static double BacklogWeeks(SimulationConfig config, GameState state, GameTime now)
        {
            double development = 0, tickets = 0;
            foreach (var t in state.Tasks)
            {
                if (t.Status == TaskStatus.Done || t.OutsourcedUntilMinutes != 0) continue;
                double left = Math.Max(0, t.EffortPoints - t.Progress);
                if (t.Kind == TaskKind.Support) tickets += left;
                else development += left;
            }
            return Utilization(development, tickets, CapacitySplit(config, state, now));
        }
    }
}
