using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Editor.Bootstrap
{
    /// <summary>
    /// Configura o URP no projeto: cria (ou reaproveita) o URP asset e o Universal Renderer, atribui
    /// nas Graphics Settings e em todos os níveis de qualidade, salva e relê o estado salvo.
    ///   Unity.exe -batchmode -quit -projectPath Source/Game -executeMethod Game.Editor.Bootstrap.UrpSetup.Configure -logFile &lt;log&gt;
    /// Saída: 0 configurado e verificado · 1 falha.
    /// </summary>
    public static class UrpSetup
    {
        public const string Folder = "Assets/_Project/Settings/Rendering";
        public const string AssetPath = Folder + "/URP_PC.asset";
        public const string RendererPath = Folder + "/URP_PC_Renderer.asset";
        private const string DefaultPostProcessDataPath = "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset";

        public static void Configure()
        {
            int code = 1;
            try
            {
                code = Run() ? 0 : 1;
            }
            catch (Exception ex)
            {
                Debug.LogError($"[UrpSetup] Erro: {ex}");
            }
            EditorApplication.Exit(code);
        }

        [MenuItem("Fiscal Tycoon/Configurar URP")]
        public static void ConfigureFromMenu() => Run();

        private static bool Run()
        {
            Directory.CreateDirectory(Folder);

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(DefaultPostProcessDataPath);
                if (renderer.postProcessData == null)
                    Debug.LogWarning("[UrpSetup] PostProcessData padrão não encontrado: pós-processamento ficará indisponível.");
                AssetDatabase.CreateAsset(renderer, RendererPath);
                Debug.Log($"[UrpSetup] Renderer criado: {RendererPath}");
            }

            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(urp, AssetPath);
                Debug.Log($"[UrpSetup] URP asset criado: {AssetPath}");
            }

            // Padrões para um tycoon em visão de deus no PC: HDR para pós-processamento futuro,
            // MSAA 4x (geometria low-poly com muitas arestas), sombras do sol até 60 m.
            urp.supportsHDR = true;
            urp.msaaSampleCount = 4;
            urp.renderScale = 1f;
            urp.shadowDistance = 60f;
            urp.supportsCameraDepthTexture = false;
            urp.supportsCameraOpaqueTexture = false;
            EditorUtility.SetDirty(urp);
            EditorUtility.SetDirty(renderer);

            GraphicsSettings.defaultRenderPipeline = urp;

            int original = QualitySettings.GetQualityLevel();
            string[] levels = QualitySettings.names;
            for (int i = 0; i < levels.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, applyExpensiveChanges: false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(original, applyExpensiveChanges: false);

            CreatePrototypeMaterials();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            return Verify(urp, levels) && VerifyMaterials();
        }

        /// <summary>
        /// Pasta Resources: materiais carregados por nome em runtime (Resources.Load). Precisam existir
        /// como asset; o material padrão do pipeline usado por CreatePrimitive é removido da build.
        /// </summary>
        public const string MaterialsFolder = "Assets/_Project/Resources/Materials";

        public static readonly (string Name, Color Color)[] PrototypeMaterials =
        {
            ("Proto_Floor", new Color(0.78f, 0.76f, 0.72f)),
            ("Proto_Wall", new Color(0.93f, 0.92f, 0.89f)),
            ("Proto_Desk", new Color(0.55f, 0.40f, 0.27f)),
            ("Proto_Agent", new Color(0.20f, 0.45f, 0.85f)),
        };

        private static void CreatePrototypeMaterials()
        {
            Directory.CreateDirectory(MaterialsFolder);
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("Shader 'Universal Render Pipeline/Lit' não encontrado.");

            foreach (var (name, color) in PrototypeMaterials)
            {
                string path = $"{MaterialsFolder}/{name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(mat, path);
                }
                mat.shader = shader;
                mat.SetColor("_BaseColor", color);
                mat.SetFloat("_Smoothness", 0.2f);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
            }
        }

        private static bool VerifyMaterials()
        {
            var problems = new List<string>();
            foreach (var (name, _) in PrototypeMaterials)
            {
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MaterialsFolder}/{name}.mat");
                if (mat == null) problems.Add($"{name} ausente");
                else if (mat.shader == null || mat.shader.name != "Universal Render Pipeline/Lit") problems.Add($"{name} com shader {mat.shader?.name}");
            }
            if (problems.Count > 0)
            {
                Debug.LogError("[UrpSetup] Materiais: " + string.Join("; ", problems));
                return false;
            }
            Debug.Log($"[UrpSetup] OK: {PrototypeMaterials.Length} materiais URP Lit em {MaterialsFolder}.");
            return true;
        }

        private static bool Verify(UniversalRenderPipelineAsset expected, string[] levels)
        {
            var problems = new List<string>();
            if (GraphicsSettings.defaultRenderPipeline != expected) problems.Add("Graphics Settings não aponta para o URP asset");
            for (int i = 0; i < levels.Length; i++)
            {
                var a = QualitySettings.GetRenderPipelineAssetAt(i);
                if (a != expected) problems.Add($"nível de qualidade '{levels[i]}' aponta para {(a == null ? "nada" : a.name)}");
            }

            var reloaded = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetPath);
            if (reloaded == null) problems.Add("URP asset não foi salvo");
            else
            {
                var list = reloaded.rendererDataList;
                if (list == null || list.Length == 0 || list[0] == null) problems.Add("URP asset sem renderer padrão");
                else if (list[0] is UniversalRendererData urd && urd.postProcessData == null) problems.Add("renderer sem PostProcessData");
            }

            string text = File.ReadAllText("ProjectSettings/QualitySettings.asset");
            string guid = AssetDatabase.AssetPathToGUID(AssetPath);
            int saved = 0, idx = 0;
            while ((idx = text.IndexOf(guid, idx, StringComparison.Ordinal)) >= 0) { saved++; idx += guid.Length; }
            if (saved < levels.Length) problems.Add($"QualitySettings.asset salvo referencia o URP asset em {saved}/{levels.Length} níveis");

            if (problems.Count > 0)
            {
                Debug.LogError("[UrpSetup] Verificação falhou: " + string.Join("; ", problems));
                return false;
            }
            Debug.Log($"[UrpSetup] OK: Graphics e {levels.Length} níveis de qualidade ({string.Join(", ", levels)}) usam {AssetPath}.");
            return true;
        }
    }
}
