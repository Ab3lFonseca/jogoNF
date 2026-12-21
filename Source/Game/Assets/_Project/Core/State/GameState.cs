using System;
using System.Collections.Generic;

namespace Game.Core.State
{
    /// <summary>
    /// Estado completo e serializável da simulação. É a única coisa que vai para o save:
    /// o mundo 3D é reconstruído a partir dele. Só tipos simples (long, double, string,
    /// listas): dinheiro em centavos e tempo em minutos.
    /// </summary>
    [Serializable]
    public sealed class GameState
    {
        public string CompanyName = string.Empty;
        public long NowMinutes;
        public ulong RngState;
        public int NextId = 1;

        public long CashCents;
        /// <summary>Reputação de mercado, 0 a 100.</summary>
        public int Reputation;
        public int ConsecutiveNegativeMonths;
        public bool IsBankrupt;

        public ProductState Product = new ProductState();
        public List<EmployeeState> Employees = new List<EmployeeState>();
        public List<TaskState> Tasks = new List<TaskState>();
        public List<ClientState> Clients = new List<ClientState>();

        /// <summary>Notas Técnicas publicadas pelo fisco (esquema v2).</summary>
        public List<TechnicalNoteState> TechnicalNotes = new List<TechnicalNoteState>();
        /// <summary>Quando a próxima Nota Técnica será publicada. 0 = ainda não agendada (esquema v2).</summary>
        public long NextTechnicalNoteAtMinutes;
        /// <summary>Clientes perdidos desde o início da campanha (esquema v2).</summary>
        public int ChurnedClientsTotal;

        /// <summary>Índice em <c>SimulationConfig.OfficeTiers</c>: 0 = garagem (esquema v3).</summary>
        public int OfficeTier;
        /// <summary>Candidatos disponíveis para contratação nesta semana (esquema v3).</summary>
        public List<CandidateState> Candidates = new List<CandidateState>();

        /// <summary>Índice em <c>SimulationConfig.InfraLevels</c>: 0 = VPS (esquema v4).</summary>
        public int InfraLevel;

        /// <summary>Onde o fundador põe o tempo dele (esquema v5).</summary>
        public FounderFocus FounderFocus = FounderFocus.Development;
        /// <summary>Máximo de clientes novos por mês; 0 = sem limite (esquema v5).</summary>
        public int MonthlySignupLimit;
        public int SignupsThisMonth;
        /// <summary>Interessados aguardando vaga por causa do limite de vendas, do mais antigo ao mais novo (esquema v7).</summary>
        public List<WaitingLeadState> Waitlist = new List<WaitingLeadState>();
        /// <summary>Desistências ainda não convertidas em perda de reputação (esquema v5).</summary>
        public int WaitlistLostAccumulator;

        /// <summary>Saldo devedor do empréstimo; 0 = sem empréstimo (esquema v5).</summary>
        public long LoanBalanceCents;
        public long LoanInstallmentCents;
        public int LoanInstallmentsLeft;

        /// <summary>Projetos internos de operação concluídos, na ordem de conclusão (esquema v6).</summary>
        public List<string> CompletedProjects = new List<string>();
        /// <summary>Retorno estimado dos projetos: mês corrente, último mês fechado e acumulado (esquema v6).</summary>
        public OperationsReport Operations = new OperationsReport();

        /// <summary>Planos oferecidos a clientes novos (esquema v7). Quem já é cliente mantém o seu.</summary>
        public List<string> OfferedPlans = new List<string>();
        /// <summary>Índice em <c>SimulationConfig.AdMonthlyBudgetsCents</c>: 0 = sem anúncios (esquema v7).</summary>
        public int AdBudgetLevel;
        public bool AccountantPartnership;
        /// <summary>Anúncios e parceria já usados e ainda não pagos; saem do caixa no fechamento (esquema v7).</summary>
        public long MarketingAccruedCents;
        /// <summary>Feiras pagas: futuras ou ainda rendendo interessados (esquema v7).</summary>
        public List<FairRegistrationState> FairRegistrations = new List<FairRegistrationState>();
        /// <summary>Resultado por canal; um canal só entra quando tem algum número (esquema v7).</summary>
        public List<ChannelStatsState> ChannelStats = new List<ChannelStatsState>();

        /// <summary>Benefícios ligados para todos os contratados (esquema v8).</summary>
        public List<string> Benefits = new List<string>();
        /// <summary>Benefícios já usados e ainda não pagos; saem do caixa no fechamento (esquema v8).</summary>
        public long BenefitsAccruedCents;

        /// <summary>Investidor, metas trimestrais e pressão (esquema v9). Participação 0 = sem investidor.</summary>
        public InvestorState Investor = new InvestorState();
        /// <summary>O investidor tirou o fundador do comando: fim de jogo (esquema v9).</summary>
        public bool IsFounderOusted;
        /// <summary>Metas por fase já cumpridas, na ordem (esquema v9).</summary>
        public List<string> CompletedGoals = new List<string>();

        public int AllocateId() => NextId++;
    }

