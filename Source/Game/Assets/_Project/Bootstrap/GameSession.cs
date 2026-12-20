using System;
using System.Globalization;
using System.IO;
using Game.Core;
using Game.Core.Config;
using Game.Core.Kernel;
using Game.Core.Save;
using Game.Infrastructure.Save;
using UnityEngine;

namespace Game.Bootstrap
{
    /// <summary>
    /// Sessão de jogo: liga o núcleo (Simulation) ao save em disco. Usada pelo menu e pelo
    /// smoke test, para que o teste exercite exatamente o mesmo caminho do jogador.
    /// </summary>
    public sealed class GameSession
    {
        private readonly SimulationConfig _config;
        private readonly FileSaveStore _store;
        private readonly ISimulationLogger _logger;
        private readonly string _gameVersion;

        public Simulation Simulation { get; private set; }
        public string SaveDirectory { get; }

        public GameSession(string saveDirectory, string gameVersion, ISimulationLogger logger, SimulationConfig config = null)
        {
            if (string.IsNullOrWhiteSpace(saveDirectory)) throw new ArgumentException("Diretório de saves obrigatório.", nameof(saveDirectory));
            SaveDirectory = saveDirectory;
            _gameVersion = gameVersion ?? "0.0.0";
            _logger = logger ?? NullSimulationLogger.Instance;
            _config = config ?? new SimulationConfig();
            _store = new FileSaveStore(new JsonSaveSerializer(), _logger);
        }

        public static string DefaultSaveDirectory => Path.Combine(Application.persistentDataPath, "saves");

        public string SlotPath(string slot) => Path.Combine(SaveDirectory, slot + ".json");

        public bool HasSave(string slot) => File.Exists(SlotPath(slot)) || File.Exists(SlotPath(slot) + ".bak");

        public void NewCampaign(ulong seed, string companyName, string founderName)
        {
            var state = NewGameFactory.Create(_config, seed, companyName, founderName);
            Simulation = new Simulation(state, _config, _logger);
            _logger.Info($"[Sessão] Nova campanha '{companyName}' (seed {seed}).");
        }

        public void Save(string slot)
        {
            if (Simulation == null) throw new InvalidOperationException("Nenhuma campanha em andamento.");
            _store.Write(SlotPath(slot), new SaveGame
            {
                GameVersion = _gameVersion,
                SavedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                State = Simulation.State,
            });
        }

        public void Load(string slot)
        {
            var save = _store.Read(SlotPath(slot));
            Simulation = new Simulation(save.State, _config, _logger);
            _logger.Info($"[Sessão] Save '{slot}' carregado (gravado pela versão {save.GameVersion}).");
        }

        /// <summary>Estado atual serializado, para comparação exata (smoke test, diagnóstico).</summary>
        public string Snapshot()
        {
            if (Simulation == null) throw new InvalidOperationException("Nenhuma campanha em andamento.");
            return new JsonSaveSerializer().Serialize(new SaveGame { State = Simulation.State });
        }
    }
}
