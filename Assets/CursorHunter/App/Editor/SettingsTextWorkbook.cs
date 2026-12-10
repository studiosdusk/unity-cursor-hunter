using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CursorHunter.Data;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Metadata;
using UnityEngine.Localization.Settings;

namespace CursorHunter.App.Editor
{
    /// <summary>SettingsText.xlsx is authoritative; the runtime UI catalog is generated from it.</summary>
    [InitializeOnLoad]
    public static class SettingsTextWorkbook
    {
        public const string Path = "Assets/CursorHunter/Data/Authoring/SettingsText.xlsx";
        private const string SheetName = "설정 표시 정보";
        private const string CatalogPath = "Assets/CursorHunter/Data/Resources/GameData/ui-localization.json";
        private const string LocalizationFolder = "Assets/CursorHunter/App/Localization";
        private const string LanguageNamePrefix = "settings.language.name.";
        private static bool pending;

        private static readonly string[] RequiredKeys =
        {
            "settings.title", "settings.audio", "settings.music", "settings.sound",
            "settings.display", "settings.resolution", "settings.fullscreen", "settings.language",
            "settings.resolution.choose", "settings.language.choose", "settings.language.fallback",
            "settings.quit", "settings.reset", "settings.on", "settings.off",
            "settings.quit.confirm_title", "settings.quit.confirm_body",
            "settings.reset.confirm_title", "settings.reset.confirm_body",
            "settings.display.confirm_title", "settings.display.confirm_body",
            "settings.confirm.keep", "settings.confirm.reset", "settings.confirm.quit",
            "settings.confirm.cancel", "settings.confirm.ok",
            "settings.reset.failed_title", "settings.reset.failed_body",
            "settings.language.name.ko", "settings.language.name.en"
        };

        [Serializable]
        private sealed class Catalog
        {
            public CatalogEntry[] entries;
        }

        [Serializable]
        private sealed class CatalogEntry
        {
            public string key;
            public string ko;
            public string en;
            public LocalizedText[] translations;
        }

