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

        public int AllocateId() => NextId++;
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
    }

    public enum TaskKind
    {
        Feature = 0,
        Bug = 1,
        Regulatory = 2,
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
    }

    [Serializable]
    public sealed class ClientState
    {
        public int Id;
        public string Name = string.Empty;
        public long MonthlyFeeCents;
        public long SignedAtMinutes;
    }
}
