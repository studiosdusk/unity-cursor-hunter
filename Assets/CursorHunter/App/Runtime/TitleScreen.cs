using UnityEngine;
using UnityEngine.UI;

namespace CursorHunter.App
{
    /// <summary>Owns the title controls and their two local dialogs. The app owns screen transitions.</summary>
    [DisallowMultipleComponent]
    public sealed class TitleScreen : MonoBehaviour
    {
        [SerializeField] private RectTransform layout;
        [SerializeField] private CanvasGroup menu;
        [SerializeField] private Button play, settings, credits, quit;
        [SerializeField] private GameObject creditsPanel, quitPanel;
        [SerializeField] private Button back, cancel, confirm;

        internal void Bind(AppUiRootController app)
        {
            play.onClick.AddListener(() => app.Navigate(app.ShowTrait));
            settings.onClick.AddListener(app.ShowSettings);
            credits.onClick.AddListener(() => Open(creditsPanel, back));
            quit.onClick.AddListener(() => Open(quitPanel, cancel));
            back.onClick.AddListener(() => Close(credits));
            cancel.onClick.AddListener(() => Close(quit));
            confirm.onClick.AddListener(ConfirmQuit);
        }

        private void OnEnable()
        {
            OnRectTransformDimensionsChange();
            Close(play);
        }

        private void OnRectTransformDimensionsChange()
        {
            if (layout == null) return;
            Rect bounds = ((RectTransform)transform).rect;
            Vector2 design = layout.sizeDelta;
            if (design.x > 0 && design.y > 0)
                layout.localScale = Vector3.one * Mathf.Min(bounds.width / design.x, bounds.height / design.y);
        }

        internal void SetSettingsOpen(bool open)
        {
            menu.interactable = menu.blocksRaycasts = !open;
            if (!open) settings.Select();
        }

        internal void Back()
        {
            if (creditsPanel.activeSelf) Close(credits);
            else if (quitPanel.activeSelf) Close(quit);
            else Open(quitPanel, cancel);
        }

        private void Open(GameObject panel, Button focus)
        {
            menu.interactable = menu.blocksRaycasts = false;
            menu.alpha = 0f;
            panel.SetActive(true);
            focus.Select();
        }

        private void Close(Button focus)
        {
            creditsPanel.SetActive(false);
            quitPanel.SetActive(false);
            menu.interactable = menu.blocksRaycasts = true;
            menu.alpha = 1f;
            focus.Select();
        }

        private static void ConfirmQuit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
