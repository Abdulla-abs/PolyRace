using System;
using System.Reflection;
using Game.Input;
using Game.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using Wpsky.Pose;

public class VirtualPadTests : InputTestFixture
{
    [Test]
    public void RacerUsesMotionWhileButtonsRemainIndependentAndPauseClearsInput()
    {
        var root = new GameObject("Adapter");
        var adapter = root.AddComponent<TvVirtualPadInput>();
        try
        {
            float value;
            Assert.That(adapter.TryReadRacerAction(Game.Input.InputAction.Steer, out value), Is.False);
            SetField(adapter, "<OwnsRacerInput>k__BackingField", true);
            SetField(adapter, "<Connected>k__BackingField", true);
            SetField(adapter, "<Keys>k__BackingField", 1);
            SetField(adapter, "<Hat>k__BackingField", 6);
            SetField(adapter, "<Steering>k__BackingField", .5f);
            Assert.That(adapter.TryReadRacerAction(Game.Input.InputAction.Steer, out value), Is.True);
            Assert.That(value, Is.EqualTo(.5f), "Left menu stick must not override right tilt");
            adapter.TryReadRacerAction(Game.Input.InputAction.Accelerate, out value);
            Assert.That(value, Is.EqualTo(1));
            adapter.TryReadRacerAction(Game.Input.InputAction.Boost, out value);
            Assert.That(value, Is.EqualTo(1));
            SetField(adapter, "<Steering>k__BackingField", 0f);
            adapter.TryReadRacerAction(Game.Input.InputAction.Steer, out value);
            Assert.That(value, Is.Zero, "Invalid tilt must not fall back to the menu stick");
            SetField(adapter, "<Keys>k__BackingField", 2);
            adapter.TryReadRacerAction(Game.Input.InputAction.Accelerate, out value);
            Assert.That(value, Is.Zero);
            adapter.TryReadRacerAction(Game.Input.InputAction.Brake, out value);
            Assert.That(value, Is.EqualTo(1));
            Invoke(adapter, "OnApplicationPause", true);
            Assert.That(adapter.Connected, Is.False);
            Assert.That(adapter.OwnsRacerInput, Is.True, "Disconnect must not resume automatic throttle");
            adapter.TryReadRacerAction(Game.Input.InputAction.Brake, out value);
            Assert.That(value, Is.Zero);
            Assert.That(adapter.Hat, Is.EqualTo(15));
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    [Test]
    public void OriginalUiModuleMovesFocusAndAActivatesSelectedButton()
    {
        var gamepad = InputSystem.AddDevice<Gamepad>();
        var asset = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Resources/InputAsset.inputactions"));
        var events = new GameObject("Events", typeof(EventSystem));
        var module = events.AddComponent<InputSystemUIInputModule>();
        var first = new GameObject("First", typeof(RectTransform), typeof(Button));
        var second = new GameObject("Second", typeof(RectTransform), typeof(Button));
        var firstButton = first.GetComponent<Button>();
        var secondButton = second.GetComponent<Button>();
        var nav = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.Explicit, selectOnRight = secondButton };
        firstButton.navigation = nav;
        module.actionsAsset = asset;
        module.move = InputActionReference.Create(asset.FindAction("UI/Navigate"));
        module.submit = InputActionReference.Create(asset.FindAction("UI/Submit"));
        module.cancel = InputActionReference.Create(asset.FindAction("UI/Cancel"));
        int clicks = 0;
        secondButton.onClick.AddListener(() => clicks++);
        try
        {
            Invoke(events.GetComponent<EventSystem>(), "OnEnable");
            Invoke(events.GetComponent<EventSystem>(), "OnApplicationFocus", true);
            Invoke(module, "OnEnable");
            asset.Enable();
            events.GetComponent<EventSystem>().SetSelectedGameObject(first);
            InputSystem.QueueStateEvent(gamepad, TvVirtualPadInput.BuildState(0, 2));
            InputSystem.Update();
            module.Process();
            Assert.That(events.GetComponent<EventSystem>().currentSelectedGameObject, Is.EqualTo(second));
            InputSystem.QueueStateEvent(gamepad, TvVirtualPadInput.BuildState(1, 15));
            InputSystem.Update();
            module.Process();
            Assert.That(clicks, Is.EqualTo(1));
        }
        finally
        {
            Invoke(module, "OnDisable");
            Invoke(events.GetComponent<EventSystem>(), "OnDisable");
            asset.Disable();
            UnityEngine.Object.DestroyImmediate(events);
            UnityEngine.Object.DestroyImmediate(first);
            UnityEngine.Object.DestroyImmediate(second);
            UnityEngine.Object.DestroyImmediate(asset);
        }
    }
    [TestCase(-45f, -1f)]
    [TestCase(-30f, -1f)]
    [TestCase(-16f, -.5f)]
    [TestCase(-2f, 0f)]
    [TestCase(0f, 0f)]
    [TestCase(2f, 0f)]
    [TestCase(16f, .5f)]
    [TestCase(30f, 1f)]
    [TestCase(45f, 1f)]
    public void MotionMapsClockwiseToRight(float angle, float expected)
    {
        Assert.That(VirtualPadMotion.MapSteering(new MotionFrame(1, true, angle, 1), 2, 30, 1),
            Is.EqualTo(expected).Within(.0001f));
    }

    [Test]
    public void InvalidMotionIsNeutralAndBadParametersAreRejected()
    {
        Assert.That(VirtualPadMotion.MapSteering(new MotionFrame(1, false, 0, 2), 2, 30, 1), Is.Zero);
        Assert.Throws<ArgumentOutOfRangeException>(() => new MotionFrame(1, true, float.NaN, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => VirtualPadMotion.MapSteering(default(MotionFrame), 2, 2, 1));
    }

    [TestCase(0, 0, 1)]
    [TestCase(1, 1, 1)]
    [TestCase(2, 1, 0)]
    [TestCase(3, 1, -1)]
    [TestCase(4, 0, -1)]
    [TestCase(5, -1, -1)]
    [TestCase(6, -1, 0)]
    [TestCase(7, -1, 1)]
    [TestCase(15, 0, 0)]
    public void PhoneStickUsesMenuNavigation(int hat, int x, int y)
    {
        Assert.That(TvVirtualPadInput.BuildState(0, hat).leftStick, Is.EqualTo(new Vector2(x, y)));
    }

    [Test]
    public void ButtonsReachOriginalMenuActionsAndReleaseCleanly()
    {
        var gamepad = InputSystem.AddDevice<Gamepad>();
        var asset = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/Resources/InputAsset.inputactions"));
        try
        {
            asset.Enable();
            int submits = 0, cancels = 0, pauses = 0;
            asset.FindAction("UI/Submit").performed += _ => submits++;
            asset.FindAction("UI/Cancel").performed += _ => cancels++;
            asset.FindAction("Player/PauseToggle").performed += _ => pauses++;
            InputSystem.QueueStateEvent(gamepad, TvVirtualPadInput.BuildState(1, 2));
            InputSystem.Update();
            Assert.That(submits, Is.EqualTo(1));
            Assert.That(asset.FindAction("UI/Navigate").ReadValue<Vector2>().x, Is.GreaterThan(0));
            InputSystem.QueueStateEvent(gamepad, TvVirtualPadInput.BuildState(1, 2));
            InputSystem.Update();
            Assert.That(submits, Is.EqualTo(1), "Held A must not submit again");
            InputSystem.QueueStateEvent(gamepad, TvVirtualPadInput.BuildState(2, 15));
            InputSystem.Update();
            Assert.That(cancels, Is.EqualTo(1));
            Assert.That(gamepad.buttonSouth.isPressed, Is.False);
            InputSystem.QueueStateEvent(gamepad, TvVirtualPadInput.BuildState(1 << 10, 15));
            InputSystem.Update();
            Assert.That(pauses, Is.EqualTo(1));
            InputSystem.QueueStateEvent(gamepad, default(GamepadState));
            InputSystem.Update();
            Assert.That(gamepad.IsPressed(), Is.False);
        }
        finally { asset.Disable(); UnityEngine.Object.DestroyImmediate(asset); }
    }

    [Test]
    public void TiltDoesNotProduceMenuInputOrClearHeldButtons()
    {
        var before = TvVirtualPadInput.BuildState(3, 6);
        VirtualPadMotion.MapSteering(new MotionFrame(1, true, 30, 6), 2, 30, 1);
        var after = TvVirtualPadInput.BuildState(3, 6);
        Assert.That(after.buttons, Is.EqualTo(before.buttons));
        Assert.That(after.leftStick, Is.EqualTo(before.leftStick));
        Assert.That(TvVirtualPadInput.BuildState(0, 15).buttons, Is.Zero);
    }

    [Test]
    public void ExistingButtonFocusHighlightsAndClearsEvenWhilePaused()
    {
        var eventObject = new GameObject("Events", typeof(EventSystem));
        var button = new GameObject("Button", typeof(RectTransform), typeof(Button));
        var textObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(button.transform);
        var text = textObject.GetComponent<Text>();
        text.color = Color.white;
        var animation = button.AddComponent<AnimateButton>();
        SetField(animation, "_text", textObject.GetComponent<RectTransform>());
        var highlight = button.AddComponent<ButtonHighlight>();
        SetField(highlight, "_text", text);
        SetField(highlight, "_highlightColor", Color.yellow);
        float previousScale = Time.timeScale;
        try
        {
            Time.timeScale = 0;
            eventObject.GetComponent<EventSystem>().SetSelectedGameObject(button);
            Assert.That(text.color, Is.EqualTo(Color.yellow));
            eventObject.GetComponent<EventSystem>().SetSelectedGameObject(null);
            Assert.That(text.color, Is.EqualTo(Color.white));
            Assert.That(text.transform.localScale, Is.EqualTo(Vector3.one));
            eventObject.GetComponent<EventSystem>().SetSelectedGameObject(button);
            button.SetActive(false);
            // EditMode does not run MonoBehaviour disable messages automatically.
            Invoke(highlight, "OnDisable");
            Invoke(animation, "OnDisable");
            Assert.That(text.color, Is.EqualTo(Color.white));
            Assert.That(text.transform.localScale, Is.EqualTo(Vector3.one));
        }
        finally
        {
            Time.timeScale = previousScale;
            UnityEngine.Object.DestroyImmediate(button);
            UnityEngine.Object.DestroyImmediate(eventObject);
        }
    }

    static void SetField(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).SetValue(target, value);
    }

    static void Invoke(object target, string name, params object[] args)
    {
        target.GetType().GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(target, args);
    }
}
