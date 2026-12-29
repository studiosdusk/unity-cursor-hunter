using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Collections;
using UnityEngine.Localization;
using UnityEngine.ResourceManagement.AsyncOperations;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.Localization.Tables;

namespace CursorHunter.Data
{
    public static class LocalizationCatalog
    {
        // Existing UI code can still look up a key synchronously. The values come from
        // the same Unity tables as LocalizedString, and are indexed only once per locale.
        private static readonly string[] Tables = { "Common", "Combat", "Pet", "Info", "BossNames", "ResultUI", "TraitCard", "Relic" };
        private static readonly Dictionary<string, Dictionary<string, string>> Cache = new(StringComparer.Ordinal);
        private static readonly HashSet<string> Prepared = new(StringComparer.Ordinal);
        private static readonly Dictionary<string, string> KoreanLabels = new(StringComparer.Ordinal);
        private static Dictionary<string, string> current;
        private static Dictionary<string, string> korean;
        private static string[] supported;
        public static string Language { get; private set; } = "ko";
        public static event Action Changed;
        // A synchronous canvas rebuild must wait for both the localized text and its font.
        public static event Action AfterLanguageChanged;

        internal static void Reset()
        {
            Cache.Clear();
            Prepared.Clear();
            KoreanLabels.Clear();
            current = korean = null;
            supported = null;
            Language = GameLanguages.Default;
            Changed = null;
            AfterLanguageChanged = null;
        }

        private static readonly string[] NativeTables = { "Settings", "Research", "WorldStage", "Tutorial" };
        public static bool IsLoaded(string code) => Cache.ContainsKey(code);
        // SetLanguage may have indexed just the synchronous tables. Only Prepare
        // loads the remaining UI tables and populates the selected TMP font.
        public static bool IsPrepared(string code) => Prepared.Contains(code);

        // Keep the previous display language until the whole destination is ready.
        public static IEnumerator Prepare(Locale locale)
        {
            string code = LocaleCode.Normalize(locale.Identifier.Code);
            if (IsPrepared(code)) yield break;
            var database = LocalizationSettings.StringDatabase;
            var requests = new AsyncOperationHandle<StringTable>[Tables.Length + NativeTables.Length];
            for (int i = 0; i < requests.Length; i++)
                requests[i] = database.GetTableAsync(i < Tables.Length ? Tables[i] : NativeTables[i - Tables.Length], locale);
            var index = new StringTable[Tables.Length];
            var typography = LocalizedTypography.Settings;
            var source = typography != null ? typography.GetSourceFont(code) : null;
            var characters = source != null && source != typography.sourceFont
                ? new HashSet<char>("0123456789%+−×. ,:\u00a0") : null;
            for (int i = 0; i < requests.Length; i++)
            {
                var request = requests[i];
                if (!request.IsDone) yield return request;
                if (request.Status != AsyncOperationStatus.Succeeded || request.Result == null) yield break;
                if (i < index.Length) index[i] = request.Result;
                if (characters != null)
                    foreach (var entry in request.Result.Values)
                        if (!string.IsNullOrEmpty(entry.Value)) characters.UnionWith(entry.Value);
            }
            if (characters != null)
                yield return LocalizedTypography.PrepareCharacters(LocalizedTypography.GetFont(source), characters);
            Index(code, index);
            Prepared.Add(code);
        }

        private static void Index(string code, IEnumerable<StringTable> tables)
        {
            if (IsLoaded(code)) return;
            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var table in tables)
            {
                if (table == null) continue;
                foreach (var pair in table)
                {
                    string value = pair.Value.Value;
                    if (string.IsNullOrWhiteSpace(value)) continue;
                    var key = table.SharedData.GetKey(pair.Key);
                    if (string.IsNullOrEmpty(key)) continue;
                    texts.Add(key, value);
                    // Reverse lookup is restricted to legacy Korean labels in the old tree.
                    if (code == GameLanguages.Default && table.TableCollectionName == "Common")
                        KoreanLabels.TryAdd(value, key);
                }
            }
            Cache.Add(code, texts);
            if (code == GameLanguages.Default) korean = texts;
        }

        private static Dictionary<string, string> Resolve(string code)
        {
            if (!Cache.TryGetValue(code, out var texts))
            {
#if UNITY_EDITOR
                if (!Application.isPlaying)
                {
                    Index(code, Tables.Select(name => UnityEditor.AssetDatabase.LoadAssetAtPath<StringTable>(
                        (name == "TraitCard" || name == "Relic" ? "Assets/CursorHunter/Progression/ResearchPrototype/Localization/" :
                        "Assets/CursorHunter/App/Localization/") + name + "_" + code + ".asset")));
                    return Cache[code];
                }
#endif
                // Standalone scenes and explicit catalog clients may start without the App bootstrap.
                var locale = LocalizationSettings.AvailableLocales.GetLocale(code);
                if (locale == null) return korean;
                Index(code, Tables.Select(name => LocalizationSettings.StringDatabase.GetTable(name, locale)));
                texts = Cache[code];
            }
            return texts;
        }

        public static void SetLanguage(string language)
        {
            language = LocaleCode.Normalize(language);
            if (language == Language && current != null) return;
            supported ??= GameLanguages.ReadSupported();
            korean ??= Resolve(GameLanguages.Default);
            current = Resolve(GameLanguages.Resolve(language, supported));
            Language = language;
            Changed?.Invoke();
            AfterLanguageChanged?.Invoke();
        }

        public static string Get(string key, string fallback)
        {
            if (string.IsNullOrEmpty(key)) return fallback;
            if (current == null)
            {
                if (Application.isPlaying) return fallback;
                SetLanguage(Language);
            }
            if (current.TryGetValue(key, out string translated)) return translated;
            return korean.TryGetValue(key, out string value) ? value : fallback;
        }

        public static string[] KeysWithPrefix(string prefix)
        {
            if (current == null) SetLanguage(Language);
            if (string.IsNullOrEmpty(prefix)) return Array.Empty<string>();
            return korean.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
                .OrderBy(key => key, StringComparer.Ordinal)
                .ToArray();
        }

        public static string Format(string key, string fallbackFormat, params object[] arguments)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                Get(key, fallbackFormat),
                arguments ?? Array.Empty<object>());
        }

        internal static bool TryFindLabel(string text, out string key) => KoreanLabels.TryGetValue(text, out key);

        public static void BindKnown(TMP_Text text, string fallback)
        {
            if (text == null) return;
            LocalizedTypography.ApplyLineBreaks(text);
            if (current == null && !Application.isPlaying) SetLanguage(Language);
            var label = text.GetComponent<LocalizedTmpLabel>();
            if (string.IsNullOrEmpty(fallback))
            {
                if (label != null) label.Unbind();
                return;
            }
            if (current == null)
            {
                if (label == null) label = text.gameObject.AddComponent<LocalizedTmpLabel>();
                label.BindPending(fallback);
                return;
            }
            if (!KoreanLabels.TryGetValue(fallback, out var key))
            {
                if (label != null) label.Unbind();
                return;
            }
            if (label == null) label = text.gameObject.AddComponent<LocalizedTmpLabel>();
            // Keep Korean as the stable fallback even when the label was
            // created while English is active.
            label.Bind(key, fallback);
        }
    }
}
