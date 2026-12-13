# Cursor Hunter 텍스트와 언어 전환 기준

2026-12-13 확정. 새 화면과 기존 화면의 현지화 작업은 [설정창](../../Assets/CursorHunter/App/Prefabs/SettingsPanel.prefab)을 기준으로 한다. [UI 스타일 정책](ui-style-policy.md)의 폰트와 여백 원칙도 함께 적용한다.

## 원본과 책임

| 구분 | 관리 방법 |
|---|---|
| 원문과 번역 | [Data/Authoring](../../Assets/CursorHunter/Data/Authoring)의 기능별 엑셀 한 개가 해당 키를 소유한다. |
| 에디터 | [LocalizationWorkbook](../../Assets/CursorHunter/Data/Editor/LocalizationWorkbook.cs)이 표를 읽고 Unity String Table을 갱신한다. 각 기능은 필수 키, 서식 인수, 화면 규칙을 검사한다. |
| 런타임 | Unity Localization의 선택 로케일과 기능별 String Table을 사용한다. 게임 데이터와 저장 파일은 안정적인 콘텐츠 ID, 수치와 상태를 보관한다. |
| 화면 | 프리팹이 글꼴, 재질, 크기, 줄 수와 여백을 정한다. 화면 코드는 표시 상태에 맞는 키와 인수를 넘긴다. |
| 언어 공개 | [SupportedLanguages.json](../../Assets/CursorHunter/Data/Resources/GameData/SupportedLanguages.json)의 배열이 설정창의 공개 언어와 표시 순서를 결정한다. 현재 순서는 한국어와 영어다. |

고정 UI는 `settings.music`처럼 용도가 드러나는 키로 한 번 연결한다. 콘텐츠는 고정된 `textKey`에 `.title`, `.description` 등을 붙인다. 표시 문구, 번역, 행 번호, 화면 순서를 ID로 쓰지 않는다. 같은 ‘확인’도 용도에 따라 Confirm과 OK로 달라진다. 같은 동작과 맥락에서만 공통 키를 재사용한다. 수치와 조사, 단위가 들어가는 문장은 각 언어에서 문장 전체를 번역한다.

## 설정 문구를 고칠 때

1. Unity의 **Tools > Cursor Hunter > Settings Text > Open Excel**에서 [SettingsText.xlsx](../../Assets/CursorHunter/Data/Authoring/SettingsText.xlsx)를 연다. `설정 표시 정보` 시트의 A열은 `키`, 이후 열의 제목은 `ko`, `en`, `ja`, `zh-Hans` 같은 언어 코드다. 메모가 필요하면 별도 시트를 쓴다.
2. 기존 행에서는 번역 셀만 바꾼다. `settings.confirm.keep`에는 남은 초를 넣을 `{0}`을 한 번 쓴다. `settings.reset.confirm_body`처럼 본문은 셀 안에서 직접 줄바꿈할 수 있다. 한 줄 항목에서는 짧은 표현을 쓴다.
3. 저장 후 Unity로 돌아오면 자동 적용된다. 플레이 중 수정은 Edit Mode로 돌아오면 처리한다. 수동 적용은 **Settings Text > Apply Excel**을 쓴다. 필수 키 누락, 중복 키, 중복 언어 코드, 공개 언어의 빈 번역, 수식, 잘못된 자리표시자와 잘못된 개행은 테이블을 쓰기 전에 거절한다.
4. Unity Console에서 화면 검수 결과를 확인한다. [설정 컬렉션](../../Assets/CursorHunter/App/Localization/Settings.asset), 언어별 테이블, Shared Data와 변경된 Addressables 그룹 및 메타 파일은 원본과 함께 관리한다. 생성 파일에 직접 입력한 문구는 다음 가져오기에서 덮어쓸 수 있다.

키의 값만 고치면 기존 Unity 키 ID를 유지한다. 행이나 언어 열을 삭제하면 생성 데이터에서도 대응 값이 제거된다. 키를 바꿀 때는 새 키와 참조를 먼저 추가한 뒤 사용처가 사라진 기존 키를 정리한다.

## 언어를 추가할 때

