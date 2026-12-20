using Game.Core.Kernel;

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

        public ClientSigned(GameTime at, int clientId, Money monthlyFee)
        {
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
}
