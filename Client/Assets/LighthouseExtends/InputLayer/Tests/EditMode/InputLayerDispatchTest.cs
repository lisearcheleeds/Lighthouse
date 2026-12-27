using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using VContainer;
using Object = UnityEngine.Object;

namespace LighthouseExtends.InputLayer.Tests.EditMode
{
    /// <summary>
    /// Presses the keys of a virtual keyboard, and compares which layers were called with what.
    /// </summary>
    public class InputLayerDispatchTest : InputTestFixture
    {
        readonly List<string> calls = new();

        InputActionAsset asset;
        InputActionMap sceneMap;
        InputActionMap gameMap;
        InputAction back;
        InputAction menu;
        InputAction skip;
        InputAction move;
        IInputLayerController controller;
        bool isBlocked;

        KeyControl BackKey => Keyboard.current.escapeKey;
        KeyControl MenuKey => Keyboard.current.mKey;
        KeyControl SkipKey => Keyboard.current.spaceKey;
        KeyControl MoveKey => Keyboard.current.wKey;

        public override void Setup()
        {
            base.Setup();

            InputSystem.AddDevice<Keyboard>();
            asset = ScriptableObject.CreateInstance<InputActionAsset>();
            sceneMap = asset.AddActionMap("Scene");
            back = sceneMap.AddAction("Back", InputActionType.Button, "<Keyboard>/escape");
            menu = sceneMap.AddAction("Menu", InputActionType.Button, "<Keyboard>/m");
            gameMap = asset.AddActionMap("Game");
            skip = gameMap.AddAction("Skip", InputActionType.Button, "<Keyboard>/space");
            move = gameMap.AddAction("Move", InputActionType.Value, "<Keyboard>/w");

            calls.Clear();
            isBlocked = false;
            controller = new InputLayerController(asset, () => isBlocked);
        }

        public override void TearDown()
        {
            controller.Dispose();
            Object.DestroyImmediate(asset);

            base.TearDown();
        }

        [Test]
        public void Press_GoesFromTheTopDownward()
        {
            Push("lower");
            Push("upper");

            PressAndRelease(BackKey);

            AssertCalls(
                "upper started Back", "lower started Back",
                "upper performed Back", "lower performed Back",
                "upper canceled Back", "lower canceled Back");
        }

        [Test]
        public void Press_StopsAtTheLayerThatConsumesItOrBlocksAllInput([Values] bool consumes)
        {
            Push("lower");
            Stop(Push("upper"), consumes);

            PressAndRelease(BackKey);

            AssertCalls("upper started Back", "upper performed Back", "upper canceled Back");
        }

        // Like most layers do it: only performed is consumed.
        [Test]
        public void Performed_ThatIsConsumed_DoesNotReachTheLayerThatReceivedStarted()
        {
            Push("lower");
            var upper = Push("upper");
            upper.Performed = () => upper.Consumes = true;
            upper.Canceled = () => upper.Consumes = false;

            PressAndRelease(BackKey);

            AssertCalls("upper started Back", "lower started Back", "upper performed Back", "upper canceled Back", "lower canceled Back");
        }

        [Test]
        public void Exception_OfALayer_IsLogged_AndTheNextLayerIsCalled()
        {
            Push("lower");
            Push("upper").Performed = () => throw new Exception("The layer fails.");
            LogAssert.Expect(LogType.Exception, new Regex("The layer fails."));

            Press(BackKey);

            AssertCalls("upper started Back", "lower started Back", "upper performed Back", "lower performed Back");
        }

        [Test]
        public void Canceled_ReachesTheLayerThatReceivedThePress_AlthoughAnUpperLayerStopsIt([Values] bool consumes)
        {
            Push("lower");
            Press(BackKey);
            Stop(Push("upper"), consumes);

            calls.Clear();
            Release(BackKey);

            AssertCalls("upper canceled Back", "lower canceled Back");
        }