    [Serializable]
    public sealed class InvestorState
    {
        /// <summary>Rodadas aceitas na partida; continuam aqui depois da recompra, porque não se repetem.</summary>
        public List<string> RoundsTaken = new List<string>();
        /// <summary>Participação do investidor, 0 a 1.</summary>
        public double Equity;
        public long InvestedCents;
        /// <summary>Lucro já distribuído ao investidor.</summary>
        public long DistributedCents;
        /// <summary>Trimestres seguidos com a meta descumprida.</summary>
        public int Pressure;
        /// <summary>Plano de cortes neste trimestre: sem contratar nem anunciar; a meta vira não ter prejuízo.</summary>
        public bool Austerity;
        /// <summary>Prazo para escolher a resposta à exigência; 0 = nada pendente.</summary>
        public long ResponseUntilMinutes;
        public long BaselineRevenueCents;
        public long GoalRevenueCents;
        public long GoalEndsAtMinutes;
        public int GoalsMet;
        public int GoalsMissed;
    }

    /// <summary>
    /// Retorno realizado dos projetos de operação. Os valores são esperados (diferença de probabilidade
    /// por sorteio), não contagem de eventos que deixaram de acontecer, que não é observável.
    /// </summary>
    [Serializable]
    public sealed class OperationsReport
    {
        public OperationsCounters ThisMonth = new OperationsCounters();
        public OperationsCounters LastMonth = new OperationsCounters();
        public OperationsCounters Total = new OperationsCounters();
    }

    [Serializable]
    public sealed class OperationsCounters
    {
        public double TicketsAvoided;
        public double BugsAvoided;
        public double IncidentsAvoided;
        /// <summary>Pontos de trabalho poupados: chamados, bugs e incidentes evitados e entregas mais rápidas.</summary>
        public double PointsSaved;
        public int NoteDaysGained;
    }

    /// <summary>Interessado na fila de espera. O plano foi aceito na chegada e é honrado mesmo se sair de linha.</summary>
    [Serializable]
    public sealed class WaitingLeadState
    {
        public string ChannelId = ClientDefaults.ChannelId;
        public string SegmentId = ClientDefaults.SegmentId;
        public string PlanId = ClientDefaults.PlanId;
    }

    [Serializable]
    public sealed class FairRegistrationState
    {
        public string FairId = string.Empty;
        public long StartsAtMinutes;
        /// <summary>Fim do período em que os contatos da feira rendem interessados.</summary>
        public long EndsAtMinutes;
    }

    /// <summary>Números de um canal: gasto, clientes trazidos e mensalidades que eles já pagaram.</summary>
    [Serializable]
    public sealed class ChannelStatsState
    {
        public string ChannelId = string.Empty;
        public int ClientsThisMonth;
        public int ClientsLastMonth;
        public int ClientsTotal;
        public long SpentThisMonthCents;
        public long SpentLastMonthCents;
        public long SpentTotalCents;
        public long RevenueTotalCents;
    }

    public enum FounderFocus
    {
        /// <summary>Trabalha no backlog como qualquer pessoa da equipe.</summary>
        Development = 0,
        /// <summary>Pega chamados primeiro e rende mais neles.</summary>
        Support = 1,
        /// <summary>Não pega tarefas; traz clientes.</summary>
        Sales = 2,
    }

    public enum TechnicalNoteStatus
    {
        /// <summary>Publicada, antes da vigência, ainda não entregue.</summary>
        Pending = 0,
        /// <summary>Entregue antes da vigência.</summary>
        Delivered = 1,
        /// <summary>Vigência passou sem entrega: clientes têm rejeições.</summary>
        Overdue = 2,
        /// <summary>Entregue depois da vigência.</summary>
        DeliveredLate = 3,
    }

    [Serializable]
    public sealed class TechnicalNoteState
    {
        public int Id;
        /// <summary>Código no formato oficial, ex.: "NT 2027.001".</summary>
        public string Code = string.Empty;
        /// <summary>Chave de localização do tipo de mudança.</summary>
        public string TemplateId = string.Empty;
        public long PublishedAtMinutes;
        public long EffectiveAtMinutes;
        public int TaskId;
        public TechnicalNoteStatus Status;
        /// <summary>0 = ainda não entregue.</summary>
        public long DeliveredAtMinutes;
    }

    [Serializable]
    public sealed class ProductState
    {
        public string Name = string.Empty;
        public int Version;
        public bool IsMarketReady;
        public List<string> Features = new List<string>();
    }

