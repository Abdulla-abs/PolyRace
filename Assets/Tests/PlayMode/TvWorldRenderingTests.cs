using System.Collections;
using Game.Performance;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

public class TvWorldRenderingTests
{
    [UnityTest]
    public IEnumerator WorldIsPresentedBeforeNativeHudAndReleasedOnDisable()
    {
        var root = new GameObject("World test", typeof(Camera));
        var hudRoot = new GameObject("Native HUD test", typeof(Camera));
        var marker = GameObject.CreatePrimitive(PrimitiveType.Quad);
        var native = new RenderTexture(1920, 1080, 24);
        var material = new Material(Shader.Find("Unlit/Color"));
        var pixels = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        RenderTexture worldTarget = null;
        Camera presenter = null;
        try
        {
            native.Create();
            var world = root.GetComponent<Camera>();
            world.enabled = false;
            world.cullingMask = 0;
            world.clearFlags = CameraClearFlags.SolidColor;
            world.backgroundColor = Color.blue;
            world.allowHDR = false;
            world.depth = 1;
            var renderer = root.AddComponent<TvWorldRenderer>();
            presenter = root.GetComponentsInChildren<Camera>()[1];
            presenter.enabled = false;
            presenter.targetTexture = native;
            worldTarget = world.targetTexture;
            Assert.That(worldTarget.width, Is.LessThanOrEqualTo(1280));
            Assert.That(worldTarget.height, Is.LessThanOrEqualTo(720));

            var hud = hudRoot.GetComponent<Camera>();
            hud.enabled = false;
            hud.depth = 2;
            hud.cullingMask = 1 << 16;
            hud.clearFlags = CameraClearFlags.Depth;
            hud.orthographic = true;
            hud.orthographicSize = 1;
            hud.targetTexture = native;
            marker.layer = 16;
            marker.transform.position = new Vector3(.7f, .5f, 2);
            marker.transform.localScale = Vector3.one * .3f;
            material.color = Color.red;
            marker.GetComponent<Renderer>().sharedMaterial = material;

            world.Render();
            presenter.Render();
            hud.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = native;
            pixels.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            pixels.Apply();
            RenderTexture.active = previous;
            Color background = pixels.GetPixel(200, 200);
            Color hudPixel = pixels.GetPixel(1338, 810);
            Assert.That(background.b, Is.GreaterThan(.9f), "World must reach the output");
            Assert.That(hudPixel.r, Is.GreaterThan(.9f), "HUD must appear on top of the upscaled world");
            Assert.That(hud.targetTexture.width, Is.EqualTo(1920));
            Assert.That(world.depth, Is.LessThan(presenter.depth));
            Assert.That(presenter.depth, Is.LessThan(hud.depth));

            renderer.enabled = false;
            Assert.That(world.targetTexture, Is.Null);
            Assert.That(worldTarget.IsCreated(), Is.False);
        }
        finally
        {
            Object.Destroy(root);
            Object.Destroy(hudRoot);
            Object.Destroy(marker);
            Object.Destroy(material);
            Object.Destroy(pixels);
            native.Release();
            Object.Destroy(native);
        }
        yield return null;
        Assert.That(worldTarget == null, Is.True, "Released world texture must be destroyed");
        Assert.That(presenter == null, Is.True, "Presenter must be destroyed with its owner");
    }
}
