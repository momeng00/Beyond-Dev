using UnityEngine;

public class UITitle : UIWindow
{
    [SerializeField, Tooltip("ESC를 누르면 선택하고, 이미 선택되어 있으면 실행할 나가기 버튼입니다.")]
    private ButtonUIElement quitButton;

    public override void HandleInput(KeyCode key)
    {
        if (!inputActionEnabled)
            return;

        if (key != KeyCode.Escape || !IsOpening())
        {
            base.HandleInput(key);
            return;
        }

        if (keyNavigator == null || quitButton == null)
            return;

        keyNavigator.SynchronizePointerSelection();
        if (keyNavigator.CurrentElement == quitButton)
            quitButton.Action();
        else
            keyNavigator.SetSelectedElement(quitButton);
    }

    public override void Close()
    {
        if (IsOpening())
            return;

        base.Close();
    }

    public override void SetVisible(bool state)
    {
        base.SetVisible(state);
        if (!IsOpening() || canvasGroup == null)
            return;

        // 다른 창 아래에서는 스택에 남긴 채 숨기고, 복귀할 때는 열기 연출을 반복하지 않는다.
        if (currentAnimationCoroutine != null)
        {
            StopCoroutine(currentAnimationCoroutine);
            currentAnimationCoroutine = null;
        }

        rectTransform.anchoredPosition = originalPosition;
        rectTransform.localScale = originalScale;
        if (state)
            canvasGroup.alpha = 1f;
        else
            canvasGroup.alpha = 0f;
    }

    private bool IsOpening()
    {
        GameManager gameManager = GameManager.Instance;
        return gameManager != null && gameManager.currentGameState == GameState.Openning;
    }
}
