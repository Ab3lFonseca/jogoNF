using System;
using System.Collections.Generic;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Config
{
    /// <summary>
    /// Parâmetros de balanceamento. Na Unity, virão de ScriptableObjects; o núcleo só
    /// conhece esta classe. Os valores padrão são um ponto de partida para o spike,
    /// não um balanceamento final.
    /// </summary>
    [Serializable]
    public sealed class SimulationConfig
    {
        // Expediente
        public int WorkStartHour = 9;
        public int WorkEndHour = 18;

        // Energia e produtividade
        public double EnergyDrainPerWorkMinute = 0.12;
        public double EnergyRecoveryPerRestMinute = 0.15;
        /// <summary>Produtividade mínima com energia zero (fração da produtividade plena).</summary>
        public double MinEnergyProductivity = 0.3;
        /// <summary>Pontos de esforço por minuto de um profissional com habilidade 100 e energia cheia.</summary>
        public double PointsPerMinuteAtFullSkill = 1.0;

        // Empresa inicial
        public long StartingCashCents = Money.FromReais(20_000).Cents;
        public int StartingReputation = 10;
        public int FounderSkill = 40;
        public long FounderMonthlySalaryCents = Money.FromReais(3_000).Cents;
        public long FixedMonthlyCostsCents = Money.FromReais(500).Cents;

        // Clientes
        public double BaseDailyLeadChance = 0.10;
        /// <summary>Chance extra diária por ponto de reputação.</summary>
        public double LeadChancePerReputation = 0.004;
        public long MinClientMonthlyFeeCents = Money.FromReais(120).Cents;
        public long MaxClientMonthlyFeeCents = Money.FromReais(300).Cents;
        public int ReputationGainPerRelease = 2;

        // Falência
        public int BankruptcyAfterNegativeMonths = 3;

        public List<TaskDefinition> InitialTasks = new List<TaskDefinition>
        {
            new TaskDefinition("nfe.mvp", TaskKind.Feature, 3_000, "nfe.emissao_autorizacao", makesMarketReady: true),
            new TaskDefinition("nfe.danfe", TaskKind.Feature, 800, "nfe.danfe_pdf"),
            new TaskDefinition("nfe.cancelamento", TaskKind.Feature, 1_000, "nfe.cancelamento"),
        };

        public void Validate()
        {
            if (WorkStartHour < 0 || WorkEndHour > 24 || WorkStartHour >= WorkEndHour)
                throw new InvalidOperationException("Expediente inválido.");
            if (MinEnergyProductivity < 0 || MinEnergyProductivity > 1)
                throw new InvalidOperationException("MinEnergyProductivity deve estar entre 0 e 1.");
            if (MinClientMonthlyFeeCents <= 0 || MaxClientMonthlyFeeCents < MinClientMonthlyFeeCents)
                throw new InvalidOperationException("Faixa de mensalidade inválida.");
            if (BankruptcyAfterNegativeMonths < 1)
                throw new InvalidOperationException("BankruptcyAfterNegativeMonths deve ser >= 1.");
            var ids = new HashSet<string>();
            foreach (var t in InitialTasks)
            {
                if (t == null || string.IsNullOrWhiteSpace(t.Id)) throw new InvalidOperationException("Tarefa sem Id.");
                if (!ids.Add(t.Id)) throw new InvalidOperationException($"Tarefa duplicada: {t.Id}.");
                if (t.EffortPoints <= 0) throw new InvalidOperationException($"Esforço inválido em {t.Id}.");
            }
        }
    }

    /// <summary>Definição de dados de uma tarefa. O texto exibido vem da localização pela chave <see cref="Id"/>.</summary>
    [Serializable]
    public sealed class TaskDefinition
    {
        public string Id;
        public TaskKind Kind;
        public double EffortPoints;
        public string UnlocksFeature;
        public bool MakesMarketReady;

        public TaskDefinition() { }

        public TaskDefinition(string id, TaskKind kind, double effortPoints, string unlocksFeature, bool makesMarketReady = false)
        {
            Id = id;
            Kind = kind;
            EffortPoints = effortPoints;
            UnlocksFeature = unlocksFeature;
            MakesMarketReady = makesMarketReady;
        }
    }
}
