using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DontMess.Playtest
{
    /// <summary>Presses every control in the GDD's table and checks that the right action, and no other, answers.</summary>
    public sealed class ControlsScenario : Scenario
    {
        public override IEnumerator Run(PlaytestRunner test)
        {
            Bot bot = test.Bot;
            InputActionMap player = InputSystem.actions.FindActionMap("Player", true);
            player.Enable();
            yield return test.Wait(1f);
            yield return test.Shot("start");

            foreach (BotButton button in Enum.GetValues(typeof(BotButton)))
            {
                if (!bot.Supports(button))
                {
                    continue;
                }

                var pressed = new List<string>();
                void Listen(InputAction.CallbackContext context) => pressed.Add(context.action.name);
                foreach (InputAction action in player.actions)
                {
                    action.started += Listen;
                }

                yield return bot.Tap(button);
                foreach (InputAction action in player.actions)
                {
                    action.started -= Listen;
                }

                test.Check(
                    pressed.Count == 1 && pressed[0] == button.ToString(),
                    button + " to start only its own action, but got [" + string.Join(", ", pressed) + "]");
            }

            InputAction move = player.FindAction("Move", true);
            foreach (Vector2 direction in new[] { Vector2.up, Vector2.down, Vector2.left, Vector2.right })
            {
                bot.Move(direction);
                yield return null;
                yield return null;
                Vector2 value = move.ReadValue<Vector2>();
                test.Check(Vector2.Distance(value, direction) < 0.05f, "Move to be " + direction + ", but it is " + value);
            }

            bot.ReleaseEverything();
            yield return null;
            yield return null;
            test.Check(move.ReadValue<Vector2>() == Vector2.zero, "Move to stop when the stick or keys are released");

            Vector2 looked = Vector2.zero;
            void Look(InputAction.CallbackContext context) => looked += context.ReadValue<Vector2>();
            InputAction look = player.FindAction(bot.Device == BotDevice.Gamepad ? "LookStick" : "Look", true);
            look.performed += Look;
            if (bot.Device == BotDevice.Gamepad)
            {
                bot.LookStick(Vector2.right);
            }
            else
            {
                bot.MoveMouse(new Vector2(20f, 0f));
            }

            yield return null;
            yield return null;
            look.performed -= Look;
            test.Check(looked.x > 0.9f && Mathf.Abs(looked.y) < 0.01f, "looking right to turn right, but got " + looked);
            bot.ReleaseEverything();
        }
    }
}
