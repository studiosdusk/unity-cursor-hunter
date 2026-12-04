using UnityEngine;

namespace CursorHunter.Data
{
    [CreateAssetMenu(menuName = "Cursor Hunter/Tutorial Content")]
    public sealed class TutorialContentDefinition : ScriptableObject
    {
        public const string ResourceFolder = "TutorialContents";
        public const string TextTable = "Tutorial";

        [Tooltip("팝업 제목에 표시할 콘텐츠 아이콘입니다.")]
        public Sprite icon;
        [Tooltip("Tutorial 로컬라이제이션 테이블의 콘텐츠 이름 키입니다.")]
        public string titleKey;
        [Tooltip("Tutorial 로컬라이제이션 테이블의 콘텐츠 설명 키입니다.")]
        public string descriptionKey;

        public bool TryValidate(out string error)
        {
            if (icon == null || string.IsNullOrWhiteSpace(titleKey) || string.IsNullOrWhiteSpace(descriptionKey) ||
                titleKey == descriptionKey)
            {
                error = "튜토리얼 아이콘과 서로 다른 이름·설명 키가 필요합니다.";
                return false;
            }
            error = null;
            return true;
        }
    }
}
