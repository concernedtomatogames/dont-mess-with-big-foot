using UnityEngine;
using UnityEngine.EventSystems;

namespace DontMess
{
    /// <summary>
    /// Something in the menu that can be chosen. The mouse chooses by pointing, so there is never one thing under the mouse
    /// and another one for the gamepad.
    /// </summary>
    public sealed class MenuChoice : MonoBehaviour, IPointerEnterHandler, ISelectHandler, IDeselectHandler
    {
        const float ChosenSize = 1.06f;
        const float GrowTime = 0.08f;

        bool chosen;

        public void OnPointerEnter(PointerEventData eventData) => EventSystem.current.SetSelectedGameObject(gameObject);

        public void OnSelect(BaseEventData eventData) => chosen = true;

        public void OnDeselect(BaseEventData eventData) => chosen = false;

        void OnDisable()
        {
            chosen = false;
            transform.localScale = Vector3.one;
        }

        void Update()
        {
            float size = Mathf.MoveTowards(transform.localScale.x, chosen ? ChosenSize : 1f, (ChosenSize - 1f) * Time.unscaledDeltaTime / GrowTime);
            transform.localScale = Vector3.one * size;
        }
    }
}
