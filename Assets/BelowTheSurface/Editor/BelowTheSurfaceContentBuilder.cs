#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using BelowTheSurface.Boats;
using BelowTheSurface.Inventory;
using BelowTheSurface.Ocean;
using BelowTheSurface.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.Scripting.LifecycleManagement;

namespace BelowTheSurface.Editor
{
    [NoAutoStaticsCleanup]
    public static class BelowTheSurfaceContentBuilder
    {
        private const string Root = "Assets/BelowTheSurface";
        private const string BoatModelRoot = Root + "/Models/Boats";
        private const string BoatMaterialRoot = Root + "/Materials/Boats";
        private const string BoatPrefabRoot = Root + "/Prefabs/Boats";
        private const string OceanMaterialRoot = Root + "/Materials/Ocean";
        private const string OceanSettingsRoot = Root + "/Settings/Ocean";
        private const string ItemRoot = Root + "/Items";
        private const string ScenePath = Root + "/Scenes/OceanTest.unity";

        private static readonly Dictionary<string, Color> BoatColors = new()
        {
            { "Hull_Navy", new Color(0.025f, 0.09f, 0.16f) },
            { "Hull_Teal", new Color(0.025f, 0.24f, 0.29f) },
            { "Hull_Orange", new Color(0.76f, 0.19f, 0.055f) },
            { "Hull_Red", new Color(0.54f, 0.045f, 0.035f) },
            { "Hull_Yellow", new Color(0.86f, 0.48f, 0.045f) },
            { "Deck_Cream", new Color(0.74f, 0.68f, 0.52f) },
            { "Cabin_White", new Color(0.78f, 0.84f, 0.82f) },
            { "Metal_Dark", new Color(0.07f, 0.085f, 0.095f) },
            { "Metal_Light", new Color(0.38f, 0.46f, 0.48f) },
            { "Window_Blue", new Color(0.015f, 0.22f, 0.35f) },
            { "Safety_Orange", new Color(1f, 0.26f, 0.035f) },
            { "Equipment_Yellow", new Color(0.92f, 0.62f, 0.04f) },
            { "Tank_Green", new Color(0.08f, 0.38f, 0.28f) },
            { "Rubber_Black", new Color(0.012f, 0.018f, 0.022f) },
            { "Canvas_Red", new Color(0.58f, 0.025f, 0.035f) },
            { "Interior_Warm", new Color(0.66f, 0.57f, 0.42f) },
            { "Floor_Blue", new Color(0.07f, 0.18f, 0.22f) },
            { "Hull_DeepTeal", new Color(0.018f, 0.075f, 0.12f) },
            { "Hull_Coral", new Color(0.94f, 0.24f, 0.12f) },
            { "Deck_Sand", new Color(0.76f, 0.70f, 0.54f) },
            { "Cabin_Ivory", new Color(0.88f, 0.91f, 0.86f) },
            { "Floor_Seafoam", new Color(0.19f, 0.47f, 0.48f) },
            { "Window_Ocean", new Color(0.02f, 0.20f, 0.31f) },
            { "Fabric_Navy", new Color(0.025f, 0.07f, 0.13f) },
            { "Wood", new Color(0.38f, 0.20f, 0.09f) },
            { "Light_Warm", new Color(1f, 0.72f, 0.26f) },
            { "Nav_Red", new Color(0.95f, 0.035f, 0.025f) },
            { "Nav_Green", new Color(0.02f, 0.68f, 0.25f) },
        };

        [MenuItem("Below The Surface/Build Ocean and Boats")]
        public static void BuildAll()
        {
            EnsureFolders();
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            CreateBoatMaterials();
            OceanSettings settings = CreateOceanSettings();
            Material oceanMaterial = CreateOceanMaterial();
            Texture2D causticCookie = CreateCausticCookie();
            ItemDefinition firstAidKit = CreateInventoryItem("FirstAidKit", "first_aid_kit", "First-Aid Kit",
                "Restores 35 health.", 3, ItemUseEffect.RestoreHealth, 35f);

            if (!AssetDatabase.LoadAssetAtPath<GameObject>($"{BoatPrefabRoot}/Tidefin.prefab"))
                throw new FileNotFoundException("The Tidefin prefab is required to build OceanTest.");

            CreateOceanTestScene(settings, oceanMaterial, causticCookie, firstAidKit);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Below The Surface ocean and OceanTest scene built successfully.");
        }