1. 기능별 엑셀의 해당 언어 열을 채운다. 열이 없으면 오른쪽에 추가한다. 공통 가져오기 도구는 대소문자와 밑줄을 정규화한다. 첫 번역이 들어오면 필요한 로케일과 테이블을 만든다. 비어 있는 예비 열은 건너뛴다. 번역문 자체는 사람이 작성한다.
2. 설정창의 언어 이름은 `settings.language.name.<코드>` 키를 쓴다. 기존 12개 로케일의 키는 준비되어 있다. 새로운 코드라면 이름 행을 추가하고 해당 언어에서 읽을 수 있는 이름을 쓴다.
3. 새 문자권에는 [TypographySettings](../../Assets/CursorHunter/Data/Resources/GameData/TypographySettings.asset)의 `localeFonts`에 폰트를 등록하고 글리프와 줄바꿈을 확인한다. 한국어와 영어는 프리팹의 NanumSquareRound-Bold SDF와 개별 머티리얼을 유지한다. 전용 폰트를 쓰다 돌아올 때 각 문구의 원래 스타일을 복원한다.
4. 출시할 언어만 `SupportedLanguages.json`에 추가한다. 공개 전에는 해당 언어를 포함한 작업 사본에서 설정창과 각 게임 화면을 점검한다. 번역 열이나 Unity Locale이 존재하는 것만으로 설정창에 노출되지 않는다. 기본 언어는 `ko`다.

[LanguageSelectorController](../../Assets/CursorHunter/App/Runtime/LanguageSelectorController.cs)는 앱 초기화 후 `CursorHunter.Language`에 저장된 코드를 복원한다. 선택 가능한 상위 언어를 찾고 없으면 한국어를 쓴다. 좌우 화살표와 언어 이름 버튼은 공개 순서로 순환한다. Unity 언어 변경이 완료되면 기존 JSON 및 데이터 화면에는 `LocalizationCatalog`로 알린다. 새 언어 선택 UI도 이 경로를 사용한다. 화면이 꺼져 있어도 다시 열 때 최신 언어를 읽는다.

## 연출과 검수

- 설정 제목과 메뉴, 동작 버튼은 한 줄을 유지하고 기본 크기의 90%까지 축소한다. 여백이 부족하면 문구를 먼저 줄이고 같은 열의 레이아웃을 함께 조정한다. 버튼과 필수 경고는 말줄임 없이 읽을 수 있어야 한다.
- 설정 팝업은 본문 높이를 140~230 범위에서 늘리며 제목과 버튼은 가장자리를 따라간다. 본문은 최대 다섯 줄을 기준으로 검사한다. 다른 화면에서는 툴팁의 높이 조절, 카드의 줄 수 제한 등 화면별 규칙을 정한다.
- **Tools > Cursor Hunter > Localization > Validate Settings UI**는 공개 언어의 실제 설정 프리팹을 임시로 열어 크기, 줄 수, 글리프, 말줄임, 제목 옆 버섯의 공간과 선택 확대 시 조작부 여백을 검사한다. 엑셀을 적용할 때도 검사하고 문제가 있으면 키와 언어를 Console에 표시한다. 빌드 전에는 원본을 재검사한다. 문구 형식 오류는 빌드를 중단하고, 시각 검수 항목은 경고로 보고한다.
- **Stress Settings UI (+40%)**는 셀을 편집하지 않고 번역문에 길이의 약 40%만큼 W를 붙여 여유가 부족한 곳을 찾는다. 이 결과는 가상 문구에 대한 참고값이다. 실제 언어에서의 줄바꿈과 조형은 Game 뷰에서 확인한다.
- 회귀 검사는 `SettingsTextWorkbookTests`와 `SettingsPanelPlayModeTests`를 실행한다. 한국어 → 영어 → 한국어, 재진입과 저장값 복원, 확인창, 긴 값과 호버 상태를 16:9, 4:3, 가로로 긴 화면에서 확인한다.

## 적용 범위

설정창은 엑셀과 Unity 테이블로 전환했다. 결과창은 공통 가져오기 도구를 함께 사용한다. 연구, 특성, 유물, 튜토리얼, 월드의 기존 가져오기와 보스·펫 이름, 남은 공통 JSON 화면은 기능 단위로 이행한다. 연구 정의에만 있는 한국어를 먼저 엑셀 행으로 옮기고 현재 표시 결과와 대조한 뒤 원문 덮어쓰기를 해제한다. 기존 JSON의 키는 마지막 사용처를 전환한 뒤에 정리한다.