        [Test]
        public void Canceled_BelowAStop_ReachesOnlyTheLayersThatReceivedThePress()
        {
            Push("lower");
            PressAndRelease(BackKey);
            Stop(Push("middle"), true);
            Press(BackKey);
            Stop(Push("upper"), true);

            calls.Clear();
            Release(BackKey);

            AssertCalls("upper canceled Back", "middle canceled Back");
        }

        [Test]
        public void Canceled_IsNotSentToALayerThatHasBeenPopped()
        {
            Push("lower");
            var upper = Push("upper");
            Press(BackKey);
            controller.PopLayer(upper);

            calls.Clear();
            Release(BackKey);

            AssertCalls("lower canceled Back");
        }

        [Test]
        public void PopLayer_DuringAPress_LetsTheLayersBelowReceiveIt()
        {
            Push("lower", gameMap);
            var upper = Push("upper", gameMap);
            upper.Performed = () => controller.PopLayer(upper);

            Press(SkipKey);

            AssertCalls("upper started Skip", "lower started Skip", "upper performed Skip", "lower performed Skip");
            Assert.That(skip.enabled, Is.True);
        }

        [Test]
        public void PopLayer_OfALayerBelow_DuringAPress_LeavesItOut()
        {
            Push("lower");
            var middle = Push("middle");
            middle.BlocksAllInput = true;
            Push("upper").Started = () => controller.PopLayer(middle);

            Press(BackKey);

            AssertCalls("upper started Back", "lower started Back", "upper performed Back", "lower performed Back");
        }

        // The layer can go on with a rebinding of the action, for example, which has to be disabled for that.
        [Test]
        public void PopLayer_OfTheOnlyLayerWithTheAction_DuringAPress_EndsThePressAtOnce()
        {
            Push("lower");
            var middle = Push("middle", gameMap);
            Push("upper");
            var isEnabledAfterThat = true;
            middle.Performed = () =>
            {
                controller.PopLayer(middle);
                isEnabledAfterThat = skip.enabled;
            };

            Press(SkipKey);

            Assert.That(isEnabledAfterThat, Is.False);
            AssertCalls(
                "upper started Skip", "middle started Skip", "lower started Skip",
                "upper performed Skip", "middle performed Skip",
                "upper canceled Skip", "lower canceled Skip");
        }

        [Test]
        public void PopLayer_DuringTheRelease_LetsTheLayersBelowReceiveIt([Values] bool isActionUsedBelow)
        {
            Push("lower", isActionUsedBelow ? gameMap : sceneMap);
            var middle = Push("middle", gameMap);
            Push("upper");
            var isEnabledAfterThat = !isActionUsedBelow;
            middle.Canceled = () =>
            {
                controller.PopLayer(middle);
                isEnabledAfterThat = skip.enabled;
            };

            PressAndRelease(SkipKey);

            AssertCalls(
                "upper started Skip", "middle started Skip", "lower started Skip",
                "upper performed Skip", "middle performed Skip", "lower performed Skip",
                "upper canceled Skip", "middle canceled Skip", "lower canceled Skip");
            Assert.That(isEnabledAfterThat, Is.EqualTo(isActionUsedBelow));
            Assert.That(skip.enabled, Is.EqualTo(isActionUsedBelow));
        }

        [Test]
        public void PopLayer_OfALayerBelow_DuringTheRelease_LeavesItOut()
        {
            var lower = Push("lower");
            Push("middle").Canceled = () => controller.PopLayer(lower);
            Press(BackKey);
            Push("upper").Consumes = true;

            calls.Clear();
            Release(BackKey);

            AssertCalls("upper canceled Back", "middle canceled Back");
        }

        [Test]
        public void PopLayer_WhileTheKeyIsHeld_SendsCanceledOnce()
        {
            Push("lower");
            var upper = Push("upper", gameMap);
            PressAndRelease(SkipKey);
            Press(SkipKey);

            calls.Clear();
            controller.PopLayer(upper);

            AssertCalls("lower canceled Skip");
        }

