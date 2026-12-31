using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DontMess
{
    /// <summary>
    /// A setting that is one of a few things. Left and right go through them, and choosing it or clicking on it goes to the next
    /// one. After the last one comes the first one.
    /// </summary>
    public sealed class MenuOption : Selectable, IPointerClickHandler, ISubmitHandler
    {
        [SerializeField] Text valueLabel;
        [Tooltip("A click here goes back.")]
        [SerializeField] RectTransform leftArrow;

        IReadOnlyList<string> names;
        int index;

        /// <summary>The player wants another one, by its place in the list. It doesn't change until <see cref="Show"/>.</summary>
        public event Action<int> Chosen;

        public void Show(IReadOnlyList<string> options, int now)
        {
            names = options;
            index = now;
            valueLabel.text = names[index];
        }

        public override void OnMove(AxisEventData eventData)
        {
            switch (eventData.moveDir)
            {
                case MoveDirection.Left:
                    Step(-1);
                    break;
                case MoveDirection.Right:
                    Step(1);
                    break;
                default:
                    base.OnMove(eventData);
                    break;
            }
        }

        public void OnSubmit(BaseEventData eventData) => Step(1);

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
            {
                Step(RectTransformUtility.RectangleContainsScreenPoint(leftArrow, eventData.position, eventData.pressEventCamera) ? -1 : 1);
            }
        }

        void Step(int step)
        {
            if (IsInteractable())
            {
                Chosen?.Invoke((index + step + names.Count) % names.Count);
            }
        }
    }
}
