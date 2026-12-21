using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.EditorTools
{
    /// <summary>
    /// Gera os assets de apresentação a partir dos modelos CC0 da Kenney:
    /// <list type="bullet">
    /// <item>prefabs de móveis com pivô na base, escala métrica, colisor e materiais URP da paleta do jogo;</item>
    /// <item>prefabs de personagens com Animator compartilhado (idle, walk, sit, interact, emote);</item>
    /// <item>PanelSettings e tema da UI Toolkit.</item>
    /// </list>
    /// Idempotente: pode rodar de novo depois de trocar a paleta. Uso em batch:
    /// -executeMethod Game.EditorTools.PresentationSetup.Run
    /// </summary>
    public static class PresentationSetup
    {
        private const string FurnitureSource = "Assets/ThirdParty/Kenney/FurnitureKit/Models";
        private const string CharacterSource = "Assets/ThirdParty/Kenney/MiniCharacters/Models";
        private const string PrefabRoot = "Assets/_Project/Resources/Prefabs";
        private const string MaterialRoot = "Assets/_Project/Resources/Materials/Office";
        private const string AnimatorPath = "Assets/_Project/Resources/Animation/Employee.controller";
        private const string UiRoot = "Assets/_Project/Resources/UI";

        /// <summary>1 unidade da Kenney ≈ 0,2 m (parede de 12,9 → 2,6 m; mesa de 7,3 → 1,47 m).</summary>
        public const float FurnitureScale = 0.2f;
        /// <summary>Personagens chibi de ~0,7 unidade → ~1,2 m (cabeça grande: em 1,5 m pareciam maiores que as mesas).</summary>
        public const float CharacterScale = 1.7f;

        /// <summary>Estados do Animator; o mesmo índice é usado em runtime (EmployeeAnimState).</summary>
        public static readonly string[] AnimStates = { "idle", "walk", "sit", "interact-right", "emote-yes" };

        /// <summary>Paleta "software house brasileira": carvalho claro, verde-petróleo da marca, parede off-white.</summary>
        private static readonly Dictionary<string, (Color color, float smoothness, Color emission)> Palette =
            new Dictionary<string, (Color, float, Color)>
            {
                ["wood"] = (new Color(0.80f, 0.66f, 0.50f), 0.25f, Color.black),
                ["woodDark"] = (new Color(0.42f, 0.30f, 0.21f), 0.25f, Color.black),
                ["carpet"] = (new Color(0.09f, 0.50f, 0.48f), 0.05f, Color.black),
                ["carpetDarker"] = (new Color(0.06f, 0.33f, 0.33f), 0.05f, Color.black),
                ["carpetBlue"] = (new Color(0.95f, 0.72f, 0.20f), 0.05f, Color.black),
                ["carpetWhite"] = (new Color(0.95f, 0.95f, 0.93f), 0.10f, Color.black),
                ["metal"] = (new Color(0.78f, 0.80f, 0.82f), 0.55f, Color.black),
                ["metalLight"] = (new Color(0.93f, 0.94f, 0.95f), 0.55f, Color.black),
                ["metalMedium"] = (new Color(0.36f, 0.40f, 0.44f), 0.45f, Color.black),
                ["metalDark"] = (new Color(0.16f, 0.18f, 0.21f), 0.40f, Color.black),
                ["plant"] = (new Color(0.20f, 0.60f, 0.28f), 0.10f, Color.black),
                ["glass"] = (new Color(0.72f, 0.86f, 0.93f), 0.90f, Color.black),
                ["lamp"] = (new Color(1.00f, 0.93f, 0.70f), 0.20f, new Color(1.6f, 1.4f, 0.9f)),
                ["_defaultMat"] = (new Color(0.94f, 0.93f, 0.90f), 0.10f, Color.black),
            };

        /// <summary>Telas: o material "metal" destes modelos é a face do monitor; vira tela acesa de IDE escura.</summary>
        private static readonly HashSet<string> ScreenModels = new HashSet<string> { "computerScreen", "laptop", "televisionModern" };

        /// <summary>Modelos sem colisor: pisos, tapetes, itens de mesa e cadeiras (o agente precisa chegar ao assento).</summary>
        private static readonly HashSet<string> NoCollider = new HashSet<string>
        {
            "floorFull", "rugRectangle", "rugRounded", "rugDoormat", "computerKeyboard", "computerMouse", "computerScreen",
            "laptop", "books", "lampSquareCeiling", "lampSquareTable", "ceilingFan", "chairDesk", "chairModernCushion", "chair",
            "stoolBar", "kitchenCoffeeMachine", "kitchenMicrowave", "plantSmall1", "plantSmall2", "plantSmall3", "radio", "speakerSmall",
        };

        public static void Run()
        {
            try
            {
                AssetDatabase.Refresh();
                EnsureFolder(PrefabRoot + "/Furniture");
                EnsureFolder(PrefabRoot + "/Characters");
                EnsureFolder(MaterialRoot);
                EnsureFolder(Path.GetDirectoryName(AnimatorPath).Replace('\\', '/'));
                EnsureFolder(UiRoot);

                ConfigureCharacterClips();
                var controller = BuildAnimator();
                int furniture = BuildFurniturePrefabs();
                int characters = BuildCharacterPrefabs(controller);
                BuildUiAssets();

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[PresentationSetup] OK: {furniture} móveis, {characters} personagens, Animator e UI.");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[PresentationSetup] FALHOU: {ex}");
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        // ---------- Personagens ----------

        private static readonly string[] LoopingClips = { "idle", "walk", "sit", "interact-right", "emote-yes" };

        private static void ConfigureCharacterClips()
        {
            foreach (string path in ModelPaths(CharacterSource))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                var clips = (importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations).ToArray();
                bool changed = importer.animationType != ModelImporterAnimationType.Generic;
                importer.animationType = ModelImporterAnimationType.Generic;
                foreach (var clip in clips)
                {
                    bool loop = LoopingClips.Contains(clip.name);
                    if (clip.loopTime != loop) { clip.loopTime = loop; changed = true; }
                }
                if (!changed) continue;
                importer.clipAnimations = clips;
                importer.SaveAndReimport();
            }
        }

        private static AnimatorController BuildAnimator()
        {
            string source = ModelPaths(CharacterSource).First(p => p.EndsWith("character-male-a.fbx", StringComparison.Ordinal));
            var clips = AssetDatabase.LoadAllAssetsAtPath(source).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__", StringComparison.Ordinal)).ToDictionary(c => c.name);

            AssetDatabase.DeleteAsset(AnimatorPath);
            var controller = AnimatorController.CreateAnimatorControllerAtPath(AnimatorPath);
            controller.AddParameter("State", AnimatorControllerParameterType.Int);
            var machine = controller.layers[0].stateMachine;
            for (int i = 0; i < AnimStates.Length; i++)
            {
                if (!clips.TryGetValue(AnimStates[i], out var clip))
                    throw new InvalidOperationException($"Clipe '{AnimStates[i]}' não encontrado em {source}.");
                var state = machine.AddState(AnimStates[i]);
                state.motion = clip;
                var transition = machine.AddAnyStateTransition(state);
                transition.AddCondition(AnimatorConditionMode.Equals, i, "State");
                transition.hasExitTime = false;
                transition.duration = 0.12f;
                transition.canTransitionToSelf = false;
                if (i == 0) machine.defaultState = state;
            }
            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static int BuildCharacterPrefabs(RuntimeAnimatorController controller)
        {
            int n = 0;
            foreach (string path in ModelPaths(CharacterSource))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var root = new GameObject("Char_" + name);
                try
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                    instance.name = "model";
                    instance.transform.localScale = Vector3.one * CharacterScale;
                    var animator = instance.GetComponent<Animator>();
                    if (animator == null) animator = instance.AddComponent<Animator>(); // null falso da Unity: não usar ??
                    animator.runtimeAnimatorController = controller;
                    animator.applyRootMotion = false;
                    animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

                    var material = CharacterMaterial(model);
                    foreach (var r in instance.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = material;

                    PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabRoot}/Characters/{name}.prefab");
                    n++;
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            return n;
        }

        private static Material CharacterMaterial(GameObject model)
        {
            string path = $"{MaterialRoot}/character-colormap.mat";
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null) return existing;
            var source = model.GetComponentInChildren<Renderer>(true).sharedMaterial;
            var material = new Material(UrpLit()) { name = "character-colormap" };
            if (source != null && source.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            material.SetFloat("_Smoothness", 0.15f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        // ---------- Móveis ----------

        private static int BuildFurniturePrefabs()
        {
            int n = 0;
            foreach (string path in ModelPaths(FurnitureSource))
            {
                string name = Path.GetFileNameWithoutExtension(path);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var root = new GameObject("Furn_" + name);
                try
                {
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(model, root.transform);
                    instance.name = "model";
                    instance.transform.localScale = Vector3.one * FurnitureScale;

                    foreach (var r in instance.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        for (int i = 0; i < mats.Length; i++)
                        {
                            if (mats[i] == null) continue;
                            bool screen = ScreenModels.Contains(name) && mats[i].name == "metal";
                            mats[i] = screen ? ScreenMaterial() : PaletteMaterial(mats[i]);
                        }
                        r.sharedMaterials = mats;
                        r.shadowCastingMode = name == "floorFull" || name.StartsWith("rug", StringComparison.Ordinal)
                            ? UnityEngine.Rendering.ShadowCastingMode.Off : UnityEngine.Rendering.ShadowCastingMode.On;
                    }

                    // Pivô na base, centralizado em X/Z.
                    var bounds = WorldBounds(instance);
                    instance.transform.localPosition = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
                    bounds = WorldBounds(instance);

                    if (!NoCollider.Contains(name))
                    {
                        var box = root.AddComponent<BoxCollider>();
                        box.center = bounds.center;
                        box.size = bounds.size;
                    }

                    PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabRoot}/Furniture/{name}.prefab");
                    n++;
                }
                finally { UnityEngine.Object.DestroyImmediate(root); }
            }
            return n;
        }

        private static Material PaletteMaterial(Material source)
        {
            string key = source.name.Replace(" (Instance)", string.Empty);
            string path = $"{MaterialRoot}/{key}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool create = material == null;
            if (create) material = new Material(UrpLit()) { name = key };

            if (Palette.TryGetValue(key, out var p))
            {
                material.SetColor("_BaseColor", p.color);
                material.SetFloat("_Smoothness", p.smoothness);
                SetEmission(material, p.emission);
            }
            else
            {
                material.SetColor("_BaseColor", source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor") : Color.white);
                Debug.LogWarning($"[PresentationSetup] Material sem cor na paleta: {key}");
            }

            if (create) AssetDatabase.CreateAsset(material, path);
            else EditorUtility.SetDirty(material);
            return material;
        }

        private static Material ScreenMaterial()
        {
            string path = $"{MaterialRoot}/screen.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(UrpLit()) { name = "screen" };
            material.SetColor("_BaseColor", new Color(0.08f, 0.10f, 0.16f));
            material.SetFloat("_Smoothness", 0.85f);
            SetEmission(material, new Color(0.10f, 0.32f, 0.45f));
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void SetEmission(Material material, Color emission)
        {
            bool on = emission.maxColorComponent > 0f;
            material.SetColor("_EmissionColor", emission);
            if (on) material.EnableKeyword("_EMISSION"); else material.DisableKeyword("_EMISSION");
            material.globalIlluminationFlags = on ? MaterialGlobalIlluminationFlags.RealtimeIndirectEmission : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }

        // ---------- UI ----------

        private static void BuildUiAssets()
        {
            FontSetup.Build();
            // Tema = tema padrão de runtime (fontes e controles internos) + Game.uss, que sobrescreve o visual.
            string themePath = UiRoot + "/GameTheme.tss";
            File.WriteAllText(Path.GetFullPath(themePath), "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(themePath, ImportAssetOptions.ForceUpdate);
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);
            if (theme == null) throw new InvalidOperationException("Tema da UI não importou.");

            string panelPath = UiRoot + "/GamePanelSettings.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, panelPath);
            }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel.sortingOrder = 10;
            EditorUtility.SetDirty(panel);
        }

        // ---------- utilitários ----------

        private static Shader UrpLit() =>
            Shader.Find("Universal Render Pipeline/Lit") ?? throw new InvalidOperationException("Shader URP Lit não encontrado.");

        private static IEnumerable<string> ModelPaths(string folder) =>
            AssetDatabase.FindAssets("t:Model", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal);

        private static Bounds WorldBounds(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            return b;
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
