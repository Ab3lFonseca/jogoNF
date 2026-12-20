using System;
using Game.Core.Config;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Consultas puras sobre linhas de produto. Uma linha está lançada quando seu Id está em
    /// <c>Product.Features</c> (a tarefa de desenvolvimento destrava a feature de mesmo Id) e está em
    /// desenvolvimento enquanto existir a tarefa aberta com esse <c>DefinitionId</c>.
    /// </summary>
    public static class ProductLines
    {
        public static ProductLineDefinition Find(SimulationConfig config, string lineId)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (string.IsNullOrEmpty(lineId)) return null;
            foreach (var l in config.ProductLines)
                if (l.Id == lineId) return l;
            return null;
        }

        public static bool IsLaunched(GameState state, string lineId) => state.Product.Features.Contains(lineId);

        public static bool IsInDevelopment(GameState state, string lineId)
        {
            foreach (var t in state.Tasks)
                if (t.DefinitionId == lineId && t.Status != TaskStatus.Done) return true;
            return false;
        }

        /// <summary>Por que a linha não pode ser iniciada agora (código de erro estável) ou null se pode.</summary>
        public static string BlockReason(SimulationConfig config, GameState state, ProductLineDefinition line)
        {
            if (line == null) return "line.unknown";
            if (IsLaunched(state, line.Id)) return "line.already_launched";
            if (IsInDevelopment(state, line.Id)) return "line.in_development";
            if (!state.Product.IsMarketReady) return "product.not_ready";
            if (state.OfficeTier < line.RequiredOfficeTier) return "line.office_required";
            if (!string.IsNullOrEmpty(line.RequiresLineId) && !IsLaunched(state, line.RequiresLineId)) return "line.requires_other";
            if (state.CashCents < line.LaunchCostCents) return "cash.insufficient";
            return null;
        }

        /// <summary>Clientes novos esperados a mais por dia graças às linhas lançadas.</summary>
        public static double LeadBonus(SimulationConfig config, GameState state)
        {
            double bonus = 0;
            foreach (var l in config.ProductLines)
                if (IsLaunched(state, l.Id)) bonus += l.LeadBonusPerDay;
            return bonus;
        }

        /// <summary>Contrata o módulo para o cliente: entra na lista e soma na mensalidade. Idempotente.</summary>
        public static bool Adopt(ClientState client, ProductLineDefinition line)
        {
            if (client.AddOns.Contains(line.Id)) return false;
            client.AddOns.Add(line.Id);
            client.MonthlyFeeCents += line.AddOnFeeCents;
            return true;
        }
    }
}
