using System;
using System.Collections.Generic;

namespace Game.Core.Kernel
{
    /// <summary>Marcador de evento de domínio: um fato que já aconteceu na simulação.</summary>
    public interface IDomainEvent
    {
        GameTime OccurredAt { get; }
    }

    /// <summary>
    /// Barramento de eventos de domínio. Os eventos publicados durante um tick ficam
    /// enfileirados e são entregues em <see cref="Flush"/>, ao fim do tick. Isso evita
    /// reentrância e dependência da ordem de assinatura.
    /// </summary>
    public sealed class EventBus
    {
        private readonly Dictionary<Type, List<Action<IDomainEvent>>> _handlers = new Dictionary<Type, List<Action<IDomainEvent>>>();
        private readonly List<Action<IDomainEvent>> _anyHandlers = new List<Action<IDomainEvent>>();
        private readonly Queue<IDomainEvent> _pending = new Queue<IDomainEvent>();
        private readonly ISimulationLogger _logger;

        /// <summary>Limite de segurança contra cascata infinita de eventos num único flush.</summary>
        public const int MaxEventsPerFlush = 10_000;

        public EventBus(ISimulationLogger logger) => _logger = logger ?? NullSimulationLogger.Instance;

        public IDisposable Subscribe<T>(Action<T> handler) where T : IDomainEvent
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            Action<IDomainEvent> wrapper = e => handler((T)e);
            if (!_handlers.TryGetValue(typeof(T), out var list))
            {
                list = new List<Action<IDomainEvent>>();
                _handlers.Add(typeof(T), list);
            }
            list.Add(wrapper);
            return new Subscription(() => list.Remove(wrapper));
        }

        /// <summary>Recebe todo evento entregue (log, telemetria, testes).</summary>
        public IDisposable SubscribeAll(Action<IDomainEvent> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            _anyHandlers.Add(handler);
            return new Subscription(() => _anyHandlers.Remove(handler));
        }

        public void Publish(IDomainEvent domainEvent)
        {
            if (domainEvent == null) throw new ArgumentNullException(nameof(domainEvent));
            _pending.Enqueue(domainEvent);
        }

        public void Flush()
        {
            int delivered = 0;
            while (_pending.Count > 0)
            {
                if (++delivered > MaxEventsPerFlush)
                {
                    _pending.Clear();
                    throw new InvalidOperationException($"Mais de {MaxEventsPerFlush} eventos num único flush: provável cascata infinita.");
                }

                var e = _pending.Dequeue();
                if (_handlers.TryGetValue(e.GetType(), out var list))
                {
                    // Cópia: um handler pode cancelar a própria assinatura.
                    foreach (var h in list.ToArray()) Invoke(h, e);
                }
                foreach (var h in _anyHandlers.ToArray()) Invoke(h, e);
            }
        }

        private void Invoke(Action<IDomainEvent> handler, IDomainEvent e)
        {
            try
            {
                handler(e);
            }
            catch (Exception ex)
            {
                // Um assinante com defeito (ex.: UI) não pode derrubar a simulação.
                _logger.Error($"Falha em handler de {e.GetType().Name}: {ex}");
            }
        }

        private sealed class Subscription : IDisposable
        {
            private Action _dispose;
            public Subscription(Action dispose) => _dispose = dispose;
            public void Dispose()
            {
                _dispose?.Invoke();
                _dispose = null;
            }
        }
    }
}
