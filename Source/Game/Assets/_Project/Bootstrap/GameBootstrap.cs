using System;
using System.Globalization;
using Game.Core.Kernel;
using UnityEngine;

namespace Game.Bootstrap
{
    /// <summary>
    /// Ponto de entrada da cena Boot. Com --smoke-test, roda o teste automatizado e encerra
    /// o processo com o código do resultado. Sem a flag, mostra o menu provisório da Fase 0
    /// (IMGUI de depuração: a interface definitiva será em UI Toolkit, na Fase 1).
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        private const string Slot = "slot1";
        private static readonly int[] SpeedMinutesPerSecond = { 0, 60, 240, 960 }; // pausa, 1×, 2×, 4×

        private GameSession _session;
        private BuildInfo _buildInfo;
        private int _speedIndex = 1;
        private double _minuteAccumulator;
        private string _status = string.Empty;

        private void Awake()
        {
            Application.logMessageReceived += OnLog;
            _buildInfo = BuildInfo.Load();
            Debug.Log($"[Boot] Fiscal Tycoon {_buildInfo.version} · build {_buildInfo.buildId} · Unity {Application.unityVersion}");

            if (TryGetSmokeTestArgs(out string reportPath))
            {
                int code = SmokeTestRunner.Run(reportPath);
                Application.Quit(code);
                return;
            }

            if (HasArg("--stress-test"))
            {
                var runner = gameObject.AddComponent<StressTestRunner>();
                runner.Configure(
                    GetArgValue("--stress-report"),
                    ParseInt(GetArgValue("--stress-agents"), 300),
                    ParseFloat(GetArgValue("--stress-warmup"), 5f),
                    ParseFloat(GetArgValue("--stress-duration"), 30f),
                    ParseFloat(GetArgValue("--stress-min-fps"), 0f),
                    GetArgValue("--stress-screenshot"));
                return; // sem menu: _session fica nulo e OnGUI/Update não fazem nada
            }

            _session = new GameSession(GameSession.DefaultSaveDirectory, _buildInfo.version, new UnitySimulationLogger());
        }

        private void OnDestroy() => Application.logMessageReceived -= OnLog;

        private void Update()
        {
            var sim = _session?.Simulation;
            if (sim == null || sim.IsGameOver) return;

            _minuteAccumulator += SpeedMinutesPerSecond[_speedIndex] * Time.unscaledDeltaTime;
            long minutes = (long)_minuteAccumulator;
            if (minutes <= 0) return;
            _minuteAccumulator -= minutes;
            sim.Advance(minutes);
        }

        private void OnGUI()
        {
            if (_session == null) return;
            GUILayout.BeginArea(new Rect(20, 20, 460, Screen.height - 40), GUI.skin.box);
            GUILayout.Label($"Fiscal Tycoon (Fase 0) · v{_buildInfo.version}");
            GUILayout.Label($"build {_buildInfo.buildId}");
            GUILayout.Space(10);

            if (_session.Simulation == null) DrawMainMenu();
            else DrawGame();

            GUILayout.FlexibleSpace();
            if (!string.IsNullOrEmpty(_status)) GUILayout.Label(_status);
            GUILayout.EndArea();
        }

        private void DrawMainMenu()
        {
            if (GUILayout.Button("Nova campanha", GUILayout.Height(36)))
            {
                ulong seed = (ulong)DateTime.UtcNow.Ticks;
                _session.NewCampaign(seed, "Minha Software House", "Fundador");
                _status = "Campanha iniciada.";
            }

            GUI.enabled = _session.HasSave(Slot);
            if (GUILayout.Button("Carregar", GUILayout.Height(36))) Run(() => _session.Load(Slot), "Campanha carregada.");
            GUI.enabled = true;

            if (GUILayout.Button("Sair", GUILayout.Height(36))) Quit();
        }

