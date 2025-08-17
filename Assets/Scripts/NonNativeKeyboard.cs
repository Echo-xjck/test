
// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using UnityEngine.XR.Interaction.Toolkit;

namespace Microsoft.MixedReality.Toolkit.Experimental.UI
{
    public class NonNativeKeyboard : MonoBehaviour
    {
        public static NonNativeKeyboard Instance { get; private set; }

        public enum LayoutType
        {
            Alpha,
            Symbol,
            URL,
            Email,
        }

        #region Callbacks
        public event EventHandler OnTextSubmitted = delegate { };
        public event Action<string> OnTextUpdated = delegate { };
        public event EventHandler OnClosed = delegate { };
        public event EventHandler OnPrevious = delegate { };
        public event EventHandler OnNext = delegate { };
        public event EventHandler OnPlacement = delegate { };
        #endregion Callbacks

        public TMP_InputField InputField = null;
        public AxisSlider InputFieldSlide = null;
        public bool SliderEnabled = true;
        public bool SubmitOnEnter = true;
        public Image AlphaKeyboard = null;
        public Image SymbolKeyboard = null;
        public Image AlphaSubKeys = null;
        public Image AlphaWebKeys = null;
        public Image AlphaMailKeys = null;

        private LayoutType m_LastKeyboardLayout = LayoutType.Alpha;

        [Header("Positioning")]
        [SerializeField] private float m_MaxScale = 1.0f;
        [SerializeField] private float m_MinScale = 1.0f;
        [SerializeField] private float m_MaxDistance = 3.5f;
        [SerializeField] private float m_MinDistance = 0.25f;

        public bool CloseOnInactivity = true;
        public float CloseOnInactivityTime = 15;
        private float _closingTime;

        public event Action<bool> OnKeyboardShifted = delegate { };
        public event Action<KeyboardValueKey> OnKeyboardValueKeyPressed = delegate { };
        public event Action<KeyboardKeyFunc> OnKeyboardFunctionKeyPressed = delegate { };

        // 长按状态事件
        public event Action<bool> OnLongPressStateChanged = delegate { };
        // 实时预览事件
        public event Action<string> OnKeyPreview = delegate { };

        private bool m_IsShifted = false;
        private bool m_IsCapslocked = false;

        public bool IsShifted => m_IsShifted;
        public bool IsCapsLocked => m_IsCapslocked;

        // 公开长按和按压状态
        public bool isLongPressActive { get; private set; }
        public bool isPressing { get; private set; }

        private int m_CaretPosition = 0;
        private Vector3 m_StartingScale = Vector3.one;
        private Vector3 m_ObjectBounds;
        private Color _defaultColor;
        private Image _recordImage;
        private AudioSource _audioSource;

        // 长按滑动输入变量
        private KeyboardValueKey currentPressedKey;
        private KeyboardValueKey firstPressedKey; // 记录首次按下的按键
        private KeyboardValueKey lastPreviewKey;   // 记录最后预览的按键
        private KeyboardValueKey targetReleaseKey; // 记录目标释放的按键
        private float pressStartTime;
        [SerializeField] private float longPressThreshold = 0.5f; // 长按激活阈值(0.5秒)
        [SerializeField] private Color normalColor = Color.white;
        [SerializeField] private Color pressedColor = new Color(0.8f, 0.8f, 0.8f);
        [SerializeField] private Color longPressColor = new Color(0.4f, 0.4f, 1f); // 长按激活后颜色

        // 长按输入跟踪变量
        private int longPressStartCaretPosition; // 初始输入的光标位置
        private int longPressInitialLength;      // 初始输入的字符长度
        private int longPressAppendLength;       // 当前追加的字符长度（用于删除上一次追加内容）

        void Awake()
        {
            Instance = this;

            m_StartingScale = transform.localScale;
            Bounds canvasBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(transform);

            RectTransform rect = GetComponent<RectTransform>();
            m_ObjectBounds = new Vector3(canvasBounds.size.x * rect.localScale.x,
                                         canvasBounds.size.y * rect.localScale.y,
                                         canvasBounds.size.z * rect.localScale.z);

            InputField.keyboardType = (TouchScreenKeyboardType)(int.MaxValue);
        }

