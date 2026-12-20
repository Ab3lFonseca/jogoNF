using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Relatório dos modelos de terceiros importados (dimensões, materiais, animações), para decidir
    /// escala e montagem dos prefabs. Uso: -executeMethod Game.EditorTools.AssetInspector.Run
    /// </summary>
    public static class AssetInspector
    {
        private const string Root = "Assets/ThirdParty/Kenney";
        private const string ReportPath = "../../Logs/asset-inspection.txt";

        public static void Run()
        {
            AssetDatabase.Refresh();
            var sb = new StringBuilder();
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { Root }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (go == null) { sb.AppendLine($"{path}: não carregou"); continue; }

                var renderers = go.GetComponentsInChildren<Renderer>(true);
                var bounds = new Bounds(go.transform.position, Vector3.zero);
                bool first = true;
                foreach (var r in renderers)
                {
                    if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds);
                }
                var mats = renderers.SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct()
                    .Select(m => $"{m.name}[{m.shader.name}|{(m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor").ToString() : "-")}|tex:{(m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : "-")}]");
                var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).Select(c => $"{c.name}({c.length:0.00}s)");
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                bool skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Length > 0;
                sb.AppendLine($"{Path.GetFileNameWithoutExtension(path)} size={bounds.size.ToString("0.000")} center={bounds.center.ToString("0.000")} skinned={skinned} rig={importer?.animationType} " +
                              $"scale={importer?.globalScale} mats=[{string.Join(", ", mats)}] clips=[{string.Join(", ", clips)}]");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(ReportPath)));
            File.WriteAllText(Path.GetFullPath(ReportPath), sb.ToString());
            Debug.Log($"[AssetInspector] Relatório em {Path.GetFullPath(ReportPath)}");
        }
    }
}
