using System;
using System.Collections.Generic;
using UnityEngine;

namespace CursorHunter.Data
{
    /// <summary>Release order for the selector. Work-in-progress translation columns stay private.</summary>
    public static class GameLanguages
    {
        public const string Default = "ko";
        [Serializable] private sealed class Options { public string[] languages = Array.Empty<string>(); }

        public static string[] ReadSupported()
        {
            var source = Resources.Load<TextAsset>("GameData/SupportedLanguages");
            var codes = source == null ? null : JsonUtility.FromJson<Options>(source.text)?.languages;
            if (codes == null || codes.Length == 0)
                throw new InvalidOperationException("SupportedLanguages에 공개 언어가 없습니다.");
            var unique = new HashSet<string>();
            for (int i = 0; i < codes.Length; i++)
            {
                codes[i] = LocaleCode.Normalize(codes[i]);
                if (!unique.Add(codes[i])) throw new InvalidOperationException("중복된 공개 언어 " + codes[i]);
            }
            if (!unique.Contains(Default)) throw new InvalidOperationException("기본 언어 ko가 필요합니다.");
            return codes;
        }

        public static string Resolve(string requested, string[] codes)
        {
            foreach (string candidate in LocaleCode.Fallbacks(requested))
                if (Array.IndexOf(codes, candidate) >= 0) return candidate;
            return Default;
        }
    }
}