        protected void Start()
        {
            InputField.onValueChanged.AddListener(DoTextUpdated);
        }

        private void DoTextUpdated(string value) => OnTextUpdated?.Invoke(value);

        private void LateUpdate()
        {
            if (SliderEnabled)
            {
                Vector3 nearPoint = Vector3.ProjectOnPlane(Camera.main.transform.forward, transform.forward);
                Vector3 relPos = transform.InverseTransformPoint(nearPoint);
                InputFieldSlide.TargetPoint = relPos;
            }

            CheckForCloseOnInactivityTimeExpired();

            // 检测长按激活状态
            if (isPressing && !isLongPressActive)
            {
                if (Time.time - pressStartTime >= longPressThreshold)
                {
                    isLongPressActive = true;
                    // 触发长按状态变化事件
                    OnLongPressStateChanged?.Invoke(true);
                    // 更新当前按键颜色为长按状态
                    if (currentPressedKey != null)
                    {
                        HighlightKey(currentPressedKey, longPressColor);
                    }
                }
            }
        }

        private void UpdateCaretPosition(int newPos) => InputField.caretPosition = newPos;

        protected void OnDisable()
        {
            m_LastKeyboardLayout = LayoutType.Alpha;
            Clear();
            // 重置状态并触发事件
            if (isPressing)
            {
                isPressing = false;
                isLongPressActive = false;
                OnLongPressStateChanged?.Invoke(false);
            }
        }

        void OnDestroy()
        {
            Instance = null;
        }

        #region Present Functions
        public void PresentKeyboard()
        {
            ResetClosingTime();
            gameObject.SetActive(true);
            ActivateSpecificKeyboard(LayoutType.Alpha);

            OnPlacement(this, EventArgs.Empty);

            InputField.ActivateInputField();
        }

        public void PresentKeyboard(string startText)
        {
            PresentKeyboard();
            Clear();
            InputField.text = startText;
        }

        public void PresentKeyboard(LayoutType keyboardType)
        {
            PresentKeyboard();
            ActivateSpecificKeyboard(keyboardType);
        }

        public void PresentKeyboard(string startText, LayoutType keyboardType)
        {
            PresentKeyboard(startText);
            ActivateSpecificKeyboard(keyboardType);
        }
        #endregion Present Functions

        public void RepositionKeyboard(Vector3 kbPos, float verticalOffset = 0.0f)
        {
            transform.position = kbPos;
            ScaleToSize();
            LookAtTargetOrigin();
        }

        public void RepositionKeyboard(Transform objectTransform, BoxCollider aCollider = null, float verticalOffset = 0.0f)
        {
            transform.position = objectTransform.position;

            if (aCollider != null)
            {
                float yTranslation = -((aCollider.bounds.size.y * 0.5f) + verticalOffset);
                transform.Translate(0.0f, yTranslation, -0.6f, objectTransform);
            }
            else
            {
                float yTranslation = -((m_ObjectBounds.y * 0.5f) + verticalOffset);
                transform.Translate(0.0f, yTranslation, -0.6f, objectTransform);
            }

            ScaleToSize();
            LookAtTargetOrigin();
        }

        private void ScaleToSize()
        {
            float distance = (transform.position - Camera.main.transform.position).magnitude;
            float distancePercent = (distance - m_MinDistance) / (m_MaxDistance - m_MinDistance);
            float scale = m_MinScale + (m_MaxScale - m_MinScale) * distancePercent;

            scale = Mathf.Clamp(scale, m_MinScale, m_MaxScale);
            transform.localScale = m_StartingScale * scale;
        }

        private void LookAtTargetOrigin()
        {
            transform.LookAt(Camera.main.transform.position);
            transform.Rotate(Vector3.up, 180.0f);
        }

        private void ActivateSpecificKeyboard(LayoutType keyboardType)
        {
            DisableAllKeyboards();
            ResetKeyboardState();

            switch (keyboardType)
            {
                case LayoutType.URL:
                    ShowAlphaKeyboard();
                    TryToShowURLSubkeys();
                    break;
                case LayoutType.Email:
                    ShowAlphaKeyboard();
                    TryToShowEmailSubkeys();
                    break;
                case LayoutType.Symbol:
                    ShowSymbolKeyboard();
                    break;
                case LayoutType.Alpha:
                default:
                    ShowAlphaKeyboard();
                    TryToShowAlphaSubkeys();
                    break;
            }
        }

