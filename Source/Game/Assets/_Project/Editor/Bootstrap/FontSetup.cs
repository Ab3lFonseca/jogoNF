using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.TextCore.Text;

namespace Game.EditorTools
{
    /// <summary>
    /// Gera os FontAssets da interface a partir da Inter (OFL): sem fonte própria, a UI Toolkit usa a que encontra
    /// no Windows, e a aparência varia entre execuções. O atlas é dinâmico porque o Advanced Text Generator da Unity
    /// não aceita atlas estático (o texto some). Não regenera o que já existe (apague os .asset para refazer). Uso em batch: -executeMethod Game.EditorTools.FontSetup.Run
    /// </summary>
    public static class FontSetup
    {
        private const string SourceRoot = "Assets/ThirdParty/Inter/Resources/Fonts";
        private const string OutputRoot = "Assets/_Project/Resources/UI/Fonts";
        private const int SamplingSize = 90;
        private const int Padding = 9;
        private const int AtlasSize = 2048;
        /// <summary>Índice de "bold" (700) em <see cref="FontAsset.fontWeightTable"/>.</summary>
        private const int BoldWeightIndex = 7;

        public static void Run()
        {
            try
            {
                AssetDatabase.Refresh();
                Build();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[FontSetup] OK");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[FontSetup] FALHOU: {ex}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(OutputRoot))
            {
                Directory.CreateDirectory(Path.GetFullPath(OutputRoot));
                AssetDatabase.Refresh();
            }
            var bold = CreateIfMissing("Inter-SemiBold", "InterSemiBold");
            var regular = CreateIfMissing("Inter-Regular", "InterRegular");
            var weights = regular.fontWeightTable;
            if (weights[BoldWeightIndex].regularTypeface != bold)
            {
                weights[BoldWeightIndex].regularTypeface = bold;
                EditorUtility.SetDirty(regular);
                AssetDatabase.SaveAssets();
            }
            // Game.uss referencia InterRegular; se foi importado antes de o asset existir, a referência ficou vazia.
            AssetDatabase.ImportAsset("Assets/_Project/Resources/UI/Game.uss", ImportAssetOptions.ForceUpdate);
        }

        private static FontAsset CreateIfMissing(string sourceName, string assetName)
        {
            string path = $"{OutputRoot}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<FontAsset>(path);
            if (existing != null) return existing;

            string sourcePath = $"{SourceRoot}/{sourceName}.ttf";
            var source = AssetDatabase.LoadAssetAtPath<Font>(sourcePath);
            if (source == null) throw new InvalidOperationException($"Fonte ausente: {sourcePath}");
            RequireCharacters(source, assetName);

            var asset = CreateDynamic(source, multiAtlas: true);
            asset.name = assetName;
            AssetDatabase.CreateAsset(asset, path);
            asset.material.name = assetName + " Material";
            AssetDatabase.AddObjectToAsset(asset.material, asset);
            foreach (var texture in asset.atlasTextures.Where(t => t != null))
            {
                texture.name = assetName + " Atlas";
                AssetDatabase.AddObjectToAsset(texture, asset);
            }
            EditorUtility.SetDirty(asset);
            Debug.Log($"[FontSetup] {assetName} criado");
            return asset;
        }

        private static FontAsset CreateDynamic(Font source, bool multiAtlas) =>
            FontAsset.CreateFontAsset(source, SamplingSize, Padding, GlyphRenderMode.SDFAA, AtlasSize, AtlasSize,
                AtlasPopulationMode.Dynamic, multiAtlas)
            ?? throw new InvalidOperationException($"FontAsset não foi criado a partir de {source.name}");

        /// <summary>Confere num FontAsset descartável se a fonte tem todos os caracteres do jogo.</summary>
        private static void RequireCharacters(Font source, string assetName)
        {
            var probe = CreateDynamic(source, multiAtlas: false);
            try
            {
                if (!probe.TryAddCharacters(Characters(), out string missing))
                    throw new InvalidOperationException($"{assetName}: caracteres ausentes na fonte: {missing}");
            }
            finally
            {
                foreach (var texture in probe.atlasTextures.Where(t => t != null)) UnityEngine.Object.DestroyImmediate(texture);
                UnityEngine.Object.DestroyImmediate(probe.material);
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }

        /// <summary>Latino completo (nomes digitados pelo jogador) mais a pontuação e os símbolos dos textos do jogo.</summary>
        private static string Characters()
        {
            var sb = new StringBuilder();
            foreach ((int from, int to) in new List<(int, int)> { (0x20, 0x7E), (0xA0, 0x17F) })
                for (int c = from; c <= to; c++)
                    if (c != 0x149) sb.Append((char)c); // ŉ: obsoleto no Unicode e ausente na Inter
            sb.Append("–—‘’“”•…→←↑↓−≈≥≤€");
            return sb.ToString();
        }
    }
}
