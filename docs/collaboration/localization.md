# Cursor Hunter 텍스트와 언어 전환 기준

2026-12-22 기준. 새 화면과 기존 화면의 현지화 작업은 [설정창](../../Assets/CursorHunter/App/Prefabs/SettingsPanel.prefab)을 기준으로 한다. [UI 스타일 정책](ui-style-policy.md)의 폰트와 여백 원칙도 함께 적용한다.

## 원본과 책임

| 구분 | 관리 방법 |
|---|---|
| 원문과 번역 | [Data/Authoring](../../Assets/CursorHunter/Data/Authoring)의 기능별 엑셀 한 개가 해당 키를 소유한다. |
| 에디터 | [LocalizationWorkbook](../../Assets/CursorHunter/Data/Editor/LocalizationWorkbook.cs)이 표를 읽고 Unity String Table을 갱신한다. 각 기능은 필수 키, 서식 인수, 화면 규칙을 검사한다. |
| 런타임 | Unity Localization의 선택 로케일과 기능별 String Table을 사용한다. 게임 데이터와 저장 파일은 안정적인 콘텐츠 ID, 수치와 상태를 보관한다. |
| 화면 | 프리팹이 기본 글꼴, 재질, 크기, 줄 수와 여백을 정한다. 화면 코드는 표시 상태에 맞는 키와 인수를 넘기고 [한국어 폰트 테마](ui-style-policy.md#한국어-폰트-테마)를 연결한다. |
| 언어 공개 | [SupportedLanguages.json](../../Assets/CursorHunter/Data/Resources/GameData/SupportedLanguages.json)의 배열이 설정창의 공개 언어와 표시 순서를 결정한다. 기본 언어는 한국어다. |

고정 UI는 `settings.music`처럼 용도가 드러나는 키로 한 번 연결한다. 콘텐츠는 고정된 `textKey`에 `.title`, `.description` 등을 붙인다. 표시 문구, 번역, 행 번호, 화면 순서를 ID로 쓰지 않는다. 같은 ‘확인’도 용도에 따라 Confirm과 OK로 달라진다. 같은 동작과 맥락에서만 공통 키를 재사용한다. 수치와 조사, 단위가 들어가는 문장은 각 언어에서 문장 전체를 번역한다.

## 공개 언어와 폰트

설정창에는 아래 순서로 11개 언어를 표시한다. 아랍어 열은 번역 준비용으로 남겨 둔다.

| 언어 | 코드 | 설정창 글꼴 |
|---|---|---|
| 한국어, 영어 | `ko`, `en` | NanumSquareRound Bold |
| 일본어 | `ja` | Noto Sans JP Bold |
| 중국어 간체 | `zh-hans` | ZCOOL KuaiLe Regular |
| 중국어 번체 | `zh-hant` | Noto Sans TC Bold |
| 스페인어, 프랑스어, 독일어, 포르투갈어(브라질), 이탈리아어, 러시아어 | `es`, `fr`, `de`, `pt-br`, `it`, `ru` | Noto Sans Bold |

[원본 폰트](../../Assets/CursorHunter/UI/font/Locales)는 프로젝트에 포함하고 [라이선스 고지](../../Assets/StreamingAssets/ThirdPartyNotices)는 빌드에 동봉한다. [LocalizedTypography](../../Assets/CursorHunter/Data/Runtime/LocalizedTypography.cs)는 같은 원본을 사용하는 언어끼리 동적 TMP 폰트를 공유한다. 언어 목록에는 각 언어의 고유 이름을 해당 글꼴로 표시한다. 처음 전환할 때 12개 테이블의 문자를 모아 최대 96자씩 나누어 아틀라스에 추가한다. 로마 숫자처럼 전용 글꼴에 없는 문자는 기존 Noto Sans KR에서 찾는다.

## 설정 문구를 고칠 때

1. Unity의 **Tools > Cursor Hunter > Settings Text > Open Excel**에서 [SettingsText.xlsx](../../Assets/CursorHunter/Data/Authoring/SettingsText.xlsx)를 연다. `설정 표시 정보` 시트의 A열은 `키`, 이후 열의 제목은 `ko`, `en`, `ja`, `zh-Hans` 같은 언어 코드다. 메모가 필요하면 별도 시트를 쓴다.
2. 기존 행에서는 번역 셀만 바꾼다. `settings.confirm.keep`에는 남은 초를 넣을 `{0}`을 한 번 쓴다. `settings.reset.confirm_body`처럼 본문은 셀 안에서 직접 줄바꿈할 수 있다. 한 줄 항목에서는 짧은 표현을 쓴다.
3. 저장 후 Unity로 돌아오면 자동 적용된다. 플레이 중 수정은 Edit Mode로 돌아오면 처리한다. 수동 적용은 **Settings Text > Apply Excel**을 쓴다. 필수 키 누락, 중복 키, 중복 언어 코드, 공개 언어의 빈 번역, 수식, 잘못된 자리표시자와 잘못된 개행은 테이블을 쓰기 전에 거절한다.
4. Unity Console에서 화면 검수 결과를 확인한다. [설정 컬렉션](../../Assets/CursorHunter/App/Localization/Settings.asset), 언어별 테이블, Shared Data와 변경된 Addressables 그룹 및 메타 파일은 원본과 함께 관리한다. 생성 파일에 직접 입력한 문구는 다음 가져오기에서 덮어쓸 수 있다.

키의 값만 고치면 기존 Unity 키 ID를 유지한다. 행이나 언어 열을 삭제하면 생성 데이터에서도 대응 값이 제거된다. 키를 바꿀 때는 새 키와 참조를 먼저 추가한 뒤 사용처가 사라진 기존 키를 정리한다.

## 언어를 추가할 때

1. 기능별 엑셀의 해당 언어 열을 채운다. 열이 없으면 오른쪽에 추가한다. 공통 가져오기 도구는 대소문자와 밑줄을 정규화한다. 첫 번역이 들어오면 필요한 로케일과 테이블을 만든다. 비어 있는 예비 열은 건너뛴다. 번역문 자체는 사람이 작성한다.
2. 설정창의 언어 이름은 `settings.language.name.<코드>` 키를 쓴다. 기존 12개 로케일의 키는 준비되어 있다. 새로운 코드라면 이름 행을 추가하고 해당 언어에서 읽을 수 있는 이름을 쓴다.
3. 새 문자권에는 [TypographySettings](../../Assets/CursorHunter/Data/Resources/GameData/TypographySettings.asset)의 `localeFonts`에 폰트를 등록하고 글리프와 줄바꿈을 확인한다. 설정창의 한국어와 영어는 [한국어 폰트 테마](ui-style-policy.md#한국어-폰트-테마)의 NanumSquareRound-Bold SDF와 외곽선 없는 기본 머티리얼을 공유한다. 전용 폰트를 쓰다 돌아올 때 각 문구의 원래 스타일을 복원한다.
4. 출시할 언어만 `SupportedLanguages.json`에 추가한다. 공개 전에는 해당 언어를 포함한 작업 사본에서 설정창과 각 게임 화면을 점검한다. 번역 열이나 Unity Locale이 존재하는 것만으로 설정창에 노출되지 않는다. 기본 언어는 `ko`다.
5. 각 언어의 Addressables 그룹에 12개 테이블과 해당 언어 레이블, `Preload`가 저장됐는지 확인한다. 가져오기 도구는 테이블과 함께 해당 그룹을 저장하며, 기존 테이블의 주소가 사라졌다면 컬렉션에서 복구한다.

[LanguageSelectorController](../../Assets/CursorHunter/App/Runtime/LanguageSelectorController.cs)는 앱 초기화 후 `CursorHunter.Language`에 저장된 코드를 복원한다. 선택 가능한 상위 언어를 찾고 없으면 한국어를 쓴다. 언어 칸을 열면 바로 아래에 공개 순서대로 각 언어의 이름을 표시한다. 이름은 해당 언어의 Settings 테이블에서 읽고, 행을 누르면 해당 코드를 `SelectLanguage`에 전달한다. 선택한 언어의 테이블을 준비한 뒤 Unity 로케일과 [LocalizationCatalog](../../Assets/CursorHunter/Data/Runtime/LocalizationCatalog.cs)를 갱신한다. 연속 입력 중 이전 요청이 늦게 완료되면 그 요청은 적용하지 않는다. 새 언어 선택 UI도 이 경로를 사용한다. 화면이 꺼져 있어도 다시 열 때 최신 언어를 읽는다.

## 연출과 검수

- 설정 제목과 메뉴, 동작 버튼은 한 줄을 유지하고 기본 크기의 90%까지 축소한다. 여백이 부족하면 문구를 먼저 줄이고 같은 열의 레이아웃을 함께 조정한다. 버튼과 필수 경고는 말줄임 없이 읽을 수 있어야 한다.
- 설정 팝업은 본문 높이를 140~230 범위에서 늘리며 제목과 버튼은 가장자리를 따라간다. 본문은 최대 다섯 줄을 기준으로 검사한다. 다른 화면에서는 툴팁의 높이 조절, 카드의 줄 수 제한 등 화면별 규칙을 정한다.
- **Tools > Cursor Hunter > Localization > Validate Settings UI**는 공개 언어의 실제 설정 프리팹을 임시로 열어 크기, 줄 수, 글리프, 말줄임, 제목 옆 버섯의 공간과 선택 확대 시 조작부 여백을 검사한다. 엑셀을 적용할 때도 검사하고 문제가 있으면 키와 언어를 Console에 표시한다. 빌드 전에는 원본을 재검사한다. 문구 형식 오류는 빌드를 중단하고, 시각 검수 항목은 경고로 보고한다.
- **Stress Settings UI (+40%)**는 셀을 편집하지 않고 번역문에 길이의 약 40%만큼 W를 붙여 여유가 부족한 곳을 찾는다. 이 결과는 가상 문구에 대한 참고값이다. 실제 언어에서의 줄바꿈과 조형은 Game 뷰에서 확인한다.
- 회귀 검사는 `SettingsTextWorkbookTests`와 `SettingsPanelPlayModeTests`를 실행한다. 모든 공개 언어를 차례대로 선택한 뒤 한국어로 복귀한다. 재진입과 저장값 복원, 확인창, 긴 값과 호버 상태를 16:9, 4:3, 가로로 긴 화면에서 확인한다.

## 화면 설정 검수

- 전체 화면을 체크하면 테두리 없는 전체 화면, 해제하면 창 모드다. 체크박스와 해상도는 변경 즉시 적용을 요청하고 저장한다. 음량과 언어도 조작 즉시 반영한다.
- 해상도와 언어는 [설정창](settings-panel-design.md)의 선택칸 아래에 최대 네 행씩 펼친다. 선택된 행에 체크를 표시한다. 바깥을 클릭하면 목록만 닫고 뒤에 있는 버튼은 실행하지 않는다.
- 해상도 목록은 현재 모니터의 바탕 화면 크기와 적용된 크기를 맨 위에 두고 나머지 항목은 화면 비율별로 정렬한다. 주사율만 다른 항목은 합친다. 일반 후보는 1280×720 이상이며 더 작은 현재 창과 모니터 크기도 표시한다.
- 적용·게임 종료 버튼과 화면 설정 확인창은 사용하지 않는다. 목록에서 Esc를 누르면 목록만 닫고, 그 밖에서 Esc 또는 뒤로가기를 누르면 설정창을 닫는다. 이미 변경한 설정은 유지한다.
- `SettingsPanelPlayModeTests`에서 목록 정렬·중복 제거, 선택 즉시 저장, 닫기와 재진입 동작을 검사한다. 실제 표시 크기와 창 모드 전환은 데스크톱 빌드에서 확인한다.

## 기능별 원본

[기능별 엑셀](../../Assets/CursorHunter/Data/Authoring) 12개에 2026년 12월 23일 기준 1,034개 키를 관리한다. 공개 언어는 모든 키에 번역이 필요하다. 값만 수정할 때는 키와 행의 용도를 유지한다. 단위 앞 공백, 줄바꿈, `{0:00}`이나 `{seconds}` 같은 자리표시자는 표시 결과에 영향을 준다. 어순에 맞춰 인수의 위치를 바꿀 수 있다.

| 엑셀 | Unity 테이블 | 키 수 | 담당 문구 |
|---|---|---:|---|
| SettingsText | Settings | 47 | 설정, 해상도 목록, 언어 이름과 확인창 |
| CommonText | Common | 258 | 탭, 재화, 공통 상태, 저장 복구 |
| ResearchText | Research | 436 | 연구 제목·설명, 툴팁 |
| RelicText | Relic | 44 | 유물 20종과 보관소 |
| TraitCardText | TraitCard | 41 | 특성 카드와 공개·재설정·획득 상태 |
| PetText | Pet | 26 | 펫 이름, 도감, 구매와 획득 |
| StageText | WorldStage | 35 | 스테이지, 입장과 해금 |
| TutorialText | Tutorial | 12 | 연구·유물·특성·펫·월드와 전투 도움말 |
| CombatText | Combat | 19 | 전투 표시, 포기와 유물 효과 |
| BossNames | BossNames | 20 | 단계와 보스 ID로 연결한 이름 |
| ResultUIText | ResultUI | 38 | 전투 결과, 보상과 복귀 |
| InfoText | Info | 58 | 전체 정보창 항목, 상태와 수치 서식 |

- 연구 정의의 제목과 설명은 새 노드의 초안으로만 쓴다. 새 정의를 만든 뒤 `<textKey>.title`과 `<textKey>.description`을 ResearchText에 추가한다. 기존 한국어 미리보기와 실제 표시는 테이블을 우선한다.
- BossNames의 4행은 열 제목이다. A·B열의 단계와 ID는 유지하고 C열부터 번역을 입력한다. 펫과 보스의 표시 키는 `<ID>.name`이다. 보스 정의에 필요한 호환용 이름도 같은 엑셀에서 생성한다.
- 공용 JSON의 모든 키를 이관했다. 결과창과 겹쳤던 26개는 ResultUI에서 관리한다. 새 고정 문구는 `LocalizedTmpLabel.Attach`나 Unity의 `LocalizedString`에 명시적인 키를 연결한다. 숫자와 비용은 값을 바꾼 시점에만 다시 표시한다.
- Common·Combat·Pet·Info는 **Tools > Cursor Hunter > Localization > Apply Common, Pet, Combat and Info**로 한꺼번에 다시 적용할 수 있다. 저장 시 자동 적용도 지원한다.
- 설정창을 열어도 기존 탭과 팝업, 전투, 결과는 유지한다. 전투와 카드 공개, 결과 진행을 잠시 멈추고 복귀할 때 이어간다. `GameTextTableTests`로 번역 누락과 중복을 확인한다. `BattleResultPlayModeTests`와 `StageEntrancePlayModeTests`에는 언어 선택과 상태 보존 회귀 검사가 있다.

[기획서](localization-expansion-plan.md)와 [초기 조사 목록](localization-inventory.md)의 누락 건수는 이관 전 기준이다.
