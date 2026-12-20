using System;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>Criação de tarefas no backlog, com a prioridade padrão do tipo e o evento de criação.</summary>
    public static class Backlog
    {
        public static TaskState Add(GameState state, EventBus bus, GameTime now, string definitionId, TaskKind kind,
            double effortPoints, string unlocksFeature = null, bool isClientRequest = false)
        {
            if (state == null) throw new ArgumentNullException(nameof(state));
            if (bus == null) throw new ArgumentNullException(nameof(bus));
            if (string.IsNullOrWhiteSpace(definitionId)) throw new ArgumentException("DefinitionId obrigatório.", nameof(definitionId));
            if (effortPoints <= 0) throw new ArgumentOutOfRangeException(nameof(effortPoints));

            var task = new TaskState
            {
                Id = state.AllocateId(),
                DefinitionId = definitionId,
                Kind = kind,
                Status = TaskStatus.Open,
                EffortPoints = effortPoints,
                UnlocksFeature = unlocksFeature ?? string.Empty,
                Priority = TaskState.DefaultPriority(kind),
                IsClientRequest = isClientRequest,
                CreatedAtMinutes = now.TotalMinutes,
            };
            state.Tasks.Add(task);
            bus.Publish(new TaskCreated(now, task.Id, definitionId, kind));
            return task;
        }

        public static int CountOpen(GameState state, TaskKind kind)
        {
            int n = 0;
            foreach (var t in state.Tasks)
                if (t.Kind == kind && t.Status != TaskStatus.Done) n++;
            return n;
        }

        public static TaskState Find(GameState state, int id)
        {
            foreach (var t in state.Tasks)
                if (t.Id == id) return t;
            return null;
        }
    }
}
