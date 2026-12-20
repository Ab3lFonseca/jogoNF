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
        /// <summary>Custo mensal por funcionário além do salário: equipamento, licenças, benefícios.</summary>
        public long EmployeeOverheadMonthlyCents = Money.FromReais(400).Cents;
        /// <summary>
        /// Encargos sobre a folha dos contratados (não sobre o pró-labore do fundador). Simplificação:
        /// no Simples Nacional a contribuição patronal varia por anexo; 35% cobre FGTS, férias, 13º e provisões.
        /// </summary>
        public double PayrollChargesRate = 0.35;
        /// <summary>
        /// Imposto sobre a receita bruta. Simplificação do Simples Nacional, Anexo III, 1ª faixa (alíquota
        /// nominal de 6%). Faixas progressivas e Fator R ficam para depois.
        /// </summary>
        public double RevenueTaxRate = 0.06;

        // Escritório: capacidade inclui o fundador. Aluguel inclui internet, energia e servidor.
        public List<OfficeTierDefinition> OfficeTiers = new List<OfficeTierDefinition>
        {
            new OfficeTierDefinition("office.garagem", 2, Money.FromReais(500).Cents, 0),
            new OfficeTierDefinition("office.sala", 6, Money.FromReais(2_500).Cents, Money.FromReais(8_000).Cents),
            new OfficeTierDefinition("office.escritorio", 20, Money.FromReais(9_000).Cents, Money.FromReais(40_000).Cents),
            new OfficeTierDefinition("office.andar", 60, Money.FromReais(30_000).Cents, Money.FromReais(150_000).Cents),
            new OfficeTierDefinition("office.predio", 200, Money.FromReais(90_000).Cents, Money.FromReais(600_000).Cents),
        };

        // Recrutamento
        public int CandidatePoolSize = 3;
        public int CandidateLifetimeDays = 7;
        public int CandidateMinSkill = 20;
        public int CandidateMaxSkill = 85;
        public long SalaryBaseCents = Money.FromReais(2_000).Cents;
        public long SalaryPerSkillPointCents = Money.FromReais(60).Cents;
        /// <summary>Variação do salário pedido em torno do valor de mercado (fração).</summary>
        public double SalaryJitter = 0.10;
        /// <summary>Custo do processo seletivo, pago na contratação.</summary>
        public long RecruitmentCostCents = Money.FromReais(1_000).Cents;
        public int OnboardingDays = 20;
        /// <summary>Produtividade no primeiro dia (fração); sobe linearmente até 1 no fim da integração.</summary>
        public double OnboardingStartProductivity = 0.4;
        /// <summary>Rescisão paga na demissão, em salários (simplificação de aviso prévio + multa do FGTS).</summary>
        public double SeveranceSalaries = 1.5;

        // Suporte
        public double TicketDailyChancePerClient = 0.02;
        /// <summary>Chance extra diária por cliente enquanto há Nota Técnica vencida (rejeições geram chamados).</summary>
        public double TicketExtraChanceWhileNonCompliant = 0.25;
        public int TicketMaxPerDay = 20;
        public int TicketMinEffort = 30;
        public int TicketMaxEffort = 120;
        public int SupportSlaDays = 3;
        /// <summary>Queda diária de satisfação do cliente por chamado dele fora do SLA.</summary>
        public double SatisfactionPenaltyPerOverdueTicketPerDay = 1.5;
        public double MaxSatisfactionPenaltyFromTicketsPerDay = 5.0;
        public double SatisfactionBonusPerTicketResolvedInSla = 1.0;

        /// <summary>Tarefas concluídas há mais que isso saem do estado (o save não cresce para sempre).</summary>
        public int CompletedTaskRetentionDays = 30;

        // Clientes
        /// <summary>Clientes novos esperados por dia (pode passar de 1: a parte inteira é garantida, a fração é sorteada).</summary>
        public double BaseDailyLeadChance = 0.15;
        /// <summary>Clientes novos esperados a mais, por dia, por ponto de reputação.</summary>
        public double LeadChancePerReputation = 0.012;
        public int MaxLeadsPerDay = 5;
        public long MinClientMonthlyFeeCents = Money.FromReais(150).Cents;
        public long MaxClientMonthlyFeeCents = Money.FromReais(400).Cents;
        /// <summary>Com satisfação média da carteira acima disto no fechamento, a reputação sobe 1 (boca a boca).</summary>
        public double ReputationRecoverySatisfaction = 70.0;
        public int ReputationGainPerRelease = 2;

        // Falência
        public int BankruptcyAfterNegativeMonths = 3;

        // Bugs (só depois do lançamento)
        public double BugBaseDailyChance = 0.03;
        public double BugChancePerClient = 0.01;
        public double BugMaxDailyChance = 0.6;
        public int BugMinEffort = 80;
        public int BugMaxEffort = 300;

        // Satisfação e churn
        public double SatisfactionRecoveryPerDay = 0.5;
        public double SatisfactionPenaltyPerOpenBugPerDay = 0.35;
        /// <summary>Teto da queda diária causada por bugs abertos (muitos bugs irritam, mas não de forma ilimitada).</summary>
        public double MaxSatisfactionPenaltyFromBugsPerDay = 2.0;
        /// <summary>Queda diária de satisfação por rejeições enquanto uma Nota Técnica está vencida.</summary>
        public double SatisfactionPenaltyPerDayWhileNonCompliant = 4.0;
        public double SatisfactionBonusPerClientRequest = 8.0;
        public double BaseMonthlyChurnChance = 0.01;
        /// <summary>Abaixo desta satisfação, a chance de churn cresce linearmente até <see cref="MaxExtraMonthlyChurnChance"/> em satisfação 0.</summary>
        public double ChurnSatisfactionThreshold = 50.0;
        public double MaxExtraMonthlyChurnChance = 0.35;
        public int ReputationLossPerChurn = 1;
        /// <summary>Teto da perda de reputação por churn num mesmo fechamento.</summary>
        public int MaxReputationLossFromChurnPerMonth = 3;

        // Pedidos de clientes
        public int ClientRequestMinClients = 3;
        public double ClientRequestMonthlyChance = 0.5;
        public int ClientRequestMaxOpen = 2;
        public int GenericRequestMinEffort = 300;
        public int GenericRequestMaxEffort = 700;

        public List<TaskDefinition> ClientRequestPool = new List<TaskDefinition>
        {
            new TaskDefinition("nfe.cce", TaskKind.Feature, 600, "nfe.carta_correcao"),
            new TaskDefinition("nfe.inutilizacao", TaskKind.Feature, 500, "nfe.inutilizacao_numeracao"),
            new TaskDefinition("nfe.envio_email", TaskKind.Feature, 400, "nfe.envio_xml_email"),
            new TaskDefinition("nfe.importacao_xml", TaskKind.Feature, 700, "nfe.importacao_xml"),
            new TaskDefinition("nfe.manifestacao", TaskKind.Feature, 900, "nfe.manifestacao_destinatario"),
            new TaskDefinition("nfe.relatorios", TaskKind.Feature, 800, "nfe.relatorios_fiscais"),
            new TaskDefinition("nfe.contingencia_epec", TaskKind.Feature, 1_200, "nfe.contingencia_epec"),
        };

        // Notas Técnicas
        public int TechnicalNoteFirstMinDays = 60;
        public int TechnicalNoteFirstMaxDays = 120;
        public int TechnicalNoteIntervalMinDays = 90;
        public int TechnicalNoteIntervalMaxDays = 150;
        public int TechnicalNoteLeadMinDays = 45;
        public int TechnicalNoteLeadMaxDays = 75;
        public int TechnicalNoteMinEffort = 600;
        public int TechnicalNoteMaxEffort = 1_600;
        /// <summary>Esforço extra por feature já lançada: produto maior, mais pontos a adaptar.</summary>
        public double TechnicalNoteEffortPerFeature = 0.12;
        /// <summary>Entrega com pelo menos esta antecedência da vigência conta como antecipada.</summary>
        public int TechnicalNoteEarlyDays = 15;
        public int ReputationBonusEarlyDelivery = 3;
        public int ReputationBonusOnTimeDelivery = 1;
        public int ReputationLossOnMiss = 3;
        public int ReputationLossPerOverdueWeek = 1;

        /// <summary>Tipos de mudança (chaves de localização). O conteúdo fiscal real entra nos dados da Fase 1.</summary>
        public List<string> TechnicalNoteTemplates = new List<string>
        {
            "nt.novo_campo_obrigatorio",
            "nt.nova_regra_validacao",
            "nt.alteracao_leiaute",
            "nt.novo_codigo_beneficio_fiscal",
            "nt.grupo_ibs_cbs",
        };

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
            if (BaseDailyLeadChance < 0 || LeadChancePerReputation < 0 || MaxLeadsPerDay < 0)
                throw new InvalidOperationException("Parâmetros de captação inválidos.");
            if (MinClientMonthlyFeeCents <= 0 || MaxClientMonthlyFeeCents < MinClientMonthlyFeeCents)
                throw new InvalidOperationException("Faixa de mensalidade inválida.");
            if (BankruptcyAfterNegativeMonths < 1)
                throw new InvalidOperationException("BankruptcyAfterNegativeMonths deve ser >= 1.");
            var ids = new HashSet<string>();
            foreach (var t in InitialTasks) ValidateDefinition(t, ids);
            foreach (var t in ClientRequestPool) ValidateDefinition(t, ids);

            RequireRange(BugMinEffort, BugMaxEffort, "esforço de bug");
            RequireRange(GenericRequestMinEffort, GenericRequestMaxEffort, "esforço de pedido genérico");
            RequireRange(TechnicalNoteMinEffort, TechnicalNoteMaxEffort, "esforço de Nota Técnica");
            RequireRange(TechnicalNoteFirstMinDays, TechnicalNoteFirstMaxDays, "primeira Nota Técnica");
            RequireRange(TechnicalNoteIntervalMinDays, TechnicalNoteIntervalMaxDays, "intervalo entre Notas Técnicas");
            RequireRange(TechnicalNoteLeadMinDays, TechnicalNoteLeadMaxDays, "prazo de vigência");
            RequireProbability(BugBaseDailyChance, nameof(BugBaseDailyChance));
            RequireProbability(BugMaxDailyChance, nameof(BugMaxDailyChance));
            RequireProbability(BaseMonthlyChurnChance, nameof(BaseMonthlyChurnChance));
            RequireProbability(BaseMonthlyChurnChance + MaxExtraMonthlyChurnChance, "churn máximo");
            RequireProbability(ClientRequestMonthlyChance, nameof(ClientRequestMonthlyChance));
            if (ChurnSatisfactionThreshold <= 0 || ChurnSatisfactionThreshold > 100)
                throw new InvalidOperationException("ChurnSatisfactionThreshold deve estar em (0, 100].");
            if (TechnicalNoteTemplates == null || TechnicalNoteTemplates.Count == 0)
                throw new InvalidOperationException("Sem modelos de Nota Técnica.");

            if (OfficeTiers == null || OfficeTiers.Count == 0) throw new InvalidOperationException("Sem níveis de escritório.");
            for (int i = 0; i < OfficeTiers.Count; i++)
            {
                var o = OfficeTiers[i];
                if (o == null || string.IsNullOrWhiteSpace(o.Id)) throw new InvalidOperationException($"Escritório {i} sem Id.");
                if (o.Capacity < 1 || o.MonthlyRentCents < 0 || o.UpgradeCostCents < 0)
                    throw new InvalidOperationException($"Escritório {o.Id} inválido.");
                if (i > 0 && o.Capacity <= OfficeTiers[i - 1].Capacity)
                    throw new InvalidOperationException($"Capacidade do escritório {o.Id} precisa crescer.");
            }
            RequireRange(CandidateMinSkill, CandidateMaxSkill, "habilidade de candidatos");
            RequireRange(TicketMinEffort, TicketMaxEffort, "esforço de chamado");
            if (CandidateMaxSkill > 100) throw new InvalidOperationException("CandidateMaxSkill deve ser <= 100.");
            if (CandidatePoolSize < 0 || CandidateLifetimeDays < 1 || OnboardingDays < 0 || SupportSlaDays < 1 || CompletedTaskRetentionDays < 1)
                throw new InvalidOperationException("Parâmetros de recrutamento/suporte inválidos.");
            if (SalaryBaseCents <= 0 || SalaryPerSkillPointCents < 0 || RecruitmentCostCents < 0 || EmployeeOverheadMonthlyCents < 0)
                throw new InvalidOperationException("Custos de pessoal inválidos.");
            if (SalaryJitter < 0 || SalaryJitter >= 1) throw new InvalidOperationException("SalaryJitter deve estar em [0, 1).");
            if (OnboardingStartProductivity <= 0 || OnboardingStartProductivity > 1) throw new InvalidOperationException("OnboardingStartProductivity deve estar em (0, 1].");
            if (SeveranceSalaries < 0) throw new InvalidOperationException("SeveranceSalaries deve ser >= 0.");
            RequireProbability(PayrollChargesRate, nameof(PayrollChargesRate));
            RequireProbability(RevenueTaxRate, nameof(RevenueTaxRate));
            RequireProbability(TicketDailyChancePerClient, nameof(TicketDailyChancePerClient));
            RequireProbability(TicketExtraChanceWhileNonCompliant, nameof(TicketExtraChanceWhileNonCompliant));
            if (TicketMaxPerDay < 0) throw new InvalidOperationException("TicketMaxPerDay deve ser >= 0.");
        }

        private static void ValidateDefinition(TaskDefinition t, HashSet<string> ids)
        {
            if (t == null || string.IsNullOrWhiteSpace(t.Id)) throw new InvalidOperationException("Tarefa sem Id.");
            if (!ids.Add(t.Id)) throw new InvalidOperationException($"Tarefa duplicada: {t.Id}.");
            if (t.EffortPoints <= 0) throw new InvalidOperationException($"Esforço inválido em {t.Id}.");
        }

        private static void RequireRange(int min, int max, string what)
        {
            if (min <= 0 || max < min) throw new InvalidOperationException($"Faixa inválida para {what}: {min}–{max}.");
        }

        private static void RequireProbability(double p, string what)
        {
            if (p < 0 || p > 1) throw new InvalidOperationException($"{what} deve estar entre 0 e 1.");
        }
    }

    /// <summary>Nível de escritório. O nome exibido vem da localização pela chave <see cref="Id"/>.</summary>
    [Serializable]
    public sealed class OfficeTierDefinition
    {
        public string Id;
        /// <summary>Quantas pessoas cabem, fundador incluído.</summary>
        public int Capacity;
        public long MonthlyRentCents;
        /// <summary>Custo único para mudar para este nível (obra, mudança, mobília).</summary>
        public long UpgradeCostCents;

        public OfficeTierDefinition() { }

        public OfficeTierDefinition(string id, int capacity, long monthlyRentCents, long upgradeCostCents)
        {
            Id = id;
            Capacity = capacity;
            MonthlyRentCents = monthlyRentCents;
            UpgradeCostCents = upgradeCostCents;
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