        #region Keyboard Functions
        public void AppendValue(KeyboardValueKey valueKey)
        {
            IndicateActivity();
            string value = GetKeyValue(valueKey);

            OnKeyboardValueKeyPressed(valueKey);

            if (!m_IsCapslocked)
            {
                Shift(false);
            }

            m_CaretPosition = InputField.caretPosition;

            InputField.text = InputField.text.Insert(m_CaretPosition, value);
            m_CaretPosition += value.Length;

            UpdateCaretPosition(m_CaretPosition);
        }

        private string GetKeyValue(KeyboardValueKey key)
        {
            if (m_IsShifted && !string.IsNullOrEmpty(key.ShiftValue))
            {
                return key.ShiftValue;
            }
            else
            {
                return key.Value;
            }
        }

        public void FunctionKey(KeyboardKeyFunc functionKey)
        {
            IndicateActivity();
            OnKeyboardFunctionKeyPressed(functionKey);
            switch (functionKey.ButtonFunction)
            {
                case KeyboardKeyFunc.Function.Enter:
                    Enter();
                    break;
                case KeyboardKeyFunc.Function.Tab:
                    Tab();
                    break;
                case KeyboardKeyFunc.Function.ABC:
                    ActivateSpecificKeyboard(m_LastKeyboardLayout);
                    break;
                case KeyboardKeyFunc.Function.Symbol:
                    ActivateSpecificKeyboard(LayoutType.Symbol);
                    break;
                case KeyboardKeyFunc.Function.Previous:
                    MoveCaretLeft();
                    break;
                case KeyboardKeyFunc.Function.Next:
                    MoveCaretRight();
                    break;
                case KeyboardKeyFunc.Function.Close:
                    Close();
                    break;
                case KeyboardKeyFunc.Function.Shift:
                    Shift(!m_IsShifted);
                    break;
                case KeyboardKeyFunc.Function.CapsLock:
                    CapsLock(!m_IsCapslocked);
                    break;
                case KeyboardKeyFunc.Function.Space:
                    Space();
                    break;
                case KeyboardKeyFunc.Function.Backspace:
                    Backspace();
                    break;
                case KeyboardKeyFunc.Function.UNDEFINED:
                    Debug.LogErrorFormat("The {0} key on this keyboard hasn't been assigned a function.", functionKey.name);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public void Backspace()
        {
            if (InputField.selectionFocusPosition != InputField.caretPosition || InputField.selectionAnchorPosition != InputField.caretPosition)
            {
                if (InputField.selectionAnchorPosition > InputField.selectionFocusPosition)
                {
                    InputField.text = InputField.text.Substring(0, InputField.selectionFocusPosition) + InputField.text.Substring(InputField.selectionAnchorPosition);
                    InputField.caretPosition = InputField.selectionFocusPosition;
                }
                else
                {
                    InputField.text = InputField.text.Substring(0, InputField.selectionAnchorPosition) + InputField.text.Substring(InputField.selectionFocusPosition);
                    InputField.caretPosition = InputField.selectionAnchorPosition;
                }

                m_CaretPosition = InputField.caretPosition;
                InputField.selectionAnchorPosition = m_CaretPosition;
                InputField.selectionFocusPosition = m_CaretPosition;
            }
            else
            {
                m_CaretPosition = InputField.caretPosition;

                if (m_CaretPosition > 0)
                {
                    --m_CaretPosition;
                    InputField.text = InputField.text.Remove(m_CaretPosition, 1);
                    UpdateCaretPosition(m_CaretPosition);
                }
            }
        }

        public void Previous()
        {
            OnPrevious(this, EventArgs.Empty);
        }

        public void Next()
        {
            OnNext(this, EventArgs.Empty);
        }

        public void Enter()
        {
            if (SubmitOnEnter)
            {
                OnTextSubmitted?.Invoke(this, EventArgs.Empty);
                Close();
            }
            else
            {
                string enterString = "\n";
                m_CaretPosition = InputField.caretPosition;
                InputField.text = InputField.text.Insert(m_CaretPosition, enterString);
                m_CaretPosition += enterString.Length;
                UpdateCaretPosition(m_CaretPosition);
            }
        }

        public void Shift(bool newShiftState)
        {
            m_IsShifted = newShiftState;
            OnKeyboardShifted(m_IsShifted);

            if (m_IsCapslocked && !newShiftState)
            {
                m_IsCapslocked = false;
            }
        }

        public void CapsLock(bool newCapsLockState)
        {
            m_IsCapslocked = newCapsLockState;
            Shift(newCapsLockState);
        }

        public void Space()
        {
            m_CaretPosition = InputField.caretPosition;
            InputField.text = InputField.text.Insert(m_CaretPosition++, " ");
            UpdateCaretPosition(m_CaretPosition);
        }

        public void Tab()
        {
            string tabString = "\t";
            m_CaretPosition = InputField.caretPosition;
            InputField.text = InputField.text.Insert(m_CaretPosition, tabString);
            m_CaretPosition += tabString.Length;
            UpdateCaretPosition(m_CaretPosition);
        }

        public void MoveCaretLeft()
        {
            m_CaretPosition = InputField.caretPosition;
            if (m_CaretPosition > 0)
            {
                --m_CaretPosition;
                UpdateCaretPosition(m_CaretPosition);
            }
        }

        public void MoveCaretRight()
        {
            m_CaretPosition = InputField.caretPosition;
            if (m_CaretPosition < InputField.text.Length)
            {
                ++m_CaretPosition;
                UpdateCaretPosition(m_CaretPosition);
            }
        }

        public void Close()
        {
            OnClosed(this, EventArgs.Empty);
            gameObject.SetActive(false);
        }

        public void Clear()
        {
            ResetKeyboardState();
            if (InputField.caretPosition != 0)
            {
                InputField.MoveTextStart(false);
            }
            InputField.text = "";
            m_CaretPosition = InputField.caretPosition;
        }
        #endregion

        public void SetScaleSizeValues(float minScale, float maxScale, float minDistance, float maxDistance)
        {
            m_MinScale = minScale;
            m_MaxScale = maxScale;
            m_MinDistance = minDistance;
            m_MaxDistance = maxDistance;
        }

        #region Keyboard Layout Modes
        public void ShowAlphaKeyboard()
        {
            AlphaKeyboard.gameObject.SetActive(true);
            m_LastKeyboardLayout = LayoutType.Alpha;
        }

        private bool TryToShowAlphaSubkeys()
        {
            if (AlphaKeyboard.IsActive())
            {
                AlphaSubKeys.gameObject.SetActive(true);
                return true;
            }
            return false;
        }

        private bool TryToShowEmailSubkeys()
        {
            if (AlphaKeyboard.IsActive())
            {
                AlphaMailKeys.gameObject.SetActive(true);
                m_LastKeyboardLayout = LayoutType.Email;
                return true;
            }
            return false;
        }

        private bool TryToShowURLSubkeys()
        {
            if (AlphaKeyboard.IsActive())
            {
                AlphaWebKeys.gameObject.SetActive(true);
                m_LastKeyboardLayout = LayoutType.URL;
                return true;
            }
            return false;
        }

        public void ShowSymbolKeyboard()
        {
            SymbolKeyboard.gameObject.SetActive(true);
        }

        private void DisableAllKeyboards()
        {
            AlphaKeyboard.gameObject.SetActive(false);
            SymbolKeyboard.gameObject.SetActive(false);
            AlphaWebKeys.gameObject.SetActive(false);
            AlphaMailKeys.gameObject.SetActive(false);
            AlphaSubKeys.gameObject.SetActive(false);
        }

        private void ResetKeyboardState()
        {
            CapsLock(false);
        }
        #endregion Keyboard Layout Modes

        private void IndicateActivity()
        {
            ResetClosingTime();
            if (_audioSource == null)
            {
                _audioSource = GetComponent<AudioSource>();
            }
            if (_audioSource != null)
            {
                _audioSource.Play();
            }
        }

        private void ResetClosingTime()
        {
            if (CloseOnInactivity)
            {
                _closingTime = Time.time + CloseOnInactivityTime;
            }
        }

        private void CheckForCloseOnInactivityTimeExpired()
        {
            if (Time.time > _closingTime && CloseOnInactivity)
            {
                Close();
            }
        }

        // ================ 长按滑动输入逻辑 ================

        /// <summary>
        /// 处理按键按下事件：记录初始输入并激活长按检测
        /// </summary>
        public void OnKeyPressedDown(KeyboardValueKey key)
        {
            // 重置状态
            ResetKeyHighlights();

            currentPressedKey = key;
            firstPressedKey = key;
            targetReleaseKey = null;
            lastPreviewKey = null;
            pressStartTime = Time.time;
            isLongPressActive = false;
            isPressing = true;

            // 按下时立即输入初始值，并记录初始信息
            string initialValue = GetKeyValue(key);
            longPressStartCaretPosition = InputField.caretPosition; // 记录插入前的光标位置
            AppendValue(key); // 插入初始值
            longPressInitialLength = initialValue.Length; // 记录初始输入的长度
            longPressAppendLength = 0; // 初始无追加内容

            HighlightKey(key, pressedColor);
            OnLongPressStateChanged?.Invoke(false);
            OnKeyPreview?.Invoke(initialValue);
        }

        /// <summary>
        /// 处理指针进入按键事件：长按激活后，在初始内容后追加最新字符（仅保留最后一个）
        /// </summary>
        public void OnKeyPointerEnter(KeyboardValueKey key)
        {
            if (isPressing)
            {
                currentPressedKey = key;
                targetReleaseKey = key;

                // 重置高亮
                ResetKeyHighlights();

                if (isLongPressActive)
                {
                    // 长按激活状态：实时更新输入框
                    HighlightKey(key, longPressColor);

                    // 1. 获取当前按键的值
                    string currentValue = GetKeyValue(key);

                    // 2. 计算追加内容的起始位置（初始内容结束处）
                    int appendStartIndex = longPressStartCaretPosition + longPressInitialLength;

                    // 3. 若之前有追加内容，先删除
                    if (longPressAppendLength > 0)
                    {
                        // 确保删除范围合法
                        if (appendStartIndex + longPressAppendLength <= InputField.text.Length)
                        {
                            InputField.text = InputField.text.Remove(appendStartIndex, longPressAppendLength);
                        }
                        else
                        {
                            // 异常情况：重置追加长度
                            longPressAppendLength = 0;
                        }
                    }

                    // 4. 在初始内容后插入当前字符
                    InputField.text = InputField.text.Insert(appendStartIndex, currentValue);

                    // 5. 更新追加长度和光标位置
                    longPressAppendLength = currentValue.Length;
                    m_CaretPosition = appendStartIndex + currentValue.Length;
                    UpdateCaretPosition(m_CaretPosition);

                    // 6. 触发预览事件（显示当前追加的内容）
                    OnKeyPreview?.Invoke(currentValue);
                    lastPreviewKey = key;
                }
                else
                {
                    // 未激活长按：仅更新高亮
                    HighlightKey(key, pressedColor);
                }
            }
        }

        /// <summary>
        /// 处理按键释放事件：保持实时更新的结果
        /// </summary>
        public void OnKeyPointerUp(KeyboardValueKey key)
        {
            // 重置预览
            OnKeyPreview?.Invoke(null);

            // 重置所有状态
            ResetKeyHighlights();
            currentPressedKey = null;
            firstPressedKey = null;
            targetReleaseKey = null;
            lastPreviewKey = null;
            isLongPressActive = false;
            isPressing = false;
            longPressAppendLength = 0; // 重置追加长度记录

            // 触发长按状态结束事件
            OnLongPressStateChanged?.Invoke(false);

            // 松手时确认最终更新
            DoTextUpdated(InputField.text);
        }

        /// <summary>
        /// 高亮显示指定按键
        /// </summary>
        private void HighlightKey(KeyboardValueKey key, Color color)
        {
            if (key != null)
            {
                var button = key.GetComponent<Button>();
                if (button != null && button.image != null)
                {
                    button.image.color = color;
                }
            }
        }

        /// <summary>
        /// 重置所有按键颜色为默认
        /// </summary>
        private void ResetKeyHighlights()
        {
            foreach (var key in GetComponentsInChildren<KeyboardValueKey>())
            {
                var button = key.GetComponent<Button>();
                if (button != null && button.image != null)
                {
                    button.image.color = normalColor;
                }
            }
        }
    }
}