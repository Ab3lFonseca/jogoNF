using System;
using Game.Core.Config;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>Efeito combinado dos projetos de operação concluídos.</summary>
    public readonly struct OperationsEffects
    {
        public static readonly OperationsEffects None = new OperationsEffects(1, 1, 1, 1, 1, 0, 0, 0, 0);

        public readonly double TicketFactor;
        public readonly double BugFactor;
        public readonly double IncidentChanceFactor;
        public readonly double IncidentPenaltyFactor;
        public readonly double DeliverySpeed;
        public readonly double SatisfactionRecoveryBonus;
        public readonly int ReputationPerRelease;
        public readonly int NoteExtraLeadDays;
        public readonly long MonthlyCostCents;

        public OperationsEffects(double ticketFactor, double bugFactor, double incidentChanceFactor, double incidentPenaltyFactor,
            double deliverySpeed, double satisfactionRecoveryBonus, int reputationPerRelease, int noteExtraLeadDays, long monthlyCostCents)
        {
            TicketFactor = ticketFactor;
            BugFactor = bugFactor;
            IncidentChanceFactor = incidentChanceFactor;
            IncidentPenaltyFactor = incidentPenaltyFactor;
            DeliverySpeed = deliverySpeed;
            SatisfactionRecoveryBonus = satisfactionRecoveryBonus;
            ReputationPerRelease = reputationPerRelease;
            NoteExtraLeadDays = noteExtraLeadDays;
            MonthlyCostCents = monthlyCostCents;
        }

        public OperationsEffects With(OperationProjectDefinition p) => new OperationsEffects(
            TicketFactor * p.TicketRateFactor,
            BugFactor * p.BugRateFactor,
            IncidentChanceFactor * p.IncidentChanceFactor,
            IncidentPenaltyFactor * p.IncidentPenaltyFactor,
            DeliverySpeed * p.DeliverySpeedFactor,
            SatisfactionRecoveryBonus + p.SatisfactionRecoveryBonus,
            ReputationPerRelease + p.ReputationPerRelease,
            NoteExtraLeadDays + p.NoteExtraLeadDays,
            MonthlyCostCents + p.MonthlyCostCents);
    }

    /// <summary>
    /// Projetos internos de operação. Um projeto está concluído quando seu Id está em
    /// <c>GameState.CompletedProjects</c> e em desenvolvimento enquanto existir a tarefa aberta com esse
    /// <c>DefinitionId</c>. Fica fora de <c>Product.Features</c> de propósito: lá, cada item aumenta o
    /// esforço das Notas Técnicas, e ferramenta interna não muda o produto que o fisco regula.
    /// </summary>
    public static class Operations
    {
        public static OperationProjectDefinition Find(SimulationConfig config, string projectId)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (string.IsNullOrEmpty(projectId)) return null;
            foreach (var p in config.OperationProjects)
                if (p.Id == projectId) return p;
            return null;
        }

        public static bool IsDone(GameState state, string projectId) => state.CompletedProjects.Contains(projectId);

        public static bool IsInDevelopment(GameState state, string projectId)
        {
            foreach (var t in state.Tasks)
                if (t.DefinitionId == projectId && t.Status != TaskStatus.Done) return true;
            return false;
        }

        /// <summary>Por que o projeto não pode ser iniciado agora (código de erro estável) ou null se pode.</summary>
        public static string BlockReason(SimulationConfig config, GameState state, OperationProjectDefinition project)
        {
            if (project == null) return "project.unknown";
            if (IsDone(state, project.Id)) return "project.done";
            if (IsInDevelopment(state, project.Id)) return "project.in_development";
            if (!state.Product.IsMarketReady) return "product.not_ready";
            if (state.OfficeTier < project.RequiredOfficeTier) return "project.office_required";
            if (!string.IsNullOrEmpty(project.RequiresProjectId) && !IsDone(state, project.RequiresProjectId)) return "project.requires_other";
            if (state.CashCents < project.CostCents) return "cash.insufficient";
            return null;
        }

        /// <summary>Efeito combinado dos projetos concluídos.</summary>
        public static OperationsEffects Effects(SimulationConfig config, GameState state)
        {
            var effects = OperationsEffects.None;
            if (state.CompletedProjects.Count == 0) return effects;
            foreach (var p in config.OperationProjects)
                if (IsDone(state, p.Id)) effects = effects.With(p);
            return effects;
        }

        /// <summary>Marca o projeto como concluído (chamado pelo <see cref="WorkSystem"/>). Idempotente.</summary>
        public static bool Complete(GameState state, string projectId)
        {
            if (IsDone(state, projectId)) return false;
            state.CompletedProjects.Add(projectId);
            return true;
        }

        /// <summary>Tarefa de projeto rende mais com CI/CD? Só features e Notas Técnicas (entregas).</summary>
        public static bool BenefitsFromDeliverySpeed(TaskKind kind) => kind == TaskKind.Feature || kind == TaskKind.Regulatory;

        /// <summary>Esforço médio de um chamado, de um bug e de um incidente, para converter em pontos.</summary>
        public static double AverageTicketEffort(SimulationConfig c) => (c.TicketMinEffort + c.TicketMaxEffort) / 2.0;
        public static double AverageBugEffort(SimulationConfig c) => (c.BugMinEffort + c.BugMaxEffort) / 2.0;
        public static double AverageIncidentEffort(SimulationConfig c) => (c.InfraIncidentMinEffort + c.InfraIncidentMaxEffort) / 2.0;

        /// <summary>Registra o retorno no mês corrente e no acumulado.</summary>
        public static void Record(GameState state, double tickets = 0, double bugs = 0, double incidents = 0, double points = 0, int noteDays = 0)
        {
            Add(state.Operations.ThisMonth, tickets, bugs, incidents, points, noteDays);
            Add(state.Operations.Total, tickets, bugs, incidents, points, noteDays);
        }

        private static void Add(OperationsCounters c, double tickets, double bugs, double incidents, double points, int noteDays)
        {
            c.TicketsAvoided += tickets;
            c.BugsAvoided += bugs;
            c.IncidentsAvoided += incidents;
            c.PointsSaved += points;
            c.NoteDaysGained += noteDays;
        }

        /// <summary>Fecha o mês do relatório: o corrente vira "último mês".</summary>
        public static void RollMonth(GameState state)
        {
            state.Operations.LastMonth = state.Operations.ThisMonth;
            state.Operations.ThisMonth = new OperationsCounters();
        }

        /// <summary>
        /// Pontos de trabalho por semana que o projeto pouparia hoje, com a carteira atual: diferença na
        /// demanda semanal (chamados, bugs, features e NTs) mais incidentes evitados se a infraestrutura
        /// estiver acima da capacidade. Não conta satisfação nem dias de prazo.
        /// </summary>
        public static double EstimatedWeeklyPointsSaved(SimulationConfig config, GameState state, OperationProjectDefinition project)
        {
            if (project == null || IsDone(state, project.Id)) return 0.0;
            var current = Effects(config, state);
            var with = current.With(project);
            double demandNow = Workload.WeeklyDemand(config, state, state.Clients.Count, current);
            double demandWith = Workload.WeeklyDemand(config, state, state.Clients.Count, with);
            double incidentChance = InfrastructureSystem.RawIncidentChance(config, state);
            double incidents = 7.0 * incidentChance * (current.IncidentChanceFactor - with.IncidentChanceFactor) * AverageIncidentEffort(config);
            return Math.Max(0.0, demandNow - demandWith) + Math.Max(0.0, incidents);
        }
    }

    /// <summary>Vira o mês do relatório de operação. Roda antes dos demais sistemas no tick.</summary>
    public sealed class OperationsSystem : ISimulationSystem
    {
        private readonly GameState _state;

        public OperationsSystem(GameState state) => _state = state ?? throw new ArgumentNullException(nameof(state));

        public void Tick(in TickContext context)
        {
            if (context.Now.IsStartOfMonth) Operations.RollMonth(_state);
        }
    }
}