        private void DrawGame()
        {
            var sim = _session.Simulation;
            var s = sim.State;
            var culture = CultureInfo.GetCultureInfo("pt-BR");

            GUILayout.Label($"{s.CompanyName} · {sim.Now.ToDateTime().ToString("ddd dd/MM/yyyy HH:mm", culture)}");
            GUILayout.Label($"Caixa: {(s.CashCents / 100m).ToString("C", culture)}   Reputação: {s.Reputation}");
            GUILayout.Label($"Produto: v{s.Product.Version} · {(s.Product.IsMarketReady ? "no mercado" : "em desenvolvimento")}");
            double satisfaction = 0;
            foreach (var c in s.Clients) satisfaction += c.Satisfaction;
            if (s.Clients.Count > 0) satisfaction /= s.Clients.Count;
            GUILayout.Label($"Clientes: {s.Clients.Count} (satisfação média {satisfaction:0}, {s.ChurnedClientsTotal} cancelaram)   Funcionários: {s.Employees.Count}");

            foreach (var n in s.TechnicalNotes)
            {
                if (n.Status == Game.Core.State.TechnicalNoteStatus.Delivered || n.Status == Game.Core.State.TechnicalNoteStatus.DeliveredLate) continue;
                var effective = new Game.Core.Kernel.GameTime(n.EffectiveAtMinutes).ToDateTime();
                GUILayout.Label($"[!] {n.Code} ({n.TemplateId}): vigência {effective:dd/MM/yyyy} · {(n.Status == Game.Core.State.TechnicalNoteStatus.Overdue ? "VENCIDA: clientes com rejeição" : "pendente")}");
            }

            int shown = 0;
            foreach (var t in s.Tasks)
            {
                if (t.Status == Game.Core.State.TaskStatus.Done) continue;
                if (++shown > 8) { GUILayout.Label("  …"); break; }
                GUILayout.Label($"  • [P{t.Priority}] {t.DefinitionId} ({t.Kind}): {(int)(100 * t.Progress / t.EffortPoints)}%");
            }

            if (sim.IsGameOver) GUILayout.Label("FALÊNCIA: a empresa encerrou as atividades.");

            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            string[] labels = { "Pausa", "1×", "2×", "4×" };
            for (int i = 0; i < labels.Length; i++)
            {
                if (GUILayout.Toggle(_speedIndex == i, labels[i], GUI.skin.button)) _speedIndex = i;
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Salvar")) Run(() => _session.Save(Slot), $"Salvo em {_session.SlotPath(Slot)}");
            if (GUILayout.Button("Menu principal")) { Run(() => _session.Save(Slot), "Salvo."); ReturnToMenu(); }
            GUILayout.EndHorizontal();
        }

        private void ReturnToMenu()
        {
            _session = new GameSession(GameSession.DefaultSaveDirectory, _buildInfo.version, new UnitySimulationLogger());
        }

        private void Run(Action action, string success)
        {
            try
            {
                action();
                _status = success;
            }
            catch (Exception ex)
            {
                _status = "Erro: " + ex.Message;
                Debug.LogError($"[Boot] {ex}");
            }
        }

        private static void Quit()
        {
            Debug.Log("[Boot] Encerrando pelo menu.");
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit(0);
#endif
        }

        private void OnLog(string condition, string stackTrace, LogType type)
        {
            if (type == LogType.Exception) _status = "Erro inesperado (ver Player.log): " + condition;
        }

        private static bool HasArg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        private static string GetArgValue(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        private static int ParseInt(string value, int fallback) =>
            int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : fallback;

        private static float ParseFloat(string value, float fallback) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : fallback;

        private static bool TryGetSmokeTestArgs(out string reportPath)
        {
            reportPath = null;
            string[] args = Environment.GetCommandLineArgs();
            bool smoke = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--smoke-test") smoke = true;
                else if (args[i] == "--smoke-report" && i + 1 < args.Length) reportPath = args[i + 1];
            }
            return smoke;
        }
    }
}
