using UnityEngine;
using UnityEngine.EventSystems;

namespace LegoPuzzle.Runtime
{
    /// <summary>
    /// Optional overlay helper. City pan itself is driven by MenuCityExploreController via Input.
    /// Kept so the authored DragCatcher object has a valid dedicated script (own meta GUID).
    /// </summary>
    [DisallowMultipleComponent]
    public class CityExploreDragCatcher : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private MenuCityExploreController owner;

        public void Bind(MenuCityExploreController controller)
        {
            owner = controller;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            // Pan is handled in MenuCityExploreController.Update via Input.
        }

        public void OnPointerUp(PointerEventData eventData)
        {
        }
    }
}
