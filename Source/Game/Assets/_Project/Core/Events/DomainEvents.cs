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

        public MonthClosed(GameTime at, int year, int month, Money revenue, Money expenses, Money cashAfter)
        {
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
