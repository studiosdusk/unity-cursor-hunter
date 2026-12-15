using System;
using System.Collections;
using CursorHunter.Data;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using UnityEngine.ResourceManagement.AsyncOperations;

namespace CursorHunter.App
{
    /// <summary>One switch at a time. Unity releases the previous preload operation on a locale change.</summary>
    public sealed class LanguageSelectorController : MonoBehaviour
    {
        private const string PreferenceKey = "CursorHunter.Language";
        private static LanguageSelectorController instance;
        private string[] supported;
        private string requested;
        private bool initialized;
        private bool applying;
        private bool saveRequested;
        private int pendingStep;
        public event Action ChangeFailed;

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
            var initialization = LocalizationSettings.InitializationOperation;
            if (!initialization.IsDone) yield return initialization;
            if (initialization.Status != AsyncOperationStatus.Succeeded)
            {
                Debug.LogError("Could not initialize Unity Localization.", this);
                yield break;
            }
            string saved = PlayerPrefs.GetString(PreferenceKey, GameLanguages.Default);
            requested = GameLanguages.Resolve(saved, supported);
            initialized = true;
            QueueStep(pendingStep);
        }

        private void OnDestroy()
        {
            LocalizationSettings.SelectedLocaleChanged -= OnSelectedLocaleChanged;
            if (instance == this) instance = null;
        }

        public void Step(int direction)
        {
            if (!initialized)
            {
                pendingStep = (pendingStep + direction) % supported.Length;
                return;
            }
            // A scene or editor tool can change Unity's selected locale independently.
            // Use that locale as the starting point until the first input is queued.
            if (!applying)
                requested = GameLanguages.Resolve(LocalizationSettings.SelectedLocale?.Identifier.Code, supported);
            QueueStep(direction);
        }

        private void QueueStep(int direction)
        {
            int index = Array.IndexOf(supported, requested);
            requested = supported[(index + direction % supported.Length + supported.Length) % supported.Length];
            saveRequested |= direction != 0;
            if (!applying) StartCoroutine(ApplyRequested());
        }

        private IEnumerator ApplyRequested()
        {
            applying = true;
            try
            {
                // Combine multiple button events from the same frame. The selector lives
                // outside the settings panel so closing that panel cannot cancel a switch.
                if (saveRequested) yield return null;
                var locales = LocalizationSettings.AvailableLocales;
                var fallback = locales.GetLocale(GameLanguages.Default);
                if (fallback != null && !LocalizationCatalog.IsLoaded(GameLanguages.Default))
                    yield return LocalizationCatalog.Prepare(fallback);

                while (true)
                {
                    string code = requested;
                    var locale = locales.GetLocale(code);
                    if (locale != null && !LocalizationCatalog.IsLoaded(code))
                        yield return LocalizationCatalog.Prepare(locale);
                    if (requested != code) continue;
                    if (locale == null || !LocalizationCatalog.IsLoaded(code))
                    {
                        if (!saveRequested && code != GameLanguages.Default)
                        {
                            requested = GameLanguages.Default;
                            continue;
                        }
                        Reject(code);
                        yield break;
                    }

                    var previous = LocalizationSettings.SelectedLocale;
                    if (previous != locale) LocalizationSettings.SelectedLocale = locale;
                    var ready = LocalizationSettings.InitializationOperation;
                    if (!ready.IsDone) yield return ready;
                    if (!ready.IsValid() || ready.Status != AsyncOperationStatus.Succeeded)
                    {
                        if (previous != null && previous != locale)
                        {
                            LocalizationSettings.SelectedLocale = previous;
                            yield return LocalizationSettings.InitializationOperation;
                        }
                        Reject(code);
                        yield break;
                    }
                    if (requested != code) continue;
                    if (LocalizationSettings.SelectedLocale != locale)
                    {
                        if (!saveRequested)
                            requested = GameLanguages.Resolve(LocalizationSettings.SelectedLocale?.Identifier.Code, supported);
                        continue;
                    }
                    LocalizationCatalog.SetLanguage(code);
                    if (requested != code) continue;
                    if (saveRequested && PlayerPrefs.GetString(PreferenceKey) != code)
                    {
                        PlayerPrefs.SetString(PreferenceKey, code);
                        PlayerPrefs.Save();
                    }
                    yield break;
                }
            }
            finally
            {
                applying = false;
                saveRequested = false;
            }
        }

        private void Reject(string code)
        {
            requested = GameLanguages.Resolve(LocalizationCatalog.Language, supported);
            Debug.LogWarning("Missing language resources for " + code, this);
            ChangeFailed?.Invoke();
        }

        private void OnSelectedLocaleChanged(Locale locale)
        {
            if (!initialized || applying || locale == null || LocalizationSettings.SelectedLocale != locale) return;
            string code = GameLanguages.Resolve(locale.Identifier.Code, supported);
            if (code == requested && code == LocalizationCatalog.Language) return;
            requested = code;
            StartCoroutine(ApplyRequested());
        }
    }
}
