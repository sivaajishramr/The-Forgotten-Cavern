using System;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public static class MimicShroomTrapSetup
{
    private const string SpriteSheetPath = "Assets/Sprites/Enemies/MimicShroom/MimicShroom_Ambush_6Frame.png";
    private const string AnimationsFolder = "Assets/Animations/Enemies/MimicShroom";
    private const string IdleClipPath = "Assets/Animations/Enemies/MimicShroom/ShroomMimic_Idle.anim";
    private const string AmbushClipPath = "Assets/Animations/Enemies/MimicShroom/ShroomMimic_Ambush.anim";
    private const string ControllerPath = "Assets/Animations/Enemies/MimicShroom/ShroomMimic_Controller.controller";
    private const string PrefabPath = "Assets/Prefabs/Enemies/MimicShroom/MimicShroomTrap.prefab";

    [MenuItem("Tools/Mimic Shroom Trap/Setup All")]
    public static void SetupAll()
    {
        Sprite[] frames = SliceSpriteSheet();
        if (frames == null || frames.Length < 6)
        {
            Debug.LogError("[MimicShroomTrapSetup] Failed to load 6 sliced frames from " + SpriteSheetPath);
            return;
        }

        AnimatorController controller = CreateAnimationsAndController(frames);
        GameObject prefab = CreateOrUpdatePrefab(frames[0], controller);
        PlaceInActiveSceneIfMissing(prefab);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[MimicShroomTrapSetup] Completed 6-frame slicing, 60fps AnimatorController, prefab, and scene placement.");
    }

    private static Sprite[] SliceSpriteSheet()
    {
        var importer = AssetImporter.GetAtPath(SpriteSheetPath) as TextureImporter;
        if (importer == null)
        {
            Debug.LogError("[MimicShroomTrapSetup] TextureImporter not found at " + SpriteSheetPath);
            return null;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Multiple;
        importer.spritePixelsPerUnit = 200f;
        importer.filterMode = FilterMode.Bilinear;

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        var dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
        if (dataProvider == null)
        {
            Debug.LogError("[MimicShroomTrapSetup] ISpriteEditorDataProvider not available.");
            return null;
        }

        dataProvider.InitSpriteEditorDataProvider();

        // 2720x1530 sheet; all 6 frames share bottom baseline y=506 (Unity bottom-up)
        var rects = new[]
        {
            new SpriteRect
            {
                name = "ShroomMimic_0_Disguised",
                rect = new Rect(40, 506, 394, 365),
                alignment = SpriteAlignment.BottomCenter,
                pivot = new Vector2(0.5f, 0f),
                spriteID = GUID.Generate()
            },
            new SpriteRect
            {
                name = "ShroomMimic_1_Telegraph",
                rect = new Rect(468, 506, 420, 390),
                alignment = SpriteAlignment.BottomCenter,
                pivot = new Vector2(0.5f, 0f),
                spriteID = GUID.Generate()
            },
            new SpriteRect
            {
                name = "ShroomMimic_2_Rearing",
                rect = new Rect(908, 506, 440, 445),
                alignment = SpriteAlignment.BottomCenter,
                pivot = new Vector2(0.5f, 0f),
                spriteID = GUID.Generate()
            },
            new SpriteRect
            {
                name = "ShroomMimic_3_SwingLunge",
                rect = new Rect(1360, 506, 461, 518),
                alignment = SpriteAlignment.BottomCenter,
                pivot = new Vector2(0.5f, 0f),
                spriteID = GUID.Generate()
            },
            new SpriteRect
            {
                name = "ShroomMimic_4_Chomp",
                rect = new Rect(1821, 506, 435, 460),
                alignment = SpriteAlignment.BottomCenter,
                pivot = new Vector2(0.5f, 0f),
                spriteID = GUID.Generate()
            },
            new SpriteRect
            {
                name = "ShroomMimic_5_Recover",
                rect = new Rect(2256, 506, 436, 385),
                alignment = SpriteAlignment.BottomCenter,
                pivot = new Vector2(0.5f, 0f),
                spriteID = GUID.Generate()
            }
        };

        dataProvider.SetSpriteRects(rects);
        dataProvider.Apply();

        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();

        UnityEngine.Object[] loaded = AssetDatabase.LoadAllAssetsAtPath(SpriteSheetPath);
        var ordered = new Sprite[6];
        string[] expectedNames =
        {
            "ShroomMimic_0_Disguised",
            "ShroomMimic_1_Telegraph",
            "ShroomMimic_2_Rearing",
            "ShroomMimic_3_SwingLunge",
            "ShroomMimic_4_Chomp",
            "ShroomMimic_5_Recover"
        };

        foreach (UnityEngine.Object obj in loaded)
        {
            if (obj is Sprite sprite)
            {
                int idx = Array.IndexOf(expectedNames, sprite.name);
                if (idx >= 0)
                {
                    ordered[idx] = sprite;
                }
            }
        }

        return ordered;
    }

    private static AnimatorController CreateAnimationsAndController(Sprite[] frames)
    {
        if (!AssetDatabase.IsValidFolder(AnimationsFolder))
        {
            AssetDatabase.CreateFolder("Assets", "Animations");
        }

        var spriteBinding = EditorCurveBinding.PPtrCurve(string.Empty, typeof(SpriteRenderer), "m_Sprite");

        // 1. Idle clip (looping Frame 0)
        AnimationClip idleClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath);
        if (idleClip == null)
        {
            idleClip = new AnimationClip { frameRate = 60f };
            AssetDatabase.CreateAsset(idleClip, IdleClipPath);
        }
        else
        {
            idleClip.frameRate = 60f;
        }

        AnimationUtility.SetObjectReferenceCurve(idleClip, spriteBinding, new[]
        {
            new ObjectReferenceKeyframe { time = 0f, value = frames[0] }
        });
        SetClipLooping(idleClip, true);
        EditorUtility.SetDirty(idleClip);

        // 2. ShroomMimic_Ambush clip (60fps: 0:00 -> 0:15 -> 0:22 -> 0:32 -> 0:42 -> 1:00)
        AnimationClip ambushClip = AssetDatabase.LoadAssetAtPath<AnimationClip>(AmbushClipPath);
        if (ambushClip == null)
        {
            ambushClip = new AnimationClip { frameRate = 60f };
            AssetDatabase.CreateAsset(ambushClip, AmbushClipPath);
        }
        else
        {
            ambushClip.frameRate = 60f;
        }

        const float fps = 60f;
        AnimationUtility.SetObjectReferenceCurve(ambushClip, spriteBinding, new[]
        {
            new ObjectReferenceKeyframe { time = 0f / fps, value = frames[0] },
            new ObjectReferenceKeyframe { time = 1f / fps, value = frames[1] },
            new ObjectReferenceKeyframe { time = 15f / fps, value = frames[2] },
            new ObjectReferenceKeyframe { time = 22f / fps, value = frames[3] },
            new ObjectReferenceKeyframe { time = 32f / fps, value = frames[4] },
            new ObjectReferenceKeyframe { time = 42f / fps, value = frames[5] },
            new ObjectReferenceKeyframe { time = 60f / fps, value = frames[5] }
        });
        SetClipLooping(ambushClip, false);
        EditorUtility.SetDirty(ambushClip);

        // 3. ShroomMimic_Controller
        if (File.Exists(ControllerPath))
        {
            AssetDatabase.DeleteAsset(ControllerPath);
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
        controller.AddParameter("TriggerAmbush", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine sm = controller.layers[0].stateMachine;
        AnimatorState idleState = sm.AddState("Idle");
        idleState.motion = idleClip;
        sm.defaultState = idleState;

        AnimatorState ambushState = sm.AddState("ShroomMimic_Ambush");
        ambushState.motion = ambushClip;

        AnimatorStateTransition toAmbush = idleState.AddTransition(ambushState);
        toAmbush.hasExitTime = false;
        toAmbush.duration = 0f;
        toAmbush.AddCondition(AnimatorConditionMode.If, 0f, "TriggerAmbush");

        EditorUtility.SetDirty(controller);
        return controller;
    }

    private static void SetClipLooping(AnimationClip clip, bool loop)
    {
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
    }

    private static GameObject CreateOrUpdatePrefab(Sprite defaultSprite, AnimatorController controller)
    {
        var tempGo = new GameObject("MimicShroomTrap");
        var sr = tempGo.AddComponent<SpriteRenderer>();
        sr.sprite = defaultSprite;
        sr.sortingOrder = 1;

        var animator = tempGo.AddComponent<Animator>();
        animator.runtimeAnimatorController = controller;

        // Forward ambush trigger zone covering mushroom + outward swing
        var col = tempGo.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(2.1f, 1.9f);
        col.offset = new Vector2(0.35f, 0.95f);

        ParticleSystem sporePs = CreateSporeParticles(tempGo.transform);
        var trap = tempGo.AddComponent<MimicShroomTrap>();

        var so = new SerializedObject(trap);
        so.FindProperty("sporeParticles").objectReferenceValue = sporePs;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(tempGo, PrefabPath);
        UnityEngine.Object.DestroyImmediate(tempGo);
        return prefab;
    }

    private static ParticleSystem CreateSporeParticles(Transform parent)
    {
        var psGo = new GameObject("CyanSporeBurst");
        psGo.transform.SetParent(parent, false);
        psGo.transform.localPosition = new Vector3(0.45f, 1.05f, 0f);

        var ps = psGo.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.6f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 4.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.18f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.173f, 0.910f, 0.961f, 1f),
            new Color(0.878f, 0.980f, 1.000f, 1f));
        main.gravityModifier = 0.35f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.25f;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.878f, 0.980f, 1.000f), 0f),
                new GradientColorKey(new Color(0.173f, 0.910f, 0.961f), 0.4f),
                new GradientColorKey(new Color(0.10f, 0.65f, 0.75f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0.85f, 0.5f),
                new GradientAlphaKey(0f, 1f)
            });
        colorOverLifetime.color = new ParticleSystem.MinMaxGradient(grad);

        var psRenderer = psGo.GetComponent<ParticleSystemRenderer>();
        if (psRenderer != null)
        {
            psRenderer.sortingOrder = 5;
            Material shardMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/VFX/MagicBoltShardMat.mat");
            if (shardMat != null)
            {
                psRenderer.sharedMaterial = shardMat;
            }
        }

        return ps;
    }

    private static void PlaceInActiveSceneIfMissing(GameObject prefab)
    {
        if (GameObject.Find("MimicShroomTrap") != null)
        {
            return;
        }

        GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
        {
            return;
        }

        GameObject enemiesParent = GameObject.Find("Enemies");
        if (enemiesParent != null)
        {
            instance.transform.SetParent(enemiesParent.transform, false);
        }

        instance.transform.position = new Vector3(12f, -2.15f, 0f);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        EditorSceneManager.SaveOpenScenes();
    }
}
