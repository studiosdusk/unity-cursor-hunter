using System.Globalization;
using CursorHunter.Contracts;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CursorHunter.Progression.ResearchPrototype
{
    /// <summary>The wallet can reveal exact balances when compact prices are close.</summary>
    public sealed class WalletAmount : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private TMP_Text label;
        private long amount;
        private bool inspecting;

        public void Set(TMP_Text text, long value)
        {
            label = text;
            label.raycastTarget = true;
            amount = value;
            Render();
        }

        public void OnPointerEnter(PointerEventData data) { inspecting = true; Render(); }
        public void OnPointerExit(PointerEventData data) { inspecting = false; Render(); }
        private void OnDisable() { inspecting = false; Render(); }

        private void Render()
        {
            if (label == null) return;
            label.text = inspecting ? amount.ToString("N0", CultureInfo.InvariantCulture) : CompactAmount.Format(amount);
            label.textWrappingMode = TextWrappingModes.NoWrap;
            if (!label.enableAutoSizing) label.fontSizeMax = label.fontSize;
            label.fontSizeMin = 9;
            label.enableAutoSizing = true;
        }
    }
}
