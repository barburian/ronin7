using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Ronin7.Core;
using Ronin7.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace Ronin7.Tests.PlayMode
{
    /// <summary>Beta B1: the real rig movement, driven by a virtual gamepad, keeps its pace while the enemies are slowed.</summary>
    public class PlayerClockTests
    {
        private const BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic;
        private GameObject rig, floor;
        private InputActionAsset actions;
        private Gamepad pad;
        private InputSettings.BackgroundBehavior background;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode editorInput;
#endif

        [SetUp]
        public void SetUp()
        {
            background = InputSystem.settings.backgroundBehavior;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            editorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            pad = InputSystem.AddDevice<Gamepad>();
            floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.position = new Vector3(0f, 499.5f, 0f);
            floor.transform.localScale = new Vector3(60f, 1f, 60f);

            rig = new GameObject("rig");
            rig.SetActive(false);
            rig.transform.position = new Vector3(0f, 500.05f, 0f);
            rig.AddComponent<CharacterController>().minMoveDistance = 0f; // the test may run at a very high frame rate
            var head = new GameObject("head").transform;
            head.SetParent(rig.transform, false);
            head.localPosition = new Vector3(0f, 1.6f, 0f);
            var loco = rig.AddComponent<ContinuousLocomotion>();
            actions = ScriptableObject.CreateInstance<InputActionAsset>();
            var map = actions.AddActionMap("test");
            Set(loco, "cameraTransform", head);
            Set(loco, "useComfortVignette", false);
            Set(loco, "moveAction", InputActionReference.Create(map.AddAction("move", InputActionType.Value, "<Gamepad>/leftStick")));
            Set(loco, "jumpAction", InputActionReference.Create(map.AddAction("jump", InputActionType.Button, "<Gamepad>/buttonSouth")));
            rig.SetActive(true);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (TimeScaleChannel c in System.Enum.GetValues(typeof(TimeScaleChannel))) TimeScaleArbiter.ClearRequest(c);
            Object.Destroy(rig);
            Object.Destroy(floor);
            Object.Destroy(actions);
            InputSystem.RemoveDevice(pad);
            InputSystem.settings.backgroundBehavior = background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = editorInput;
#endif
        }

        private static void Set(ContinuousLocomotion l, string field, object value) => typeof(ContinuousLocomotion).GetField(field, F).SetValue(l, value);

        private void Pad(Vector2 stick, bool jump = false) =>
            InputSystem.QueueStateEvent(pad, (jump ? new GamepadState(GamepadButton.South) : new GamepadState()).WithStick(stick));

        private float walked, jumped, airSeconds;

        private IEnumerator Measure()
        {
            yield return new WaitForSecondsRealtime(0.4f);
            Vector3 from = rig.transform.position;
            float start = Time.unscaledTime;
            Pad(Vector2.up);
            while (Time.unscaledTime - start < 0.8f) yield return null;
            walked = Vector3.ProjectOnPlane(rig.transform.position - from, Vector3.up).magnitude / (Time.unscaledTime - start);
            Pad(Vector2.zero);
            yield return new WaitForSecondsRealtime(0.4f);

            float ground = rig.transform.position.y;
            jumped = airSeconds = 0f;
            start = Time.unscaledTime;
            Pad(Vector2.zero, jump: true);
            while (Time.unscaledTime - start < 1.6f)
            {
                yield return null;
                float h = rig.transform.position.y - ground;
                jumped = Mathf.Max(jumped, h);
                if (jumped > 0.2f && h < 0.02f) { airSeconds = Time.unscaledTime - start; break; }
            }
            Pad(Vector2.zero);
        }

        [UnityTest]
        public IEnumerator WalkAndJump_AreTheSame_WithAndWithoutEachEnemySlow()
        {
            yield return Measure();
            float walk = walked, jump = jumped, air = airSeconds;
            Assert.Greater(walk, 1.5f, "the virtual stick drives the rig");
            Assert.Greater(jump, 0.6f, "the virtual button jumps");
            foreach (var channel in new[] { TimeScaleChannel.Overdrive, TimeScaleChannel.Zanshin })
            {
                TimeScaleArbiter.SetRequest(channel, 0.3f);
                yield return Measure();
                Assert.AreEqual(0.3f, Time.timeScale, 1e-4f, "the world stayed slow the whole time");
                TimeScaleArbiter.ClearRequest(channel);
                Assert.AreEqual(walk, walked, walk * 0.1f, channel + " walk speed");
                Assert.AreEqual(jump, jumped, jump * 0.1f, channel + " jump height");
                Assert.AreEqual(air, airSeconds, air * 0.15f, channel + " time in the air");
            }
        }

        [UnityTest]
        public IEnumerator Paused_ThePlayerDoesNotMove_EvenDuringASlow()
        {
            yield return new WaitForSecondsRealtime(0.4f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Overdrive, 0.3f);
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Pause, 0f);
            yield return null;
            Vector3 from = rig.transform.position;
            float clock = TimeScaleArbiter.PlayerTime;
            Pad(Vector2.up);
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(0f, (rig.transform.position - from).magnitude, 1e-4f);
            Assert.AreEqual(clock, TimeScaleArbiter.PlayerTime, 1e-4f, "the player's timers wait too");
        }

        [UnityTest]
        public IEnumerator PlayerTime_KeepsRealPaceThroughASlow_AndNeverRunsBack()
        {
            float player = TimeScaleArbiter.PlayerTime, real = Time.unscaledTime, last = player;
            TimeScaleArbiter.SetRequest(TimeScaleChannel.Zanshin, 0.3f);
            while (Time.unscaledTime - real < 0.5f)
            {
                yield return null;
                Assert.GreaterOrEqual(TimeScaleArbiter.PlayerTime, last);
                last = TimeScaleArbiter.PlayerTime;
            }
            TimeScaleArbiter.ClearRequest(TimeScaleChannel.Zanshin);
            Assert.GreaterOrEqual(TimeScaleArbiter.PlayerTime, last - 1e-4f);
            Assert.AreEqual(Time.unscaledTime - real, TimeScaleArbiter.PlayerTime - player, 0.02f);
        }
    }

    internal static class GamepadStateExtensions
    {
        public static GamepadState WithStick(this GamepadState s, Vector2 stick) { s.leftStick = stick; return s; }
    }
}
