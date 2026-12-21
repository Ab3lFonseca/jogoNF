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
        public int CandidatePoolSize = 4;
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

        // Papéis (esquema v8). Rendimento por tipo de tarefa em relação ao desenvolvedor, fator do salário de
        // mercado e peso no sorteio de candidatos. O primeiro candidato de cada leva é sempre desenvolvedor.
        public List<RoleDefinition> Roles = new List<RoleDefinition>
        {
            new RoleDefinition(EmployeeRole.Developer, development: 1.0, support: 1.0, operations: 1.0, salary: 1.0, candidateWeight: 0.45),
            new RoleDefinition(EmployeeRole.Support, 0.5, 1.6, 0.5, 0.75, 0.30),
            new RoleDefinition(EmployeeRole.Sales, 0.0, 0.0, 0.0, 0.90, 0.15),
            new RoleDefinition(EmployeeRole.DevOps, 0.8, 0.8, 1.6, 1.15, 0.10),
        };
        /// <summary>Interessados por dia de um vendedor com habilidade 100; a equipe satura em <see cref="SalesMaxLeadsPerDay"/>.</summary>
        public double SalesLeadsPerDayAtFullSkill = 0.5;
        public double SalesMaxLeadsPerDay = 1.0;
        /// <summary>Capacidade a mais da infraestrutura por DevOps com habilidade 100 (fração), e o teto da soma.</summary>
        public double DevOpsInfraCapacityBonus = 0.4;
        public double DevOpsMaxInfraCapacityBonus = 0.5;

        // Moral e benefícios (esquema v8). A moral anda até MoraleChangePerDay por dia na direção do alvo.
        /// <summary>Alvo com salário de mercado, sem benefícios nem sobrecarga; nela o rendimento é neutro.</summary>
        public double MoraleBase = 60.0;
        public double MoraleAtHiring = 70.0;
        public double MoraleChangePerDay = 1.0;
        /// <summary>Pontos por 100% de diferença entre o salário e o mercado, com limites para cada lado.</summary>
        public double MoralePerSalaryGap = 120.0;
        public double MoraleMaxSalaryPenalty = 30.0;
        public double MoraleMaxSalaryBonus = 10.0;
        /// <summary>Pontos perdidos por 100% de carga acima de 100%, com limite.</summary>
        public double MoralePerOverload = 50.0;
        public double MoraleMaxOverloadPenalty = 25.0;
        public double MoraleMinProductivity = 0.80;
        public double MoraleMaxProductivity = 1.10;
        /// <summary>Abaixo disto a pessoa pode pedir demissão; a chance cresce até <see cref="ResignMaxMonthlyChance"/> em moral 0.</summary>
        public double MoraleRiskThreshold = 40.0;
        public double ResignMaxMonthlyChance = 0.8;
        /// <summary>Cada pedido de demissão custa reputação e abala a moral de quem ficou.</summary>
        public int ReputationLossPerResignation = 2;
        public double ResignationMoraleShock = 4.0;
        /// <summary>
        /// Clima: na virada do mês, a moral média dos contratados muda a reputação. É o que faz cuidar da equipe
        /// se pagar; só pelo rendimento, ignorar salários e benefícios sairia mais barato.
        /// </summary>
        public int ClimateMinTeam = 3;
        public double ClimateGoodMorale = 75.0;
        public double ClimateBadMorale = 60.0;
        public int ClimateReputationPerMonth = 2;
        /// <summary>Moral que cada contratado perde na hora quando um benefício é cortado.</summary>
        public double BenefitCutMoralePenalty = 12.0;
        public List<BenefitDefinition> Benefits = new List<BenefitDefinition>
        {
            new BenefitDefinition("benef.home_office", Money.FromReais(120).Cents, moraleBonus: 5) { EnergyDrainFactor = 0.9 },
            new BenefitDefinition("benef.vale_refeicao", Money.FromReais(450).Cents, 9),
            new BenefitDefinition("benef.plano_saude", Money.FromReais(350).Cents, 10),
        };

        // Suporte
        public double TicketDailyChancePerClient = 0.02;
        /// <summary>Chance extra diária por cliente enquanto há Nota Técnica vencida (rejeições geram chamados).</summary>
        public double TicketExtraChanceWhileNonCompliant = 0.25;
        public int TicketMaxPerDay = 100;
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
        public double LeadChancePerReputation = 0.009;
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
                launchCostCents: Money.FromReais(10_000).Cents, addOnFeeCents: Money.FromReais(90).Cents, leadBonusPerDay: 0.06,
                ("seg.varejo", 1)),
            new ProductLineDefinition("linha.nfse", 1, null, 2_200, Money.FromReais(12_000).Cents, Money.FromReais(80).Cents, 0.09,
                ("seg.servicos", 5), ("seg.contabil", 1)),
            new ProductLineDefinition("linha.cte", 2, null, 3_500, Money.FromReais(30_000).Cents, Money.FromReais(150).Cents, 0.12,
                ("seg.transporte", 1)),
            new ProductLineDefinition("linha.mdfe", 2, "linha.cte", 1_500, Money.FromReais(15_000).Cents, Money.FromReais(70).Cents, 0.03,
                ("seg.transporte", 1)),
            new ProductLineDefinition("linha.efd", 3, null, 6_000, Money.FromReais(60_000).Cents, Money.FromReais(200).Cents, 0.15,
                ("seg.industria", 3), ("seg.contabil", 2)),
            new ProductLineDefinition("linha.ibscbs", 3, null, 7_000, Money.FromReais(80_000).Cents, Money.FromReais(180).Cents, 0.18,
                ("seg.varejo", 2), ("seg.servicos", 2), ("seg.industria", 2), ("seg.transporte", 1), ("seg.contabil", 2)),
        };
        /// <summary>Chance de um cliente novo já assinar cada linha lançada.</summary>
        public double AddOnChanceAtSigning = 0.25;
        /// <summary>Chance diária de um cliente satisfeito contratar uma linha lançada que ainda não tem.</summary>
        public double AddOnDailyAdoptionChance = 0.0012;
        /// <summary>Multiplicam as duas chances acima: linha que atende o segmento do cliente e linha que não atende.</summary>
        public double AddOnFactorTargetSegment = 2.0;
        public double AddOnFactorOtherSegment = 0.4;
        /// <summary>Abaixo desta satisfação, o cliente não compra módulos novos.</summary>
        public double AddOnMinSatisfaction = 60.0;

        // Segmentos de cliente (esquema v7). O peso é a participação no mercado que chega sem canal dirigido.
        // PlanPreferences segue a ordem de PricingPlans.
        public List<ClientSegmentDefinition> ClientSegments = new List<ClientSegmentDefinition>
        {
            new ClientSegmentDefinition("seg.varejo", marketWeight: 0.40, feeFactor: 0.90, ticketFactor: 1.0)
                { PlanPreferences = { 0.55, 0.40, 0.05 },
                  NamePrefixes = { "Mercado", "Farmácia", "Padaria", "Papelaria", "Ótica", "Auto Peças", "Confecções", "Materiais de Construção" } },
            new ClientSegmentDefinition("seg.servicos", 0.25, 0.90, 0.8)
                { PlanPreferences = { 0.40, 0.45, 0.15 },
                  NamePrefixes = { "Clínica", "Oficina", "Estúdio", "Consultoria", "Academia", "Escola" } },
            new ClientSegmentDefinition("seg.industria", 0.15, 1.50, 1.3)
                { PlanPreferences = { 0.10, 0.50, 0.40 },
                  NamePrefixes = { "Metalúrgica", "Indústria", "Tecelagem", "Plásticos", "Alimentos" } },
            new ClientSegmentDefinition("seg.transporte", 0.08, 1.20, 1.1)
                { PlanPreferences = { 0.20, 0.50, 0.30 },
                  NamePrefixes = { "Transportadora", "Logística", "Expresso", "Cargas" } },
            new ClientSegmentDefinition("seg.contabil", 0.12, 1.10, 1.2)
                { PlanPreferences = { 0.15, 0.50, 0.35 }, ReferralWeight = 5,
                  NamePrefixes = { "Contabilidade", "Escritório Contábil", "Assessoria Fiscal" } },
        };

        // Planos (esquema v7), do mais barato ao mais caro. O jogador escolhe quais oferecer.
        public List<PricingPlanDefinition> PricingPlans = new List<PricingPlanDefinition>
        {
            new PricingPlanDefinition("plano.basico", feeFactor: 0.60, ticketFactor: 0.6, slaPenaltyFactor: 0.7) { AllowsAddOns = false, OfferedAtStart = true },
            new PricingPlanDefinition("plano.pro", 1.10, 1.0, 1.0) { OfferedAtStart = true },
            new PricingPlanDefinition("plano.empresarial", 1.90, 1.7, 1.6) { RequiredReputation = 30 },
        };
        /// <summary>Chance de aceitar um plano um degrau acima do que o cliente queria (multiplica por degrau).</summary>
        public double PlanUpsellAcceptance = 0.35;

        // Canais (esquema v7). Pesos por segmento de quem chega por cada canal; vazio = pesos do mercado.
        // Feiras e linhas de produto têm os próprios pesos.
        public List<ChannelDefinition> Channels = new List<ChannelDefinition>
        {
            new ChannelDefinition(Systems.Commercial.Organic),
            new ChannelDefinition(Systems.Commercial.Referral),
            new ChannelDefinition(Systems.Commercial.Ads, ("seg.varejo", 5), ("seg.servicos", 4), ("seg.industria", 1), ("seg.transporte", 0.5), ("seg.contabil", 0.5)),
            new ChannelDefinition(Systems.Commercial.Accountants, ("seg.varejo", 3), ("seg.servicos", 4), ("seg.industria", 1), ("seg.transporte", 1), ("seg.contabil", 3)),
            new ChannelDefinition(Systems.Commercial.Fairs),
            new ChannelDefinition(Systems.Commercial.Erp, ("seg.varejo", 2), ("seg.industria", 4), ("seg.transporte", 2)),
            new ChannelDefinition(Systems.Commercial.Product),
            new ChannelDefinition(Systems.Commercial.SalesTeam, ("seg.varejo", 1), ("seg.servicos", 2), ("seg.industria", 4), ("seg.transporte", 2), ("seg.contabil", 2)),
            new ChannelDefinition(Systems.Commercial.FounderSales, ("seg.varejo", 2), ("seg.servicos", 2), ("seg.industria", 3), ("seg.transporte", 1), ("seg.contabil", 2)),
        };

        // Indicação: satura em ReferralMaxLeadsPerDay por mais que a carteira cresça.
        /// <summary>Só cliente com pelo menos esta satisfação indica.</summary>
        public double ReferralMinSatisfaction = 75.0;
        /// <summary>Interessados por dia por cliente satisfeito (escritório contábil vale ReferralWeight clientes).</summary>
        public double ReferralLeadsPerSatisfiedClient = 0.0015;
        public double ReferralMaxLeadsPerDay = 0.3;

        // Anúncios: verba mensal por nível, com rendimento decrescente: máximo × (1 − e^(−verba/escala)).
        public List<long> AdMonthlyBudgetsCents = new List<long>
        {
            0, Money.FromReais(1_000).Cents, Money.FromReais(3_000).Cents, Money.FromReais(8_000).Cents, Money.FromReais(20_000).Cents,
        };
        public double AdMaxLeadsPerDay = 0.6;
        public long AdSaturationScaleCents = Money.FromReais(8_000).Cents;

        // Parceria com contadores: mensalidade fixa.
        public long AccountantPartnershipMonthlyCents = Money.FromReais(4_000).Cents;
        public double AccountantPartnershipLeadsPerDay = 0.22;

        // Feiras: data fixa no calendário, inscrição paga com antecedência; os interessados chegam a partir do dia.
        public int FairRegistrationDeadlineDays = 7;
        public List<FairDefinition> Fairs = new List<FairDefinition>
        {
            new FairDefinition("feira.varejo", 3, 16, Money.FromReais(12_000).Cents, 0.9, 30, 1,
                ("seg.varejo", 6), ("seg.servicos", 2), ("seg.contabil", 1)),
            new FairDefinition("feira.logistica", 6, 15, Money.FromReais(20_000).Cents, 1.0, 30, 2,
                ("seg.transporte", 7), ("seg.industria", 3)),
            new FairDefinition("feira.industria", 9, 14, Money.FromReais(35_000).Cents, 1.3, 30, 3,
                ("seg.industria", 6), ("seg.contabil", 2), ("seg.transporte", 1)),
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
            // Projeto comercial (esquema v7): abre um canal permanente. Aparece na frente Comercial do painel Investir.
            new OperationProjectDefinition("ops.integracao_erp", 2_000, Money.FromReais(20_000).Cents)
                { RequiredOfficeTier = 2, MonthlyCostCents = Money.FromReais(1_500).Cents, ChannelId = Systems.Commercial.Erp, ChannelLeadsPerDay = 0.15 },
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

        // Investidor (esquema v9): opcional; dinheiro em troca de participação, distribuição de lucro e metas trimestrais.
        public List<InvestorRoundDefinition> InvestorRounds = new List<InvestorRoundDefinition>
        {
            new InvestorRoundDefinition
            {
                Id = "rodada.anjo", Equity = 0.15, RevenueMultiple = 12,
                MinAmountCents = Money.FromReais(50_000).Cents, MaxAmountCents = Money.FromReais(150_000).Cents,
                RequiredClients = 8, QuarterlyGrowth = 0.40,
            },
            new InvestorRoundDefinition
            {
                Id = "rodada.seed", Equity = 0.20, RevenueMultiple = 10,
                MinAmountCents = Money.FromReais(300_000).Cents, MaxAmountCents = Money.FromReais(1_500_000).Cents,
                RequiredClients = 100, RequiredRevenueCents = Money.FromReais(40_000).Cents, RequiredReputation = 50, QuarterlyGrowth = 0.50,
            },
        };
        /// <summary>Receita mensal em que o crescimento cobrado cai à metade: crescer 20% é fácil pequeno e difícil grande.</summary>
        public long InvestorGrowthHalfRevenueCents = Money.FromReais(300_000).Cents;
        public double InvestorMinQuarterlyGrowth = 0.03;
        public double InvestorMinSatisfaction = 60.0;
        public int InvestorMissesToOust = 3;
        public int InvestorResponseDays = 30;
        public int InvestorReputationPerGoal = 1;
        /// <summary>O primeiro trimestre cobrado tem pelo menos este prazo.</summary>
        public int InvestorMinFirstGoalDays = 80;
        /// <summary>Valor da empresa na recompra, em meses de receita.</summary>
        public double InvestorValuationMultiple = 12.0;
        public double InvestorMinBuybackMultiple = 1.5;

        // Metas por fase (esquema v9): uma fase por nível de escritório.
        public int ReputationPerGoal = 1;
        public int ReputationPerStage = 1;
        public List<StageDefinition> Stages = new List<StageDefinition>
        {
            new StageDefinition("fase.garagem",
                new GoalDefinition("meta.lancar", GoalMetric.ProductLaunched, 1),
                new GoalDefinition("meta.clientes_10", GoalMetric.Clients, 10),
                new GoalDefinition("meta.nt_1", GoalMetric.NotesDeliveredOnTime, 1)),
            new StageDefinition("fase.sala",
                new GoalDefinition("meta.clientes_50", GoalMetric.Clients, 50),
                new GoalDefinition("meta.satisfacao_70", GoalMetric.AverageSatisfaction, 70),
                new GoalDefinition("meta.linhas_1", GoalMetric.ProductLines, 1),
                new GoalDefinition("meta.projetos_1", GoalMetric.OperationProjects, 1)),
            new StageDefinition("fase.escritorio",
                new GoalDefinition("meta.clientes_250", GoalMetric.Clients, 250),
                new GoalDefinition("meta.receita_100k", GoalMetric.MonthlyRevenueCents, Money.FromReais(100_000).Cents),
                new GoalDefinition("meta.moral_70", GoalMetric.AverageMorale, 70),
                new GoalDefinition("meta.linhas_4", GoalMetric.ProductLines, 4)),
            new StageDefinition("fase.andar",
                new GoalDefinition("meta.clientes_1000", GoalMetric.Clients, 1_000),
                new GoalDefinition("meta.receita_400k", GoalMetric.MonthlyRevenueCents, Money.FromReais(400_000).Cents),
                new GoalDefinition("meta.linhas_6", GoalMetric.ProductLines, 6),
                new GoalDefinition("meta.nt_10", GoalMetric.NotesDeliveredOnTime, 10)),
            new StageDefinition("fase.predio",
                new GoalDefinition("meta.clientes_3000", GoalMetric.Clients, 3_000),
                new GoalDefinition("meta.receita_1m", GoalMetric.MonthlyRevenueCents, Money.FromReais(1_000_000).Cents),
                new GoalDefinition("meta.satisfacao_85", GoalMetric.AverageSatisfaction, 85)),
        };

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
            if (AddOnFactorTargetSegment < 0 || AddOnFactorOtherSegment < 0) throw new InvalidOperationException("Fatores de módulo por segmento inválidos.");
            ValidateCommercial();
            ValidatePeople();
            ValidateInvestorsAndStages();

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
                    || p.ChannelLeadsPerDay < 0 || (p.ChannelLeadsPerDay > 0) != !string.IsNullOrEmpty(p.ChannelId)
                    || (p.ChannelLeadsPerDay > 0 && !Channels.Exists(c => c.Id == p.ChannelId))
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

        private void ValidateCommercial()
        {
            if (ClientSegments == null || ClientSegments.Count == 0) throw new InvalidOperationException("Sem segmentos de cliente.");
            if (PricingPlans == null || PricingPlans.Count == 0) throw new InvalidOperationException("Sem planos.");
            var segmentIds = new HashSet<string>();
            double market = 0;
            foreach (var g in ClientSegments)
            {
                if (g == null || string.IsNullOrWhiteSpace(g.Id) || !segmentIds.Add(g.Id)) throw new InvalidOperationException("Segmento sem Id ou duplicado.");
                if (g.MarketWeight < 0 || g.FeeFactor <= 0 || g.TicketFactor < 0 || g.ReferralWeight < 0)
                    throw new InvalidOperationException($"Segmento {g.Id} inválido.");
                if (g.NamePrefixes == null || g.NamePrefixes.Count == 0) throw new InvalidOperationException($"Segmento {g.Id} sem nomes.");
                if (g.PlanPreferences == null || g.PlanPreferences.Count != PricingPlans.Count)
                    throw new InvalidOperationException($"Segmento {g.Id} precisa de uma preferência por plano.");
                double preference = 0;
                foreach (double w in g.PlanPreferences)
                {
                    if (w < 0) throw new InvalidOperationException($"Segmento {g.Id} com preferência de plano negativa.");
                    preference += w;
                }
                if (preference <= 0) throw new InvalidOperationException($"Segmento {g.Id} sem preferência de plano.");
                market += g.MarketWeight;
            }
            if (market <= 0) throw new InvalidOperationException("Os pesos de mercado dos segmentos somam zero.");
            if (!segmentIds.Contains(ClientDefaults.SegmentId)) throw new InvalidOperationException($"Falta o segmento padrão {ClientDefaults.SegmentId}.");

            var planIds = new HashSet<string>();
            bool anyOffered = false;
            for (int i = 0; i < PricingPlans.Count; i++)
            {
                var p = PricingPlans[i];
                if (p == null || string.IsNullOrWhiteSpace(p.Id) || !planIds.Add(p.Id)) throw new InvalidOperationException("Plano sem Id ou duplicado.");
                if (p.FeeFactor <= 0 || p.TicketFactor < 0 || p.SlaPenaltyFactor < 0 || p.RequiredReputation < 0 || p.RequiredReputation > 100)
                    throw new InvalidOperationException($"Plano {p.Id} inválido.");
                if (i > 0 && p.FeeFactor <= PricingPlans[i - 1].FeeFactor) throw new InvalidOperationException($"O plano {p.Id} precisa ser mais caro que o anterior.");
                anyOffered |= p.OfferedAtStart;
            }
            if (!anyOffered) throw new InvalidOperationException("Nenhum plano oferecido no início.");
            if (!planIds.Contains(ClientDefaults.PlanId)) throw new InvalidOperationException($"Falta o plano padrão {ClientDefaults.PlanId}.");
            RequireProbability(PlanUpsellAcceptance, nameof(PlanUpsellAcceptance));

            if (Channels == null) throw new InvalidOperationException("Channels ausente.");
            var channelIds = new HashSet<string>();
            foreach (var c in Channels)
            {
                if (c == null || string.IsNullOrWhiteSpace(c.Id) || !channelIds.Add(c.Id)) throw new InvalidOperationException("Canal sem Id ou duplicado.");
                ValidateWeights(c.SegmentWeights, segmentIds, c.Id);
            }
            foreach (string id in Systems.Commercial.AllChannels)
                if (!channelIds.Contains(id)) throw new InvalidOperationException($"Falta o canal {id}.");
            foreach (var l in ProductLines) ValidateWeights(l.SegmentWeights, segmentIds, l.Id);

            if (ReferralMinSatisfaction < 0 || ReferralLeadsPerSatisfiedClient < 0 || ReferralMaxLeadsPerDay <= 0)
                throw new InvalidOperationException("Parâmetros de indicação inválidos.");
            if (AdMonthlyBudgetsCents == null || AdMonthlyBudgetsCents.Count == 0 || AdMonthlyBudgetsCents[0] != 0)
                throw new InvalidOperationException("O primeiro nível de verba de anúncios precisa ser zero.");
            for (int i = 1; i < AdMonthlyBudgetsCents.Count; i++)
                if (AdMonthlyBudgetsCents[i] <= AdMonthlyBudgetsCents[i - 1]) throw new InvalidOperationException("As verbas de anúncios precisam crescer.");
            if (AdMaxLeadsPerDay < 0 || AdSaturationScaleCents <= 0) throw new InvalidOperationException("Parâmetros de anúncios inválidos.");
            if (AccountantPartnershipMonthlyCents < 0 || AccountantPartnershipLeadsPerDay < 0) throw new InvalidOperationException("Parâmetros da parceria inválidos.");
            if (Fairs == null || FairRegistrationDeadlineDays < 0) throw new InvalidOperationException("Parâmetros de feiras inválidos.");
            var fairIds = new HashSet<string>();
            foreach (var f in Fairs)
            {
                if (f == null || string.IsNullOrWhiteSpace(f.Id) || !fairIds.Add(f.Id)) throw new InvalidOperationException("Feira sem Id ou duplicada.");
                if (f.Month < 1 || f.Month > 12 || f.Day < 1 || f.Day > 28 || f.CostCents < 0 || f.LeadsPerDay < 0 || f.LeadDays < 1 || f.ReputationGain < 0)
                    throw new InvalidOperationException($"Feira {f.Id} inválida (o dia vai de 1 a 28).");
                ValidateWeights(f.SegmentWeights, segmentIds, f.Id);
            }
        }

        private void ValidateInvestorsAndStages()
        {
            if (InvestorRounds == null || Stages == null) throw new InvalidOperationException("Rodadas ou fases ausentes.");
            double equity = 0;
            var ids = new HashSet<string>();
            foreach (var r in InvestorRounds)
            {
                if (r == null || string.IsNullOrWhiteSpace(r.Id) || !ids.Add(r.Id) || r.Equity <= 0 || r.RevenueMultiple < 0 || r.MinAmountCents <= 0
                    || r.MaxAmountCents < r.MinAmountCents || r.QuarterlyGrowth < 0)
                    throw new InvalidOperationException("Rodada de investimento inválida ou duplicada.");
                equity += r.Equity;
            }
            if (equity >= 1) throw new InvalidOperationException("As rodadas somam 100% ou mais da empresa.");
            if (InvestorGrowthHalfRevenueCents <= 0 || InvestorMinQuarterlyGrowth < 0 || InvestorMinSatisfaction < 0 || InvestorMinSatisfaction > 100
                || InvestorMissesToOust < 2 || InvestorResponseDays < 1 || InvestorReputationPerGoal < 0 || InvestorMinFirstGoalDays < 0
                || InvestorValuationMultiple < 0 || InvestorMinBuybackMultiple < 1)
                throw new InvalidOperationException("Parâmetros do investidor inválidos.");
            if (ReputationPerGoal < 0 || ReputationPerStage < 0) throw new InvalidOperationException("Recompensa de meta inválida.");
            foreach (var stage in Stages)
            {
                if (stage == null || string.IsNullOrWhiteSpace(stage.Id) || stage.Goals == null || stage.Goals.Count == 0)
                    throw new InvalidOperationException("Fase sem Id ou sem metas.");
                foreach (var g in stage.Goals)
                    if (g == null || string.IsNullOrWhiteSpace(g.Id) || !ids.Add(g.Id) || g.Target <= 0 || !Enum.IsDefined(typeof(GoalMetric), g.Metric))
                        throw new InvalidOperationException($"Meta inválida ou duplicada na fase {stage.Id}.");
            }
        }

        private void ValidatePeople()
        {
            if (Roles == null) throw new InvalidOperationException("Roles ausente.");
            double candidates = 0;
            foreach (EmployeeRole role in Enum.GetValues(typeof(EmployeeRole)))
            {
                var found = Roles.FindAll(r => r != null && r.Role == role);
                if (found.Count != 1) throw new InvalidOperationException($"O papel {role} precisa de exatamente uma definição.");
                var d = found[0];
                if (d.DevelopmentRate < 0 || d.SupportRate < 0 || d.OperationsRate < 0 || d.SalaryFactor <= 0 || d.CandidateWeight < 0)
                    throw new InvalidOperationException($"Papel {role} inválido.");
                candidates += d.CandidateWeight;
            }
            if (candidates <= 0) throw new InvalidOperationException("Os pesos de candidatos por papel somam zero.");
            if (SalesLeadsPerDayAtFullSkill < 0 || SalesMaxLeadsPerDay <= 0) throw new InvalidOperationException("Parâmetros da equipe de vendas inválidos.");
            if (DevOpsInfraCapacityBonus < 0 || DevOpsMaxInfraCapacityBonus < 0) throw new InvalidOperationException("Parâmetros de DevOps inválidos.");

            if (MoraleBase <= 0 || MoraleBase >= 100) throw new InvalidOperationException("MoraleBase deve estar em (0, 100).");
            if (MoraleAtHiring < 0 || MoraleAtHiring > 100 || MoraleRiskThreshold <= 0 || MoraleRiskThreshold > 100)
                throw new InvalidOperationException("Limites de moral inválidos.");
            if (MoraleChangePerDay <= 0 || MoralePerSalaryGap < 0 || MoraleMaxSalaryPenalty < 0 || MoraleMaxSalaryBonus < 0
                || MoralePerOverload < 0 || MoraleMaxOverloadPenalty < 0 || BenefitCutMoralePenalty < 0)
                throw new InvalidOperationException("Parâmetros de moral inválidos.");
            if (MoraleMinProductivity <= 0 || MoraleMinProductivity > 1 || MoraleMaxProductivity < 1)
                throw new InvalidOperationException("Rendimento por moral inválido.");
            RequireProbability(ResignMaxMonthlyChance, nameof(ResignMaxMonthlyChance));
            if (ReputationLossPerResignation < 0 || ResignationMoraleShock < 0 || ClimateMinTeam < 1
                || ClimateReputationPerMonth < 0 || ClimateGoodMorale <= ClimateBadMorale)
                throw new InvalidOperationException("Parâmetros de clima ou demissão inválidos.");
            if (Benefits == null) throw new InvalidOperationException("Benefits ausente.");
            var benefitIds = new HashSet<string>();
            foreach (var b in Benefits)
                if (b == null || string.IsNullOrWhiteSpace(b.Id) || !benefitIds.Add(b.Id) || b.MonthlyCostPerPersonCents < 0
                    || b.MoraleBonus < 0 || b.EnergyDrainFactor <= 0 || b.EnergyDrainFactor > 1)
                    throw new InvalidOperationException("Benefício inválido ou duplicado.");
        }

        /// <summary>Lista vazia é válida: usa os pesos do mercado.</summary>
        private static void ValidateWeights(List<SegmentWeight> weights, HashSet<string> segmentIds, string owner)
        {
            if (weights == null) throw new InvalidOperationException($"{owner} sem lista de segmentos.");
            if (weights.Count == 0) return;
            double sum = 0;
            foreach (var w in weights)
            {
                if (w == null || w.Weight < 0 || !segmentIds.Contains(w.SegmentId)) throw new InvalidOperationException($"{owner} com peso de segmento inválido.");
                sum += w.Weight;
            }
            if (sum <= 0) throw new InvalidOperationException($"{owner} com pesos de segmento somando zero.");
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

    /// <summary>Papel de funcionário: quanto rende em cada tipo de tarefa em relação ao desenvolvedor.</summary>
    [Serializable]
    public sealed class RoleDefinition
    {
        public EmployeeRole Role;
        /// <summary>Features, bugs e Notas Técnicas.</summary>
        public double DevelopmentRate;
        /// <summary>Chamados de clientes.</summary>
        public double SupportRate;
        /// <summary>Incidentes de infraestrutura e projetos internos.</summary>
        public double OperationsRate;
        public double SalaryFactor;
        public double CandidateWeight;

        public RoleDefinition() { }

        public RoleDefinition(EmployeeRole role, double development, double support, double operations, double salary, double candidateWeight)
        {
            Role = role;
            DevelopmentRate = development;
            SupportRate = support;
            OperationsRate = operations;
            SalaryFactor = salary;
            CandidateWeight = candidateWeight;
        }
    }

    /// <summary>Benefício oferecido a todos os contratados. O nome exibido vem da localização pelo <see cref="Id"/>.</summary>
    [Serializable]
    public sealed class BenefitDefinition
    {
        public string Id;
        public long MonthlyCostPerPersonCents;
        public double MoraleBonus;
        /// <summary>Multiplica o cansaço por minuto de trabalho (1 = sem efeito).</summary>
        public double EnergyDrainFactor = 1.0;

        public BenefitDefinition() { }

        public BenefitDefinition(string id, long monthlyCostPerPersonCents, double moraleBonus)
        {
            Id = id;
            MonthlyCostPerPersonCents = monthlyCostPerPersonCents;
            MoraleBonus = moraleBonus;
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
        /// <summary>Segmentos que a linha atrai; os mesmos contratam o módulo com mais frequência.</summary>
        public List<SegmentWeight> SegmentWeights = new List<SegmentWeight>();

        public ProductLineDefinition() { }

        public ProductLineDefinition(string id, int requiredOfficeTier, string requiresLineId, double effort,
            long launchCostCents, long addOnFeeCents, double leadBonusPerDay, params (string segmentId, double weight)[] segments)
        {
            Id = id;
            RequiredOfficeTier = requiredOfficeTier;
            RequiresLineId = requiresLineId;
            DevelopmentEffort = effort;
            LaunchCostCents = launchCostCents;
            AddOnFeeCents = addOnFeeCents;
            LeadBonusPerDay = leadBonusPerDay;
            SegmentWeights = SegmentWeight.List(segments);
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
        /// <summary>Canal de aquisição que o projeto abre (com <see cref="ChannelLeadsPerDay"/>); vazio = projeto só de operação.</summary>
        public string ChannelId = string.Empty;
        public double ChannelLeadsPerDay;

        public OperationProjectDefinition() { }

        public OperationProjectDefinition(string id, double effort, long costCents)
        {
            Id = id;
            DevelopmentEffort = effort;
            CostCents = costCents;
        }
    }

    /// <summary>Peso de um segmento numa mistura (canal, linha ou feira). Os pesos são relativos.</summary>
    [Serializable]
    public sealed class SegmentWeight
    {
        public string SegmentId;
        public double Weight;

        public static List<SegmentWeight> List((string segmentId, double weight)[] items)
        {
            var list = new List<SegmentWeight>();
            if (items != null)
                foreach (var (id, weight) in items) list.Add(new SegmentWeight { SegmentId = id, Weight = weight });
            return list;
        }
    }

    [Serializable]
    public sealed class ClientSegmentDefinition
    {
        public string Id;
        public double MarketWeight;
        /// <summary>Multiplica a mensalidade base.</summary>
        public double FeeFactor = 1.0;
        /// <summary>Multiplica a chance diária de chamado.</summary>
        public double TicketFactor = 1.0;
        /// <summary>Quantos clientes comuns este vale na indicação (escritório contábil indica a carteira dele).</summary>
        public double ReferralWeight = 1.0;
        /// <summary>Peso de cada plano, na ordem de <c>PricingPlans</c>: o que o cliente quer contratar.</summary>
        public List<double> PlanPreferences = new List<double>();
        /// <summary>Ramos usados para gerar a razão social.</summary>
        public List<string> NamePrefixes = new List<string>();

        public ClientSegmentDefinition() { }

        public ClientSegmentDefinition(string id, double marketWeight, double feeFactor, double ticketFactor)
        {
            Id = id;
            MarketWeight = marketWeight;
            FeeFactor = feeFactor;
            TicketFactor = ticketFactor;
        }
    }

    [Serializable]
    public sealed class PricingPlanDefinition
    {
        public string Id;
        public double FeeFactor = 1.0;
        public double TicketFactor = 1.0;
        /// <summary>Multiplica a queda de satisfação por chamado fora do SLA: quem paga mais cobra mais.</summary>
        public double SlaPenaltyFactor = 1.0;
        /// <summary>Reputação mínima para passar a oferecer o plano.</summary>
        public int RequiredReputation;
        /// <summary>O plano permite contratar módulos (linhas de produto)?</summary>
        public bool AllowsAddOns = true;
        public bool OfferedAtStart;

        public PricingPlanDefinition() { }

        public PricingPlanDefinition(string id, double feeFactor, double ticketFactor, double slaPenaltyFactor)
        {
            Id = id;
            FeeFactor = feeFactor;
            TicketFactor = ticketFactor;
            SlaPenaltyFactor = slaPenaltyFactor;
        }
    }

    [Serializable]
    public sealed class ChannelDefinition
    {
        public string Id;
        public List<SegmentWeight> SegmentWeights = new List<SegmentWeight>();

        public ChannelDefinition() { }

        public ChannelDefinition(string id, params (string segmentId, double weight)[] segments)
        {
            Id = id;
            SegmentWeights = SegmentWeight.List(segments);
        }
    }

    /// <summary>Feira anual do setor. O dia vai de 1 a 28 para existir em todo mês.</summary>
    [Serializable]
    public sealed class FairDefinition
    {
        public string Id;
        public int Month;
        public int Day;
        public long CostCents;
        /// <summary>Interessados por dia durante <see cref="LeadDays"/> dias a partir da feira.</summary>
        public double LeadsPerDay;
        public int LeadDays;
        /// <summary>Reputação ganha no dia da feira.</summary>
        public int ReputationGain;
        public List<SegmentWeight> SegmentWeights = new List<SegmentWeight>();

        public FairDefinition() { }

        public FairDefinition(string id, int month, int day, long costCents, double leadsPerDay, int leadDays, int reputationGain,
            params (string segmentId, double weight)[] segments)
        {
            Id = id;
            Month = month;
            Day = day;
            CostCents = costCents;
            LeadsPerDay = leadsPerDay;
            LeadDays = leadDays;
            ReputationGain = reputationGain;
            SegmentWeights = SegmentWeight.List(segments);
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

    /// <summary>Rodada de investimento: quanto entra, a fatia cedida, os requisitos e o crescimento cobrado por trimestre.</summary>
    [Serializable]
    public sealed class InvestorRoundDefinition
    {
        public string Id;
        public double Equity;
        public double RevenueMultiple;
        public long MinAmountCents;
        public long MaxAmountCents;
        public int RequiredClients;
        public long RequiredRevenueCents;
        public int RequiredReputation;
        public double QuarterlyGrowth;
    }

    public enum GoalMetric
    {
        ProductLaunched = 0,
        Clients = 1,
        MonthlyRevenueCents = 2,
        AverageSatisfaction = 3,
        AverageMorale = 4,
        NotesDeliveredOnTime = 5,
        ProductLines = 6,
        OperationProjects = 7,
    }

    /// <summary>Meta cumprida quando a métrica alcança o alvo. Uma vez cumprida, não se perde.</summary>
    [Serializable]
    public sealed class GoalDefinition
    {
        public string Id;
        public GoalMetric Metric;
        public double Target;

        public GoalDefinition() { }

        public GoalDefinition(string id, GoalMetric metric, double target)
        {
            Id = id;
            Metric = metric;
            Target = target;
        }
    }

    [Serializable]
    public sealed class StageDefinition
    {
        public string Id;
        public List<GoalDefinition> Goals = new List<GoalDefinition>();

        public StageDefinition() { }

        public StageDefinition(string id, params GoalDefinition[] goals)
        {
            Id = id;
            Goals = new List<GoalDefinition>(goals);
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
