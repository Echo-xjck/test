// Copyright (c) Microsoft Corporation.
// Licensed under the MIT License.

using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace Microsoft.MixedReality.Toolkit.Experimental.UI
{
    [RequireComponent(typeof(Button))]
    public class KeyboardValueKey : MonoBehaviour, IPointerDownHandler, IPointerEnterHandler, IPointerUpHandler
    {
        public string Value;
        public string ShiftValue;
        private TextMeshProUGUI m_Text;
        private Button m_Button;

        private void Awake()
        {
            m_Button = GetComponent<Button>();
        }

        private void Start()
        {
            m_Text = gameObject.GetComponentInChildren<TextMeshProUGUI>();
            if (m_Text != null)
            {
                m_Text.text = Value;
            }

            m_Button.onClick.RemoveAllListeners();
            m_Button.onClick.AddListener(FireAppendValue);

            if (NonNativeKeyboard.Instance != null)
            {
                NonNativeKeyboard.Instance.OnKeyboardShifted += Shift;
            }
        }

        private void FireAppendValue()
        {
            // 普通点击通过PointerUp处理
        }

        public void Shift(bool isShifted)
        {
            if (isShifted && !string.IsNullOrEmpty(ShiftValue) && m_Text != null)
            {
                m_Text.text = ShiftValue;
            }
            else if (m_Text != null)
            {
                m_Text.text = Value;
            }
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (NonNativeKeyboard.Instance != null)
            {
                NonNativeKeyboard.Instance.OnKeyPressedDown(this);
            }
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (NonNativeKeyboard.Instance != null)
            {
                NonNativeKeyboard.Instance.OnKeyPointerEnter(this);
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (NonNativeKeyboard.Instance != null)
            {
                NonNativeKeyboard.Instance.OnKeyPointerUp(this);
            }
        }
    }
}