        private static void EnsureFolders()
        {
            string[] folders =
            {
                Root, BoatModelRoot, BoatMaterialRoot, BoatPrefabRoot,
                OceanMaterialRoot, OceanSettingsRoot, ItemRoot, Root + "/Scenes"
            };
            foreach (string folder in folders)
            {
                if (AssetDatabase.IsValidFolder(folder))
                    continue;
                string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
                string name = Path.GetFileName(folder);
                if (!string.IsNullOrEmpty(parent))
                    AssetDatabase.CreateFolder(parent, name);
            }
        }

        private static OceanSettings CreateOceanSettings()
        {
            string path = OceanSettingsRoot + "/CoastalShelf.asset";
            OceanSettings settings = AssetDatabase.LoadAssetAtPath<OceanSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<OceanSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }

            settings.regionName = "Coastal Shelf";
            settings.waterLevel = 0f;
            settings.waveHeightMultiplier = 1f;
            settings.waveFrequencyMultiplier = 1f;
            settings.waveSpeedMultiplier = 1f;
            settings.waves = OceanSettings.CoastalWaves();
            settings.opacity = 0.78f;
            settings.smoothness = 0.82f;
            settings.reflectionStrength = 0.58f;
            settings.crestFoamStrength = 0.34f;
            settings.crestFoamThreshold = 0.34f;
            settings.detailNormalStrength = 0.085f;
            settings.detailScale = 0.42f;
            settings.detailSpeed = 0.32f;
            EditorUtility.SetDirty(settings);
            return settings;
        }

        private static Material CreateOceanMaterial()
        {
            string path = OceanMaterialRoot + "/StylizedOcean.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("BelowTheSurface/StylizedOcean");
            if (shader == null)
                throw new InvalidOperationException("Stylized ocean shader was not imported.");
            if (material == null)
            {
                material = new Material(shader) { name = "Stylized Ocean" };
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }
            material.SetTexture("_RippleSlopes", AssetDatabase.LoadAssetAtPath<Texture2D>(OceanMaterialRoot + "/RippleSlopes.png"));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CreateBoatMaterials()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            foreach ((string name, Color color) in BoatColors)
            {
                string path = $"{BoatMaterialRoot}/{name}.mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material == null)
                {
                    material = new Material(shader) { name = name };
                    AssetDatabase.CreateAsset(material, path);
                }
                material.SetColor("_BaseColor", color);
                material.SetFloat("_Smoothness", name.Contains("Window", StringComparison.Ordinal) ? 0.82f : 0.32f);
                material.SetFloat("_Metallic", name.StartsWith("Metal", StringComparison.Ordinal) ? 0.65f : 0f);
                EditorUtility.SetDirty(material);
            }
        }

        private static ItemDefinition CreateInventoryItem(string assetName, string id, string displayName,
            string description, int stackSize, ItemUseEffect effect, float amount)
        {
            string path = $"{ItemRoot}/{assetName}.asset";
            ItemDefinition item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
            if (item == null)
            {
                item = ScriptableObject.CreateInstance<ItemDefinition>();
                AssetDatabase.CreateAsset(item, path);
            }
            item.Configure(id, displayName, description, stackSize, effect, amount);
            EditorUtility.SetDirty(item);
            return item;
        }

        private static Texture2D CreateCausticCookie()
        {
            string path = OceanMaterialRoot + "/CausticCookie.asset";
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null)
                return texture;

            const int size = 64;
            texture = new Texture2D(size, size, TextureFormat.RGBA32, true, true)
            {
                name = "Procedural Caustic Cookie",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            Color[] pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size * Mathf.PI * 2f;
                    float v = y / (float)size * Mathf.PI * 2f;
                    float pattern = Mathf.Abs(Mathf.Sin(u * 1.7f + Mathf.Sin(v * 2.1f)) * Mathf.Cos(v * 1.35f - Mathf.Sin(u * 2.4f)));
                    pattern = Mathf.Pow(pattern, 6f);
                    pixels[y * size + x] = new Color(pattern, pattern, pattern, 1f);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(true, false);
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        private static void CreateOceanTestScene(OceanSettings settings, Material oceanMaterial, Texture2D causticCookie,
            ItemDefinition firstAidKit)
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "OceanTest";

            Material skybox = CreateSkyboxMaterial();
            RenderSettings.skybox = skybox;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.66f, 0.75f);
            RenderSettings.ambientEquatorColor = new Color(0.12f, 0.31f, 0.39f);
            RenderSettings.ambientGroundColor = new Color(0.025f, 0.08f, 0.12f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.56f, 0.72f, 0.78f);
            RenderSettings.fogStartDistance = 500f;
            RenderSettings.fogEndDistance = 1650f;

