using System;
using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(Canvas))]
public class UIWindow : UIBase, IUI, IUIInputHandler
{
    private Canvas _canvas;
    [Header("옵션: 내부 버튼 이동 기능")]
    public UIKeyNavigator keyNavigator; // 인스펙터에서 할당하거나 Awake에서 찾음
    public UISequenceController uISequenceController;
    public event Action onShow;
    public event Action onHide;
    public UnityEvent onShowed;
    public UnityEvent onHided;
    // --- IUI 인터페이스 구현 (매니저와의 약속) ---
    public int sortingOrder
    {
        get
        {
            if (_canvas == null)
                _canvas = GetComponent<Canvas>();
            return _canvas.sortingOrder;
        }
        set
        {
            if (_canvas == null)
                _canvas = GetComponent<Canvas>();
            _canvas.overrideSorting = true;
            _canvas.sortingOrder = value;
        }
    }
    public bool inputActionEnabled { get { return ActionEnabled; } set { ActionEnabled = value; } }
    private bool ActionEnabled = false;
    // 확정 또는 종료 이벤트에서 같은 창을 중복으로 닫지 않도록 한다.
    private bool closeInProgress;
    // ----------------------------------------

    protected override void Awake()
    {
        base.Awake(); // 부모(UIBase)의 Awake 실행 (초기 위치 저장 등)
        _canvas = GetComponent<Canvas>();
      
    }

    protected override void Start()
    {
        base.Start();
        InitUI();

        // 팝업창은 태어나자마자 매니저에 등록해야 함
        if (UIManager.instance != null)
        {
            // Register 로직은 UIManager가 자동으로 처리하지 않는다면 
            // 보통 Show() 할 때 Push 하므로 여기선 생략 가능하거나
            // 관리용 리스트에만 넣을 수 있습니다.
            // 여기서는 UIManager 구조상 Push 때 등록되므로 비워둡니다.
            
        }
        // 시작 시 자동으로 꺼두고 싶다면 활성화 (선택)
        
    }

    // UIBase의 Open 기능을 확장(Override)해서 매니저 호출 추가
    public override void Open()
    {
        // 1. 매니저에게 "나 열렸다" 보고 (순서 정리)
        UIManager.instance.Push(this);
        // 2. 부모의 Open 실행 (애니메이션 재생)
        base.Open();
        onShow?.Invoke();
        onShowed?.Invoke();
        if (uISequenceController != null)
        {
            uISequenceController.Play();
        }
       
    }

    // 마지막 옵션을 확정한 뒤 닫기 연출과 종료 이벤트를 실행한다.
    public override void Close()
    {
        if (closeInProgress)
            return;

        closeInProgress = true;
        try
        {
            if (keyNavigator != null)
                keyNavigator.ConfirmCurrentSelection();

            base.Close();
            UIManager.instance.Pop(this);
            onHide?.Invoke();
            onHided?.Invoke();
        }
        finally
        {
            closeInProgress = false;
        }
    }
    public void InitUI()
    {
        base.Close();
    }
    // IUI 구현: 매니저 인터페이스 맞추기용 (이름 통일)
    public void Show() => Open();
    public void Hide() => Close();

    // UIManager가 전달한 명령을 내부 선택기로 넘긴다.
    public virtual void HandleInput(KeyCode key)
    {
        if (!inputActionEnabled)
            return;

        if (key == KeyCode.Escape)
        {
            Close();
            return;
        }

        if (keyNavigator == null)
            return;

        keyNavigator.SynchronizePointerSelection();
        switch (key)
        {
            case KeyCode.RightArrow:
                keyNavigator.NextElement();
                break;
            case KeyCode.LeftArrow:
                keyNavigator.PreElement();
                break;
            case KeyCode.DownArrow:
                keyNavigator.NextCarouselElement();
                break;
            case KeyCode.UpArrow:
                keyNavigator.PreCarouselElement();
                break;
            case KeyCode.Return:
                keyNavigator.SelectElement();
                break;
        }
    }
    public virtual void SetVisible(bool state)
    {
        if (canvasGroup == null)
            return;
        //canvasGroup.alpha = state ? 1 : 0;
        canvasGroup.interactable = state;
        canvasGroup.blocksRaycasts = state;
    }
}