        // For example, the EventSystem uses the same map.
        [Test]
        public void PopLayer_DuringTheRelease_AndEnablingTheMapByHand_LeavesItEnabled()
        {
            Push("lower");
            var upper = Push("upper", gameMap);
            upper.Canceled = () =>
            {
                controller.PopLayer(upper);
                gameMap.Enable();
            };

            PressAndRelease(SkipKey);
            Assert.That(gameMap.enabled, Is.True);

            calls.Clear();
            PressAndRelease(SkipKey);
            AssertCalls("lower started Skip", "lower performed Skip", "lower canceled Skip");
        }

        [Test]
        public void DisablingTheActionByHand_DuringAPress_LetsTheLayersBelowReceiveIt()
        {
            Push("lower");
            Push("upper").Performed = () => back.Disable();

            Press(BackKey);

            AssertCalls(
                "upper started Back", "lower started Back",
                "upper performed Back", "upper canceled Back", "lower canceled Back", "lower performed Back in Disabled");
        }

        // The callbacks that the product has added before the controller was created come first.
        [Test]
        public void DisablingTheActionByHand_BeforeTheLayersAreCalled_DoesNotChangeTheirMethod()
        {
            back.performed += _ => back.Disable();
            controller = new InputLayerController(asset, () => isBlocked);
            Push("lower");
            Push("upper");

            Press(BackKey);

            AssertCalls(
                "upper started Back", "lower started Back",
                "upper canceled Back", "lower canceled Back",
                "upper performed Back in Disabled", "lower performed Back in Disabled");
        }

        [Test]
        public void DisablingTheActionByHand_DuringTheRelease_LetsTheLayersBelowReceiveIt()
        {
            Push("lower");
            Push("upper").Canceled = () => back.Disable();

            PressAndRelease(BackKey);

            AssertCalls(
                "upper started Back", "lower started Back",
                "upper performed Back", "lower performed Back",
                "upper canceled Back", "lower canceled Back in Disabled");
        }

        // For example, the player aims while walking. The new layer has to learn that the key for walking is held.
        [Test]
        public void ReplacingALayer_WhileItIsCalled_StartsTheValuesThatAreHeldAgain([Values] bool isReleased, [Values] bool hasTheSameActions)
        {
            var layer = Push("old", gameMap);
            Press(MoveKey);
            if (isReleased)
            {
                Press(SkipKey);
                layer.Canceled = Replace;
                Release(SkipKey);
            }
            else
            {
                layer.Performed = Replace;
                layer.Consumes = true;
                Press(SkipKey);
            }

            InputSystem.Update();
            AssertCalls(hasTheSameActions ? new[] { "new started Move", "new performed Move" } : Array.Empty<string>());
            Assert.That(move.enabled, Is.EqualTo(hasTheSameActions));
            Assert.That(skip.enabled, Is.EqualTo(hasTheSameActions));

            void Replace()
            {
                controller.PopLayer(layer);
                Push("new", hasTheSameActions ? gameMap : sceneMap);
                calls.Clear();
            }
        }

        // A map counts its enabled actions, and the Input System leaves out a map without any when a device is added or removed.
        [Test]
        public void PopLayer_OfAllLayersWithTheAction_WhileOneIsCalled_DisablesItOnce([Values] bool isReleased)
        {
            for (var i = 0; i < 3; i++)
            {
                var lower = Push("lower", gameMap);
                var upper = Push("upper", gameMap);
                upper.Consumes = true;
                Action pop = () =>
                {
                    controller.PopLayer(upper);
                    controller.PopLayer(lower);
                };
                if (isReleased)
                {
                    upper.Canceled = pop;
                }
                else
                {
                    upper.Performed = pop;
                }

                PressAndRelease(SkipKey);
                Assert.That(gameMap.enabled, Is.False);
            }

            Push("later", gameMap);
            Assert.That(gameMap.enabled, Is.True);
        }