    [Serializable]
    public sealed class EmployeeState
    {
        public int Id;
        public string Name = string.Empty;
        public bool IsFounder;
        /// <summary>Habilidade de desenvolvimento, 0 a 100.</summary>
        public int Skill;
        /// <summary>Energia, 0 a 100. Cai trabalhando e recupera fora do expediente.</summary>
        public double Energy = 100;
        public long MonthlySalaryCents;
        /// <summary>0 = sem tarefa.</summary>
        public int CurrentTaskId;
        /// <summary>Contratação; a produtividade sobe durante o período de integração (esquema v3).</summary>
        public long HiredAtMinutes;
        /// <summary>Último treinamento; <see cref="NeverTrained"/> = nunca (esquema v4).</summary>
        public long LastTrainedAtMinutes = NeverTrained;
        /// <summary>Estagiário: meio período, sem encargos, contrato com prazo (esquema v5).</summary>
        public bool IsIntern;
        /// <summary>Fim do contrato de estágio; 0 = sem prazo (esquema v5).</summary>
        public long ContractEndsAtMinutes;
        /// <summary>Papel na equipe (esquema v8). Ignorado no fundador, que segue o foco.</summary>
        public EmployeeRole Role;
        /// <summary>Última troca de papel: a integração recomeça a partir dela (esquema v8).</summary>
        public long RoleSinceMinutes;
        /// <summary>Moral, 0 a 100 (esquema v8). Ignorada no fundador.</summary>
        public double Morale = DefaultMorale;

        /// <summary>Moral de quem já estava na equipe antes da v8.</summary>
        public const double DefaultMorale = 60;
        public const long NeverTrained = -1;
    }

    [Serializable]
    public sealed class CandidateState
    {
        public int Id;
        public string Name = string.Empty;
        public int Skill;
        /// <summary>Salário pedido (bruto, sem encargos).</summary>
        public long MonthlySalaryCents;
        public long ExpiresAtMinutes;
        /// <summary>Candidato a estágio (esquema v5).</summary>
        public bool IsIntern;
        /// <summary>Papel para o qual a pessoa se candidata (esquema v8).</summary>
        public EmployeeRole Role;
    }

    public enum EmployeeRole
    {
        /// <summary>Pega qualquer tarefa, pela prioridade do backlog.</summary>
        Developer = 0,
        /// <summary>Atende chamados bem mais rápido; sem chamados, ajuda em bugs.</summary>
        Support = 1,
        /// <summary>Não pega tarefas; traz clientes por um canal próprio.</summary>
        Sales = 2,
        /// <summary>Rápido em incidentes e projetos internos; faz a infraestrutura aguentar mais clientes.</summary>
        DevOps = 3,
    }

    public enum TaskKind
    {
        Feature = 0,
        Bug = 1,
        Regulatory = 2,
        /// <summary>Chamado de suporte de um cliente específico (esquema v3).</summary>
        Support = 3,
    }

    public enum TaskStatus
    {
        Open = 0,
        InProgress = 1,
        Done = 2,
    }

    [Serializable]
    public sealed class TaskState
    {
        public int Id;
        /// <summary>Chave da definição de dados que originou a tarefa (estável entre versões).</summary>
        public string DefinitionId = string.Empty;
        public TaskKind Kind;
        public TaskStatus Status;
        public double EffortPoints;
        public double Progress;
        /// <summary>0 = ninguém.</summary>
        public int AssigneeId;
        public string UnlocksFeature = string.Empty;
        public bool MakesProductMarketReady;
        /// <summary>Maior = pega primeiro. Padrão por tipo: fiscal 3, bug 2, feature 1 (esquema v2).</summary>
        public int Priority = 1;
        /// <summary>Pedido de cliente: a entrega aumenta a satisfação da carteira (esquema v2).</summary>
        public bool IsClientRequest;
        public long CreatedAtMinutes;
        /// <summary>0 = ainda não concluída (esquema v3).</summary>
        public long CompletedAtMinutes;
        /// <summary>Cliente que abriu o chamado; 0 = não é de um cliente específico (esquema v3).</summary>
        public int ClientId;
        /// <summary>Terceirizada: um freelancer entrega neste instante; 0 = feita pela equipe (esquema v5).</summary>
        public long OutsourcedUntilMinutes;

        public static int DefaultPriority(TaskKind kind)
        {
            switch (kind)
            {
                case TaskKind.Regulatory: return 3;
                case TaskKind.Bug: return 2;
                case TaskKind.Support: return 2;
                default: return 1;
            }
        }
    }

    [Serializable]
    public sealed class ClientState
    {
        public int Id;
        public string Name = string.Empty;
        public long MonthlyFeeCents;
        public long SignedAtMinutes;
        /// <summary>Satisfação, 0 a 100. Abaixo do limiar de churn, há risco de cancelamento no fechamento do mês (esquema v2).</summary>
        public double Satisfaction = ClientDefaults.InitialSatisfaction;
        /// <summary>Linhas de produto contratadas além da NF-e; cada uma já está somada à mensalidade (esquema v4).</summary>
        public List<string> AddOns = new List<string>();
        /// <summary>Segmento, plano e canal de origem (esquema v7).</summary>
        public string SegmentId = ClientDefaults.SegmentId;
        public string PlanId = ClientDefaults.PlanId;
        public string ChannelId = ClientDefaults.ChannelId;
    }

    public static class ClientDefaults
    {
        public const double InitialSatisfaction = 70.0;
        // Clientes anteriores ao esquema v7: comércio, plano intermediário (uso neutro do suporte), sem canal conhecido.
        public const string SegmentId = "seg.varejo";
        public const string PlanId = "plano.pro";
        public const string ChannelId = "canal.organico";
    }
}
