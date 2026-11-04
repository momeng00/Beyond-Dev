using System.Collections;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public abstract class UIElement : MonoBehaviour, IPointerEnterHandler
{
    public UnityEvent OnCustomClick;
    private Coroutine selectionAnimationCoroutine;
    private UIKeyNavigator navigator;
    private CanvasGroup[] parentCanvasGroups;

    public virtual Selectable SelectionTarget => null;

    internal void BindNavigator(UIKeyNavigator owner)
    {
        navigator = owner;
        parentCanvasGroups = GetComponentsInParent<CanvasGroup>(true);
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!isActiveAndEnabled || navigator == null || !navigator.CanProcessPointerInput)
            return;

        if (navigator.CurrentElement == this)
            return;

        Selectable target = SelectionTarget;
        if (target != null && (!target.IsActive() || !target.IsInteractable()))
            return;

        Transform ignoreAbove = null;
        foreach (CanvasGroup group in parentCanvasGroups)
        {
            if (group == null)
                continue;
            if (ignoreAbove != null && group.transform != ignoreAbove)
                break;
            if (!group.isActiveAndEnabled)
                continue;
            if (!group.interactable || !group.blocksRaycasts)
                return;
            if (group.ignoreParentGroups)
                ignoreAbove = group.transform;
        }

        navigator.SetSelectedElement(this);
    }

    internal bool OwnsSelection(GameObject selected)
    {
        if (selected == null)
            return false;

        Selectable target = SelectionTarget;
        if (target != null && selected == target.gameObject)
            return true;

        return selected == gameObject || selected.transform.IsChildOf(transform);
    }

    protected void PlaySelectionAnimation(IEnumerator animation)
    {
        StopSelectionAnimation();
        if (!isActiveAndEnabled)
            return;

        selectionAnimationCoroutine = StartCoroutine(RunSelectionAnimation(animation));
    }

    private IEnumerator RunSelectionAnimation(IEnumerator animation)
    {
        yield return animation;
        selectionAnimationCoroutine = null;
    }

    protected IEnumerator FadeSelectionColors(Graphic first, Graphic second, Graphic third,
        Color targetColor, float duration)
    {
        if (second == first)
            second = null;
        if (third == first || third == second)
            third = null;
        if (first == null && second == null && third == null)
            yield break;

        Color firstColor = Color.white;
        Color secondColor = Color.white;
        Color thirdColor = Color.white;
        if (first != null) firstColor = first.color;
        if (second != null) secondColor = second.color;
        if (third != null) thirdColor = third.color;

        yield return UIAnimationRoutine.Run(duration, progress => progress * progress, t =>
        {
            if (first != null) first.color = Color.Lerp(firstColor, targetColor, t);
            if (second != null) second.color = Color.Lerp(secondColor, targetColor, t);
            if (third != null) third.color = Color.Lerp(thirdColor, targetColor, t);
        });
    }

    protected virtual void OnDisable()
    {
        StopSelectionAnimation();
    }

    private void StopSelectionAnimation()
    {
        if (selectionAnimationCoroutine == null)
            return;

        StopCoroutine(selectionAnimationCoroutine);
        selectionAnimationCoroutine = null;
    }

    virtual public void Selected()
    {
        if (EventSystem.current == null)
            return;

        Selectable target = SelectionTarget;
        if (target != null)
            target.Select();
        else
            EventSystem.current.SetSelectedGameObject(gameObject);
    }
    virtual public void UnSelected()
    {
        if (EventSystem.current != null && OwnsSelection(EventSystem.current.currentSelectedGameObject))
            EventSystem.current.SetSelectedGameObject(null);
    }
    virtual public void Action()
    {
        OnCustomClick?.Invoke();
    }
}
