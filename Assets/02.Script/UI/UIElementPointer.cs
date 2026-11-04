using UnityEngine;
using UnityEngine.EventSystems;

[DisallowMultipleComponent]
public class UIElementPointer : MonoBehaviour, IPointerEnterHandler
{
    [Tooltip("이 이미지에 마우스를 올렸을 때 선택할 UI 항목입니다.")]
    public UIElement owner;

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (isActiveAndEnabled && owner != null)
            owner.OnPointerEnter(eventData);
    }
}
