using System;
using System.IO;
using UnityEngine;

namespace Game.Bootstrap
{
    /// <summary>
    /// Identificação da build, gravada pelo BuildPipelineCli em StreamingAssets/build_info.json.
    /// No Editor (sem build), retorna valores "editor".
    /// </summary>
    [Serializable]
    public sealed class BuildInfo
    {
        public const string FileName = "build_info.json";

        public string version = "0.0.0";
        public string buildId = "editor";
        public string commit = "editor";
        public string configuration = "Editor";
        public string builtAtUtc = string.Empty;
        public string unityVersion = string.Empty;

        public static BuildInfo Load()
        {
            string path = Path.Combine(Application.streamingAssetsPath, FileName);
            try
            {
                if (File.Exists(path))
                {
                    var info = JsonUtility.FromJson<BuildInfo>(File.ReadAllText(path));
                    if (info != null) return info;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[BuildInfo] Falha ao ler {path}: {ex.Message}");
            }
            return new BuildInfo { unityVersion = Application.unityVersion };
        }
    }
}
