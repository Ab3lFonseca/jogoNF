using System;
using Game.Core.Config;
using Game.Core.Events;
using Game.Core.Kernel;
using Game.Core.State;

namespace Game.Core.Systems
{
    /// <summary>
    /// Mecânica central (GDD §5): o fisco publica Notas Técnicas com data de vigência. Cada uma vira
    /// uma tarefa fiscal obrigatória. Entrega antecipada rende reputação. Se a vigência chegar sem
    /// entrega, a nota fica vencida: rejeições derrubam a satisfação dos clientes (ver
    /// <see cref="CustomerSuccessSystem"/>) e a reputação cai na vigência e a cada semana de atraso.
    /// </summary>
    public sealed class RegulatorySystem : ISimulationSystem
    {
        private readonly GameState _state;
        private readonly SimulationConfig _config;
        private readonly EventBus _bus;
        private readonly DeterministicRandom _rng;
        private readonly ISimulationLogger _logger;

        public RegulatorySystem(GameState state, SimulationConfig config, EventBus bus, DeterministicRandom rng, ISimulationLogger logger)
        {
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _bus = bus ?? throw new ArgumentNullException(nameof(bus));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _logger = logger ?? NullSimulationLogger.Instance;
        }

        /// <summary>Há Nota Técnica vencida e não entregue: os clientes estão tendo rejeições.</summary>
        public static bool IsNonCompliant(GameState state)
        {
            foreach (var n in state.TechnicalNotes)
                if (n.Status == TechnicalNoteStatus.Overdue) return true;
            return false;
        }

        public void Tick(in TickContext context)
        {
            var now = context.Now;
            CheckDeliveries(now);

            if (!context.Now.IsStartOfDay) return;
            CheckEffectiveDates(now);
            PenalizeOverdueWeeks(now);
            ScheduleOrPublish(now);
        }

        private void CheckDeliveries(GameTime now)
        {
            foreach (var note in _state.TechnicalNotes)
            {
                if (note.Status != TechnicalNoteStatus.Pending && note.Status != TechnicalNoteStatus.Overdue) continue;
                var task = Backlog.Find(_state, note.TaskId);
                if (task == null || task.Status != TaskStatus.Done) continue;

                bool late = note.Status == TechnicalNoteStatus.Overdue;
                bool early = !late && note.EffectiveAtMinutes - now.TotalMinutes >= (long)_config.TechnicalNoteEarlyDays * GameTime.MinutesPerDay;
                note.Status = late ? TechnicalNoteStatus.DeliveredLate : TechnicalNoteStatus.Delivered;
                note.DeliveredAtMinutes = now.TotalMinutes;
                if (!late) AddReputation(early ? _config.ReputationBonusEarlyDelivery : _config.ReputationBonusOnTimeDelivery);

                _bus.Publish(new TechnicalNoteDelivered(now, note.Id, note.Code, early, late));
                _logger.Info($"[Fiscal] {note.Code} entregue {(late ? "com atraso" : early ? "antecipadamente" : "no prazo")} em {now}.");
            }
        }

        private void CheckEffectiveDates(GameTime now)
        {
            foreach (var note in _state.TechnicalNotes)
            {
                if (note.Status != TechnicalNoteStatus.Pending || now.TotalMinutes < note.EffectiveAtMinutes) continue;
                note.Status = TechnicalNoteStatus.Overdue;
                AddReputation(-_config.ReputationLossOnMiss);
                _bus.Publish(new TechnicalNoteMissed(now, note.Id, note.Code));
                _logger.Warning($"[Fiscal] {note.Code} entrou em vigência sem entrega: clientes com rejeição.");
            }
        }

        private void PenalizeOverdueWeeks(GameTime now)
        {
            foreach (var note in _state.TechnicalNotes)
            {
                if (note.Status != TechnicalNoteStatus.Overdue) continue;
                long daysLate = (now.TotalMinutes - note.EffectiveAtMinutes) / GameTime.MinutesPerDay;
                if (daysLate > 0 && daysLate % 7 == 0) AddReputation(-_config.ReputationLossPerOverdueWeek);
            }
        }

        private void ScheduleOrPublish(GameTime now)
        {
            // O fisco só importa depois que existe produto no mercado.
            if (!_state.Product.IsMarketReady) return;

            if (_state.NextTechnicalNoteAtMinutes == 0)
            {
                _state.NextTechnicalNoteAtMinutes = now.TotalMinutes + DaysToMinutes(
                    _rng.NextInt(_config.TechnicalNoteFirstMinDays, _config.TechnicalNoteFirstMaxDays + 1));
                return;
            }
            if (now.TotalMinutes < _state.NextTechnicalNoteAtMinutes) return;

            Publish(now);
            _state.NextTechnicalNoteAtMinutes = now.TotalMinutes + DaysToMinutes(
                _rng.NextInt(_config.TechnicalNoteIntervalMinDays, _config.TechnicalNoteIntervalMaxDays + 1));
        }

        private void Publish(GameTime now)
        {
            string template = _config.TechnicalNoteTemplates[_rng.NextInt(0, _config.TechnicalNoteTemplates.Count)];
            int baseEffort = _rng.NextInt(_config.TechnicalNoteMinEffort, _config.TechnicalNoteMaxEffort + 1);
            int effort = (int)Math.Round(baseEffort * (1.0 + _config.TechnicalNoteEffortPerFeature * _state.Product.Features.Count));
            // Acompanhamento fiscal: a equipe fica sabendo da mudança antes da publicação oficial.
            int extraDays = Operations.Effects(_config, _state).NoteExtraLeadDays;
            long effective = now.TotalMinutes + DaysToMinutes(_rng.NextInt(_config.TechnicalNoteLeadMinDays, _config.TechnicalNoteLeadMaxDays + 1) + extraDays);
            if (extraDays > 0) Operations.Record(_state, noteDays: extraDays);
            string code = NextCode(now.Year);

            var task = Backlog.Add(_state, _bus, now, template, TaskKind.Regulatory, effort);
            var note = new TechnicalNoteState
            {
                Id = _state.AllocateId(),
                Code = code,
                TemplateId = template,
                PublishedAtMinutes = now.TotalMinutes,
                EffectiveAtMinutes = effective,
                TaskId = task.Id,
                Status = TechnicalNoteStatus.Pending,
            };
            _state.TechnicalNotes.Add(note);
            _bus.Publish(new TechnicalNotePublished(now, note.Id, code, new GameTime(effective)));
            _logger.Info($"[Fiscal] Publicada {code} ({template}), vigência em {new GameTime(effective)}, esforço {effort}.");
        }

        /// <summary>Numeração anual sequencial, como a da SEFAZ: NT 2027.001, NT 2027.002…</summary>
        private string NextCode(int year)
        {
            int count = 0;
            foreach (var n in _state.TechnicalNotes)
                if (new GameTime(n.PublishedAtMinutes).Year == year) count++;
            return $"NT {year}.{count + 1:000}";
        }

        private void AddReputation(int delta) => _state.Reputation = Math.Max(0, Math.Min(100, _state.Reputation + delta));

        private static long DaysToMinutes(int days) => (long)days * GameTime.MinutesPerDay;
    }
}