        static SettingsTextWorkbook()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode && pending) Queue();
            };
            Queue();
        }

        internal static void Queue()
        {
            pending = true;
            EditorApplication.delayCall -= ImportWhenReady;
            EditorApplication.delayCall += ImportWhenReady;
        }

        private static void ImportWhenReady()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Queue(); return; }
            pending = false;
            try { Apply(); }
            catch (Exception e) { Debug.LogError("설정 문구 엑셀 적용 실패: " + e.Message); }
        }

        [MenuItem("Tools/Cursor Hunter/Settings Text/Open Excel")]
        private static void Open() => EditorUtility.OpenWithDefaultApp(System.IO.Path.GetFullPath(Path));

        [MenuItem("Tools/Cursor Hunter/Settings Text/Apply Excel")]
        public static void Apply()
        {
            ResultUiTextWorkbook.Row[] rows = ResultUiTextWorkbook.ReadRows(Path, SheetName);
            var keys = new HashSet<string>(rows.Select(row => row.Key), StringComparer.Ordinal);
            string[] missing = RequiredKeys.Where(key => !keys.Contains(key)).ToArray();
            if (missing.Length != 0)
                throw new InvalidDataException("필수 설정 문구 키가 없습니다: " + string.Join(", ", missing));

            foreach (ResultUiTextWorkbook.Row row in rows)
            {
                if (string.IsNullOrWhiteSpace(row.Values["ko"]) || string.IsNullOrWhiteSpace(row.Values["en"]))
                    throw new InvalidDataException(row.Key + "의 한국어 또는 영어 문구가 비어 있습니다.");
            }

            string[] languageCodes = rows
                .Where(row => row.Key.StartsWith(LanguageNamePrefix, StringComparison.Ordinal))
                .Select(row => row.Key.Substring(LanguageNamePrefix.Length))
                .Select(code => LocaleCode.Normalize(code))
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (languageCodes.Length < 2 || !languageCodes.Contains("ko") || !languageCodes.Contains("en"))
                throw new InvalidDataException("언어 이름 키에 ko와 en이 필요합니다.");

            Directory.CreateDirectory(LocalizationFolder);
            EnsureLocales(languageCodes);

            Catalog existing = JsonUtility.FromJson<Catalog>(File.ReadAllText(CatalogPath, Encoding.UTF8)) ?? new Catalog();
            var preserved = (existing.entries ?? Array.Empty<CatalogEntry>())
                .Where(entry => entry != null && !string.IsNullOrWhiteSpace(entry.key) &&
                                !entry.key.StartsWith("settings.", StringComparison.Ordinal))
                .ToList();

            foreach (ResultUiTextWorkbook.Row row in rows)
            {
                LocalizedText[] additional = row.Values
                    .Where(value => value.Key != "ko" && value.Key != "en" && !string.IsNullOrWhiteSpace(value.Value))
                    .Select(value => new LocalizedText { locale = value.Key, text = value.Value })
                    .ToArray();
                preserved.Add(new CatalogEntry
                {
                    key = row.Key,
                    ko = row.Values["ko"],
                    en = row.Values["en"],
                    translations = additional.Length == 0 ? Array.Empty<LocalizedText>() : additional
                });
            }

            File.WriteAllText(CatalogPath, JsonUtility.ToJson(new Catalog { entries = preserved.ToArray() }, true),
                new UTF8Encoding(false));
            AssetDatabase.ImportAsset(CatalogPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.SaveAssets();
        }

        private static void EnsureLocales(IEnumerable<string> codes)
        {
            if (LocalizationEditorSettings.ActiveLocalizationSettings == null)
            {
                var settings = ScriptableObject.CreateInstance<LocalizationSettings>();
                string settingsPath = LocalizationFolder + "/LocalizationSettings.asset";
                if (AssetDatabase.LoadAssetAtPath<LocalizationSettings>(settingsPath) == null)
                    AssetDatabase.CreateAsset(settings, settingsPath);
                else
                    UnityEngine.Object.DestroyImmediate(settings);
                LocalizationEditorSettings.ActiveLocalizationSettings =
                    AssetDatabase.LoadAssetAtPath<LocalizationSettings>(settingsPath);
                LocalizationSettings.StartupLocaleSelectors.Clear();
                LocalizationSettings.StartupLocaleSelectors.Add(
                    new SpecificLocaleSelector { LocaleId = new LocaleIdentifier("ko") });
                EditorUtility.SetDirty(LocalizationEditorSettings.ActiveLocalizationSettings);
            }

            Locale korean = EnsureLocale("ko", null);
            if (LocalizationSettings.ProjectLocale == null) LocalizationSettings.ProjectLocale = korean;
            foreach (string code in codes.Where(code => !string.Equals(code, "ko", StringComparison.Ordinal)))
                EnsureLocale(code, korean);
        }

        private static Locale EnsureLocale(string code, Locale fallback)
        {
            var locale = LocalizationEditorSettings.GetLocale(new LocaleIdentifier(code));
            if (locale != null) return locale;
            locale = Locale.CreateLocale(code);
            string path = LocalizationFolder + "/Locale-" + code + ".asset";
            AssetDatabase.CreateAsset(locale, path);
            if (fallback != null) locale.Metadata.AddMetadata(new FallbackLocale(fallback));
            EditorUtility.SetDirty(locale);
            LocalizationEditorSettings.AddLocale(locale);
            return locale;
        }
    }

    internal sealed class SettingsTextPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Contains(SettingsTextWorkbook.Path) || moved.Contains(SettingsTextWorkbook.Path) ||
                deleted.Contains(SettingsTextWorkbook.Path) || movedFrom.Contains(SettingsTextWorkbook.Path))
                SettingsTextWorkbook.Queue();
        }
    }

    internal sealed class SettingsTextBuildCheck : BuildPlayerProcessor
    {
        public override int callbackOrder => -1000;
        public override void PrepareForBuild(BuildPlayerContext context)
        {
            try { SettingsTextWorkbook.Apply(); }
            catch (Exception e) { throw new BuildFailedException("설정 문구 엑셀을 적용할 수 없습니다: " + e.Message); }
        }
    }
}