        [Test]
        public void PushLayer_DuringAPress_DoesNotSendItToTheNewLayer()
        {
            Push("lower");
            var upper = Push("upper");
            upper.Started = () =>
            {
                upper.Started = null;
                Push("above", sceneMap, 1);
                Push("below", sceneMap, -1);
            };

            Press(BackKey);

            AssertCalls(
                "upper started Back", "lower started Back",
                "above performed Back", "upper performed Back", "lower performed Back", "below performed Back");
        }

        [Test]
        public void WhileBlocked_APressIsIgnoredWithItsRelease([Values] bool isReleasedLater)
        {
            Push("layer");
            isBlocked = true;
            Press(BackKey);
            isBlocked = !isReleasedLater;
            Release(BackKey);
            AssertCalls();

            // The next press is a normal one again: a layer that is pushed before the release receives canceled too.
            isBlocked = false;
            Press(BackKey);
            Push("later");
            Release(BackKey);
            AssertCalls("layer started Back", "layer performed Back", "later canceled Back", "layer canceled Back");
        }

        // The button does not go back to zero. That is also how an old trigger rests.
        [Test]
        public void WhileBlocked_APressOfAnAnalogButton_IsIgnoredUntilItIsReleased([Values(null, "press", "press(behavior=2)")] string interactions)
        {
            var trigger = InputSystem.AddDevice<Gamepad>().leftTrigger;
            PushWithAction(InputActionType.Button, "<Gamepad>/leftTrigger", interactions);
            isBlocked = true;
            Set(trigger, 1);
            isBlocked = false;
            Set(trigger, 0.8f);
            Set(trigger, 0.1f);
            Assert.That(calls, Has.No.Member("layer performed Use"));

            Set(trigger, 1);
            Assert.That(calls, Has.Member("layer performed Use"));
        }

        [Test]
        public void WhileBlocked_AnAnalogButtonIsTouched_AndItsPressAfterThatIsReceived()
        {
            var trigger = InputSystem.AddDevice<Gamepad>().leftTrigger;
            PushWithAction(InputActionType.Button, "<Gamepad>/leftTrigger");
            isBlocked = true;
            Set(trigger, 0.1f);
            isBlocked = false;
            Set(trigger, 1);

            AssertCalls("layer performed Use");
        }

        [Test]
        public void WhileBlocked_AnAnalogButtonIsPressedAndReleased_AndItsNextTouchIsReceived()
        {
            var trigger = InputSystem.AddDevice<Gamepad>().leftTrigger;
            PushWithAction(InputActionType.Button, "<Gamepad>/leftTrigger");
            isBlocked = true;
            Set(trigger, 1);
            Set(trigger, 0);
            isBlocked = false;
            Set(trigger, 0.1f);

            AssertCalls("layer started Use");
        }

        // A scene transition replaces the layers while the input is blocked.
        [Test]
        public void WhileBlocked_APressIsIgnoredUntilItIsReleased_AlsoByTheLayersThatArePushedMeanwhile()
        {
            Push("old", gameMap);
            isBlocked = true;
            Press(SkipKey);
            controller.PopLayer();
            Push("new", gameMap);
            isBlocked = false;
            Release(SkipKey);
            AssertCalls();

            Press(SkipKey);
            AssertCalls("new started Skip", "new performed Skip");
        }

        [Test]
        public void WhileBlocked_APressOfAnotherBindingIsIgnored_AndTheNextPressIsReceived()
        {
            var button = InputSystem.AddDevice<Gamepad>().buttonWest;
            var map = PushWithAction(InputActionType.Button, "<Keyboard>/space");
            controller.PopLayer();
            map.FindAction("Use").AddBinding("<Gamepad>/buttonWest", "hold");
            Push("layer", map);
            isBlocked = true;
            PressAndRelease(button);
            isBlocked = false;

            Press(SkipKey);

            AssertCalls("layer started Use", "layer performed Use");
        }

