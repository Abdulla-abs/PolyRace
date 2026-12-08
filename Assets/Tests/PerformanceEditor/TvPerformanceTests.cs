using Game.Performance;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.PostProcessing;

public class TvPerformanceTests
{
    [TestCase("Mali-G52", TvPerformanceMode.Optimized)]
    [TestCase("ARM Mali-G52 MC1", TvPerformanceMode.Optimized)]
    [TestCase("Mali-G520", TvPerformanceMode.Baseline)]
    [TestCase("Mali-G57", TvPerformanceMode.Baseline)]
    [TestCase("Adreno (TM) 640", TvPerformanceMode.Baseline)]
    [TestCase(null, TvPerformanceMode.Baseline)]
    public void AutomaticPolicyOnlyOptsInVerifiedGpuFamily(string gpu, TvPerformanceMode expected)
    {
        Assert.That(TvPerformance.SelectMode(gpu, null), Is.EqualTo(expected));
    }

    [TestCase("baseline", TvPerformanceMode.Baseline)]
    [TestCase("effects", TvPerformanceMode.Effects)]
    [TestCase("optimized", TvPerformanceMode.Optimized)]
    public void DiagnosticModesAllowControlledComparison(string mode, TvPerformanceMode expected)
    {
        Assert.That(TvPerformance.SelectMode("Mali-G52", mode), Is.EqualTo(expected));
    }

    [TestCase(1920, 1080, 1280, 720)]
    [TestCase(3840, 2160, 1280, 720)]
    [TestCase(1280, 720, 1280, 720)]
    [TestCase(960, 540, 960, 540)]
    [TestCase(1024, 768, 960, 720)]
    [TestCase(0, 0, 1, 1)]
    public void WorldResolutionPreservesAspectRatioAndDoesNotUpscale(int width, int height, int x, int y)
    {
        Assert.That(TvWorldRenderer.RenderSize(width, height), Is.EqualTo(new Vector2Int(x, y)));
    }

    [Test]
    public void OverridesKeepAuthoredProfileAndBloomAppearanceParametersIntact()
    {
        var original = AssetDatabase.LoadAssetAtPath<PostProcessProfile>("Assets/Resources/Main Camera Profile.asset");
        var profile = TvPerformance.CreateEffectOverrides();
        try
        {
            AmbientOcclusion ao;
            ChromaticAberration chromatic;
            Bloom bloom;
            Assert.That(profile.TryGetSettings(out ao), Is.True);
            Assert.That(ao.enabled.overrideState && !ao.enabled.value, Is.True);
            Assert.That(profile.TryGetSettings(out chromatic), Is.True);
            Assert.That(chromatic.enabled.overrideState && !chromatic.enabled.value, Is.True);
            Assert.That(profile.TryGetSettings(out bloom), Is.True);
            Assert.That(bloom.fastMode.overrideState && bloom.fastMode.value, Is.True);
            Assert.That(bloom.intensity.overrideState || bloom.color.overrideState || bloom.enabled.overrideState, Is.False);
            original.TryGetSettings(out bloom);
            Assert.That(bloom.intensity.value, Is.EqualTo(3));
            Assert.That(bloom.fastMode.value, Is.False);
            original.TryGetSettings(out ao);
            Assert.That(ao.enabled.value, Is.True);
        }
        finally
        {
            foreach (var setting in profile.settings) Object.DestroyImmediate(setting);
            Object.DestroyImmediate(profile);
        }
    }

    [Test]
    public void HudAndAuthoredRenderTexturesAreNeverScaled()
    {
        var root = new GameObject("Test camera", typeof(Camera));
        var authored = new RenderTexture(64, 64, 0);
        try
        {
            var camera = root.GetComponent<Camera>();
            camera.cullingMask = ~(1 << 16);
            Assert.That(TvPerformance.CanScaleWorld(camera), Is.True);
            camera.cullingMask = 1 << 16;
            Assert.That(TvPerformance.CanScaleWorld(camera), Is.False);
            camera.cullingMask = ~(1 << 16);
            camera.targetTexture = authored;
            Assert.That(TvPerformance.CanScaleWorld(camera), Is.False);
        }
        finally
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(authored);
        }
    }
}
