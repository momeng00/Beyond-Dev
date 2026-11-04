using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CarouselUI
{
    public class CarouselUIElement : UIElement
    {
        public Image image;
        [SerializeField, Tooltip("선택 표시의 RGBA 색상과 전환 시간입니다. 호버와 키보드 선택에는 Selected Color를 사용합니다.")]
        public ColorBlock selectionColors = ColorBlock.defaultColorBlock;

        protected virtual Graphic SecondarySelectionGraphic => null;
        private bool selectionIsSelected;

        [Header("Carousel Members")]
        [SerializeField, Tooltip("Array containing gameobjects used for options.")] private GameObject[] _optionsObjects;

        [SerializeField, Tooltip("변경한 옵션을 확정할 때 같은 인덱스의 이벤트를 실행합니다.")]
        private UnityEvent[] _optionActions;

        [SerializeField, Tooltip("Button that increments index by 1.")] private GameObject _nextButton;

        [SerializeField, Tooltip("Button that decrements index by 1.")] private GameObject _prevButton;

        [Header("Settings")]
        [SerializeField, Tooltip("Time to deactivate inbetween refires.")] private float _resetDuration = 0.1f;
        [SerializeField, Tooltip("If true, when the index reaches either limit the next/previous buttons are hidden.")] private bool _doesNotCycleBack = false;

        // 현재 화면에 표시하는 옵션 번호.
        private int _currentIndex = 0;
        // 마지막으로 불러오거나 확정한 옵션 번호.
        private int _confirmedIndex;

        public int CurrentIndex
        {
            get { return _currentIndex; }
            set { _currentIndex = value; }
        }

        public delegate void InputDetected();
        public event InputDetected InputEvent = delegate { };

        private bool _isProcessing = false; //HERE TO DELAY REFIRES
        private WaitForSeconds _resetDelay; //WORKS WITH DELAY COROUTINE

        protected virtual void Awake()
        {
            SetSelectionColor(false, 0f);
        }

        private void Start()
        {
            Initialize();
        }

        // 첫 표시를 준비하고 현재 값을 확정 기준으로 삼는다.
        private void Initialize()
        {
            if (_optionsObjects == null || _optionsObjects.Length == 0) //ERROR IF THE OPTIONS ARRAY IS EMPTY
            {
                Debug.LogError($"Carousel UI at {this.gameObject.name} has incomplete options array. Please fix.");

                return;
            }

            _confirmedIndex = _currentIndex;
            _resetDelay = new WaitForSeconds(_resetDuration);

            UpdateUI();
        }
        public override void Selected()
        {
            base.Selected();
            SetSelectionColor(true, selectionColors.fadeDuration);
        }

        public override void UnSelected()
        {
            base.UnSelected();
            SetSelectionColor(false, selectionColors.fadeDuration);
        }

        protected void SetSelectionColor(bool selected, float duration)
        {
            selectionIsSelected = selected;
            Color color = selectionColors.normalColor;
            if (selected)
                color = selectionColors.selectedColor;

            color *= selectionColors.colorMultiplier;
            PlaySelectionAnimation(FadeSelectionColors(
                image, SecondarySelectionGraphic, GetCurrentOptionText(), color, duration));
        }

        protected virtual Graphic GetCurrentOptionText()
        {
            if (_optionsObjects == null || _currentIndex < 0 ||
                _currentIndex >= _optionsObjects.Length || _optionsObjects[_currentIndex] == null)
                return null;

            return _optionsObjects[_currentIndex].GetComponent<TMP_Text>();
        }

        private void UpdateUI()
        {
            foreach (GameObject text in _optionsObjects)
            {
                text.SetActive(false); //IF ONE OF THE OPTIONS IS NULL IT WILL CREATE AN ERROR HERE
            }

            _optionsObjects[_currentIndex].SetActive(true);
            SetSelectionColor(selectionIsSelected, selectionColors.fadeDuration);

            if (_doesNotCycleBack && _currentIndex == _optionsObjects.Length - 1)
            {
                _nextButton.SetActive(false);
            }
            else
            {
                _nextButton.SetActive(true);
            }

            if (_doesNotCycleBack && _currentIndex == 0)
            {
                _prevButton.SetActive(false);
            }
            else
            {
                _prevButton.SetActive(true);
            }

        }

        /// <summary>
        /// Prevents further refires until duration ends.
        /// </summary>
        /// <returns></returns>
        private IEnumerator LockoutDelay()
        {
            _isProcessing = true; //PREVENTS BUTTON MASHING

            yield return _resetDelay;

            _isProcessing = false;

            yield break;
        }

        // 다음 옵션을 미리보기로 표시한다.
        public virtual void PressNext()
        {
            if (_isProcessing)
            {
                return;
            }

            if (_doesNotCycleBack && _currentIndex == _optionsObjects.Length - 1)
            {
                return;
            }

            StartCoroutine(LockoutDelay());

            if (_currentIndex < (_optionsObjects.Length - 1))
            {
                _currentIndex += 1;
            }
            else
            {
                _currentIndex = 0;
            }

            UpdateUI();
        }

        // 이전 옵션을 미리보기로 표시한다.
        public virtual void PressPrevious()
        {
            if (_isProcessing)
            {
                return;
            }

            if (_doesNotCycleBack && _currentIndex == 0)
            {
                return;
            }

            StartCoroutine(LockoutDelay());

            if (_currentIndex > 0)
            {
                _currentIndex -= 1;
            }
            else
            {
                _currentIndex = (_optionsObjects.Length - 1);
            }

            UpdateUI();
        }

        // 마지막 확정값과 다른 옵션만 적용한다.
        public void ConfirmSelection()
        {
            if (_currentIndex == _confirmedIndex)
                return;
            if (_optionsObjects == null || _currentIndex < 0 || _currentIndex >= _optionsObjects.Length)
                return;

            // 콜백에서 표시값이 바뀌어도 이번에 확정한 번호를 사용한다.
            int selectedIndex = _currentIndex;
            // 콜백에서 다시 확정해도 같은 값의 이벤트가 반복되지 않도록 먼저 기록한다.
            _confirmedIndex = selectedIndex;
            InputEvent?.Invoke();

            if (_optionActions == null || selectedIndex >= _optionActions.Length)
                return;

            _optionActions[selectedIndex]?.Invoke();
        }

        // Enter로 옵션을 확정한 뒤 기존 공통 클릭 이벤트를 실행한다.
        public override void Action()
        {
            ConfirmSelection();
            base.Action();
        }

        // 외부 설정값을 표시와 확정 기준에 함께 반영한다.
        public void UpdateIndex(int input)
        {
            _currentIndex = input;
            _confirmedIndex = input;
            UpdateUI();
        }
    }
}
