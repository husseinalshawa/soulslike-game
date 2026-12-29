using SoulsGame.Audio;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SoulsGame.UI
{
    // نقرة خافتة عند المرور على الزر واختياره، وأوضح عند ضغطه
    public class UiSound : MonoBehaviour, ISelectHandler, IPointerEnterHandler, IPointerClickHandler, ISubmitHandler
    {
        private Button button;
        private Button Target => button != null ? button : button = GetComponent<Button>();

        public void OnSelect(BaseEventData e) => Sfx.Flat("ui.move");

        public void OnPointerEnter(PointerEventData e)
        {
            if (Target != null && Target.interactable) Sfx.Flat("ui.move");
        }

        public void OnPointerClick(PointerEventData e) => Press();
        public void OnSubmit(BaseEventData e) => Press();

        private void Press()
        {
            if (Target != null) Sfx.Flat(Target.interactable ? "ui.click" : "ui.denied");
        }
    }
}