        [Test]
        public void WhileBlocked_APressWithAnInteraction_IsIgnoredUntilItIsReleased(
            [Values("tap(duration=1)", "slowTap(duration=0.1)", "hold(duration=0.1)", "press(behavior=1)", "press(behavior=2)")] string interactions,
            [Values(InputActionType.Button, InputActionType.Value)] InputActionType type)
        {
            PushWithAction(type, "<Keyboard>/space", interactions);
            isBlocked = true;
            Press(SkipKey);
            isBlocked = false;
            Wait();
            Release(SkipKey);
            AssertCalls();

            Press(SkipKey);
            Wait();
            Release(SkipKey);
            Assert.That(calls, Has.Member("layer performed Use"));
        }

        // Like a shortcut that opens a dialog. The Input System handles its interaction before it knows that the action is pressed.
        [Test]
        public void WhileBlocked_ACombinationOfKeysIsPressed_AndTheNextPressesAreReceived(
            [Values("press", "hold(duration=0.1)", "tap(duration=1)", "slowTap(duration=0.1)")] string interactions,
            [Values] InputActionType type,
            [Values] bool isReleasedLater)
        {
            var map = asset.AddActionMap("Test");
            map.AddAction("Use", type).AddCompositeBinding("OneModifier", interactions)
                .With("Modifier", "<Keyboard>/leftCtrl").With("Binding", "<Keyboard>/s");
            controller = new InputLayerController(asset, () => isBlocked);
            Push("layer", map);
            isBlocked = true;
            PressBoth();
            isBlocked = !isReleasedLater;
            ReleaseBoth();
            AssertCalls();

            isBlocked = false;
            for (var i = 0; i < 3; i++)
            {
                calls.Clear();
                PressBoth();
                ReleaseBoth();
                Assert.That(calls, Has.Member("layer performed Use"));
            }

            void PressBoth()
            {
                Press(Keyboard.current.leftCtrlKey);
                Press(Keyboard.current.sKey);
                Wait();
            }

            void ReleaseBoth()
            {
                Release(Keyboard.current.sKey);
                Release(Keyboard.current.leftCtrlKey);
            }
        }

        // The button itself counts as pressed from another value on than the interaction.
        [Test]
        public void WhileBlocked_ATriggerIsPulledSlowly_AndTheNextPullsAreReceived(
            [Values("hold(duration=0.1,pressPoint=0.7)", "tap(duration=1,pressPoint=0.2)", "slowTap(duration=0.1,pressPoint=0.7)")] string interactions)
        {
            var trigger = InputSystem.AddDevice<Gamepad>().leftTrigger;
            PushWithAction(InputActionType.Button, "<Gamepad>/leftTrigger", interactions);
            isBlocked = true;
            Pull();
            isBlocked = false;
            AssertCalls();

            for (var i = 0; i < 3; i++)
            {
                calls.Clear();
                Pull();
                Assert.That(calls, Has.Member("layer performed Use"));
            }

            void Pull()
            {
                foreach (var value in new[] { 0.3f, 0.6f, 1 })
                {
                    Set(trigger, value);
                }

                Wait();
                foreach (var value in new[] { 0.6f, 0.3f, 0 })
                {
                    Set(trigger, value);
                }
            }
        }

        // For example, the player holds the stick when a dialog closes.
        [Test]
        public void WhileBlocked_AStickIsMoved_AndOnlyItsNextValuesAreReceived([Values] bool isMovedAgain)
        {
            var stick = InputSystem.AddDevice<Gamepad>().leftStick;
            PushWithAction(InputActionType.Value, "<Gamepad>/leftStick");
            isBlocked = true;
            Set(stick, new Vector2(0, 1));
            isBlocked = false;
            if (isMovedAgain)
            {
                Set(stick, new Vector2(1, 0));
            }

            Set(stick, Vector2.zero);

            AssertCalls(isMovedAgain ? new[] { "layer performed Use", "layer canceled Use" } : Array.Empty<string>());
        }

