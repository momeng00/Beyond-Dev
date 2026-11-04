using System.Collections;
using UnityEngine;

[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
public class TitleStartup : MonoBehaviour
{
    [SerializeField, Tooltip("타이틀 씬이 시작되면 열 Main 창입니다. 오브젝트와 컴포넌트를 활성 상태로 배치하세요.")]
    private UIWindow mainUI;

    private IEnumerator Start()
    {
        if (mainUI == null || !mainUI.isActiveAndEnabled)
        {
            Debug.LogError("TitleStartup에 활성 상태인 Main UI를 연결해야 합니다.", this);
            yield break;
        }

        // UIWindow.Start의 초기 닫기 처리 이후 표시 상태를 준비한다.
        mainUI.SetInitialState();
        yield return null;

        // 창 등록, 입력 전환, 내부 버튼 연출은 기존 UIWindow에 맡긴다.
        mainUI.Open();
    }
}