            GameObject sunObject = new GameObject("Sun");
            sunObject.transform.rotation = Quaternion.Euler(42f, -28f, 0f);
            Light sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.91f, 0.72f);
            sun.intensity = 1.35f;
            sun.shadows = LightShadows.Soft;
            RenderSettings.sun = sun;

            GameObject boatPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{BoatPrefabRoot}/Tidefin.prefab");
            GameObject boat = (GameObject)PrefabUtility.InstantiatePrefab(boatPrefab);
            boat.name = "Boat";
            boat.transform.position = new Vector3(0f, 0.05f, 0f);
            BoatPrefab boatMetadata = boat.GetComponent<BoatPrefab>();
            Transform respawnPoint = boatMetadata != null && boatMetadata.PlayerSpawns.Length > 0
                ? boatMetadata.PlayerSpawns[0]
                : boat.transform;

            GameObject player = new GameObject("Player");
            player.transform.position = respawnPoint.position;
            player.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            CharacterController character = player.AddComponent<CharacterController>();
            character.height = 1.8f;
            character.radius = 0.34f;
            character.center = new Vector3(0f, 0.9f, 0f);
            character.stepOffset = 0.32f;
            character.slopeLimit = 48f;
            character.skinWidth = 0.05f;

            GameObject cameraObject = new GameObject("Player Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.SetParent(player.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.62f, 0f);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.farClipPlane = 1800f;
            camera.fieldOfView = 72f;
            camera.allowHDR = true;
            UniversalAdditionalCameraData cameraData = camera.GetUniversalAdditionalCameraData();
            cameraData.requiresDepthTexture = true;
            cameraData.renderPostProcessing = true;
            cameraObject.AddComponent<AudioListener>();
            SwimAnimationController swimAnimation = CreateSwimArms(cameraObject.transform);
            BoatTestPlayer motor = player.AddComponent<BoatTestPlayer>();
            motor.Configure(cameraObject.transform, swimAnimation);
            FirstPersonBodyVisuals bodyVisuals = player.AddComponent<FirstPersonBodyVisuals>();
            bodyVisuals.Configure(motor, cameraObject.transform);
            PlayerVitals vitals = player.AddComponent<PlayerVitals>();
            vitals.Configure(cameraObject.transform);
            PlayerHealth health = player.AddComponent<PlayerHealth>();
            health.Configure(vitals);
            PlayerDeathController deathController = player.AddComponent<PlayerDeathController>();
            deathController.Configure(health, vitals, motor, character, respawnPoint);
            PlayerInventory inventory = player.AddComponent<PlayerInventory>();
            inventory.Configure(health,
                new PlayerInventory.StarterItem(firstAidKit, 2));

            GameObject ocean = new GameObject("Ocean");
            ocean.AddComponent<MeshFilter>();
            ocean.AddComponent<MeshRenderer>();
            OceanRenderer oceanRenderer = ocean.AddComponent<OceanRenderer>();
            oceanRenderer.Configure(settings, oceanMaterial, cameraObject.transform);

            GameObject causticObject = new GameObject("Underwater Caustic Light");
            causticObject.transform.position = new Vector3(0f, 10f, 0f);
            causticObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Light caustic = causticObject.AddComponent<Light>();
            caustic.type = LightType.Spot;
            caustic.color = new Color(0.28f, 0.82f, 0.92f);
            caustic.intensity = 1.25f;
            caustic.range = 45f;
            caustic.spotAngle = 105f;
            caustic.innerSpotAngle = 75f;
            caustic.shadows = LightShadows.None;
            caustic.cookie = causticCookie;

            GameObject environment = new GameObject("Ocean Environment");
            UnderwaterEnvironment underwater = environment.AddComponent<UnderwaterEnvironment>();
            underwater.Configure(settings, cameraObject.transform, sun, caustic);

            CreateInstructionsCanvas(vitals, health, deathController, inventory);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);

            List<EditorBuildSettingsScene> scenes = new(EditorBuildSettings.scenes);
            if (!scenes.Exists(item => item.path == ScenePath))
                scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static Material CreateSkyboxMaterial()
        {
            string path = OceanMaterialRoot + "/OceanSkybox.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Skybox/Procedural")) { name = "Ocean Skybox" };
                AssetDatabase.CreateAsset(material, path);
            }
            material.SetColor("_SkyTint", new Color(0.38f, 0.65f, 0.82f));
            material.SetColor("_GroundColor", new Color(0.12f, 0.26f, 0.32f));
            material.SetFloat("_AtmosphereThickness", 1.1f);
            material.SetFloat("_Exposure", 1.15f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static SwimAnimationController CreateSwimArms(Transform cameraTransform)
        {
            GameObject animationObject = new GameObject("Swim Animation");
            animationObject.transform.SetParent(cameraTransform, false);
            SwimAnimationController animation = animationObject.AddComponent<SwimAnimationController>();
            Material suitMaterial = AssetDatabase.LoadAssetAtPath<Material>($"{BoatMaterialRoot}/Safety_Orange.mat");

            Transform left = CreateSwimArm(animationObject.transform, "Left Arm", new Vector3(-0.33f, -0.34f, 0.58f), suitMaterial);
            Transform right = CreateSwimArm(animationObject.transform, "Right Arm", new Vector3(0.33f, -0.34f, 0.58f), suitMaterial);
            animation.Configure(left, right);
            return animation;
        }

        private static Transform CreateSwimArm(Transform parent, string name, Vector3 localPosition, Material material)
        {
            GameObject arm = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            arm.name = name;
            arm.transform.SetParent(parent, false);
            arm.transform.localPosition = localPosition;
            arm.transform.localScale = new Vector3(0.095f, 0.34f, 0.095f);
            arm.transform.localRotation = Quaternion.Euler(58f, 0f, name.StartsWith("Left", StringComparison.Ordinal) ? 14f : -14f);
            UnityEngine.Object.DestroyImmediate(arm.GetComponent<Collider>());
            arm.GetComponent<Renderer>().sharedMaterial = material;
            arm.SetActive(false);
            return arm.transform;
        }

        private static void CreateInstructionsCanvas(PlayerVitals vitals, PlayerHealth health,
            PlayerDeathController deathController, PlayerInventory inventory)
        {
            GameObject canvasObject = new GameObject("Test Instructions");
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            canvasObject.AddComponent<GraphicRaycaster>();

            GameObject panelObject = new GameObject("Panel");
            panelObject.transform.SetParent(canvasObject.transform, false);
            Image panel = panelObject.AddComponent<Image>();
            panel.color = new Color(0.015f, 0.045f, 0.065f, 0.72f);
            RectTransform panelRect = panel.rectTransform;
            panelRect.anchorMin = new Vector2(0f, 1f);
            panelRect.anchorMax = new Vector2(0f, 1f);
            panelRect.pivot = new Vector2(0f, 1f);
            panelRect.anchoredPosition = new Vector2(18f, -18f);
            panelRect.sizeDelta = new Vector2(720f, 192f);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(panelObject.transform, false);
            Text text = textObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 24;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleLeft;
            text.text = "OCEAN TEST  •  Tidefin\nWASD move  |  Mouse look  |  Space jump / swim up\nShift or C swim down\nI inventory  |  1–8 select  |  G use item  |  F lamp  |  N vision\nEsc releases cursor  •  Click captures cursor";
            RectTransform textRect = text.rectTransform;
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(18f, 10f);
            textRect.offsetMax = new Vector2(-18f, -10f);

            GameObject vitalsPanelObject = new GameObject("Vitals Panel");
            vitalsPanelObject.transform.SetParent(canvasObject.transform, false);
            Image vitalsPanel = vitalsPanelObject.AddComponent<Image>();
            vitalsPanel.color = new Color(0.015f, 0.045f, 0.065f, 0.72f);
            RectTransform vitalsRect = vitalsPanel.rectTransform;
            vitalsRect.anchorMin = new Vector2(1f, 1f);
            vitalsRect.anchorMax = new Vector2(1f, 1f);
            vitalsRect.pivot = new Vector2(1f, 1f);
            vitalsRect.anchoredPosition = new Vector2(-18f, -18f);
            vitalsRect.sizeDelta = new Vector2(285f, 158f);

            Text healthText = CreateHudText(vitalsPanelObject.transform, "Health", new Vector2(14f, -12f));
            Text oxygenText = CreateHudText(vitalsPanelObject.transform, "Oxygen", new Vector2(14f, -58f));
            Text depthText = CreateHudText(vitalsPanelObject.transform, "Depth", new Vector2(14f, -104f));

            GameObject selectedPanelObject = new GameObject("Selected Item Panel");
            selectedPanelObject.transform.SetParent(canvasObject.transform, false);
            Image selectedPanel = selectedPanelObject.AddComponent<Image>();
            selectedPanel.color = new Color(0.015f, 0.045f, 0.065f, 0.78f);
            RectTransform selectedRect = selectedPanel.rectTransform;
            selectedRect.anchorMin = new Vector2(0f, 0f);
            selectedRect.anchorMax = new Vector2(0f, 0f);
            selectedRect.pivot = new Vector2(0f, 0f);
            selectedRect.anchoredPosition = new Vector2(18f, 18f);
            selectedRect.sizeDelta = new Vector2(650f, 54f);
            Text selectedText = CreatePanelText(selectedPanelObject.transform, "Selected Item", 21, TextAnchor.MiddleLeft);

            GameObject inventoryPanelObject = new GameObject("Inventory Panel");
            inventoryPanelObject.transform.SetParent(canvasObject.transform, false);
            Image inventoryPanel = inventoryPanelObject.AddComponent<Image>();
            inventoryPanel.color = new Color(0.012f, 0.04f, 0.06f, 0.94f);
            RectTransform inventoryRect = inventoryPanel.rectTransform;
            inventoryRect.anchorMin = new Vector2(0.5f, 0.5f);
            inventoryRect.anchorMax = new Vector2(0.5f, 0.5f);
            inventoryRect.pivot = new Vector2(0.5f, 0.5f);
            inventoryRect.sizeDelta = new Vector2(640f, 650f);
            Text inventoryText = CreatePanelText(inventoryPanelObject.transform, "Inventory List", 25, TextAnchor.UpperLeft);

            GameObject deathTextObject = new GameObject("Death Message");
            deathTextObject.transform.SetParent(canvasObject.transform, false);
            Text deathText = deathTextObject.AddComponent<Text>();
            deathText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            deathText.fontSize = 54;
            deathText.fontStyle = FontStyle.Bold;
            deathText.color = new Color(1f, 0.28f, 0.18f);
            deathText.alignment = TextAnchor.MiddleCenter;
            RectTransform deathRect = deathText.rectTransform;
            deathRect.anchorMin = new Vector2(0.5f, 0.5f);
            deathRect.anchorMax = new Vector2(0.5f, 0.5f);
            deathRect.pivot = new Vector2(0.5f, 0.5f);
            deathRect.sizeDelta = new Vector2(760f, 180f);
            deathTextObject.SetActive(false);

            PlayerVitalsHUD hud = vitalsPanelObject.AddComponent<PlayerVitalsHUD>();
            hud.Configure(vitals, health, deathController, healthText, oxygenText, depthText, deathText);
            InventoryHUD inventoryHud = canvasObject.AddComponent<InventoryHUD>();
            inventoryHud.Configure(inventory, inventoryPanelObject, inventoryText, selectedText);
        }

        private static Text CreatePanelText(Transform parent, string name, int fontSize, TextAnchor alignment)
        {
            GameObject textObject = new GameObject(name);
            textObject.transform.SetParent(parent, false);
            Text text = textObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.color = Color.white;
            text.alignment = alignment;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(18f, 14f);
            rect.offsetMax = new Vector2(-18f, -14f);
            return text;
        }

        private static Text CreateHudText(Transform parent, string name, Vector2 anchoredPosition)
        {
            GameObject textObject = new GameObject(name);
            textObject.transform.SetParent(parent, false);
            Text text = textObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = 26;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            text.alignment = TextAnchor.UpperLeft;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = new Vector2(-28f, 40f);
            return text;
        }
    }
}
#endif
