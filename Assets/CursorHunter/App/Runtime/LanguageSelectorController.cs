using System;
using System.Collections;
using CursorHunter.Data;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;

namespace CursorHunter.App
{
    /// <summary>Applies released locales through Unity and mirrors the result to legacy catalog listeners.</summary>
    public sealed class LanguageSelectorController : MonoBehaviour
    {
        private const string PreferenceKey = "CursorHunter.Language";
        private static LanguageSelectorController instance;
        private string[] supported;
        private bool initialized;
        private int pendingStep;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => instance = null;

        public static LanguageSelectorController EnsureRuntime()
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<LanguageSelectorController>();
            if (instance != null) return instance;
            return new GameObject("CursorHunter Language Selector").AddComponent<LanguageSelectorController>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            DontDestroyOnLoad(gameObject);
            supported = GameLanguages.ReadSupported();
            LocalizationSettings.SelectedLocaleChanged += OnSelectedLocaleChanged;
        }

        private IEnumerator Start()
        {
            yield return LocalizationSettings.InitializationOperation;
            initialized = true;
            string saved = PlayerPrefs.GetString(PreferenceKey, GameLanguages.Default);
            if (!Apply(GameLanguages.Resolve(saved, supported))) Apply(GameLanguages.Default);
            if (pendingStep != 0) Step(pendingStep);
        }

        private void OnDestroy()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
            if (instance == this) instance = null;
        }

        public void Step(int direction)
        {
            if (supported.Length < 2) return;
            if (!initialized)
            {
                pendingStep = (pendingStep + direction) % supported.Length;
                return;
            }
            var current = LocalizationSettings.SelectedLocale;
            string code = GameLanguages.Resolve(current?.Identifier.Code, supported);
            int index = Array.IndexOf(supported, code);
            string next = supported[(index + direction % supported.Length + supported.Length) % supported.Length];
            if (!Apply(next)) return;
            PlayerPrefs.SetString(PreferenceKey, next);
            PlayerPrefs.Save();
        }

        private static bool Apply(string code)
        {
            var locale = LocalizationSettings.AvailableLocales.GetLocale(code);
            if (locale == null) return false;
            if (LocalizationSettings.SelectedLocale != locale)
                LocalizationSettings.SelectedLocale = locale;
            else
                OnSelectedLocaleChanged(locale);
            return true;
        }

        private static void OnSelectedLocaleChanged(Locale locale)
        {
            if (locale != null && LocalizationSettings.SelectedLocale == locale)
                LocalizationCatalog.SetLanguage(locale.Identifier.Code);
        }
    }
}