        // Otherwise a character would never stop.
        [Test]
        public void WhileBlocked_AStickThatIsHeldIsMovedAndReleased_AndTheLayerReceivesOnlyTheRelease([Values] bool isMovedAgain)
        {
            var stick = InputSystem.AddDevice<Gamepad>().leftStick;
            PushWithAction(InputActionType.Value, "<Gamepad>/leftStick");
            Set(stick, new Vector2(0, 1));
            isBlocked = true;
            calls.Clear();
            Set(stick, new Vector2(1, 0));
            AssertCalls();

            Set(stick, Vector2.zero);
            AssertCalls("layer canceled Use");

            calls.Clear();
            if (isMovedAgain)
            {
                Set(stick, new Vector2(0, -1));
            }

            isBlocked = false;
            Set(stick, new Vector2(-1, 0));
            AssertCalls(isMovedAgain ? new[] { "layer performed Use" } : new[] { "layer started Use", "layer performed Use" });
        }

        // These interactions end with performed. The Input System sends no canceled after it, and a layer must not take it for one.
        [Test]
        public void Performed_ThatEndsAPress_DoesNotReachALayerBelowABlock(
            [Values("tap(duration=1)", "slowTap(duration=0.1)", "multiTap(tapTime=1,tapDelay=1)")] string interactions, [Values] bool isInputBlocked)
        {
            PushWithAction(InputActionType.Button, "<Keyboard>/space", interactions);
            if (interactions.StartsWith("multiTap"))
            {
                PressAndRelease(SkipKey);
            }

            Press(SkipKey);
            AssertCalls("layer started Use");

            isBlocked = isInputBlocked;
            var upper = Push("upper");
            upper.BlocksAllInput = true;
            calls.Clear();
            currentTime += 0.2;
            Release(SkipKey);

            AssertCalls(isInputBlocked ? Array.Empty<string>() : new[] { "upper performed Use" });
        }

        // The next press is too long for a tap, or too short for a slow tap, and ends with canceled. Only the upper layer has received its beginning.
        [Test]
        public void Performed_ThatEndsAPress_IsNotFollowedByCanceled(
            [Values("tap(duration=0.1)", "slowTap(duration=0.1)", "multiTap(tapTime=0.1)")] string interactions)
        {
            var isSlowTap = interactions.StartsWith("slowTap");
            PushWithAction(InputActionType.Button, "<Keyboard>/space", interactions);
            PressFor(isSlowTap ? 0.2 : 0.05);
            PressFor(isSlowTap ? 0.2 : 0.05);
            Assert.That(calls, Has.Member("layer performed Use"));
            Push("upper").BlocksAllInput = true;

            calls.Clear();
            PressFor(isSlowTap ? 0.05 : 0.2);

            AssertCalls("upper started Use", "upper canceled Use");
        }

        // Otherwise the layer would never learn that the press it has received is over.
        [Test]
        public void Performed_ThatEndsAPressAndDoesNotReachALayer_IsMadeUpForByTheNextCanceled([Values] bool isInputBlocked)
        {
            PushWithAction(InputActionType.Button, "<Keyboard>/space", "tap(duration=0.1)");
            Press(SkipKey);
            isBlocked = isInputBlocked;
            Push("upper").BlocksAllInput = true;
            currentTime += 0.05;
            Release(SkipKey);

            calls.Clear();
            PressFor(0.2);

            AssertCalls(isInputBlocked ? new[] { "layer canceled Use" } : new[] { "upper started Use", "upper canceled Use", "layer canceled Use" });
        }

        [Test]
        public void WhileBlocked_CanceledReachesTheLayersThatReceivedThePress()
        {
            Push("lower");
            Press(BackKey);
            isBlocked = true;
            Push("upper");

            calls.Clear();
            Release(BackKey);

            AssertCalls("lower canceled Back");
        }

        [Test]
        public void PushLayer_WithActions_EnablesAndReceivesOnlyThese()
        {
            Push("actions", new[] { back });
            Assert.That(back.enabled, Is.True);
            Assert.That(menu.enabled, Is.False);

            Push("map");
            PressAndRelease(MenuKey);

            AssertCalls("map started Menu", "map performed Menu", "map canceled Menu");
        }

