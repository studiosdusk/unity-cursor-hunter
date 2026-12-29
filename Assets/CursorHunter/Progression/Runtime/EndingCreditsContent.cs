using System.Collections.Generic;
using CursorHunter.Data;

namespace CursorHunter.Progression
{
    internal static class EndingCreditsContent
    {
        private const string Studio = "Dusk Studios";
        private const int CopyrightYear = 2026;
        private const string Team = "DongJunYoung\nKimSeonggi";
        private static string Label(string key, string fallback) => LocalizationCatalog.Get("ui.pets." + key, fallback);

        internal const string Title = "Cursor Hunter";
        internal static string Thanks => Label("thanks", "함께해 주셔서 감사합니다");

        internal static IEnumerable<(string heading, string body)> Sections()
        {
            yield return (Label("created_by", "제작 · 퍼블리싱"), Studio);
            yield return (Label("credits_design", "게임 기획"), Team);
            yield return (Label("credits_direction", "디렉팅"), Team);
            yield return (Label("credits_programming", "개발"), Team);
            yield return (Label("credits_art", "아트 · UI"), Team);
            yield return (Label("credits_audio", "음악 · 효과음"), Team);
            yield return (Label("credits_testing", "테스트"), Team);
            yield return (Label("credits_translation", "번역"), Team);
            yield return (Label("credits_tools", "개발 도구"),
                "Unity 6 · Unity Localization · TextMesh Pro\nSpine Runtimes · Esoteric Software\nDOTween · Demigiant\nNewtonsoft.Json · James Newton-King");
            yield return (Label("credits_visuals", "캐릭터 · 배경 · UI"),
                "LayerLab\n2D Characters – PetPack4\n2D Minimal – Enemy Monster2 · Icon Pack\n2D Maps – Age Battle Stages\nGUI Pro – Simple Casual · GUI – Casual Fantasy");
            yield return (Label("credits_effects", "시각 효과"),
                "Eric VFX Studio · Game VFX Mega Pack Vol. 2\nTornado · Cartoon Skill Vol. 2\nMagic Slash · Shield\nLayerLab · Cartoon Casual VFX Pack\n118 Sprite Effects Bundle");
            yield return (Label("credits_sounds", "사운드 리소스"),
                "CelerisLab\nThe Complete UI Sound Effects Library\nplinkfx · CC0 1.0\nSuno · Stable Audio 3 Medium");
            yield return (Label("credits_fonts", "글꼴"),
                "NanumSquareRound · NanumGothic\nBlack Han Sans · Noto Sans · Noto Sans KR\nNoto Sans JP · Noto Sans TC · ZCOOL KuaiLe\nRubik · Quicksand · MuseoModerno · Tilt Warp");
            yield return (string.Empty, LocalizationCatalog.Format("ui.pets.credits_copyright",
                "© {0} {1}. 모든 권리 보유.", CopyrightYear, Studio));
        }
    }
}
