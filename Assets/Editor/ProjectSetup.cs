using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using Snowstar;

/// <summary>Creates the scene and the assets that cannot be written as text. Safe to run again.</summary>
public static class ProjectSetup
{
    const string ScenePath = "Assets/Village.unity";

    [MenuItem("Snowstar/Rebuild scene and materials")]
    public static void Run()
    {
        Material surface = Material("Surface", "Snowstar/Surface");
        surface.SetTexture("_Colours", Layers("SurfaceColour", true));
        surface.SetTexture("_Normals", Layers("SurfaceNormal", false));
        surface.enableInstancing = true;
        Material outline = Material("Outline", "Snowstar/Outline");
        Material sky = Material("Sky", "Snowstar/Sky");
        Material glow = Material("Glow", "Snowstar/Glow");
        glow.SetColor("_Tint", Color.white * 2);
        Material soft = Material("Soft", "Snowstar/Glow");
        soft.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        Material cone = Material("Cone", "Snowstar/Glow");
        cone.SetFloat("_Cone", 1);
        Material trail = Transparent(Material("Trail", "Universal Render Pipeline/Particles/Unlit"));
        trail.SetColor("_BaseColor", new Color(0.22f, 0.30f, 0.50f, 1));

        var profile = Asset<VolumeProfile>("Look");
        foreach (VolumeComponent c in profile.components) Object.DestroyImmediate(c, true);
        profile.components.Clear();
        var bloom = Add<Bloom>(profile);
        bloom.intensity.Override(1.15f);
        bloom.threshold.Override(0.92f);
        bloom.scatter.Override(0.74f);
        bloom.highQualityFiltering.Override(true);
        var blur = Add<MotionBlur>(profile);
        blur.quality.Override(MotionBlurQuality.High);
        blur.intensity.Override(0.28f);
        blur.clamp.Override(0.035f);
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        pipeline.msaaSampleCount = 4;
        EditorUtility.SetDirty(pipeline);
        Add<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
        Add<Vignette>(profile).intensity.Override(0.3f);
        var colour = Add<ColorAdjustments>(profile);
        colour.saturation.Override(6);
        colour.contrast.Override(2);
        colour.postExposure.Override(0.55f);

        var panel = Asset<PanelSettings>("Panel");
        panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/UI/Theme.tss");
        panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
        panel.referenceResolution = new Vector2Int(1920, 1080);
        panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
        panel.match = 0.5f;
        EditorUtility.SetDirty(panel);

        // Music is read from disk while it plays; unpacked it would take a hundred megabytes.
        foreach (string guid in AssetDatabase.FindAssets("Music_ t:AudioClip", new[] { "Assets/Audio" }))
        {
            var importer = (AudioImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            if (settings.loadType == AudioClipLoadType.Streaming) continue;
            settings.loadType = AudioClipLoadType.Streaming;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var app = new GameObject("Snowstar").AddComponent<App>();
        app.Surface = surface;
        app.Outline = outline;
        app.Sky = sky;
        app.Glow = glow;
        app.Soft = soft;
        app.Cone = cone;
        app.Clips = AssetDatabase.FindAssets("t:AudioClip", new[] { "Assets/Audio" }).Select(g => AssetDatabase.LoadAssetAtPath<AudioClip>(AssetDatabase.GUIDToAssetPath(g))).ToArray();
        app.Trail = trail;
        app.Ink = Material("Ink", "Snowstar/Ink");
        app.Letters = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/BarlowCondensed-SemiBold.ttf");
        app.Look = profile;
        app.Panel = panel;
        app.Layout = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>("Assets/UI/Hud.uxml");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("Setup done");
    }

    /// <summary>The sheets hold 2 x 5 layers; the order is in Paint (MeshBuilder.cs).</summary>
    static Texture Layers(string label, bool colour)
    {
        string path = "Assets/Art/Textures/" + label + ".png";
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        if (importer.textureShape != TextureImporterShape.Texture2DArray)
        {
            var s = new TextureImporterSettings();
            importer.ReadTextureSettings(s);
            s.textureShape = TextureImporterShape.Texture2DArray;
            s.flipbookColumns = 2;
            s.flipbookRows = 5;
            s.sRGBTexture = colour;
            s.mipmapEnabled = true;
            s.wrapMode = TextureWrapMode.Repeat;
            s.aniso = 8;
            s.filterMode = FilterMode.Trilinear;
            importer.SetTextureSettings(s);
            importer.maxTextureSize = 8192;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture>(path);
    }

    static T Add<T>(VolumeProfile profile) where T : VolumeComponent
    {
        T c = profile.Add<T>();
        c.name = typeof(T).Name;
        AssetDatabase.AddObjectToAsset(c, profile);
        return c;
    }

    static T Asset<T>(string label) where T : ScriptableObject
    {
        string path = "Assets/Art/" + label + ".asset";
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (a != null) return a;
        a = ScriptableObject.CreateInstance<T>();
        AssetDatabase.CreateAsset(a, path);
        return a;
    }

    static Material Material(string label, string shaderName)
    {
        string path = "Assets/Art/" + label + ".mat";
        Shader shader = Shader.Find(shaderName);
        if (shader == null) throw new System.InvalidOperationException("Shader not found: " + shaderName);
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.shader = shader;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Transparent(Material m)
    {
        m.SetFloat("_Surface", 1);
        m.SetFloat("_ZWrite", 0);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        return m;
    }
}