        [Test]
        public void PushLayer_WithActions_BlocksAllInput()
        {
            Push("lower");
            Push("upper", new[] { back }).BlocksAllInput = true;

            PressAndRelease(MenuKey);

            AssertCalls();
        }

        [Test]
        public void PopLayer_DisablesTheActionsThatNoOtherLayerUses()
        {
            var map = Push("map");
            var actions = Push("actions", new[] { back });
            controller.PopLayer(map);
            Assert.That(back.enabled, Is.True);
            Assert.That(menu.enabled, Is.False);

            controller.PopLayer(actions);
            Assert.That(back.enabled, Is.False);
        }

        [Test]
        public void Release_OfAnActionThatOnlyTheProductHasEnabled_LeavesItEnabled()
        {
            Push("layer", gameMap);
            back.Enable();

            PressAndRelease(BackKey);

            AssertCalls("layer started Back", "layer performed Back", "layer canceled Back");
            Assert.That(back.enabled, Is.True);
        }

        // Some code waits for these changes, for example the support for Steam in the Input System.
        [Test]
        public void PushLayerAndPopLayer_ReportTheChangeOfTheWholeMap()
        {
            var changes = new List<string>();
            Action<object, InputActionChange> onChange = (target, change) => changes.Add($"{(target as InputActionMap)?.name} {change}");
            InputSystem.onActionChange += onChange;
            try
            {
                controller.PopLayer(Push("layer"));
            }
            finally
            {
                InputSystem.onActionChange -= onChange;
            }

            Assert.That(changes, Is.SupersetOf(new[] { "Scene ActionMapEnabled", "Scene ActionMapDisabled" }));
            Assert.That(changes, Has.None.Contains("ActionEnabled").And.None.Contains("ActionDisabled"));
        }

        // The Input System takes the state of all actions apart then, and only a map puts it together again.
        [Test]
        public void PushLayer_AfterAMapWasAddedToTheAsset_EnablesTheActions()
        {
            controller.PopLayer(Push("layer"));
            asset.AddActionMap("Added").AddAction("Use", binding: "<Keyboard>/u");
            Push("layer");

            PressAndRelease(BackKey);

            AssertCalls("layer started Back", "layer performed Back", "layer canceled Back");
        }

        [Test]
        public void PushLayer_WhenAPopCancelsTheAction_EnablesIt([Values] bool isPoppedAgain)
        {
            for (var i = 0; i < 3; i++)
            {
                var lower = Push("lower");
                var upper = Push("upper", gameMap);
                TestLayer later = null;
                lower.Canceled = () =>
                {
                    later = Push("later", gameMap);
                    if (isPoppedAgain)
                    {
                        controller.PopLayer(later);
                    }
                };
                Press(SkipKey);

                controller.PopLayer(upper);

                Assert.That(skip.enabled, Is.EqualTo(!isPoppedAgain));
                Release(SkipKey);
                controller.PopLayer(later);
                controller.PopLayer(lower);
            }

            Push("last", gameMap);
            Assert.That(gameMap.enabled, Is.True);
        }

        [Test]
        public void PushLayer_WithAPriority_KeepsItsPlaceWhateverIsPushedLater()
        {
            Push("high", sceneMap, 1);
            Push("low", sceneMap, -1);
            Push("first");
            Push("second");
            Push("higher", sceneMap, 2);

            Press(BackKey);

            AssertCalls(
                "higher started Back", "high started Back", "second started Back", "first started Back", "low started Back",
                "higher performed Back", "high performed Back", "second performed Back", "first performed Back", "low performed Back");
        }

        [Test]
        public void PopLayer_RemovesTheLayerThatWasPushedLast()
        {
            Push("low");
            Push("high", sceneMap, 1);
            Push("last");
            controller.PopLayer();

            Press(BackKey);

            AssertCalls("high started Back", "low started Back", "high performed Back", "low performed Back");
        }

