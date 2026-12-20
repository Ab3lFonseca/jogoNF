using System;
using System.Globalization;
using Game.Bootstrap.Presentation;
using UnityEngine;

namespace Game.Bootstrap
{
    /// <summary>
    /// Ponto de entrada da cena Boot. Modos:
    /// <list type="bullet">
    /// <item>--smoke-test [--smoke-report caminho]: teste do núcleo sem interface; encerra com o código do resultado;</item>
    /// <item>--stress-test ...: navegação com centenas de agentes (Fase 0);</item>
    /// <item>--play-test [--play-report caminho] [--play-screenshots pasta]: joga sozinho pela HUD e captura telas;</item>
    /// <item>sem flags: o jogo (menu principal, escritório 3D, HUD).</item>
    /// </list>
    /// </summary>
    public sealed class GameBootstrap : MonoBehaviour
    {
        private void Awake()
        {
            var buildInfo = BuildInfo.Load();
            Debug.Log($"[Boot] Fiscal Tycoon {buildInfo.version} · build {buildInfo.buildId} · Unity {Application.unityVersion}");

            if (HasArg("--smoke-test"))
            {
                int code = SmokeTestRunner.Run(GetArgValue("--smoke-report"));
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
                return;
            }

            var controller = gameObject.AddComponent<GameController>();
            try
            {
                controller.Init(buildInfo);
            }
            catch (Exception ex)
            {
                // Sem interface não há jogo: registra e encerra com erro em vez de deixar uma tela vazia.
                Debug.LogError($"[Boot] Falha ao iniciar a interface: {ex}");
                Application.Quit(2);
                return;
            }

            if (HasArg("--play-test"))
                gameObject.AddComponent<PlayTestRunner>().Configure(controller, GetArgValue("--play-report"), GetArgValue("--play-screenshots"));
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
    }
}
