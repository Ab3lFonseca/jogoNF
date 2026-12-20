using System.Linq;
using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

namespace Game.Editor.Bootstrap
{
    /// <summary>
    /// Instala o conjunto de pacotes do projeto pela API do Package Manager, em batchmode,
    /// numa única resolução. Rodar SEM -quit: a requisição é assíncrona e o método encerra
    /// o Editor com EditorApplication.Exit quando termina.
    ///   Unity.exe -batchmode -projectPath Source/Game -executeMethod Game.Editor.Bootstrap.PackageInstaller.Install -logFile &lt;log&gt;
    /// Saída: 0 sucesso · 1 erro do Package Manager · 2 timeout.
    /// </summary>
    public static class PackageInstaller
    {
        private static readonly string[] PackagesToAdd =
        {
            "com.unity.nuget.newtonsoft-json",
            "com.unity.test-framework",
            "com.unity.ai.navigation",
            "com.unity.render-pipelines.universal",
        };

        private static readonly string[] PackagesToRemove = { };

        private const double TimeoutSeconds = 600;

        private static AddAndRemoveRequest _request;
        private static double _deadline;

        public static void Install()
        {
            Debug.Log($"[PackageInstaller] Adicionando: {string.Join(", ", PackagesToAdd)}");
            _request = Client.AddAndRemove(packagesToAdd: PackagesToAdd, packagesToRemove: PackagesToRemove);
            _deadline = EditorApplication.timeSinceStartup + TimeoutSeconds;
            EditorApplication.update += Poll;
        }

        private static void Poll()
        {
            if (_request == null) return;

            if (!_request.IsCompleted)
            {
                if (EditorApplication.timeSinceStartup > _deadline)
                {
                    EditorApplication.update -= Poll;
                    Debug.LogError("[PackageInstaller] Timeout aguardando o Package Manager.");
                    EditorApplication.Exit(2);
                }
                return;
            }

            EditorApplication.update -= Poll;
            if (_request.Status == StatusCode.Success)
            {
                Debug.Log("[PackageInstaller] Resolvido: " + string.Join(", ", _request.Result.Select(p => $"{p.name}@{p.version}")));
                EditorApplication.Exit(0);
            }
            else
            {
                Debug.LogError($"[PackageInstaller] Falhou: {_request.Error?.message}");
                EditorApplication.Exit(1);
            }
        }
    }
}