        [Test]
        public void Dispose_EndsTheDispatch()
        {
            Push("layer");
            controller.Dispose();

            PressAndRelease(BackKey);

            AssertCalls();
        }

        // The registration of 1.1.0. The layers do not know what blocks the input then.
        [Test]
        public void Container_CreatesTheControllerWithTheAssetAlone()
        {
            var builder = new ContainerBuilder();
            builder.RegisterInstance(asset);
            builder.Register<InputLayerController>(Lifetime.Singleton).AsImplementedInterfaces();
            using var container = builder.Build();
            controller = container.Resolve<IInputLayerController>();
            Push("layer");

            PressAndRelease(BackKey);

            AssertCalls("layer started Back", "layer performed Back", "layer canceled Back");
        }

        [Test]
        public void PushLayer_WithoutActions_Throws()
        {
            Assert.Throws<ArgumentException>(() => controller.PushLayer(new TestLayer(), (IEnumerable<InputAction>)null, 1));
        }

        [Test]
        public void PushLayer_WithAnActionThatIsNull_ThrowsAndChangesNothing()
        {
            Assert.Throws<ArgumentException>(() => Push("layer", new[] { back, null }));
            Assert.That(back.enabled, Is.False);

            Push("other");
            PressAndRelease(BackKey);
            AssertCalls("other started Back", "other performed Back", "other canceled Back");
        }

        // With all actions of the scene, like most layers.
        TestLayer Push(string name)
        {
            return Push(name, sceneMap);
        }

        TestLayer Push(string name, InputActionMap actionMap)
        {
            var layer = new TestLayer { Name = name, Calls = calls };
            controller.PushLayer(layer, actionMap);
            return layer;
        }

        TestLayer Push(string name, IEnumerable<InputAction> actions, int priority = 0)
        {
            var layer = new TestLayer { Name = name, Calls = calls };
            controller.PushLayer(layer, actions, priority);
            return layer;
        }

        InputActionMap PushWithAction(InputActionType type, string binding, string interactions = null)
        {
            var map = asset.AddActionMap("Test");
            map.AddAction("Use", type, binding, interactions);
            controller = new InputLayerController(asset, () => isBlocked);
            Push("layer", map);
            return map;
        }

        void PressFor(double seconds)
        {
            Press(SkipKey);
            currentTime += seconds;
            InputSystem.Update();
            Release(SkipKey);
        }

        // Longer than a hold or a slowTap of these tests takes.
        void Wait()
        {
            currentTime += 0.2;
            InputSystem.Update();
        }

        static void Stop(TestLayer layer, bool consumes)
        {
            layer.Consumes = consumes;
            layer.BlocksAllInput = !consumes;
        }

        void AssertCalls(params string[] expected)
        {
            Assert.That(calls, Is.EqualTo(expected));
        }

        sealed class TestLayer : IInputLayer
        {
            public string Name { get; set; }
            public List<string> Calls { get; set; }
            public bool Consumes { get; set; }
            public bool BlocksAllInput { get; set; }
            public Action Started { get; set; }
            public Action Performed { get; set; }
            public Action Canceled { get; set; }

            public bool OnActionStarted(InputAction.CallbackContext callbackContext)
            {
                return Call(InputActionPhase.Started, callbackContext, Started);
            }

            public bool OnActionPerformed(InputAction.CallbackContext callbackContext)
            {
                return Call(InputActionPhase.Performed, callbackContext, Performed);
            }

            public bool OnActionCanceled(InputAction.CallbackContext callbackContext)
            {
                return Call(InputActionPhase.Canceled, callbackContext, Canceled);
            }

            // A layer can use one method for all events, and look at the phase of the context.
            bool Call(InputActionPhase phase, InputAction.CallbackContext callbackContext, Action action)
            {
                var difference = callbackContext.phase == phase ? "" : $" in {callbackContext.phase}";
                Calls.Add($"{Name} {phase.ToString().ToLower()} {callbackContext.action.name}{difference}");
                action?.Invoke();
                return Consumes;
            }
        }
    }
}
