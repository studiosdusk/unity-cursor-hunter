using System;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CursorHunter.App
{
    public sealed class SettingsMenuRow : MonoBehaviour, IPointerEnterHandler
    {
        [SerializeField] private TMP_Text label;
        [SerializeField] private TMP_Text value;
        [SerializeField] private Slider slider;
        [SerializeField] private Toggle toggle;
        [SerializeField] private Button field;
        [SerializeField] private Image border;
        [SerializeField] private RectTransform chevron;

        public static readonly Color BorderColor = new Color32(112, 134, 150, 255);

        private static readonly Color Gold = new Color32(255, 194, 82, 255);
        private static readonly Color Sky = new Color32(120, 199, 242, 255);
        private Tween _hover;
        private float _toggleLabelWidth;
        private float _toggleX;
        private Vector4 _togglePadding;
        public const float SelectedScale = 1.07f;

        public TMP_Text Label => label;
        public TMP_Text Value => value;
        public Selectable Control => slider != null ? (Selectable)slider : toggle != null ? (Selectable)toggle : field;
        public RectTransform ControlBounds => border != null ? border.rectTransform : (RectTransform)slider.transform;
        public event Action<SettingsMenuRow> Pointed;

        public void BindPicker(Action open) => field.onClick.AddListener(open.Invoke);

        public void SetExpanded(bool expanded)
        {
            chevron.localRotation = Quaternion.Euler(0f, 0f, expanded ? 180f : 0f);
            border.color = expanded ? Sky : BorderColor;
        }

        public void BindToggle(Action<bool> changed) => toggle.onValueChanged.AddListener(changed.Invoke);

        public void ShowToggle(bool enabled)
        {
            toggle.SetIsOnWithoutNotify(enabled);
            border.color = BorderColor;
        }

        // The fullscreen row has spare room to the right. Keep the checkbox, hover
        // clearance and clickable area together when a longer translation needs it.
        public void FitToggleLabel()
        {
            if (toggle == null) return;
            var caption = label.rectTransform;
            var box = border.rectTransform;
            var hitArea = toggle.GetComponent<Image>();
            if (_toggleLabelWidth == 0)
            {
                _toggleLabelWidth = caption.sizeDelta.x;
                _toggleX = box.anchoredPosition.x;
                _togglePadding = hitArea.raycastPadding;
            }
            float preferred = Mathf.Ceil(label.GetPreferredValues(label.text, Mathf.Infinity, Mathf.Infinity).x);
            float shift = Mathf.Clamp((preferred - _toggleLabelWidth) * SelectedScale, 0, _togglePadding.z);
            caption.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, _toggleLabelWidth + shift / SelectedScale);
            box.anchoredPosition = new Vector2(_toggleX + shift, box.anchoredPosition.y);
            var padding = _togglePadding;
            padding.z -= shift;
            hitArea.raycastPadding = padding;
        }

        public void BindVolume(Action<float> changed)
        {
            slider.onValueChanged.AddListener(amount =>
            {
                changed(amount);
                ShowVolume(amount);
            });
        }

        public void ShowVolume(float amount)
        {
            slider.SetValueWithoutNotify(amount);
            slider.targetGraphic.SetVerticesDirty();
            value.text = Mathf.RoundToInt(amount * 100f) + "%";
        }

        public void OnPointerEnter(PointerEventData eventData) => Pointed?.Invoke(this);

        public void Highlight(bool selected, bool animate)
        {
            label.color = selected ? Gold : Color.white;
            if (slider != null)
                value.color = slider.targetGraphic.color = selected ? Gold : Sky;

            _hover?.Kill();
            float scale = selected ? SelectedScale : 1f;
            if (animate)
                _hover = label.transform.DOScale(scale, 0.14f).SetEase(Ease.OutCubic).SetUpdate(true);
            else
                label.transform.localScale = Vector3.one * scale;
        }

        private void OnDisable()
        {
            _hover?.Kill();
            _hover = null;
        }
    }
}
