using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Events
{
    public sealed class TaskCompleted : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int TaskId { get; }
        public string DefinitionId { get; }
        public int CompletedById { get; }

        public TaskCompleted(GameTime at, int taskId, string definitionId, int completedById)
        {
            OccurredAt = at;
            TaskId = taskId;
            DefinitionId = definitionId;
            CompletedById = completedById;
        }
    }

    public sealed class FeatureReleased : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string FeatureId { get; }
        public int ProductVersion { get; }

        public FeatureReleased(GameTime at, string featureId, int productVersion)
        {
            OccurredAt = at;
            FeatureId = featureId;
            ProductVersion = productVersion;
        }
    }

    public sealed class ProductBecameMarketReady : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public ProductBecameMarketReady(GameTime at) => OccurredAt = at;
    }

    public sealed class ClientSigned : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int ClientId { get; }
        public Money MonthlyFee { get; }
        public string SegmentId { get; }
        public string PlanId { get; }
        public string ChannelId { get; }

        public ClientSigned(GameTime at, int clientId, Money monthlyFee, string segmentId, string planId, string channelId)
        {
            SegmentId = segmentId;
            PlanId = planId;
            ChannelId = channelId;
            OccurredAt = at;
            ClientId = clientId;
            MonthlyFee = monthlyFee;
        }
    }

    public sealed class MonthClosed : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int Year { get; }
        public int Month { get; }
        public Money Revenue { get; }
        public Money Expenses { get; }
        public Money CashAfter { get; }
        /// <summary>Parte de <see cref="Expenses"/> que é imposto sobre a receita.</summary>
        public Money Taxes { get; }

        public MonthClosed(GameTime at, int year, int month, Money revenue, Money expenses, Money cashAfter, Money taxes = default)
        {
            Taxes = taxes;
            OccurredAt = at;
            Year = year;
            Month = month;
            Revenue = revenue;
            Expenses = expenses;
            CashAfter = cashAfter;
        }
    }

    public sealed class TaskCreated : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int TaskId { get; }
        public string DefinitionId { get; }
        public State.TaskKind Kind { get; }

        public TaskCreated(GameTime at, int taskId, string definitionId, State.TaskKind kind)
        {
            OccurredAt = at;
            TaskId = taskId;
            DefinitionId = definitionId;
            Kind = kind;
        }
    }

    public sealed class TechnicalNotePublished : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int NoteId { get; }
        public string Code { get; }
        public GameTime EffectiveAt { get; }

        public TechnicalNotePublished(GameTime at, int noteId, string code, GameTime effectiveAt)
        {
            OccurredAt = at;
            NoteId = noteId;
            Code = code;
            EffectiveAt = effectiveAt;
        }
    }

    public sealed class TechnicalNoteDelivered : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int NoteId { get; }
        public string Code { get; }
        public bool Early { get; }
        public bool Late { get; }

        public TechnicalNoteDelivered(GameTime at, int noteId, string code, bool early, bool late)
        {
            OccurredAt = at;
            NoteId = noteId;
            Code = code;
            Early = early;
            Late = late;
        }
    }

    /// <summary>A vigência chegou sem a entrega: os clientes começam a ter rejeições.</summary>
    public sealed class TechnicalNoteMissed : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int NoteId { get; }
        public string Code { get; }

        public TechnicalNoteMissed(GameTime at, int noteId, string code)
        {
            OccurredAt = at;
            NoteId = noteId;
            Code = code;
        }
    }

    public sealed class ClientChurned : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int ClientId { get; }
        public string ClientName { get; }
        public double Satisfaction { get; }

        public ClientChurned(GameTime at, int clientId, string clientName, double satisfaction)
        {
            OccurredAt = at;
            ClientId = clientId;
            ClientName = clientName;
            Satisfaction = satisfaction;
        }
    }

    public sealed class EmployeeHired : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int EmployeeId { get; }
        public string Name { get; }
        public int Skill { get; }
        public Money MonthlySalary { get; }

        public EmployeeHired(GameTime at, int employeeId, string name, int skill, Money monthlySalary)
        {
            OccurredAt = at;
            EmployeeId = employeeId;
            Name = name;
            Skill = skill;
            MonthlySalary = monthlySalary;
        }
    }

    public sealed class EmployeeFired : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int EmployeeId { get; }
        public string Name { get; }
        public Money Severance { get; }

        public EmployeeFired(GameTime at, int employeeId, string name, Money severance)
        {
            OccurredAt = at;
            EmployeeId = employeeId;
            Name = name;
            Severance = severance;
        }
    }

    /// <summary>A moral de um contratado caiu abaixo do limite: ele pode pedir demissão.</summary>
    public sealed class EmployeeAtRisk : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int EmployeeId { get; }
        public string Name { get; }
        public double Morale { get; }

        public EmployeeAtRisk(GameTime at, int employeeId, string name, double morale)
        {
            OccurredAt = at;
            EmployeeId = employeeId;
            Name = name;
            Morale = morale;
        }
    }

    /// <summary>Um contratado pediu demissão (sem rescisão a pagar).</summary>
    public sealed class EmployeeResigned : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int EmployeeId { get; }
        public string Name { get; }
        public double Morale { get; }

        public EmployeeResigned(GameTime at, int employeeId, string name, double morale)
        {
            OccurredAt = at;
            EmployeeId = employeeId;
            Name = name;
            Morale = morale;
        }
    }

    /// <summary>O clima da equipe mudou a reputação na virada do mês.</summary>
    public sealed class TeamClimateChangedReputation : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int Change { get; }

        public TeamClimateChangedReputation(GameTime at, int change)
        {
            OccurredAt = at;
            Change = change;
        }
    }

    /// <summary>Um contratado trocou de papel e recomeçou a integração.</summary>
    public sealed class EmployeeRoleChanged : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int EmployeeId { get; }
        public string Name { get; }
        public EmployeeRole Role { get; }

        public EmployeeRoleChanged(GameTime at, int employeeId, string name, EmployeeRole role)
        {
            OccurredAt = at;
            EmployeeId = employeeId;
            Name = name;
            Role = role;
        }
    }

    /// <summary>O salário de um contratado subiu até o de mercado.</summary>
    public sealed class SalaryAdjusted : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int EmployeeId { get; }
        public string Name { get; }
        public Money NewSalary { get; }

        public SalaryAdjusted(GameTime at, int employeeId, string name, Money newSalary)
        {
            OccurredAt = at;
            EmployeeId = employeeId;
            Name = name;
            NewSalary = newSalary;
        }
    }

    /// <summary>Um benefício foi ligado ou cortado para todos os contratados.</summary>
    public sealed class BenefitChanged : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string BenefitId { get; }
        public bool Enabled { get; }

        public BenefitChanged(GameTime at, string benefitId, bool enabled)
        {
            OccurredAt = at;
            BenefitId = benefitId;
            Enabled = enabled;
        }
    }

    public sealed class OfficeUpgraded : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int Tier { get; }
        public string TierId { get; }
        public Money Cost { get; }

        public OfficeUpgraded(GameTime at, int tier, string tierId, Money cost)
        {
            OccurredAt = at;
            Tier = tier;
            TierId = tierId;
            Cost = cost;
        }
    }

    /// <summary>Desenvolvimento de uma linha de produto começou (custo pago, tarefa no backlog).</summary>
    public sealed class ProductLineStarted : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string LineId { get; }
        public int TaskId { get; }
        public Money Cost { get; }

        public ProductLineStarted(GameTime at, string lineId, int taskId, Money cost)
        {
            OccurredAt = at;
            LineId = lineId;
            TaskId = taskId;
            Cost = cost;
        }
    }

    /// <summary>Inscrição paga numa feira; <see cref="StartsAt"/> é o dia dela.</summary>
    public sealed class FairRegistered : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string FairId { get; }
        public GameTime StartsAt { get; }
        public Money Cost { get; }

        public FairRegistered(GameTime at, string fairId, GameTime startsAt, Money cost)
        {
            OccurredAt = at;
            FairId = fairId;
            StartsAt = startsAt;
            Cost = cost;
        }
    }

    public sealed class FairOpened : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string FairId { get; }
        public int ReputationGain { get; }
        public GameTime LeadsUntil { get; }

        public FairOpened(GameTime at, string fairId, int reputationGain, GameTime leadsUntil)
        {
            OccurredAt = at;
            FairId = fairId;
            ReputationGain = reputationGain;
            LeadsUntil = leadsUntil;
        }
    }

    /// <summary>Os contatos da feira acabaram.</summary>
    public sealed class FairEnded : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string FairId { get; }

        public FairEnded(GameTime at, string fairId)
        {
            OccurredAt = at;
            FairId = fairId;
        }
    }

    public sealed class EmployeeTrained : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int EmployeeId { get; }
        public string Name { get; }
        public int NewSkill { get; }

        public EmployeeTrained(GameTime at, int employeeId, string name, int newSkill)
        {
            OccurredAt = at;
            EmployeeId = employeeId;
            Name = name;
            NewSkill = newSkill;
        }
    }

    public sealed class InfraUpgraded : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int Level { get; }
        public string LevelId { get; }
        public Money Cost { get; }

        public InfraUpgraded(GameTime at, int level, string levelId, Money cost)
        {
            OccurredAt = at;
            Level = level;
            LevelId = levelId;
            Cost = cost;
        }
    }

    /// <summary>Infraestrutura sobrecarregada caiu: a carteira toda sente e um incidente entra no backlog.</summary>
    public sealed class InfraIncident : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int TaskId { get; }
        public int Clients { get; }
        public int Capacity { get; }

        public InfraIncident(GameTime at, int taskId, int clients, int capacity)
        {
            OccurredAt = at;
            TaskId = taskId;
            Clients = clients;
            Capacity = capacity;
        }
    }

    public sealed class FounderFocusChanged : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public FounderFocus Focus { get; }

        public FounderFocusChanged(GameTime at, FounderFocus focus)
        {
            OccurredAt = at;
            Focus = focus;
        }
    }

    /// <summary>Virada de mês com lista de espera: parte desistiu e, a cada N desistências, a reputação cai.</summary>
    public sealed class WaitlistGaveUp : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int Count { get; }
        public int ReputationLost { get; }

        public WaitlistGaveUp(GameTime at, int count, int reputationLost)
        {
            OccurredAt = at;
            Count = count;
            ReputationLost = reputationLost;
        }
    }

    public sealed class InternContractEnded : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int EmployeeId { get; }
        public string Name { get; }

        public InternContractEnded(GameTime at, int employeeId, string name)
        {
            OccurredAt = at;
            EmployeeId = employeeId;
            Name = name;
        }
    }

    public sealed class TaskOutsourced : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int TaskId { get; }
        public string DefinitionId { get; }
        public Money Cost { get; }
        public GameTime DeliveryAt { get; }

        public TaskOutsourced(GameTime at, int taskId, string definitionId, Money cost, GameTime deliveryAt)
        {
            OccurredAt = at;
            TaskId = taskId;
            DefinitionId = definitionId;
            Cost = cost;
            DeliveryAt = deliveryAt;
        }
    }

    public sealed class LoanTaken : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public Money Amount { get; }
        public Money Installment { get; }
        public int Installments { get; }

        public LoanTaken(GameTime at, Money amount, Money installment, int installments)
        {
            OccurredAt = at;
            Amount = amount;
            Installment = installment;
            Installments = installments;
        }
    }

    public sealed class LoanPaidOff : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        /// <summary>Quitação antecipada (paga o saldo de uma vez) ou última parcela.</summary>
        public bool Early { get; }

        public LoanPaidOff(GameTime at, bool early)
        {
            OccurredAt = at;
            Early = early;
        }
    }

    public sealed class CandidatesRefreshed : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public int Count { get; }

        public CandidatesRefreshed(GameTime at, int count)
        {
            OccurredAt = at;
            Count = count;
        }
    }

    /// <summary>Rodada de investimento aceita.</summary>
    public sealed class InvestmentAccepted : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string RoundId { get; }
        public Money Amount { get; }
        public double Equity { get; }

        public InvestmentAccepted(GameTime at, string roundId, Money amount, double equity)
        {
            OccurredAt = at;
            RoundId = roundId;
            Amount = amount;
            Equity = equity;
        }
    }

    /// <summary>Meta trimestral avaliada. Pressure = falhas seguidas depois da avaliação.</summary>
    public sealed class InvestorQuarterClosed : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public bool Met { get; }
        public int Pressure { get; }
        /// <summary>Receita recorrente no início do trimestre, no fim dele e a que era cobrada.</summary>
        public Money Baseline { get; }
        public Money Revenue { get; }
        public Money Goal { get; }

        public InvestorQuarterClosed(GameTime at, bool met, int pressure, Money baseline, Money revenue, Money goal)
        {
            OccurredAt = at;
            Baseline = baseline;
            Revenue = revenue;
            Goal = goal;
            Met = met;
            Pressure = pressure;
        }
    }

    /// <summary>O jogador respondeu à exigência: plano de cortes ou meta cheia.</summary>
    public sealed class InvestorResponseChosen : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public bool Austerity { get; }

        public InvestorResponseChosen(GameTime at, bool austerity)
        {
            OccurredAt = at;
            Austerity = austerity;
        }
    }

    /// <summary>O fundador recomprou toda a participação.</summary>
    public sealed class InvestorBoughtOut : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public Money Price { get; }

        public InvestorBoughtOut(GameTime at, Money price)
        {
            OccurredAt = at;
            Price = price;
        }
    }

    /// <summary>O investidor tirou o fundador do comando: fim de jogo.</summary>
    public sealed class FounderOusted : IDomainEvent
    {
        public GameTime OccurredAt { get; }

        public FounderOusted(GameTime at)
        {
            OccurredAt = at;
        }
    }

    /// <summary>Meta de fase cumprida.</summary>
    public sealed class CompanyGoalCompleted : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string GoalId { get; }
        public int Reputation { get; }

        public CompanyGoalCompleted(GameTime at, string goalId, int reputation)
        {
            OccurredAt = at;
            GoalId = goalId;
            Reputation = reputation;
        }
    }

    /// <summary>Todas as metas de uma fase cumpridas.</summary>
    public sealed class CompanyStageCompleted : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string StageId { get; }
        public int Reputation { get; }

        public CompanyStageCompleted(GameTime at, string stageId, int reputation)
        {
            OccurredAt = at;
            StageId = stageId;
            Reputation = reputation;
        }
    }

    public sealed class BankruptcyDeclared : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public Money Cash { get; }

        public BankruptcyDeclared(GameTime at, Money cash)
        {
            OccurredAt = at;
            Cash = cash;
        }
    }

    public sealed class OperationProjectStarted : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string ProjectId { get; }
        public int TaskId { get; }
        public Money Cost { get; }

        public OperationProjectStarted(GameTime at, string projectId, int taskId, Money cost)
        {
            OccurredAt = at;
            ProjectId = projectId;
            TaskId = taskId;
            Cost = cost;
        }
    }

    public sealed class OperationProjectCompleted : IDomainEvent
    {
        public GameTime OccurredAt { get; }
        public string ProjectId { get; }

        public OperationProjectCompleted(GameTime at, string projectId)
        {
            OccurredAt = at;
            ProjectId = projectId;
        }
    }
}