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
        public int MaxLeadsPerDay = 8;
        public long MinClientMonthlyFeeCents = Money.FromReais(150).Cents;
        public long MaxClientMonthlyFeeCents = Money.FromReais(400).Cents;
        /// <summary>Com satisfação média da carteira acima disto no fechamento, a reputação sobe 1 (boca a boca).</summary>
        public double ReputationRecoverySatisfaction = 70.0;
        public int ReputationGainPerRelease = 2;

        // Linhas de produto (esquema v4). Uma linha é lançada quando sua tarefa de desenvolvimento termina:
        // o Id entra em Product.Features. Clientes passam a contratar o módulo como adicional na mensalidade.
        public List<ProductLineDefinition> ProductLines = new List<ProductLineDefinition>
        {
            new ProductLineDefinition("linha.nfce", requiredOfficeTier: 1, requiresLineId: null, effort: 2_000,
                launchCostCents: Money.FromReais(10_000).Cents, addOnFeeCents: Money.FromReais(90).Cents, leadBonusPerDay: 0.10),
            new ProductLineDefinition("linha.nfse", 1, null, 2_200, Money.FromReais(12_000).Cents, Money.FromReais(80).Cents, 0.15),
            new ProductLineDefinition("linha.cte", 2, null, 3_500, Money.FromReais(30_000).Cents, Money.FromReais(150).Cents, 0.20),
            new ProductLineDefinition("linha.mdfe", 2, "linha.cte", 1_500, Money.FromReais(15_000).Cents, Money.FromReais(70).Cents, 0.05),
            new ProductLineDefinition("linha.efd", 3, null, 6_000, Money.FromReais(60_000).Cents, Money.FromReais(200).Cents, 0.25),
            new ProductLineDefinition("linha.ibscbs", 3, null, 7_000, Money.FromReais(80_000).Cents, Money.FromReais(180).Cents, 0.30),
        };
        /// <summary>Chance de um cliente novo já assinar cada linha lançada.</summary>
        public double AddOnChanceAtSigning = 0.25;
        /// <summary>Chance diária de um cliente satisfeito contratar uma linha lançada que ainda não tem.</summary>
        public double AddOnDailyAdoptionChance = 0.0012;
        /// <summary>Abaixo desta satisfação, o cliente não compra módulos novos.</summary>
        public double AddOnMinSatisfaction = 60.0;

        // Marketing (esquema v4): uma campanha por vez.
        public List<MarketingCampaignDefinition> MarketingCampaigns = new List<MarketingCampaignDefinition>
        {
            new MarketingCampaignDefinition("mkt.digital", Money.FromReais(4_000).Cents, durationDays: 30, extraLeadsPerDay: 0.4, reputationGain: 0),
            new MarketingCampaignDefinition("mkt.contadores", Money.FromReais(12_000).Cents, 60, 0.8, 1),
            new MarketingCampaignDefinition("mkt.feira", Money.FromReais(30_000).Cents, 30, 1.5, 3),
        };

        // Treinamento (esquema v4)
        public long TrainingCostCents = Money.FromReais(3_000).Cents;
        public int TrainingSkillGain = 6;
        public int TrainingCooldownDays = 60;

        // Infraestrutura (esquema v4): acima da capacidade, incidentes derrubam a satisfação da carteira.
        public List<InfraLevelDefinition> InfraLevels = new List<InfraLevelDefinition>
        {
            new InfraLevelDefinition("infra.vps", 60, Money.FromReais(300).Cents, 0),
            new InfraLevelDefinition("infra.nuvem", 250, Money.FromReais(1_500).Cents, Money.FromReais(5_000).Cents),
            new InfraLevelDefinition("infra.cluster", 1_000, Money.FromReais(6_000).Cents, Money.FromReais(25_000).Cents),
            new InfraLevelDefinition("infra.multiregiao", 5_000, Money.FromReais(20_000).Cents, Money.FromReais(90_000).Cents),
        };
        /// <summary>Chance diária de incidente quando a carteira passa da capacidade: base + k × fração excedente.</summary>
        public double InfraIncidentBaseChance = 0.10;
        public double InfraIncidentChancePerOverload = 0.8;
        public double InfraIncidentMaxChance = 0.8;
        public double InfraIncidentSatisfactionPenalty = 3.0;
        public int InfraIncidentMinEffort = 150;
        public int InfraIncidentMaxEffort = 450;

        // Projetos internos de operação (esquema v6): custam caixa e pontos da equipe, como as linhas de
        // produto, e reduzem o custo de servir a carteira. Efeito permanente depois de concluídos.
        public List<OperationProjectDefinition> OperationProjects = new List<OperationProjectDefinition>
        {
            new OperationProjectDefinition("ops.base_conhecimento", effort: 1_200, costCents: Money.FromReais(6_000).Cents)
                { TicketRateFactor = 0.80 },
            new OperationProjectDefinition("ops.testes_automatizados", 1_800, Money.FromReais(5_000).Cents)
                { BugRateFactor = 0.75 },
            new OperationProjectDefinition("ops.acompanhamento_fiscal", 300, Money.FromReais(2_000).Cents)
                { MonthlyCostCents = Money.FromReais(1_200).Cents, NoteExtraLeadDays = 20 },
            new OperationProjectDefinition("ops.monitoramento", 1_000, Money.FromReais(8_000).Cents)
                { RequiredOfficeTier = 1, MonthlyCostCents = Money.FromReais(600).Cents, IncidentChanceFactor = 0.5, IncidentPenaltyFactor = 0.5 },
            new OperationProjectDefinition("ops.portal_cliente", 2_500, Money.FromReais(15_000).Cents)
                { RequiredOfficeTier = 1, RequiresProjectId = "ops.base_conhecimento", MonthlyCostCents = Money.FromReais(300).Cents,
                  TicketRateFactor = 0.85, SatisfactionRecoveryBonus = 0.1 },
            new OperationProjectDefinition("ops.ci_cd", 1_500, Money.FromReais(10_000).Cents)
                { RequiredOfficeTier = 1, RequiresProjectId = "ops.testes_automatizados", MonthlyCostCents = Money.FromReais(400).Cents,
                  DeliverySpeedFactor = 1.15, ReputationPerRelease = 1 },
        };

        // Alavancas do começo de jogo (esquema v5).
        /// <summary>Fator médio de energia no expediente usado pelo medidor de carga (energia cai de 100 a ~35 no dia).</summary>
        public double LoadMeterEnergyFactor = 0.77;
        /// <summary>Rendimento do fundador em chamados quando o foco é Suporte.</summary>
        public double FounderSupportMultiplier = 1.5;
        /// <summary>Clientes novos esperados a mais por dia quando o foco do fundador é Vendas.</summary>
        public double FounderSalesLeadsPerDay = 0.3;
        /// <summary>Quantos interessados cabem na lista de espera quando há limite de vendas.</summary>
        public int WaitlistMax = 30;
        /// <summary>Fração da lista de espera que desiste a cada virada de mês.</summary>
        public double WaitlistMonthlyGiveUpFraction = 0.5;
        /// <summary>A cada N desistências (ou interessados recusados com a lista cheia), −1 de reputação.</summary>
        public int WaitlistGiveUpsPerReputationLoss = 4;

        // Estágio (esquema v5): bolsa sem encargos de CLT (Lei 11.788/2008), meio período, contrato com prazo.
        public int InternsPerPool = 1;
        public int InternMinSkill = 15;
        public int InternMaxSkill = 30;
        public long InternMinStipendCents = Money.FromReais(1_500).Cents;
        public long InternMaxStipendCents = Money.FromReais(2_000).Cents;
        public long InternOverheadMonthlyCents = Money.FromReais(200).Cents;
        /// <summary>Meio período: fração do rendimento de um contratado com a mesma habilidade.</summary>
        public double InternWorkFactor = 0.5;
        public int InternContractDays = 365;
        public int InternSkillGainPerMonth = 2;
        public int InternMaxSkillFromGrowth = 60;

        // Freelancer (esquema v5): paga à vista para concluir uma tarefa fora da equipe.
        public long FreelancePricePerPointCents = 4_00;
        public int FreelancePointsPerDay = 400;
        public int FreelanceMaxConcurrent = 3;

        // Empréstimo de capital de giro (esquema v5): tabela Price, um por vez.
        public long LoanBaseLimitCents = Money.FromReais(30_000).Cents;
        public double LoanLimitPerMonthlyRevenue = 4.0;
        public long LoanMaxLimitCents = Money.FromReais(80_000).Cents;
        public long LoanMinAmountCents = Money.FromReais(5_000).Cents;
        public double LoanMonthlyInterestRate = 0.025;
        public int LoanInstallments = 12;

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

            if (ProductLines == null) throw new InvalidOperationException("ProductLines ausente.");
            var lineIds = new HashSet<string>();
            foreach (var l in ProductLines)
            {
                if (l == null || string.IsNullOrWhiteSpace(l.Id) || !lineIds.Add(l.Id)) throw new InvalidOperationException("Linha de produto sem Id ou duplicada.");
                if (ids.Contains(l.Id)) throw new InvalidOperationException($"Linha {l.Id} colide com uma tarefa.");
                if (l.DevelopmentEffort <= 0 || l.LaunchCostCents < 0 || l.AddOnFeeCents < 0 || l.LeadBonusPerDay < 0)
                    throw new InvalidOperationException($"Linha {l.Id} inválida.");
                if (l.RequiredOfficeTier < 0 || l.RequiredOfficeTier >= OfficeTiers.Count)
                    throw new InvalidOperationException($"Linha {l.Id} exige escritório inexistente.");
            }
            foreach (var l in ProductLines)
                if (!string.IsNullOrEmpty(l.RequiresLineId) && !lineIds.Contains(l.RequiresLineId))
                    throw new InvalidOperationException($"Linha {l.Id} depende de linha inexistente {l.RequiresLineId}.");
            RequireProbability(AddOnChanceAtSigning, nameof(AddOnChanceAtSigning));
            RequireProbability(AddOnDailyAdoptionChance, nameof(AddOnDailyAdoptionChance));

            if (MarketingCampaigns == null) throw new InvalidOperationException("MarketingCampaigns ausente.");
            var campaignIds = new HashSet<string>();
            foreach (var c in MarketingCampaigns)
            {
                if (c == null || string.IsNullOrWhiteSpace(c.Id) || !campaignIds.Add(c.Id)) throw new InvalidOperationException("Campanha sem Id ou duplicada.");
                if (c.CostCents < 0 || c.DurationDays < 1 || c.ExtraLeadsPerDay < 0 || c.ReputationGain < 0)
                    throw new InvalidOperationException($"Campanha {c.Id} inválida.");
            }
            if (TrainingCostCents < 0 || TrainingSkillGain < 1 || TrainingCooldownDays < 0)
                throw new InvalidOperationException("Parâmetros de treinamento inválidos.");

            if (InfraLevels == null || InfraLevels.Count == 0) throw new InvalidOperationException("Sem níveis de infraestrutura.");
            for (int i = 0; i < InfraLevels.Count; i++)
            {
                var f = InfraLevels[i];
                if (f == null || string.IsNullOrWhiteSpace(f.Id) || f.ClientCapacity < 1 || f.MonthlyCostCents < 0 || f.UpgradeCostCents < 0)
                    throw new InvalidOperationException($"Infraestrutura {i} inválida.");
                if (i > 0 && f.ClientCapacity <= InfraLevels[i - 1].ClientCapacity)
                    throw new InvalidOperationException($"Capacidade da infraestrutura {f.Id} precisa crescer.");
            }
            RequireProbability(InfraIncidentBaseChance, nameof(InfraIncidentBaseChance));
            RequireProbability(InfraIncidentMaxChance, nameof(InfraIncidentMaxChance));
            if (InfraIncidentChancePerOverload < 0 || InfraIncidentSatisfactionPenalty < 0)
                throw new InvalidOperationException("Parâmetros de incidente inválidos.");
            RequireRange(InfraIncidentMinEffort, InfraIncidentMaxEffort, "esforço de incidente");

            if (OperationProjects == null) throw new InvalidOperationException("OperationProjects ausente.");
            var projectIds = new HashSet<string>();
            foreach (var p in OperationProjects)
            {
                if (p == null || string.IsNullOrWhiteSpace(p.Id) || !projectIds.Add(p.Id)) throw new InvalidOperationException("Projeto sem Id ou duplicado.");
                if (ids.Contains(p.Id) || lineIds.Contains(p.Id)) throw new InvalidOperationException($"Projeto {p.Id} colide com tarefa ou linha.");
                if (p.DevelopmentEffort <= 0 || p.CostCents < 0 || p.MonthlyCostCents < 0
                    || p.TicketRateFactor <= 0 || p.TicketRateFactor > 1 || p.BugRateFactor <= 0 || p.BugRateFactor > 1
                    || p.IncidentChanceFactor < 0 || p.IncidentChanceFactor > 1 || p.IncidentPenaltyFactor < 0 || p.IncidentPenaltyFactor > 1
                    || p.DeliverySpeedFactor < 1 || p.SatisfactionRecoveryBonus < 0 || p.ReputationPerRelease < 0 || p.NoteExtraLeadDays < 0)
                    throw new InvalidOperationException($"Projeto {p.Id} inválido.");
                if (p.RequiredOfficeTier < 0 || p.RequiredOfficeTier >= OfficeTiers.Count)
                    throw new InvalidOperationException($"Projeto {p.Id} exige escritório inexistente.");
            }
            foreach (var p in OperationProjects)
                if (!string.IsNullOrEmpty(p.RequiresProjectId) && !projectIds.Contains(p.RequiresProjectId))
                    throw new InvalidOperationException($"Projeto {p.Id} depende de projeto inexistente {p.RequiresProjectId}.");

            if (LoadMeterEnergyFactor <= 0 || LoadMeterEnergyFactor > 1) throw new InvalidOperationException("LoadMeterEnergyFactor deve estar em (0, 1].");
            if (FounderSupportMultiplier < 1 || FounderSalesLeadsPerDay < 0) throw new InvalidOperationException("Parâmetros de foco do fundador inválidos.");
            if (WaitlistMax < 0 || WaitlistGiveUpsPerReputationLoss < 1) throw new InvalidOperationException("Parâmetros de lista de espera inválidos.");
            RequireProbability(WaitlistMonthlyGiveUpFraction, nameof(WaitlistMonthlyGiveUpFraction));
            if (InternsPerPool < 0 || InternContractDays < 1 || InternSkillGainPerMonth < 0 || InternOverheadMonthlyCents < 0)
                throw new InvalidOperationException("Parâmetros de estágio inválidos.");
            RequireRange(InternMinSkill, InternMaxSkill, "habilidade de estagiário");
            if (InternMinStipendCents <= 0 || InternMaxStipendCents < InternMinStipendCents) throw new InvalidOperationException("Bolsa de estágio inválida.");
            if (InternWorkFactor <= 0 || InternWorkFactor > 1) throw new InvalidOperationException("InternWorkFactor deve estar em (0, 1].");
            if (FreelancePricePerPointCents < 0 || FreelancePointsPerDay < 1 || FreelanceMaxConcurrent < 0)
                throw new InvalidOperationException("Parâmetros de freelancer inválidos.");
            if (LoanBaseLimitCents < 0 || LoanMaxLimitCents < LoanBaseLimitCents || LoanMinAmountCents <= 0 || LoanLimitPerMonthlyRevenue < 0
                || LoanMonthlyInterestRate < 0 || LoanMonthlyInterestRate >= 1 || LoanInstallments < 1)
                throw new InvalidOperationException("Parâmetros de empréstimo inválidos.");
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

    /// <summary>Nova linha de produto (outro documento fiscal). O Id é também a chave da feature e da tarefa.</summary>
    [Serializable]
    public sealed class ProductLineDefinition
    {
        public string Id;
        /// <summary>Índice mínimo em <c>OfficeTiers</c> para começar o desenvolvimento.</summary>
        public int RequiredOfficeTier;
        /// <summary>Linha que precisa estar lançada antes (null = nenhuma).</summary>
        public string RequiresLineId;
        public double DevelopmentEffort;
        /// <summary>Custo único ao iniciar (homologação, certificados, consultoria fiscal).</summary>
        public long LaunchCostCents;
        /// <summary>Acréscimo na mensalidade de quem contrata o módulo.</summary>
        public long AddOnFeeCents;
        /// <summary>Clientes novos esperados a mais por dia depois do lançamento (mercado novo).</summary>
        public double LeadBonusPerDay;

        public ProductLineDefinition() { }

        public ProductLineDefinition(string id, int requiredOfficeTier, string requiresLineId, double effort,
            long launchCostCents, long addOnFeeCents, double leadBonusPerDay)
        {
            Id = id;
            RequiredOfficeTier = requiredOfficeTier;
            RequiresLineId = requiresLineId;
            DevelopmentEffort = effort;
            LaunchCostCents = launchCostCents;
            AddOnFeeCents = addOnFeeCents;
            LeadBonusPerDay = leadBonusPerDay;
        }
    }

    /// <summary>
    /// Projeto interno de operação. Fatores multiplicam taxas (1 = sem efeito); os efeitos de vários
    /// projetos concluídos se combinam por produto (fatores) ou soma (bônus).
    /// </summary>
    [Serializable]
    public sealed class OperationProjectDefinition
    {
        public string Id;
        public int RequiredOfficeTier;
        /// <summary>Projeto que precisa estar concluído antes (null = nenhum).</summary>
        public string RequiresProjectId;
        public double DevelopmentEffort;
        /// <summary>Custo único ao iniciar (licenças, ferramentas, consultoria).</summary>
        public long CostCents;
        /// <summary>Custo recorrente depois de concluído (assinatura, ferramenta).</summary>
        public long MonthlyCostCents;
        /// <summary>Multiplica a chance diária de chamado por cliente.</summary>
        public double TicketRateFactor = 1.0;
        /// <summary>Multiplica a chance diária de bug.</summary>
        public double BugRateFactor = 1.0;
        /// <summary>Multiplica a chance diária de queda de infraestrutura.</summary>
        public double IncidentChanceFactor = 1.0;
        /// <summary>Multiplica a queda de satisfação de cada incidente.</summary>
        public double IncidentPenaltyFactor = 1.0;
        /// <summary>Multiplica o rendimento em features e Notas Técnicas (entregas mais rápidas).</summary>
        public double DeliverySpeedFactor = 1.0;
        /// <summary>Recuperação diária de satisfação a mais por cliente.</summary>
        public double SatisfactionRecoveryBonus;
        /// <summary>Reputação extra a cada feature lançada.</summary>
        public int ReputationPerRelease;
        /// <summary>Dias a mais entre a publicação e a vigência de cada Nota Técnica (a equipe fica sabendo antes).</summary>
        public int NoteExtraLeadDays;

        public OperationProjectDefinition() { }

        public OperationProjectDefinition(string id, double effort, long costCents)
        {
            Id = id;
            DevelopmentEffort = effort;
            CostCents = costCents;
        }
    }

    [Serializable]
    public sealed class MarketingCampaignDefinition
    {
        public string Id;
        public long CostCents;
        public int DurationDays;
        public double ExtraLeadsPerDay;
        /// <summary>Reputação ganha ao lançar a campanha (visibilidade de marca).</summary>
        public int ReputationGain;

        public MarketingCampaignDefinition() { }

        public MarketingCampaignDefinition(string id, long costCents, int durationDays, double extraLeadsPerDay, int reputationGain)
        {
            Id = id;
            CostCents = costCents;
            DurationDays = durationDays;
            ExtraLeadsPerDay = extraLeadsPerDay;
            ReputationGain = reputationGain;
        }
    }

    [Serializable]
    public sealed class InfraLevelDefinition
    {
        public string Id;
        /// <summary>Clientes atendidos sem degradação.</summary>
        public int ClientCapacity;
        public long MonthlyCostCents;
        public long UpgradeCostCents;

        public InfraLevelDefinition() { }

        public InfraLevelDefinition(string id, int clientCapacity, long monthlyCostCents, long upgradeCostCents)
        {
            Id = id;
            ClientCapacity = clientCapacity;
            MonthlyCostCents = monthlyCostCents;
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
