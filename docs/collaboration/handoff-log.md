# Cursor Hunter 협업 누적 인수인계 로그

이 문서는 두 담당자의 작업이 이어질 때마다 끝에 기록을 추가하는 누적 로그다. 이전
기록은 수정하지 않고, 현재 상태와 다음 합류에 필요한 경계를 함께 남긴다. 기획의
정본은 [cursor-hunter-game-design-v0.0.4.md](../cursor-hunter-game-design-v0.0.4.md),
현재 특성 화면의 실제 매핑은 [trait-ui-assets.md](trait-ui-assets.md)다.

## 이전 기준 (2026-09-21)

| 항목 | 값 |
|---|---|
| Unity | 6000.3.13f1 (Unity 6.3 LTS) |
| 작업 브랜치 | `feature/ui-stat` |
| 런타임 진입 | `Assets/CursorHunter/App/Scenes/Bootstrap.unity` (One Scene) |
| 개발 씬 | `CombatSandbox.unity`, `ProgressionSandbox.unity` |
| 준영 소유 | Stat/Skill/Monster 특성, 젬스톤 경제·밸런스, 저장·정산 데이터 |
| 승기 소유 | 일반·보스 전투, 커서 판정, 생성·타이머, 파훼, 스킬 실행, HUD·VFX |
| 공통 합류 | App 화면 전환, 읽기 전용 스냅샷 계약, 빌드 설정 |

특성 화면은 카탈로그 데이터로 행과 노드를 동적으로 만든다. 스탯은 공격력 10,
반경 11, 다중 클릭 5, 치명타 8, 젬 수집 5, 보스 공격력 5와 젬 해금·발견 15개로
구성한다. 스킬은 파이어볼·라이트닝 볼트·프리즈닝·허리케인·메테오·드래곤 브레스
6종×4노드(24개), 몬스터는 `Monster1`~`Monster20` 해금 20개와 종별 생산량 강화
60개다. 모든 행은 인접 노드를 런타임 선으로 연결하고, 노드 셀은 동일한 정사각형으로 그린다.

## 누적 변경 기록

### 2026-10-02 · 커서 기본 스탯과 특성 보너스 스냅샷 분리

- Main 씬의 `PlayerCombatStatsRuntime` 오브젝트에 `PlayerCombatStatsDefaults`를 추가했다. 이 컴포넌트가 모든 새 런의 커서 기본값을 소유하며, 런타임 컴포넌트는 매 런 시작 때 기본값과 현재 보유 특성 보너스를 합산해 이번 런 수치로 캡처한다.
- 공격력·공격 반경·공격 쿨타임·치명타 확률·보스 피해 특성을 절대값 지정에서 가산 보너스로 전환했다. 쿨타임 감소는 음수 delta이며 최종값은 0.05초 이상, 치명타 확률은 100% 이하로 제한한다. 필드 지속시간·스킬·몬스터 특성 처리는 유지하고, 설정된 공격력-스킬 피해 연동도 기본 공격력 대비 기존 비율 계산을 유지했다.
- `CursorCombatStatBonusesSnapshot`을 Contracts에 추가하고 HuntManager가 특성 상태로부터 스냅샷을 만들어 런타임 전투 스탯으로 전달한다. 스킬 스냅샷은 확장 가능하도록 별도 계약을 유지한다.
- 런타임 Inspector의 커서 반경 값은 실행 중 자동 공격 영역에 반영된다. 새 런을 시작하면 Defaults 컴포넌트 값과 구매 상태를 다시 합산한다.
- 새 `add` 계약에 맞춰 progression JSON Schema, 문서 생성 설명, 데이터 검사 스크립트를 갱신했다.
- 정적 협업 검사와 diff 공백 검사를 수행했다. Unity import/컴파일/Play Mode는 실행하지 않았다.

### v0.0.3~v0.0.4 기준 정리

- 준영과 승기의 담당 영역, One Scene + 모듈별 Sandbox, 디렉터리 소유권과 병합
  규칙을 `README.md`, `architecture.md`, `workflow.md`에 정리했다.
- 기본 게임 길이는 약 2시간 30분이다. 보스 HP와 일반 몬스터 물량은 후반으로 갈수록
  크게 증가하고, 해금한 일반 몬스터는 후반에도 계속 중첩 출현한다.
- 특성 화면의 한국어 기본 표시, Stat/Skill/Monster 탭, 좌측 젬 목록, 우측 요약·상세,
  전투 필드 배경, 정사각 노드와 연결선을 공통 방향으로 확정했다.

### 2026-09-15 · 특성 UI 프로토타입

- 파일: `Assets/CursorHunter/Progression/Runtime/TraitScreenController.cs`,
  `TraitCatalog.cs`, `Assets/CursorHunter/App/Scenes/Main.unity`.
- 카탈로그가 없을 때도 런타임 데모 카탈로그를 만들고, 카탈로그를 지정하면 같은
  화면 코드로 행·노드를 그리도록 했다.
- 스탯·스킬은 세로 스크롤, 몬스터 20종은 긴 가로 체인으로 탐색한다. 선택 상세,
  구매 가능·재화 부족·보스 잠금·선행 노드 상태를 같은 셀 규칙으로 표시한다.
- `Main.unity`의 직렬화 아이콘 배열과 몬스터 Body 스프라이트 순서를
  [trait-ui-assets.md](trait-ui-assets.md)에 기록했다.

### 2026-09-17 · 화질·아이콘 정리

- 작은 원본을 확대해 생기던 흐림을 줄이기 위해 특성 화면의 무기·젬·보스 아이콘을
  512px 스프라이트로 교체했다. 해당 `.meta`는 텍스처 압축을 끄고, 원본 PNG는
  변경하지 않았다.
- NanumGothic을 동적 48pt로 설정하고 Canvas 픽셀 퍼펙트와 UI 글자 1.18배 배율을
  적용했다. 행 높이와 젬 아이콘도 함께 키워 작은 Legacy Text가 뭉개지는 현상을
  완화했다.
- 아이콘 의미를 역할에 맞춰 검(공격력), 방패(반경), 활(다중 클릭), 별(치명타),
  가방(젬 수집), 해골(보스 공격력)로 통일했다. 스킬 첫 노드는 불·번개·방패·책·별
  계열을 분산하고, 후속 수치 노드는 검·방패·타이머를 공통으로 사용한다.
- 화질 점검에서 `combatBackgroundSprite`의 원본 `field_a.png`가 202×111 타일임을
  확인했다. 특성 화면은 이를 전체 화면으로 확대하지 않고 `Image.Type.Tiled`로 반복해
  저해상도 확대 블러를 줄인다. 최종 배경은 전투 맵 프리팹/`SpriteRenderer`를 직접
  렌더링하는 방식으로 교체할 수 있도록 이 임시 타일의 한계를 기록한다.
- 실제 경로·GUID는 [assets.md](assets.md)와 [asset-map.json](asset-map.json)에
  기록했다. 몬스터 아이콘은 지정된 `EnemyMonster 2/ResourcesData/Sprites`의
  Body 스프라이트를 `Monster1`~`Monster20` 순서로 사용한다.

### 2026-09-17 · 젬스톤 해금·랜덤 확률

- 젬스톤 슬롯은 보스 처치로 자동 추가하지 않는다. 게임 시작에는 가넷만 노출한다.
- Stat의 `stat.gemstone` 행에 다음 해금 순서를 둔다.

  `stat.gemstone.unlock.topaz → .unlock.amethyst → .unlock.sapphire → .unlock.diamond`

  해금 노드는 이전 해금 노드를 선행 조건으로 요구한다. 수집 방식(접촉 클릭 →
  반경 수집 → 넓은 수집 → 자동 수집)은 같은 행의 별도 노드로 유지한다.
- 해금된 종류의 랜덤 드롭 가중치는 다음 공식으로 계산한다.

  `weight = min(maxWeight, baseWeight + 발견 강화 횟수 × stepWeight)`

  `chance = weight / 해금된 모든 weight의 합 × 100`

- 기준값은 가넷 `70/+0`, 토파즈 `20/+5`, 자수정 `8/+3`, 사파이어 `3/+2`,
  다이아몬드 `1/+1`이다. 토파즈·자수정·사파이어·다이아몬드는 각각 발견 I·II
  두 노드를 갖는다. 발견 노드는 해금된 종류의 확률만 올리고 전체 합은 다시
  100%로 정규화한다.
- `TraitCatalog.TraitGemstoneDefinition`에 해금 노드 ID, 기본/증가/최대 가중치,
  발견 노드 접두사를 추가했다. 기존 5인자 생성자는 호환성을 위해 유지한다.
- `TraitScreenController`에 다음 프로토타입 API를 추가했다.
  - `IsGemstoneUnlocked(int index)`
  - `GetGemstoneDropWeight(int index)`
  - `GetGemstoneDropChance(int index)`
  - `TryRollGemstoneDrop(float normalizedRoll, out int gemstoneIndex)`
- 이 API는 화면과 카탈로그 검증용이다. 전투 모듈은 UI를 참조하지 않고, 첫 합류 때
  Progression이 계산한 읽기 전용 드롭 스냅샷을 `CombatSnapshot`에 전달한다.

## 합류 경계

1. 준영은 구매·저장·젬 가중치 계산을 담당하고, 승기는 받은 스냅샷으로 적 처치 시
   드롭을 선택한다. Combat에서 `TraitScreenController`나 ScriptableObject를 직접
   참조하지 않는다.
2. 런 시작 뒤 특성 구매는 허용하지 않는다. 구매 결과는 다음 런의 스냅샷에만 반영한다.
3. 젬 종류를 선택할 때 Combat은 자체 확률을 다시 만들지 않는다. `seed`와 전달받은
   가중치 표로 결정하고, 결과에는 안정적인 `gemstoneId`와 수량만 기록한다.
4. 보스 최초 처치 저장은 보스·스킬·몬스터 해금과 보상만 확정한다. 젬스톤 해금은
   Stat 구매 트랜잭션으로 별도 저장한다.
5. 계약을 바꿀 때는 생산자(Progression)·소비자(Combat)·테스트 더블을 같은 PR에서
   갱신하고, `schemaVersion`을 올린다. 양쪽이 동시에 `Main.unity`를 편집하지 않는다.

## 검증 상태

- 정적 점검: `git diff --check` 통과. `docs/collaboration/asset-map.json`은 JSON
  파서로 확인한다.
- 코드 위험 점검: 가중치 합과 곱셈은 `long` 중간값·상한 처리를 사용한다. 드롭 롤은
  할당 없이 실행하며, 잠긴 항목·빈 카탈로그·0 가중치·`roll == 1`·NaN 입력 경계를
  처리한다.
  UI 이벤트는 화면 수명에 맞춰 해제하고, Unity 오브젝트 접근은 메인 스레드에서만
  수행한다.
- 시각 캡처: `docs/collaboration/screenshots/`의 기존 PNG는 이전 레이아웃 기준이다.
  최신 512px 아이콘·확률 표시 캡처는 Mac이 잠겨 있어 아직 재생성하지 못했다. Mac을
  잠금 해제한 뒤 Unity 6000.3.13f1 Game View에서 Stat(가넷만 표시), Skill, Monster,
  젬 해금 상태를 다시 캡처하고 이 표를 갱신한다.
- `SetProgressionSnapshot(long, IReadOnlyList<long>, int)` 오버로드로 가넷을 포함한
  젬스톤 잔액 배열을 읽기 전용 프로필 스냅샷으로 전달할 수 있다. 기존 가넷·보스 단계
  전용 호출도 유지한다. 실제 저장·전투 드롭 지급은 첫 합류에서 Progression 서비스로
  옮긴다.

## 다음 합류 작업

- 준영: `TraitCatalog`를 ScriptableObject 인스턴스로 분리하고 구매·저장 서비스가
  젬 해금과 발견 강화 횟수를 영구 보존하도록 연결한다. 가중치 표를 읽기 전용
  `CombatSnapshot`으로 내보낸다.
- 승기: 스냅샷의 가중치와 seed로 처치 시 젬 종류를 선택하고, `RunProgress`에 실제
  `gemstoneId`·수량을 누적한다. UI나 VFX에서 지갑을 직접 변경하지 않는다.
- 함께: 시작 가넷 1종 → Stat에서 토파즈 해금 → 발견 I·II 구매 → 다음 런에서
  확률 재정규화와 전체 잔액 스냅샷이 보이는 최소 루프를 확인한다. 이후 보스·일반 몬스터·스킬을
  기존 2시간 30분 밸런스 표에 맞춰 연결한다.

### 2026-09-18 · 최신 확정 진행 카탈로그·확장 탭

- 담당: 준영. 영향 파일: `Assets/CursorHunter/Progression/Runtime/TraitCatalog.cs`,
  `TraitScreenController.cs`, `Main.unity`, `docs/cursor-hunter-game-design-v0.0.4.md`,
  `docs/collaboration/contracts.md`, `trait-ui-assets.md`.
- Stat을 공격력 10, 반경 11, 다중 클릭 5, 치명타 8, 젬 수집 5, 보스 공격력 5와
  젬스톤 해금·발견 15개로 재구성했다. 자동 무한 클릭은 마지막 노드이며 8회·16회와
  초당 횟수 분기는 제거했다. 반경은 미세 확대 5단계 뒤 1/32·1/16·1/8·1/4·전체로
  이어지고, 치명타는 5·10·20·30·50·75·100%를 사용한다.
- Skill 탭을 6종(파이어볼, 라이트닝 볼트, 프리즈닝, 허리케인, 메테오, 드래곤 브레스)으로
  줄이고 각 행을 해금+피해량+범위+쿨타임 4노드로 통일했다. 스킬별 전용 젬스톤 비용과
  드래곤 브레스 v4 해금 계약을 추가했다.
- Monster 탭에 해금 20종과 생산량 3단계 60노드를 분리했다. 전리품 탭(일반 20+보스 5)은
  `acquisitionOnly`, 펫 탭은 1마리 자동 공격과 4단계 강화로 추가했다.
- `TraitNodeDefinition.CostGemstoneId`·`AcquisitionOnly`를 추가하고, UI 구매·환불이
  가넷 외 젬스톤 잔액을 사용하도록 변경했다. 씬에는 드래곤 젬, 전리품, 펫 아이콘 배열을
  연결했다.
- 2시간 30분 목표에 맞춰 v1~v5 누적 시간, 스킬/몬스터/젬 해금, Monster1~20 HP·젠
  주기 초안을 문서와 계약에 기록했다. 몬스터 HP·전투 수치는 Combat 플레이테스트 뒤
  `balanceVersion`을 올려 조정한다.
- Unity Editor 로그에서 `CursorHunter.Progression.dll` 스크립트 컴파일 성공을 확인했다.
  Unity 6000.3.13f1 Main 씬을 Play Mode로 실행해 Stat/Skill/Monster/Loot/Pet 탭을
  순서대로 열었고, 5개 탭·2개 몬스터 행·전리품 도감·펫 행이 렌더링되는 것을 확인했다.
  이번 확인은 Game View의 16:10 미리보기였으므로 실제 빌드 해상도별 폰트 크기와 긴
  가로 스크롤은 별도 캡처 단계에서 다시 확인한다.

- 젬스톤 해금 비용은 직전 단계 재화(토파즈는 가넷, 자수정은 토파즈 등)로,
  해금 후 발견 I·II는 해당 젬스톤으로 차감하도록 비용 ID를 보정했다. 잠긴 재화를
  요구하는 구매 노드는 만들지 않는다.
- 전투 밸런스 초안도 최신 기획의 현재 절에 명시했다. 보스 HP는
  `1,300 → 12,000 → 180,000 → 18,000,000 → 2,700,000,000`, 스킬 기본 계수는
  `4A / 8A / 12A / 6A×6 / 40A / 250A` 순서다. 실제 전투 연결 후 60초 런 로그로
  `balanceVersion`을 올려 재조정한다.

### 2026-09-21 · 해상도·저장·테스트 해금·전투 스냅샷 연결

- 담당: 준영. 영향 파일: `TraitScreenController.cs`, `TraitCatalog.cs`,
  `TraitProgressionStore.cs`, `ProgressionCombatSnapshot.cs`, `CombatSnapshot.cs`,
  `HuntManager.cs`, `DisplayQualityBootstrap.cs`, `Main.unity`, ProjectSettings 및
  최신 기획서.
- 특성 UI의 모든 노드를 테스트 모드에서 선행 조건·보스 조건 없이 확인하도록 열었다.
  기본 테스트 플래그는 `testModeUnlockAll=true`, `testModeFreeUpgrades=true`이며 출시
  전 일반 모드에서 끈다. 상세 패널에 `강화/해금` 옆 `취소`를 추가했고, 연결된 다음
  노드가 구매된 경우 역순 취소만 허용한다.
- 구매·취소·초기화 결과를 `PlayerPrefs` JSON 프로토타입 저장소에 기록한다. 저장 실패는
  메모리 변경을 유지하되 경고를 남기며, 정식 출시 전 파일/클라우드 저장 서비스로 교체한다.
  `전체 정보` 팝업은 현재 구매 노드와 전투 스냅샷을 스크롤로 보여준다.
- 스킬 강화 노드는 해금·피해량·범위·쿨타임 모두 해당 스킬 기본 아이콘을 재사용한다.
  Monster1~20은 각각 `해금 → 생산량 I → II → III` 한 행으로 묶었고 생산량 노드는
  같은 몬스터 아이콘과 주황색 테두리를 사용한다. 노드는 5개 단위로 자동 개행하고
  세로 커넥터를 이어 붙인다.
- `Contracts/Runtime/ProgressionCombatSnapshot.cs`에 읽기 전용 스킬·몬스터 배열과
  `CombatSnapshot` 확장을 추가했다. Progression은 런 시작 시 공격력·반경·다중 타격·
  치명타·보스 배율·스킬·몬스터 값을 복사하고, App/HuntManager는 Combat과 SpawnPlan에
  전달한다. Combat은 Progression UI·저장 파일을 직접 참조하지 않는다. 현재 단일
  MonsterDefinition을 먼저 연결하며 다중 종 SpawnPlan은 다음 전투 작업에서 확장한다.
- Standalone 기본 해상도를 1920×1080으로 올리고 Ultra 품질의 4x MSAA, 비등방성 필터,
  수직 동기화를 적용했다. Canvas는 1920×1080 기준 중간 스케일과 비픽셀 스냅으로
  창 크기 변경 시 동적 텍스트가 뭉개지는 현상을 줄인다.
- 정적 검증: `python3 tools/validate_collaboration.py` 통과, `git diff --check` 통과.
  Unity import/compile/Play Mode는 이 환경의 정적 검증 범위에 포함되지 않아 Editor에서
  재생 후 Console과 1920×1080/1280×720 캡처를 다시 확인해야 한다.

### 2026-09-21 · 후속 UI·품질 정합성 보정

- 젬 수집 원장을 최신 요청에 맞춰 5상태로 통일했다: `접촉 클릭 → 접촉 자동 → 자석
  → 자석 반경 확대 1~2 → 화면 전체 자동 수집`. 카탈로그 ID는
  `stat.gemstone.01~05`이며 스탯 총 노드는 69개(기본 54 + 젬 해금·발견 15)다.
- `전체 정보` 팝업의 ContentSizeFitter에 세로 레이아웃을 추가해 구매 항목이 많아져도
  내용 높이를 계산하고 ScrollRect로 끝까지 읽을 수 있게 했다.
- QualitySettings의 기본 품질 인덱스를 Ultra(5)로 맞추고, 런타임 부트스트랩의 4x MSAA·
  비등방성 필터·수직 동기화와 함께 Editor의 낮은 품질 기본값이 남지 않게 했다.
- Unity Play Mode에서 Main → 특성 → Skill/Monster 탭과 `전체 정보` 오버레이를 확인했다.
  Game View 축소 미리보기 자체는 실제 빌드 해상도 판정이 아니므로 1920×1080 Standalone과
  1280×720 창에서 별도 캡처를 진행한다.

### 2026-09-21 · 전체 정보 Key/Value 정리

- `TraitScreenController`의 `전체 정보` 팝업을 단일 줄바꿈 Text에서 동적 레이아웃으로
  변경했다. `현재 전투 적용값 → 탭 → 카테고리 → Key | Value 행 → 젬스톤 보유·드롭` 순서로
  구성하며, 각 노드는 `적용됨`, `미적용`, `잠김`, `전투 중 확률 획득` 상태를 Value 열에
  표시한다.
- 스킬은 스킬 종류 아래에 해금·피해량·범위·쿨타임을, 몬스터는 Monster1~20 아래에
  해금·생산량 I/II/III을 각각 Key/Value로 노출한다. 팝업은 기존 ScrollRect 안에서
  동적으로 높이를 계산하므로 항목 수가 늘어도 잘리지 않는다.

### 2026-09-21 · 실제 렌더링 화질 보정

- `field_a.png`는 원본이 202×111인 단색 필드 타일이므로 `Main.unity`의 `field_a`
  `SpriteRenderer`를 원본 크기 기준 `Tiled` 모드(48×28)로 변경했다. 기존처럼
  100배로 한 장을 늘리지 않아 카메라가 보는 영역에서 텍스처를 불필요하게 확대하지 않는다.
- Main 씬에서 사용하는 PNG 68개의 `DefaultTexturePlatform`·`Standalone` 텍스처 압축을
  끄고 압축 품질을 100으로 맞췄다. 원본 픽셀 수가 낮은 에셋의 디테일을 새로 만들 수는
  없지만, UI 아이콘·몬스터·맵 장식의 JPEG 계열 압축 번짐은 줄어든다. 모바일·WebGL
  플랫폼 설정은 기존 값을 유지해 메모리 사용량을 불필요하게 늘리지 않는다.
- `UniversalRP.asset`을 4x MSAA로 설정하고 `DisplayQualityBootstrap`에서 전역 mipmap
  제한을 0으로 강제한다. 품질 설정은 렌더링 샘플링을 보정하며, 에디터 Game View의
  축소 미리보기 자체는 품질 측정에서 제외한다. 검증 시 Game View를 `Full HD (1920×1080)`
  또는 `WXGA (1366×768)`로 선택하고 Scale을 Fit/1x로 맞춘다.

### 2026-09-21 · 특성 액션 UX·전투 정보 접근·HP 바·밸런스 검증

- 담당: 준영. 영향 파일: `TraitScreenController.cs`, `PrototypeRunHud.cs`,
  `MonsterHealthBarView.cs`, `WalkerStumpTarget.cs`, `TraitCatalog.cs`,
  `docs/cursor-hunter-game-design-v0.0.4.md`.
- 특성 상세 패널의 액션을 중앙 행으로 재배치했다. 왼쪽은 `강화/해금`, 오른쪽은
  `노드 초기화`이며, 하단 전역 액션은 `전체 초기화`로 구분한다. 노드 초기화는
  다음 구매 노드가 남아 있으면 역순을 요구하고, 전체 초기화는 테스트 구매분을 모두
  환불한 뒤 시작 상태를 다시 구성한다. 코드 메서드도 `ResetSelectedNode`로 명시했다.
- `TraitScreenController`의 `전체 정보` 팝업을 TraitPanel 하위가 아니라 활성 Canvas
  하위에 만들도록 바꿨다. 따라서 Trait 화면을 닫은 일반·보스 Field에서도 HUD의
  `전체 정보` 버튼이 같은 팝업을 열 수 있다. 팝업은 `Key | Value` 표를 유지하고,
  열려 있는 동안 Canvas 레이캐스트가 전투 클릭을 가린다. 런 시작 시 App이 전달한
  `ProgressionCombatSnapshot`을 결과 화면까지 고정해, 전투 중 UI 상태가 바뀌어도
  팝업의 적용값이 실제 런과 달라지지 않게 했다.
- `PrototypeRunHud`에 우측 상단 `전체 정보` 버튼을 동적으로 추가했다. 시작 시
  `TraitScreenController`를 비활성 오브젝트까지 검색하고, 버튼 클릭 때 최신 스냅샷·
  해금·젬스톤 데이터를 다시 구성한다. 보스 HUD가 같은 HUD를 사용해도 같은 접근
  경로를 재사용한다.
- 일반 몬스터 `WalkerStumpTarget`에 `MonsterHealthBarView`를 붙였다. 생성·피격 후
  1.25초 동안 월드 공간 HP 바를 표시하고, 남은 비율에 따라 초록·노랑·빨강으로
  바뀐다. 체력바 SpriteRenderer는 전투 콜라이더 bounds에서 제외해 공격 판정이
  넓어지지 않도록 했다. 정적 흰 픽셀 Sprite 1개를 공유해 개체별 텍스처 할당과
  per-frame 메모리 할당을 피한다.
- 설계 시뮬레이션에서 2클릭/초·치명타 2배·스킬 강화 완료·자동 10회/초를 가정했다.
  보스 초안 HP를 `1,300 → 12,000 → 90,000 → 240,000 → 1,800,000`으로 조정했고,
  예상 처치 시간은 약 30초·43초·51초·40초·55초다. 이는 Combat 스킬·치명타·자동화
  연결 전의 설계 계산이며, 실제 60초 런 로그가 쌓이면 `balanceVersion`만 올려 한 축씩
  조정한다. 자동 무한 노드는 v4 처치 후 사용할 수 있도록 카탈로그 요구 티어를 4로
  맞췄다.
- 기획서 `B08`에 펫 원장(기본 1마리, 반경·피해·주기·대상 수), 일반/보스 전리품
  확률·중복 변환·Key/Value 표기, 수확량·스킬 충전·전리품 행운 확장 Stat 후보와
  150분 시뮬레이션 가정을 누적했다. 새 확장 Stat은 아직 Combat 계약에 필드를
  추가하지 않았으므로 설계 후보로만 유지하며, 현재 런 스냅샷 값은 기존 필드와
  동일하게 불변 복사한다.
- 검증 시 확인할 항목: Unity Console의 `error CS`, `NullReferenceException`,
  `LogAssemblyErrors`, 일반 Field에서 HP 바가 콜라이더를 확장하지 않는지, Field HUD
  `전체 정보`가 팝업을 열고 닫은 클릭이 공격으로 전달되지 않는지, Trait 상세에서
  두 버튼이 겹치지 않는지.
- `DisplayQualityBootstrap`에서 고정 DPI 계수와 `ScalableBufferManager` 버퍼를 1:1로
  맞춰 낮은 동적 해상도 버퍼가 Play Mode에 남지 않도록 했다. Game View 축소 배율은
  실제 빌드 해상도와 다르므로 Full HD/창모드 캡처로 별도 확인한다.

### 2026-09-21 · 현재 상태·인수인계 통합본

- `docs/collaboration/current-state-handoff-v0.0.4.md`를 추가했다. 최신 Stat·Skill·Monster·
  젬스톤·전리품·펫 규칙, 150분 밸런스 표, 화면 UX, 구현 완료/부분/미착수 범위,
  Progression→App→Combat 계약, 담당별 다음 작업을 한 문서로 묶었다.
- `docs/collaboration/README.md`에서 새 문서를 첫 읽기 문서로 연결했다. 기존 기획서와
  누적 로그는 상세 원문·변경 이력으로 유지한다.

### 2026-09-21 · 일반 필드 시간·치명타·드롭·전리품 조각 계약

- 담당: 준영. 영향 파일: `TraitCatalog.cs`, `TraitScreenController.cs`,
  `ProgressionCombatSnapshot.cs`, `HuntManager.cs`, `CombatRunController.cs`,
  `RunResult.cs`, `SpawnSnapshot.cs`, `MonsterDefinition.cs`, `WalkerStumpTarget.cs`,
  `TraitProgressionStore.cs`, `PrototypeRunHud.cs`.
- 일반 필드 시간을 `15초 → 20/25/30/35/40/45/50/55/60초` 10상태로 추가했다. 노드 비용은
  `0/15/35/65/110/180/280/420/600/850 가넷`이며 `ProgressionCombatSnapshot`의
  `NormalFieldDurationSeconds`로 런 시작에 고정된다. `HuntManager.GetRunDuration`은
  일반 필드에만 이 값을 적용하고 보스는 항상 60초를 반환한다.
- Main 씬의 현재 일반 필드 반경 초안(`cursor_image` 스케일 2, 원형 콜라이더 반경
  0.86269045, RangeMultiplier 1)을 기본값으로 명시했다. 반경 Stat은 이 기준에 배율만
  적용하며 원본 씬 콜라이더를 덮어쓰지 않는다.
- `CombatRunController`가 SeededRandom으로 타격마다 치명타를 판정하고, 보스 모드에는
  `BossDamageMultiplier`, 치명타에는 2배 피해를 적용한다. `CriticalHit` 이벤트와 HUD의
  `치명타! ×2` 알림으로 발동 사실을 확인할 수 있다. 이벤트 리스너는 OnDisable에서
  해제해 중복 구독을 막는다.
- `ResourceRewardSnapshot`·`RunResult.Rewards`를 추가해 가넷·보너스 젬스톤·전리품
  조각을 한 결과에 기록한다. Monster balance와 SpawnSnapshot에는 HP·젠 주기·가넷
  보상·보너스 젬스톤 확률·전리품 조각 확률을 함께 복사한다. `HuntManager`는 Eligible
  결과를 `TraitScreenController.GrantResourceRewards()`로 저장하고 같은 `RunId`를
  메모리에서 두 번 정산하지 않는다.
- 전리품은 `fragment.loot.*` 전용 잔액을 사용하고 최초 1, 이후 2/3/5/10 조각 비용의
  노드를 카탈로그에 추가했다. `TraitProgressionStore`가 조각 지갑을 JSON으로 저장하며,
  정산은 `GrantResourceRewards`를 중복 이벤트 검증 뒤 한 번만 호출한다. 개별
  `GrantLootFragments`는 외부 정산 서비스가 특정 조각만 지급할 때 사용하는 보조 API다.
- `TraitBossRewardDefinition`에 v1~v5 기본 가넷·보너스 젬스톤·조각 확률·최초 조각
  보너스를 추가했다. 상세 수치는 통합 인수인계 문서와 게임 기획서의 보상 원장을 따른다.
- `docs/collaboration/current-state-handoff-v0.0.4.md`, `architecture.md`,
  `docs/cursor-hunter-game-design-v0.0.4.md`에 비용 원장, 몬스터 드롭/젠, 보스 보상,
  승기용 스냅샷 읽기 코드와 15~60초 정책을 반영했다.
- 검증: `git diff --check`, `python3 tools/validate_collaboration.py` PASS. Unity 에디터의
  다음 스크립트 리컴파일 후 Console에서 `error CS`, `NullReferenceException`,
  `LogAssemblyErrors`가 없는지 확인한다.

### 2026-09-21 · 비용 원장·전리품 UI 수량·치명타 표시 보정

- `current-state-handoff-v0.0.4.md`에 젬스톤 해금/발견, 스킬 6종, Monster 생산량,
  전리품 1/2/3/5/10, 펫까지 모든 노드의 비용과 결제 재화를 한 표로 추가했다.
- `trait-ui-assets.md`의 Stat 노드 수를 일반 필드 시간 행까지 포함한 69개로 정정하고,
  젬 수집 기본 행을 5개로 맞췄다. 전리품은 25개 도감이 아니라 일반 20개와 보스 5개의
  해금·4단계 강화 125개 노드이며, 구매 버튼이 있는 조각 트리로 문서와 카탈로그를
  일치시켰다.
- `contracts.md`에서 폐기된 v5 HP 예시를 제거하고 Int64 경계 규칙을 현재 보스/몬스터
  원장에 맞게 일반화했다. 핵심 Contracts 타입이 이미 구현됐다는 상태도 명시했다.
- `PrototypeRunHud.ShowRunning()`이 매 프레임 치명타 알림을 숨기던 문제를 수정했다.
  이제 새 런 초기화·정산·리셋 때만 알림을 숨기고, `CriticalHit` 알림은 0.45초 동안
  유지된다.
- 설계 문서 B08의 시뮬레이션 문구를 치명타·보스 배율·HUD는 연결되고 스킬·자동 공격은
  아직 미연결이라는 현재 구현 상태로 정정했다.
- `tools/render_current_design_pdf.py`를 추가해 최신 Markdown을 단일 원본으로 PDF에
  재생성한다. 1·36·72페이지를 렌더링해 표·와이어프레임·마지막 페이지에 잘림이 없는지
  확인했다. PDF의 역사적 예시는 최신 확정 범위 표보다 우선하지 않는다.

### 2026-09-21 · 인수인계 핵심본·요약 PDF 정리 및 Unity 검증

- `current-state-handoff-v0.0.4.md`를 220줄의 핵심본으로 재작성했다. 소유권, 런타임 계약,
  15~60초 일반 필드·60초 보스, Stat/Skill/Monster/젬스톤/전리품/Pet 규칙,
  비용·보상 기준, 승기 구현 순서, 병합·테스트 방법, 남은 작업만 남겼다.
- `tools/render_current_design_pdf.py`의 입력을 핵심 인수인계 문서로 변경했다. 최신 PDF는
  72페이지 상세 기획서가 아니라 5페이지 핵심본을 출력하며, 1·5페이지를 렌더링해 잘림과
  겹침이 없는 것을 확인했다.
- 원본 `cursor-hunter-game-design-v0.0.4.md`는 상세 수치·와이어프레임 참조 문서로 유지하고,
  README와 v0.0.4 안내문에서 핵심본과 상세 원문의 역할을 구분했다.
- `git diff --check`, `python3 tools/validate_collaboration.py`, Contracts 독립 컴파일은 PASS.
- 원본 Unity Editor 로그에서 최신 Tundra 컴파일 성공과 어셈블리 로드를 확인했다. 원본 프로젝트가
  열려 있어 같은 경로 Batch Mode는 프로젝트 잠금으로 거부됐고, 별도 임시 Batch Mode는 Unity
  Package Manager 소켓·라이선스 채널 초기화에서 중단되어 Play Mode PASS 판정은 보류했다.

### 2026-09-21 · 통합 인수인계 원장 재통합

- 지정 기준 문서 `docs/collaboration/current-state-handoff-v0.0.4.md`에 기존 요약 내용과
  최신 상세 원장을 다시 통합했다. 보스 구간별 접근권, Stat 비용, 스킬 기본값,
  Monster1~20 HP·젠·드롭, 보스 보상, 화면 UX, 구현 상태를 한 파일에서 확인할 수 있다.
- 요약 PDF도 같은 인수인계 파일을 다시 읽도록 갱신했다. 현재 10페이지이며, 상세
  와이어프레임 원문은 `docs/cursor-hunter-game-design-v0.0.4.md`에 유지한다.
- Unity Editor가 원본 프로젝트를 점유하고 있어 별도 Batch Mode는 프로젝트 잠금으로
  실행되지 않았다. 임시 Batch Mode는 Package Manager/라이선스 채널 초기화에서 중단됐다.
  Editor.log의 최신 Tundra 빌드와 어셈블리 로드는 확인했지만 Play Mode 성공 판정은
  Unity Editor를 저장 후 닫고 재실행할 때 수행한다.

### 2026-09-21 · 젬스톤 다중 재화 결제 원장 적용

- `TraitCatalog.CreateRuntimeDemo()`의 Stat 유료 노드에 `CostGemstoneId`를 구간별로
  명시했다. 공격력·반경·다중 클릭·치명타·젬 수집·일반 필드 시간은 가넷에서 시작해
  토파즈·자수정·사파이어·다이아몬드·드래곤 젬으로 이동하며, 보스 피해는 v1~v5의
  티어 젬을 그대로 사용한다.
- 스킬은 파이어볼=가넷, 라이트닝 볼트=토파즈, 프리즈닝=자수정, 허리케인=사파이어,
  메테오=다이아몬드, 드래곤 브레스=드래곤 젬의 전용 재화를 유지한다. Monster 생산량은
  해금 티어의 젬스톤, 전리품은 기존 `fragment.loot.*` 전용 조각을 사용한다.
- `TraitScreenController`가 이미 `CostGemstoneId`를 기준으로 비용명·잔액·지출·초기화를
  처리하므로 별도 지갑 로직을 만들지 않았다. 테스트 모드 무료 구매에서도 상세 패널에
  실제 젬스톤 비용을 표시한다.
- `current-state-handoff-v0.0.4.md`와 상세 기획서의 Stat 원장, 젬스톤별 역할, 공격력
  비용표를 런타임 카탈로그와 일치시켰다.
- 요약 PDF를 다시 생성해 11페이지로 갱신했다. `git diff --check`,
  `python3 tools/validate_collaboration.py`, 젬스톤 비용 마커 정적 검사를 통과했고,
  Unity Editor.log에서 `CursorHunter.Progression.dll` 포함 Tundra build success를 확인했다.
- 초기화 시 현재 노드의 재화로 환불하지 않고 구매 당시 저장된 `spentCurrencyIds`를
  우선 사용하도록 `TraitScreenController`를 보정했다. 따라서 가넷 단일 재화 시절의
  저장 데이터도 기록된 결제 재화를 기준으로 복구하고, 새 다중 젬 구매의 환불도 같은
  지갑으로 돌아간다.

### 2026-10-01 · JSON v2 / 노드 UI / 자동 반경 개편

- 요청 10개 항목의 구현 기준: [game-information-refactor-2026-10-01.md](game-information-refactor-2026-10-01.md).
- Contracts: GameInformation DTO, 유효성 검사, SourceJson 보관, 최종 스킬/몬스터 생산량 전달.
- Progression: 동일 JSON 전체 정보/복사, 노드 그래프, 젬 해금 제거, 펫→오라, 전리품→유물, v1 저장 이관.
- App/Combat: JSON 역직렬화 후 런 생성, 자동 단일 타격/쿨타임, 다중 종 스폰, 최대 30초, 팝업/포커스 일시정지.
- Data/Assets: 밸런스 JSON, 10종 몬스터 정의/아이콘, TMP/동적 한글 SDF/기본 로케일 키.
- UI: 게임 소유 Text 생성 코드 전부 TMP로 전환. Main 씬은 기존 TMP 유지 + 공용 폰트 적용.
- 문서: 현재 계약·아키텍처 정리. 구 v0.0.4 문서는 상단에 과거 기록임을 표시.
- 검증: 협업 검사, JSON/재화 경로/에셋 검사, C# 구문, diff 공백 검사.
- 실행 금지 준수: Unity, 게임, Play Mode, Unity Editor 테스트는 실행하지 않음.

## 2026-10-01 후속: 한국어/영어 전체 JSON 실파일

- game-data.ko.json / game-data.en.json 및 active-data.json 추가. 스탯/전투 규칙/젬 6/몬스터 10/스킬 7/유물 15/노드 186/보스 보상 5단계를 포함.
- GameDataDocument → GameInformationBuilder → 공통 스냅샷으로 런타임 연결. 비용·선행 조건·효과의 코드 하드코딩 제거.
- overlay/fileOnly 저장 정책 분리. fileOnly는 기존 저장을 읽거나 덮어쓰지 않음.
- 한국어/영어 기계 값 동등성, 필수 필드, 스키마, 노드 참조·순서, 프리팹 키 정적 검사 추가.
- 메모리 복사/배율 반올림/초기 지갑/상한/잘못된 참조 검토. Unity 실행 및 실제 컴파일/Editor 테스트는 하지 않음.

## 2026-10-01 정정: 한국어 JSON은 실행 파일이 아닌 설명서

- 사용자 의도를 정정: 영어 game-data.en.json만 실제 전투·성장 입력으로 고정.
- 한국어는 docs/collaboration/game-data.ko.reference.json에 영문 키·한글명·원본값·설명을 담는 참고 문서로 생성.
- Resources의 한국어 실행 복제본과 active-data 선택 파일 및 meta 제거. 기존 한국어 설명은 해설/재생성 도구로 보존.
- 데이터 언어에 따른 UI 언어 강제 변경 제거. 기존 저장 정책과 전투 수치는 유지.
- 전체 원본 복원·해설 일치·영어 단일 로더·스키마/GUID/구문 검사. 게임/Unity는 실행하지 않음.

## 2026-10-01 후속: 키 직후 한국어 표기·전투 조회 안내·9항목 재확인

- 요청: 모든 키를 영문키(한국어)로 병기하고, 친구가 전투 중 실제 값을 읽을 위치를 안내하며 기존 9개 요구의 반영 상태를 확인.
- game-data.ko.keys.json 추가: 영어 원본 전체를 같은 구조·자료형·값으로 유지하고 키만 번역 병기. 기존 상세 해설도 보존. 두 파일 모두 docs 전용이며 런타임에서 읽지 않음.
- build_korean_game_data_reference.py가 두 참고본을 생성/검증하도록 확장. 재생성 시 변경 없는 파일은 패치에서 제외. 누락 키는 오류 처리.
- test_korean_game_data_reference.py 추가: 중첩·배열·미등록 키·Int64·bool·소수·null·빈 값·전체 원본 왕복 검증, 4개 테스트.
- current-state-handoff-v0.0.4.md 앞에 최신 안내 추가. 오래된 v0.0.4 원장은 보존하고 과거 기준임을 명시. README/contracts/refactor 문서 연결 갱신.
- 저장 파일과 밸런스 설정을 구분하고, 전투 시작 스냅샷/라이브 전투 상태/현재 지갑의 차이와 공개·비공개 API를 안내.
- 9항목은 코드 반영/부분 반영/시각 검증 전을 구분. 전 문구 Localization, 스킬 고유 동작, 젬 공급원 결제 검사 등의 잔여 범위를 명시.
- 기존 버그 확인: 전체 초기화의 유물 조각 덮어쓰기, 저장 실패 복구 부족, 비활성 공급 젬 잔액 구매 제한. 이번에는 기록만 하며 런타임 로직 변경 없음.
- 검증: 한국어 두 참고본 동등성, Python 단위 테스트 4개, 영문 스키마·참조, 협업 경계, C# 구문 및 diff 공백 검사. Unity 컴파일·Editor 테스트·게임 실행·PlayerPrefs 변경 없음.
- 안전 검토: 런타임 메모리/스레드/성능/참조 동작을 변경하지 않음. 참고본은 숫자·불리언 형식을 보존하고 실행 리소스에 추가하지 않음. 적용 범위는 문서·Python 도구뿐.

## 2026-10-01 후속: 전투 정보 v3 / 유물 제거 / 몬스터 특성 자리

- 요청: 유물 전체 제외, 몬스터 행동 enum용 필드만 추가, 전투에 필요한 현재 정보만 간결하게 유지.
- game-data.en.json을 GameInformation v3 루트 구조로 축소. progression/entities는 별도 progression-config.en.json으로 분리하고 fieldHelp/implementation은 실행 문서에서 제거.
- 유물 배열·조각·강화·효과·탭·드롭·보스 조각 보상 제거. 새 일반 유물 시스템은 미정으로 남김.
- behaviorType=0과 MonsterBehaviorType.None 추가. DTO → 런 스냅샷 → 생성 스냅샷 → 몬스터 개체까지 전달만 구현. 이동/은신/무적 동작은 없음.
- 저장 version=3. 정상 첫 저장 전에 기존 v1/v2 원문을 cursor_hunter.progression.v1.before-v3에 1회 백업. 유물 데이터는 플레이어 상태로 복원하지 않으며 젬으로 임의 환전하지 않음.
- 일반 강화·지갑 유지. 기존 유물 보정이 제거되므로 최종 공격력·보스 배율·연동 스킬 피해가 낮아질 수 있음.
- 한국어 두 참고본 재생성, v3 예제/스키마와 성장 설정 스키마 추가. 이전 v2 자료는 과거 기록임을 명시.
- Python 12개 테스트와 JSON/노드/재화/에셋 연결/C# 구문/diff 검증. 저장 백업·분리 로더·enum 계약 Unity Editor 테스트는 추가만 하며 실행하지 않음.
- 기존 저장 실패 시 메모리 롤백/영속 RunId journal의 한계는 유지. 이번 백업은 원자 저장을 의미하지 않음.
- 실행 금지 준수: 게임/Unity/Editor 테스트를 실행하지 않았고 사용자 PlayerPrefs도 읽거나 변경하지 않음.

## 2026-10-01 · 게임 버전 0.0.5

- Unity PlayerSettings.bundleVersion을 0.0.5로 지정하고 협업 README·최신 인수인계에 게임 버전을 명시했다.
- 노드형 성장 UI, 자동 반경/쿨타임, 몬스터 10종, TMP·화질 설정, 전투 정보/성장 설정 분리, 유물 제거와 behaviorType 예약 필드의 누적 변경을 함께 커밋한다.
- 전투 JSON schemaVersion=3, 저장 version=3은 그대로 유지한다. 문서 파일명의 v0.0.4는 기존 링크와 역사적 본문 보존을 위해 변경하지 않는다.
- 검증: Python 테스트 12개, 한영 참고본·스키마·참조·협업 경계·C# 구문·diff 검사. Unity/게임/Editor 테스트는 실행하지 않는다.

## 2026-10-05 · 일반 몬스터 체력바 기본 숨김

- `MonsterRoot.prefab`의 `showHealthBar`를 끄고, 생성·피격 때 체력바를 표시하는 경로가 이 설정을 따르도록 했다. 전투 HP 계산과 피해 판정은 그대로 유지한다.
- `python3 tools/validate_collaboration.py`와 `git diff --check` 통과. Unity Import·컴파일·Play Mode 시각 검증은 수행하지 않았다.

## 2026-10-05 · 몬스터 이동 애니메이션 연결

- `MonsterBehaviorController`가 실제 위치 변화로 이동 여부를 판정하고, `MonsterCombatTarget`이 Animator의 `isMoving` Bool과 Idle/Walk 상태를 갱신한다. Hit/Dead 중에는 이동 상태 전환을 미루고, 일시정지·런 종료·사망 시 Bool을 끈다.
- 공급사 Walker 컨트롤러 원본은 수정하지 않았다. 디스크에 저장된 원본에는 아직 `isMoving` 파라미터가 없어서, Idle/Walk 스테이트를 직접 전환하는 경로도 넣었다.
- `python3 tools/validate_collaboration.py`와 `git diff --check` 통과. 이 프로젝트의 Unity 컴파일·Play Mode는 확인하지 않았다.

## 2026-10-05 · 몬스터 이동 방향에 맞춘 좌우 반전

- `MonsterBehaviorController`가 수평 이동 방향을 기준으로 `VisualRoot`만 좌우 반전한다. 경계에서 되돌아올 때는 반사된 속도 방향을 사용하고, 정지·수직 이동 중에는 마지막 방향을 유지한다.
- `HitArea`와 공급사 프리팹 원본은 변경하지 않았다.
- `python3 tools/validate_collaboration.py`와 `git diff --check` 통과. 이 프로젝트의 Unity 컴파일·Play Mode 시각 검증은 수행하지 않았다.

## 2026-10-05 · 2초 간격 몬스터 행동 패턴

- 각 몬스터가 생성 시와 이후 2초마다 정지·이동을 같은 확률로 선택한다. 이동을 다시 선택하면 새 이동 방향을 고르고, 경계 반사와 원형 이동 모드는 유지한다.
- 몬스터별 독립 시드 난수를 사용하고, 런 시계로 시간을 재어 일시정지·오래된 RunId가 행동 시간을 진행시키지 않도록 한다. `Stationary` 프로필은 계속 정지한다.
- `python3 tools/validate_collaboration.py`와 `git diff --check` 통과. 이 프로젝트의 Unity 컴파일·Play Mode는 확인하지 않았다.

## 2026-10-05 · 정지 행동의 Idle 전환 보강

- 정지 선택 시 Animator가 Walk에 있으면 Idle로 전환하고, Idle→Walk 전환 중 정지가 선택돼도 Idle로 되돌린다. Hit/Dead로의 전환은 유지한다.
- 이전 변경에서 어긋난 `ConfigureMovement`의 시드 인자 타입을 호출부와 맞췄다.
- `python3 tools/validate_collaboration.py`와 `git diff --check` 통과. 이 프로젝트의 Unity 컴파일·Play Mode는 확인하지 않았다.

## 2026-10-05 · 몬스터 좌우 바라보기 반전 수정

- Walker 비주얼의 기본 방향이 왼쪽인 점에 맞춰 오른쪽 이동에서 `VisualRoot`의 X 배율을 음수로, 왼쪽 이동에서 양수로 바꿨다.
- 경계 반사 프레임에도 실제 X 위치 변화를 기준으로 방향을 정하고, 새 이동 행동을 고른 직후 아직 움직이기 전에는 바라보는 방향을 바꾸지 않는다.
- `python3 tools/validate_collaboration.py`와 `git diff --check` 통과. 이 프로젝트의 Unity 컴파일·Play Mode는 확인하지 않았다.

## 2026-10-05 · 몬스터 피격 중 이동 정지

- 피격 시 즉시 `isMoving`을 끄고 Hit 상태가 있으면 재생한다. Hit 클립 길이 동안 실제 위치 이동을 생략하며, 연속 피격 시 정지 시간을 마지막 피격 기준으로 연장한다.
- 피격 정지 중의 반복적인 이동 상태 갱신이 Hit 애니메이션을 Idle/Walk로 덮어쓰지 않도록 막았다.
- 기존 2초 정지·이동 행동 선택 시계는 유지하고, 사망 시에는 기존 사망 처리에 따라 영구적으로 이동을 멈춘다.
- `python3 tools/validate_collaboration.py`와 `git diff --check` 통과. 이 프로젝트의 Unity 컴파일·Play Mode는 확인하지 않았다.

## 2026-10-05 · 몬스터 에셋 Animator Controller 통일

- `EnemyMonster 2`의 17종 컨트롤러에 Walker 기준 `hit` Trigger, `dead`·`isMoving` Bool, Idle↔Walk, Any State→Hit/Dead, Hit→Idle 전이를 구성했다. Walker에 빠져 있던 Walk→Idle 전이도 추가했다.
- 종별 5개 애니메이션 클립과 기존 재생 속도, 컨트롤러 GUID를 유지했다. 50개 프리팹이 각 종 컨트롤러를 계속 참조하는지 확인했다.
- 사용자 요청에 따라 이번에는 공급사 컨트롤러 원본을 직접 수정했다. 17개 컨트롤러의 상태·전이·파라미터·클립 GUID와 50개 프리팹 연결 구조 검사, `python3 tools/validate_collaboration.py`, `git diff --check`를 통과했다. Unity Import·Play Mode는 아직 확인하지 않았다.

## 2026-10-05 · 몬스터 Definition별 비주얼 프리팹 연결

- `Monster01~10.asset`의 `visualPrefab`을 기존 `prefabKey`가 지목하던 종별 프리팹으로 연결했다. Monster01의 Walker Stump 연결은 유지하고, 나머지 9개를 각자 다른 외형으로 교체했다.
- 10개 참조 모두 프리팹의 GUID와 루트 GameObject fileID가 일치하고 서로 중복되지 않는지 검사했다. 프로토타입 `SlimeDefinition.asset`은 변경하지 않았다.
- `python3 tools/validate_collaboration.py`와 `git diff --check` 통과. Unity Import·Play Mode는 확인하지 않았다.

## 2026-10-05 · 몬스터 사망 연출 제거 시점 정렬

- 17종 Dead 클립은 길이가 1.5초지만 `Dead` 시각 파츠가 1.167초에 꺼진다. 기존 클립 길이 타이머와 Walker의 1.483초 이벤트는 화면에서 사라진 뒤에도 오브젝트를 남겼다.
- 공용 `MonsterRoot`의 제거 기준을 Dead 상태 정규화 시간 0.7777778로 설정하고, `MonsterCombatTarget`은 Animator의 실제 진행률로 제거한다. 기존 이벤트가 연출 종료 전에 오더라도 제거하지 않으며, Animator 상태가 없어졌을 때만 클립 길이 타이머를 사용한다.
- 체력 0 판정과 보상 집계는 타격 시점 그대로이고, 시각 오브젝트 제거만 연출과 맞춘다. 공급사 애니메이션 클립은 변경하지 않았다.
- 17개 클립의 종료 키프레임과 프리팹 제거 비율 검사, `python3 tools/validate_collaboration.py`, `git diff --check` 통과. 접근되는 Unity 창은 다른 프로젝트여서 이 프로젝트의 Unity 컴파일·Play Mode는 확인하지 않았다.

## 2026-10-05 · 커서 이동 경로와 몬스터별 기본 공격 쿨타임

- `CombatRunController`의 공용 마지막 공격 시각을 없애고, 기본 공격 피해가 실제 적용된 몬스터 인스턴스별 시각을 저장한다. 쿨타임 길이는 기존 `PlayerCombatStatsRuntime` 값을 공통으로 읽는다. 빈 공간·쿨타임 중인 몬스터는 다른 몬스터의 타격 기회를 소모하지 않는다.
- 원형 커서의 이전·현재 위치 사이를 CircleCast하고 현재 위치를 OverlapCircle로 검사한다. 가변 결과 목록과 몬스터 중복 제거를 사용해 빠른 이동 경로의 여러 적을 같은 프레임에 타격할 수 있다.
- `CursorAttackController`는 몬스터 이동 이후 LateUpdate에서 샘플링한다. UI 포인터, 화면 밖, 포커스 상실, 일시정지, 자동 공격 해제, 런 종료 때 경로를 끊고, 테스트 버튼은 현재 위치만 판정한다. 스킬 타이머와 판정은 유지한다.
- App EditMode 테스트에 다중 타격, 타격 시각이 다른 두 몬스터의 독립 쿨타임, 경로 초기화/현재 위치 전용 판정을 추가했다.
- Unity 생성 프로젝트의 참조를 이용한 Roslyn C# 컴파일에서 Combat·App·App.Tests 3개 어셈블리가 통과했다. `python3 tools/validate_collaboration.py`와 `git diff --check`도 통과했다. 이 프로젝트의 Unity Test Runner·Play Mode는 실행하지 않았다.

## 2026-10-05 · 일부 몬스터 피격·사망 연출 누락 방지

- `MonsterCombatTarget`의 사망 직후 이동 상태 갱신이 이전 Walk 상태를 보고 Idle을 강제로 재생하면, 아직 평가되지 않은 Dead 재생 요청을 덮을 수 있었다. 사망 후에는 `isMoving` 값만 끄고 Idle/Walk 직접 전환을 하지 않도록 했다.
- 17종 Animator Controller의 Hit→Idle 전이가 모두 Exit Time 0으로 설정돼 있었다. Hit 클립이 끝난 뒤에 돌아오도록 Exit Time 1로 수정했다. Dead 클립과 제거 기준은 유지했다.
- 17종 전이 값 검사, Combat·App·App.Tests Roslyn C# 컴파일, 협업 경계 검사와 diff 공백 검사를 통과했다. 올바른 프로젝트의 Unity Play Mode는 이 환경에서 접근되지 않아 재현·시각 검증은 하지 못했다.

## 2026-10-05 · 인스펙터 기반 전투 스테이지 스폰 설정

- `CombatStageDefinition`에 몬스터별 스폰 허용과 생산 특성 단계(기본·2·3·4 또는 구매한 단계 사용)를 추가했다. 허용 여부와 명시한 생산 단계는 해당 런에만 적용하고 플레이어 구매·저장은 변경하지 않는다.
- `Stage01.asset`에 Monster01~10을 등록하고 처음에는 Monster01만 허용했다. Main의 기존 진입 버튼은 `HuntManager.Default Stage`를 통해 이 스테이지로 들어간다. 다른 스테이지 에셋은 `BeginStageRun`에 전달할 수 있다.
- 런 시작 시 스테이지 설정을 게임 정보 JSON과 스폰 계획에 함께 반영해 전투 중 전체 정보 화면과 실제 등장 몬스터가 일치하게 했다. 중복 몬스터, 빈 허용 목록, 누락된 비주얼은 진입 전에 거부한다.
- App·App.Tests Roslyn C# 컴파일, 스테이지 에셋 참조, `python3 tools/validate_collaboration.py`, `git diff --check`를 통과했다. Unity Test Runner와 Play Mode는 실행하지 않았다.

## 2026-10-05 · 전투 필드 바닥의 그리드 경계 숨김

- `field_a.png`의 둘레 1픽셀이 투명해 타일 반복 시 필드 전체에 격자 경계가 드러나는 것을 확인했다. 공급사 원본은 수정하지 않았다.
- Main 씬의 `field_a` SpriteRenderer를 단일 표시로 바꾸고 카메라 바깥까지 넓혀, 반복 경계와 외곽의 투명 테두리가 화면에 보이지 않게 했다. 원본의 실제 색상 영역은 단색이어서 확대해도 바닥 무늬가 흐려지는 문제는 없다.
- `python3 tools/validate_collaboration.py`와 `git diff --check`로 정적 검증했다. 접근 가능한 Unity 창은 다른 프로젝트여서 Cursor Hunter의 Game View 시각 검증은 수행하지 않았다.

## 2026-10-08 · 전체 화면 통합 특성 연구 보드

- `TraitScreenController`를 단일 전체 화면 보드로 전환했다. 중앙 공격 코어에서 기본 스탯이 동·서·남·북으로 시작하고, 그 바깥은 선행 조건·보스 티어·재화 티어·비용 순으로 배치한다. 통계·스킬·몬스터 노드와 기존 커서 오라 펫 4개를 한 보드에서 섞어 표시하며, 네모 노드는 동서남북 직선 커넥터로 연결한다.
- 상시 상단 요약 및 우측 선택 상세·탭 패널을 없애고, 전투 HUD에서 쓰는 전체 정보 팝업은 기존처럼 유지했다. 보유 재화 HUD, 확대/축소, 중앙 맞춤, 드래그 탐색은 화면 위에 겹쳐 배치한다.
- 노드 호버 말풍선에서 설명·효과·필요 재화·보유량·구매 상태와 강화/초기화 액션을 제공한다. 구매 완료·구매 가능·재화 부족·선행 잠금을 굵은 상태 테두리, 배지, 아이콘으로 구분하고, 호버 확대와 해금/강화 펄스 이펙트를 추가했다.
- 배경에는 기존 `field_a.png` 타일과 Main 전장을 재사용하고 남색 셰이드를 더했다. 구매 ID와 전투 데이터의 펫 `skill.cursorAura` 계약은 유지했다. 씬 미리보기용 임시 `initialScreen` 수정은 되돌렸다.
- `git diff --check`, `python3 tools/validate_collaboration.py`, `python3 tools/open_unity.py --check` 통과. 설치된 편집기와 프로젝트 잠금은 핀 버전 6000.3.13f1을 가리킨다. 이번 시점의 Unity 컴파일·Play Mode는 확인하지 않았다. Editor 캡처 API가 화면 이미지를 제공하지 않았고, 공유 `Editor.log`는 다른 6000.4.7f1 인스턴스를 가리켜 현재 소스의 컴파일 여부를 판정할 수 없다.

## 2026-10-08 · 특성 화면 컴파일 문법 오류 수정

- `BuildNodePanel()`에서 `CreatePanel()` 호출의 색상과 피벗 인자가 빠져 발생한 CS1003/CS1026 문법 오류를 수정했다. 투명 패널 색과 중앙 피벗을 명시했다.
- `git diff --check`, `python3 tools/validate_collaboration.py` 통과. 이 수정 이후 Unity 재컴파일 여부는 Editor 화면 접근이 불가능해 확인하지 못했다.

## 2026-10-08 · 연구 트리 구매 안내·테스트 도구와 정보 화면 개선

- 노드를 클릭하면 설명 말풍선을 고정하고 해금/강화 버튼을 바로 누를 수 있게 했다. 구매 후 잠금에서 구매 가능·재화 부족으로 바뀐 다음 노드는 테두리 펄스와 파편으로 표시하고, 새로 열린 항목 이름을 상태 메시지에 보여 준다.
- 마우스 휠 확대, 드래그 이동, 드래그 중 손바닥 커서를 추가하고 상단 줌 버튼을 제거했다. 통합 보드는 그대로 유지하고 상단에 유물 기획용 비활성 탭을 추가했다.
- 테스트 도구에서 임의 수량의 젬스톤을 종류별/전체 지급할 수 있다. 별도로 잠금 조건 해제와 전체 노드 해금·강화를 제공하며, 전체 초기화로 구매 상태를 되돌린다.
- 전체 정보 팝업은 스탯·전투 규칙·젬스톤·몬스터·스킬·펫·전체 노드 상태를 한국어로 표시한다. 전투 정보 JSON과 현재 진행 설정/구매 ID가 포함된 전체 JSON을 각각 복사할 수 있다. 실행 데이터의 영어 ID와 필드명은 유지한다.
- Unity 6000.3.13f1의 Roslyn 참조로 Progression 어셈블리 소스를 컴파일했다. 기존 `TMP_Text.enableWordWrapping` 경고도 새 API로 바꿔 오류·경고 없이 컴파일됐다. `python3 tools/validate_collaboration.py`, `python3 tools/open_unity.py --check`, `git diff --check`, Localization JSON 파싱도 통과했다. Unity Editor Import·Play Mode는 실행하지 않았다.

## 2026-10-08 · 통합 연구 보드 기본 화면과 구매 버튼 가시성 수정

- 보드를 다시 열 때 저장된 확대 상태가 유지되어 다수 노드가 화면 밖에 남던 문제를 수정했다. 캔버스 레이아웃이 잡힌 뒤 전체 111개 노드에 맞춰 자동 축소하고, 마우스 휠의 최소 확대율도 지도 전체를 볼 수 있게 낮췄다.
- 연구 헤더에 노드 총수와 조작 안내를 표시한다. 툴팁 구매 버튼을 카드 안쪽으로 옮기고, 구매 가능 노드는 `스킬 해금하기`·`몬스터 해금하기`·`강화하기`처럼 실제 동작을 밝은 버튼에 쓴다. 이미 해금된 기본값, 젬 부족, 선행 조건 잠금은 각각의 이유를 버튼과 상태 문구에 표시한다.
- 구매 가능한 노드의 `+` 배지를 확대했다. 사용자는 노드를 선택한 뒤 툴팁 아래의 강조 버튼을 누르며, 우측 상단 `테스트 도구`에서 재화 지급과 전체 잠금 해제도 사용할 수 있다.
- `python3 tools/validate_collaboration.py`, `git diff --check`, Localization JSON 파싱, Unity 6000.3.13f1 참조 기반 Progression Roslyn 컴파일(오류·경고 없음)을 통과했다. Unity Editor Play Mode 및 실제 Game View 시각 확인은 수행하지 않았다.

## 2026-10-08 · 중앙 시작점 기반 연구 진행과 전체 초기화

- 초기 진행도와 전체 초기화 시 구매 목록을 비운다. 중앙 `stat.attack.01`은 강화 완료가 아닌 무료 연구 시작점으로 표시하고, 나머지 노드는 코어를 활성화하기 전까지 잠근다.
- 네 기본 스탯 선택지와 스킬·몬스터·보스 스탯의 최상위 분기를 중앙 시작점에 연결했다. 코어 구매 뒤 첫 분기들이 구매 가능 또는 재화 부족 상태로 나타나며, 이후에는 각 노드의 기존 선행 조건을 따른다.
- 게임 전투 기본값으로 활성인 Fireball·Monster01이 진행도 구매로 잘못 간주되지 않도록 `startsUnlocked`만 명시적 시작 구매로 처리한다. v1~v3 저장에서 암묵적으로 구매된 시작 노드는 v4 마이그레이션에서 제외하고, 유료 구매·잔액은 유지한다. 기존 v3 저장은 첫 v4 저장 전에 `.before-v4`로 백업한다.
- 전체 초기화는 사용자를 중앙 시작점에 선택 상태로 보내고, 상태 안내도 시작점 기준으로 바꿨다. progression JSON schema/111개 루트 검사, `python3 tools/validate_collaboration.py`, `git diff --check`, Unity 6000.3.13f1 Progression Roslyn 컴파일(오류·경고 없음)을 통과했다. 통합 bilingual validator는 game-data 한국어 참고본이 오래됐다는 문서 assertion에서 멈췄으며, Unity Play Mode 시각 검증은 수행하지 않았다.

### 2026-10-10 · Combat — 풀링 월드 데미지 텍스트

- `CombatRunController.ApplyBundle`의 정상 피해에서 `CombatDamageApplied` 이벤트를
  발행한다. RunId·대상·실제 HP 감소량·치명타 여부·피해 전 위치를 담는다.
  위치는 Combat 내부 `IDamageTextAnchor`로 받으므로 처치 즉시 제거되는 대상도 표시할 수 있다.
  시작/종료/중단은 `PresentationReset`으로 표시를 정리한다. 기존 `CriticalHit` 이벤트는 유지한다.
- `Combat/Runtime/DamageTextManager`가 하나의 업데이트 루프로 연출을 진행한다.
  128개 사전 준비, 최대 256개, 0.8초 수명, 네 가지 상승/드리프트/크기 변형이 기본값이다.
  용량은 초기화 때 고정된다. 풀은 몬스터와 별개인 `CombatManager/DamageTextPool` 아래에 둔다.
- 같은 대상·같은 히트 종류의 생성 후 0.1초 이내 피해는 합산한다. 합산 시 수명/궤적은
  다시 시작하지 않으며 Int64 합산 overflow는 새 표시로 분리한다. 포화 시 가장 오래된 일반
  표시를 재사용한다. 모두 크리티컬이면 일반 표시를 생략하고 새 크리티컬은 가장 오래된
  크리티컬을 재사용한다. 전투 피해/보상 수치는 변경하지 않는다.
- `DamageText_Root`의 `Normal Hit Text` / `Critical Hit Text`에 두 TMP 자식을 연결했다.
  기존 `damageText` 참조는 `FormerlySerializedAs`로 이전하고 기존 script/prefab GUID를 유지한다.
  두 자식의 Font Asset/Material Preset을 인스펙터에서 각각 지정한다. 현재 폰트 참조는 유지했고,
  새 크리티컬 자식에는 기존 자식을 복제한 참조가 들어 있다. 코드가 폰트나 재질을 바꾸지 않는다.
- 사용자 추가 요청으로 피해 숫자는 폰트와 무관하게 항상 구분자 없이 표시한다(예: `12312591245`).
  최대 19자리 Int64를 반올림 없이 문자 버퍼에 직접 기록한다.
  슬롯별 문자 버퍼와 양쪽 스타일의 최대 길이 메시를 사전 준비하고 페이드는 정점 알파만 갱신한다.
- 프리팹 자식 원점/크기/줄바꿈과 sorting order 300을 정리했다. TMP의 월드 단위 스케일 설정은
  유지한다. `UI/Scripts/DamageText/CursorHunter.Combat.asmref`로 기존 위치의 view를 Combat에 편입하고
  이전 Assembly-CSharp 이름은 `MovedFrom`으로 명시했다. Combat에 TMP/UI 패키지 참조만 추가했다.
- `AppTextBootstrap`은 DamageText_Root 자식의 폰트를 덮어쓰지 않는다. `PrototypeRunHud`의
  중복 중앙 크리티컬 표시와 고정 ×2 문구를 제거했다.
- CombatSandbox 씬 파일은 없어서 새 씬을 만들지 않았다. Main의 기존 사용자 변경 위에
  CombatManager 컴포넌트 한 개와 직렬화 설정만 추가했다. 공급사 프리팹의 기존 변경은 건드리지 않았다.
- `DamageTextManagerEditor`에서 생성/활성/최고 활성/합산/조기 재사용/일반 생략 수를 읽기 전용으로
  확인할 수 있다. `Combat/Tests/DamageTextTests.cs`에 10개 EditMode 검사를 추가했다.
  1만 요청의 용량 상한, 합산 범위·수명, 치명타 우선, Int64, 일시정지, 런 전환, 치명타 스킬,
  처치 위치, 폰트/재질·페이드 재사용을 다룬다.
- 검증: `python3 tools/validate_collaboration.py` 통과. 설치된 Unity 참조 DLL을 사용한 외부 Roslyn
  컴파일에서 Combat/App/Combat.Editor/Combat.Tests 오류 없음. 프리팹 내부 참조와 Main의 기존 변경
  보존을 정적으로 확인했다. Unity 배치 EditMode 실행은 같은 프로젝트를 연 에디터가 있어 거절됐다.
  10개 검사는 작성/컴파일만 완료했으며 실행 성공을 주장하지 않는다. Unity Import/에디터 컴파일,
  실제 화면 크기·배치·프레임 성능·GC는 에디터에서 후속 확인이 필요하다.

### 2026-10-10 · Combat — 커서 랜덤 히트 이펙트

- 사용자 지정 `Combat/Art/MouseAttack_Prefab/MouseAttack_0~3` 중 성공한 기본 타격마다
  25% 확률로 하나를 재생한다. 연속 중복은 허용한다. 사용자가 이번에 지정한 에셋이
  이전 문서의 히트 에셋 후보와 검기 제외 지침보다 우선한다. 원본 프리팹·공급사 재질은 보존했다.
- `CombatDamageApplied`에 명시적인 `CombatDamageSource`, 몸체 좌표·크기를 추가했다.
  기본 공격과 스킬 생산자를 함께 수정했고, 기존 6인자 생성자와 데미지 숫자의 좌표는 유지한다.
  `IHitEffectAnchor`/MonsterRoot의 캐시된 HitArea로 피해 전 bounds를 복사하므로 처치 후에도
  좌표가 유효하다. 이벤트 소비자는 이미 죽은 대상의 활성 상태를 다시 확인하지 않는다.
- `CursorHitEffectManager`는 네 원본을 시작 때 한 번씩 복제한다. 자동 방출을 끄고
  월드 공간에서 파티클 하나씩 방출하며, 수명은 기본 0.5초다. 타격 중 GameObject 생성/파괴,
  코루틴, 재질 복제, 컴포넌트 검색을 하지 않는다. 별도 SeededRandom 인스턴스로 전투·Unity 난수와 분리한다.
- 전체 표시 상한은 256개이며, 4종 각각은 전체 상한을 수용할 수 있게 초기화한다.
  무작위 선택 편중으로 다른 이펙트로 대체하지 않는다. 포화 시 추가 표시만 생략한다.
  기본 크기는 HitArea 최대 변 ×1.2, 0.5~2.5 월드 단위로 제한한다. sorting order는 200이다.
- `Prefabs/Vfx/CursorHitEffects.prefab`이 원본 4종과 Combat 소유 URP Particles/Unlit
  투명 재질을 참조한다. Main의 CombatManager 자식 프리팹으로 연결했다.
  전투 pause와 별도로 파티클을 Pause/Play하고, PresentationReset·비활성화·런 변경 때
  정리한다. Inspector에는 활성·최고 활성·방출·생략 수를 표시한다.
- `CombatSandbox.unity`를 추가했다. 자체 카메라, 고정 스냅샷 8개/80개 몸체, 자동 타격,
  0.05초 부하 모드, 정지·재개·재시작 패널이 있다. Main 빌드 목록에는 추가하지 않았다.
- 검증: Unity 6000.3.13f1의 별도 임시 프로젝트에 관련 코드·에셋을 복사하여 EditMode
  19개(기존 데미지 숫자 10개 + 히트 이펙트 9개)와 PlayMode 1개 모두 통과했다.
  1만 건 요청의 총량 상한, 네 시스템 재사용, 이동 경로·중복 콜라이더·쿨타임·시간 만료,
  치명타·스킬 구분, 처치 전 좌표, 난수 분리, 준비 후 128건 표시 요청의 관리 힙 할당 0B를 확인했다.
  Metal/URP Sandbox 카메라 렌더링을 PNG로 확인했다. 실제 비활성화 콜백은 PlayMode에서 검증한다.
- Combat/App/Combat.Editor/Combat.Tests 외부 Roslyn 컴파일, 협업 구조 검사와 diff 검사를 통과했다.
  Main 전체 플레이와 대상 기기의 프레임 시간/오버드로 프로파일링은 아직 수행하지 않았다.
  Sandbox IMGUI 패널은 개발용으로 문자열을 할당하므로 타격 경로의 GC와 구분한다.

### 2026-10-10 · Combat — 히트 이펙트 종류 제거 후 전체 표시 중단 수정

- 사용자가 Main에서 MouseAttack_0 프리팹·재질을 함께 제거했지만, 매니저의 4종 필수
  검증 때문에 초기화가 중단됐다. 유효한 프리팹·재질 쌍만 초기화하고 해당 개수에서
  랜덤 선택하도록 수정했다. 정지·재개·정리 루프도 실제 생성 개수를 사용한다.
- 같은 인덱스의 프리팹 또는 재질이 없으면 해당 항목만 제외한다. 유효한 쌍이 없으면
  표시를 생성하지 않으며, Inspector에 경고와 Configured Variants 수를 표시한다.
  목록 변경은 Play 재시작 때 반영된다. 사용자 Main의 1·2·3번 구성과 크기 설정은 보존했다.
- 3종·단일 종류·빈 항목·짧은 재질 목록·전체 빈 목록 회귀 검사를 추가했다.
  격리한 Unity 프로젝트의 EditMode 25개를 통과했으며, 남은 종류의 재생·재질 대응,
  정지·재개·종료, 준비 후 타격 경로의 관리 힙 할당 0B를 확인했다.
- 기존 Sandbox PlayMode 1개도 통과했다. 협업 경계 검사와 변경 범위의 공백 검사,
  Main 씬 파일의 수정 전후 SHA-256 일치를 확인했다.

### 2026-10-10 · Combat — 히트 이펙트 배열 편집 유연화

- `CursorHitEffectManager`의 별도 프리팹·재질 배열을 `Effect Variants` 하나로 통합했다.
  각 항목에 Prefab과 Material Override가 함께 있으므로 추가·삭제·재정렬할 때 쌍이 유지된다.
  Override가 없으면 프리팹 재질을 사용하고, 비어 있거나 지원하지 않는 항목은 제외한다.
  기존과 같이 자식 없는 단일 ParticleSystem을 지원하며 재질은 URP 호환이어야 한다.
- Play 중 Inspector 변경은 다음 Update에서 반영한다. 기존 파티클과 공유 시스템을
  정리한 후 다시 준비하고, 전체 삭제 시 표시를 끄며 다시 추가하면 구독·재생을 복구한다.
  정지 상태를 유지하고 이전 시스템·중복 구독이 남지 않도록 했다. 재구성은 타격 경로에서 실행하지 않는다.
- 래퍼 프리팹과 Main의 직렬화 경로를 새 배열로 이전했다. 사용자 Main의 1·2·3번 연결,
  크기 배율 1.5/최소 2/최대 3 및 관련 없는 씬 내용은 보존했다. 이미 열려 있는 이전 씬은
  숨긴 이전 필드를 역직렬화 시 한 번 이전하고 비워, 전체 삭제 후 옛 목록이 복원되지 않는다.
- Unity 6000.3.13f1 격리 프로젝트에서 EditMode 27개와 PlayMode 2개를 통과했다.
  6개·3개·1개·빈 목록, 순서 변경, 빈 항목, 재질 기본값, 이전 설정 변환, 실행 중
  정지/비활성 상태에서 변경과 빈 목록 복구, 시스템 정리와 구독 1회를 검증했다.
  타격 경로의 관리 힙 할당 0B, 협업 경계 검사, 코드·문서 공백 검사도 통과했다.

### 2026-10-10 · App — 커서 스킨 선택과 범위 이미지 분리

- Main의 `Managers > CursorManager`에 `CursorSkinController`를 추가했다.
  `Selected Skin` 드롭다운에서 `cursor_image`와 `Joystick_Skill01_Fill_White`를
  선택하며, 기본값은 새 Joystick 이미지다. 편집/Play 모드에서 선택을 반영한다.
- `App/Art/CursorSkins`에 두 `CursorSkinDefinition` 에셋을 만들었다. 스킨마다
  고유 ID, Sprite, 범위 원 지름 비율을 저장하고 Available Skins 목록으로 확장한다.
  인게임 UI는 `TrySelectSkin(string)` 또는 UnityEvent용 `SelectSkin(string)`을
  호출한다. 목록 순서와 무관하게 ID로 선택하며 중복/없는 ID·누락 Sprite는 거부한다.
  실제 스킨 선택 화면과 영구 저장은 이번 범위에 포함하지 않았다.
- `cursor_image`의 기존 CircleCollider2D를 유지하고 SpriteRenderer를 자식
  `SkinVisual`로 옮겼다. 자식의 크기와 중심만 보정하므로 이미지 해상도/PPU/pivot과
  무관하게 범위 원이 판정에 맞고 기존 범위 강화 배율을 함께 따른다.
  이동·표시·공격 로직과 공급사 이미지·재질은 유지했다. 기존 사용자 씬 수정도 보존했다.
- Unity 6000.3.13f1 격리 프로젝트에서 두 실제 이미지 에셋과 커서 스킨 Runtime/Editor를
  임포트/컴파일하고 EditMode 7개를 모두 통과했다. 실제 이미지 교체·콜라이더 보존,
  크기/피벗 보정·확대, 추가/재정렬, 무효 ID, 숨김 상태, 잘못된 렌더러 연결을 확인했다.
  전체 App 외부 Roslyn 컴파일 및 협업 구조 검사도 통과했다.
  Main 씬의 변경 전후 YAML 블록 비교로 콜라이더와 관련 없는 모든 블록의 일치를 확인했다.
  실제 Main 전체 플레이와 화면 렌더링은 이번 검증에 포함하지 않았다.

### 2026-10-10 · App — 커서 이미지 호흡 연출

- `CursorSkinController`가 Play 중 스킨의 기본 표시 크기에 0.95~1.05배 사인파를
  적용한다. 한 왕복은 기본 2초이며 축소·확대의 양 끝에서 부드럽게 방향을 바꾼다.
  Inspector의 Breathing Enabled/Min Scale/Max Scale/Period Seconds로 조절한다.
- 스킨 전환·범위 강화 때도 보정된 기본 크기에 배율을 적용하므로 누적 확대가 없다.
  피벗 보정에도 같은 배율을 사용해 이미지 중심을 유지하며 콜라이더는 수정하지 않는다.
  시간 배율과 무관하게 재생하고 편집 모드·컴포넌트 비활성화 때는 기본 크기로 돌아온다.
- Main에 기본 연출 값을 명시했다. 이번 씬 변경은 스킨 컨트롤러 설정 네 필드뿐이며,
  변경 전후 YAML 비교로 나머지 사용자 씬 데이터가 동일함을 확인했다.
- Unity 6000.3.13f1 격리 프로젝트의 컴파일 및 기존 EditMode 회귀 테스트 7개,
  협업 구조 검사와 코드·문서 공백 검사를 통과했다. 실제 Main의 Play/시각 검증은 미실행이다.

### 2026-10-12 · Combat — 몬스터 몸체에 비례하는 피격 이펙트 크기

- `MonsterCombatTarget.TryGetHitEffectBounds`가 생성 시 캐시한 몸체 SpriteRenderer의
  현재 월드 bounds를 사용한다. 체력바·비활성 렌더러는 제외하고, 스프라이트가 없는
  대상만 기존 HitArea bounds로 대체한다. 크기와 중심은 피해 적용 전에 복사하므로
  처치 타격에도 유효하며, 타격 중 배열 할당이나 컴포넌트 검색을 하지 않는다.
- `CursorHitEffectManager`의 크기는 몸체의 가로·세로 중 긴 변 × `Size Multiplier`다.
  절대 크기 최소·최대 제한을 제거해 작은 몬스터와 큰 몬스터에 동일한 비율을 적용한다.
  래퍼 프리팹 및 Main의 제거된 필드도 정리했고, Main의 기존 배율 2와 종류 구성은 유지했다.
- Unity 6000.3.13f1 격리 프로젝트에서 EditMode 34개와 PlayMode 2개를 통과했다.
  추가한 7개 검사는 0.1/0.62/1/2/4배 몸체, 뒤집힌 부모 스케일, 체력바 제외,
  처치 전 bounds 보존 및 스프라이트 없는 대상의 대체 처리를 확인한다.
  기존 풀 재사용·수명주기·난수 분리·관리 힙 할당 0B 검사도 통과했다.
  `python3 tools/validate_collaboration.py`, `git diff --check` 통과.
  배치 테스트는 화면 없이 실행했으며 실제 Main의 시각 검증은 수행하지 않았다.

### 2026-10-14 · Combat — 헤드샷 자동 스킬 코어

- `skill.headshot` 컨트롤러와 풀링 효과 프리팹을 Main의 `CombatManager` 및 CombatSandbox에 배치했다. 지정한 `FX_Aim_Explode_Visual`을 프로젝트 소유 효과 프리팹에 중첩했고, 원본의 `HitBox`를 한 번의 폭발 범위 판정에 사용한다.
- 적이 없으면 쿨타임을 소비하지 않고 대기한다. 지목한 적을 폭발 전까지 추적하고 사라지면 마지막 위치에서 폭발한다. 주 대상은 일반전에서 남은 체력만큼의 원시 피해, 보스전에서 기본 공격력 10배의 원시 피해를 받는다. 주변 적에게는 기본 공격력 2배를 한 번 적용한다. 실제 방어·치명타·보스 배율·보상은 기존 공통 피해 경로를 사용한다.
- 일시정지와 런 종료 시 발동·피해·파티클을 멈추고, 이전 런의 효과는 반환한다. 에디터 `Skill Acquired`만 연결했으며 실제 구매 노드·강화는 범위 밖이다. 사용자가 Main에 놓은 별도 원본 VFX 인스턴스는 보존하고 재생만 껐다.
- 격리 Unity 6000.3.13f1 프로젝트에서 Combat PlayMode 8개를 통과했다. `python3 tools/validate_collaboration.py`와 `git diff --check`도 통과했다. 원본 프로젝트는 다른 Unity 인스턴스가 열고 있어 배치 검증하지 못했고 Main의 시각 확인은 미실행이다.

### 2026-10-14 · Combat — 몬스터 Y 위치 기반 표시 순서

- 공용 `MonsterRoot`의 `VisualRoot`에 `SortingGroup`을 구성하고 카메라 화면에서 아래에 있는 몬스터일수록 더 큰 Sorting Order를 적용한다. 생성 직후와 이동·순간이동으로 위치를 바꾼 직후에만 다시 계산한다.
- 종별 외형의 기존 내부 SortingGroup 및 SpriteRenderer 순서는 유지한다. 몬스터 외형의 순서는 0~199로 제한해 타격 이펙트(200)와 체력바(250)가 앞에 남게 했다.
- `python3 tools/validate_collaboration.py`와 `git diff --check`를 통과했다. Unity 컴파일과 실제 화면 검증은 미실행이다.

### 2026-10-15 · Combat — 벼락 단일 대상 자동 스킬 코어

- `skill.thunder`는 전투 시작 즉시 준비되고, 적이 없으면 쿨타임을 소비하지 않는다. 무작위 적 1명을 지목해 0.1초 뒤 기본 공격력의 4배를 한 번 공통 피해 경로로 전달한다. 기본 쿨타임은 2초이며 모든 수치는 Main 컨트롤러에서 조절한다.
- `ThunderEffect` 루트의 자식으로 사용자 지정 `FX_Cartoon Thunder_Visual`을 중첩했다. 파티클은 시각 전용이고 단일 대상 판정은 루트·컨트롤러가 처리한다. 타격 전 대상이 죽으면 마지막 위치에서 연출만 끝내고 재지목·범위 피해는 없다.
- Main과 CombatSandbox에 컨트롤러를 배치하고 에디터 `Skill Acquired` 시험 토글을 제공했다. 실제 구매 해금·강화는 아직 연결하지 않았다.
- 사용자가 Main에 배치한 별도 원본 Thunder VFX 인스턴스는 보존하고 자동 반복 재생을 막기 위해 비활성화했다.
- Unity 6000.3.13f1 격리 프로젝트에서 벼락 PlayMode 3개와 전체 Combat PlayMode 11개를 통과했다. 생성·단일 타격·대상 사망·대기·일시정지·런 종료를 확인했고, Main 씬의 컨트롤러와 중첩 VFX 참조도 로드 검사로 확인했다. `python3 tools/validate_collaboration.py`도 통과했다. 실제 Main 화면의 시각적 타격 타이밍은 아직 확인하지 않았다.

### 2026-10-15 · Combat — 벼락 HitPoint 위치

- 벼락 연출의 `HitPoint`를 몬스터 루트 대신 체력바를 제외한 스프라이트 영역의 중심에 배치한다. 대상이 타격 전에 움직이면 중심을 다시 읽고, 죽으면 마지막 위치를 유지한다. 스프라이트가 없는 시험용 대상은 피격 콜라이더 중심을 사용한다.
- Unity 6000.3.13f1 격리 프로젝트에서 벼락 PlayMode 3개와 전체 Combat PlayMode 11개를 통과했다. `python3 tools/validate_collaboration.py`와 변경 경로의 `git diff --check`도 통과했다.

### 2026-10-15 · Combat — 화염 배기 자동 스킬 코어

- `skill.flame_exhaust`는 현재 커서 이미지와 범위를 45%로 축소해 한 번에 작은 커서 하나를 무작위 방향으로 발사한다. 적이 없어도 쿨타임마다 발사하며, 이전 커서가 살아 있으면 다음 커서가 추가될 수 있다. 각 작은 커서는 적을 관통하고 같은 몬스터를 한 번씩 공격한다.
- 피격 연출은 프로젝트 소유 루트 아래 `FX_MagicSlash02_Fire` URP 프리팹을 중첩하며, 몬스터 시각 중심에 표시하고 루트 Z 회전을 무작위로 정한다. 파티클은 피해 판정에 관여하지 않는다.
- Main과 CombatSandbox에 컨트롤러를 배치했다. 쿨타임 감소를 향후 유일한 강화 방향으로 정했고, 강화 단계·구매 해금은 후속 연결이다. 현재는 Main의 에디터 획득 토글로 시험한다.
- Unity 6000.3.13f1 격리 프로젝트에서 화염 배기 PlayMode 2개와 전체 Combat PlayMode 13개를 통과했다. Main 씬 커서·프리팹 참조 로드 검사도 통과했다. 실제 플레이 화면의 VFX 크기와 타격 연출은 확인하지 않았다.

### 2026-10-15 · Combat — 화염 배기 피격 범위 조정

- 작은 커서 이미지는 실제 커서의 45% 크기로 유지하고, `FlameExhaustProjectile`의 피격 반경은 실제 커서 공격 반경의 1.2배로 분리했다. 두 배율은 Main의 스킬 컨트롤러 Inspector에서 각각 조절한다.
- Unity 6000.3.13f1 격리 프로젝트의 화염 배기 PlayMode 2개를 통과했다. 테스트 커서 자체를 2배 확대한 상태에서도 시각 배율 45%와 피격 반경 배율 1.2를 확인했다.

### 2026-10-15 · Combat — 화염 배기 피격 이펙트 크기

- `FlameExhaustHitEffect`의 재생 크기를 몬스터 몸체 스프라이트 영역의 긴 변 × 기본 배율 1.2로 정했다. 체력바는 영역 계산에서 제외하고, 이펙트 풀 반환 시 원래 스케일로 복원한다. 배율은 피격 이펙트 프리팹에서 조정한다.
- Unity 6000.3.13f1 격리 프로젝트의 화염 배기 PlayMode 2개를 통과했다. 서로 다른 크기의 몸체별 이펙트 스케일과 런 종료 시 원래 스케일 복원을 확인했다.

### 2026-10-15 · Combat/Progression — 자동 스킬 런타임 스탯 개편 기획

- [자동 스킬 4종 런타임 스탯 개편안](../skill-runtime-stats-plan.md)에 BaseStat·UpgradeStat·RuntimeStat의 소유권, 스킬별 현재 수치와 런타임 항목, 런 준비 시 합성, 데이터 이전, 검증 기준을 정리했다. 이번 변경은 기획 문서만 작성했으며 스킬 코드와 강화 데이터는 아직 바꾸지 않았다.
- 사용자 결정에 따라 강화 항목·단계·비용은 추후 지정한다. 전투 진입 시 현재 상태 스냅샷을 CombatManager에 전달해 런 전체에서 고정된 RuntimeStat을 사용한다. 풀 상한 검토와 전체 정보 화면의 최종값 표시는 이번 개편 범위에서 제외한다.

### 2026-10-15 · Combat/Progression/App — 자동 스킬 4종 RuntimeStat 적용

- 토네이도·헤드샷·벼락·화염 배기 컨트롤러의 전투 기본값을 직렬화된 스킬별 BaseStat으로 묶고, 전투 준비 때 UpgradeStat과 런 공격력을 합쳐 스킬별 RuntimeStat으로 고정했다. Main 씬의 기존 프리팹 override도 새 필드 경로로 이전했다.
- Contracts의 `SkillCombatSnapshot`에 복사 방어된 증가량 목록을 추가하고, Progression이 구매한 `add` 노드를 stat ID별로 합산한다. GameInformation·영문 원본 데이터·스키마·한국어 참고본은 네 스킬을 지원한다. 현재 구매 노드는 토네이도 해금만 있으며 강화 항목·단계·비용과 나머지 스킬의 해금 노드는 후속 기획이다.
- HuntManager가 전투 진입 시 스킬 스냅샷을 RunCoordinator에 전달한다. CombatRunController는 `PrepareRun` 뒤 스폰과 `CommitStart` 전에 네 컨트롤러를 준비하며, 준비 실패 시 런을 취소한다. 런 도중에는 RuntimeStat만 사용한다.
- Unity 6000.3.13f1 격리 프로젝트에서 EditMode 99개와 PlayMode 13개를 통과했다. Main 씬 override 값, 증가량 복사·합산, 네 스킬 계산, 토네이도 개수 증가를 확인했다. Python 데이터 검증과 협업 계약 검증도 통과했다. Main 실제 화면 수동 검증과 전체 정보 화면의 최종값 표시는 후속이다.

### 2026-10-16 · Combat/App/Contracts/Data — 매직볼 코어

- `MagicBallSkillController`와 단일 재사용 `MagicBallObject`를 추가했다. 공급사 `Magic_Sphere_blue_Visual`은 게임 소유 루트 아래 시각 자식이다. 자식 `HItBox`의 원형 트리거가 적 타격 범위를, 루트의 원형 트리거가 벽 반사 범위를 정한다. 런 시드로 지정된 여덟 방향 중 하나를 선택해 화면 중앙에서 출발하고, 루트 콜라이더를 고려한 카메라 안쪽 경계에서 반사한다. 런 종료까지 공 한 개만 유지한다.
- 이동 경로를 원형 검사하고 접촉 중인 같은 적의 반복 피해를 막는다. 재접촉 최소 간격, 속도, 크기, 피해 배율, 첫 생성 시각, 화면 여백과 방향 목록은 컨트롤러 Inspector에서 조정한다. 이동속도·크기·피해 배율의 런 스냅샷 항목을 예약했다.
- Main과 CombatSandbox에 컨트롤러를 배치하고 `skill.magic_ball` ID를 데이터·스키마·계약에 추가했다. 구매 노드와 강화 단계는 후속 작업이며 Main은 에디터 획득 토글로 시험한다.
- Unity 6000.3.13f1 임시 복제 프로젝트에서 매직볼 런타임 수치 EditMode 3개, Combat PlayMode 전체 14개를 통과했다. Python 데이터·협업 검증도 통과했다. Main 실제 화면에서의 비주얼 크기와 플레이 감각은 수동 확인이 필요하다.
- 사용자 추가 `HItBox` 자식의 `CircleCollider2D`를 적 타격 범위로 연결했다. 루트 콜라이더는 벽 반사 경계에 사용한다. 자식 범위 안이면서 루트 범위 밖인 적의 피격을 PlayMode에서 확인했고, Combat PlayMode 전체 14개를 다시 통과했다.
- 매직볼 생성점을 화면 안쪽 전투 영역에서 런 시드 기반 무작위 위치로 바꾸고, 루트 콜라이더가 벽에 닿을 때 `Vector2.Reflect`로 해당 벽의 법선을 따라 반사한다. 여덟 기본 출발 방향은 축에서 22.5도 비껴나도록 조정했다. PlayMode에서 화면 내부 생성·비스듬한 입사각 반사를 확인했고 Combat 전체 14개와 Python 정적 검증을 통과했다.

### 2026-10-16 · Combat/App/Contracts/Data — 세로 레이저 코어

- `skill.laser`용 `LaserSkillController`와 풀링 `LaserEffect`를 추가했다. 공급사 `Lazer_normal_Visual`은 게임 소유 프리팹의 시각 자식이며, 별도 사각 `HitBox`가 화면 안쪽 전투 영역의 높이 전체를 덮는다. 발동마다 런 시드로 X 위치를 고르고, 활성 시간에 진입한 모든 적에게 발동당 한 번씩 피해를 준다.
- Main과 CombatSandbox의 `CombatManager` 아래에 컨트롤러 프리팹을 배치했다. Inspector 기본값은 쿨타임 5초, 지속 1초, 폭 배율 1, 피해 배율 2이며 화면 여백과 풀 상한도 조절할 수 있다. 런 스냅샷은 쿨타임·폭·피해 증가량을 받지만 구매 노드와 단계·비용은 아직 없다. 에디터 획득 토글과 Sandbox 토글로 시험한다.
- GameInformation의 여섯 번째 스킬 ID와 영문 데이터·스키마·한국어 참고본을 갱신했다. Unity 6000.3.13f1 격리 프로젝트에서 EditMode 전체 101개와 Combat PlayMode 전체 15개를 통과했다. 레이저 크기 증가량이 HitBox 및 비주얼 폭에 적용되는 것도 PlayMode에서 확인했다. Python 데이터·협업 검증도 통과했다. Main 실제 화면에서의 파티클 길이·정렬은 수동 확인 후 조절한다.
- `LaserEffect`의 비주얼 너비·높이 보정 배율을 각각 기본 2배로 올리고 프리팹 Inspector에 노출했다. HitBox의 화면 전체 높이와 폭 설정은 분리했다. Unity 격리 프로젝트에서 레이저 PlayMode 1개, Python 데이터·협업 검증을 통과했다. 실제 화면에서 보이는 길이와 타격 폭의 정렬은 수동 확인이 필요하다.
- Main 씬의 `Lazer_normal` 배치값(원본과 동일한 파티클, X·Y 배율 각각 3)을 확인했다. `LaserEffect`도 화면 높이 24인 Main에서 비주얼 배율 3이 되도록 고쳤다. 기본 HitBox 폭은 스프라이트의 실제 광선 폭에 맞춰 7.5로 늘리고, 화면 높이가 바뀌면 비주얼과 HitBox 폭을 함께 비례 조정한다.
- 사용자 스크린샷의 위·아래 화면 끝까지 닿는 레이저를 기준으로 비주얼 배율 적용 위치를 수정했다. 중간 `VisualAnchor` 대신 X축으로 회전된 `Lazer_normal_Visual` 파티클 Transform 자체를 스케일하여 Main 씬의 `Lazer_normal` 3배 설정과 같은 변환 순서를 사용한다.
- Unity 격리 프로젝트의 레이저 PlayMode에서 `ParticleSystemRenderer.bounds`가 카메라 화면 위쪽과 아래쪽을 모두 덮는지 확인했고 테스트 1개가 통과했다. 이 검사는 파티클 렌더링 경계이며 애니메이션의 모든 프레임에서 불투명한 광선이 양 끝을 채우는지까지 검사하지는 않는다.

### 2026-10-16 · Combat — 자동 스킬 등록과 풀 준비 리팩터링

- 여섯 자동 스킬 컨트롤러가 작은 `IRunSkillController` 런 수명주기 계약을 구현한다. `CombatRunController`는 자식 컨트롤러를 ID별로 찾고 중복·미등록 ID를 검사한 뒤 해금된 스킬을 준비하며, 완료·중단·취소 시 같은 목록을 정리한다. 이동·타격 규칙은 각 스킬에 남긴다.
- 화염 배기 피격 VFX는 첫 런 준비 때 80개를 모두 만들던 방식에서 기본 16개 준비로 바꿨다. 풀이 부족하면 피해는 유지하고 VFX만 생략하며 다음 프레임부터 한 번에 최대 2개씩 80개까지 늘린다. 초기 개수·증가 개수·상한은 프리팹 Inspector에서 조절한다.
- 화염 배기와 레이저는 활성 효과도 발동도 없는 프레임에 `Physics2D.SyncTransforms`를 호출하지 않는다. 이동 직후 콜라이더 영역을 읽거나 타격을 검사해야 하는 위치의 동기화는 유지했다.
- Unity 6000.3.13f1 격리 복제본에서 Combat PlayMode 17개가 통과했다. 같은 복제본의 단순 생성 측정에서 피격 VFX 16개 생성·풀 반환 중앙값은 약 10.4ms, 80개는 약 40.3ms였다(각 5회, 배치 모드). 80개 콜라이더의 Transform을 움직인 뒤 `Physics2D.SyncTransforms`를 호출한 측정은 호출당 중앙값 약 0.043ms였다(5회×100회, 배치 모드). 이 수치는 Main 화면의 전체 프레임 시간을 뜻하지 않는다. 협업 정적 검사도 통과했다.

### 2026-10-16 · Combat — 사망 애니메이션 반복 방지

- `MonsterCombatTarget`이 사망 상태의 첫 재생이 끝나면 마지막 프레임에서 Animator를 멈춘다. 부활할 때 원래 재생 속도를 복구하며, 기존 6초 부활 가능 시간은 유지한다. 공급사 원본 클립은 이번 변경에서 수정하지 않았다.
- 열린 Unity 6000.3.13f1 에디터에서 새로고침 후 콘솔 오류 0건과 Main 필드 전투 진입을 확인했다. `python3 tools/validate_collaboration.py`와 `git diff --check`를 통과했다. 고스트 사망 장면 자체의 반복 여부는 화면에서 직접 관찰하지 못했다.

### 2026-10-16 · Combat — 다른 몬스터 사망 클립 반복 수정

- 일반 몬스터 10종의 사망 클립을 조사해 박쥐·전갈·눈요정·거미·골렘·봉오리·해골군주 7종의 원본 `Dead.anim`에 Loop Time이 켜져 있음을 확인했다. 워커 2종과 고스트는 꺼져 있었다.
- 위 7종의 사망 클립을 `Combat/Art/MonsterDeath`에 복사하고 Loop Time만 껐다. 각 원본 외형의 Combat 프리팹 Variant에 Animator Override Controller를 적용해 Dead 클립만 교체하고, 해당 MonsterDefinition 7개를 Variant로 연결했다. 공급사 원본 에셋은 유지했다.
- Unity 에디터에서 7개 클립·Override Controller·Variant 참조를 확인했고 Main 필드 사냥에서 몬스터 생성과 처치가 진행되는 동안 콘솔 경고·오류 0건을 확인했다. `validate_game_information.py`가 해당 Variant의 원본 연결·사망 클립 교체·반복 해제를 검사하도록 갱신했다. 데이터·협업 검증과 `git diff --check`가 통과했다. 모든 종의 사망 장면을 각각 직접 관찰한 검증은 아니다.

### 2026-10-19 · Combat/App — BabyDragon 펫 외형·공격 연출 기획

- Main 씬의 BabyDragon 아래에 사용자가 배치한 `MagicCircle1_Green` 자식 프리팹을 펫 식별 고리로 사용한다. 기존 씬 인스턴스와 자식 구성을 보존하고, 해금된 런에서만 활성화하는 방향으로 펫 기획 초안을 갱신했다.
- 사용자가 지정한 `Explosion_Effect_Blue`를 펫 공격 명중 연출로 기록했다. 원본의 파티클 6개는 모두 반복 재생 설정이므로, 구현 시 게임 소유 래퍼에서 한 번 재생하고 파티클 종료 후 회수한다. 피해는 공통 스킬 피해 경로에서 처리한다.
- 이 변경은 기획·에셋 매핑 문서만 갱신했다. Main 씬과 공급사 프리팹의 사용자 수정은 보존했다. `python3 tools/validate_collaboration.py`와 변경 문서의 공백 검사는 통과했고 Unity 화면 검증은 수행하지 않았다.

### 2026-10-19 · Combat/App/Progression/Data — BabyDragon 펫 스킬 1차 구현

- `skill.pet_baby_dragon`을 일곱 번째 자동 스킬로 등록했다. `stat.attack.01` 이후 가넷 40개로 구매하는 해금 노드를 추가했으며, 보유 상태와 허용된 스탯 증가량이 기존 런 스냅샷을 거쳐 `IRunSkillController`로 전달된다. 펫 피해는 `TryApplySkillDamage`를 사용한다.
- Main의 기존 BabyDragon Spine 씬 개체와 사용자가 붙인 고리는 그대로 참조한다. 잠금·런 종료에는 함께 숨고 해금된 전투에서는 커서 옆에 나타나 가까운 적을 탐색·추적·공격한다. `Idle`·`Walk`·`Attack`을 사용하고 일시정지에는 애니메이션과 공격 시계를 멈춘다. 숨겨진 `cursor_image`도 기본 마우스 모드에서 월드 좌표를 갱신하게 해 펫 추종 기준이 멈추지 않도록 했다. 성장 화면은 BabyDragon 아이콘과 스킬 노드를 표시한다.
- 지정한 `Explosion_Effect_Blue`는 원본을 수정하지 않고 컨트롤러에서 최대 8개까지 미리 복제한다. 명중 시 반복을 끄고 짧게 방출한 다음 풀에 회수한다. 풀이 부족할 때도 논리 피해는 적용된다.
- Unity 6000.3.13f1 격리 복제본에서 EditMode 전체 104개와 PlayMode 전체 19개를 통과했다. Main 씬 PlayMode에서 컨트롤러·BabyDragon·고리·커서·폭발 프리팹 연결과 해금 등장·종료 숨김도 확인했다. Python 데이터·협업 검사도 통과했다. 실제 Main 전투 화면의 크기·정렬·고리 대비·폭발 크기는 후속 플레이테스트가 필요하다.

### 2026-10-19 · Combat/App — BabyDragon Y 위치 기반 표시 순서

- 몬스터와 펫의 화면 Y → 0~199 Sorting Order 계산을 `ViewportVisualSorting`으로 공유한다. 펫 루트에 `SortingGroup`을 한 번 구성해 Spine과 자식 고리를 함께 정렬한다. Main에서는 몬스터 스포너와 동일한 카메라를 연결했다.
- 몬스터의 최적화 방식을 유지했다. 펫 등장·이동 직후에만 정렬을 요청하고, Y가 이전과 같으면 카메라 변환을 생략하며, 계산된 순서가 같으면 SortingGroup에 다시 쓰지 않는다. 공급사 펫·고리 프리팹은 수정하지 않았다.
- 격리 Unity 6000.3.13f1 프로젝트의 PlayMode 전체 19개가 통과했다. Sandbox에서 Y 이동에 따른 순서 변경과 X 이동만 있을 때의 계산 생략을, Main에서 실제 BabyDragon 그룹·카메라 참조를 확인했다. 화면에서 겹침 모양은 추가 확인이 필요하다.

### 2026-10-20 · Combat/App — BabyDragon 발밑 고리 정렬 분리

- Main의 `MagicCircle1_Green`은 BabyDragon 자식으로 유지한다. 런 준비 때 고리에 별도 `SortingGroup`을 한 번 구성하고 `Sort At Root`를 켜서 Default Sorting Layer, Order -1로 고정한다. 따라서 0~199로 정렬되는 모든 몬스터 뒤에 표시된다. 펫 본체의 Y 기반 정렬과 위치 계산 최적화는 유지한다.
- Main 인스턴스의 고리 참조를 명시적으로 연결했다. 격리 Unity 6000.3.13f1 프로젝트의 PlayMode 전체 19개, Python 데이터·협업 검사, `git diff --check`가 통과했다. 실제 Main 화면의 겹침 모양은 수동 확인이 필요하다.

### 2026-10-21 · Combat/Progression — 현행 스킬 연결, 전투 준비 복원력, 유물 드롭 초안

- 성장 화면의 스킬 목록을 현재 전투 구현 7종(토네이도, 헤드샷, 벼락, 화염 배기, 마력 구체, 레이저, 베이비 드래곤)으로 구성했다. 각 항목은 공격력 기본 노드 뒤 가넷 40개로 해금하고, 스킬별 강화 단계는 추가하지 않았다.
- Main 씬에는 7종의 에디터 전투 테스트 토글이 켜져 있다. 필드 전투를 시작하면 저장된 구매 상태와 무관하게 Editor에서 각 자동 스킬과 펫을 볼 수 있다.
- 스킬 스냅샷 하나가 잘못되거나 중복되거나, 특정 스킬 컨트롤러가 없거나 준비에 실패해도 전체 필드 런을 거절하지 않는다. 문제 ID는 Console에 기록하고 유효한 다른 스킬은 계속 준비한다.
- 20개 유물의 첫 효과·몬스터 출처·기본 확률 초안을 [유물 드롭 설계](../relic-drop-design.md)에 기록했다. 미획득 후보의 개별 확률 합으로 먼저 1회 드롭 여부를 굴리고, 성공하면 개별 확률 비율로 하나를 선택한다. 보유 유물은 후보에서 제외하며 남은 유물의 개별 확률은 고정한다.
- 유물 드롭/보유/효과는 현재 게임 런타임에 연결되지 않았다. 이 변경은 드롭 동작 구현이 아니라 기획 고정과 테스트 가능한 스킬 경로 개선이다.

### 2026-10-22 · Progression/Data — 전체 강화 전투 밸런스 1차 조정, 유물 카드 콘텐츠

- Main 기본 공격력 10 기준 최대 공격력은 45, 공격 간격은 0.48초, 치명타 확률은 45%, 공격 반경은 약 3.68u로 조정했다. 종전 최대 공격력 109·0.20초·100% 치명타·약 34.51u에서 범위 공격의 화면 쓸기와 반복 피해를 줄인다. 최대 보스 피해 배율은 4배에서 2배로 낮췄다.
- 몬스터 10종의 기본 체력을 약 1.5배로 올리고 생성 주기를 0.3초 단위로 앞당겼다. 종별 생산 연구 최종값은 4마리에서 5마리로 조정했다. 현재 Main Stage01 허용 roster 기준 최대 생산 시 약 13.7마리/초에서 21.0마리/초로 증가한다. 데이터의 기본값과 MonsterDefinition 에셋을 함께 갱신했다.
- 유물 도감 Catalog에 20종의 한 줄 효과 설명을 입력했다. 사용자가 재기획한 행운의 주사위(펫 확률 2배 공격), 고대의 서(펫 공격 반경), 크라켄의 눈(일반 몬스터 저체력 즉사), 보물상자(일반 몬스터 처치 보상)는 반영했다. 이 효과들은 도감 콘텐츠이며 실제 전투 효과는 아직 적용하지 않았다.
- 전투 JSON의 balanceVersion을 4로 올리고 한국어 참고 데이터를 재생성했다. Unity 플레이 검증은 수행하지 않았다.

### 2026-10-25 · App/Combat — 기획자용 전투 밸런스 창

- Main 씬에서 `Tools > Cursor Hunter > Combat Balance`로 여는 한글 에디터 창을 추가했다. 베이스·커서 공격·7종 스킬·10종 몬스터와 스폰을 직접 설정하며 입력값과 현재 적용값을 나란히 표시한다. 숫자는 Enter/포커스 해제로 확정하고 토글은 즉시 반영한다. 특성 노드·맵·구매·프리셋·원본 파일 반영 기능은 포함하지 않는다. 사용 규칙은 [전투 밸런스 창 설계](../combat-balance-editor-design.md)를 따른다.
- App의 `CombatBalanceSettings`와 `HuntManager.Balance`가 테스트 최종값을 전달한다. 전투 시작 시 기존 진행도 증가량·Stage 편성·Inspector 획득 토글을 중복 적용하지 않는다. 전투 중에는 같은 runId·경과 시간·난수를 유지하고 스킬의 활성 효과, 기존 몬스터, 생성 일정을 갱신한다. HP는 남은 비율을 유지하며 이미 맞힌 대상·위치·행동 상태를 보존한다. 오류 입력은 사전 검증하여 직전 유효값을 유지한다.
- `CombatRunController.Balance`, 스킬별 런타임 컨트롤러/효과, `MonsterBalanceSettings`, `MonsterSpawner`, `MonsterCombatTarget`, `MonsterBehaviorController`를 확장했다. Combat은 기존대로 Contracts만 참조한다. 씬·프리팹·공급사 에셋·기본 JSON은 변경하지 않았다.
- `RunCoordinator`는 테스트 정산 정책을 Discard로 유지하고 HuntManager도 정산을 차단한다. 설정은 메모리와 Edit→Play 전환용 SessionState에만 보관한다. 전투/Play 종료 시 해제하며, 창 닫기·수동 설정 해제는 테스트를 종료하고 메인 메뉴로 복귀한다. 다른 전투 대상으로 이전 설정이 넘어가지 않게 정리한다.
- Unity 6000.3.13f1 격리 복제본에서 전체 EditMode 127개, PlayMode 23개를 통과했다. Main에서 직접 공격력 적용·같은 전투 갱신·잘못된 변경 거부·보상 폐기·PlayerPrefs 불변·메인 메뉴 복귀를 검증했다. `validate_collaboration.py`, `validate_game_information.py`, `test_combat_information_v3.py` 8개 및 `git diff --check`도 통과했다. 실제 Game 뷰의 조작감과 창 배치는 수동 시각 검증이 남았다.

### 2026-10-25 · App — 전투 밸런스 설정을 다음 전투에도 유지

- 전투가 끝나면 테스트 설정을 자동 해제하던 정책을 수정했다. `HuntManager.Balance`는 완료·중도 종료·메인 메뉴 복귀 시 이번 런의 ID와 스킬 실행 연결만 정리하고, 마지막 유효 최종값을 다음 전투에 다시 전달한다. 전투 밖의 설정 캡처도 유지 중인 값의 복사본을 반환한다.
- `CombatBalanceWindow`는 전투가 끝나도 소유권과 SessionState를 유지하며 ‘다음 전투에도 적용’ 상태를 표시한다. 수동 해제·창 닫기·Play 종료·대상 교체·Play 중 스크립트 재컴파일 시에는 설정을 해제한다. 원본 데이터·유저 저장 미변경과 테스트 보상 지급 차단은 유지한다.
- Main PlayMode 회귀 테스트를 확장해 추가 편집 없이 완료 후 두 번째 전투, 메뉴 복귀 후 세 번째 전투를 시작하고 공격력·커서·스킬·몬스터 값과 저장 데이터 유지를 확인했다. Unity 6000.3.13f1 격리 복제본 PlayMode 전체 23개, 협업 정적 검사와 공백 검사를 통과했다.

### 2026-10-25 · App/Data/Progression — 최종 설정 스탯 탭과 기본값 Save

- 전투 밸런스 창에 다섯 번째 `최종 설정 스탯` 탭을 추가했다. 현재 테스트 수치 복사, 독립 최종안 편집, 저장된 기본값 비교·불러오기, `Save · 게임 기본값 저장`을 제공한다. 앞의 네 탭은 기존 실시간 테스트로 유지하며, 최종안 편집은 현재 전투를 변경하지 않는다. Play 종료·리로드에도 최종안을 보존한다.
- `CombatBalanceBaseStore`가 전체 검증·파일 준비·외부 변경 확인 후 저장하며 실패 시 복구한다. `CombatBalanceSceneStore`는 선택한 씬의 PlayerCombatStatsDefaults·Hunt.durationSeconds·7종 스킬 BaseStat override만 패치한다. 런타임 오브젝트나 씬 전체를 저장하지 않고 다른 편집값·프리팹 참조·GUID를 유지한다. Play 종료 후 편집 씬의 저장한 필드만 다시 동기화한다.
- 몬스터는 종별 Definition의 BaseStats에 최종 수치를 저장하고 `baseStatsAreFinalValues`를 켠다. HP는 Int64를 직접 사용하며 프로필의 수치 배율을 다시 곱하지 않는다. 기존 이동 모드·특수 능력·생산 보너스는 보존한다. `CombatBalanceInformationStore`는 영어 JSON의 공통 수치·상한·몬스터 표시값과 한국어 참고 문서·해시를 동기화한다. 스킬 사용/몬스터 생성 토글, 구매·해금·Stage 편성·지갑·노드는 수정하지 않는다.
- Save 후 같은 Play 세션에서도 저장된 기본값을 읽도록 Hunt의 템플릿과 진행도 화면의 원본 전투 정보 캐시를 갱신한다. 구매 내역·지갑은 다시 로드하지 않는다. 테스트 override는 별도로 유지되므로 저장한 베이스로 일반 전투를 확인할 때는 테스트 설정을 해제한다.
- Unity 6000.3.13f1 격리 복제본에서 EditMode 전체 151개·PlayMode 전체 23개가 통과했다. 임시 복제 원본의 저장·재import·Int64·HP 101·프로필 유지·비수치/가용 여부/업그레이드/생산 정책·GUID 보존, 잘못된 입력 및 외부 편집 전체 거부를 검증했다. 협업·게임 정보·한국어 참고 문서 정적 검사와 Python 테스트 12개 및 공백 검사를 통과했다. 구현 과정에서 실제 기본 데이터 파일의 수치는 바꾸지 않았다. 창의 수동 시각 확인은 별도 진행한다.

### 2026-10-25 · App — 최종 스탯 조회의 Global Light 중복 오류 수정

- Main이 열린 상태에서 기본값 조회용 OpenPreviewScene이 Main의 Global Light도 추가 등록하여 Default/Skill blend style 0 오류가 발생했다. 기존 경로에 회귀 테스트를 실행해 두 레이어의 동일 오류를 재현했다.
- CombatBalanceSceneStore의 원본 씬 추가 로드를 제거했다. 새 CombatBalanceSceneSource가 YAML과 관련 프리팹 에셋의 숫자 및 Main 오버라이드만 읽는다. 검증에는 조명·카메라·시각 오브젝트·참조가 없는 비활성 임시 컴포넌트만 사용한다. 실행 씬 조명이나 로그 설정은 바꾸지 않는다. 원본값의 권위, Int64, 저장 패치와 Play 종료 후 동기화는 유지했다.
- Default/Skill Global Light 활성 상태에서 조회·저장 준비·오류 입력 거부 후 조명 값·개체·씬 수·활성 씬·dirty 상태·파일 불변을 확인했다. Main 실제 전투 중에도 원본값만 읽고 같은 런 ID·경과 시간·실시간 공격력을 유지하며 중복 조명 로그가 없는지 검증했다.
- Unity 6000.3.13f1 격리 프로젝트에서 EditMode 전체 153개·PlayMode 전체 24개 및 협업 정적 검사·공백 검사를 통과했다. 원본 씬과 조명 데이터는 수정하지 않았다.

### 2026-10-25 · App — 전투 밸런스 창의 메뉴 계층 분리

- 창 최상단에 `실시간 테스트`와 `최종 설정 스탯` 모드를 배치하고, 그 아래에 베이스·커서 공격·스킬·몬스터·스폰의 네 분류를 공통 하위 탭으로 배치했다. 최종 설정 내부의 중복 분류 드롭다운은 제거했다.
- 모드별 선택 분류와 기존 편집값을 유지하며, 이전 다섯 번째 탭 선택 상태는 최종 모드로 이관한다. 실시간 적용과 Save의 데이터 처리 경로는 유지했다. 설계 문서와 사용 안내도 같은 계층으로 갱신했다.
- Unity 6000.3.13f1 격리 프로젝트에서 App EditMode 테스트 96개와 협업 정적 검사·공백 검사를 통과했다. 실제 에디터 창의 수동 시각 검증은 수행하지 않았다.

### 2026-10-25 · App — 커서 범위를 기본 크기 기준 배율로 편집

- `CombatBalanceWindow`의 커서 공격 항목을 월드 반경 대신 `커서 범위 (배)`로 표시한다. 기존 기본 반경을 1로 보고 직접 입력하거나 −/+ 버튼으로 0.1배씩 조절한다. 버튼 조절은 소수점 네 자리로 정리하며 최소 0.01배를 유지한다.
- 실시간 테스트와 최종 설정의 입력값·비교값에 같은 고정 기준 `GameInformation.BaseAttackRadiusWorldUnits`를 사용한다. Save로 기본 반경이 바뀌어도 표시 기준은 바뀌지 않는다. 실제 변경 때만 월드 반경으로 변환하므로 화면 갱신만으로 값이 변하지 않는다. 전투·씬·JSON 저장 형식은 유지했다.
- Unity 6000.3.13f1 격리 프로젝트에서 App EditMode 테스트 96개와 협업 정적 검사·공백 검사를 통과했다. 실제 에디터 버튼 조작의 수동 시각 검증은 수행하지 않았다.

### 2026-10-25 · App — TraitScreen_Runtime과 실제 전투의 임시 연동 해제

- `TraitScreen_Runtime`을 만드는 `TraitScreenController`가 구매한 커서 보너스·전투 시간·스킬 해금/강화·몬스터 해금/생산 보너스를 Hunt에 전달하고, 전투 보상을 지갑에 저장하며 HUD 정보창도 제공하고 있음을 확인했다. 단순 씬 참조 제거는 자동 탐색으로 복구되므로 사용하지 않았다.
- `HuntManager.Connect Trait Screen To Combat`를 추가하고 Main에서 명시적으로 껐다. 이 상태의 정상 전투는 특성 컨트롤러 없이 원본 전투 JSON·Main PlayerCombatStatsDefaults·스킬 BaseStat·MonsterDefinition·Stage로 구성한다. `RunCoordinator`에는 커서 보너스 없이 스킬 스냅샷을 전달하는 경로를 추가했다. Stage의 명시적 편성·생산 옵션, Inspector 스킬 시험 토글, 밸런스 에디터의 실시간 적용과 Save는 유지한다.
- 보상 지급·저장, 기본값/런 정보의 특성 화면 전달, 특성 정보 팝업과 팝업 일시정지 연결을 차단했다. HUD는 특성 버튼을 만들지 않거나 숨기고 직접 호출도 무시한다. 특성 화면·구매·저장 데이터는 삭제하지 않는다. 연동 옵션을 다시 켜면 기존 경로를 사용할 수 있으며, 같은 Play 세션에서 다시 꺼도 강화된 전투 시간이 기본값에 남지 않게 런 시간을 별도 변수로 유지한다.
- Main PlayMode 회귀 4개를 추가했다. 실제 전체 노드 구매와 빈 구매, 연결 후 재해제, Stage의 종별 PackSize, Main 기본 공격력, 스킬 시험 토글의 BaseStat, 특성 컴포넌트 부재, 실제 처치 Eligible 보상에 대한 지갑/PlayerPrefs 불변, HUD 직접 호출 차단을 검증한다.
- Unity 6000.3.13f1 격리 프로젝트에서 EditMode 전체 153개와 최종 PlayMode 전체 28개를 통과했다. 게임 정보·협업 정적 검사, Python 전투 정보 테스트 8개, 공백 검사도 통과했다. 실제 사용자 저장을 변경하지 않았으며 수동 Game 뷰 조작 검증은 수행하지 않았다.

### 2026-10-26 · App/Progression — 특성 화면에서 전투 밸런스 테스트값 편집

- Main의 `Connect Trait Screen To Combat`는 Master의 현재값인 비활성 상태로 유지했다. `Tools > Cursor Hunter > Combat Balance`에서만 가능했던 최종값 편집을 특성 화면 `테스트 도구 > 전투 수치 편집`에서도 열 수 있다.
- 새 Contracts 브리지로 기본 전투 능력치, 커서 공격, 7종 스킬, 몬스터와 스폰 수치를 특성 화면에 가져오고 App에서 검증해 적용한다. Progression은 App/Combat을 참조하지 않는다. 밸런스 테스트 중에는 즉시 반영되고, 전투 전에는 다음 전투를 테스트 모드로 시작한다. 테스트 보상은 저장하지 않으며 테스트값 해제 후 원래 일반 전투 설정으로 돌아간다.
- `python3 tools/validate_collaboration.py` 및 staged `git diff --check`를 통과했다. Unity Editor에서 직접 화면을 여는 수동 확인과 Unity 컴파일/Play 확인은 수행하지 않았다.

### 2026-10-27 · App/Combat — Main 전투를 실제 특성 진행도에 고정 연결

- 사용자가 요청한 동작을 다시 정리해, 특성 화면에서 전투 수치를 임의 편집하지 않고 실제 구매·해금 데이터가 Main 전투에 반영되도록 연결했다. 특성 화면 안의 임시 수치 편집 오버레이와 그 전용 브리지 계약을 제거했다. 별도 개발용 `Tools > Cursor Hunter > Combat Balance` 경로는 유지했다.
- Main 씬에서 Trait 연결을 켜고 기본 Stage 참조를 비웠다. 일반 시작 버튼은 고정 Stage 로스터나 임시 밸런스 설정 대신 현재 특성 스냅샷의 해금 몬스터만 스폰 계획에 사용한다. 몬스터 기본 전투 특성은 기존 `MonsterDefinition`/`MonsterBehaviorProfile`, 생산 노드는 Trait 구매값에서 온다.
- 커서 기본 능력치는 구매 증가량이 포함된 최종 `CombatSnapshot`으로 한 번만 전달한다. 런타임에서 별도 증가량 스냅샷을 다시 더하지 않으며, Trait 스냅샷 누락·오류 시 기본값으로 조용히 대체하지 않고 Main 전투를 중단한다.
- 스킬 런 시작은 특성 스냅샷과 Main 컨트롤러 ID가 완전히 일치해야 한다. Trait 해금 여부만 활성 상태의 기준으로 쓰고, 해금 스킬 컨트롤러가 없거나 준비에 실패하면 런을 시작하지 않는다. 현재 설정에는 스킬 해금 노드만 있고 스킬별 강화 단계는 없으므로, 강화 노드를 추가하면 기존 `SkillCombatSnapshot.Upgrades` 런타임 경로로 전달해야 한다.
- `CombatRunController.RefreshSkillControllers()`가 실패 여부를 반환하도록 맞춰 Balance 검증의 컴파일 오류도 함께 바로잡았다. 테스트 코드는 추가/실행하지 않았다. `python3 tools/validate_collaboration.py`와 `git diff --check`는 통과했으며 Unity import/compile/Play Mode는 실행하지 않았다.

### 2026-10-27 · Combat — 보유 유물 효과를 실제 전투에 적용

- 런 시작 시 `RelicCombatModifiers`가 소유 유물의 효과를 집계한다. 커서 공격 피해/반경, 자동 스킬 피해/범위/쿨타임, 펫 피해·이동·공격 주기·탐지/공격 반경, 일반 필드 시간, 몬스터 생성 간격, 치명타 피해, 첫 타격, 저체력 즉사, 보스 피해, 가넷/젬 보상에 연결했다.
- 유물 효과가 포함된 스냅샷을 먼저 `CombatRunController`에 설정하고 그 다음 스킬 런타임 수치를 만들도록 순서를 맞췄다. 펫 피해에는 일반 자동 스킬 피해 유물을 중복 적용하지 않는다.
- 실제 처치 후 유물 드롭 굴림과 획득 데이터 저장은 아직 구현하지 않았다. 테스트 도구에서 소유 처리 후 새 전투를 시작하면 효과를 확인할 수 있다. Unity 실행/컴파일 및 테스트는 사용자가 직접 하기로 하여 수행하지 않았다.

### 2026-10-28 · Combat/App — 펫을 마우스와 독립적인 자동 전투로 변경

- `PetSkillController`의 커서 참조, 커서 옆 등장·복귀, 커서와 적의 거리 기반 추적·명중 제한을 제거했다. 씬의 펫 위치를 한 번 기억해 런 시작마다 복원하고, 대상이 없으면 현재 위치에서 0.1초마다 주변을 스캔한다. 가장 가까운 피격 영역의 적을 선택해 접근·공격하고, 유효한 대상은 유지한다. 탐지 반경은 새 대상 선택에만 적용한다.
- 유효성 검사와 후보 선택의 커서 거리 쿼리를 제거하고 거리 비교에 제곱 거리를 사용한다. 기존 재사용 대상 목록, 공격 이펙트 풀, 애니메이션·정렬 변경 시 갱신을 유지한다. 매 프레임 전체 탐색이나 새 목록 할당을 추가하지 않았다.
- `SkillRuntimeStats`, 펫 프리팹, Main 씬 및 `CombatBalanceWindow`에서 커서 추적 한계·대기 거리 설정과 참조를 제거했다. `MainCursorController`의 오래된 펫 관련 주석 및 `docs/pet-skill-design.md`를 갱신했다.
- 격리 Unity 6000.3.13f1에서 펫 PlayMode 5개 및 관련 스탯·밸런스 EditMode 38개가 통과했다. 탐색 주기·최근접 피격 영역·타깃 유지/소멸·무적·사거리·일시정지·재시작·이전 런·예약 공격 종료와 Main 커서 이동 독립성을 검증했다. 협업 정적 검사와 공백 검사도 통과했다. 수동 Game 뷰 확인 및 성능 프로파일러 실측은 수행하지 않았다.

### 2026-10-28 · Combat — 펫 공격 모션 중 이동 차단과 공격 누락 진단

- `PetSkillController`의 고정 0.5초 타이머만으로 이동 잠금을 푸는 경로를 수정했다. 실제 Spine Attack 트랙 완료까지 기다리고, 공격 자세를 Idle로 바꾼 다음 프레임부터 추적을 재개한다. 원본 에셋의 0.2초 혼합을 공격 진입·종료 트랙에서만 0으로 덮어써 이동 중 공격 자세가 남는 현상을 막는다.
- 같은 이름의 애니메이션 재생 생략은 반복 동작에만 적용한다. 단발 Attack은 연속 공격 시에도 매번 처음부터 재생한다. 공격 시작 직전에는 물리 좌표를 동기화해, 적이 이미 사거리를 벗어났는데 이전 콜라이더 위치로 공격을 시작하고 쿨타임을 소비하는 경로를 막았다. 추적 중 매 프레임 동기화는 하지 않는다.
- 약 0.167초의 선딜레이 동안 적이 사거리 밖으로 이동하면 명중이 취소되는 기존 규칙도 확인했다. 이때 무적·사망·다른 런 검사와 이미 소비된 공격 주기는 유지한다. 사거리 안에서 시작한 공격을 무조건 명중시키는 방식으로 판정을 바꾸지는 않았다.
- `PetSkillPlayModeTests`에 실제 BabyDragon Spine 프리팹을 사용하는 완료·혼합·연속 공격 회귀와 오래된 물리 좌표 회귀를 추가했다. 수정 전 3개 실패를 재현했고, 수정 후 격리 Unity 6000.3.13f1 펫 PlayMode 8개 및 협업 정적 검사·공백 검사가 통과했다. 수동 Game 뷰 검증은 수행하지 않았다.

### 2026-10-28 · Combat — 마지막 타격의 데미지 숫자를 남은 체력으로 제한하지 않음

- `CombatDamageApplied.DisplayDamage`를 표시 전용 값으로 분리했다. `MonsterCombatTarget`은 보호막 피해 감소 이후, 남은 체력으로 제한하기 이전의 값을 반환하고 `CombatRunController`가 이벤트에 전달한다. `DamageTextManager`의 표시·합산·오버플로 검사는 이 값을 사용한다. 실제 체력 감소량인 `EffectiveDamage`, 누적 피해, 처치·보상과 기존 호출부 호환성은 유지한다.
- 기존 `DamageTextTests`를 갱신해 실제 몬스터 프리팹의 체력 12에 공격력 10으로 두 번 공격하면 숫자는 각각 10, 체력은 2·0, 누적 피해는 12, 처치는 1회인 것을 확인했다. 치명타 스킬의 마지막 타격도 전체 피해량을 표시하며 죽은 대상에는 추가 숫자를 만들지 않는다. 테스트의 리플렉션 호출을 현재 `ApplyBundle` 인자에 맞췄다.
- 격리 Unity 6000.3.13f1에서 컴파일과 EditMode의 `DamageTextTests` 10개·`MonsterBalanceTests` 9개가 통과했다. 협업 정적 검사와 공백 검사도 통과했다. PlayMode 및 수동 Game 뷰 시각 검증은 수행하지 않았다.


### 2026-10-28 · Data/App/Progression — 공용 젬스톤 아이콘 저장소

- `GemstoneIconCatalog`와 `Data/Resources/GameData/GemstoneIconCatalog.asset`에 6종 젬스톤의 고정 ID, 원본 이미지 경로, Sprite 참조를 등록했다. 기존 512px 오각형 Red/Yellow/Purple/Blue/Green/Gray 아이콘을 참조하며 공급사 원본은 변경하지 않았다. `LoadDefault().GetIcon(id)`로 빌드에서도 조회하고 `TryGetEntry`로 경로를 확인한다.
- `TraitScreenController`의 젬스톤 목록·비용·몬스터 배지가 공용 저장소를 우선 조회한다. 기존 배열은 구형/개별 씬의 대체용으로 보존했다. Main의 `InGameObjects/GemStone/Icon`에 `GemstoneIconView`와 기본 가넷을 연결했고, Inspector ID나 `SetGemstone`으로 종류를 바꿀 수 있다. 다른 씬 편집과 텍스트·잔액은 보존했다.
- 협업 정적 검사, 6종 ID/파일 경로/Sprite GUID 대조, 이번 씬 변경의 참조·범위·공백 검사가 통과했다. Unity 참조 DLL을 사용한 외부 Roslyn 컴파일에서 Data/Progression/App 세 어셈블리가 통과했다. Unity import/Play Mode 및 Game 뷰 시각 검증은 수행하지 않았다. 전체 작업 트리의 공백 검사에는 이번 수정 전부터 있던 Main 씬 직렬화 공백이 남아 있다.

### 2026-10-28 · App/Combat — 전투 젬스톤 획득 목록

- Main의 `GemStoneLists`에 가넷·토파즈·자수정·사파이어·다이아몬드·드래곤 젬 6개 행을 미리 배치했다. 기존 행의 배경·폰트 예외·TargetPoint를 유지하고 공용 아이콘 카탈로그의 종류별 ID와 Sprite를 연결했다. 복사되어 있던 메인 메뉴 복귀 Button은 제거하고 표시 요소의 Raycast를 껐다.
- `CombatGemstoneList`는 현재 SpawnPlan의 활성 몬스터와 실제 드롭 수량·확률로 표시 여부를 정한다. 획득 가능한 종류는 0부터 표시하고 `CombatRunController.GetResourceEarned(id)`로 이번 런의 누적 수량을 읽는다. 실시간 밸런스 편집으로 공급원을 꺼도 이미 획득한 종류는 남긴다. UI에서 영구 지갑을 읽거나 변경하지 않는다.
- `PrototypeRunHud`를 일반/밸런스 전투 시작·진행·결과·Reset에 연결했다. 마지막 프레임의 획득량은 RunResult로 보정하며 이전 RunId의 결과를 거부한다. 매 프레임에는 문자열을 재생성하지 않고 수량이 달라진 행만 갱신한다. VerticalLayoutGroup은 Upper Left, 높이 확장 해제, 간격 24로 활성 행만 위에서부터 쌓는다. 기존 타이머·처치 수는 목록과 겹치지 않도록 상단 중앙으로 옮겼다.
- Unity 6000.3.13f1 격리 복제본에서 컴파일과 관련 EditMode 24개, 신규 Main PlayMode 1개가 통과했다. 6종 씬 연결·희소 목록 정렬·실제 처치 보상·Int64·마지막 처치·재시작·오래된 결과·실시간 편집·일반/밸런스 진입·메인 메뉴 초기화·PlayerPrefs 불변을 검증했다. 협업 경계 및 변경 범위의 참조·공백 검사도 통과했다. 수동 Game 뷰 시각 검증은 수행하지 않았다.
- 기존 `CombatBalanceMainScenePlayModeTests` 2개는 현재 Main의 `connectTraitScreenToCombat = true`에서 기본 시작이 밸런스 모드라고 가정하는 40/96행에서 실패했다. 이 설정과 분기 조건은 이번 변경 이전부터 존재하며, 기존 테스트나 실제 특성 연동 설정은 수정하지 않았다. 신규 테스트는 현재 일반 진입과 명시적으로 특성 연동을 끈 밸런스 진입을 각각 확인한다.

### 2026-10-28 · App — 젬스톤 하단 2열 배치와 수량 색상

- 사용자 참고 이미지에 맞춰 첫 가넷 행은 큰 크기로 유지하고, 나머지 5종은 씬에 미리 만든 `SecondaryGemstones`의 GridLayoutGroup 아래로 이동했다. 고정 2열, 가로 간격 24·세로 간격 16으로 왼쪽부터 채운다. 작은 행과 아이콘 높이는 기존의 절반이며 숫자 최대 크기는 36이다. 최상위 VerticalLayoutGroup은 첫 행과 그리드의 실제 필요 높이만 배치한다. 비활성 종류는 빈 칸을 남기지 않는다.
- 수량 글자색은 가넷 `#FF8277`, 토파즈 `#FFD45C`, 자수정 `#D6A1FF`, 사파이어 `#79BFFF`, 다이아몬드 `#83EEA0`, 드래곤 젬 `#E4E9F1`로 지정했다. 현재 카탈로그의 빨강·노랑·보라·파랑·초록·회색 아이콘에 대응하는 밝은 색이며, 기존 TMP_TiltWarp_Outline의 검은 외곽선과 그림자·글꼴 예외 설정을 유지한다. 전투 보상 및 표시 조건 코드는 변경하지 않았다.
- 격리 Unity 6000.3.13f1에서 기존 젬 목록 EditMode 3개를 갱신해 1개만 보이는 하단 목록·전체 5종의 2열 위치·자동 높이·수량 갱신·초기화를 확인했다. 별도 임시 시각 검사까지 포함한 4개 검사가 통과했고 실제 씬 UI를 600×420 이미지로 렌더링해 숫자색·검은 외곽선·배치를 확인했다. 협업 경계와 이번 씬 변경의 로컬 참조 검사도 통과했다.

### 2026-10-28 · App/Combat — 젬스톤 흡수 연출 기획 확정

- [젬스톤 흡수 기획](../gemstone-collection-presentation-design.md)에 몬스터 위치에서 분출·가속 비행 후 종류별 TargetPoint로 흡수하고 도착 시 TMP 숫자 증가·스케일 팝업을 수행하는 흐름을 정리했다. 사용자 지시에 따라 소형 1·중형 5·대형 10을 고정했고, 43개는 대4·소3, 48개는 대4·중1·소3으로 분해한다. 풀 포화 시 크기별 개수와 출발 위치를 보관해 나눠 발사하며 임의 금액 묶기와 가상 도착 초안을 대체했다.
- Main에 미리 배치할 `GemstoneCollectionController`의 Inspector 그룹·조정값·6종 HUD 참조·Play Mode 적용 시점·값 복사와 Edit Mode 붙여넣기·보상을 지급하지 않는 검수 버튼을 명세했다. 실제 보상과 화면 표시 장부 분리, 중복 정산 차단, 종료/재시작, 숫자 정밀도, 오디오, 효과 감소 및 출시 부하 검수 기준을 포함했다. 컨트롤러와 새 이벤트는 구현 예정이며 아직 추가하지 않았다.
- 사용자 설치 DOTween의 코어 DLL/모듈/설정 및 패키지 메타 버전 1.3.045를 확인했다. 코어 Transform 스케일·진행률 Tween으로 TMP 전용 모듈 없이 구성하는 방안을 기록했다. 설치 확인은 컴파일 검증을 의미하지 않는다.
- 대화용 동작 시안에서 43/48개 분해와 도착 후 표시량, 20마리 예시의 154개 오브젝트·총수량 902, 320px 내용 폭의 HUD 배치를 브라우저로 확인했다. JavaScript 구문 검사·브라우저 오류 확인·협업 정적 검사·공백 검사가 통과했다. 이 작업은 기획 문서만 변경했으며 Unity 런타임 코드·Main 씬 배치·DOTween 연출 구현·Unity 실행/성능 검증은 수행하지 않았다.

### 2026-10-28 · App — 젬스톤 흡수 착점을 수량 텍스트로 수정

- 사용자 수정에 따라 흡수 기획과 대화용 시안의 최종 목적지를 각 젬의 수량 Text (TMP) 중심으로 변경했다. TargetPoint는 고정 수량 영역 중심에 두고 TMP 확대 Transform과 분리하며, 가운데 정렬·중앙 피벗으로 자릿수 증가와 연속 팝업에도 착점을 유지한다. 흡수광도 텍스트 뒤에 배치한다.
- 효과가 행 배경에 미리 가려지지 않도록 배경 → 비행 젬 → 수량 텍스트 순서를 명세하고 시안에 반영했다. Inspector 바인딩·텍스트 기준 착점 오프셋·출시 검수 기준도 갱신했다. Unity 런타임 구현과 씬 배치는 이번 기획 수정에 포함하지 않았다.

### 2026-10-28 · App/Combat — 젬스톤 흡수 연출 구현

- `CombatRunController.RewardResolved`와 값 타입 `CombatRewardResolved`를 추가했다. 최종 가넷·추가 젬을 먼저 계산/검증한 뒤 함께 기록하고 사망 전 몸 위치·런 ID·처치 순번과 전달한다. 보너스가 가넷이면 합쳐 기록하며, 오버플로 시 일부 재화만 지급하지 않는다. 부활 개체의 기존 중복 정산 방지와 드롭 난수·배율 경로를 유지한다.
- Main 루트에 `GemstoneCollectionController`와 6종 고정 텍스트 착점을 배치했다. `GemstoneFlyView` 풀은 1/5/10으로 분해한 모든 젬을 원래 출처에서 분출·가속 비행시키고, 도착 시 `GemstoneCounterPresenter`가 정확한 Int64 수량과 DOTween 팝업을 갱신한다. 풀 포화는 크기별 개수를 보존한 대기로 처리한다. 비행 Canvas는 배경 위, 수량 전경 아래에 두고 실제 텍스트 영역 중심과 TargetPoint를 일치시켰다.
- `CombatGemstoneList`는 표시 종류를 관리하고 연출이 연결되면 직접 수량 덮어쓰기를 멈춘다. `PrototypeRunHud`는 종료 정산과 별도로 최대 0.30초 흡수 마무리 뒤 결과를 표시한다. 시작/취소/재시작/비활성화/포커스·일시정지에 풀·오디오·소유 트윈을 정리하거나 멈춘다. 전역 DOTween 종료 API는 사용하지 않는다.
- Main Inspector에서 크기·분출·궤적·가속 곡선·잔상·흡수광·팝업·음량·풀 예산을 설정한다. 43/48/80마리 테스트는 실제 지급 없이 전투 표시 화면만 잠시 보여주고 복원한다. Play Mode 조정값 복사와 Edit Mode 붙여넣기·Undo·씬 저장을 지원한다. App 소유 기본/추가 젬 합성 수집음을 연결했으며 교체 가능하다.
- 격리 Unity 6000.3.13f1에서 관련 EditMode 45개와 Main PlayMode 검증이 통과했다. 정확한 분해·도착 전 수량 고정·종류별 표시·중복/오래된 사건 차단·일시정지/포커스·Int64 최대값·종료·풀 포화·100회 재시작·80×43 보상의 560개 회수·실제 지갑 불변을 확인했다. 기본 풀의 합성 80마리 테스트는 표시 시계 2초 내 회수를 확인했으며 실기기 프레임 시간 측정과는 별개다.
- 별도 임시 PlayMode 렌더링으로 Main의 실제 배경/2열 HUD/비행 젬/숫자 팝업을 확인했다. 협업 경계·씬 로컬 참조·공백 검사를 수행했다. 목표 최소 기기에서의 CPU/GPU 프로파일링과 최종 사운드 믹싱은 남아 있으며 출시 성능 달성을 주장하지 않는다.

### 2026-10-28 · App — InGameObjects Timer에 남은 전투 시간 연결

- `PrototypeRunHud.timerText`에 Main의 `InGameObjects/Timer/Text (TMP)`를 직접 연결했다. 사용자 요청에 따라 `CombatRunController.RemainingSeconds`를 1/100초 단위로 올림하여 `초:1/100초`로 표시한다(15초 = `15:00`, 14.75초 = `14:75`). 값이 바뀔 때 TMP의 숫자 포맷 API로 갱신하며 매 프레임 새 문자열을 만들지 않는다. Main에서는 별도 `PrototypeTimerText`를 생성하지 않고 기존 모래시계·폰트·외곽선·배치를 사용한다. 연결이 없는 개발 씬의 임시 HUD는 유지한다.
- 남은 시간이 3초 이하이면 다홍색 `#FF664D`로 바뀐다. `PrototypeRunHud.Timer Warning Color`에서 조절할 수 있으며 초기화·재시작에는 원래 텍스트 색을 복원한다. 일시정지에는 전투 시계를 그대로 따르고, 시간이 완전히 끝나야 `00:00`으로 표시한다. Timer에 복사되어 있던 `ReturnToMainMenu` Button과 배경·텍스트 Raycast를 제거해 시간 표시를 눌러 전투가 종료되지 않도록 했다.
- 격리 Unity 6000.3.13f1에서 Main PlayMode 2개(기존 젬스톤 HUD와 새 Timer 수명주기 검증)가 통과했다. 지갑 불변·임시 타이머 중복 없음·일시정지·소수 초·3초 색상 경계·만료·메뉴 복귀·재시작을 확인했다. 협업 정적 검사와 씬 참조 검사, 변경 C# 공백 검사를 통과했다. 전체 diff에는 이번 작업 전 Unity에서 다시 저장된 Main 씬의 기존 직렬화 공백이 남아 있다. 별도 시각 캡처는 수행하지 않았다.

### 2026-10-28 · App — TimeOutPanel과 ResultUI 전투 종료 연출

- Main에 사용자가 추가한 `TimeOutPanel`/`ResultUI`를 재사용해 `BattleEndOverlay`에 연결했다. TimeOut은 0.38초 스케일 팝업 → 0.65초 유지 → 0.18초 페이드 퇴장 후 비활성화되며, ResultUI는 0.32초 진입 후 젬 6종을 0.09초 간격으로 공개하고 0.85초 동안 수량을 올린다. 마지막 젬 흡수가 끝나는 것을 확인한 뒤 결과로 넘어간다. unscaled time을 사용하며 Inspector에서 시간과 움직임 감소를 조절한다.
- 결과에는 실제 `RunResult`의 종류별 보상·처치 수·경과 시간·유효 피해량만 표시한다. 미획득 젬은 0으로 약하게 표시하고, 종류는 ID로 대응한다. Int64 카운트업은 decimal 보간과 정확한 마지막 정수 대입으로 최대값을 보존한다. 배경/패널 클릭은 결과 집계만 완료하고, 연출 완료 전에는 이동 버튼을 잠근다. 테스트 런은 미지급 안내를 표시한다.
- 업그레이드 버튼은 로비로 복귀하고, 다시 전투하기는 직전 Stage 선택과 현재 성장 상태로 새로운 RunId를 만든다. 빠른 연속 클릭·메뉴 전환·Reset·비활성화 시 연출 상태를 정리한다. HUD는 현재 런 ID와 종료 수신 여부를 확인해 중복·이전 런 결과가 새 전투를 덮지 않게 한다. 실제 보상 지급/저장은 기존 HuntManager 정산 경로에 남으며 연출은 지갑을 변경하지 않는다.
- 프레임·버튼·아이콘은 `Assets/DownLoadAssets/GUI-CasualFantasy`, 스파클과 숫자 폰트는 `Casual_GUI/GUI Pro-SimpleCasual`의 에셋을 참조한다. 한글은 기존 공용 NanumGothic 폰트를 런타임 폴백으로 사용한다. 공급사 원본은 수정하지 않았다. 기존 Main의 두 오브젝트와 씬 변경을 유지했다. `BattleResultSceneSetup`은 명시적 씬 구성 메뉴이며 Import 시 자동 변경하지 않는다.
- 격리 Unity 6000.3.13f1에서 컴파일, 관련 EditMode 48개와 Main PlayMode 4개가 통과했다. TimeOut→결과 순서·timeScale=0·6종/0 보상·Int64 최대값·재전투 중복 방지·오래된 결과·로비 복귀·취소·기존 타이머/흡수 동작·PlayerPrefs 불변을 확인했다. Main 렌더로 TimeOut 및 1920×1080/1280×960 결과 레이아웃을 확인했다. 시각 검증 결과 화면의 숫자는 테스트용이며 실제 지갑에 지급하지 않았다. 협업 경계와 Main 로컬 참조 검사도 통과했다.

### 2026-10-28 · App — 전투 결과를 투박한 스타일로 단순화하고 미획득 젬 숨김

- 사용자 피드백에 따라 결과창을 회색 사각 패널·얇은 테두리·단색 버튼으로 변경했다. 영문 보고서 제목·금색 장식·행 배경·스파클·격려 문구·버튼 부제와 부드러운 튕김/순차 등장/아이콘 맥동을 제거했다. TimeOut은 0.15초 두 단계 스케일 팝업, 결과는 즉시 등장하며 보상 숫자만 0.3초 동안 8단계로 집계한다. 전투 기록은 바로 최종값을 표시한다.
- 이번 `RunResult`에서 획득량이 양수인 젬 행만 활성화한다. 미획득 종류는 이름·아이콘·0 표시·자리까지 숨기고, VerticalLayoutGroup으로 획득한 종류를 빈칸 없이 정렬한다. 결과창 높이도 실제 표시 행 수에 맞춰 조절한다. 모두 0이면 종류를 노출하지 않고 `획득한 보상이 없습니다.`를 표시한다. 이전 전투에서 획득했던 종류도 이번에 없으면 다시 숨긴다.
- 다운로드 에셋의 사각 스프라이트를 9-slice로 사용해 모서리가 늘어나지 않게 했고, TimeOut prefab 인스턴스의 외형 override를 명시적으로 저장한다. 원본 공급사 에셋은 수정하지 않는다. 업그레이드/재전투·정산·중복/오래된 런 차단은 기존 연결을 유지한다.
- Unity 6000.3.13f1 격리 검증 프로젝트에서 컴파일과 결과 화면 PlayMode 3개가 통과했다. 일부/전체/0/다음 전투의 서로 다른 보상·빈칸 없는 정렬·첫 결과 프레임 이전 숨김·버튼 이동·PlayerPrefs 불변을 확인했다. TimeOut, 가넷만 획득한 결과, 2종/6종 결과 및 16:9·4:3 렌더를 확인했다. 협업 경계와 Main 씬 로컬 참조 검사도 통과했다.

### 2026-10-28 · App — 결과 집계 후 버튼 DOTween 순차 팝업

- 메인 결과의 보상 집계가 끝날 때까지 두 버튼을 숨긴다. 이후 DOTween Sequence의 Append로 업그레이드(로비) 스케일 팝업을 완료하고 다시 전투하기 팝업을 재생한다. 각 0.22초, 작은 OutBack 반동이며 Main의 `Button Popup Seconds`에서 조절한다. 두 연출이 끝나면 이동 버튼을 활성화한다. 결과 집계 생략 클릭은 버튼 순서를 건너뛰거나 재시작하지 않는다.
- unscaled update로 전투 시간이 멈춰도 재생하며 Hide/비활성화/새 결과에서는 해당 Sequence만 Kill하고 버튼 스케일을 초기화한다. 움직임 감소 설정에서는 두 버튼을 바로 표시한다. 기존 투박한 외형과 이번 전투의 미획득 젬 숨김을 유지한다.
- Unity 6000.3.13f1 격리 프로젝트에서 컴파일과 결과 PlayMode 5개가 통과했다. 실제 프레임의 집계→업그레이드 완료→재전투 시작 순서, timeScale=0, 연출 중 이동 차단, 중복 클릭, 취소 후 재진입, 움직임 감소, 기존 이동/보상 표시 및 PlayerPrefs 불변을 확인했다. 협업 경계 검사도 통과했다.

### 2026-10-30 · App/Combat/Data/Progression — 30초 보스 도전·체력바·토벌 보상

- Main 보스 도전 버튼을 `BeginBossRun`에 연결했다. 20개 `BossDefinition` 에셋은 HP·이동속도·외형·특성·보상을 소유하고 별도 `BossRoot`에 스냅샷으로 적용된다. 기존 프로젝트 소유 몬스터 외형 5종을 재사용하며 HP 750·가넷 1,000부터 시작하는 수치는 초기 밸런스다. 빠른 이동·순간이동·보호막을 단계별로 구성했다.
- 각 단계는 30초, 보스 1마리, 추가 스폰 없음이다. 사용자가 배치한 `BossSlider`를 보존해 현재/최대 체력·체력 비율·단계/이름을 연결했다. 처치 즉시 성공, 시간 초과·포기는 보상 0이며 정확한 만료 시각의 피해는 무효다.
- 성공 시 최대 128개 풀 슬롯에서 보석을 동시에 분출해 수량 HUD로 흡수한다. 가장자리 처치에도 분출 영역을 화면 안에 유지한다. 하나의 시각 오브젝트에 여러 보석을 묶으며 Int64 합계를 보존한다. 실제 정산은 연출과 독립적이고, 성공 시 남은 시간은 유지한다.
- 분출 → 성공/실패 팝업 → 기존 결과 UI 순서다. 성공은 다음 단계 도전, 실패는 같은 단계 재도전, 공통 업그레이드는 특성 화면으로 이동한다. 20단계 성공 뒤에는 일반 전투 버튼을 제공한다. 보스 도전 재진입은 저장된 다음 미완료 단계이며 전체 완료 시 20단계다.
- `RunRequest`/`RunResult`에 단계 메타데이터를 추가했다. 보상·최고 클리어 단계·정산 RunId를 기존 v4 저장에 함께 기록한다. 저장 거절 시 메모리 지급을 되돌리고 결과 행동에서 재시도한다. 연구 초기화는 보스 기록을 보존한다. 일반 전투 밸런스 편집은 활성 보스전에 적용하지 않는다.
- 격리 Unity 6000.3.13f1에서 관련 Edit Mode 74개 및 Play Mode 9개를 검증했다. Main 버튼·BossSlider·실패/재도전·성공/다음 단계·업그레이드 이동·20단계 종료·대량 Int64 보상·중복 정산·저장 실패 복구를 확인했다. 실제 전투/분출/성공 화면을 1920×1080으로 렌더링해 확인했다.
- 협업 경계·영문/한국어 데이터 동기화·한국어 참고본 4개 및 전투 JSON 8개 테스트 통과. `validate_game_information.py`는 기존 Main의 BabyDragon `cursorAnchor` 고정 참조 검사에서 실패했다. 작업 전 Main 스냅샷에도 같은 참조가 없음을 확인했다. 이번 추가분의 공백 검사는 통과했으며, 사용자가 먼저 수정한 공급사 에셋 3개와 Main의 기존 직렬화 공백은 보존했다.

### 2026-10-30 · App — Button_BOSSHUNT 클릭 이벤트 연결

- 사용자가 배치한 Main의 `Button_BOSSHUNT` 프리팹 인스턴스에서 OnClick의 `BeginPrototypeRun`을 `HuntManager.BeginBossRun`으로 변경했다. 기존 대상 컴포넌트와 버튼 배치를 유지하며 활성 호출은 하나다.
- 씬 변경이 콜백 이름 한 줄뿐임을 확인하고 대상 컴포넌트·함수·호출 상태 및 협업 정적 검사를 통과했다. 이번 버튼 연결 변경 후 Unity Play Mode는 다시 실행하지 않았다.

### 2026-10-30 · Combat/App — 보스 처치 중 스킬 종료 참조 오류 수정

- 보스 치명타의 `CompletionRequested`가 같은 호출 안에서 모든 스킬을 종료·풀 반환하므로, 화염 배기가 피해 적용 뒤 비워진 `_random`/`_combat`을 참조하던 오류를 수정했다. 피해 성공은 유지하되 종료된 런의 추가 VFX·쿨타임 갱신·충돌 순회·중복 풀 반환·타격 기록 추가를 중단한다.
- 같은 경로의 레이저 참조 오류와 여러 헤드샷/벼락 이펙트가 활성화됐을 때의 목록 범위 오류도 수정했다. 스킬 갱신 시작 시의 RunId를 보존하고 타격 콜백이 돌아온 뒤 동일한 활성 런인지 확인한다. 헤드샷 범위 타격 중 종료되면 비워진 타깃 집합의 순회도 즉시 끝낸다.
- 격리 Unity 6000.3.13f1에서 수정 전 7가지 보스 치명타 시나리오의 참조/목록 오류를 재현했다. 수정 후 새 회귀 검증과 기존 4종 스킬·Main 보스 테스트를 합친 Play Mode 23개가 모두 통과했다. 화염 배기의 생성 즉시/이동 중/겹침 타격, 동시 이펙트 풀 회수, 재시작 뒤 정상 타격과 VFX, 실제 Main의 2단계 화염 처치 → 결과 → 3단계 진입을 확인했다. 기존 버튼 검증은 사용자가 배치한 `Button_BOSSHUNT`를 이름으로 찾아 연결을 확인하도록 보완했다.
- 협업 경계 및 변경 코드 공백 검사를 통과했다. 사용자의 플레이 세션과 저장은 건드리지 않고 별도 검증 프로젝트를 사용했다.

### 2026-10-30 · Data/Contracts/Combat/App — 보스 다종 젬 보상·이름 엑셀 자동 반영

- 보스의 가넷+단일 추가 젬 필드를 `clearRewards` 목록으로 교체했다. `RunRequest.BossClearRewards`는 유효한 재화 ID·양수 수량을 중복 없이 복사해 전투 중 SO 변경과 분리한다. 토벌 시 전 종류를 검증 후 한 번 기록하며 일반 몬스터 드롭을 중복 지급하지 않는다. 실패는 기존처럼 0, 지급/저장/RunId 중복 차단은 기존 정산 경로를 사용한다.
- 1~4단계 가넷·토파즈·자수정, 5단계부터 사파이어, 9단계부터 다이아몬드, 13단계부터 드래곤 젬을 추가했다. 기존 가넷 수량을 유지하고 추가 젬은 가넷 대비 35%·15%·6%·2.5%·1%를 반올림한 초기값이다. 일반 몬스터 해금 여부와 관계없이 보스 SO의 목록을 지급한다. HUD는 예정 보상을 표시하고, 성공 분출·결과창은 실제 다종 보상을 반영한다.
- `Assets/CursorHunter/Data/Authoring/BossNames.xlsx`의 `보스 이름` 시트에 1~20단계·고정 ID·수정 가능한 이름을 작성했다. Excel 저장 후 Unity의 Asset Import에서 이름만 SO에 반영하며, 플레이 중 변경은 Edit Mode 복귀까지 미룬다. ID 기반으로 연결하므로 행 순서 변경을 허용하고, 중복·누락·빈 이름·수식·단계/ID 불일치는 전체 반영 전에 거절한다. `Tools > Cursor Hunter > Boss Names > Open Excel / Apply Excel` 메뉴를 제공한다. 외부 Excel 라이브러리나 Python 설치 없이 Editor에서 XLSX의 XML/ZIP을 읽으며 빌드는 SO를 사용한다.
- 격리 Unity 6000.3.13f1에서 Edit Mode 66개, Play Mode 19개 통과. 이름의 한글/공유 문자열/inline 문자열·순서 변경·자동 Import·비이름 필드 보존·잘못된 표의 부분 반영 방지, 다종 보상 캡처/정산/실패/중복, 일반 전투, 보스 치명타 회귀 및 20단계 흐름을 확인했다. 6종 Int64 보상의 제한된 풀 분출과 최종 수량 보존, 잠긴 일반 젬의 보스 지급/저장도 확인했다.
- 엑셀 전체 시트를 렌더링해 이름과 사용 안내를 검수하고, 실제 Main의 6종 동시 분출을 캡처해 확인했다. 협업 경계와 변경 코드 공백 검사를 통과했다. 사용자 씬·플레이 세션·저장은 이번 작업에서 수정하지 않았다.

## 2026-10-30 · Data/App — 보스 이름 다국어 확장

- 보스 이름 엑셀을 `단계 / 보스 ID / ko / en` 구조로 확장했다. 기존 20개 한국어 이름과 ID를 유지했으며 영어는 번역 입력용 빈 열이다. 추가 언어는 `ja`, `zh-Hans`, `pt-BR` 등 코드 열을 추가하면 된다. 옆에 있던 안내는 별도 `사용 안내` 시트로 옮겨 언어 열을 계속 추가할 수 있게 했다. 두 시트를 렌더링하고 저장된 파일의 기존 이름·단계·ID 보존을 확인했다.
- Editor 가져오기는 임의 개수의 언어 열과 AA 이후 열, 지역 코드, 언어 열 순서 변경을 지원한다. 모든 행·언어를 검증한 후 기존 `displayName`에 한국어, `localizedNames`에 나머지 번역을 반영한다. 빈 번역·삭제한 열은 이전 번역도 제거한다. 중복 코드, 잘못된 코드, 기본 한국어 누락, 제목 없는 번역, 수식·너무 긴 이름 등은 부분 반영 없이 거절한다. Excel 저장 자동 반영과 플레이 종료 후 반영 정책을 유지한다.
- `LocalizationCatalog.SetLanguage`의 ko/en 제한을 제거하고 코드 정규화 및 지역→상위 언어→한국어 대체 표시를 연결했다. 기존 UI JSON의 ko/en은 호환되고 추가 번역은 `translations` 목록으로 확장 가능하다. 보스 체력바는 전투 중 언어 변경을 즉시 반영하고 비활성화 시 이벤트를 해제한다. 언어 선택 UI나 번역문 자동 생성은 이번 범위에 포함하지 않았다.
- `TypographySettings.localeFonts`에서 문자권별 원본 폰트를 지정할 수 있다. 기본 한국어 폰트를 TMP 대체 폰트로 유지해 미번역 한국어 이름도 표시하며, 동적 폰트의 빈 대체 목록을 초기화한다. 기존 공용 TMP 지역화 라벨도 언어에 따라 폰트를 갱신한다.
- 격리 Unity 6000.3.13f1에서 Edit Mode 31개, Play Mode 18개 통과. 언어 추가/삭제/정렬, 미번역·지역 대체, 자동 Import, 기존 수치 보존, 공용 UI 호환과 폰트 선택, Main 전투 중 언어 변경·재시작, 1~20단계 보상/결과 흐름 및 보스 처치 스킬 회귀를 확인했다. 협업 경계와 변경 코드 공백 검사도 통과했다. 사용자 Main 씬·플레이 세션·저장은 수정하지 않았다.

## 2026-10-30 · Data — 보스 이름을 일반 몬스터 명칭으로 통일

- 사용자 요청에 따라 현재 일반 `MonsterDefinition`과 `progression-catalog-2026-10-14.md`의 이름을 대조하고, 보스 외형 GUID가 같은 일반 몬스터의 이름으로 20개 보스 SO와 이름 엑셀의 `ko` 열을 맞췄다. 1~5단계는 그루터기·독버섯·눈요정·골렘·판도라 상자이며 이후 5단계마다 같은 이름을 사용한다. 기존 수식어와 2/3/4 접미 숫자는 제거했다.
- 엑셀 사용 안내에 이름 원칙을 반영하고 두 시트를 렌더링해 검수했다. 저장된 XLSX와 20개 SO 이름 일치, 한국어 이름/관련 안내 외 셀 보존, 이름 외 SO 데이터 보존을 확인했다. 협업 경계 검사를 통과했다. 문자열 데이터 변경만 있어 Unity 실행 테스트는 재실행하지 않았다.

## 2026-10-30 · Combat/Data/App — 보스 6~20단계 전용 외형과 무특성 편성

- 요청의 시작 범위인 6단계부터 20단계까지 일반 몬스터 10종의 실제 원본 프리팹과 겹치지 않는 15종을 배치했다. `Combat/Prefabs/Monsters/BossVisuals`의 단계별 Variant를 새로 만들고 각 BossDefinition의 `visualPrefab`에 연결했다. 공급사 원본은 수정하지 않았다. 원본 GUID와 단계별 전용 프리팹은 `assets.md`/`asset-map.json`에 기록했다.
- 6~10단계: 촛불정령·폭탄꽃·가시선인장·일개미·사마귀. 11~15단계: 식충꽃·왕눈파리·기계잠자리·악마벌·맹독거미. 16~20단계: 돌전갈·나무골렘·해적유령·해골전사·흡혈귀. 이름은 실제 프리팹 외형을 확인해 정했고 엑셀의 `ko` 열 및 SO를 동기화했다. 다국어 입력 열과 자동 반영 구조를 유지한다.
- 새 편성의 특수 능력은 전부 None, 이동은 BoundedWander, 이동속도는 0.6으로 통일했다. 능력 지속시간·강도는 0이다. 단계별 체력·보상·시각 배율·피격 영역·30초 제한은 유지했다. 1~5단계는 기존 외형·이름·특성을 유지한다. 새 비주얼의 공급사 Collider2D는 비활성화하고 공용 BossRoot 판정을 사용한다.
- 반복하는 사망 클립 13종은 `BossVisuals/Animations`에 복사해 loopTime을 끄고 Animator Override Controller로 연결했다. Walker·Ghost의 기존 비반복 사망 클립은 그대로 사용한다.
- 격리 Unity 6000.3.13f1에서 Edit Mode 41개와 Play Mode 14개 통과. 일반/다른 보스와의 원본 중복 방지, 특성 없음/공통 속도, 사망 반복 해제, 누락 스크립트, 이름 엑셀, 6~20단계 실제 소환·Idle/Walk/Hit/Dead 상태·피해 적용·토벌·최종 결과 및 기존 1~20단계 흐름/스킬 종료 회귀를 확인했다. Main의 15개 단계 캡처와 엑셀 두 시트를 검수했다. 최종 이름 20개 SO–XLSX 일치 및 체력·보상 보존을 별도 검증했고 협업 경계 검사를 통과했다. 사용자 Main 씬과 저장 데이터는 변경하지 않았다.

## 2026-10-30 · App — 보스 이름 단독 표시와 HP 숫자 타격 효과

- `BossHealthPresenter`의 제목에서 `단계 / 20` 접두어를 제거하고 현재 언어의 보스 이름만 표시한다. 기존 언어 변경·미번역 대체 경로를 유지한다.
- HP 감소 시 `Text_Value`를 원래 스케일의 1.2배로 즉시 확대하고 0.18초 동안 원래 크기로 복귀시킨다. 배율·시간은 Inspector에서 조절할 수 있다. 실제 시간을 사용하며 연속 타격은 고정 최대 크기에서 다시 시작한다. 첫 표시·같은 HP에서는 재생하지 않고 숨김·비활성화·새 런에서 원래 스케일을 복원한다. 매 타격 코루틴이나 Tween 객체를 만들지 않는다.
- 격리 Unity 6000.3.13f1에서 보스 Main Play Mode 8개 통과. 이름 단독 표시와 언어 전환, 연속 타격의 크기 상한, 시간 정지 중 복귀, 미변경 HP, 재시작 초기화 및 기존 성공/실패/다음 단계 흐름을 확인했다. 기본·피격 화면을 캡처해 확인하고 협업 경계와 코드 공백 검사를 통과했다. Main 씬·공급사 프리팹·사용자 저장은 이번 변경에서 수정하지 않았다.

## 2026-10-30 · App/Combat — Combat Balance 보스전 지원

- 보스전 중 적용 차단을 제거하고, 특성 연동 여부와 관계없이 활성화한 Combat Balance의 최종 공격력·커서·7종 스킬 설정을 일반·보스 테스트 시작에 사용한다. 진행 중인 보스전도 같은 RunId와 경과 시간을 유지해 실시간 편집한다. 일반 몬스터 편성·상한·일반 제한시간은 보스 데이터와 별도로 보존한다.
- `보스` 탭과 `BossBalanceSettings`를 추가했다. 1~20단계의 최대 HP·이동속도·시각 크기·피격 영역을 편집하고, Play 중 비전투 상태에서 선택 단계를 직접 테스트할 수 있다. 해금 우회는 Editor 테스트 설정이 있을 때만 허용한다. 보스는 항상 30초·한 마리이며 HP 변경은 남은 비율을 보존한다. 스포너는 보스 라이브 편집에서 다른 종 추가·현재 보스 제거·다중 생성 설정을 거절한다.
- `최종 설정 스탯 > Save`는 해당 BossDefinition의 다섯 수치를 공통 기본값 저장과 같은 트랜잭션으로 반영한다. ID·이름/번역·외형·특성·다종 보상·메타 GUID를 보존한다. BossSlider는 현재 HP가 같아도 최대 HP 변경을 반영하고 밸런스 변경을 피격 팝업으로 표시하지 않는다.
- 테스트 토벌은 Discard로 정산하고 실제 지갑·저장 최고 단계·메모리의 세션 최고 단계를 올리지 않는다. 재도전·다음 단계·일반 전투 재시작에도 테스트 설정을 유지하며, 설정 해제 후 실제 해금 조건과 기본값으로 복귀한다.
- 격리 Unity 6000.3.13f1에서 Edit Mode 26개와 Play Mode 15개 통과. 보스 SO 저장/잘못된 입력/Int64/비수치 필드 보존, 기존 기본값 저장, Main 보스 라이브 변경/HP 비율/동일 개체/무정산/다음 단계, 20단계 직접 테스트, 특성 연동 상태의 일반·보스 설정 유지와 기존 스킬 실시간 편집을 검증했다. 협업 경계 및 변경 코드 공백 검사도 통과했다. 사용자 Main 씬·보스 원본 수치·실제 저장은 변경하지 않았다.

## 2026-10-30 · App — Combat Balance 보스 토벌 젬 분출 누락 수정

- `GemstoneCollectionController.CompleteRun`이 토벌 성공뿐 아니라 `SettlementPolicy.Eligible`도 요구해 Combat Balance의 `Discard` 성공에서 젬 분출을 생략하던 문제를 수정했다. 연출은 `BossDefeated`를 기준으로 재생하고, 실제 지급·클리어 기록의 Discard 처리는 유지한다. 토벌 실패·포기는 분출하지 않는다.
- 수정 전 같은 6종 보상 입력에서 Eligible은 16개가 생성되고 Discard는 0개가 생성되는 회귀 실패를 재현했다. 수정 후 양쪽 정책 모두 동시 분출·중복 완료 방지·Int64 합계 보존을 검증했다. Main 테스트는 테스트 토벌의 100~128개 동시 생성, 분출 중 결과창 대기, HUD 최종 수량, 다음 단계 진입과 실제 저장 불변을 확인한다.
- 격리 Unity 6000.3.13f1에서 젬 연출 Edit Mode 25개와 Main 보스 Play Mode 10개 통과. 테스트 토벌의 실제 분출 화면도 캡처해 확인했다. 기존 외형 검증의 피해 1 고정 기대는 치명타에 따라 실패할 수 있어 실제 HP 감소를 확인하도록 보완했다. 협업 경계·코드 공백 검사를 통과했고 사용자 씬·저장은 변경하지 않았다.


## 2026-10-30 · App — 보스 밸런스 테스트의 구매 특성 누락 수정

- 보스 HP만 편집해도 Combat Balance가 플레이어 전체를 수동 최종값으로 시작해 구매한 공격력·커서·스킬·유물이 빠지던 경로를 수정했다. `UsePlayerProgression`을 기본 true로 추가하고, 특성 연동이 켜진 Main에서는 매 테스트 시작에 최신 `ProgressionCombatSnapshot`을 가져온다. `RunCoordinator`는 정확한 스킬 해금/강화 매핑과 유물을 일반 시작과 같이 적용하되 정산은 Discard로 유지한다.
- 전투 중 적 수치 편집은 현재 플레이어와 활성 스킬을 다시 설정하지 않는다. 편집창의 `구매한 플레이어 특성 사용`을 끈 경우만 기존 공격력·커서·스킬의 수동 최종값 경로를 사용한다. 구매 모드의 플레이어 항목은 읽기 전용이며, 수동 전투에서 구매 모드로의 전환은 전투 종료 후 허용한다. 기존 창/SessionState 초안에는 새 기본 모드를 적용하고 명시적으로 고른 수동 모드는 유지한다.
- 구매 전 잠긴 스킬, 모든 실제 노드 구매 후 일반·보스의 같은 플레이어 수치 및 7종 스킬 설정, 오래된 테스트 초안 이후 새 구매 반영, 보스 HP 라이브 변경 중 플레이어/RunId/시계 보존, 테스트 토벌의 지갑·클리어 기록 불변을 검증했다. 기존 수동 입력 테스트는 해당 모드를 명시하도록 갱신했다.
- 격리 Unity 6000.3.13f1에서 관련 Play Mode 21개(보스 12, 일반 밸런스 2, 젬 목록 2, 결과 UI 5) 모두 통과했다. 협업 경계와 코드/문서 공백 검사도 통과했다. 사용자 Main 씬·실제 구매·저장 데이터는 수정하지 않았다.


## 2026-10-30 · App/Progression — 버튼용 보스 진행도 초기화

- `HuntManager.ResetBossProgress()`를 매개변수 없는 public void 함수로 추가했다. 버튼 연결은 사용자가 수행한다. `TraitScreenController.TryResetBossProgress()`가 최고 클리어 단계를 0으로 저장하고, App은 세션 단계·마지막 보스 재도전 상태를 초기화한다. 이후 보스 도전은 1단계이며 2단계 이상은 다시 잠긴다(명시적인 Combat Balance 테스트 우회는 기존대로 유지).
- 지갑·구매 노드·기지급 토벌 RunId를 보존한다. 미정산 성공 보상은 먼저 저장해 보상 유실을 막고, 저장 실패 시 단계 변경을 되돌려 재시도할 수 있다. 성공한 초기화는 현재 보스전/결과/젬 연출을 정리하고 전투 화면에서는 메인으로 돌아간다. 연구·설정 화면과 일반 전투는 유지한다.
- 격리 Unity 6000.3.13f1에서 기존 보스 Play Mode 12개와 신규 초기화 3개를 검증했다. 신규 테스트는 씬 재로드 후 1단계 진입, 다른 저장 필드 완전 보존, 반복 초기화·옛 토벌 결과 재호출의 중복 지급 방지, 활성 보스전 초기화, 저장 실패 복구, 미정산 보상 보존을 확인했다. 실패 시나리오의 의도된 경고를 LogAssert.Expect로 등록한 후 신규 3개를 재실행해 모두 통과했다. 협업 경계 및 코드/문서 공백 검사 통과. 실제 사용자 저장 초기화나 버튼/씬 변경은 수행하지 않았다.


## 2026-10-30 · App/Data — 결과창 테마에 맞춘 BossSlider 글꼴 보강

- 사용자가 첨부한 결과창을 글꼴 기준으로 삼았다. `BossHealthPresenter`의 제목은 지역화 폰트 Bold·최대 38, 체력 숫자는 결과창에서 쓰던 Rubik SemiBold의 Bold·최대 28로 적용했다. `TypographySettings.numericFont`와 `LocalizedTypography.GetNumericFont()`로 기본 숫자 폰트를 등록했다. 두 라벨에는 흰색 글자와 얇은 어두운 SDF 테두리를 적용한다.
- 라벨별 재질을 소유·해제해 공유 폰트/결과창 재질의 변경을 막는다. 언어가 변경되면 제목의 지역화 폰트를 다시 적용한다. 텍스트 가로 영역을 확장하고 한 줄 자동 크기 조절을 사용하며, 체력은 1.2배 피격 팝업을 위한 좌우 공간을 확보한다. 바·아이콘 배치, 원본 프리팹, Main 씬은 수정하지 않았다.
- 격리 Unity 6000.3.13f1에서 기존 피격 스케일/일시정지/재시작 및 언어 변경 검증 2개와 임시 시각 확인 1개를 통과했다. 1920×1080 Main 화면과 HUD 부분을 렌더링해 기본·피격·긴 보스 이름·Int64 최대 체력 표시를 확인했다. 최대 체력이 잘림 없이 한 줄로 표시되고 숫자 공유 재질은 바뀌지 않음을 확인했다. 임시 캡처 검증 코드는 실제 프로젝트에 추가하지 않았다. 협업 경계 및 코드/문서 공백 검사 통과.

## 2026-10-30 · Combat/App — 보스 사망과 젬 분출 동시 재생

- 치명타가 사망 상태를 시작해도 `RunCoordinator.Complete`의 `MonsterSpawner.StopRun`이 같은 호출에서 보스를 삭제하던 원인을 수정했다. 성공 종료만 죽은 보스를 별도의 연출 참조로 보존한다. 전투·스킬 종료와 보상 정산은 즉시 마치고 스폰 목록·공격 판정·부활 대상에서 제거한다. 실패·포기·일반 종료는 기존 정리 경로를 유지한다.
- `MonsterCombatTarget`은 남은 사망 클립을 실제 시간으로 끝까지 재생한 뒤 제거한다. 일반 몬스터의 6초 부활 유예는 유지하고 보스 완료 연출에만 적용하지 않는다. 애니메이터가 없거나 멈춘 경우의 정리 기한을 두며, 다음 전투·메뉴 복귀·진행도 초기화는 남은 연출을 즉시 정리한다.
- `HuntManager.IsBossDeathPlaying`으로 연출 상태를 전달하고 `BattleResultPresentation`은 사망과 젬 흡수가 모두 끝날 때까지 결과창을 숨긴다. 젬 분출은 치명타 시점에 사망과 동시에 시작하고 기존 수량·지급 정책을 유지한다.
- 격리 Unity 6000.3.13f1에서 Play Mode 30개(보스 18, 스킬 처치 회귀 7, 결과 UI 5)를 통과했다. 1~20단계 전체 사망 상태 진행·시간 정지 중 완료·즉시 젬 생성·추가 피해 거절·종료 후 제거, 결과창 대기, 애니메이터 누락, 다음 도전/메뉴/초기화/시간 초과 정리를 확인했다. 1·13단계 사망과 3·6종 젬의 동시 화면을 렌더링해 검수했다. 협업 경계와 코드/문서 공백 검사 통과. 사용자 Main 씬·공급사 에셋·실제 저장은 변경하지 않았다.
### 2026-10-29 · App/Progression/Data — 온보딩·초반 연구 단계·밸런스 UI

- 새 진행도는 연구 코어만 먼저 구매 가능하며, Main 일반 전투 시작은 코어와 그루터기 해금 전 특성 화면으로 안내한다. 코어 구매 직후 그루터기를 자동 선택한다. 그루터기 시작 생성 수는 2마리/0.75초, 생산 연구는 3·4·5마리로 설정했다. 생산값은 HP와 독립이며, 실제 HP는 GameInformation/MonsterDefinition에서 따로 읽는다.
- 회오리·번개·불꽃 투사체·마력 구체·레이저를 보스 단계 1~5에 순차 잠금했다. 헤드샷과 베이비 드래곤은 5단계 이후 선행 스킬에 연결했다. 저장 데이터에 보스 단계 0~5를 추가하고 `BossDefeated` 완료 결과에 한해 단계가 상승하도록 훅을 넣었다. 다만 현재 Main에는 Boss 런 시작·보스 대상·처치 결과 경로가 없어 실제 전투 승리 연동은 미완료다. 단계별 잠금은 특성 테스트 도구로 확인해야 한다.
- Editor Play Mode에 전투 남은 시간과 독립적인 경과 시계를 추가했다. 비용 팝업에 젬 아이콘을 연결하고, 실제 구매 가능 상태의 노드에만 좌상단 `!`를 표시한다. 팝업 본문은 보드 노드 raycast를 통과시키며 액션 버튼은 유지한다. 연구 보드는 Elastic pan/관성을 사용하고, 몬스터 정보에는 HP·생성 간격·가넷/젬 보상을 표시한다.
- Main 기본 공격력 10, 첫 구매 후 12, 치명타 기본 5%/배율 2배를 비교했다. 보스 1 신규 몬스터인 여왕벌(HP 30)은 최대 단일 치명타 24로 2회, 독버섯(HP 55)은 3회가 필요하다. 생산 연구는 HP를 바꾸지 않는다. 계산은 정적 데이터 확인이며 Unity 전투 검수는 미실행이다.
- `python3 tools/validate_collaboration.py`가 Unity 버전 고정·5개 어셈블리 경계·신규 GUID·82개 에셋 매핑·2개 역할 스킬 검증에서 통과했고 JSON 파싱과 `git diff --check`도 통과했다. 이 정적 검사는 Unity import/compile/Play Mode를 포함하지 않는다. Unity Editor 컴파일/Play와 시각 검수는 CHK-02로 남긴다.

### 2026-10-29 · Progression — 브랜치 검수 및 보스별 스킬 정리

- Unity Editor 로그의 컴파일 작업 경로가 `/Users/junyoung/Documents/git/unity-cursor-hunter`인 것을 확인했다. 이 경로는 `master` 체크아웃이고 이번 변경이 있는 브랜치는 별도 worktree에 있으므로, 초기화 후에도 그루터기가 보이고 초반 스킬 구성이 그대로인 증상은 브랜치가 아닌 프로젝트를 실행한 결과다. `Tools > Cursor Hunter > Combat Balance`는 특성 구매 상태를 대체하지 않으며 사용할 필요가 없다.
- 성장 트리에서 헤드샷·베이비 드래곤 구매 노드를 제거하고, 토네이도·벼락·화염 배기·마력 구체·레이저를 보스 1~5에 하나씩 배정했다. 전투 JSON의 7종 정의는 유지하고, 런타임 데이터 검증에 각 보스 단계가 스킬 한 종류만 여는 규칙을 추가했다.
- 드래그 중 손 모양은 UI 오버레이 추적 대신 보유 손 아이콘을 OS 커서 텍스처로 사용하도록 바꿨다. 화면 좌표와 캔버스 로컬 좌표를 매 프레임 변환하던 포인터 오프셋 경로를 제거했다. Unity 화면 검수는 아직 수행하지 않았다.
- `validate_game_information.py`의 BabyDragon 씬 검증은 제거된 `cursorAnchor` 필드 대신 Main에 실제 직렬화된 `petRoot`·`groundRing`·`worldCamera` 참조를 확인하도록 바로잡았다. 협업/영문·한글 데이터/전투 정보 정적 검증과 JSON 파싱 및 `git diff --check`가 통과했다. Unity Import·컴파일·Play Mode는 실행하지 않았다.

### 2026-10-29 · App/Progression — 메인 메뉴 진입 가이드와 비전투 BGM

- 신규/전체 초기화 프로필의 첫 화면을 특성 화면에서 Main 메뉴로 변경했다. `Trait` 버튼에만 포커스·금색 펄스 테두리를 주고 나머지 화면을 어둡게 막으며, 버튼 클릭 후 9단계 특성 안내를 시작한다. 저장 진행도가 있는 프로필은 기존처럼 안내 없이 시작한다.
- Trait 진입 및 특성 카드 문구는 줄바꿈과 자동 폰트 축소를 사용하고 카드 폭·높이를 넓혀 짧은 해상도에서의 텍스트 잘림을 줄였다. 클릭음은 App 메뉴의 모든 버튼과 Trait 동적 버튼에 기존 런타임 합성 피드백을 연결한다.
- 21초 오리지널 스테레오 판타지 음악을 `App/Resources/Audio/PeacefulFantasyLoop.wav`로 추가했다. Main/필드 선택/특성 등 비전투 화면에서 페이드 재생하고 Combat 화면에 진입하면 페이드 정지한다.
- `validate_game_information.py`, `validate_collaboration.py`, `git diff --check`가 통과했다. Unity import/컴파일/Play Mode 및 음악 청취와 화면 레이아웃 검수는 수행하지 않았다.

### 2026-10-29 · Progression — 온보딩 중 hover 설명 복구와 우클릭 연습

- 온보딩이 활성화되면 hover 설명 호출을 막던 조건을 제거했다. 회색 안내막은 화면에 보이는 노드의 포인터 판정을 통과시키고, 설명 팝업은 안내막 위에 표시한다. 설명을 보는 동안 안내 카드를 잠시 숨겨 겹침을 막고, 마우스를 벗어나면 설명을 닫고 안내 카드를 복원한다. 현재 안내 순서 밖의 노드는 설명만 볼 수 있으며 구매/초기화는 제한한다.
- 첫 공격력 강화에서 아이콘 우클릭을 직접 연습한다. 좌클릭과 안내 카드의 설명 보기로 효과·비용을 살펴볼 수 있고, 실제 우클릭 시에만 구매 후 다음 단계로 넘어간다. 온보딩 종료 뒤 화면을 다시 열면 안내 입력 제한도 해제한다. 활성화 다음 프레임의 보드 맞춤이 안내 확대값을 덮어쓰던 경로를 함께 정리했다.
- 사용자가 확인한 현재 버튼 클릭음과 몬스터 피격음을 유지했다. 이번 수정에서 오디오 파일·합성 로직은 변경하지 않았다.
- 사용자 프로젝트와 별도 회사/제품명을 가진 임시 복제본에서 Unity 6000.3.13f1 컴파일과 `TraitTooltipPlayModeTests` 2개가 통과했다. 실제 UI raycast를 통한 hover 설명, 안내막 위 전경 순서, 마우스 이탈 시 복원, 일반 화면 팝업, 안내 순서 밖 구매 차단, 우클릭 연습 건너뛰기 차단, 1회 비용 차감, 9단계 완료 후 재진입을 확인했다. 협업·게임 정보 정적 검증 및 공백 검사도 통과했다. 해상도별 실제 화면과 물리 마우스 체감 검수는 남아 있다.

### 2026-10-29 · Combat — 토네이도 발동음과 지속 회전음 보강

- 기존 토네이도는 0.36초의 약한 발동음만 공용 10채널 피격/처치음 풀로 재생했고, 풀이 모두 사용 중이면 소리가 생략될 수 있었다. `TornadoAudioFeedback`를 추가해 필터링한 바람·저음·피치 변화가 있는 0.95초 발동음과 2초 스테레오 회전 루프를 전용 2채널에서 재생한다. 실제 토네이도 생성에 성공한 회차에만 발동음을 낸다.
- 토네이도 개수가 많아도 한 회전음의 음량을 상한 내에서 조절한다. 클립은 실행 중 한 번만 합성하고 채널은 컨트롤러가 재사용한다. 일시정지/재개와 스킬 비활성화/전투 종료에 오디오를 맞추며 마지막 개체가 사라지면 회전음을 페이드 정지한다. Inspector의 Cast Sound Volume(기본 0.62), Wind Sound Volume(기본 0.22)을 제공한다. 버튼·몬스터 피격/처치음의 합성 코드는 변경하지 않았다.
- 별도 회사/제품명으로 분리한 임시 Unity 6000.3.13f1 프로젝트에서 컴파일과 `TornadoSkillPlayModeTests` 3개가 통과했다. 공용 채널 포화에도 전용 발동/회전음 재생, 스테레오 클립의 유효 신호·지속 길이·피크, 일시정지/재개, 개체 소멸·전투 취소 후 정리, 채널 재사용과 기존 판정/풀 회귀를 확인했다. 협업·게임 정보 정적 검증과 공백 검사도 통과했다. 실제 청취와 전투 중 최종 믹싱은 확인이 필요하다.

### 2026-10-29 · App/Progression — 안내 팝업을 포커스 바로 위에 배치

- 메인 메뉴 바인딩의 Root가 크기 0인 묶음 Transform인데도 이 Rect를 화면 경계로 사용해 안내 카드가 아래로 떨어지고 회색 막도 화면을 덮지 못했다. App 안내 오버레이를 실제 root Canvas 기준으로 생성하고, 화면 변경 시 기존 오버레이를 즉시 비활성화한 뒤 제거한다. App 비활성화에서도 안내를 정리한다.
- 공용 `TutorialPopupLayout`으로 메인 메뉴·특성 안내를 강조 대상 바로 위에 붙인다. 상단 공간이 부족하면 대상 좌측 상단에 배치한다. 메인 안내의 단계 라벨 음수 폭을 수정하고 공용 한글 폰트와 명시적 줄바꿈을 사용한다.
- 격리 Unity 6000.3.13f1에서 컴파일과 Trait 입력/온보딩 PlayMode 3개가 통과했다. 최종 배치 검사는 1920×1080·1280×720·1280×960에서 메인 Trait·메인 Field·특성 시작점의 총 9개 화면을 다시 렌더링해 통과했다. 대상 위/좌측 상단 배치, 화면 경계, 대상과의 비겹침, 글자 잘림 없음, 회색 오버레이를 통한 대상 클릭 판정을 확인했다. 렌더 이미지를 직접 확인했으며 일반 hover·우클릭 입력 회귀도 통과했다.

### 2026-10-30 · App/Progression — 전체 Unity 통합 검증

- 격리 프로젝트에서 신규 온보딩 → 첫 전투 → 가넷 정산 → 생산량 강화 → 다음 전투, 기존 저장 호환, 보스별 스킬 노출, 몬스터 특수 행동, 유물 20종 UI/전투 스냅샷을 검증했다. 실제 작업 폴더 편집기에서 최신 코드 Play와 Trait 클릭도 확인했다.
- 기존 저장의 전투 진입에 새 튜토리얼 전체 구매를 강제하던 조건을 분리했다. 결과 화면의 강화 버튼은 실제 플레이에서 특성 화면 직행, 수동 테스트에서 로비로 이동한다. 결과 문구도 특성 강화로 맞췄다.
- 시작점의 중복 CORE 표기와 TMP 줄바꿈 경고를 정리하고, 화면 컨트롤러 중단/재개에 맞춰 BGM을 정리했다. 기존 버튼 클릭·몬스터 피격음은 유지했다.
- 오래된 데이터/마이그레이션/수동 스테이지 테스트를 갱신했다. 검증 수치·화면·범위·실행 환경은 [QA 기록](../qa/2026-10-30-playtest.md)을 참조한다.
- Main의 실제 보스전 흐름과 처치 유물 드롭/소유 저장은 미구현이다. 완료된 기능과 구분해 plans.md/checkList.md에 미결 항목만 유지했다.

### 2026-10-30 · Combat/App/Progression — 유물 처치 드롭과 영구 보유 저장

- 기획된 고정 확률 규칙을 `CombatRunController`에 연결했다. 일반 필드 일반 몬스터 처치에서 해당 종의 미보유 유물 확률 합으로 먼저 드롭 여부를 굴리고, 성공하면 각 유물의 고정 확률 비중으로 하나만 고른다. 런에서 이미 획득한 유물은 다음 처치 후보에서 빠지며 남은 유물의 기본 개별 확률은 올라가지 않는다. 난수열을 전투 치명타/젬 보너스 판정과 분리했다.
- 유물 ID를 불변 `RunResult.RelicAwards`에 복사한다. App은 기존 RunId 중복 정산 방지와 적격 런 정책을 유지하면서 화폐와 유물을 한 번의 Progression 저장 호출로 정산한다. 획득 상태는 다음 전투 스냅샷의 `owned`와 효과 계산에 반영한다.
- PlayerPrefs 진행도 저장을 version 6으로 올리고 소유 ID 목록을 추가했다. v5 이하의 첫 v6 저장 직전에 원문을 `.before-v6` 키에 보존하며, 기존 잔액·구매·보스 단계 저장은 유지한다. 테스트 도구의 개별 유물 획득/회수도 같은 소유 목록에 저장된다.
- 현재 성장 데이터는 22분류/103노드다. 89노드에 고정된 오래된 Editor/Python 계약 테스트와 현재 상태 문서 수치를 103으로 갱신했다. `validate_game_information.py`, `validate_bilingual_game_data.py`, `validate_collaboration.py`, `test_combat_information_v4.py`, `test_korean_game_data_reference.py`, `git diff --check`가 통과했다. Unity import·컴파일·실제 드롭/정산/재실행은 수행하지 않아 수동 회귀로 남긴다.

### 2026-10-30 · App/Tests — 장기 가속 벤치마크 자동 실행 차단

- 4배속 Main 샘플이 `[Explicit]` 없이 일반 PlayMode `Run All`에 포함될 수 있어, 두 장기 캠페인 측정 모두 명시 실행 전용으로 분리했다. 일반 런타임에는 시간 배속을 설정하지 않는다.
- 저장 version 6으로 올린 뒤 장기 테스트가 `.before-v6`를 보존/복원하지 않던 구간을 보완했다. 테스트 setup/teardown은 프로필, `.before-v5`, `.before-v6` 키를 모두 동일하게 복원한다.
- Unity Test Runner는 다시 실행하지 않았다. Unity에서 `Run All`이 장기 가속 사례를 제외하고 저장 키를 보존하는지 검수가 남아 있다.

### 2026-10-30 · Progression — 상위 젬스톤 교환 가능 조건 정리

- 재화 교환 버튼이 다음 등급 젬을 공급하는 몬스터가 해금된 경우에만 나타나거나 실행되던 조건을 제거했다. 보유 젬 100개로 정의된 바로 다음 등급 젬 1개를 만들 수 있으며, 젬 잔액이 생기면 해당 행이 표시된다. 교환만으로 몬스터나 연구의 해금 조건은 바뀌지 않는다.
- `plans.md`와 `checkList.md`에 신규 저장 온보딩의 메인 Trait 진입 단계, 잠긴 등급 젬 교환 규칙, 비전투 BGM과 기존 클릭 효과음 유지 결정을 반영했다. `contracts.md`의 스킬 해금/강화 상태를 현재 데이터에 맞춰 갱신했다.
- 게임 정보·한/영 데이터·협업 규칙 validator, 전투 계약 Python 테스트 8개, 한국어 데이터 Python 테스트 4개 및 `git diff --check`가 통과했다. Unity에서 방금 수정한 코드의 재컴파일과 전환/롱클릭 UI는 아직 확인되지 않았다.

### 2026-10-30 · 통합 — Unity Roslyn 격리 컴파일

- Unity Editor가 열려 있는 프로젝트의 Library/ScriptAssemblies는 작업 소스보다 오래된 것으로 확인했다. `dotnet`은 설치되어 있지 않아 Unity 6000.3.13f1에 포함된 Mono/Roslyn과 현 프로젝트의 Bee 응답 파일을 사용했다.
- Contracts → Data/Combat → Progression → App → Editor/테스트 순서로 현재 C# 소스를 `/private/tmp`의 별도 출력 경로에 컴파일했다. 런타임·Editor·EditMode/PlayMode 테스트 어셈블리 11개가 모두 통과했다. 저장된 Unity Bee 산출물은 덮어쓰지 않았다.
- 이 절차는 C# 의미 컴파일만 검증한다. AssetDatabase import, Unity 도메인 재로드, 테스트 실행, Play, 씬 시각/입력 및 청취 검증은 포함하지 않는다. 격리 출력물은 컴파일 확인 뒤 삭제했다.

### 2026-10-30 · ui-v7-progress — 현재 몬스터/게임 데이터 정적 검증

- `python3 tools/validate_game_information.py`와 `python3 tools/validate_bilingual_game_data.py`가 통과했다. 현재 10종 몬스터의 순서·프리팹 ID·Main 씬 아이콘·전투 본체 스프라이트 GUID, 화폐 도달성, 스킬/유물 계약과 한/영 데이터 참조를 확인했다.
- `python3 tools/test_combat_information_v4.py` 8개와 `python3 tools/test_korean_game_data_reference.py` 4개가 통과했고 `git diff --check`도 통과했다.
- 이 정적 검증은 Unity AssetDatabase 임포트, 씬에 실제 생성된 몬스터의 시각 확인이나 오디오 청취를 대체하지 않는다. 해당 회귀는 checkList.md에 남긴다.

### 2026-10-30 · ui-v7-progress — 펫 피해 연구의 실제 효과 보장

- PetSkillController 기본 피해 0.5는 정수 피해로 반올림되어 1이다. 기존 첫 피해 연구 +0.5를 구매해도 반올림 결과가 1로 유지되어 실제 전투 효과가 없는 것을 발견했다.
- 1단계와 2단계 펫 피해 연구를 각각 +1로 조정했다. 기본값 기준으로 실제 전투 피해가 1→2→3이 되며, `SkillRuntimeStatTests`에 기본 피해와 첫 피해 연구 결과를 비교하는 회귀 테스트를 추가했다.
- 보드 구매 경로와 몬스터 체력 감소는 Unity에서 아직 재검증하지 않았다.

### 2026-10-30 · ui-v7-progress — 펫 성장 수정 후 현재 소스 컴파일

- 이전 Unity Bee 참조 어셈블리는 현재 테스트 소스와 API가 달라 단독 테스트 컴파일이 실패했다. Bee 출력물은 수정하지 않고 Unity 6000.3.13f1 Roslyn에서 현재 소스 의존 모듈을 순서대로 별도 컴파일한 뒤 참조해 다시 확인했다.
- Contracts, Data, Combat, Progression, App, 두 Editor, EditMode 테스트 및 PlayMode 테스트 등 11개 어셈블리가 모두 통과했다. 새 펫 피해 회귀 테스트도 포함해 컴파일했다. `validate_game_information.py`, `validate_bilingual_game_data.py`, 펫 피해 1→2→3 정수 반올림 확인 및 `git diff --check`도 통과했다.
- Unity Test Runner/Play는 실행하지 않았다. `/private/tmp`에 만든 두 격리 컴파일 출력 디렉터리는 삭제했다.

### 2026-10-30 · ui-v7-progress — 스킬 효과음 채널 분리

- 몬스터 피격/처치음과 스킬 발동음이 공유하던 10개 오디오 음성 풀을 분리했다. 7종 스킬별 전용 AudioSource를 우선순위 16으로 예약하고, 몬스터 피격/처치음은 우선순위 128인 12개 별도 풀을 사용한다. 몬스터 사운드가 밀집해도 스킬 효과음 채널을 점유하지 않는다.
- 이 변경과 펫 피해 회귀 테스트를 포함한 현재 소스 11개 Unity Roslyn 어셈블리 컴파일 및 `git diff --check`가 통과했다. Unity Test Runner/Play와 실제 청취는 하지 않았다. 임시 컴파일 출력은 삭제했다.

### 2026-10-30 · feature-Boss — 최신 master 병합과 보스/성장 정산 통합

- `feature-Boss`의 보스 커밋 `687238b0`을 유지하고 master `62702598`을 병합했다. 9개 충돌 파일에서 보스 1~20단계·사망/젬 연출·재도전과 최신 온보딩·유물 드롭·성장 UI를 함께 보존했다. PlayMode 어셈블리는 Data와 Progression 참조를 모두 유지한다.
- 보스 보상·최고 단계·연구 해금 단계·정산 RunId·유물 소유를 version 6 저장에 함께 기록한다. 보스 1~5단계 승리 정산이 해당 연구를 열며 같은 단계 재도전이나 중복 결과로 다음 연구를 열지 않는다. 저장 실패는 단계·연구·지갑·유물 지급을 되돌리고 결과 행동에서 재시도한다. 보스 브랜치의 이전 저장에서 연구 단계를 복원하며 master의 기존 연구 단계·유물 소유도 유지한다.
- 결과 강화 버튼은 특성 연동 플레이에서 특성 화면으로, 수동 테스트에서는 로비로 이동한다. 미정산 보스 보상이 있으면 이동 전에 저장을 재시도한다. 명시적인 Editor Combat Balance 테스트는 새 프로필의 구매 조건을 우회하며 실제 플레이 조건은 유지한다.
- Unity에서 임포트한 Variant 루트의 실제 local file ID로 Monster04/06/07/08/10의 참조를 복구했다. GUID·외형·공급사 원본은 보존한다. 최신 일반 몬스터가 16/20단계 보스와 원본 외형을 공유하므로 기존 보스 외형을 유지하고 보스 전용 Variant 및 보스끼리의 구분을 검증한다.
- 새 스킬 범위 필드가 없는 기존 프리팹에서도 밸런스 캡처/저장이 런타임과 같은 기본 배율(1)과 벼락 반경(1.5)을 사용한다. 스킬 해금·고정 피해·재화 교환·결과 이동 테스트를 현재 계약에 맞췄다. 이름 Excel 비동기 임포트 테스트는 프레임 수 대신 실제 시간 제한으로 기다리고, 화염 보스 처치 테스트는 치명타를 끄고 검증한다.
- 별도 회사/제품명을 가진 격리 Unity 6000.3.13f1에서 AssetDatabase import·C# 컴파일 및 EditMode 237개를 검증했다(이름 Excel 19개 재실행 포함, 모두 통과). PlayMode 44개는 재검증 포함 41개 통과, 신규 온보딩 예산 문제 2개 실패, GPU 화면 배치 1개 생략이다. 보스 전체 단계·저장 실패/재시도·동일 단계 재도전·스킬·결과 UI·화염 VFX 포화·지갑 격리·잠긴 젬 교환을 확인했다. 실제 화면/마우스/청취 검수는 포함하지 않는다.
- master 자체의 시작 가넷은 125개인데 필수 안내 구매는 공격력 2/반경 2/베이비 드래곤 각 80개로 총 240개다. 경제 수치는 유지하며 `checkList.md` CHK-03에 진행 불가 원인을 기록했다. 실패한 두 PlayMode 사례는 이 예산 부족으로 안내를 완료하지 못한다.
- 협업/게임 정보/한·영 데이터 정적 검사, 전투 계약 Python 8개, 한국어 참고본 Python 4개와 공백·충돌 표식 검사를 통과했다. 사용자 프로젝트의 실제 PlayerPrefs는 변경하지 않았다.

### 2026-10-31 · feature-Boss — 최신 master 재병합

- `feature-Boss`의 `224a13d5`에 최신 master `e77bbcd2`를 병합했다. 테스트 3개 파일·확인 목록·한국어 상세 참고본의 충돌 5개를 정리했다. 테스트는 최신 연구 비용 조회와 젬 교환 입력 경로를 사용하며, 보스 분기의 정수 피해 포화 검사는 유지한다. 한국어 참고본의 SHA256은 병합된 영어 데이터에서 재계산했다.
- 최신 master의 온보딩 시작 재화·몬스터 설명/미리보기·유물 표현/드롭 검증을 반영했다. 보스 20종·정산/연구 해금 연결, 조정한 펫 프리팹 수치, 커서의 Unlit 머티리얼과 UI 정렬 설정을 보존했다.
- 실제 GPU PlayMode에서 새 몬스터 특성/보상 설명이 고정 66 높이를 넘는 회귀를 확인했다. 설명 영역을 120으로 늘리고, 강화 전후 미리보기와 툴팁 전체 높이를 같은 만큼 이동해 하단 비용/버튼과의 간격을 유지했다.
- 격리 Unity 6000.3.13f1에서 컴파일 및 EditMode 256개가 통과했다. 에디터 창 직접 조작이 필요한 1개는 배치 모드에서 제외됐다. PlayMode 전체 93개 중 92개가 통과하고 위 설명 넘침 1개가 실패했으며, 수정 후 관련 TraitTooltip PlayMode 18개가 모두 통과했다. 여기에는 1280×720에서 103개 연구 툴팁을 검사하는 회귀가 포함된다.
- 협업·게임 정보·한영 참고본 정적 검사, 한국어 참고본 Python 4개 및 전투 정보 Python 8개가 통과했다. 테스트 회사/제품명을 분리했고, 테스트에서 발생한 보스 에셋 재직렬화 및 임시 프로젝트 설정은 병합 결과에서 제외했다.
### 2026-10-31 · ui-v7-progress — 보스 2단계 헤드샷 성장 경로

- 사용자의 결정을 반영해 보스 2단계에서 벼락과 헤드샷을 함께 해금하도록 성장 설정을 확장했다. 헤드샷에도 독립 피해·범위 연구를 추가하고, 명시적 스킬 ID→아이콘 매핑을 적용해 뒤따르는 스킬 아이콘이 순서 변경으로 어긋나지 않게 했다.
- 기준 Master의 기존 유료 연구 97개는 모두 비용이 정확히 2배다. 새 헤드샷 해금/피해/범위 연구 3개는 각각 가넷 160, 토파즈 280, 토파즈 320으로 추가했다.
- 성장 데이터는 23분류/106노드, 유료 연구 100개로 검증한다. 데이터/협업/한영 참조 검증, 전투 계약 Python 테스트 8개, 한국어 데이터 Python 테스트 4개가 통과했다. Unity 6000.3.13f1이 변경된 런타임 및 테스트 스크립트를 컴파일했고 Bee 빌드 성공을 기록했다.
- 사용자가 실제 플레이 테스트를 직접 하므로 Unity Test Runner와 Play Mode는 실행하지 않았다. 보스 단계 노출, 아이콘, 실제 전투 피해·범위, 화면과 오디오는 Unity에서 직접 확인해야 한다.

### 2026-10-31 · 문서 동기화 — 현재 진행도·체크 기준 정리

- 성장 화면 에셋 문서의 노드 수와 보스 2단계 헤드샷 설명을 현재 23분류/106노드 데이터와 맞췄다. 전투 계약 문서의 성장 경로도 동일한 단계표로 동기화했다.
- 협업 README에서 유물이 제거됐다는 과거 설명과 v0.0.4 문서를 현재 구현처럼 가리키던 링크를 고쳤다. 현재 계약, Phase 계획, Unity에서 확인할 체크리스트, 유물 드롭 설계를 각 권위 문서로 지정했다.
- 체크리스트에 전체 초기화 직후 시작점 상태, 보스 단계별 연구 공개, 공격 간격의 개체별 타격 동작, 보드 이동 시 포인터 유지, 유물 카드/획득 오버레이 동작을 구체적인 검수 항목으로 정리했다.
- 정적 협업/게임 데이터/한영 참조 검증, 전투 데이터 테스트 8개, 한국어 데이터 테스트 4개 및 `git diff --check`가 통과했다. 사용자가 실제 Unity 플레이 테스트를 맡으므로 Play Mode는 실행하지 않았다.

### 2026-10-31 · 신규 저장 온보딩 재화 보정

- 첫 사용자 안내가 공격력 2단계, 공격 범위 2단계, 펫 배우기를 요구하지만 각 비용이 가넷 160개라 총 480개가 필요했다. 시작 데이터는 가넷 245개여서 연구 도중 구매가 막힐 수 있음을 확인했다.
- 신규 프로필의 게임 데이터·Trait 런타임 기본값·Main 씬 기본값을 가넷 480개로 맞췄다. 저장된 기존 프로필은 잔액을 유지한다. 정적 검증은 온보딩 유료 연구 세 개의 존재, 가넷 비용·총액 충족, 런타임 JSON과 Main 씬의 시작 잔액 일치를 확인하도록 강화했다. 한국어 데이터 참고 파일과 원본 체크섬도 동기화했다.
- `validate_game_information.py`, `validate_bilingual_game_data.py`, `build_korean_game_data_reference.py`, `validate_collaboration.py`와 `git diff --check`가 통과했다. Unity 화면·컴파일·실제 플레이 검수는 사용자가 하기로 했으므로 실행하지 않았다.

### 2026-11-02 · App — RetireButton 중도 종료 연결

- Main 씬의 기존 `RetireButton` OnClick을 `HuntManager.EndPrototypeRun()`에 직렬화해 연결했다. 사용자의 버튼 외형·배치 변경은 유지했다.
- 이번 변경은 씬의 버튼 연결만 포함한다. 중도 포기 전용 결과 문구, 보스 정산 규칙과 일반 보상 저장 실패 재시도 확장은 기획 상태로 유지한다.
- `validate_collaboration.py`가 통과했다. `git diff --check`는 기존 Main 씬 사용자 변경의 공백 두 곳(35809, 36323행)을 보고했다. 해당 공백은 수정하지 않았다. Unity 실행·Play Mode 검증은 하지 않았다.

### 2026-11-02 · App — 일반·보스 중도 포기 구현

- Main의 기존 `RetireButton`을 `HuntManager.retireButton`에 씬 참조로 미리 할당했다. 기존 OnClick `EndPrototypeRun()`을 유지하며 활성 전투에서만 버튼을 허용하고 종료 즉시 비활성화한다. 종료가 먼저 확정된 토벌·시간 만료는 후속 포기 입력으로 바뀌지 않는다.
- 일반 포기는 기존 `UserExit`/`Eligible` 경로로 누적 재화·유물을 정산하고 HUD에 흡수되기 전 보석까지 결과 연출에 포함한다. 보스 처치 전 포기는 기존 보상 0/진행도 유지 정책을 사용한다. 일반 밸런스 테스트도 포기 결과와 획득량 연출을 표시하되 저장하지 않는다.
- 결과창에 한국어·영어 포기 제목과 보스 동일 단계 재도전 문구를 추가했다. 패널 전체에 붙은 바로 보기 클릭 영역의 자식 TMP를 라벨로 취급해 결과 제목을 덮어쓰던 문제도 고쳤다.
- 저장 실패 보관을 보스 전용에서 일반·보스 공통 `_pendingRunSettlement`로 확장했다. 결과 행동·다음 전투·메뉴 복귀 전에 같은 재화·유물 지급을 재시도하고, 실패 중 결과를 유지하며 같은 세션에서 중복 정산하지 않는다. 영속 정산 journal은 추가하지 않았다.
- 영향 파일: `App/Runtime/HuntManager.cs`, `HuntManager.Boss.cs`, `HuntManager.Balance.cs`, `BattleResultPresentation.cs`, `App/Scenes/Main.unity`, `App/Tests/PlayMode/BossBattlePlayModeTests.cs`, `Data/Resources/GameData/ui-localization.json`, `docs/collaboration/contracts.md`. 사용자 씬 외형·배치 변경은 유지했다.
- 별도 회사/제품명으로 플레이어 저장을 분리한 임시 프로젝트에서 Unity 6000.3.13f1 컴파일과 PlayMode를 검증했다. 신규 중도 포기 5개와 기존 결과창 5개는 10/10 통과했다. 최종 보스·결과창 확장 회귀는 29개 중 25개 통과, 4개 실패다. 실패 4개는 변경 전 HEAD 코드에서도 재현했다: `monster.08` 외형 참조 누락 2개, 헤드샷이 성장으로 해금되지 않는다는 옛 테스트 기대값 2개. 이번 구현의 검증과 구분해 후속 확인 대상으로 남긴다.
- 협업·게임 정보·한영 참조 검증과 변경한 코드/JSON/문서의 `git diff --check`가 통과했다. Main 씬 기존 사용자 변경의 공백 경고는 유지했다. 원시 결과 XML과 로그는 `/private/tmp/cursor-hunter-retire-qa-results`에 보관하고 임시 프로젝트는 삭제했다.

### 2026-11-02 · Combat/App — 몬스터 팝업과 전투 시작 안내

- 몬스터 외형에 `VisualRoot/SpawnPopup` 계층과 `MonsterSpawnPresentation`을 추가했다. 생성 때 25% → 110% → 100%를 약 0.25초에 재생하며 기본 크기·좌우 방향·히트박스는 보존한다. 사망/종료 시 배율을 복원하고 부활에는 재생하지 않는다. 추가 생성에서도 같은 팝업을 사용하되 등장 무적이나 전투 정지는 추가하지 않는다.
- Main의 `playEntranceSequence`를 켜고 `battlePresentation`에 기존 결과 연출 컴포넌트를 씬 참조로 할당했다. 빈 필드 → 초기 몬스터 순차 등장 약 1초 → 기존 시간 종료 팝업과 같은 `전투 시작!` 안내 → 안내 퇴장 후 실제 전투 순서다. 초기 순서는 별도 연출 난수로 섞어 전투 난수와 좌표를 유지하고, 80마리도 같은 준비 시간 안에 등장한다.
- `RunCoordinator`는 입장 중 세션을 Starting으로 유지한다. Combat은 같은 RunId와 스킬 연결을 활성 상태로 보존하되 `IsEntering`을 일시정지 조건에 포함해 시계·피해·이동·스킬을 막는다. 안내 완료 후 `FinishEntrance()`에서 공격 경로를 초기화하고 전투를 연다. 준비·안내는 전투 제한시간을 소비하지 않으며 포기 버튼은 전투 시작 후 활성화한다.
- 시작 안내는 기존 팝업의 확대/유지/퇴장 시간(기본 총 약 0.85초)을 재사용하고 ko/en 문구를 추가했다. 클릭은 시작 안내를 생략하지 않는다. 실제 일시정지·포커스 상실은 준비/안내를 멈추고, 초기화·메뉴 이동·씬 해제는 예약 연출과 안내를 취소한다. 일반·보스·재도전·밸런스 테스트를 같은 경로에 연결했다.
- 신규 Main PlayMode 5개가 순차 생성/타이머 및 피해 차단/기존 시작 UI 재사용/80마리 준비/추가 생성/사망/중단과 재진입/7종 구매 스킬 보존/보스 30초를 검증한다. 기존 즉시 시작 기반 테스트는 입장 전용 검증과 분리해 설정을 명시했고 보스 외형 검사는 새 연출 계층 아래 실제 프리팹을 확인한다.
- 별도 회사/제품명으로 저장을 분리한 Unity 6000.3.13f1 임시 프로젝트에서 컴파일, 관련 EditMode 106/106, 입장·결과·포기 관련 PlayMode 15/15가 통과했다. 전체 PlayMode 최종 결과는 104개 중 82개 통과/22개 실패다. 변경 전 HEAD 전체 PlayMode는 99개 중 77개 통과/22개 실패였으며 최종 실패 이름 집합과 정확히 일치해 추가 실패가 없음을 확인했다. 기존 실패는 monster.08 외형 참조, 옛 성장/UI/스킬 기대값 등이며 이번 범위에서 수정하지 않았다.
- 시작 안내 PNG를 렌더링해 한국어·배치·필드 위 표시를 확인했다. 협업·게임 정보·한영 참고 검증, UI 키/씬 참조 확인과 `git diff --check`도 통과했다. 결과 XML·로그·화면은 `/private/tmp/cursor-hunter-entrance-qa-results`에 보관하고 임시 프로젝트는 삭제했다.

### 2026-11-02 · App — 시작 안내의 두 번 튀는 확대 수정

- `BattleResultPresentation.RenderTimeOut()`이 82% 크기로 대기하다 100%로 순간 변경해 두 번 튀는 듯 보이는 원인을 확인했다. 수정 전 Main PlayMode 프레임 기록의 크기는 실제로 0.82와 1.0 두 값뿐이었다. 기존 팝업 오브젝트·표시 시간을 유지하면서 82% → 100%의 연속적인 EaseOutCubic 확대로 바꿨다. 같은 함수를 사용하는 종료 안내에도 적용된다.
- 같은 RunId의 시작 안내가 진행 중 다시 호출되어도 `ShowStart()`가 크기·시계를 초기화하지 않도록 했다. 실제 호출 경로는 기존처럼 입장 코루틴 한 곳이다.
- 실제 프레임에서 확대가 단조롭게 진행되고 중간 크기를 거치는지, 중복 호출이 연출을 되감지 않는지 검증하는 회귀 테스트를 추가했다. 수정 전 해당 테스트가 중간 크기 0개로 실패하는 것을 재현했고, 수정 후 연속적인 중간 크기와 최종 100%를 확인했다.
- 별도 회사/제품명의 Unity 6000.3.13f1 임시 프로젝트에서 컴파일 및 입장/결과/포기 PlayMode 16/16이 통과했다. 협업 구조 검사와 `git diff --check`도 통과했다. XML·로그·수정 전후 프레임 기록은 `/private/tmp/cursor-hunter-popup-qa-results`에 보관하고 임시 프로젝트는 삭제했다.

### 2026-11-02 · Combat — 베이비 드래곤 시작 위치 무작위 배치

- `PetSkillController`가 일반·보스·재도전 런마다 전용 시드 난수로 시작 위치를 선택한다. 기본 범위는 카메라 화면 X 8~92%, Y 15~80%이며 Inspector의 Spawn Area에서 조정한다. 몬스터 생성·전투 난수에 영향을 주지 않고 씬 Z 좌표와 기존 펫·고리 인스턴스를 유지한다. 일시정지·재개 시에는 다시 배치하지 않으며 카메라가 없는 Sandbox는 최초 씬 위치를 사용한다.
- 기존 Main 펫 검증을 화면 내 배치·새 시드 재시작·커서 독립성 확인으로 갱신했고, Sandbox 이동·공격 검증은 무작위 시작점에서 목표를 배치하도록 맞췄다. `docs/pet-skill-design.md`의 고정 시작 위치 설명도 변경했다.
- 별도 회사/제품명의 Unity 6000.3.13f1 임시 프로젝트에서 컴파일 및 펫 PlayMode 8/8이 통과했다. 협업 구조 검사와 `git diff --check`도 통과했다. 수동 화면 검수는 하지 않았으며 XML·로그는 `/private/tmp/cursor-hunter-pet-spawn-qa/results`에 보관했다.

### 2026-11-04 · Data/App — 골렘 전투 외형 참조 복구

- `Monster08.asset`의 `visualPrefab`에 `Golem_Tree_Combat` Variant 루트의 로컬 파일 ID를 연결했다. 이전 참조는 Variant GUID와 원본 프리팹의 로컬 파일 ID를 조합해 골렘 해금 시 일반 전투 진입을 막았다.
- `GameDataDocumentTests`에서 일반 몬스터 10종의 외형 참조를 검사한다. `TraitTooltipPlayModeTests`의 회복 검증은 최대 체력 5인 그루터기가 살아 있도록 테스트 피해를 1로 조정했다.
- 격리된 Unity 6000.3.13f1에서 EditMode 1개와 외형 로드·10종 스폰·보스 20단계 이후 일반 전투 진입 PlayMode 3개가 통과했다. 추가로 실행한 스킬 일치 테스트는 헤드샷 해금에 대한 이전 기대값에서 실패했다. 협업 구조 검사와 `git diff --check`는 통과했다.

### 2026-11-04 · Combat — 갑옷병사 방어막 연출

- `FX_AirBall_B`를 감싼 `MonsterShieldEffect` Variant를 `MonsterRoot`에 연결했다. 방어막 발동 때 0.18초간 확대하고 만료 직전 0.16초간 축소한다. 첫 발동에만 이펙트를 만들고 이후 재사용한다. 전투 일시정지 중에는 파티클과 크기를 고정하고, 만료·사망·런 정리 시 숨긴다.
- 격리된 Unity 6000.3.13f1에서 고정 스냅샷 방어막 테스트와 Main 몬스터 특성 통합 테스트가 통과했다. Main 화면을 렌더링해 파란 방어막 표시와 갑옷병사 몸체의 겹침을 확인했다. 협업 구조 검사와 `git diff --check`가 통과했다.

### 2026-11-04 · Combat — 방어막 이펙트 공유 풀

- `CombatRunController`가 프리팹별 방어막 이펙트 풀을 소유한다. 빈 풀에서만 새로 생성하며 만료·사망·비활성화·런 정리 시 파티클을 비우고 반납한다. 같은 씬의 다른 개체와 다음 런에서 재사용하며, 프리팹별 유휴 인스턴스는 최대 80개를 보관한다.
- 격리된 Unity 6000.3.13f1의 PlayMode 2개에서 개체 간 재사용, 동시 발동, 활성 개체 파괴, 재도전 재사용과 Main 몬스터 특성 실행을 확인했다. 협업 구조 검사와 `git diff --check`가 통과했다.

### 2026-11-05 · App — 빈 몬스터 설정으로 밸런스 테스트 시작

- Main에는 기본 스테이지가 없고 초기 데이터의 몬스터 생성이 모두 꺼져 있어 새 밸런스 설정으로 일반 테스트를 시작할 수 없었다. `HuntManager.Balance.cs`는 새 설정에 씬 기본 몬스터인 그루터기(`monster.01`)를 선택한다. 모든 종이 꺼진 기존 설정으로 시작할 때도 그루터기에 해당 설정의 수치를 적용해 생성한다.
- 격리된 Unity 6000.3.13f1에서 밸런스·입장 PlayMode 14개가 통과했다. 협업 구조 검사와 `git diff --check`도 통과했다.

### 2026-11-07 · Combat — 아이소메트릭 초원 프리팹 시안

- `Combat/Prefabs/Maps/IsometricGrassland.prefab`을 독립된 외형 검토용 프리팹으로 추가했다. Main의 현재 `Map_6_Neolithic Age/field_a` 바닥색과 흰 꽃을 재사용하고, 같은 맵 패키지의 작은 돌과 얇은 흙 단면을 조합했다. 꽃 18개와 돌 13개는 충돌 없는 장식이며 나무·건물은 포함하지 않는다.
- 기존 바닥의 SpriteRenderer Simple 모드, 202 × 111 px / 100 PPU, Scale `(26, 27, 1)`로 계산한 경계는 52.52 × 29.97 유닛이다. 비율을 유지하고 현재 Main 카메라의 Orthographic Size 12, 기본 16:9 화면에서 전체 외곽이 보이도록 70%인 36.764 × 20.979 유닛으로 구성했다. 흙 단면은 0.6 유닛이다.
- 바닥용 두 Sprite 에셋은 원본 텍스처를 참조하고 투명 여백 1 px만 제외한다. 정적 Transform 조합과 URP 2D Unlit 재질을 사용해 별도 생성 스크립트나 조명 없이 표시된다. 루트 SortingGroup은 Default/-10, 모든 오브젝트는 Ignore Raycast이며 Collider·Rigidbody·Animator·런타임 스크립트가 없다.
- 사용자가 씬에 직접 배치해 채택 여부를 판단하도록 Main 씬, 원본 에셋, 스폰·이동 경계 및 전투 코드는 변경하지 않았다. 배치법과 크기 기준은 `Combat/Prefabs/Maps/README.md`에 기록했다. 마름모 이동 영역 연결은 최종 채택 후 별도 작업이다.
- 격리된 Unity 6000.3.13f1에서 현재 프로젝트의 URP 2D 렌더러·Linear 색공간으로 생성하고, Unity 재시작 후 프리팹 로드, 참조 누락 없음, 바닥 크기, 38개 SpriteRenderer 및 스크립트·Collider 부재를 확인했다. 같은 Main 카메라 설정의 1920 × 1080 렌더는 `screenshots/isometric-grassland-preview.png`에 보관했다. 실제 Main Play Mode는 실행하지 않았다.


### 2026-11-07 · Combat / App — Main 아이소메트릭 전투 적용

- Main에 사용자가 배치한 `IsometricGrassland` 인스턴스에 `BattlefieldArea`를 연결했다. 윗면 36.764 × 20.979 유닛, 실제 위치 `(-0.2981043, 0.018790722, 0)`를 기준으로 하며 루트 이동·회전·Scale이 경계에 반영된다. 꽃·작은 돌은 충돌 없는 장식으로 유지한다.
- 몬스터 생성, 일반 이동, 원운동, 순간이동, 재생 후 이동, 펫 생성·추적이 같은 마름모 경계를 사용한다. 발 위치와 몸체 폭의 여백을 기준으로 하고 몸체 그림은 세워 둔다. 아래쪽 개체가 앞에 표시되는 기존 Y 정렬을 유지한다.
- 맵 Inspector의 공간 배율: 일반 몬스터/보스 0.62, 나무형 골렘 0.50, 작은 벌 0.80, 커서/일반 스킬 0.65, 마력 구체 0.55, 펫 0.58, 이동 속도 0.70, 피해 숫자 0.85. 몬스터 시각 크기·판정 크기·판정 위치를 함께 변환한다. 기본값·구매 수치·밸런스 저장값은 변경하지 않고 런타임 소비 시 한 번만 적용한다.
- 커서는 맵 밖·UI 위에서 기본 포인터로 돌아가며 공격 경로를 초기화한다. 전투 컨트롤러에서도 맵 밖 공격을 거부해 재진입 때 지름길 타격이 발생하지 않는다. 화염 배기는 이미 줄어든 커서를 기준으로 복제하며 맵을 벗어나면 반환한다.
- 토네이도·구체는 실제 판정 크기의 여백을 두고 경사진 변에서 반사한다. 구체는 반사 구간별로 연속 충돌을 검사한다. 레이저는 생성 X와 폭에 맞는 맵 내부 세로 구간으로 판정과 표현 길이를 조정한다. 펫 탐지·공격 거리와 독립 타격 이펙트에도 공간 배율을 적용한다.
- Unity 6000.3.13f1의 격리된 전체 프로젝트 복사본과 별도 Company/ProductName으로 검증했다. 최종 전투 EditMode **70/70**, 전투 PlayMode **54/56** 통과. 새 경계 EditMode 7개와 Main 통합 PlayMode 3개는 모두 통과했다. Main 통합은 20·40·80마리의 25초 이동, 반복 밸런스 적용, 일곱 스킬·펫의 두 번 연속 실행, 보스 1~20단계를 포함한다. 별도 렌더 PlayMode 1개도 통과했다.
- 전투 PlayMode의 기존 실패 2개(`LiveSkillBalancePlayModeTests`의 구체 최종 배율 기대값, 토네이도 다음 타격 기대값)는 변경 전 HEAD 복사본에서도 동일하게 재현했다. 최초 전체 EditMode에서 발견한 기존 데이터 연구 개수 2개와 번역 2개의 실패도 변경 전 HEAD에서 동일하게 재현했다. 이번 작업에서 해당 데이터·번역·스킬 기본 밸런스는 바꾸지 않았다.
- 실제 Main의 1920 × 1080 검수 화면: [40마리와 스킬](screenshots/main-isometric-40.png), [80마리 배치](screenshots/main-isometric-80.png). 캡처는 임시 테스트 편성으로 생성했으며 실제 저장 프로필을 사용하지 않았다. 수치 조정법은 `Combat/Prefabs/Maps/README.md`에 기록했다. 협업 구조 검사와 `git diff --check`가 통과했다.


### 2026-11-07 · App / Combat — 평지 색상과 커서 표시 수정

- 사용자 검수에 따라 `IsometricGrassland/Ground_Color_Accents`를 비활성화했다. 두 개의 어두운 마름모 색상 패치를 숨겨 바닥을 균일하게 표시한다.
- 맵 밖·UI 위에서는 커서 GameObject를 끄지 않는다. 창 내부 커서 표시와 공격 가능 여부를 분리하고, 맵 밖·UI 위의 기존 공격 경로 초기화는 유지한다.
- Main 커서의 스킨·범위·숨쉬기 애니메이션을 추적하는 최상단 Overlay Canvas를 추가했다. HUD에 가려지지 않으며 Image는 raycastTarget=false로 버튼 입력을 통과시킨다. 원래 SpriteRenderer는 스킨·화염 배기의 데이터 원본으로 유지하고 화면 중복 렌더링만 막는다. 커서 해제·컴포넌트 비활성화 때 오버레이를 숨기고, 씬 종료 때 이벤트 구독을 해제한다.
- 격리된 Unity 6000.3.13f1에서 커서 스킨/맵 경계 EditMode 14개와 Main 통합/커서 표시 PlayMode 4개가 통과했다. 가상 마우스로 맵 밖, HUD 위, 맵 안의 커서 활성 상태·위치·크기·클릭 통과 설정·해제/재표시를 확인했다. 협업 구조 검사와 `git diff --check`도 통과했다.


### 2026-11-07 · Combat — 아이소메트릭 대각선 관통 레이저

- Main의 `BattlefieldArea`를 기준으로 두 대각선 축 중 하나와 몬스터를 골라 경로를 고정한다. 맵 이동·회전·미러·비균일 크기를 반영하고, 판정과 광륜의 폭까지 포함해 양 끝을 잔디 안으로 자른다. 살아 있는 적을 통과할 수 없으면 중심 경로를 사용한다.
- 레이저의 기본 피해 11, 쿨타임 5초, 연구·유물 강화 계산, 공통 피해/처치/보상 경로는 유지했다. Main 기본 판정 폭은 1.04 유닛(`1.6 × 0.65`)이며 크기 강화가 표현과 판정에 함께 반영된다. 기존 세로 빔의 7.5 유닛 판정을 그대로 회전하지 않고 대각선 표현의 폭에 맞췄다.
- 기존 전체 연출 1초 안에 예고 0.18초 → 발사 0.32초 → 잔광 0.5초를 넣었다. 예고·잔광은 피해가 없고 발사 동안 같은 적에게 최대 1회 공격한다. 얇은 예고선, 주황색 광륜, 흐르는 흰 중심광, 발사 양 끝과 피격 지점의 섬광을 게임 소유 셰이더/머티리얼로 렌더링한다. 발사음도 실제 발사 시작으로 이동했다.
- 전투 시계를 사용해 일시정지가 모든 단계·움직임을 정지한다. 풀 반환 시 경로 연출·섬광·타격 기록을 비우고, 라이브 밸런스 수정은 경로 방향과 페이즈 진행률·타격 기록을 보존한다. 긴 프레임이 발사 단계를 건너뛰어도 한 번 판정하며 런 종료/만료는 우선한다. 16개 섬광을 미리 만들고 재사용해 타격마다 오브젝트를 생성하지 않는다. 맵 참조가 없는 Sandbox의 기존 세로 빔과 공급사 원본은 유지했다.
- 격리된 Unity 6000.3.13f1에서 경계·스탯·라이브 밸런스 EditMode **23/23**, 대각선 페이즈/피해/5초 주기/재사용/일시정지/긴 프레임/만료/라이브 크기 수정·기존 세로 빔·Main 통합·실제 렌더 PlayMode **8/8** 통과. Shader/C# 컴파일 오류 없음. 협업 구조 검사와 `git diff --check` 통과. 별도 Company/ProductName으로 실제 저장 데이터를 사용하지 않았다.
- Main 실제 렌더: [예고선](screenshots/laser-telegraph.png) · [발사](screenshots/laser-fire.png) · [잔광](screenshots/laser-afterglow.png). 캡처는 33마리, 레이저만 활성화한 임시 테스트 편성이며 실제 씬의 편성/저장 데이터는 변경하지 않았다.


### 2026-11-07 · Combat / App — 청록색 하늘 배경과 움직이는 구름

- Main에 게임 소유 `IsometricSkyBackdrop.prefab`을 배치하고 Main Camera/CombatRunController를 연결했다. GUI Pro-SimpleCasual의 `Background_01.png`를 `Sky Tint (0.13, 0.28, 0.32, 1)`과 전용 Unlit 머티리얼로 어둡게 표시한다. 카메라의 빈 공간 대체색도 짙은 청록으로 맞췄다. 공급사 이미지·임포터와 맵/몬스터/HUD 색은 변경하지 않았다.
- 같은 GUI 팩의 `Image_Cloud_00/01.png`로 구름 4개를 추가했다. 화면 폭의 13~18% 크기, 불투명도 0.18, 초당 화면 폭의 0.18~0.32% 이동과 작은 상하 움직임을 사용한다. 완전히 화면 밖으로 나가면 반대편으로 순환하며 전투 일시정지/입장 대기 중에는 움직임이 멈춘다.
- 배경은 카메라 위치·확대·종횡비에 맞춰 비율을 유지하며 화면을 덮는다. 3% 여유를 두어 가장자리 틈을 방지한다. Default 정렬 순서 -1000~-987로 맵(-10) 뒤에 렌더링하므로 구름은 전투 영역과 몬스터를 가리지 않는다. 5개 SpriteRenderer만 사용하며 Collider/Canvas/입력 컴포넌트·새 이벤트 구독이 없다.
- 격리된 Unity 6000.3.13f1에서 Main 통합 3개와 별도 배경 렌더 검증 1개, 총 PlayMode **4/4** 통과. 40마리·전 스킬 화면, 실제 구름 이동/일시정지/재개, 4:3·16:9·21:9 카메라 채움, 카메라 이동·확대, 긴 시간 순환, 입력 비간섭 구성을 확인했다. C#/Shader 컴파일 오류 없음. 협업 구조 검사와 `git diff --check` 통과. 검증은 별도 Company/ProductName과 임시 편성을 사용했다.
- [실제 Main 적용 화면](screenshots/main-teal-sky-40.png). Inspector 조정 항목은 `Combat/Prefabs/Maps/README.md`의 하늘 배경 절에 기록했다.


### 2026-11-07 · App — 전투 화면에만 맵·하늘 배경 표시

- `UiScreenBinding`에 `additionalRoots`를 추가하고 Main의 Combat 바인딩에 `IsometricGrassland`와 `IsometricSkyBackdrop` 인스턴스를 연결했다. 기존 화면 전환 관리가 HUD와 월드 배경을 함께 켜고 끄며, 월드 오브젝트의 부모·위치·크기는 유지한다.
- Main 씬의 두 프리팹 인스턴스는 초기 비활성으로 저장했다. 일반/보스 전투가 성공적으로 시작해 Combat 화면에 들어갈 때 입장 연출부터 표시한다. 일시정지·결과창 뒤에서는 유지하고, 메인·특성·설정·필드/보스 선택 화면으로 이동하면 함께 비활성화한다. 원본 프리팹의 활성 기본값과 전투 경계 참조는 유지했다.
- 격리된 Unity 6000.3.13f1에서 기존 화면 전환 EditMode **2/2**, Main 통합 3개와 초기 표시/일반·보스 입장/일시정지/결과/메인 복귀/입장 취소 검증 1개 등 PlayMode **4/4** 통과. 비활성 맵을 참조한 스폰 준비와 재입장도 정상이다. 협업 구조 검사와 `git diff --check` 통과.
### 2026-11-12 · UI — Dark 프리팹 사용 정책

- 앞으로 게임 UI는 `GUI Pro-SimpleCasual/Prefabs/Prefabs_DemoScene_Panels/Dark`의 에셋을 기본으로 활용한다. 연구 툴팁은 `Tooltip.prefab`을 기준으로 한다. 공급사 원본 대신 게임 소유 Variant 또는 래퍼로 적용하며, 이 정책 기록은 기존 UI 구현을 변경하지 않는다.

### 2026-11-12 · Progression — 초급 연구 테스트 맵

- 별도 시작 노드 없이 초급 공격력·범위·간격·치명타 확률·치명타 피해·보스 피해의 개별 SO 6개와 독립 테스트 씬을 만들었다. 선은 장식이며 여섯 노드는 독립적으로 시작한다. Dark Tooltip 프리팹 인스턴스와 팩의 UI 스프라이트를 활용한다.
- 노드·선·툴팁 내용은 씬 Hierarchy에 배치해 수정 가능하다. Play의 구매·245 가넷은 임시 상태로 실제 저장과 전투에 연결하지 않는다. 적용 값은 1차 기획 기준이며 기본 스탯 미리보기는 현재 Main 기준 고정값이다.
- Unity 6000.3.13f1 격리 복제 프로젝트에서 컴파일·씬 생성과 노드 6개/SO 참조, 반경 수치, 구매·재화 부족 검증을 통과했다. 협업 구조 검사와 `git diff --check`를 통과했다. Game 뷰의 수동 시각 검증과 실제 전투·저장 연동은 수행하지 않았다.

### 2026-11-12 · Progression — 아이콘형 노드와 후행 해금 테스트

- 초급 연구 테스트 씬의 노드를 아이콘만 보이도록 변경하고, 미강화 파랑·강화 중 초록·최대 강화 노랑을 적용했다. 각 시작 노드에 같은 SO를 재사용하는 후행 테스트 노드 하나를 연결했다. 시작 노드 1랭크를 구매하면 후행 노드와 선이 표시된다. 씬의 노드별 선행 배열·필요 개수는 Inspector에서 편집한다.
- 테스트 가넷을 10,000으로 조정해 여러 랭크를 시험할 수 있다. 같은 스탯의 배치별 효과는 툴팁 미리보기에서 합산한다. 테스트 상태는 여전히 메모리에만 존재한다.
- Unity 6000.3.13f1 격리 복제 프로젝트에서 컴파일·씬 저장, 시작 6개와 후행 6개 참조, 선행 잠금·좌클릭 구매 경로·상태별 색·최대·재화 부족 및 합산 미리보기를 검증했다. Game 뷰 수동 확인은 별도다.

### 2026-11-12 · Progression — 중앙 시작과 호버 툴팁

- 테스트 씬에서 중앙 공격력 노드만 먼저 표시하고, 첫 구매 후 다섯 초급 연구 및 공격력 후행 노드를 공개한다. 나머지 초급 연구마다 1랭크 구매 시 각자의 후행 노드가 열린다. IconPack/2D Minimal-IconPack/Icons/256의 아이콘을 SO와 툴팁에 사용한다.
- 노드 호버 동안에만 툴팁을 보이며 입력을 가로채지 않는다. 성공 시 노드가 짧게 팝업되고 새 노드가 확대 등장한다. 효과음은 추가하지 않았다. 테스트 상태와 전투·저장의 분리는 유지한다.
- Unity 6000.3.13f1 격리 복제본 PlayMode 1/1 통과: 최초 중앙 노드만 표시, 호버 표시·이탈 숨김, 구매 후 공개, 툴팁 갱신, 애니메이션 및 크기 복귀 확인. 포인터 이벤트는 테스트에서 직접 호출했으며 실제 Game 뷰 레이아웃·마우스 수동 검증은 별도다.

### 2026-11-13 · Progression — 연구 노드 호버 확대

- 연구 테스트 노드에 DOTween 호버 확대·이탈 복귀를 추가하고 기존 구매·등장 스케일 연출과 충돌하지 않도록 한 노드의 트윈을 교체한다. 구매 후 포인터가 머물면 확대를 유지하며 이탈·비활성화 시 씬에서 지정한 원래 크기로 복원한다. 툴팁과 테스트 구매 동작은 유지한다.
- Unity 6000.3.13f1 격리 복제본 PlayMode 1/1 통과: 호버 확대, 구매 중 상태 유지, 마우스 이탈·빠른 진입/이탈 및 비활성화 복원 확인. 포인터 이벤트는 테스트에서 직접 호출했으며 실제 Game 뷰 수동 확인은 별도다.

### 2026-11-13 · Progression — 최대 연구 반짝임

- 테스트 씬 각 노드에 GUI Pro-SimpleCasual의 `Image_Effect_Sparkle.png`를 사용하는 편집 가능한 UI 별 세 개를 배치했다. 최대 랭크에서만 DOTween으로 순차 확대·페이드하며, 랭크가 낮아지거나 노드가 비활성화되면 애니메이션을 정리한다. 호버 입력을 막지 않는다.
- Unity 6000.3.13f1 격리 복제본 PlayMode 2/2 통과: 최대 전 비표시, 최대 랭크 표시·알파 변화, 호버 및 비활성화·재활성화와 랭크 감소 확인. 실제 Game 뷰 수동 시각 확인은 별도다.

### 2026-11-13 · Progression — 연구 툴팁 압축 시안과 효과 설명

- Dark 툴팁 패널과 기존 IconPack 아이콘을 사용한 [압축 시안](mockups/research-tooltip-compact-draft.png)을 작성했다. 연구 가능 상태는 설명·현재/다음 수치·비용·랭크, 최대 상태는 설명과 최종값을 중앙에 표시한다. 게임 화면 레이아웃은 아직 수정하지 않았다.
- `ResearchDefinition.effectDescriptionKo`를 추가하고 초급 연구 SO 6개와 씬 생성기의 기본 설명을 채웠다. 격리된 Unity 6000.3.13f1에서 컴파일과 6개 SO의 설명·랭크 읽기를 확인했다. 기존 `.DS_Store` 메타 누락으로 협업 전체 검사는 실패한다.

### 2026-11-13 · Progression — 초급 연구 압축 툴팁 적용

- 승인된 시안을 테스트 씬의 Dark 툴팁에 반영했다. 제목 아래 효과 영역에 각 SO의 설명과 현재→다음 수치를 표시하고 비용과 랭크를 가까이 배치한다. 최대 강화 시 최종 수치와 완료 문구를 중앙에 표시하고 다음 수치·화살표·비용 아이콘은 숨긴다. 상태가 바뀌면 기본 배치로 복귀한다.
- Unity 6000.3.13f1 격리 복제본 PlayMode 2/2 통과: SO 설명, 일반/최대 배치 전환, 구매 후 갱신, 툴팁 호버, 노드 확대·최대 반짝임과 비활성화 확인. 실제 Game 뷰 수동 시각 확인은 별도다.

### 2026-11-13 · Progression — 연구 툴팁 숫자와 둥근 모서리

- 연구 툴팁의 배율·시간 수치에서 언어별 단어를 빼고 숫자로 표시한다. 확률은 `%` 기호를 유지한다. SO의 효과 설명과 계산 방식은 유지했다.
- 상단 프레임을 바깥 패널에서 안쪽으로 배치하고, 상단과 효과 영역에 네 모서리가 둥근 GUI Pro-SimpleCasual Dark `BasicFrame_Rectangle02_s_Navy`를 사용했다. 공급사 원본은 수정하지 않았다.
- Unity 6000.3.13f1 격리 복제본 PlayMode 3/3 통과: 1 → 1.06 → 1.12, 공격 간격과 확률 표기, 프리팹 오버라이드와 둥근 스프라이트 참조, 기존 툴팁·강화·반짝임을 확인했다. 실제 Game 뷰 수동 시각 확인은 별도다.

### 2026-11-13 · Progression — 연구 툴팁 실제 렌더 검증

- 사용자가 상단 돌출과 효과 영역의 각진 하단을 제보했다. 워크스페이스에 저장된 씬은 기존 수정의 둥근 Dark 스프라이트 및 프리팹 오버라이드를 포함하고 있었고, 격리된 Unity Metal 렌더에서 상단 돌출 없이 효과 영역의 네 모서리가 둥글게 표시됨을 확인했다. 열린 Unity 씬이 수정 전 상태일 가능성이 있으므로 재열기가 필요할 수 있다.
- 스프라이트 참조 검사뿐 아니라 UI를 RenderTexture에 그려 효과 영역 네 모서리의 픽셀을 검사하는 PlayMode 테스트를 추가했다. Unity 6000.3.13f1 Metal PlayMode 4/4 통과. [실제 Unity 렌더](screenshots/research-tooltip-rounded-2026-11-13.png). 이 검증은 격리 복제본에서 수행했다.

### 2026-11-13 · Progression — 연구 툴팁 상단 프레임 제거

- 공용 연구 툴팁의 제목 뒤 상단 `Image`만 비활성화하고 제목 텍스트와 효과 영역의 둥근 프레임은 유지했다. 씬과 재생성 도구에 함께 반영했다.
- Unity 6000.3.13f1 Metal PlayMode 4/4 통과. 격리 복제본의 [실제 렌더](screenshots/research-tooltip-no-header-2026-11-13.png)에서 제목 배경이 사라지고 효과 영역은 유지된 것을 확인했다.

### 2026-11-13 · Progression — 연구 툴팁 흔들림

- 연구 툴팁을 열거나 다른 노드로 전환할 때, 강화 성공으로 내용을 다시 표시할 때 DOTween으로 짧은 좌우 회전 흔들림을 적용했다. 툴팁을 닫거나 화면이 비활성화되면 트윈을 중단하고 씬에 설정된 원래 각도로 복원한다. 구매 실패에는 강화 성공 연출을 재생하지 않는다.
- Unity 6000.3.13f1 Metal PlayMode 5/5 통과: 툴팁 등장과 강화 시 회전, 강화 내용 갱신, 중간 이탈 시 각도 복원 및 기존 노드·둥근 프레임 렌더 검사 확인.

### 2026-11-13 · Progression — 연구 맵 이동 및 확대

- 테스트 씬의 연구 보드를 왼쪽 버튼 드래그로 이동하고 휠로 커서 위치를 중심으로 확대·축소한다. 배율 0.6~1.8배와 지도 일부가 화면에 남는 이동 제한을 적용했으며 Inspector에서 조정할 수 있다. 드래그 시 툴팁을 닫고 구매를 막으며, 휠 이동 시 열린 툴팁 위치를 갱신한다.
- Unity 6000.3.13f1 Metal PlayMode 7/7 통과. 실제 Input System 마우스 이벤트로 노드 위 드래그·휠·일반 클릭을 검증했고, 좌표 중심 유지·배율 및 이동 범위와 기존 툴팁·렌더 테스트도 확인했다. Main과 실제 진행 저장은 연결하지 않았다.

### 2026-11-13 · App / Progression — Main에 연구 프로토타입 배치

- Main의 `UICanvas/ResearchPrototype_Canvas`에 연구 테스트 씬의 노드·연결선·툴팁 및 연출·이동 기능을 편집 가능한 씬 오브젝트로 복사했다. 중첩 Canvas, CanvasScaler, GraphicRaycaster를 제거해 Main의 Canvas와 유일한 EventSystem을 공유한다.
- 프로토타입은 기본 비활성 상태다. 현재 테스트 랭크·재화가 메모리에만 있으므로 기존 연구 화면의 수명주기, 저장·전투 연결과 결합하지 않았다. 기존 Main 오브젝트는 Canvas 자식 참조 외 변경하지 않았다.
- 별도 Company/ProductName의 격리 복제본 Unity 6000.3.13f1 Metal PlayMode 8/8 통과: Main 배치 및 기존 화면 활성, 실제 마우스 호버·구매·드래그·휠, 테스트 씬의 기존 동작과 렌더 검증을 확인했다. 실제 사용자 데이터로 테스트하지 않았다.

### 2026-11-13 · App / Progression — 연구 프로토타입 성 배경

- Main의 `UICanvas/ResearchPrototype_Canvas/TraitBackdropArtwork`에 GUI Pro-SimpleCasual `Background_00.png`를 연결했다. 기존 연구 화면과 같은 색조 `(0.46, 0.53, 0.65)`의 화면 채움 이미지이며 노드 뒤에 표시하고 Raycast를 받지 않는다. 공급사 원본과 기존 Main 오브젝트는 수정하지 않았다.
- Unity 6000.3.13f1 Metal 격리 복제본 PlayMode 8/8 통과: 스프라이트 참조·전체 화면 앵커·표시 순서·비 Raycast, Main의 실제 마우스 클릭·드래그·휠 및 기존 연구 테스트를 확인했다. 별도 Company/ProductName을 사용했다.

### 2026-11-13 · Progression — 연구 노드 프레임과 구매 가능 표시

- Main과 연구 테스트 씬의 각 노드에 GUI Pro-SimpleCasual `ItemFrame01_White4` 테두리와 IconPack `UI_Symbol_Plus_02_Green`을 편집 가능한 자식 오브젝트로 추가했다. 기존 노드의 상태 색, 최대 반짝임과 호버·드래그 입력을 유지한다.
- `+`는 노드가 해금되고 최대 미만이며 실제 테스트 가넷으로 다음 랭크 구매가 가능할 때 표시한다. 구매 후 전체 노드의 표식을 즉시 갱신하고, 잠금·재화 부족·최대에서는 숨긴다. Main의 기존 프로토타입 활성 설정을 유지했다.
- 격리된 Unity 6000.3.13f1 Metal PlayMode 9/9 통과: Main 및 테스트 씬 연결, 소진·보유·최대 상태의 표식과 클릭·드래그·툴팁을 확인했다. 별도 RenderTexture 캡처로 프레임·표식 배치를 시각 확인했다.

### 2026-11-13 · Progression — 연구 노드 테두리 두께 조정

- Main과 테스트 씬의 노드 테두리를 GUI Pro-SimpleCasual `ItemFrame01_White2`로 바꾸었다. 이전 White4 스프라이트의 중심 단면 11px보다 얇은 4px 테두리다. 기존 노드 상태색·+ 표식·입력은 유지한다.
- Unity 6000.3.13f1 Metal 격리 복제본 PlayMode 9/9 통과. 씬 기존 오브젝트 중 노드 테두리 Image 참조 12개씩만 변경됨을 확인했다.

### 2026-11-13 · Progression — 공통 연구 노드 프리팹

- Main과 테스트 씬의 연구 노드 24개를 게임 소유 `Progression/Prefabs/ResearchNode.prefab`의 인스턴스로 변환했다. 노드별 위치·이름·SO·선행 조건·연결선과 기존 Main 활성 상태를 보존하고, 테두리 등 공통 외형은 프리팹을 상속한다. 새 노드는 연구 정의의 아이콘을 Play에서 사용한다.
- 씬 재생성 도구도 같은 프리팹을 인스턴스화하도록 변경했다. Unity 6000.3.13f1 격리 복제본 EditMode 2/2 통과: 두 씬의 프리팹 연결, 각 데이터·선행 참조 및 공통 테두리 상속 확인. Metal PlayMode 9/9 통과: Main 입력, 구매·해금·드래그, 툴팁과 이펙트 확인.

### 2026-11-13 · Progression — 0랭크 효과와 퍼센트 표시

- 연구 프로토타입 툴팁을 선택한 배치의 누적 효과 기준으로 바꿔 0랭크는 효과 0으로 표시한다. 다른 배치에서 같은 스탯을 구매해도 이 노드의 효과에 포함하지 않는다. 보스 피해 1랭크 SO 값을 배율 델타 0.01로 변경해 `0.00% → 1.00%`로 표시한다. 나머지 랭크 값은 변경하지 않았다.
- UI 퍼센트는 소수 둘째 자리까지 표시하는 정책을 기록하고 새 연구 툴팁의 보스 피해·치명타 확률에 적용했다. 기존 레거시 UI 전체는 소급 변경하지 않았다.
- Unity 6000.3.13f1 Metal 격리 복제본 PlayMode 9/9 통과: 0랭크·첫 구매·다른 배치의 0랭크, 백분율 두 자리, 툴팁·입력·노드 이펙트 검증. 새 연구는 여전히 테스트용이며 전투 스탯에 연결되지 않았다.

### 2026-11-13 · 새 연구 맵 젬스톤 연결

Main의 ResearchPrototype_Canvas에 기존 젬스톤 패널의 색상·아이콘·노출 규칙을 적용한 씬 오브젝트를 배치했다. 같은 TraitScreenController의 지갑을 읽으며, 새 연구 구매의 가넷 차감과 placementId별 랭크는 기존 진행도 저장 데이터(version 11)에 함께 저장한다. 레거시 구매 기록은 별도로 유지하고 새 랭크는 이전 저장에서 0으로 시작한다. 저장에 실패하면 해당 구매의 메모리상 랭크와 가넷을 되돌린다. 독립 ResearchPrototype 씬은 테스트 가넷을 계속 사용한다. 새 연구의 전투 효과 연결은 이번 변경에 포함하지 않았다.

### 2026-11-13 · 사용자 제작 재화 레이아웃 연결

Main 연구 화면의 CurrenctLayout/CurrencyList를 Progression 소유 CurrencyList.prefab으로 만들고 여섯 젬스톤 프리팹 인스턴스에 기존 아이콘과 실제 지갑 잔액을 연결했다. 가넷부터 기존 해금·보유량 규칙에 따라 행을 노출하며, 이전 임시 GemstonePanel은 비활성화해 보관했다. 연구 구매 가넷 차감과 다른 경로의 잔액 변동을 표시한다.

### 2026-11-13 · 공통 UI 글자 외곽선

공통 나눔고딕 동적 SDF 폰트에 어두운 외곽선을 적용하고, 씬의 별도 지정 폰트에는 원본 에셋을 바꾸지 않는 공유 머티리얼을 적용했다. 보스 체력 HUD도 같은 두께로 맞췄으며 피해 숫자의 전용 폰트와 머티리얼은 보존했다. 폰트 다운로드는 사용하지 않았다.

### 2026-11-13 · 공통 UI 글자 두께 보강

나눔고딕 Regular의 합성 굵기 대신 Google Fonts의 NanumGothic ExtraBold를 공통 폰트로 연결했다. 별도 음영 및 외곽선은 유지하고, 연구와 전투 HUD의 런타임 텍스트도 공통 폰트를 우선 사용한다. TTF와 함께 해당 SIL OFL 라이선스를 Fonts 폴더에 보관한다.

### 2026-11-13 · 연구 툴팁 가변 너비와 강화 표시

연구 툴팁은 비용이나 효과 수치가 길어지면 아이콘·화살표와 간격을 유지하도록 가로로 확장하며, 최대 화면 너비에 도달한 경우에만 글자를 줄여 영역 안에 맞춘다. 효과 영역과 구분선도 함께 넓어진다. 구매 가능한 노드의 + 표시는 1랭크 이상이면서 추가 구매가 가능할 때만 보인다. 0랭크 노드는 + 없이도 기존처럼 구매할 수 있다.

### 2026-11-13 · 연구 비용 우측 정렬

툴팁의 젬스톤 아이콘과 비용 숫자를 고정 간격의 한 묶음으로 배치하고 툴팁 오른쪽 여백에 맞췄다. 비용 또는 효과 수치로 툴팁 너비가 바뀌어도 우측 정렬을 유지한다.

### 2026-11-13 · TMP 일괄 폰트 변경 제거

플레이 시작 시 전체 TMP를 찾아 폰트·스타일·외곽선을 바꾸던 AppTextBootstrap과 연구·결과 화면의 자식 TMP 일괄 스타일 변경을 제거했다. LocalizedTmpLabel은 번역할 때 지정 폰트를 바꾸지 않는다. 기존 자동 전체 탐색에 의존한 씬 텍스트는 더 이상 자동 번역 바인딩되지 않으며, 번역이 필요한 텍스트에는 LocalizedTmpLabel을 명시하거나 화면에서 직접 바인딩해야 한다. 화면이 런타임에 새로 생성하는 텍스트 및 보스 HUD의 명시적 스타일 설정은 유지한다.

### 2026-11-13 · TopMenu 연구·유물·특성 연결

Main의 사용자가 배치한 TopMenu 세 버튼을 연구 프로토타입, 기존 유물 보관소, 기존 특성 카드 화면에 연결했다. 시작은 연구이며 선택한 버튼에는 Dark Btn_MenuButton_Rectangle00_s, 나머지에는 _n 스프라이트를 사용한다. 기존 내부 카테고리 탭은 새 TopMenu를 사용하는 동안 숨기며, 다른 앱 화면으로 이동하면 메뉴와 연구 맵도 숨긴다. 다시 돌아오면 선택 화면과 연구 랭크·재화 상태를 유지한다.

### 2026-11-13 · 상단 메뉴 버튼 공통 프리팹

Main의 사용자가 조정한 Button_Research를 기준으로 App/Prefabs/TopMenuButton.prefab을 만들고 같은 메뉴의 유물·특성·네 번째 버튼을 인스턴스로 교체했다. 버튼과 아이콘의 크기·위치·비율은 프리팹에서 상속하고, 각 아이콘·문구·선택 스프라이트와 연구·유물·특성 전환 연결은 유지한다.

### 2026-11-13 · 한국어 UI 글꼴 변경

첨부 레퍼런스와 비슷한 굵은 한글 서체로 Black Han Sans(검은고딕)를 선택하고 SIL OFL 원문을 함께 보관했다. 게임 소유 KoreanDisplayFont TMP 에셋에는 어두운 외곽선과 나눔고딕 ExtraBold 대체 글꼴을 설정했다. 새 연구 툴팁, TopMenuButton, CurrencyList에는 에셋을 직접 지정하고 공통 런타임 폰트 설정도 변경했다. 전체 TMP를 탐색해 덮어쓰는 코드는 추가하지 않았다. 개별 지정된 다른 화면 폰트는 각 씬·프리팹 설정을 유지한다.

### 2026-11-13 · 한글 UI 가독성 개선

검은고딕 대신 Noto Sans KR Bold를 기본 한글 서체로 사용하며 어두운 외곽선은 유지한다. 연구 툴팁과 메뉴·재화 프리팹에 KoreanNotoBold TMP 에셋을 명시적으로 지정하고 기존 전체 TMP 일괄 변경은 도입하지 않는다. Noto 폰트 원본과 SIL OFL 원문을 함께 보관했다.

### 2026-11-13 · 상단·하단 메뉴 한국어 및 전투 연결

Main의 TopMenu와 ButtomMenu 버튼을 한국어로 설정하고 연구·유물·특성·스테이지 화면, 사냥·보스 전투에 연결했다. Main의 새 연구 프로필은 레거시 구매 기록을 생성하지 않고 기본 몬스터를 포함한 전투 스냅샷으로 사냥을 시작한다. 다른 씬의 기존 전투 선행 조건은 유지한다. 두 메뉴는 전투 등 다른 앱 화면에서 숨긴다.

### 2026-11-13 · 연구 노드 SO 구조 및 전투 연결

기존 6개 연구 SO를 `presentation`(제목·설명·아이콘·표시 단위)과 `gameplay`(효과 대상·랭크별 누적 가산 효과·젬스톤 ID/비용)로 나누고 기존 SO GUID와 맵 배치 ID를 유지했다. Main의 새 연구는 저장된 배치별 랭크로 6종 커서 스탯을 전투 스냅샷에 반영한다. 같은 SO를 사용하는 배치의 효과는 합산하고, 레거시 연구 효과는 제외하되 구매 ID와 지출 기록은 보관한다. 보유 특성 카드의 공격 보너스도 정보와 실제 전투에 한 번 적용한다. 구매 시 SO의 비용·재화·선행 조건을 재검증하고 저장 실패 시 지갑과 랭크를 복구한다. 맵의 중복 배치 ID·누락/순환 선행 관계는 거부한다. 후속 맵 에디터 및 배치 ID 변경 마이그레이션은 아직 구현하지 않았다.

### 2026-11-13 · 특성 화면 루트 씬 배치

Main의 TraitPanel_Root 아래에 TraitScreen_Runtime RectTransform을 배치하고 TraitScreenController의 참조로 연결했다. 루트는 런타임에 생성하지 않으며, 기존 데이터 기반 하위 UI는 계속 초기화 시 생성한다. 협업 검증은 기존 Assets/CursorHunter/Progression/.DS_Store의 누락된 meta 때문에 실패했으며 Unity 실행 검증은 수행하지 않았다.

### 2026-11-13 · 특성 화면 배경 씬 배치 진행

TraitScreen_Runtime의 배경 Image와 CanvasGroup, TraitBackdropArtwork를 Main 씬에 배치했다. 배경색과 풍경 이미지의 크기·색·스프라이트는 씬에서 편집하며 컨트롤러가 실행 시 덮어쓰지 않는다. 나머지 배경 레이어와 화면별 UI는 여전히 런타임 생성·재생성되어 전체 전환은 미완료다. 협업 검증은 기존 Progression/.DS_Store의 누락 meta 때문에 실패했고 Unity Play Mode는 검증하지 않았다.

### 2026-11-13 · 특성 배경 레이어 씬 배치

색 보정 레이어와 비네트를 Main의 TraitScreen_Runtime 아래에 배치하고 비네트 텍스처를 Progression 소유 스프라이트로 저장했다. 두 레이어의 배치와 색은 씬에서 편집한다. 유물·특성 카드·스테이지와 기타 UI의 런타임 재생성은 아직 남아 있다. 씬 ID 및 에셋 헤더 정적 검사는 통과했으며 협업 검증은 기존 Progression/.DS_Store의 누락 meta 때문에 실패했다. Unity Play Mode 검증은 수행하지 않았다.

### 2026-11-13 · 유물 표시 데이터와 보유 상태 API

유물 이름과 아이콘은 RelicCollectionCatalog SO를 기준으로 조회하며 Main에 남은 동일 표시 데이터보다 우선한다. 효과 설명은 활성 전투 정보의 effectId와 effectValue/effectValue2에서 생성하므로 SO의 옛 설명 문자열은 표시 기준으로 사용하지 않는다. 새 UI는 TraitScreenController.RelicCatalog.Entries의 ID를 기준으로 TryGetRelicView를 호출해 Presentation, Description, IsOwned, IsNew를 읽고, 확인 시 MarkRelicSeen을 호출한다. 저장 성공 시 RelicStateChanged 이벤트를 발행하며 New 저장 실패 시 상태를 복구한다. 20개 데이터의 설명 매핑과 보유/New 저장 경로의 Unity 테스트를 추가했다. dotnet 프로젝트 컴파일은 통과했으나 Unity 테스트는 미실행. 협업 검증은 기존 Progression/.DS_Store meta 누락으로 실패했고 게임 데이터 검증은 기존 한국어 참고본 불일치 및 유물 effectId 스키마 불일치로 실패했다.

### 2026-11-13 · 연구 노드 표시 개선

연결선 너비를 7에서 10으로 늘리고, 미완료 노드는 파란색·최대 레벨은 노란색으로 표시한다. + 표시는 첫 구매를 포함해 선행 조건과 현재 젬 잔액을 확인하는 구매 가능 판정에 따라 표시하며 잔액 변경 시 갱신한다. Progression Editor와 App PlayModeTests의 dotnet 빌드는 성공했다. 협업 검증은 기존 Progression/.DS_Store의 meta 누락으로 실패했으며 Unity Play Mode와 화면 확인은 미실행이다.

### 2026-11-13 · 연구 연결선 씬 배치 및 구매 연출

Main과 ResearchPrototype 씬의 연결선 너비를 10으로 저장하고 런타임 너비 변경을 제거했다. 구매 성공 시 노드를 축소한 뒤 확대하고 원래 크기 또는 호버 크기로 복귀하며, 최대 레벨의 테두리는 금갈색으로 표시한다. App PlayModeTests dotnet 빌드와 diff 검사는 통과했다. 협업 검증은 기존 Progression/.DS_Store의 meta 누락으로 실패했으며 Unity Play Mode와 화면 확인은 미실행이다.

### 2026-11-15 · UI — ResearchPrototype_Canvas 스타일 기준 확정

`ResearchPrototype_Canvas`를 최신 게임 UI 시각 기준으로 지정했다. 기존 Main 연구·유물·특성 카드 화면의 스타일은 레거시로 분류하며 새 UI 스타일 판단에 사용하지 않는다. 공급사 에셋 매핑은 재료 참고로 남기고 최종 스타일은 ResearchPrototype 기준을 따른다.

### 2026-11-16 · 신규 특성 카드 SO와 텍스트 원본

신규 특성 카드 네 종류를 별도 SO로 추가하고 표시 키·아이콘·순서와 종류별 게임 효과 수치를 분리했다. 아이콘은 지정된 2D Minimal IconPack의 512 Sprite를 참조한다. `TraitCardText.xlsx`의 한국어·영어 제목과 설명을 Unity 현지화 테이블로 가져오고, 설명의 자리표시자는 SO 게임 수치로 치환한다. 엑셀 가져오기와 빌드 전 검증은 각 SO의 키·수치·언어별 자리표시자를 확인한다. 레거시 특성 코드와 씬은 수정하지 않았으며 신규 UI, 카드 선택·저장과 실제 전투 효과 실행은 아직 연결하지 않았다. 보물상자 보상과 보상 5배의 범위, 커서 범위 계산 기준과 경험치 반올림은 미정이다.

별도 프로젝트 사본의 Unity 6000.3.13f1 EditMode에서 네 SO의 수치·아이콘, 엑셀 문구·자리표시자와 한국어/영어 테이블 가져오기 테스트 3개가 통과했다. 협업 정적 검증은 기존 `.DS_Store` 파일 3개의 meta 누락으로 실패했다. Unity Play Mode와 화면 검증은 실행하지 않았다.

### 2026-11-16 · TraitCard_Canvas 배경

Main의 `UICanvas` 아래에 `TraitCard_Canvas`를 추가하고 `Artifact_Canvas`와 같은 `ProgressionUiBackdrop` 프리팹을 전체 화면에 배치했다. 상단 특성 메뉴에서 새 배경을 표시하고 레거시 특성 UI는 숨긴다. 새 캔버스 참조가 없는 다른 설정에서는 기존 레거시 경로를 유지한다. 카드·포인트·선택 UI는 추가하지 않았다.

Unity 6000.3.13f1의 별도 프로젝트 사본에서 특성 배경과 메뉴 전환 Play Mode 테스트 1개 및 기존 메뉴·전투 진입 회귀 테스트 2개가 통과했다. 헤드리스 테스트 환경에서 기존 스테이지 버튼 중심의 레이캐스트가 `TraitPanel_Root`에 걸리는 상태가 있어, 기존 상태와 비교하여 새 배경이 입력을 가로채지 않음을 확인했다. 협업 검증은 기존 `.DS_Store` 파일 3개의 meta 누락으로 실패했다.

### 2026-11-16 · 특성 카드 설계서

사용자가 배치한 카드 3장과 보유 아이콘 영역, `TraitIcon` 프리팹, 잠금 이미지, 기존 한국어 글꼴을 기준으로 신규 [특성 카드 시스템 설계서](trait-card-design.md)를 작성했다. 레거시 보존, 엑셀 텍스트·SO 수치 분리와 네 카드의 효과를 정리하고, 첫 공개 비용·남은 후보 처리·전투 보상 범위 등 미결 사항을 분리했다. 구현 파일과 씬은 변경하지 않았다.

### 2026-11-16 · 특성 카드 공개 규칙과 연출안

첫 카드 공개 비용을 1포인트, 이후 비용을 `특성 레벨 + 1`로 확정했다. 미획득 카드가 2종 또는 1종이면 남은 카드만 중복 없이 공개하며, 마지막 카드도 사용자가 직접 선택한다. 카드가 0종이면 공개를 막고 포인트를 차감하지 않는 완료 처리로 설계했다. 현재 4종을 모두 획득하는 공개 비용의 합계는 10포인트다.

설계서에 동시에 반짝이며 잠금을 해제하는 공개 연출과 선택 아이콘을 보유 목록으로 이동시키는 연출을 제안하고, 카드 뒤집기 방식과 비교했다. 구체적인 연출과 시간은 아직 미확정이다. 설계 문서만 수정했으며 게임 코드와 씬 변경, Unity 실행 검증은 하지 않았다.

### 2026-11-16 · 특성 카드 공개·획득 연출 확정

후보 카드를 동시에 반짝이며 공개하고, 선택한 카드의 아이콘이 왼쪽 보유 목록의 `TraitIcon` 위치로 이동하는 연출을 [특성 카드 설계서](trait-card-design.md)에 확정했다. 카드를 누르면 획득과 특성 레벨 증가가 즉시 처리되며 아이콘 이동은 후속 시각 연출이다. 연출 시간·반짝임의 구체적인 모습·이동 속도·효과음은 추후 정한다. 문서만 수정했으며 Unity 실행 검증은 하지 않았다.

### 2026-11-16 · 신규 특성 카드 공개·선택·저장 구현

`TraitCardProgress`와 `TraitScreenController.TraitCards`를 추가해 공개 비용(특성 레벨 + 1), 최대 3종 무중복 후보, 카드 클릭 즉시 획득, 획득 카드의 풀 제외, 후보 2종·1종·0종 처리와 저장 실패 복구를 구현했다. Main의 `TraitCardCanvas`와 게임 소유 `List` 프리팹을 연결해 잠금 가림·동시 반짝임·아이콘의 왼쪽 보유 목록 이동을 제공한다. 기존 카드 배치는 유지하며 `TraitIcon` 내부 배경/아이콘만 100×100 셀에 맞췄다. 엑셀 기반 제목·설명과 기존 한국어 글꼴을 사용한다.

저장 version 12에 새 카드 진행도와 최초 전환 여부를 별도로 추가했다. 기존 유저 레벨·경험치를 유지하고 기존 레벨 상승분에 해당하는 새 포인트를 한 번 지급한다. 이후 실제 레벨 상승마다 1포인트를 지급한다. 레거시 보유 카드와 잔액은 보존하며 Main에서는 레거시 특성 효과·추가 적립을 사용하지 않는다. 일반 런에도 저장 영수증 검사를 적용해 보상·경험치·포인트의 중복 정산을 방지한다. 공개/선택 도중 화면을 벗어나도 저장된 상태로 복원한다.

사용자 요청에 따라 신규 카드의 실제 전투 효과는 연결하지 않았다. 포인트·특성 레벨·공개 버튼도 배치하지 않았으며 `TraitCardCanvas`의 `Reveal Button`, `Points Text`, `Level Text`, `Reveal Cost Text`, 선택 항목 `Status Text` 연결 필드만 준비했다. 공개 0.65초·획득 0.55초는 Inspector에서 조절한다. 연결 방법과 현재 범위는 [설계서](trait-card-design.md)에 반영했다.

Unity 6000.3.13f1 별도 복사본에서 Edit Mode 15개와 저장소에 추가/갱신한 Play Mode 및 기존 메뉴·전투 진입 테스트 5개가 통과했다. 추가 캡처용 Play Mode 검증 1개도 통과했으며 잠금·공개·아이콘 이동·보유 목록 화면을 직접 확인했다. 실제 포인터 레이캐스트, 다중 레벨업, 반복 입력, 연출 중 이동, 시간 배율 0, 재실행 후 공개 대기 복원, v11 전환, 레거시 데이터 보존과 일반 런 재정산을 검사했다. 테스트는 별도 회사/제품명을 사용해 원본 플레이어 저장과 분리했다. 협업 정적 검증은 기존 `.DS_Store` 파일 3개의 meta 누락으로 실패했으며 새 코드·문서 공백 검사와 씬의 기존 오브젝트 보존 확인은 통과했다.

### 2026-11-16 · 특성 카드 조작 UI와 전투 경험치 바 연결

사용자가 Main 씬에 배치한 `TraitLevel_Text`, `TraitCard_OpenButton`, `TraitPointView`를 `TraitCardCanvas`에 연결했다. 특성 레벨·포인트 잔액·공개 비용을 갱신하고 포인트 부족, 공개/획득 연출, 선택 대기, 전체 획득 상태에 따라 공개 버튼 문구와 활성 여부를 변경한다. 버튼에는 기존 한국어 폰트를 연결하고 레벨·버튼 텍스트가 포인터 입력을 가로채지 않도록 했다. 사용자의 위치·크기·아이콘은 보존했다.

`InGameObjects`에 App의 `PlayerExperiencePresenter`를 추가해 `ExpSlider`와 사용자가 만든 레벨·경험치 TMP에 연결했다. `PrototypeRunHud`가 전투 수명주기를 전달하고 `CombatRunController.RewardResolved`에서 실제 처치 보상이 확정될 때 경험치 바를 즉시 갱신한다. 저장 경험치와 해당 전투의 누적 경험치를 합쳐 표시하며, 레벨을 넘으면 다음 구간으로 전환한다. 상한 25에서는 `MAX`와 가득 찬 바를 표시한다. 재표시·반복 호출·정산 직후 중복 누적을 막고 폐기 전투는 저장 경험치로 복구한다. 영구 경험치·특성 포인트는 기존 전투 종료 정산에서 한 번 저장하며 실제 카드 전투 효과는 계속 보류한다.

Unity 6000.3.13f1 별도 회사/제품명의 프로젝트 복사본에서 Play Mode 테스트 6개와 캡처용 실제 Main 전투 검증 1개가 통과했다. 일반 타격에는 경험치가 오르지 않고 처치 때 즉시 갱신되는지, 다중 레벨업, 비활성 HUD 재진입, 중복 정산, 폐기 전투, Int64 최대치와 레벨 상한을 검사했다. 공개 버튼·카드의 실제 레이캐스트와 재로드 복원도 통과했다. 잠금·공개·획득 후 화면과 실제 Main 몬스터 처치 직후 `201 / 390`·유저 레벨 3 표시를 캡처해 확인했다. 검증 결과는 `/private/tmp/trait-hud-connection/final-play-results.xml`에 남겼다. 협업 정적 검증은 기존 `.DS_Store` 3개의 meta 누락만 보고했다. 기존 씬 오브젝트 삭제나 사용자 레이아웃 이동은 없다.


### 2026-11-16 · 특성 카드 호버·섬광·글자 가독성 개선

카드 호버는 0.14초에 1.06배 확대하는 연출로 바꾸고, 기존 `RevealGlow`·`RevealSparkle` 네 개와 색/회전 기반 반짝임 코드를 제거했다. `DownLoadAssets/Eric VFX Studio/Game VFX - Card Effects Collection`의 `FX_CardFlash_B`를 공개와 선택 순간에 한 번씩 사용한다. 공개할 때는 남은 후보 모두가 동시에 빛나며, 선택한 카드는 섬광 뒤 약 0.10초부터 아이콘이 왼쪽 보유 목록으로 이동한다. 기존 즉시 저장과 중복 입력 방지는 유지한다.

기존 Overlay 캔버스를 유지하기 위해 원본 파티클을 `TraitCardRevealBaker`로 24프레임 아틀라스에 렌더링하고 `List/CardFlash`의 RawImage·가산 합성 머티리얼로 재생한다. 원본 공급사 에셋은 수정하지 않았다. 재생 시 추가 카메라나 파티클 오브젝트는 없으며 화면을 벗어나면 확대와 섬광을 정리한다. 베이크 재실행 메뉴와 원본 경로는 특성 카드 설계서에 기록했다.

`TraitLevel_Text`와 공개 버튼은 현재 ResearchPrototype의 `NanumSquareRound-Bold SDF`와 기본 머티리얼로 변경했다. 카드 제목은 흰색, 설명은 `#E3ECF8`·기본 34로 개선하고 높이 190·좌우 여백 26을 확보했다. 한국어 단어 중간이 잘리지 않도록 해당 설명에만 nobr 표시를 적용하며 엑셀 원문과 전역 TMP 설정은 그대로다. 네 카드 설명은 모두 34 크기에서 3~4줄로 표시된다.

Unity 6000.3.13f1 복제 프로젝트에서 저장소 Play Mode 회귀 테스트 3개와 실제 Main 화면 캡처 검증 1개가 모두 통과했다. 공개 중 후보 동시 섬광, 호버 확대/복귀와 섬광 비재생, 선택 섬광·아이콘 이동, 화면 이동 중 연출 정리, 재실행 후 공개 상태 복원을 확인했다. 네 설명의 영역 넘침도 없었다. 공개 전·섬광·호버·선택·아이콘 비행 화면을 직접 확인했으며 결과는 `/private/tmp/trait-card-polish/final-play-results.xml`이다. 협업 정적 검사에는 기존 `.DS_Store` 메타 누락 3건만 남아 있다. Main에서는 두 텍스트 컴포넌트만 바뀌었고 사용자 카드 위치·크기·다른 UI 연결은 보존했다.

### 2026-11-16 · 특성 카드·유저 레벨 초기화 함수

UI 버튼에 연결할 매개변수 없는 `HuntManager.ResetTraitCardProgress()`를 추가했다. 신규 보유 카드·특성 레벨·특성 포인트와 유저 경험치를 0으로 함께 저장해 유저 레벨 1부터 다시 시작한다. 전체 카드 풀에서 잠긴 후보를 최대 3장 준비하고 공개 비용을 1로 되돌린다. `TraitCardProgressReset` 이벤트로 공개·획득 연출을 정리하고 카드 UI와 경험치 표시를 갱신한다. 저장 실패 시 이전 상태를 유지하며, 연구·재화·유물·보스 진행도·레거시 카드·정산 영수증은 보존한다. 사용자가 UI에 버튼을 배치할 예정이므로 전투 중단 동작과 씬/버튼 변경은 추가하지 않았다.

별도 회사/제품명의 Unity 6000.3.13f1 프로젝트 사본에서 Edit Mode 8개와 Play Mode 5개가 통과했다. 전 카드 획득 후 초기화, 공개/아이콘 이동 중 초기화, 저장 실패 복구, 반복 호출, 다음 레벨업 포인트, 이전 보상 재정산 방지, 재로드 시 초기화 유지와 경험치 바를 검사했다. 결과는 `/private/tmp/trait-card-reset/edit-results.xml`, `/private/tmp/trait-card-reset/final-play-results.xml`이다. 변경 코드·문서 공백 검사는 통과했으며 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다. 사용자의 실제 저장 데이터에 초기화 함수를 실행하지 않았다.

### 2026-11-16 · 테이블 기반 테스트 치트

Main의 `UICanvas`에 `CheatMenuController`를 연결하고 사용자가 배치한 `Cheat_Canvas`를 기본 비활성으로 설정했다. 실행 중 `=`로 창을 열고 닫으며 텍스트 입력 중에는 열리지 않는다. 기존 버튼 4개를 재사용하고 부족한 수만 생성한다. 이름·식별자·동작·지급량·활성 여부는 `App/Resources/CheatTable.asset`에서 관리한다. 버튼 영역은 기존 `Group`의 Grid Layout 설정을 사용하며 항목이 많을 때 스크롤한다. [사용 및 테이블 편집 방법](cheat-testing.md)을 추가했다.

특성 카드·유저 경험치 초기화, 현재 연구 맵 초기화, 유물 초기화, 모든 젬스톤 6종 및 특성 포인트에 999,999씩 추가, 해당 재화 0 설정을 연결했다. 기존 정산 대기 보상은 먼저 저장하며 각 변경은 저장 실패 시 되돌린다. 버튼 실행 결과와 변경된 유물·연구·특성 UI를 갱신한다. 전투 중단은 하지 않으며 테스트 치트는 현재 빌드에서도 사용할 수 있다.

별도 회사/제품명의 Unity 6000.3.13f1 프로젝트 사본에서 Play Mode 테스트 11개(화면 캡처용 1개 포함)가 통과했다. 실제 `=` 입력, 버튼 레이캐스트, 다섯 동작, 저장 실패 복구, 반복 지급, Int64 상한, 테이블 순서·비활성·추가 항목, 스크롤 및 재실행을 검증하고 화면을 직접 확인했다. 오래된 전체 연구 맵 테스트는 무료 구매 전제와 현재 툴팁 표시 방식에 맞게 테스트 전용 설정을 갱신했다. 추가로 실행한 기존 `ResearchWalletPlayModeTests` 중 2개는 이전 연구 배치 ID 또는 레거시 특성 효과를 Main에 적용한다고 기대해 실패했다. 이 치트 작업은 해당 기존 기대값이나 플레이 규칙을 변경하지 않았다. 결과는 `/private/tmp/cursor-cheats/complete-play.xml`, 실패 세부 내용은 `/private/tmp/cursor-cheats/final-play.xml`에 있다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다. 실제 사용자 저장은 테스트 중 변경하지 않았다.

### 2026-11-16 · 치트 버튼과 문구의 씬 배치

치트 창을 열 때 UI 오브젝트와 버튼 텍스트를 생성하던 코드를 제거했다. Main의 `Cheat_Canvas/CheatViewport/Group`에 버튼 5개를 미리 배치하고 각 버튼의 한국어 TMP 문구를 씬에 저장했다. 제목·안내·성공·실패 문구와 스크롤 영역도 씬에 배치했다. `CheatMenuController`는 테이블 행과 씬 버튼을 ID로 연결하고 실행 결과에 따라 이미 배치된 상태 표시만 전환한다. 치트 테이블은 ID·동작·수치·활성 여부를 관리하며 버튼 문구와 위치는 씬에서 편집한다. 새 치트는 테이블 행과 씬 버튼을 각각 추가해 연결한다.

별도 Unity 6000.3.13f1 프로젝트 사본에서 Edit Mode 9개, Play Mode 8개(화면 확인 1개 포함)가 통과했다. 플레이 전 씬에 버튼과 문구가 존재하고 창을 열어도 오브젝트가 생성되거나 텍스트가 바뀌지 않는지, 기존 다섯 치트와 저장 실패 복구, 테이블 연결과 스크롤을 확인했다. 화면을 직접 확인했으며 결과는 `/private/tmp/cheat-scene-authored/edit.xml`, `/private/tmp/cheat-scene-authored/play.xml`이다. 씬의 치트 하위와 컨트롤러 외 기존 블록은 변경하지 않았고 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-16 · 유저 레벨 치트와 협업 추가 절차

`CheatTable`에 `increase_user_level`을 등록하고 Main 씬에 `유저 레벨 1 올리기` 버튼과 한국어 최대 레벨 안내를 미리 배치했다. 현재 누적 경험치를 다음 레벨 경계까지 채우고 기존 경험치 저장 경로로 특성 포인트 1개를 지급한다. 최대 레벨 25에서는 진행도를 변경하지 않는다. 저장 실패 시 경험치와 포인트를 복구하며, 전투 경험치 미리보기도 새 저장 경험치를 기준으로 갱신해 정산 시 중복되지 않도록 했다.

협업자가 적용할 [새 치트 추가 절차](cheat-testing.md#새-치트-추가-절차)를 문서와 App 작업 지침에 추가했다. 동작·테이블 행·씬 버튼 및 한국어 문구·ID 연결을 함께 작성하고, Unity의 `Tools > Cursor Hunter > Cheats > Validate Main Cheat Menu`에서 ID 중복/누락과 씬 연결·문구를 검사한다. 사용자 텍스트와 UI는 런타임에 만들지 않는다.

별도 Unity 6000.3.13f1 프로젝트 사본에서 Edit Mode 10개와 기존 회귀를 포함한 Play Mode 11개가 통과했다. 추가로 치트 Play Mode 5개를 다시 실행해 부분 경험치, 연속 레벨업, 레벨 24→25, 최대 레벨, 포인트 지급, 저장 실패, 재실행과 전투 경험치 정산을 확인했다. 결과는 `/private/tmp/cheat-level-up/final-edit-results.xml`, `/private/tmp/cheat-level-up/play-results.xml`, `/private/tmp/cheat-level-up/final-play-results.xml`이다. 치트 화면을 직접 확인했고 사용자의 실제 프로필은 변경하지 않았다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-16 · 보유 특성 아이콘 툴팁

게임 소유 `TraitIcon` 프리팹에 호버 전달 컴포넌트를 추가하고, Main 특성 화면에 유물 툴팁에서 복사한 패널을 미리 배치했다. 보유 아이콘에 포인터가 올라가면 해당 특성의 이름과 엑셀 기반 현지화 설명을 표시하며, 효과 수치는 카드 SO에서 치환한다. 기존 한국어 글꼴과 유물 툴팁의 흔들림을 사용한다. 툴팁은 화면 경계 안에 표시하고 입력을 가로채지 않으며 포인터 이탈·화면 전환·진행도 초기화 시 닫는다. 아이콘이 획득 연출로 이동하는 동안에는 입력을 막고 도착 시 복원한다. 실제 특성 카드 전투 효과 실행은 기존처럼 보류한다.

별도 회사/제품명의 Unity 6000.3.13f1 사본에서 Play Mode 9개(화면 캡처용 1개 포함)가 통과했다. 네 카드의 한영 문구와 SO 수치, 실제 마우스 진입·이탈, 화면 경계, 입력 투과, 획득 연출·초기화 정리와 기존 카드 공개·저장 흐름을 확인했다. 네 화면을 직접 살펴봤으며 결과는 `/private/tmp/trait-owned-tooltip/complete-play.xml`이다. 사용자 실제 저장은 변경하지 않았다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 특성 카드 공개 비용 아이콘과 가능 여부 색상

Main의 `TraitCard_OpenButton`에 비용 제목·숫자·포인트 책 아이콘을 미리 배치했다. `포인트` 텍스트 대신 사용자가 지정한 `Item_Book_01_Purple.png`를 표시한다. `TraitCardCanvas`는 공개 가능 시 제목과 숫자를 연두색, 포인트 부족 시 다홍색으로 갱신하며 아이콘 색은 유지한다. 비용 영역은 공개/획득 중, 카드 선택 대기 및 전체 획득 시 숨기고 기존 상태 안내를 표시한다. 버튼과 새 이미지·텍스트의 입력 처리를 유지한다.

별도 회사/제품명의 Unity 6000.3.13f1 사본에서 관련 Play Mode 테스트 10개(화면 캡처용 1개 포함)가 통과했다. 포인트 부족·정확한 비용 보유·공개 및 카드 획득 후 다음 비용과 색상, 선택 대기·완료 상태, 입력과 기존 초기화·저장·툴팁 흐름을 확인했다. 부족·충분·선택 대기 화면을 직접 확인했으며 결과는 `/private/tmp/trait-reveal-cost-icon/play-results.xml`이다. 사용자 실제 저장은 변경하지 않았다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 잠긴 특성 카드 호버

`TraitCardSlot`의 호버 조건을 선택 가능 여부와 분리해 잠긴 후보에도 기존 1.06배 확대·복귀를 적용했다. 잠긴 카드 클릭은 계속 무시하고 카드 내용은 가린다. 카드가 없는 슬롯과 공개·획득 연출 중인 슬롯은 확대하지 않는다.

별도 회사/제품명의 Unity 6000.3.13f1 사본에서 관련 Play Mode 테스트 10개가 통과했다. 실제 마우스 이동으로 잠긴 후보 세 장의 확대·복귀, 클릭 차단, 공개 연출 중 확대 정지와 기존 공개·선택·저장·초기화·툴팁 흐름을 확인했다. 결과는 `/private/tmp/trait-hover-check/play-results.xml`이다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 보물상자 생성 확률과 한영 문구

`TraitCardTreasureChestEffect`에 `chancePercent`를 추가해 보물상자 SO에서 0~100%를 설정하도록 했다. 초기값 100%는 이전의 확정 생성 기획을 유지하기 위한 값이며 사용자가 변경할 수 있다. 엑셀 설명의 `{chance}`와 `{count}`는 보물상자 SO를 참조하고 각 언어에서 둘 다 검증한다. 사용자 한국어 문구와 엑셀 서식은 보존하면서 현재 한국어에 맞춰 네 영어 제목과 보물상자 영어 설명을 수정했다. Unity 현지화 테이블도 엑셀 원본과 일치하도록 갱신했다. 실제 전투 효과는 계속 보류한다.

별도 회사/제품명의 Unity 6000.3.13f1 사본에서 Edit Mode 테스트 11개와 Play Mode 테스트 10개가 통과했다. 확률 0·100 및 범위 밖 값 검증, SO 값의 한영 카드·툴팁 표시, 엑셀 가져오기와 기존 카드 공개·선택·저장 흐름을 확인했다. UI 테스트는 고정된 카드 이름 대신 현지화 테이블의 현재 값을 사용한다. 결과는 `/private/tmp/trait-chest-chance/edit-results.xml`, `/private/tmp/trait-chest-chance/final-play-results.xml`이다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 보유 특성 아이콘 세로 배치

Main의 특성 `IconLayout`을 6행 고정 세로 방향으로 바꿨다. 획득 순서대로 첫 열을 위에서 아래로 채운 다음 오른쪽 열로 이동하며, 기존 셀 크기·간격을 유지해 3열에 18개를 배치한다.

별도 회사/제품명의 Unity 6000.3.13f1 사본에서 Play Mode 테스트 8개(18개 배치·화면 캡처 검증 1개 포함)가 통과했다. 실제 보유 카드 4개의 순서와, 테스트용 아이콘 18개의 좌표·화면 범위·선택 카드와의 간격을 확인했다. 보유 툴팁과 기존 카드 흐름도 검증했다. 결과는 `/private/tmp/trait-owned-grid/play-results.xml`이다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 보유 특성 아이콘 호버 확대

`TraitIcon`의 `TraitCardOwnedIcon`에 DOTween 확대·복귀를 추가했다. 포인터가 올라가면 0.14초에 1.08배로 확대하며 같은 시간에 원래 크기로 돌아간다. 기존 보유 툴팁은 유지하고, 획득 아이콘이 비행 중일 때는 확대하지 않는다. 화면 종료·초기화 시 트윈을 정리하고 원래 크기를 복원한다. 확대 비율과 시간은 프리팹에서 조절할 수 있다.

별도 회사/제품명의 Unity 6000.3.13f1 사본에서 Play Mode 테스트 10개(화면 캡처 검증 1개 포함)가 통과했다. 실제 마우스 진입·이탈, 일시정지 시간 배율, 툴팁, 화면 전환·초기화, 획득 연출 중 입력 차단과 18칸 배치를 검증했다. 확대와 툴팁 화면을 직접 확인했으며 결과는 `/private/tmp/trait-owned-hover/play-results.xml`이다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 특성 카드 전투 효과

획득 카드 SO를 App에서 전투 시작 시 불변 스냅샷으로 복사하고, Combat의 독립 모듈에서 정산 젬스톤 배율·보물상자 생성·커서 반경·일반 몬스터 경험치 효과를 실행한다. 보상 배율은 정산 가능한 종료에 한 번 판정해 저장 재시도 시 유지한다. 경험치는 필드 배율과 정확한 백분율을 적용하고 소수점을 누적한다. 커서 효과는 전투 시간 기준이며 일시정지와 입장 연출 중에는 흐르지 않는다. 플레이어 진행도를 사용하는 밸런스 테스트에도 효과를 적용하되 보상은 저장하지 않는다.

보물상자는 다른 몬스터와 같은 `MonsterDefinition` SO와 공용 몬스터 루트로 생성한다. 기본 체력 10, 가넷 100, 경험치 0이며 생성 확률·개수는 카드 SO에서 설정한다. 상자는 한 번만 등장하고 몬스터 처치 수와 보스 클리어로 집계하지 않는다. SO에서 지정한 추가 재화와 경험치도 지급하며 전투 HUD에서 표시한다. 보상 이벤트 순번은 상자 보상을 포함해 중복 없이 증가한다. 기본 상자의 스프라이트를 실제 일반 전투에서 직접 확인했다.

별도 회사/제품명의 Unity 6000.3.13f1 프로젝트 사본에서 Edit Mode 73개와 Play Mode 24개가 통과했다. 일반·보스 전투, SO 수치의 전투별 고정, 보물상자 보상과 전투 HUD, 확률 0·100%, 커서 일시정지·복귀, 경험치 정밀도, 저장 중복 방지와 오버플로 폐기를 확인했다. 결과는 `/private/tmp/trait-combat-effects/edit-verified.xml`, `/private/tmp/trait-combat-effects/play-verified.xml`이다. 추가로 확인한 기존 테스트 4개는 이번 변경 전 코드에서도 같은 실패가 재현됐다. 젬스톤 목록 프리뷰 1건, 기존 스테이지 스냅샷 비교 2건, HUD 오브젝트 수 비교 1건이다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다. 사용자 실제 저장은 변경하지 않았다.

### 2026-11-17 · 보물상자 바닥 그림자

`TreasureChestVisual`에 일반 몬스터와 같은 `Walker/Shadow` 스프라이트를 자식으로 추가해 상자 아래에 놓았다. 상자의 기존 크기와 머티리얼, 몬스터 SO, 타격 판정과 보상은 유지한다. 격리된 Unity 6000.3.13f1 프로젝트의 실제 스테이지 캡처에서 위치와 크기를 확인하고, 특성 전투 및 상자 파괴·재화 지급 Play Mode 테스트 7개를 통과했다. 검증 중 현재 타격 판정이 상자 그림보다 작고 위로 치우친 것을 확인했으며, 외형에 맞춘 판정 조정과 상자 전용 피격·열림 연출은 후속 개선 후보다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 보물상자 타격 영역과 피격 반응

보물상자 몬스터 SO의 타격 영역을 현재 스프라이트의 보이는 크기에 맞추고, 런 시작 시 상자 본체의 중심으로 위치를 정렬한다. 크기는 다른 몬스터처럼 SO의 `Hit Area Width`·`Hit Area Height`로 조절한다. `TreasureChestHitFeedback`은 본체에만 0.2초 흔들림과 흰색 밝기 연출을 주며 바닥 그림자와 타격 영역은 고정한다. 연속 피격은 연출을 재시작하고 일시정지 시 연출도 멈춘다. 마지막 타격은 보상을 즉시 확정하고 상자를 등록 해제한 뒤 동일한 피격 연출이 끝나면 제거한다. 전투 종료나 연출 컴포넌트 비활성화 시에도 죽은 상자를 정리한다.

격리된 Unity 6000.3.13f1 프로젝트에서 실제 커서가 상자 아래쪽을 공격하는 경로, 피격 전후 렌더링 픽셀, 반복 피격·일시정지·마지막 타격·보상 중복 방지·비활성화 정리와 일반·보스 전투 Play Mode 테스트 15개, SO·몬스터 관련 Edit Mode 테스트 16개가 통과했다. 사용자가 조절 가능한 SO 확률을 기존 테스트가 10%로 고정해 실패하던 문제는 유효 범위를 검증하도록 고쳤다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다. 사용자의 실제 저장은 변경하지 않았다.

### 2026-11-17 · 연구 주입 용도별 목록

연구 SO에 에디터 목록용 `노드 용도`를 추가했다. 기존 SO와 새 SO는 기본적으로 테스트용이며, Inspector에서 실사용으로 지정한 SO만 실사용 목록에 나타난다. 현재 기존 연구 SO 50종은 모두 테스트용이고 실사용 목록은 비어 있다. 연구 맵 에디터의 우클릭 연구 주입 팝업과 오른쪽 연구 종류에서 같은 두 탭을 사용하며, 탭 전환만으로 기존 노드의 SO나 비용을 변경하지 않는다. 분류는 맵 저장이나 게임 적용을 제한하지 않는다.

Unity 6000.3.13f1에서 양쪽 탭과 빈 목록 표시를 직접 확인했고, 이전 SO의 기본 분류·실사용 SO의 목록 이동과 기존 조회 캐시를 검증하는 Edit Mode 테스트 2개가 통과했다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 실사용 공격력·공격 범위 연구

`ResearchPrototype/Live`에 공격력 강화와 공격 범위 확장 SO를 추가하고 요청한 기존 아이콘을 연결했다. 각 연구는 5레벨이며 레벨마다 공격력 1 또는 기본 공격 반경의 1%를 더한다. 범위 증가량은 월드 단위로 저장하고 새 `RadiusPercent` 표시 방식으로 맵 에디터와 툴팁에 기본 반경 대비 백분율을 보여 준다. 한국어 문구는 `ResearchText.xlsx`에 추가해 Unity Localization에 반영했다. 맵과 씬에는 두 노드를 배치하지 않았으며 실제 구매 비용은 배치할 때 설정한다.

Unity 6000.3.13f1에서 실사용 목록에 두 연구가 나타나는 것을 확인했고, 새 SO의 아이콘·텍스트·0~5레벨 효과와 기존 연구 계산을 포함한 Edit Mode 테스트 5개가 통과했다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 실사용 토네이도 해금 연구

요청한 파란 책 아이콘과 한국어 설명을 사용하는 실사용 토네이도 해금 SO를 추가했다. 실사용 스킬 해금 연구는 툴팁에 레벨과 전후 수치를 숨기고 여러 줄의 스킬 설명을 표시하며, 구매 후 `해금 완료`를 보여 준다. 연구 맵 에디터에서도 레벨 대신 해금 비용을 설정한다. 내부 구매·저장 상태는 기존의 0/1 구조를 유지해 스킬 해금과 선행 조건을 연결하며, 맵에는 새 노드를 배치하지 않았다.

격리된 Unity 6000.3.13f1 프로젝트에서 SO·비용 검증 Edit Mode 6개와 토네이도 해금·기존 영문 툴팁 Play Mode 2개가 통과했다. 실제 렌더링으로 설명과 해금 비용 표시를 확인했다. 기존 비용 Play Mode 테스트 1개는 현재 Main에 적용된 테스트 맵에서 예전 `cursor.attack.start` 배치를 찾지 못해 실패하며, 이번 변경 전 코드에서도 같은 실패가 재현됐다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 연구 맵 배치 변경 시 구매 초기화

씬의 연구 노드 추가·삭제·이동, 연구 종류 또는 선행 연결이 달라지면 다음 실행 때 저장된 연구 구매 기록 전체를 초기화한다. 비용만 변경하면 초기화하지 않는다. 현재 재화와 유물·특성 등 다른 성장 기록은 유지하며 지불한 연구 비용은 반환하지 않는다. 저장에 배치 식별값을 남기고, 예전 저장을 위해 최초 씬 적용 직전 배치도 씬에 보관한다. 기존 식별값과 보관 기준이 모두 없는 오래된 저장은 처음 불러온 배치를 기준으로 삼아 보존한다. 저장 실패 시 초기화된 메모리 상태를 유지하고 저장을 재시도한다.

연구 맵의 기존 노드 삭제·종류 변경·연결 변경을 막던 이전 정책을 제거하고, 사용자가 작성한 v4의 실사용 노드 3개를 Main에 적용했다. 이전 50개 테스트 노드의 v3 에셋은 그대로 보관했다. 플레이어의 실제 저장은 테스트 중 건드리지 않았으며 다음 게임 실행 시 배치 변경을 감지한다.

격리 Unity 6000.3.13f1 프로젝트에서 맵 편집·저장·전환 Edit Mode 19개와 초기화·토네이도 해금·전체 연구 Play Mode 5개(현재 v4 적용과 재실행을 확인하는 임시 테스트 1개 포함)가 통과했다. 추가 실행한 기존 전체 노드 Edit Mode 테스트 1개는 테스트 맵의 모든 비용이 0이라고 가정해 실패했다. 커밋된 테스트 맵에도 0이 아닌 비용이 있어 기존 불일치다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 아이소메트릭 사막·겨울 프리팹

`Combat/Prefabs/Maps/IsometricDesert.prefab`과 `IsometricWinter.prefab`을 추가했다. 기본 숲 `IsometricGrassland`와 같은 윗면 크기(36.764 × 20.979), 단면 높이(0.6), 원점·루트 Scale, `BattlefieldArea` 경계·공간 배율을 사용한다. 사막은 모래색 지면·사암 단면·작은 선인장·마른 덤불·돌, 겨울은 옅은 눈빛 지면·얼음 단면·얼음·서리 덤불·돌로 구성했다. 장식은 테마별 31개이며 전부 충돌 없는 `Ignore Raycast` 레이어다.

지형용 `Sand_Color.asset`과 `Snow_Color.asset`은 지정된 `2D Maps - Age Battle Stages` 패키지의 원본 PNG에서 기존과 같은 불투명 영역을 참조한다. URP 2D Unlit 재질은 기존 맵과 공유한다. 공급사 원본·기존 숲 프리팹·Main 씬·런타임 코드는 수정하지 않았다. 사용자의 요청 범위는 프리팹 제작이며 선택·해금·맵 전환은 후속 작업이다. 활성화 전환을 연결할 때 선택한 맵의 전장 참조와 화면 표시 바인딩도 함께 설정해야 한다는 내용을 Maps README에 추가했다.

별도 임시 Unity 6000.3.13f1 프로젝트에서 기존 숲과 신규 두 프리팹을 실제 임포트·렌더링해 확인했다. 스프라이트·재질 참조, 누락 스크립트, 전장 크기, 레이어, Collider 부재, 루트 비활성화·재활성화를 검증했으며 프리팹 계층 참조·GUID와 기존 전장 설정의 동일성도 정적으로 확인했다. 결과와 캡처는 `/private/tmp/isometric-stage-preview`에 있다. Main 통합 Play Mode는 이번 범위에 포함하지 않았다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · Main 아이소메트릭 맵 그룹 배치

Main 씬 루트에 `IsometricMaps`를 만들고 기존 `IsometricGrassland` 인스턴스를 그 아래로 이동했다. 같은 부모에 `IsometricDesert`, `IsometricWinter` 프리팹 인스턴스를 추가하고 세 맵의 위치·회전·크기를 기존 숲의 월드 배치에 맞췄다. 부모는 원점·무회전·Scale 1이며 기본 비활성, 자식은 숲만 활성 상태다. `AppUiRootController`의 Combat `Additional Roots`를 개별 숲 대신 부모에 연결해 전투 입장/퇴장 시 전체 맵 표시를 제어하고 자식별 선택 상태는 유지한다. 하늘 배경의 별도 루트·바인딩과 `CombatRunController.Battlefield`의 기존 숲 참조는 유지했다. 스테이지 선택·전장 참조 전환 기능은 추가하지 않았다.

Main에서 맵 관련 직렬화 블록을 그대로 추출한 격리 씬을 Unity 6000.3.13f1로 열어 부모·자식 구조, 세 프리팹 연결, 동일한 월드 변환·경계, 기본 숲 표시, 부모 비활성/활성 후 자식 선택 보존을 확인했다. 정적 비교로 기존 씬의 수정 블록이 숲 PrefabInstance·화면 바인딩·SceneRoots 세 개뿐임을 확인했고, 다른 기존 데이터는 보존했다. 결과는 `/private/tmp/isometric-scene-placement/validation.txt`다. Main 전체 통합 Play Mode는 실행하지 않았으며 협업 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 해변·우주·공사장 스테이지

`Combat/Prefabs/Maps`에 `IsometricBeach`, `IsometricSpace`, `IsometricConstruction` 프리팹을 추가했다. 사용자가 지정한 `2D Maps - Age Battle Stages`의 `Map_19_Pirate Age`, `Map_29_Robot Age`, `Map_27_War on Terror Age`를 각각 참고했다. 해변은 밝은 모래·야자수·조개와 뒤쪽 가장자리의 얕은 물·흰 물결, 우주는 푸른 지면·크레이터·로봇 잔해, 공사장은 회색 지면·안전 바리케이드·라바콘·드럼통을 사용한다. 각 테마 장식은 31개이며 해변의 물·물결은 별도 바닥 스프라이트 두 장이다.

기존 숲과 같은 윗면 크기(36.764 × 20.979), 단면 높이(0.6), 전장 경계·공간 배율, 정렬·레이어를 유지했다. 바닥 Sprite 에셋은 테마별 `Combat/Art/Maps` 폴더에 두고 원본 PNG를 참조하며 기존 Unlit 재질을 공유한다. 공급사 원본·임포터·기존 세 프리팹·런타임 코드는 변경하지 않았다.

Main의 `IsometricMaps` 아래에 신규 세 인스턴스를 기존과 같은 위치·회전·크기로 추가해 총 6종을 미리 배치했다. 숲 기본 선택과 부모의 전투 화면 바인딩을 유지하며 신규 세 맵은 비활성 상태다. 기존 씬 데이터는 부모 Transform의 자식 목록만 수정하고 새 PrefabInstance·Transform 블록 6개를 추가했다. 스테이지 선택·전장 참조 전환은 후속 범위다.

격리 Unity 6000.3.13f1에서 신규 프리팹의 임포트·렌더링을 확인했고, 누락 스크립트·스프라이트·재질, 전장 크기, 레이어, Collider 부재, 루트 표시 전환을 검사했다. Main의 실제 맵 블록을 추출한 격리 씬에서 6종의 프리팹 연결·동일한 월드 배치와 경계, 기본 숲 표시, 부모 표시 전환 후 각 자식의 선택 보존을 확인했다. 캡처와 결과는 `/private/tmp/isometric-expansion/previews`에 있다. Main 전체 통합 Play Mode는 실행하지 않았다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · UI 스타일 정책 교체

Main의 `ResearchPrototype_Canvas`, `TraitCard_Canvas`, `Artifact_Canvas`와 관련 프리팹·코드를 분석해 [공통 UI 스타일 정책](ui-style-policy.md)을 작성했다. 기존의 연구 화면 단독 시각 기준은 폐기하고 세 화면을 함께 기준으로 삼는다. 공통 배경·남색의 둥근 면·색과 상태·글자·아이콘·호버를 정리하고, 결과창에 적용할 방향과 기존 정산·유물 발견·저장 실패 재시도 계약을 명시했다. 협업 README·에셋 기록·특성 카드 설계서와 연구 씬 안내에서 이전 기준을 새 문서로 연결했다. 기존 BossSlider 글꼴 설명은 현재 구현 기록으로 구분했다. 씬과 런타임 코드, 결과창 자체는 변경하지 않았다.

저장된 씬·프리팹·런타임 코드를 대조하고 열린 Unity의 특성 카드 편집 화면과 기존 격리 실행의 연구·특성 캡처를 확인했다. 변경 문서의 로컬 링크와 공백을 검사했다. 세 화면의 모든 Play Mode 상태나 새 결과창 디자인은 검증하지 않았다. `python3 tools/validate_collaboration.py`는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 결과창 보상 중심 시안

결과창 시안에서 전투 기록을 제거하고 획득 보상 영역을 가로로 넓혔다. 획득한 젬스톤 종류가 적으면 크고 많으면 작게 보여 주며, 획득 경험치는 항상 목록 마지막에 표시하는 방향을 [UI 스타일 정책](ui-style-policy.md)에 반영했다. 가넷 한 종류와 젬스톤 여섯 종류의 이미지 시안을 각각 제작했다. Unity 씬과 런타임은 변경하지 않았으며 두 시안은 실제 구현 화면이 아니다.

### 2026-11-17 · 보상 중심 결과창 적용

Main의 `ResultUI`와 `BattleResultPresentation`을 새 스타일에 맞춰 갱신했다. 전투 기록을 제거하고 획득한 젬스톤만 표시하며, 종류가 늘어날수록 행·아이콘·글자 크기를 줄인다. 경험치는 0을 포함해 항상 맨 아래에 표시한다. 시작·종료 안내와 유물 발견 팝업도 같은 남색 면과 글꼴을 사용한다. 재화·경험치 지급과 보상 공개, 유물 확인, 저장 실패 재시도 흐름은 유지한다.

Unity 6000.3.13f1 격리 프로젝트에서 결과창·시작 안내·보스 성공과 포기·저장 실패 재시도 Play Mode 검사 13개가 통과했다. 기존 Main의 다른 작업을 보존해 병합한 씬에서도 결과창과 유물 확인 검사 2개가 통과했다. 젬스톤 0~6종, 경험치 0, 큰 정수, 한국어·영어와 16:9·4:3 화면을 확인했다. `python3 tools/validate_collaboration.py`는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 전투 시작 안내 제거

일반·보스 입장에서 `전투 시작!` 안내와 그 대기를 제거했다. 초기 몬스터의 순차 등장 연출이 끝나면 전투가 바로 시작하며, 종료 안내와 결과창은 유지한다. 사용하지 않는 시작 안내 상태·문구 및 Main의 참조를 정리하고, 입장 계약과 현재 연구 맵에 맞게 Play Mode 검사를 갱신했다.

Unity 6000.3.13f1 격리 프로젝트에서 입장·일시정지·재진입·보스·결과창·저장 실패 재시도 검사 15개가 통과했다. `python3 tools/validate_collaboration.py`는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 종료 화면 딤 제거와 결과 팝업 연출

종료 안내·결과·유물 발견 화면의 어두운 딤을 제거하고, 투명한 입력 차단 영역은 유지했다. 결과 패널은 기본 약 0.24초 동안 82%에서 100%로 확대되며 등장한다. 보상이 없어도 팝업이 재생되고, 바로 보기는 크기와 수량을 즉시 확정한다. 연출 감소 설정에서는 바로 전체 크기로 표시한다. 유물 발견 중에는 화면 겹침을 피하도록 결과 패널을 잠시 숨기고 확인 후 복원한다.

Unity 6000.3.13f1 격리 프로젝트에서 결과 팝업·입력 차단·빈 보상·유물 확인·보스 정산·저장 실패 재시도 Play Mode 검사 12개가 통과했다. 종료 안내·결과·유물 창의 실제 렌더링을 확인했다. `python3 tools/validate_collaboration.py`는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 전투 타이머 종료 예고

`PrototypeRunHud`의 타이머가 마지막 3초에 주황색으로 바뀌고 매초 짧게 확대되며, 마지막 1초에는 빨간색과 작은 경고음을 표시한다. 0초에는 같은 효과음을 낮은 톤으로 한 번 더 재생한다. 전투 일시정지 중에는 타이머 확대와 경고음도 정지하고, 포기·보스 성공은 경고음을 중단하며 만료음을 재생하지 않는다. 재시작과 음량 0도 처리한다. 효과음은 로컬 생성 원본을 0.75초로 잘라 페이드한 `App/Resources/Audio/TimerExpiry.wav`다.

Unity 6000.3.13f1 격리 프로젝트에서 입장·타이머·결과·보스 검사를 포함한 Play Mode 검사 19개가 통과했고, 최종 경고음 일시정지·재개와 음소거, 보스 성공 경로를 2개 검사로 다시 확인했다. WAV의 길이·샘플레이트·피크를 확인했으며 실제 청음 평가는 수행하지 못했다. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 타이머 효과음 제거

효과음은 마무리 단계에 구현한다는 요청에 따라 직전 작업의 마지막 1초 경고음·시간 만료음 코드와 `TimerExpiry.wav` 에셋을 제거했다. 타이머의 색과 확대 연출 및 기존 결과·전투 효과음은 유지했다. Unity 6000.3.13f1 격리 프로젝트에서 타이머·결과창·보스 종료 Play Mode 검사 13개가 통과했다. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 결과창 텍스트 엑셀 지역화

`Assets/CursorHunter/Data/Authoring/ResultUIText.xlsx`의 `결과창 표시 정보` 시트가 결과창 고정 문구의 원본이다. 종료 안내, 제목, 버튼, 젬스톤 이름, 보상·경험치 라벨과 유물 확인 버튼을 `키 / ko / en`으로 관리한다. 보상 수치와 보스 단계는 실행 중 입력하며, 보스 단계 문구의 `{0}`은 유지해야 한다. 유물 이름 자체는 기존 유물 엑셀을 사용한다.

엑셀을 저장하면 Unity가 `ResultUI` 문자열 테이블을 자동 갱신한다. `Tools > Cursor Hunter > Result UI Text > Open Excel`과 `Apply Excel`로 직접 열거나 반영할 수 있으며 빌드 전에도 검증한다. 추가 언어는 `ja`, `zh-Hans` 같은 언어 코드 열을 추가해 작성하고, 빈 번역은 한국어로 대체한다. 게임 내 언어 선택 UI는 현재 한국어·영어만 제공하므로 추가 언어 출시는 선택 UI와 해당 언어 글꼴 설정도 필요하다.

Unity 6000.3.13f1 격리 프로젝트에서 엑셀 자동 반영·잘못된 문구 거부 Edit Mode 검사 3개, 결과창 Play Mode 검사 11개, 임시 일본어 열과 한국어 대체 검사 1개가 통과했다. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-17 · 결과 버튼 투명도 제거

결과창의 강화/로비 및 재도전 버튼이 팝업 중 비활성 색상 때문에 반투명해지지 않도록 비활성 색상을 일반 색상과 동일하게 설정했다. 버튼의 순차 스케일 팝업과 연출 중 클릭 잠금은 유지하며 씬 생성 도구에도 같은 설정을 반영했다. Unity 6000.3.13f1 격리 프로젝트에서 버튼 팝업 중 렌더러의 불투명도와 클릭 잠금을 포함한 결과창 Play Mode 검사 11개가 통과했다.

### 2026-11-17 · 경험치 아이콘과 보상 열 정렬

결과창 경험치 배지를 `UI_Play_Exp_01_Purple.png` 아이콘으로 교체하고 중복된 EXP 텍스트를 제거했다. 젬스톤과 경험치 아이콘의 중심, 이름의 시작점과 수량의 오른쪽 끝을 각각 같은 열에 맞췄다. 아이콘과 글자는 획득 젬스톤 수에 맞춰 조절하며 경험치 아이콘은 행 높이 안에 유지한다. 이미지에 포함된 EXP 글자는 번역 텍스트가 아니므로 더 이상 쓰지 않는 엑셀 항목과 지역화 테이블 항목도 제거했다.

Unity 6000.3.13f1 격리 프로젝트에서 결과창 Play Mode 검사 11개와 엑셀 Edit Mode 검사 3개가 통과했다. 젬스톤 0~6종의 아이콘·텍스트·수량 정렬을 검사하고, 1종과 6종 및 16:9·4:3 화면을 렌더링해 확인했다.

### 2026-11-18 · 결과창과 동시에 유물 발견 연출

`BattleResultPresentation`은 결과 패널이 나타나는 순간 `RelicDiscoveryCelebration`을 결과 위에 표시한다. 어두운 입력 차단막, 중앙 유물과 방사형 빛·반짝임, 지역화된 발견 문구·유물 이름·OK 버튼을 사용한다. 보상 수량은 뒤에서 공개되며 OK는 유물 화면을 즉시 비활성화하고 결과 버튼을 연다. 여러 유물은 가로로 스크롤하며 연출 감소 설정에서는 효과를 정지 상태로 표시한다. 정산과 저장 경로는 바꾸지 않았다. 고정 문구의 원본은 `ResultUIText.xlsx`이며 유물 이름은 기존 유물 문자열 테이블을 사용한다.

Unity 6000.3.13f1 격리 프로젝트에서 결과창 Play Mode 12개와 유물 연출 집중 검사 2개, 결과 문구 엑셀 Edit Mode 3개를 확인했다. 16:9·4:3과 한국어·영어 화면을 렌더링하고 실제 OK 포인터 입력, 다중 유물 스크롤, 빠른 확인 및 연출 감소를 검사했다. 협업 정적 검사는 기존 `.DS_Store` 파일 3개의 meta 누락을 보고했다.

### 2026-11-18 · 유물 발견 빛줄기 완화

유물 발견의 방사형 빛이 화면을 과도하게 덮지 않도록 범위·밝기·개수와 회전 폭을 줄이고 중심에서 바깥으로 더 빠르게 흐려지게 했다. Unity 6000.3.13f1 격리 프로젝트에서 유물 확인·다중 획득 Play Mode 검사 2개가 통과했으며 16:9·4:3 화면을 확인했다. 협업 정적 검사는 기존 `.DS_Store` 파일 3개의 meta 누락을 보고했다.

### 2026-11-18 · 유물 폰트와 전투 HUD 배치

유물 발견 문구와 이름에 `NanumSquareRound-Bold SDF`를 직접 연결했다. Main에 `RunRelicCollection`을 배치해 가넷과 같은 행의 오른쪽에 정렬하고, 타이머 앞에서 목록을 스크롤한다. 해당 오브젝트 Inspector의 `Icon Size`와 `Icon Spacing`은 씬에 저장되며, 실행 중 크기 변경은 이미 표시된 아이콘에도 반영된다. 이미 열려 있던 Main은 파일 변경 후 다시 열어야 새 오브젝트와 참조가 보였다.

Unity 6000.3.13f1 격리 프로젝트에서 유물 폰트·HUD·결과 Play Mode 검사 3개와 젬 목록 Edit Mode 검사 4개가 통과했고 16:9·4:3 화면을 확인했다. 별도의 기존 젬 수집 미리보기 Play Mode 검사는 수량 48이 0으로 남아 실패했다. 미리보기는 유효한 런 ID가 없는데 대기 발사는 유효한 런 ID를 요구하는 기존 경로를 사용한다. 협업 정적 검사는 기존 `.DS_Store` 파일 3개의 meta 누락을 보고했다.

### 2026-11-18 · 런당 유물 드롭 1개 제한

일반 몬스터 처치로 유물 하나를 얻으면 해당 런의 추가 유물 드롭 판정을 중단한다. 드롭에 실패한 처치는 한도를 사용하지 않으며 새 런에서 한도가 초기화된다. 가넷·추가 젬·경험치와 유물 결과 정산은 유지한다. 유물 확인 모달에 맞춰 전투 종료와 저장 재시도 검사도 확인 버튼을 누르도록 갱신했다.

Unity 6000.3.13f1 격리 프로젝트에서 드롭 실패·런당 제한·다음 런·동시 보상 검사 Edit Mode 7개와 실제 정산·저장 재시도·유물 결과창 Play Mode 4개가 통과했다. 한국어 데이터 참고서 검사 4개도 통과했다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다. 별도 GameInformation v4 검사 8개 중 1개는 기존 데이터의 `relicDropChanceBonusPercent`가 기존 스키마의 효과 ID 목록에 없어 실패했다.

### 2026-11-19 · 월드 화면 기본 틀

Main의 `UICanvas/World_Canvas`에 전체 화면 `ProgressionUiBackdrop` 프리팹을 배치하고 `ProgressionTopMenu`에 사용자가 만든 `Button_World`를 연결했다. 월드 선택 시 연구·유물·특성과 기존 스테이지 화면을 숨기고, 상단 및 하단 메뉴를 유지한다. 월드 콘텐츠는 아직 추가하지 않았으며 기존 스테이지 선택 경로는 유지한다.

Unity 6000.3.13f1 격리 프로젝트에서 월드 버튼 포인터 입력·상호 전환·설정 복귀·메뉴 입력과 기존 상단 메뉴 Play Mode 3개, 프리팹 Edit Mode 1개가 통과했다. 협업 정적 검사는 기존 `.DS_Store` 3개의 meta 누락을 보고했다.

### 2026-11-19 · 월드 스테이지 구매와 전투 연결

Main 월드 화면에 실제 아이소메트릭 전장 6종, 공통 카드 프리팹, 호버·터치 툴팁과 별도 구매 버튼을 연결했다. 각 맵의 비용·전제 조건·배율은 WorldStageDefinition에서 관리하고, StageText.xlsx의 한·영 문구는 WorldStage 지역화 테이블로 가져온다. 포인트와 구매·선택은 저장 버전 13에서 함께 확정한다. 카드·레벨·스테이지 초기화 치트는 숲만 남긴다.

일반전과 보스전은 선택한 맵의 BattlefieldArea를 전투 준비 전에 연결하고, 재도전에 사용한 맵을 기억한다. 일반 몬스터만 스테이지 체력·경험치 배율을 받으며 보물상자와 보스전은 제외한다. 일반전의 기존 필드 보너스는 월드 스테이지에 적용하지 않는다.

Unity 6000.3.13f1 격리 환경에서 관련 Edit Mode 32건과 Play Mode 21건(화면 캡처 1건 포함)을 통과했다. 6개 맵의 일반전·보스전, 재도전, 이전 저장 복원, 저장 실패 재시도, 터치 구매와 드래그 취소를 실행했다. 한국어 1920×1080과 영어 1280×960에서 화면을 확인했다. 협업 정적 검사는 원본에서 기존 Finder 파일 3개의 meta 누락을 보고했고 해당 파일을 제외한 격리 사본에서 통과했다.

### 2026-11-19 · 월드 탭과 성장 메뉴 UI 통일

월드는 연구·유물·특성과 같은 상단 탭 전환을 사용한다. 공통 하단 메뉴에서 사냥과 보스전에 진입하며, 뒤로·홈·도움말은 본문 하단 왼쪽에 둔다. 특성 포인트 잔액은 특성 화면과 같은 CurrencyList 프리팹을 사용한다. 맵 카드는 특성 카드의 면과 구매 버튼, 유물의 자물쇠와 툴팁, 연구의 노드와 연결선을 사용한다.

Unity 6000.3.13f1 Play Mode에서 입력·구매·스크롤·저장·전투 등 13건과 화면 캡처 1건이 통과했다. 한국어 1920×1080·1280×960과 영어 1440×1080에서 화면을 확인했다.

### 2026-11-19 · 월드 정보 버튼과 선택 노드

월드의 CardFace를 제거했다. 해금된 스테이지에서는 정보 버튼의 마우스 호버 또는 터치 탭으로 상세 툴팁을 연다. 월드·연구·유물·특성 툴팁은 같은 흔들림 연출을 사용한다. 노드에 호버하면 노드와 체크가 확대된다. 잠긴 스테이지의 정보 버튼은 자물쇠로 바뀌며, 구매 전에는 해금 버튼에서 비용과 조건을 확인한다. 포인트는 해금 버튼에서만 차감한다.

Unity 6000.3.13f1 격리 환경에서 마우스·터치·구매·탭 전환과 공유 툴팁 회귀 검사 및 캡처 등 Play Mode 12건, 스테이지 텍스트 Edit Mode 1건이 통과했다.

### 2026-11-19 · 월드 해금 가격과 스크롤 후 호버

해금 버튼은 책 아이콘과 SO의 비용 숫자를 표시한다. 선행 스테이지가 잠겼을 때는 별도 문구 없이 비활성 가격 색을 사용하고, 선행 조건을 충족한 뒤 잔액이 부족하면 기존 안내를 표시한다. 맵과 노드에 각각 마우스 확대를 적용했다. 스크롤이 멈추면 마우스가 머문 대상을 다시 확인해 정보 툴팁과 호버를 복원한다.

격리한 Unity 6000.3.13f1에서 휠 스크롤, 관성 이동 중 Info 진입, 목록 끝, 터치 구매·드래그 취소를 포함한 Play Mode 7건(캡처 포함)과 엑셀 검증 Edit Mode 1건이 통과했다.

### 2026-11-19 · 상하단 메뉴 버튼 호버

Main의 TopMenu와 ButtomMenu 버튼에 기존 크기를 기준으로 1.08배까지 확대하는 호버 효과를 연결했다. 확대와 복귀는 0.14초 동안 진행하며, 메뉴를 숨길 때도 원래 크기로 복원한다. 효과 크기와 시간은 각 버튼의 컴포넌트에서 수정할 수 있다.

Unity 6000.3.13f1 격리 프로젝트에서 실제 메뉴 버튼의 마우스 호버·터치·화면 전환·전투 진입과 월드 메뉴를 포함한 Play Mode 검사 6개 및 화면 캡처 1개가 통과했다. 월드 탐색 검사는 씬에서 비활성화된 뒤로·홈·도움말 버튼 상태를 반영했다.

### 2026-11-19 · 0.0.5 빌드 첫 실행 초기화

공동 개발 확인을 위해 0.0.5 플레이어 빌드의 첫 실행에서 진행도와 이관 백업을 초기화하고 완료 표시를 저장한다. 이후 같은 빌드에서는 새 진행도를 복원한다. 에디터 Play Mode와 다른 버전에는 적용하지 않으며, 언어 및 개발 설정은 보존한다. 초기화 저장이 실패하면 복구 화면에서 다시 시도할 수 있다.

Unity 6000.3.13f1 격리 프로젝트의 Edit Mode 37개와 Play Mode 15개가 통과했다. 별도 앱 식별자를 사용한 macOS 빌드에서 기존 진행도의 첫 실행 초기화와 두 번째 실행의 재화·월드 복원을 확인했다.

### 2026-11-28 · 특성 카드 골드 등급

`TraitCardDefinition`에 일반·골드 등급을 추가하고 이글 아이를 골드 카드로 전환했다. 골드는 승급이 아닌 별도 카드이며 저장 형식은 바뀌지 않는다. 이글 아이의 지속시간은 3초에서 5초, 반경 증가율은 50%에서 100%로 올렸고 확률 100%와 주기 10초는 유지했다. 후보 추첨은 일반 4, 골드 1의 가중치를 사용한다. 공개된 골드 카드는 밝은 황금 바탕·갈색 글자·노란 섬광·확대와 반짝임을 사용하며, 보유 아이콘과 툴팁 제목도 금색이다. 잠금 상태에서는 등급을 숨긴다. 노란 섬광은 파란 아틀라스의 색 변환본이며 Editor 메뉴로 `FX_CardFlash_Y` 렌더링 결과로 교체할 수 있다.

Unity 컴파일, Edit Mode·Play Mode 테스트와 화면 확인은 실행하지 않았다.

### 2026-11-28 · 특성 카드 뒤집기 공개 연출

후보를 동시에 섬광으로 열던 공개 연출을 왼쪽부터 0.12초 간격의 Y축 뒤집기로 바꿨다. `TraitCardFlipView`, `TraitCardFlipGroup`을 추가하고 `List` 프리팹을 `Visual/LockedView·RevealedView`와 `RevealGlow` 구조로 바꿨으며 루트에는 투명한 클릭 영역을 두었다. Main에는 `TraitListLayout`에 그룹 컴포넌트만 추가했다. 골드 카드의 8% 확대는 제거하고 금색 빛과 반짝임을 사용한다. 섬광 아틀라스는 카드 선택 때만 재생한다. 비용·저장·추첨과 선택 후 아이콘 이동은 바꾸지 않았다.

뒤집기 변경분의 Unity 컴파일, Edit Mode·Play Mode 테스트와 화면 확인은 실행하지 않았다.

### 2026-11-28 · 특성 카드 연쇄 폭발

일반 등급 카드 `trait_card.chain_explosion`을 추가했다. 일반 필드에서 몬스터를 처치하면 20% 확률로 폭발해 BoxCollider2D 범위에 커서 공격력의 5배 피해를 준다. 폭발 처치는 다시 폭발하지 않는다. 확률·배수·범위·대기 시간·이펙트 크기와 유지 시간·정렬 순서·풀 크기는 카드 SO에서 조절한다. 효과 종류 `NormalMonsterKillExplosion`, 풀링 컨트롤러(`CombatRunController.TraitExplosions.cs`), `KillExplosionEffect`, `ChainExplosion` 프리팹, 한·영 문구를 추가했다. 폭발 컴포넌트는 코드로 만들어 Main 씬은 바꾸지 않았다. 카드 수를 가정한 테스트를 5장으로 갱신하고 폭발 테스트를 추가했다.

새 전투 코드는 Unity 타입을 대체한 .NET 컴파일 검사만 통과했다. Unity 컴파일, Edit Mode·Play Mode 테스트, 화면의 이펙트 표시 확인은 실행하지 않았다.

### 2026-11-29 · 스테이지별 전투 배경 기획

[아이소메트릭 전투 배경 기획안](stage-sky-backdrop-design.md)에 여섯 테마의 원경·움직임, Main 씬의 프리팹 배치, 일반전·보스전·재도전의 맵과 하늘 연결 방식을 제안했다. [스테이지 선택 기획서](stage-selection-design.md)에서 연결한다. 구현과 Unity 화면 확인은 후속 단계다. 기획안의 여섯 테마와 문서 링크를 확인했다. 협업 검사는 기존 `.DS_Store` 3개를 메타 파일 누락으로 보고했다.

### 2026-11-29 · 스테이지별 하늘 색상

기존 `IsometricSkyBackdrop` 하나를 그대로 사용하고 Main `HuntManager`의 스테이지 맵 연결에 하늘·구름 색상 설정을 추가했다. 일반전·보스전·재도전은 실제 전투 맵에 해당하는 색상을 전투 화면을 표시하기 전에 적용한다. 숲은 기존 색상이다. 스테이지별 씬 오브젝트를 추가하지 않으며 배경의 이미지·구름 배치·움직임은 유지한다. 여섯 색상은 시안에 따른 초기값으로 Inspector에서 조절한다.

격리 프로젝트에서 Unity 6000.3.13f1 Play Mode의 월드 스테이지 전투 테스트 1개가 통과했다. 여섯 스테이지의 일반·보스 진입, 사막 재도전, 저장 후 재실행에서 하늘·구름 색상을 확인했다. 실제 화면의 색상 검토는 남아 있다. 협업 검사는 기존 `.DS_Store` 3개를 메타 파일 누락으로 보고했다.

### 2026-11-29 · 특성 카드 폭탄 표식

일반 등급 카드 `trait_card.bomb_mark`를 추가했다. 일반 필드에서 5초마다 몬스터 한 마리에 표식을 남기고, 표식 몬스터를 처치하면 8×8 범위에 커서 공격력의 5배 피해를 준다. 주기·배수·범위·대기 시간·폭발 이펙트·표식 크기와 높이·움직임·정렬 순서·풀 크기는 카드 SO에서 조절한다. 효과 종류 `PeriodicMonsterBombMark`, 표식 컨트롤러(`CombatRunController.TraitBombMarks.cs`), `TraitBombMarkView`, 한·영 문구를 추가했다. 폭발은 연쇄 폭발의 풀링과 `ChainExplosion` 프리팹을 재사용하며 Main 씬은 바꾸지 않았다. 카드 수를 가정한 테스트를 6장으로 갱신하고 폭탄 표식 테스트를 추가했다.

Contracts·Combat의 효과 코드와 카드 SO 정의는 Unity 타입을 대체한 .NET 컴파일 검사만 통과했다. App 연결 코드와 테스트 코드는 컴파일 검사를 하지 않았다. Unity 컴파일, Edit Mode·Play Mode 테스트, 화면의 표식·폭발 확인은 실행하지 않았다.

### 2026-11-29 · 특성 카드 크리티컬! 크리티컬! 크리티컬!

일반 등급 카드 `trait_card.triple_critical`을 추가했다. 치명타 타격마다 33% 확률로 치명타 피해를 3배로 만들고, 그 타격의 피해 숫자를 일반 치명타의 1.5배 크기로 표시한다. 확률·배수·글자 크기는 카드 SO에서 조절한다. 효과 종류 `CriticalHitDamageBurst`, 스냅샷 `CriticalBurstTraitSnapshot`, `CombatDamageApplied.DamageTextScale`, 한·영 문구를 추가했다. Main 씬과 피해 숫자 프리팹은 바꾸지 않았다.

카드가 7종이 되어 레벨 상한의 포인트(24)로는 최대 6장까지 획득한다. 카드 화면 테스트는 6장 획득 후 마지막 카드가 잠긴 상태를 확인하도록 바꿨으며, 화면의 전체 획득 표시는 이 테스트에서 더 이상 확인하지 않는다. 연쇄 폭발에서 `ApplyBundle`에 인자를 추가한 뒤 갱신하지 않았던 테스트 호출 11곳(`DamageTextTests`, `CursorHitEffectTests`, `CombatGemstoneListTests`)을 함께 수정했다.

Contracts·Combat의 효과 코드, `CombatDamageApplied`, 카드 SO 정의, 문구 포맷터는 Unity 타입을 대체한 .NET 컴파일 검사만 통과했다. `CombatRunController`, `DamageTextManager`, App 연결 코드, 에디터 코드, 테스트 코드는 컴파일 검사를 하지 않았다. Unity 컴파일과 엑셀 문구 import, Edit Mode·Play Mode 테스트, 화면의 피해 숫자·카드 제목 확인은 실행하지 않았다.

### 2026-12-01 · 특성 카드 피버타임

일반 등급 카드 `trait_card.fever_time`을 추가했다. 일반 전투의 마지막 5초 동안 처치한 일반 몬스터의 젬스톤과 경험치를 2배로 만든다. 유물 드롭·처치 수·보물상자·보스전에는 적용하지 않으며 다른 보상 효과와 곱한다. 시간과 배수는 카드 SO에서 조절한다. 적용 중에는 남은 시간 글자를 금색으로 표시하고 3초 이하의 경고 색상을 우선하므로, 기본값에서 금색은 남은 시간 5초부터 3초까지 보인다. 색상은 `PrototypeRunHud`의 `timerFeverColor`이며 Main 씬은 바꾸지 않았다. 효과 종류 `FinalSecondsRewardBonus`, 스냅샷 `FeverTimeTraitSnapshot`, 한·영 문구를 추가했다. 카드 수를 가정한 테스트를 8장으로 갱신하고 피버타임 테스트를 추가했다.

### 2026-12-01 · 특성 카드 화염 지대

- `trait_card.flame_zone`(일반)을 추가해 카드가 9종이 됐다. 전투 시작 시 무작위 위치에 화염 지대를 만들고, 닿은 일반 몬스터·보스·보물상자에 바로, 이후 1초마다 커서 공격력의 1배 피해를 준다. 수치는 카드 SO에서 조절한다.
- Combat은 `TraitFlameZone`(트리거 원과 접촉 목록)과 `CombatRunController.TraitFlameZones`(피해·배치·정리)를 추가했다. App은 `ConfigureTraitFlameZoneVisual`로 `Flame_2` 프리팹을 연결한다. 공급사 프리팹은 수정하지 않았다.
- 몬스터에 Rigidbody2D가 없어 지대의 Kinematic Rigidbody2D에 `useFullKinematicContacts`를 켠다. 세부 규칙은 [trait-card-design.md](trait-card-design.md)에 있다.
- Unity 컴파일·테스트·Play Mode 확인은 아직 하지 않았다.

### 2026-12-01 · 특성 카드 부우우우우우움!

- 골드 카드 `trait_card.boom`을 추가해 카드가 10종이 됐다. 전투 시작 시 폭탄 1~3개를 놓고, 빨개지면(남은 체력 20% 이하) 1초 뒤 13.5×13.5 범위(전장 넓이의 약 5분의 1)에 커서 공격력의 10배 피해를 준다. 폭탄 체력은 커서 공격력의 5배다.
- 폭탄은 새 몬스터 SO `TraitBombMonster`(정지 행동 `TraitBombStationary`)를 쓴다. `MonsterSpawner.SpawnTraitBombs`가 간격을 두고 놓으며, 처치 수·생성 상한·보상에서는 보물상자와 함께 `IsTraitObject`로 제외한다.
- `TraitBombVisual`의 `TraitBombFeedback`이 피격 흔들림, 20% 이하 빨간 이미지, 도화선 연출을 담당한다. 폭발은 기존 특성 폭발 풀에 폭탄 전용 줄을 추가했고 `BombExplosion` 프리팹이 `granade`(처음에는 `FX_Nuclear_Exp`)를 중첩한다. 공급사 에셋은 수정하지 않았다.
- 폭탄도 일반 몬스터처럼 체력 바를 표시하지 않는다. 세부 규칙은 [trait-card-design.md](trait-card-design.md)에 있다.
- 프로젝트 `Library`의 Unity DLL을 참조한 별도 C# 컴파일에서 Contracts·Data·Progression·Combat·App이 오류 없이 컴파일됐다. 테스트 코드는 에디터 전용 API를 대체 선언해 확인했고, 새로 추가·수정한 테스트에는 오류가 없었다.
- Unity 에디터의 컴파일과 새 에셋 import, 엑셀 문구 import, 테스트 실행, Play Mode의 폭탄 크기·연출 확인은 하지 않았다.

### 2026-12-02 · 특성 카드 11번째 "서클볼" 추가

- 골드 카드 `trait_card.circle_ball`(효과 종류 `BattleStartCircleBalls`)을 추가했다. 커서 공격 범위를 도는 구체 3개가 접촉한 몬스터에 0.5초마다 커서 공격력 1배 피해를 준다. 규칙은 [trait-card-design.md](trait-card-design.md)의 "서클볼 세부 규칙".
- 구현: `TraitCardCircleBallEffect` → `CircleBallTraitSnapshot` → `TraitCombatEffects.CircleBalls` → `CombatRunController.TraitCircleBalls.cs`. 커서 콜라이더는 App의 `CursorAttackController.LateUpdate`가 매 프레임 `UpdateTraitCircleBallCursor`로 전달한다. 구체는 `RunCoordinator`가 전투 시작 전에 연결한다.
- 카드 문구는 `TraitCardText.xlsx` 22·23행. 카드 수 11종·엑셀 23행·골드 3종으로 테스트 상수를 갱신했고 `TraitCircleBallTests`, `TraitCircleBallPlayModeTests`를 추가했다.
- 같은 날 부우우우우우움! 조정: 폭발 이펙트 배율 1.5, 범위 13.5×13.5, 빨개진 뒤 1초 도화선(추가 공격 없이 폭발), 폭발 연출 `granade`.
- 확인 상태: 컨테이너에서 런타임 어셈블리 컴파일 오류 0건. Unity 컴파일·에셋 가져오기·테스트·플레이 확인(구체 모양, 궤도 크기, 정렬 순서)은 아직 하지 않았다.

### 2026-12-02 · 서클볼 비주얼 개선

- 파일: Combat의 `CombatRunController.TraitCircleBalls.cs`, `CombatRunController.cs`, 서클볼 테스트; Data의 `TraitCardDefinition.cs`와 `trait_card.circle_ball.asset`; Contracts의 `TraitCombatEffects.cs`; App의 `TraitCardCombatLoadout.cs`와 카드 정의 테스트; `trait-card-design.md`.
- 판정 루트는 유지하고 자식 표시만 입체 구슬, 맥동 글로우, 재사용 잔상, 실제 피해 시 펀치·스파크, 등장 및 숨김 페이드로 개선했다. 신규 설정은 SO·검증·스냅샷·런 로드아웃에 연결했다. 몸통 220, 나머지 이펙트는 아래 정렬이다. 일시정지는 시각 시간도 정지하므로 즉시 숨기고 재개 후 다시 표시한다.
- Unity 6000.3.13f1에서 서클볼 EditMode 5개, 카드 정의 EditMode 6개, 서클볼 PlayMode 테스트를 실행했다. C# 빌드는 오류 0건이다. 정적 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다. 실제 플레이에서 모양·크기·정렬과 페이드 체감은 추가 확인이 필요하다.

### 2026-12-02 · 서클볼 혜성 꼬리 조정

- 첨부 참고 화면에 맞춰 서클볼 카드의 몸통 표시 배율을 1에서 0.55로 줄이고, 점 모양 잔상 대신 실제 이동 경로를 따라 이어지는 두 겹의 가늘어지는 꼬리를 적용했다. 꼬리 길이·불투명도·폭은 SO에서 조절한다. 기존 구체 색과 피해 판정 반경은 유지한다.
- 영향 파일: `CombatRunController.TraitCircleBalls.cs`, 서클볼 테스트, `TraitCardDefinition.cs`, `TraitCombatEffects.cs`, `TraitCardCombatLoadout.cs`, `trait_card.circle_ball.asset`, 카드 정의 테스트, `trait-card-design.md`. 꼬리는 구체 생성 시 재사용 가능한 LineRenderer로 준비하며 전투 시계로 갱신한다.
- Unity 서클볼 EditMode·카드 정의 EditMode·서클볼 PlayMode 테스트와 컴파일을 확인했다. 플레이 화면에서 실제 크기와 꼬리의 선명도·정렬은 별도 확인이 필요하다. 협업 검사에는 기존 `.DS_Store` 3건의 meta 누락이 남아 있다.

### 2026-12-02 · 서클볼 구현 취소(진입점만 차단)

- 서클볼 카드를 취소했다. 코드(`CombatRunController.TraitCircleBalls.cs`, 효과 클래스, 스냅샷, 테스트 파일)는 삭제하지 않고 보존한다.
- 진입점 차단: 카드 SO와 meta를 `Resources/TraitCardDefinitions`에서 `Data/Disabled/`로 이동(카드 목록·후보에서 제외). 카드 수 테스트는 10종·골드 2장으로 되돌렸다. 엑셀 문구 2행은 남겨 두었다(행 수 22).
- 되살리려면 SO를 Resources 폴더로 되돌리고 테스트 상수를 11종·골드 3장으로 바꾼다.

### 2026-12-02 · 특성 카드 "777" 추가

- 골드 카드 `trait_card.triple_seven`(효과 종류 `BattleCriticalGuarantee`, enum 11)을 추가했다. 전투 시작 때 7% 확률로 한 번 판정해 성공하면 그 전투의 치명타 확률이 100%가 된다. 알림은 없다.
- 구현: `TraitCardCriticalGuaranteeEffect` → `CriticalGuaranteeTraitSnapshot` → `TraitCombatEffects.TryCreate`에서 판정(`GuaranteedCriticalChancePercent`) → `CombatRunController.RollCriticalHit`에서 `ApplyCriticalGuarantee`로 기본 확률과 비교해 큰 값을 사용.
- 아이콘은 7 아이콘 3개를 합친 `Icon_777.png`(게임 소유 폴더). 문구는 `TraitCardText.xlsx` 24·25행. 테스트는 카드 11종·엑셀 24행·골드 3장으로 갱신했고 `CriticalGuaranteeRollsOncePerRunAndOnlyRaisesTheBaseChance`를 추가했다.
- 같은 날 서클볼은 취소되어 `Data/Disabled/`에 SO만 보관한다.
- 확인 상태: 컨테이너에서 런타임 어셈블리 오류 0건, 두 테스트 파일 단독 컴파일 통과. Unity 컴파일·엑셀 가져오기·테스트·Play(아이콘 크기감, 발동 체감)는 미확인.

### 2026-12-03 · 특성 카드 "보스 슬레이어" 추가와 777 문구 수정

- 일반 카드 `trait_card.boss_slayer`(효과 종류 `BossCriticalMultiplierBonus`, enum 12)를 추가했다. 보스 전투에서 치명타 배율에 0.5를 더한다(2배 → 2.5배). 모든 피해원의 치명타에 적용한다.
- 구현: `TraitCardBossCriticalBonusEffect` → `BossCriticalBonusTraitSnapshot` → `TraitCombatEffects.BossCriticalMultiplierBonus` → `CombatRunController.TryGetHitDamage`에서 보스 모드일 때 치명타 배율에 더함.
- 문구는 `TraitCardText.xlsx` 26·27행. 테스트는 카드 12종·엑셀 26행으로 갱신했고 `BossCriticalBonusAddsUpAndRejectsNonPositiveValues`를 추가했다.
- 777 카드 설명의 `{chance}` 뒤에 `%`가 빠져 있던 것을 수정했다(`{chance}% 확률로 …`).
- 확인 상태: 컨테이너에서 런타임 어셈블리 오류 0건, 두 테스트 파일 단독 컴파일 통과. Unity 컴파일·엑셀 가져오기·테스트·Play는 미확인.

### 2026-12-03 · 카드 설명 수치 색상

- `Text_ListDesc` 설명에서 숫자와 뒤따르는 `%`를 연두색으로 표시한다. `TraitCardTextFormatter.HighlightNumbers`가 서식 적용 후 숫자를 `<color>` 태그로 감싸고, `TraitCardSlot.SetDescription`이 그 뒤에 단어별 `<nobr>`를 씌운다. 색은 `TraitCardSlot.numberColor`(기본 #8CE63C).
- 툴팁(`TraitCardTooltip`)은 바꾸지 않았다. `TraitCardCanvasPlayModeTests`는 `<color>` 태그도 제거해 비교하도록 고쳤고 `HighlightNumbersColorsEveryNumberAndItsPercentSign`을 추가했다.
- 확인 상태: 컨테이너에서 런타임 어셈블리 오류 0건. Unity에서 실제 색감은 미확인.

### 2026-12-03 · 골드 카드 수치 색상 다홍색

- 골드 카드는 연두색 수치가 황금 배경에서 잘 안 보인다는 사용자 요청으로 `TraitCardSlot.GoldStyle.numberColor`(기본 #E62D14)를 추가하고 `SetDescription`이 `ShowsGold`에 따라 색을 고른다. 일반 카드는 기존 연두색 그대로. Unity 컴파일·Play 색감 미확인, 커밋 안 함.

### 2026-12-03 · 특성 카드 "돼지 저금통"

- 골드 카드 `trait_card.piggy_bank`를 추가했다. 일반 몬스터 100마리마다 실제 드롭된 기본 젬스톤을 종류별로 모아 10배를 지급하고 다음 묶음을 시작한다. 다른 보상 배율은 적용하지 않는다.
- 누적 진행과 결과 보상은 정산 가능한 전투의 저장 트랜잭션과 영수증에 포함한다. 폐기된 전투는 반영하지 않고 정산 재시도에 중복 지급하지 않는다. 저장 버전은 14이며 이전 버전의 빈 저금통을 지원한다.
- `GemstoneCollectionController`가 돼지 등장·흔들림·방사광과 젬스톤 확산·숫자 도착을 대기열로 재생한다. 재화별 최대 60개, 정확한 정수 분배, 일시정지, 결과창 뒤 정렬을 적용했으며 속도와 범위 등은 Inspector에서 조절한다.
- Unity 카드 정의 EditMode 7개, 진행도 저장 EditMode 28개, 젬스톤 연출 EditMode 27개, 저금통·피버 전투 PlayMode 3개, 정산 저장 PlayMode 1개를 통과했다. 실제 게임 화면에서의 크기·연출·결과창 정렬은 별도 확인이 필요하다.
- 사용자 확인: 777 카드는 개발 중지 상태다. 기존 런타임 설정은 이번 작업에서 변경하지 않았다.

### 2026-12-03 · 777 특성 카드 정식 등록

- 사용자의 결정에 따라 777을 정식 골드 카드로 다시 사용한다. 카드 SO는 이미 Resources의 카드 풀에 등록되어 있어 기존 추첨과 보유 카드 경로를 사용한다.
- 카드 SO와 신규 효과의 기본 발동 확률을 7%에서 7.77%로 변경했다. 일반·보스 전투 시작 시 한 번 판정하며, 성공하면 해당 전투의 치명타 확률이 100%가 된다. 한국어·영어 카드 설명에도 7.77%가 표시된다.
- Unity 카드 정의 EditMode 테스트 7개와 보유 카드의 실제 메인 전투 진입 및 일반·보스 타격을 검증하는 PlayMode 테스트 1개를 통과했다. 런타임 빌드는 오류 0건이다. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다.

### 2026-12-03 · 황금 특성 카드 획득 치트

- App 치트 테이블·컨트롤러와 Main 씬에 `모든 황금 특성 카드 획득` 버튼을 추가했다. Progression에서 현재 Resources 카드 풀의 골드 카드를 중복 없이 보유 목록에 넣고 한 번에 저장한다. 획득한 후보는 교체하며 공개 상태·다른 후보와 포인트를 유지한다. 전투 중 획득 효과는 다음 전투부터 적용된다.
- Unity 치트 메뉴 EditMode 2개, PlayMode 7개 통과. 저장 실패 복구, 반복 사용, 공개 후보 유지 및 재실행 후 저장을 확인했다. 런타임 빌드 오류 0건; 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다.

### 2026-12-03 · 돼지 저금통 임시 테스트 기준

- 연출 테스트를 위해 `CombatRunController.PiggyBankKillThreshold`를 100에서 10으로 임시 변경했다. 카드 설명과 정식 규칙은 100마리를 유지한다. 이전에 저장된 처치 수가 이미 10 이상이면 다음 일반 몬스터 처치 시 기존 저축액을 포함해 지급한다. 테스트 후 상수를 100으로 복원하고 반복 발동 테스트의 기준도 되돌린다.
- Unity 전투 PlayMode 테스트 3개 통과, 런타임 빌드 오류 0건. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다.

### 2026-12-03 · 돼지 저금통 처치 수 SO 설정

- 사용자 정책에 따라 특성 카드 밸런스 수치는 카드 SO Inspector에서 조정하도록 협업 README에 명시했다. 돼지 저금통의 `Piggy Bank > Kill Threshold`와 `Reward Multiplier`를 추가하고 검증·전투 스냅샷·로드아웃·처치와 보상 판정에 연결했다. SO의 현재 값은 테스트용 10마리·보상 10배, 신규 필드 기본값은 정식 기준 100마리·10배다.
- 카드 한·영 설명은 SO 값을 표시하며, 저장 처치 수의 기존 100 미만 상한을 제거해 100보다 큰 기준도 지원한다. 기준을 낮춰 이미 누적 수를 초과했다면 다음 처치에 저축 전체를 지급한다.
- Unity 카드 정의 EditMode 7개, 진행도 저장 EditMode 29개, 저금통 PlayMode 3개 통과. 실제 보유 카드 SO의 3마리·7배 설정이 전투에 적용되는지도 검증했다. 런타임 빌드 오류 0건. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다.

### 2026-12-03 · 행운의 주사위 경험치 정산

- 행운의 주사위를 정산 가능한 전투 종료 시 주사위를 한 번 굴려 당첨되면 최종 경험치를 배율로 지급하도록 변경했다. 기본값은 6면체, 당첨 눈 6, 경험치 6배이며 세 값은 카드 SO의 `Reward Multiplier`에서 조절한다. 젬스톤에는 적용하지 않는다.
- 결과 눈과 성공 여부·배율을 `RunResult`에 고정해 재정산 시 다시 굴리지 않는다. 성공한 결과창에는 카드 주사위 아이콘과 눈·배율 팝업을 표시하고 경험치 아이콘과 숫자를 강조한다. 한국어·영어 카드 설명도 SO의 당첨 눈과 배율을 표시한다.
- Unity EditMode 특성 효과 11개·카드 정의 7개, PlayMode 카드 전투 9개·결과창 14개·피버타임 3개 통과. 런타임 빌드 오류 0건. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다. 실제 플레이에서 결과창 연출의 크기와 배치는 별도 확인이 필요하다.

### 2026-12-03 · 특성 카드 재설정

- 유저 레벨이 오를 때마다 재설정 횟수 1회를 얻는다. 공개된 후보가 있으면 기존 `TraitCard_OpenButton`에 `남은 재설정 : N`을 표시하고, 1회 이상일 때 1회를 소비해 미보유 카드 풀을 다시 뽑아 공개한다. 추가 포인트는 소모하지 않으며 이전 후보도 다시 나올 수 있다.
- `TraitCardProgressData.remainingRerolls`를 버전 15 저장에 포함한다. 이전 저장은 이미 오른 유저 레벨만큼 한 번 지급하고 이후 횟수를 유지한다. 재설정 횟수와 후보는 함께 저장하며 실패 시 이전 상태를 보존한다. 정산 저장 실패나 중복 정산도 기존 롤백·영수증 경로를 사용한다.
- 런타임 및 테스트 어셈블리 .NET 빌드 오류 0건. 별도 실행한 순수 카드 진행 상태 검증에서 횟수 지급·공개 전 차단·저장 실패 복구·재추첨·재로드를 확인했다. Unity EditMode·PlayMode 테스트 실행 및 실제 버튼 배치는 미확인이다. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다.

### 2026-12-03 · 특성 카드 버튼 호버

- Main 씬의 `TraitCard_OpenButton`에 기존 `MenuButtonHoverScale`을 연결했다. 마우스 호버 시 DOTween으로 0.14초에 1.08배 확대하고 포인터 이탈·화면 닫힘 시 원래 크기로 복구한다. 공개·재설정 로직은 변경하지 않았다.
- 씬의 컴포넌트 및 스크립트 참조와 런타임 .NET 빌드 오류 0건을 확인했다. 실제 Unity Play 화면에서 호버 연출은 미확인이다. 협업 검사는 기존 `.DS_Store` 3개 메타 누락으로 실패했다.

### 2026-12-03 · 콘텐츠 튜토리얼 데이터

- 전투·유물·연구·특성·스테이지의 `TutorialContentDefinition` SO를 `Data/Resources/TutorialContents`에 추가했다. 각 SO는 Main의 해당 메뉴 아이콘과 `Tutorial` 테이블의 제목·설명 키를 가진다. 팝업 표시 및 페이지 전환 로직은 아직 연결하지 않았다.
- `Data/Authoring/TutorialText.xlsx`의 `튜토리얼 표시 정보` 시트가 한·영 텍스트 원본이다. 다섯 콘텐츠의 제목을 입력하고 설명은 양쪽 언어 모두 비워 두었다. Unity 에디터에서 저장하면 `TutorialTextWorkbook`이 제목과 빈 설명 키를 테이블에 반영하며, `Tools > Cursor Hunter > Tutorial Text > Apply Excel`로 수동 반영할 수 있다. 빌드 전에도 검증·동기화한다.
- Unity EditMode 튜토리얼 데이터 2개, 특성 카드 7개, 스테이지 엑셀 1개 테스트 통과. Progression Editor .NET 빌드 오류 0건. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다.

### 2026-12-03 · 상단 메뉴 콘텐츠 도움말

- `TopMenu/Menus/Contents_Info`를 누르면 현재 선택한 연구·유물·특성·월드 화면에 대응하는 튜토리얼 SO로 `Popup_Tutorial`의 아이콘과 로컬라이즈된 제목·설명을 채운다. 월드는 기존 스테이지 SO를 사용한다. 설명이 빈 경우 빈칸을 유지하고 언어 변경 시 열린 팝업도 갱신한다.
- `Button_OK`로 닫으며, 다른 메뉴로 전환하거나 상단 메뉴를 벗어나면 팝업을 닫는다. 단일 콘텐츠 팝업에서는 이전 페이지 버튼을 숨긴다.
- Unity PlayMode 테스트에서 실제 버튼 레이캐스트, 네 메뉴의 SO 연결, 빈 설명, 언어 변경 및 팝업 닫기를 확인했다.

### 2026-12-03 · 콘텐츠 도움말 등장 연출

- `ContentTutorialPopup`에서 팝업 패널과 OK 버튼이 열릴 때 원래 크기의 80%에서 0.28초 동안 탄성 있게 확대된다. 배경은 화면 전체를 유지하며, 닫거나 다시 열 때 진행 중인 트윈을 정리하고 원래 크기를 복원한다.
- Unity 콘텐츠 도움말 PlayMode 테스트 1개 통과, 런타임 빌드 오류 0건. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다. 실제 연출의 시각적인 느낌은 별도 Play 확인이 필요하다.

### 2026-12-03 · 콘텐츠 튜토리얼 설명문

- `TutorialText.xlsx`에 전투·유물·연구·특성·스테이지의 한국어 및 영어 설명을 작성하고 Unity Localization 테이블에 반영했다. 실제 게임의 커서 자동 공격, 보상, 연구 선행 조건, 유물 획득, 카드 선택·재설정과 스테이지 해금 규칙을 안내한다.
- Unity 튜토리얼 데이터 EditMode 2개와 상단 메뉴 팝업 PlayMode 1개가 통과했다. 실제 Play 화면에서 영문 연구·특성 팝업의 문단 배치를 확인했다. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다.

### 2026-12-03 · 튜토리얼 팝업 가독성

- `ContentTutorialPopup`의 제목과 설명을 흰색으로 표시하고, 수치에는 특성 카드와 같은 연두색 `#8CE63C`을 적용한다. 영어로 표기된 one부터 ten까지의 수량도 강조하며 엑셀 원문은 유지한다.
- Unity 콘텐츠 도움말 PlayMode 테스트 1개에서 본문·숫자의 실제 TMP 문자 색상과 메뉴·언어 전환을 확인했다. 런타임 빌드 오류 0건. 협업 검사는 기존 `.DS_Store` 3개의 meta 누락으로 실패했다.

### 2026-12-04 · 특성 카드와 master 병합

- `Feature-TraitCard`에 master v0.0.9의 연구 맵·전투 밸런스와 특성 카드의 폭발·피버·저금통·콘텐츠 안내를 통합했다. 저장 v15에서 무지개 깃털과 저금통을 함께 보존하고, 유물과 피버의 보상 배율을 결합했다.
- Main 씬은 새 연구 맵과 콘텐츠 안내 UI를 유지했다. 폰트는 커밋된 동적 다중 아틀라스 설정을 유지했다. 실제 게임 화면과 글꼴은 수동 확인이 남았다.
- 격리된 Unity 6000.3.13f1에서 EditMode 382개 통과·15개 건너뜀, 관련 PlayMode 26개 통과. 전체 PlayMode 최초 검사 197개 중 41개 실패했고 동일 조건의 병합 전 master는 182개 중 52개 실패했다. 공통 실패 39개는 기존 테스트 상태이며, 병합에서 추가된 2개는 수정 후 선택 검사에서 통과했다. 전체 PlayMode 재실행은 하지 않았다.
- 협업 검증은 기존 .DS_Store를 제외한 복사본에서 통과했고, 게임 데이터 검증 오류는 병합 전 master에서도 동일하게 발생했다. Python 번역 검증 및 관련 테스트는 통과했다.

### 2026-12-08 · 다이아 특성 카드 천리안

- 독립된 다이아 등급 `trait_card.farsight`를 추가했다. 요청한 눈 아이콘과 한·영 설명을 연결하고, 기존 둥근 카드의 얼음색 바탕·청록색 반짝임과 보유 아이콘·툴팁을 적용했다. 공개 전에는 다른 등급과 같은 뒷면을 쓴다.
- 개별 카드의 추첨 가중치는 일반:골드:다이아 16:4:1이다. 천리안은 일반·보스 전투에서 커서 반경을 항상 100% 증가시키며, 이글 아이와 활성 증가율을 더한다. 각각 +100%일 때 반경은 연구·유물이 반영된 값의 3배, 이글 아이 종료 후 2배다. SO에서 증가율을 조절하고 다음 런에 반영한다.
- 격리된 Unity 6000.3.13f1에서 관련 EditMode 30개와 PlayMode 21개 통과. Main 전투의 실제 커서 스케일, 카드 공개·선택·보유 툴팁, 기존 보유·후보 보존을 검증하고 1920×1080 게임 화면을 렌더링해 확인했다. 엑셀 수식 검증과 `.DS_Store`를 제외한 복사본의 협업 검증이 통과했다. 원본 협업 검증은 기존 `.DS_Store` 3개의 meta 누락으로 실패한다.

### 2026-12-08 · 다이아 카드 재설정 테스트 치트

- `=` 치트 메뉴에 다음 특성카드 재설정에서 미보유 다이아 카드 한 장을 보장하는 버튼을 추가했다. 예약은 현재 세션에서 한 번만 적용하며 일반 공개·카드 보유 상태는 바꾸지 않는다. 재설정 실패 시 예약과 기존 후보·횟수를 유지하고, 재설정 성공 시 정상적으로 횟수를 소비하고 후보를 저장한다. 다이아를 모두 보유하면 안내를 표시한다.
- 격리된 Unity 6000.3.13f1에서 치트 씬·카드 진행도 EditMode 20개와 치트·카드 UI·저장 PlayMode 16개가 통과했다. 새 버튼 레이캐스트와 문구 넘침, 공개 전 예약, 저장 실패 후 재시도, 일회성 적용과 이미 보유한 경우를 확인했다. 협업 검사는 기존 `.DS_Store`를 제외한 복사본에서 통과했다.

### 2026-12-08 · 등급별 카드 공개 연출

- 일반 카드의 기존 뒤집기를 유지하고 골드는 앞면 공개에 금빛 섬광과 확대·안착을 추가했다. 다이아는 청록빛 예고, 느린 회전과 옆면 정지, 더 긴 섬광으로 공개하며 연출이 끝날 때까지 다음 카드가 기다린다. 공급사 카드 이펙트에서 만든 기존 아틀라스를 재사용하며 효과음과 전역 시간 배율 변경은 없다.
- 격리된 Unity 6000.3.13f1에서 관련 PlayMode 22개와 EditMode 20개가 통과했고, 시간 설정 보완 후 주요 PlayMode 검사도 다시 통과했다. 다이아가 첫째·둘째 카드일 때 후속 카드 대기, 메뉴 전환 시 연출 정리, 특성 재설정·저장·치트와 일시정지 상태를 확인했다. 실제 Main 화면의 공개 과정을 렌더링해 시각적으로 확인했다. 협업 검사는 기존 `.DS_Store` 3개를 제외한 복사본에서 통과했다.

### 2026-12-08 · 다이아 공개 방사형 효과 강화

- 다이아 앞면이 나타나는 순간 카드 중심에서 16방향 청록빛 광선과 결정, 확산 고리가 약 0.85초 동안 퍼진다. 제공 에셋의 `light2_white.png` 중심 빛을 사용하고 광선·결정은 하나의 UI 메시로 그린다. 별도 정렬 캔버스로 옆 카드 위까지 표시하며 UI 입력은 가로채지 않는다. 기존 다이아 공개 속도와 다음 카드 대기, 골드·일반 연출 및 무음 설정을 유지한다.
- 격리된 Unity 6000.3.13f1에서 관련 PlayMode 22개와 EditMode 20개 통과. 앞면 교체 시점, 빛의 방사 확장, 다이아 외 등급 제외, 메뉴 이동 중 효과 정리와 카드 저장·치트 동작을 확인했다. 실제 Main 화면을 렌더링해 시각적으로 확인했다. 협업 검사는 기존 `.DS_Store` 3개를 제외한 복사본에서 통과했다.

## 2026-12-08 — 효과음 구조 전환

- 기존 효과음 합성 및 젬 수집 WAV를 제거하고 전투·특성·젬·결과 효과음 요청을 공통 Audio 카탈로그와 고정 크기 재생 풀로 연결했다. 카탈로그는 음원 미지정 상태다. 배경음악은 유지한다.
- 경로: `Assets/CursorHunter/Audio`, App/Combat/Progression 오디오 호출부, `docs/collaboration/sound-effects.md`.
- 검증: 협업 경계·메타 검사 통과. Unity 테스트: 효과음 풀 2건, 결과 화면 2건, 벼락 3건, 토네이도 2건, 젬 수집 27건 통과.

## 2026-12-08 — Stable Audio 3 실행 환경 확인

- Agent Audio 로컬 MLX / Stable Audio 3 Medium으로 3초 시험 WAV를 생성했다. 게임 카탈로그에는 연결하지 않았다.
- 44.1 kHz 스테레오, 무음 아님을 확인했다. 완성 음원은 개별 청취·피크 및 루프 검증 후 카탈로그에 연결한다. 절차는 `docs/collaboration/sound-effects.md`에 기록했다.

## 2026-12-08 — 특성 카드 효과음

- Stable Audio 3 Medium으로 특성 카드 뒤집기·골드·다이아 공개·선택·재추첨·저장 오류 6종을 생성하고 `Audio/Clips/Trait`와 공통 카탈로그에 연결했다.
- 각 카드의 애니메이션 및 성공·오류 시점에 재생하고 화면 종료·취소 시 소리를 정지한다. 기존 비특성 카탈로그 슬롯과 배경음악은 유지한다.
- Unity Play Mode: 특성 카드 화면 회귀 7건, 소리 타이밍·취소·재추첨·선택 2건 통과. 실제 청취 및 배경음악과의 최종 음량 평가는 남았다.

- 2026-12-08: Stable Audio 3 Medium으로 전투 1차 효과음 7종을 생성하여 공통 풀과 피격·치명타·처치·젬·낙뢰·레이저·보스 판정에 연결했다. 소리별 제한과 전투 일시정지를 적용했다. 격리된 Unity 6000.3.13f1 Play Mode에서 전투 오디오·벼락 8개, 레이저·공유 오디오 풀 회귀 3개 테스트를 통과했고 협업 검증도 통과했다. 음색과 최종 믹스는 청취 검토가 필요하다.

- 2026-12-08: 기존 비전투 배경음악과 재생 경로를 폐기하고 빈 강화·일반 전투·보스 전투 음악 카탈로그 및 단일 재사용 채널을 준비했다. 격리된 Unity Play Mode에서 음악·효과음 풀 및 실제 화면 전환 6개 테스트와 협업 검증을 통과했다. 추가 실행한 기존 StarterResearchLeadsToCombatSettlementAndTheNextProductionUpgrade는 음악 확인 전 단계에서 새 프로필의 전투 시작이 불가능하다는 오래된 기대값으로 실패했다. 상세는 music.md를 참고한다.

- 2026-12-08: 기존 전투 소리의 타격감 부족 피드백으로 Stable Audio 3 Medium 7종을 새로 생성하고 CombatV2 카탈로그로 교체, 피격·스킬 상대 음량을 조정했다. 초판은 보관한다. 격리된 Unity Play Mode 전투 오디오·벼락·레이저·공통 풀 11개 테스트와 협업 검증을 통과했다. 실제 청취 및 믹스 평가가 필요하다.

- 2026-12-08: 커서 공격의 일반·치명타·처치 타격음을 CombatHit으로 통일했다. 처치음은 별도 유지하며 스킬 피해의 치명타음도 유지한다. 격리된 Unity Play Mode 전투 오디오·벼락·레이저 11개 테스트와 협업 검증을 통과했다.

- 2026-12-08: 젬 수집·벼락·레이저 효과음을 금화·부드러운 전기·짧은 음높이 변화 방향으로 재제작하고 벼락 재생 음량을 낮췄다. 일반 몬스터 처치 재생을 차단하고 보스 처치음과 커서 타격음은 유지한다. 격리된 Unity Play Mode 전투 오디오·벼락·레이저·공통 풀 14개 테스트와 협업 검증을 통과했다. 실제 청취와 음량 확인이 필요하다.

- 2026-12-08: 저장한 Stable Audio 3 지침에 따라 기존 전투음 6종을 새로 제작하여 CombatRefresh 카탈로그로 연결했다. 기존 음원·재생 정책·BGM 무음은 유지한다. 격리된 Unity Play Mode 전투 오디오·벼락·레이저·공통 풀 14개 테스트와 협업 검증을 통과했다. 실제 청취 및 게임 내 믹스 확인은 남았다.

- 2026-12-08: 저장된 Stable Audio 3 기준으로 토네이도·헤드샷·화염 배기·마력 구체·베이비 드래곤의 단발 효과음 5종을 생성하고 CombatSkills 카탈로그에 연결했다. 스킬별 생성·폭발·실제 피해 시점에 재생하며, 마력 구체와 드래곤의 명중음은 일반 피격음과 중복되지 않는다. 기존 치명타음은 유지하고 토네이도 지속 루프는 추가하지 않았다. 격리된 Unity 6000.3.13f1 Play Mode 관련 28개 테스트 통과. 생성 음색과 실제 믹스는 청취 평가가 필요하며, 헤드샷 원본에는 최대치에 닿은 샘플 한 개가 있다.

- 2026-12-08: 스킬 치명타도 일반 커서 타격과 동일한 CombatHit 음원·음량·재생 제한을 사용하도록 통일하고 별도 CombatCritical 카탈로그 연결을 비웠다. 전용 명중음이 있는 스킬의 치명타에는 전용음과 CombatHit을 함께 재생하며 일반 몬스터 처치음은 유지하지 않는다. 격리된 Unity 6000.3.13f1 Play Mode 관련 29개 테스트와 협업 검증 통과.

### 2026-12-08 · 펫 영입과 용의 알

- 스탯 화면의 펫 탭에서 일곱 동료를 둘러본다. 처음 여섯 종의 순차 구매와 장착은 연구 지갑과 같은 저장에 기록한다. 펫별 가격, 공격력, 공격 간격은 [펫 영입과 동행](../pet-raising-design.md)에 있다.
- 일반 연구 전체를 마스터하면 용의 알 연구가 열린다. 일반 필드에서 알을 깨면 그 자리에서 베이비 드래곤이 동행하며 다음 전투부터 알은 등장하지 않는다. 저장 v16은 기존 연구 배치를 보존한다.
- 별도 프로필의 Unity 6000.3.13f1에서 관련 EditMode 42개와 PlayMode 18개가 통과했다. 실제 Main 씬에서 구매·재선택·근접 타격, 필드 재진입, 부화 후 재접속을 확인했다. 가격과 공격 수치의 180분 플레이 균형은 실측 항목으로 남아 있다.

### 2026-12-08 · 펫 화면 구매 표시

- 성장 UI의 `PetCollectionScreen`에서 펫을 공통 배경 위에 직접 표시한다. 전환 화살표와 구매 버튼은 글자 색으로 입력 상태를 구분한다. 젬스톤 한두 종류는 구매 문구 옆에, 세 종류 이상은 같은 버튼 안에 줄을 나눠 표시한다.
- Unity PlayMode에서 가격 클릭, 잔액 부족, 여섯 종의 실제 차감과 동행, 베이비 드래곤의 알 연구 경로를 확인했다. 관련 테스트 3개가 통과했고 1600×900과 1024×768에서 가격 표시를 확인했다.

### 2026-12-09 · 펫 구매 버튼과 부유 연출

- 펫 능력치 패널 하단의 입체 버튼에 필요한 젬스톤 아이콘과 수량만 표시한다. 가격은 최대 두 줄로 정렬하고, 구매할 수 있을 때 버튼을 민트색으로 강조한다.
- 미리보기에서는 펫이 2.4초 주기로 오르내린다. 지면에 고정된 그림자는 펫이 올라갈수록 작고 옅어진다.
- Unity 6000.3.13f1에서 관련 PlayMode 테스트 4개가 통과했다. 실제 화면에서 토끼의 한 주기와 불사조의 여섯 가지 가격을 확인했다. 협업 검사는 기존 `.DS_Store` 3개를 제외한 복제본에서 통과했다.

### 2026-12-09 · 미보유 펫 실루엣

- 펫 탭에서 미보유 펫과 부화 전 베이비 드래곤은 검은 실루엣으로 보인다. 보유한 펫으로 이동하면 해당 펫이 바로 동행하고, 미보유 펫을 둘러보는 동안에는 이전 동행이 유지된다.
- Unity PlayMode에서 여섯 종의 구매 전후, 화살표 전환, 베이비 드래곤의 부화 전후를 확인했다. 꼬마손의 구매 전후 화면도 대조했다.

### 2026-12-10 · Progression · 연구 팝업과 용의 알

- `ResearchTestMap`은 젬스톤 가격과 연구 단계를 별도 줄에 표시한다. `ResearchEffectCalculator`는 현재 연구 수치와 한 단계 구매 후 수치를 계산한다.
- `DragonEggResearchNode`는 가장 오른쪽 공격력 연구 옆에 가로와 세로가 각각 3배인 프레임을 사용한다. 일반 연구를 마치면 알이 보이고, `TraitScreenController.Pets`에서 상점 펫 6종을 모두 보유해야 알 연구와 필드 부화가 가능하다.
- 용의 알 연구와 일반 필드가 `BabyDragon.asset`의 파란색 `Item_Egg_03_03` 스프라이트를 함께 사용한다.
- Unity 6000.3.13f1의 별도 프로필에서 PlayMode 검증 7건이 통과했다. 연구 146개를 176회 구매하며 수치 비교 대상 161회의 미리보기와 실제 결과를 대조했다. 실행 중인 편집기에서도 저장된 Main 씬을 다시 열고 토끼 아이콘으로 펫 탭에 진입했다.

### 2026-12-10 · Progression · 펫 미리보기

- Main 씬의 펫 탭에서만 `PetPreview` 머티리얼로 확대된 실루엣의 경계를 매끄럽게 표시한다. 전투에 사용하는 Spine 원본은 유지했다.
- `PetCollectionScreen`은 자세를 적용한 직후 원본 그림자를 숨긴다. 바닥에 고정한 그림자 하나의 폭과 농도는 펫 하단과 지면 사이 거리에 맞춰 바뀐다.
- 별도 프로필의 PlayMode 테스트 3건과 렌더링 확인 1건이 통과했다. 펫 7종의 1,416프레임에서 자세 초기화와 탭 재진입을 포함해 중복 그림자가 없었다. 편집기 4K 게임 뷰에서도 토끼를 확인했다.

### 2026-12-10 · Progression · 펫 구매 연출

- 유물 정산과 펫 상점이 `DiscoveryCelebration`을 공유한다. 새 펫 구매가 저장되면 원래 색의 펫과 이름을 표시하고, 확인을 누르면 연출만 닫는다.
- 별도 프로필에서 PlayMode 테스트 6건과 화면 검증 1건이 통과했다. 상점 펫 6종의 구매, 연출 중 확인, 잔액과 동행 유지, 유물 정산을 확인했다.

### 2026-12-10 · Progression · 펫 정보와 용의 알 연결선

- `PetCollectionScreen`은 보유 펫에 능력치만, 다음 영입 대상에 가격까지 표시한다. 잠긴 펫은 이름을 `XXX`로 가리고 유물 자물쇠를 쓴다. `DragonEggResearchNode`는 맨 오른쪽 공격력 연구와 연결되며 잠긴 알의 문구를 숨긴다.
- 별도 프로필의 PlayMode 테스트 6건과 화면 검증 1건이 통과했다. 펫 7종의 2,143프레임에서 이름과 대기 동작 사이에 여백을 확인했다. 구매 연출에서도 이름은 펫 위에 따로 표시된다.

### 2026-12-14 · App / Combat / Progression · 펫 성장과 토벌 진행

- 펫 탭과 전투는 같은 펫 정의의 대상 수와 이동속도를 읽는다. 펫의 치명타는 플레이어 판정을 따른다. 월드 개방과 보스 정산은 금색 훈장으로 표시한 보스 포인트를 쓴다. 저장 형식 v17은 기존 월드와 특성을 유지하고 보스 진행도에 맞춰 잔액을 이관한다.
- 용의 알 연구는 일반 연구와 펫 6종을 마친 뒤 결제한다. 다음 일반전은 알 단독 전투다. 부화 정산은 드래곤 동행과 20단계 개방을 함께 저장한다. 단계별 체력과 보상은 보스 정의에서, 가격과 진행 시간 가정은 [수치표](../v0.0.11-progression-design.md)에서 확인한다.
- Unity 6000.3.13f1에서 관련 EditMode 127건, PlayMode 76건이 통과했다. 별도 프로필의 Main 씬에서 1~20단계 첫 승 및 재토벌, 부화와 저장 재시도를 검증했다. 펫 검사는 4:3, 16:10, 16:9, 21:9 화면비의 알 크기·타격 영역 검증을 추가한 뒤 다시 통과했다. 우주 개방부터 알 결제까지 25.3분은 계산값이다. 새 프로필에서 180분 연속 플레이 검증은 남아 있다.

## 2026-12-14 · v0.0.11(dong) 성장 속도와 첫 토벌 보상 조정

- 펫 7종의 기본 피해와 속도, 유료 6종 가격을 상향했다. 연구 맵과 Main에서 55개 노드의 비용 70건을 동기화했다. 두 일반전을 완료하면 다음 일반전 첫 몬스터에 미보유 유물 1종을 균등 추첨한다. v17의 `completedIntroFields`를 보상과 함께 저장한다.
- 보스는 첫 토벌만 허용한다. 도전 시점에 생산할 수 있는 젬만 지급하며, 단계마다 보스 포인트 1점을 준다. 실패 후 재도전은 유지한다. 월드·튜토리얼·결과 번역 원본을 맞추고 한글 어절 및 수치와 단위의 개행을 처리했다.
- Unity 6000.3.13f1 격리 프로젝트에서 EditMode 147건과 PlayMode 85건이 통과했다. 연구 우선 경로의 각 단계 프로필로 20종을 3회씩 시험해 처치 시간과 지갑·훈장을 대조했다. [계산 근거와 수치표](../v0.0.11-progression-design.md)를 참고한다. 실제 180분 연속 플레이는 CHK11-05에 남겼다.

## 2026-12-14 · v0.0.11(dong) 직접 플레이 피드백과 다음 개발 계획

- 성장·전투 공동 기획. 사용자 실측 40분의 기준은 모든 연구와 19단계 처치 및 알 파괴다. 같은 범위의 180분을 목표로 [6단계 계획](../v0.0.11-rebalance-plan.md), [plans.md](../../plans.md), [checkList.md](../../checkList.md)에 요청 22건과 검증 조건을 정리했다. 이전 수치표는 변경 전 기준으로 구분한다.
- 저금통은 보유 후 누적 10회, 각 판의 일반 몬스터 처치 수는 0부터 시작한다. 알 전투는 동행 펫과 약 25초를 목표로 한다. 20단계 도전은 부화와 분리하고 최종 펫 수령은 알 파괴 후 영입 버튼에서 진행하는 계획이다.
- 문서 범위와 링크, 체력·보상안 9종의 증가율, 특성 14종의 필요 포인트, 협업 구조 검사를 확인했다. 이번 단계는 기획만 진행했으며 Unity에서 새 동작을 구현하거나 플레이 검증하지 않았다.

## 2026-12-14 · v0.0.11(dong) 성장 재조정과 드래곤 영입

- 성장·전투 공동 작업. `TraitProgressionStore` v18, `TraitCardCombatLoadout`과 정산에서 저금통의 프로필 누적 지급 10회와 판별 100마리 조건을 분리했다. `MonsterEconomy`, 게임 데이터 v7, 연구 맵과 Main, 레벨·유물·보스 보상을 조정했다. 이전 기본 체력과 같은 값만 새 체력으로 이관한다.
- `CombatRunController`와 `TraitScreenController`에서 알 파괴, 일반 정산, 무료 영입, 크레딧을 나눴다. 19단계 토벌 후 드래곤 영입 전에 20단계에 진입할 수 있다. `PetCollectionScreen`, `ProgressionTopMenu`와 `CompactAmount`에서 잠금·가격·전구·수량 표시를 정리했다.
- Unity 6000.3.13f1 격리 실행에서 관련 EditMode 221건과 PlayMode 109건 및 별도 측정 2건이 통과했다. 알 25.3초, 드래곤 동행 시 20단계 19.3~20.1초(특성·유물 없음)다. [검증과 72경로 추정](../v0.0.11-rebalance-validation.md)에 조건을 기록했다. 새 프로필 3시간 실측과 플레이어 빌드 확인은 [체크리스트](../../checkList.md)에 남겼다.

## 2026-12-15 · v0.0.11(dong) 두 번째 완주 이후 조정

- 성장·UI 작업. `ProgressionTopMenu`, `PetCollectionScreen`, 월드와 알 연구 표시, 저금통 설명을 정리했다. [연구 지도 HTML](../previews/research-map.html)은 배치 검토용이다. 게임의 좌표와 선행 조건은 유지하고 가격만 조정했다.
- 전투·경제 작업. `CombatRunController`, `DragonRaidVisual`, `MonsterEconomy`, `TraitProgressionStore` v19와 게임 데이터 v8에 펫 이동과 전투력, 보스 연출, 20단계 고정 지급, 체력·보상·경험치·유물 조정을 반영했다. [두 번째 완주 이후 조정](../v0.0.11-playthrough2.md)에 수치와 조건을 정리했다.
- Unity 6000.3.13f1 격리 실행에서 관련 EditMode 228건, PlayMode 121건과 별도 측정 2건이 통과했다. 20단계 세 차례 토벌의 실지급액은 각 젬스톤 999,000개였다. 108개 계산 경로와 실제 플레이에 차이가 있어 새 프로필 완주, 유물 수급, 플레이어 빌드 검수를 [체크리스트](../../checkList.md)에 남겼다.

## 2026-12-15 · v0.0.11(dong) 연구 노드 위치 비교

- 성장 기획 검토용 [HTML](../previews/research-layout.html)과 [비교 조건](../v0.0.11-playthrough2.md#연구-배치-시안)을 추가했다. 중앙 직선 유지안과 가로 확장안 모두 위치만 달라진다. 실제 게임 맵과 UI는 변경하지 않았다.
- 격리한 Unity Main 씬의 원래 노드 146개 좌표와 연구 맵의 선행 관계 151개를 대조했다. 두 안에서 노드 겹침과 무관한 경로의 교차를 검사하고 Chrome에서 배치 전환·이동·확대·노드 선택을 확인했다.

## 2026-12-15 · v0.0.11(dong) 테스트 메뉴와 전투 표시

- App과 Progression의 [테스트 메뉴](cheat-testing.md)에 현재 맵 전체 연구와 20단계 토벌을 추가했다. 용의 알은 따로 연구한다. 토벌 기록의 미수령 포인트만 지급하며 진행 중인 레이드에서는 버튼을 비활성화한다. 치트 테이블과 Main의 버튼 연결은 11개다.
- 보스전 중도 포기 문구를 숨겼다. 기존 전구의 가로·세로는 각 탭 아이콘의 75%로 맞췄다. Combat의 데미지 표시는 기존 치명타 모양과 일반 공격 윤곽을 복원했다. 일반 공격 글자 내부와 단위는 흰색이다.
- Unity 6000.3.13f1 격리 사본으로 Main 치트 검증, macOS 플레이어 스크립트 컴파일과 관련 EditMode 15건, PlayMode 32건을 통과했다. 실제 플레이어의 해상도별 점검은 [체크리스트](../../checkList.md)에 남아 있다.
- 후속 요청으로 다섯 탭의 전구를 기존 크기의 1/3로 줄였다. 현재 가로와 세로는 탭 아이콘의 25%다. 기존 Unity 측정값에 새 배율을 적용해 48×48에서 16×16으로 바뀌는 것을 확인했다.
- 전구 크기를 16×16에서 32×32로 키웠다. 현재 다섯 탭 모두 카테고리 아이콘의 50% 크기다. Unity PlayMode 검사 3건을 통과했고 1600×900, 1920×1080, 2560×1440에서 우측 상단 표시를 확인했다.

## 2026-12-15 · v0.0.11(dong) 타이틀 및 성장 기능 통합

- #35의 타이틀, 해상도 설정, 한영 문자열 표를 성장 화면과 통합했다. Main 씬에서 양쪽의 오브젝트를 대조해 월드 버튼, 다섯 탭의 전구와 테스트 메뉴 연결을 유지했다. 보스 20단계는 베이비 드래곤이다.
- 비용과 보유액의 축약 표기가 같을 때는 정확한 금액이 보이는지 확인했다. 긴 수치 비교창의 확장 검사는 축약되지 않는 퍼센트 값으로 수행한다.
- Unity 6000.3.13f1 격리 사본에서 관련 EditMode 126건, PlayMode 39건과 Main 테스트 메뉴 검증을 통과했다. macOS 플레이어 스크립트 48개 어셈블리의 컴파일을 확인했다. 전체 빌드와 완주 시간 실측은 [남은 검증](../../checkList.md)에서 계속 관리한다.

## 2026-12-22 · 전투 중 특성 포인트 획득 표시

- App 전투 HUD 담당. Main 씬의 `ExpSlider` 아래에 `TraitPointPopup.prefab`을 비활성 상태로 배치했다. `PlayerExperiencePresenter`가 전투 중 레벨 상승을 감지하면 `TraitPointPopup`이 같은 책과 `+1`을 한 레벨당 한 번씩 표시한다. 기존 경험치·특성 포인트 정산 방식은 유지했다.
- Unity 6000.3.13f1에서 `PlayerExperiencePresenterPlayModeTests`와 레벨 치트 2건, 임시 전투 화면 검증까지 Play Mode 4건을 통과했다. 4K 화면에서 슬라이더 위로 떠오른 책과 숫자의 위치를 확인했다.

## 2026-12-22 · 몬스터별 펫 공격 설정

- Data의 `MonsterDefinition`에 **펫 공격 가능**을 추가했다. 특성 폭탄과 보물상자에서만 껐다. App과 Contracts는 전투 수치를 보정할 때 설정을 유지하고, Combat은 대상 탐색과 타격 시점에 검사한다. 커서·자동 스킬·특성 폭발·화염 지대는 기존 규칙을 따른다.
- Unity 6000.3.13f1에서 Edit Mode 15건과 Play Mode 23건을 통과했다. 폭탄 체력과 도화선, 다중 타격 대상 수, 공격 준비 중 대상 재사용, 커서 타격, 보스와 용의 알 전투를 확인했다.

## 2026-12-22 · 보스전 특성 보물상자 제외

- Combat이 전투 준비 시점의 전투 유형으로 특성 상자 목록을 결정한다. 일반 전투에서만 상자를 생성하며, 모든 보스전의 생성 목록과 젬스톤 HUD에서 상자를 제외한다. 보스 토벌 보상 계산은 유지했다. 한국어와 영어 카드 설명 및 인스펙터 안내도 수정했다.
- Unity 6000.3.13f1에서 Edit Mode 19건, Play Mode 27건을 통과했다. 등장 확률 100%로 1~20단계 보스전의 생성 목록을 검사하고, Main 씬에서 1단계 보스의 상자 미생성·가넷·경험치, 일반전의 상자 생성과 보상, 한영 카드 설명을 확인했다. 테스트에서 언어 복원 완료를 기다리고 폭탄 체력을 정확히 맞추는 검사에서만 치명타를 껐다.

## 2026-12-22 · 효과음 종류별 중복 재생 제한 해제

- Audio의 효과음별 최소 재생 간격과 동시 재생 수 제한을 제거했다. 24개 공유 채널, 우선순위, 반복음 보호와 음량 조절은 유지한다. 젬은 같은 프레임에 여러 개가 도착해도 각각 효과음을 요청한다. 전투 ID가 없는 젬 미리보기에서도 대기 중인 젬이 출발하도록 수정했다.
- Unity 6000.3.13f1에서 Edit Mode 27건과 Play Mode 20건을 통과했다. 동일 효과음 24개 동시 재생, 우선순위 교체, 음량, 일시정지와 재개, 젬 도착, 커서와 스킬 다중 적중, 토네이도 바람 공유 및 UI 재생을 확인했다. 음원은 바꾸지 않았고 실제 전투에서 여러 효과음이 겹칠 때의 음량과 왜곡은 청취하지 않았다.

## 2026-12-22 · 커서 타격음 동시 재생 상한

- 커서의 일반·치명·처치 타격음만 기본 8개로 제한했다. `SoundCatalog.asset`의 **커서 타격음** 슬라이더에서 1~24개로 변경할 수 있다. 다음 요청부터 새 상한을 확인하고 나머지 효과음과 전체 24개 공유 채널의 우선순위는 유지한다.
- Unity 6000.3.13f1에서 Play Mode 22건을 통과했다. 기본 설정으로 9마리를 동시에 타격해 9마리 모두 피해를 받고 타격음 8개가 재생되는지 확인했다. 재생 중 상한 변경, 일시정지 및 채널 재사용과 다른 효과음도 검사했다. 실제 전투 믹스는 청취하지 않았다.

## 2026-12-22 · 해변 모래 지형과 우주 전용 배경

- 해변에서 얕은 물과 흰 물결을 제거하고 같은 프리팹으로 스테이지 미리보기를 다시 촬영했다. 야자수를 포함한 장식 31개와 전투 경계는 유지했다.
- Main의 우주 스테이지에만 `IsometricStarfield.mat`을 연결했다. 구름 4개를 숨기고 기존 하늘 렌더러 하나로 별·성운·고리 행성·유성을 표시한다. 맵 경계 테스트에서는 실제 마우스 위치에 관계없이 가상 커서를 필드 중앙에 활성화한다.
- Unity 6000.3.13f1의 Play Mode 테스트 5건과 임시 카메라·일시정지 검사 1건을 통과했다. 일반전·보스전·재도전과 씬 재진입, 우주에서 숲으로 전환 시 구름 복원, 일시정지·재개 시 배경 시간 정지·진행을 확인했다. 전투 카메라로 해변과 우주를 확인하고 우주 배경은 16:9와 21:9로 렌더링했다.

## 2026-12-22 · 모든 월드맵 해금 치트

- `=` 메뉴의 모든 보스 처치 오른쪽에 `모든 월드맵 해금` 버튼을 배치했다. `unlock_all_worlds`는 월드 목록에서 잠긴 월드만 한 번에 저장하고 현재 선택과 보스 포인트·토벌 기록을 유지한다. 일반 구매 조건은 그대로다.
- Unity 6000.3.13f1에서 Main 치트 연결 검사와 Edit Mode 2건, Play Mode 14건을 통과했다. 보스 포인트 0점·토벌 2단계인 테스트 프로필로 우주 해금, 열린 월드 화면 갱신, 중복 클릭, 저장 실패 복구와 재접속 후 선택을 검증했다. 테스트 전후 에디터의 진행도 저장값이 같은지 확인했다.

## 2026-12-22 · v0.0.12(dong) 시작 잔액

- 성장·데이터 담당. `game-data.en.json`, `Main.unity`, `TraitScreenController`의 시작 잔액을 6종 모두 0개로 맞췄다. 이전 밸런스 패치에 남은 가넷 245개가 재지급되지 않게 했으며, 기존 프로필은 저장된 보유량을 유지한다.
- Unity 6000.3.13f1에서 최초 실행·초기화·재실행·연구 구매 관련 PlayMode 10건이 통과했다. 격리 사본에서 새 프로필로 연구 없이 숲의 그루터기를 기본 공격으로 처치하고 가넷 8개를 정산받았다. 전투 데이터 검사에서 남은 항목은 [체크리스트](../../checkList.md)에서 관리한다.

## 2026-12-22 · v0.0.12(dong) 일반전 정산과 연구 비용

- 성장·전투·UI 담당. `ResearchMap_v5`와 `Main.unity`의 146개 배치와 176단계를 대조했다. [그루터기 가격](../../Assets/CursorHunter/Progression/ResearchPrototype/README.md#main-연구-비용-v0012)을 내리고 토파즈가 들어가는 157단계의 총비용을 19,188,360개에서 14,391,205개로 낮췄다. 구매 기록에 쓰는 배치 식별값은 유지했다.
- `TraitCardDefinition`, `CombatRunController`, `RunResult`, `GemstoneCollectionController`가 [일반전 저금통 정산](contracts.md#저금통과-성장-저장-2026-12-22)을 처리한다. 777은 일반전 시작 시 한 번 판정하고, 트리플 크리티컬은 골드 등급이다. `TraitCardText.xlsx`와 `StageText.xlsx` 및 한국어·영어 표를 동기화했다.
- 일반 몬스터가 들고 있는 유물을 1.5배, 동행 펫을 1.7배로 확대했다. `WorldStageScreen`은 숲에 ‘효과없음’을 표시한다. `BattleResultPresentation`에서 첫 토벌 훈장과 포인트를 맨 위에 표시하며 1280×720에서 최종 보스의 6종 젬, 경험치와 함께 확인했다.
- Unity 6000.3.13f1 격리 사본에서 EditMode 111건, PlayMode 59건이 통과했다. macOS 플레이어 스크립트 48개 어셈블리를 컴파일했고 연구 맵 원본·씬·저장 검증값이 일치했다. 전투 정보 검사에서 이전과 동일한 20개 항목이 남았다.
- `python3 -B tools/check_v11_balance.py --matrix --seed 11 --efficiency 1 --downtime 6`에서 연구 우선, 처치율 100%, 판 사이 6초로 가정한 알 파괴 시점은 저금통 조기 획득 169.7분, 후반 획득 278.7분, 미획득 300.9분이었다. 실제 완주 시간과 빌드별 화면 확인은 [체크리스트](../../checkList.md)에서 관리한다.

## 2026-12-22 · v0.0.12(dong) 저금통, 토파즈와 보스 외형

- 전투·성장·UI 담당. [저금통](trait-card-design.md#돼지-저금통-세부-규칙)은 일반전 한 판에 100마리 이상 처치 시 종류별 젬의 50%를 한 번 추가 지급한다. 프로필당 10회 한도와 저장 실패 복구, 터지는 순간의 완료 팝업을 검증했다. 무제한 버전에서 기록하지 않은 지급분은 소급하지 않는다.
- [연구 맵](../../Assets/CursorHunter/Progression/ResearchPrototype/README.md#main-연구-비용-v0012)에서 토파즈 157개 가격을 직전 버전과 비교했다. 초반 25단계는 그대로이며 가면유령 해금부터 132단계는 2/3로 줄었다. 여왕벌·독버섯 보상은 기존의 4/3이다. [유물](../relic-drop-design.md) 무작위 등장 확률은 전 월드에서 20% 내렸으며 세 번째 일반전은 기존대로다.
- `BossNames.xlsx`와 보스 정의를 대조했다. 눈요정·판도라 상자는 연구와 같은 외형을 쓰고, 4단계와 17단계는 각각 갑옷병사와 골렘으로 표시한다. 15단계의 영문명은 Venom Spider로 맞췄다.
- Unity 6000.3.13f1 격리 검증에서 EditMode 165건과 PlayMode 69건이 통과했다. 20단계 전부 등장·표시명·피격·사망을 확인했다. macOS 플레이어 스크립트 48개 어셈블리를 컴파일했고 연구 맵, 최신 Main 씬과 저장된 검증값이 일치했다. 기존 전투 정보 검사 20건은 직전 결과와 같다.
- `tools/check_v11_balance.py`로 연구 우선, 처치율 100%, 판 사이 6초, 저금통 조기 획득, 시드 11·1·5·6·9·3을 비교했다. 보스 처치 예상 시간 22.2초 이내에 도전하면 알 파괴 중앙값은 305.9분, 30초까지 허용하면 232.6분이다. 전자에서 연구 비용 한 종류와 연동된 알 비용만 20% 낮춰 본 가상 실험은 가넷 245.6분, 토파즈 304.6분이었다. 가넷 조정은 게임에 적용하지 않았다. 실측 및 목표와의 대조는 [체크리스트](../../checkList.md)에서 관리한다.

## 2026-12-22 · v0.0.12(dong) 전투 중 저금통과 특성·가넷 조정

- 전투·성장·UI 담당. `CombatRunController`에서 일반전의 100번째 처치까지 획득한 젬을 기준으로 종류별 50%를 즉시 추가한다. `GemstoneCollectionController`가 그 시점에 [저금통 연출](trait-card-design.md#돼지-저금통-세부-규칙)을 한 번 재생한다. 기존 저장의 10회 한도는 더 이상 쓰지 않는다.
- `PetSkillController`는 폭탄을 대상에서 제외한다. 배치 폭탄의 폭발 폭과 높이를 각각 20% 늘리고 골드 치명타 특성은 33% 확률로 치명타 피해를 2배로 높인다. 기존 카드 ID는 유지했다. [망원경](../relic-drop-design.md)은 같은 월드와 미보유 수 기준으로 발견 확률을 1.2배로 높인다. `TraitCardText.xlsx`, `RelicText.xlsx`와 한국어·영어 표를 동기화했다.
- `ResearchMap_v5`와 `Main.unity`에서 [가넷 소모량](../../Assets/CursorHunter/Progression/ResearchPrototype/README.md#main-연구-비용-v0012)을 합계 45,575,282개에서 29,257,953개로 줄였다. 배치 ID와 연결은 그대로 유지한다.
- Unity 6000.3.13f1 격리 검증에서 관련 EditMode 206건, PlayMode 84건이 통과했다. 특성 14종의 카드와 툴팁에서 한영 제목·설명 112개를 확인했다. macOS 플레이어 스크립트 48개 어셈블리를 컴파일했고 맵·씬·저장 검증값이 일치했다. 전투 정보 검사 20건은 기존 결과와 동일하다.
- `tools/check_v11_balance.py`로 연구 우선, 처치율 100%, 판 사이 6초, 저금통 조기 획득, 시드 11·1·5·6·9·3을 비교했다. 보스전 제한 시간 30초 기준 알 파괴까지 중앙값 180.0분, 22.2초 이내 처치 가능할 때 도전하면 224.3분이다. 우주 해방 후 알 결제까지는 각각 49.0분과 35.9분으로 목표 20~30분을 초과한다. 실제 완주와 화면 확인은 [체크리스트](../../checkList.md)에서 이어간다.

## 2026-12-22 · v0.0.12(dong) 토네이도 이후 가넷 부담과 연구 설명창

- 성장·UI 담당. `ResearchMap_v5`와 `Main.unity`에서 토네이도 해금과 같은 깊이부터 110개 노드 128단계의 [가넷 가격](../../Assets/CursorHunter/Progression/ResearchPrototype/README.md#main-연구-비용-v0012)을 절반으로 낮췄다. 전투 수급과 다른 젬스톤 가격은 유지했다. 용의 알은 최고 연구 가격에 연동되어 가넷 678,080개가 든다.
- Main과 연구 프로토타입, `ResearchPrototypeSceneBuilder`, `ResearchTestMap`에서 회색 구분선과 관련 배치 코드를 제거했다. 유물의 구분선은 유지했다. 토네이도 해금과 공격력 증가 Ⅲ의 설명창을 각각 1600×900, 1280×720에서 확인했다.
- Unity 6000.3.13f1에서 EditMode 92건, PlayMode 13건을 통과했다. 가넷 1개 부족·정확한 금액으로 구매·용의 알 할인·저장 실패 복구를 검사했다. 맵·씬·저장 검증값이 일치하고 배치 식별값은 유지됐다. macOS 플레이어 스크립트 48개 어셈블리를 컴파일했다. 전투 정보 검사 20건은 변경 전과 같다.
- 연구 우선·저금통 조기 획득·85% 처치·판 사이 6초로 추정한 6개 시드의 알 파괴 중앙값은 보스전 30초 허용 시 165.3분, 22.2초 내 처치가 가능할 때 도전하면 183.8분이다. 우주 개방 이후 진행 시간과 부족한 재화의 종류는 [실측 항목](../../checkList.md)에서 확인한다.

## 2026-12-22 · v0.0.12(dong) 우주 해방과 용의 알

- 성장·전투 담당. [PR #38](https://github.com/studiosdusk/unity-cursor-hunter/pull/38)을 승인하고 master에 병합한 뒤 `128b03cb`를 작업 브랜치에 반영했다. 로컬 변경 복원 중 겹친 펫의 크기와 표적 처리, 관련 검사와 문서는 PR을 우선했다. 펫이 특성 폭탄을 직접 공격하거나 추가 대상으로 잡지 않는 규칙은 유지했다.
- [성장 밸런스](../v0.0.12-balance.md)에 맞춰 Main과 ResearchMap_v5의 단계별 비용, 보스 3~19단계 체력, 15~19단계 첫 토벌 보상과 후반 3종 경험치를 조정했다. 노드와 연결, 저장 배치의 식별값은 유지했다. 시뮬레이션은 무지개 깃털과 심판의 저울을 비롯한 보스 피해 계산을 갱신하고 알 파괴 시점까지 집계한다.
- 시뮬레이션 300회 중앙값은 전체 180.2분, 우주 이후 24.8분이다. 전체 165~195분에 158회, 우주 이후 20~30분에 295회가 들었다. [실제 플레이 확인](../../checkList.md)은 남아 있다.
- Unity 6000.3.13f1 격리 프로젝트의 관련 EditMode 290건과 PlayMode 57건이 통과했다. PlayMode에는 성장 시점의 상태로 전투 12개를 확인한 임시 검사가 한 건 포함된다. macOS 플레이어 스크립트 48개 어셈블리를 컴파일했고 씬·맵·저장 검증값이 일치했다. 기존 게임 정보 검사 19건과 PlayMode의 RectTransform 소멸 후 DOTween 경고는 남아 있다.

## 2026-12-22 · v0.0.12 밸런스와 11개 언어 통합

- `master`의 연구 비용, 전투 수치, 보스 20종의 정의를 유지하고 보스 이름을 11개 언어로 동기화했다. 4단계는 갑옷병사, 17단계는 골렘이다.
- 보스·유물·특성·월드 원본과 Unity 테이블을 맞췄다. 숲의 `stage.ui.no_effect`를 추가하고 월드 툴팁은 현재 언어의 폰트를 적용한 뒤 높이를 계산한다.
- 12개 원본의 1,032개 키와 11,352개 언어별 값을 대조했다. Unity 6000.3.13f1에서 관련 EditMode 138건과 PlayMode 23건이 통과했다. 게임 정보 검사 19건은 `master`와 같다.

## 2026-12-23 · v0.0.12(dong) 카테고리 해금과 첫 방문 안내

- [PR #40](https://github.com/studiosdusk/unity-cursor-hunter/pull/40)을 먼저 병합한 뒤 `104a63b2`에서 진행했다. [초반 진행도](contracts.md#초반-진행도)에 맞춰 연구부터 시작하며 각 조건을 충족한 탭만 노출한다. 진입 시 기존 도움말을 한 번 열고 다시 볼 수 있도록 했다.
- 펫은 토끼 아이콘과 11개 언어의 도움말을 추가했다. 해금과 도움말 표시 상태는 별개로 저장한다. 기존 프로필 복원, 가넷 149개와 150개, 첫 레벨업, 첫 유물, 사막 해방 가능 시점, 잔액 소진, 저장 실패, 전체 초기화를 검사했다.
- Unity 6000.3.13f1 격리 프로젝트에서 EditMode 136건이 통과했다. PlayMode에서 실제 마우스로 탭을 이동하고 1920×1080 한국어 화면에서 첫 진입과 재방문을 확인했다. macOS 플레이어 스크립트 48개 어셈블리를 컴파일했다. 저해상도와 와이드 화면의 번역 길이 검수는 [체크리스트](../../checkList.md)에 남아 있다.

## 2026-12-23 · App · 에디터 전용 치트 메뉴와 테스트 패널

- Main 씬의 `Cheat_Canvas`와 `TestPanel`에 `EditorOnly` 태그를 지정했다. `CheatMenuController`와 `TestPanelToggleController`의 입력 처리와 열기 동작, 치트 버튼 연결 및 실행은 `UNITY_EDITOR`에서만 컴파일한다. 설정창의 스페이스바 선택과 전투 중 패널 닫기 호출은 유지했다.
- 씬 태그와 에디터의 스페이스바 전환 검사를 추가했다. 저장 복구 테스트에서 플레이어는 두 패널이 제외됐는지 확인한다.
- 에디터와 Windows 일반·Development 조건에서 C# 컴파일 후 두 플레이어 어셈블리에 입력 처리와 열기 함수가 없는 것을 확인했다. 에디터 테스트 코드 컴파일과 협업 검사를 통과했다. Unity 플레이 모드 실행과 게임 빌드는 진행하지 않았다.

## 2026-12-23 · v0.0.12(dong) 안내 문구와 토네이도 이후 연구 비용

- 성장·UI 담당. `TutorialText.xlsx`와 Tutorial 테이블에 전투와 다섯 탭의 안내를 2~3줄로 정리하고 Main 씬의 공용 도움말 크기와 여백을 맞췄다. 탭과 월드 해금 조건은 유지했다.
- `ResearchMap_v5`와 `Main.unity`에서 깊이 6부터 110개 노드 128단계의 젬스톤 553개 금액을 각각 3으로 나눠 반올림했다. 선행 노드와 저장된 구매 기록은 유지한다. [진행 시간 추정](../v0.0.12-balance.md)은 300회 중앙값 85.54분, 우주 이후 6.32분이다. 실제 플레이에서 가면유령 해금 대기와 완주 시점을 확인한다.
- Unity 6000.3.13f1 격리 프로젝트의 EditMode 6건과 PlayMode 17건이 통과했다. 별도 1920×1080 렌더링 검사에서 11개 언어로 6개 안내의 줄 수와 표시 영역을 확인했다.

## 2026-12-24 · v0.0.12(dong) 첫 토벌과 펫·토네이도·사파이어

- 성장·전투 담당. 1~19단계 기본 가넷을 50%, 사파이어를 약 30% 올렸다. App에서 해금한 몬스터의 일반전 한 판 수확 상한을 구해 젬별 3배 이상을 첫 토벌에 지급한다. 20단계는 6종 각 999,000개를 유지한다. 월드 배율은 정산에서 한 번만 적용한다.
- 영입 펫 6종의 공격력·공격 빈도·이동 속도를 높였다. 토네이도 피해 25·40·60·85, 재사용 6초, 크기 1.4배를 전투 프리팹·Main·연구 템플릿에 맞췄다. 눈요정·벌집의 수입은 30% 늘리고 연구 88단계와 펫 3종의 사파이어 비용을 절반으로 낮췄다. 연구 배치와 저장 형식은 유지했다.
- 격리한 Unity 6000.3.13f1에서 EditMode 79건과 PlayMode 51건을 통과했다. EditMode에는 검증용 Main·ResearchMap_v5 일치 검사 1건이 포함된다. 별도 전투에서 1~19단계의 보상과 알을 검증했다. 6·11·17단계는 추가 성장 후 성공했다. 협업·게임 데이터 검증과 공백 검사도 통과했다.
- [첫 승리 사례와 300회 진행 시간 추정](../v0.0.12-balance.md)을 참고한다. 5,700건의 보상 비교에서 3배 미만은 없었다. 알 파괴까지 중앙값 45.78분, 우주 이후 5.74분으로 목표보다 짧아 새 프로필 실측이 필요하다.

## 2026-12-24 · v0.0.12(dong) 사파이어 비용 추가 인하

- 성장 담당. `ResearchMap_v5`와 Main 씬의 76개 연구 노드 88단계, 마법서·꼬마 사신·불사조 영입에 드는 사파이어를 기존 금액의 절반으로 낮췄다. 0.5개는 올림한다. 일반 연구 합계는 102,137개, 용의 알은 5,418개, 고대의 서가 있으면 5,039개다. 다른 재화와 전투 수입은 유지했다.
- 연구 176단계와 펫 6종의 전후 가격을 전수 비교했다. Unity 6000.3.13f1의 격리된 프로젝트에서 Main 씬과 연구 맵 일치 검사를 포함한 EditMode 17건, 구매·저장·할인 관련 PlayMode 19건이 통과했다. 협업·게임 데이터 검사와 공백 검사도 통과했다. [진행 시간 추정](../v0.0.12-balance.md)은 300회 중앙값 44.54분이다.

## 2026-12-24 · v0.0.12(dong) 눈요정 다음 일반 몬스터 체력

- 성장·전투 담당. `game-data.en.json`과 Monster07~10의 기본 체력을 30% 올려 벌집 293, 골렘 323, 봉오리 387, 판도라 상자 580으로 맞췄다. 눈요정·보스·용의 알과 보상은 유지한다. `GameDataDocument`에서 v8 기본 체력만 v9로 갱신하며, 밸런스 도구에서 수정해 둔 값은 보존한다.
- Unity 6000.3.13f1 격리 프로젝트에서 EditMode 32건과 PlayMode 3건이 통과했다. 검증용 Main 테스트에서 v8 저장을 읽고 모든 연구를 완료한 뒤, 6개 월드에 등장한 10종의 [실제 체력](../v0.0.12-balance.md#일반-몬스터-체력)을 확인했다. 협업·데이터·한국어 참고본 검증과 Python 테스트 12건이 통과했다. `validate_game_information.py`의 체력 검사는 통과하며, 다른 기존 불일치 18건은 체크리스트에서 관리한다.

## 2026-12-24 · v0.0.12(dong) 눈요정 포함 5종과 보스 체력

- 성장·전투 담당. 눈요정에 누락된 30%를 먼저 반영한 뒤 눈요정부터 판도라 상자까지 30%를 한 번 더 올렸다. v10 기본 체력은 253·381·420·504·754다. v5~v9 밸런스 저장에서 이전 기본값과 일치하는 체력만 바꾼다.
- 현재 커서·스킬·펫 화력과 월드 배율에 맞춰 보스 20단계의 고정 체력을 조정했다. [단계별 수치와 측정 조건](../v0.0.12-balance.md#보스-체력과-처치-시간)을 참고한다. 같은 성장 상태로 Unity Main에서 각각 한 번씩 측정한 처치 시간 중앙값은 14.23초에서 21.90초로 늘었다. 시간 제한과 보상은 유지했다.
- 격리한 Unity 6000.3.13f1에서 EditMode 71건과 PlayMode 회귀 검사 15건이 통과했다. 20단계 사망 테스트에서 쓰던 고정 피해 10억을 대상의 최대 체력으로 바꿨다. v9에서 v10으로 갱신한 뒤 6개 월드의 10종 체력을 확인했다. 300회 시뮬레이션에서 일반전 처치율을 85%로 고정한 결과 알 파괴까지 중앙값은 70.81분이었다. 실제 완주 시간과 일반전 수확량은 체크리스트에서 확인한다.

## 2026-12-24 · v0.0.12(dong) 첫 토벌 보상과 연속 토벌

- 성장·전투 담당. `Boss01~20.asset`에서 직전 테스트 버전의 젬스톤 보상을 절반으로 줄이고 단계별 체력을 약 3~18% 높였다. `HuntManager.Boss.cs`의 일반전 수확량 기반 최저 보상도 3배에서 1.5배로 낮췄다. 20단계는 젬별 499,500개를 고정 지급한다. 경험치, 보스 포인트와 전투 제한 시간은 유지했다.
- `tools/check_v11_balance.py --check-raids`에 단계별 일반전 수와 연속 토벌 횟수를 추가했다. [변경 전후 각 300회 비교](../v0.0.12-balance.md#연속-토벌)에서 일반전 없이 다음 보스를 잡는 횟수는 평균 5.12회에서 3.56회로 줄었다. 실제 완주 속도는 처치율과 준비 시간을 나눠 기록한다.
- 격리한 Unity 6000.3.13f1에서 EditMode 76건과 PlayMode 33건을 통과했다. 마력구체 편집 검사의 기대값을 기본 피해 5와 업그레이드 2의 합으로 바로잡았다. 별도 Main 검사에서 20단계의 변경 전후 지급 예정액을 대조했다. 변경 후 48전 중 47승이었고 15단계 시간 초과 때는 보상이 없었다. 협업·데이터 검사 및 Python 12건은 통과했으며 구버전 검사기의 기존 불일치 18건은 동일하다.

## 2026-12-28 · v0.0.13(dong) 연구 단계, 월드 탭과 엔딩

- 성장·전투 담당. 커서 범위는 연구 단계 1~6으로 표시하고 실제 반경은 1.7~4를 유지한다. 전투 밸런스 창은 월드 단위로 편집한다. 연구 ID와 연결을 유지하고 동일 노드 내 30쌍, 선행 연결 151쌍의 젬별 비용과 합계를 확인했다.
- `ResearchText.xlsx`와 `PetText.xlsx` 및 11개 언어 테이블에 해금·등장 간격 설명과 크레딧을 적용했다. `TraitScreenController.Tabs`는 첫 보스 토벌 정산부터 월드 탭을 표시한다. `EndingCreditsRoll`에서 길게 누르면 4배속으로 재생하고 확인과 X로 완료를 저장한다. `EndingCreditsContent`는 두 제작진과 프로젝트에서 확인한 도구·그래픽·사운드·폰트를 표시한다.
- [진행 600회 비교](../v0.0.13-balance.md)에서 우주 이후 시간 중앙값은 20.15분과 29.04분이었다. 실제 반경별 처치율과 마법서·불사조까지의 대기, 17~18단계 연속 토벌은 플레이 검수 항목으로 남겼다.
- Unity 6000.3.13f1에서 오디오를 비활성화한 별도 프로젝트로 EditMode 193건과 PlayMode 35건이 통과했다. 편집기에서 씬을 미리 열면 같은 머티리얼의 관리 객체가 달라지는 현상을 확인해 한글 UI 검사는 Unity 인스턴스 ID를 비교한다. Python 12건과 데이터·협업 검사가 통과했다. 구버전 검사기 `validate_game_information.py`의 18건은 수정 전 HEAD에서도 같은 내용으로 재현됐다.

## 2026-12-28 · v0.0.13(dong) 엔딩 인사 현지화

- `PetText.xlsx`의 마지막 인사를 ‘함께해 주셔서 감사합니다’로 정리하고, 저작권 문구에 연도와 제작사를 삽입하는 번역 키를 추가했다. 기존 도구로 11개 언어의 Unity Pet 테이블을 생성했다.
- 무음 Unity에서 번역표 EditMode 검사 2건과 한국어·영어·일본어 전환, 길들이기 및 종료를 포함한 PlayMode 검사 3건이 통과했다. 실제 프로젝트의 Main 씬을 Unity 6000.3.13f1에서 열었다.

## 2026-12-28 · 커서 반경과 유물 첫 안내

- 연구 툴팁과 능력치에는 구매 횟수에 1을 더한 단계를 표시한다. Main과 템플릿의 실제 반경은 1.7 → 2 → 2.5 → 3 → 3.5 → 4다. 밸런스 v12에서 v11의 잘못된 기본값 1을 한 번만 복구한다.
- 유물 첫 안내와 도움말에서 같은 두 문단을 사용하도록 `TutorialText.xlsx`와 11개 언어 테이블을 맞췄다.
- 무음 격리 프로젝트의 EditMode 58건, PlayMode 4건과 Python 12건이 통과했다. 첫 씬의 로딩 시간 초과로 유물 안내 검사는 별도로 다시 실행해 최초 방문과 다시 열기를 확인했다.

## 2026-12-28 · 특성·펫·월드 가이드

- 성장 UI 담당. `TutorialText.xlsx`와 11개 언어의 Tutorial 테이블에서 특성은 카드 선택·리롤·황금과 다이아 카드 안내를 포함한 4줄, 펫과 월드는 각 3줄로 맞췄다. 첫 방문과 도움말에서 같은 본문을 사용한다.
- 별도 무음 Unity 프로젝트에서 EditMode 2건과 PlayMode 3건이 통과했다. 실제 언어 선택기를 통해 11개 언어의 세 팝업을 열어 본문, 줄 수, 잘림과 영역 초과 여부를 확인했다.

## 2026-12-28 · v0.0.13(dong) 마법서와 불사조 영입 비용

- 성장 담당. `Data/Resources/Pets/Spellbook.asset`의 가넷만 12,000개로, `Phoenix.asset`의 자수정만 10,000개로 낮췄다. 보스·연구·수급과 펫 능력치는 유지했다.
- 같은 조건에서 조정 전후 각 600회를 [성장 속도 비교](../v0.0.13-balance.md)에 정리했다. 무음 Unity PlayMode 3건에서 상점·전구·구매·전투 동행을 확인했다. 이 중 격리 환경의 추가 검사는 두 가격에서 한 개 부족한 지갑과 정확한 금액으로 결제한 뒤 재접속하는 경우를 검증했다.

## 2026-12-29 · v0.0.13(dong) 15단계 정체와 17·18단계 연속 토벌

- 15단계 맹독거미 체력은 16만, 16단계 돌전갈은 19만 5천이다. 보상은 유지했다. [전후 각 600회 비교](../v0.0.13-balance.md)에서 15단계까지 오래 걸리는 사례와 14→16단계 중앙값이 모두 줄었다.
- 16·17단계 승리 직후 각각 일반 전투 한 판을 정산해야 다음 보스가 열린다. 진행 저장 v20의 선택 필드로 기존 프로필의 도전 권한을 유지한다. 결과 버튼은 일반 전투로 연결하고 잠금 안내는 StageText 엑셀과 WorldStage 테이블 11개 언어에서 관리한다.
- 무음 Unity의 EditMode 130건과 PlayMode 12건이 통과했다. 재접속, 중복 정산, 저장 실패, 20단계까지 진행을 확인했다. 이 중 격리 환경에서 추가한 1건은 11개 언어의 보스 잠금 안내와 잘림을 검사했다. 연구 화면 재배치는 번역과 글꼴 갱신 후에 실행한다. 월드 화면을 열 때 SelectedStage·StageName의 기존 글꼴 경고는 체크리스트에서 계속 추적한다.

## 2026-12-29 · v0.0.13(dong) 연구별 재화 수요와 전투 피드백

- 토네이도 해금 후 연구 108개와 Main 씬의 구매 단계 126개를 조정했다. [가격 비교와 600회 모의 진행](../v0.0.13-balance.md)에서 사파이어 구간의 가넷 대기 비중이 85% 처치율 기준 100%에서 39%로 낮아졌다. 꼬마 사신이 앞당겨져 불사조까지의 간격은 늘었다. 16→17단계의 일반전 조건만 유지한다.
- 첫 두 일반전에서 유물 소지자가 한 번이라도 등장하면 세 번째 판도 일반 확률을 쓴다. 저장 v20에 선택 필드 `introRelicAppeared`를 추가했다. [유물 확률](../relic-drop-design.md)은 전 월드에서 25% 낮췄고 망원경의 추가 효과는 10%다.
- 특성 폭탄에 대한 스킬·펫 피해를 차단했다. 기본 공격과 스킬의 숫자 합산을 분리하고 처형 피해 표시를 남은 체력 기준으로 조정했다. 베이비 드래곤 동행 시 이동 전후 포털을 재생하고 일반전 공격 간격을 0.1초, 반경을 기존의 1.6배로 설정했다.
- 첫 방문 안내의 글꼴·크기와 정렬을 맞췄다. 월드·펫·연구의 추가 해금 안내와 크레딧의 가속 안내를 지웠다. 크레딧은 전체 화면에서 길게 누르기·확인·닫기를 지원한다.
- 사용자 저장과 분리한 무음 Unity 환경에서 관련 EditMode 230건과 PlayMode 95건이 통과했다. 맵 원본과 씬의 지문이 일치하며, 11개 언어 전환 검사에서 문자 누락 경고가 없었다. 실제 플레이 중 재화 대기, 고밀도 전투의 연출 가독성과 해상도별 화면은 [체크리스트](../../checkList.md)에서 추적한다.

## 2026-12-30 · Steam 정식판 도전 과제 기획

- 기획·등록 자료 담당. [업적 30개와 판정 기준](../steam-achievements.md)을 정리했다. [등록 자료](../../output/CursorHunter-Steam/CursorHunter-Steam-Achievements.zip)에 공개 26개와 숨김 4개의 정의, 11개 언어, 달성 및 잠금 아이콘을 담았다.
- 기존 밸런스 모델에서 300개 성장 경로를 비교했다. API 이름과 파일명, 번역 660개 항목의 누락과 조건 수치, 256×256 PNG 60장, 압축 무결성을 확인했다. 게임 코드와 저장 데이터는 그대로다. Unity 플레이 검증과 Steamworks 등록·게시는 진행하지 않았다.

## 2027-01-02 · 벼락 스킬 가시성 개선

- Main의 `CombatManager > ThunderSkillController > 벼락 연출`에 줄기·섬광·충격파·잔류 전류 설정을 추가했다. 흰 중심과 파란 외곽을 가진 줄기의 두께는 1.8배이며, 여러 발은 최대 9도까지 기울어진다. [연출 구간과 조절 항목](../skill-design.md#9-벼락-코어-구현)을 정리했다.
- 타격 시점은 0.1초로 유지하고, 충격파가 실제 광역 피해 반경까지 퍼지도록 했다. 프리팹과 Main의 풀 반환 시점을 발동 후 0.75초로 바꿨다. 피해·범위·쿨타임·효과음과 공급사 원본은 유지했다.
- Unity에서 벼락 PlayMode 테스트 5건과 보스 처치 시 동시 효과 반환 테스트 2건이 통과했다. 별도로 초원 맵에 전투 샌드박스의 표적을 배치해 동시 낙뢰 5개의 9개 시점을 렌더링해 확인했다. 실제 후반 전투에서 여러 스킬이 겹치는 화면은 검증하지 않았다.

## 2027-01-02 · 벼락 줄기를 D안으로 교체

- `ThunderEffect`의 줄기에 `Electricity_Cycle_2_SpriteSheet`의 512×512 프레임 6개를 연결했다. 발동부터 타격까지 대상 쪽으로 펼치고, 이후 6프레임을 재생하며 사라진다. 원본의 분홍색과 파란색은 인스펙터의 중심색과 외곽색으로 통일했다.
- Main에 연결된 텍스처와 인스펙터 기본값을 확인했다. Unity PlayMode에서 벼락 5건과 보스 처치 시 동시 효과 반환 2건이 통과했다. 초원 맵과 버섯 몬스터를 쓴 전투 샌드박스에서 단일·5개 동시 낙뢰를 별도로 렌더링해 확인했다.

## 2027-01-02 · 토네이도 관성 추적

- 무작위 생성과 기존 피해·타격 주기·쿨타임은 유지했다. 생성 직후와 이후 0.3초마다 공격 가능한 적을 찾아 가까운 순으로 분산 배정한다. 보스만 남으면 여러 토네이도가 함께 추적한다. 표적을 통과할 때는 잠시 직진하고, 적이 없으면 정지 없이 자유롭게 이동한다.
- Main의 `CombatManager > TornadoSkillController > Base Stat`과 전투 밸런스 창에서 탐색 주기, 초당 최대 회전 각도(240도), 자유 이동 방향 전환 주기(3초)를 조절한다. 무작위 정지 항목을 제거하고 강화 키와 편집기 표시를 맞췄다.
- Unity EditMode 15건과 PlayMode 14건을 통과했다. 별도 샌드박스 검증에서 초원 맵과 이동 표적 5개를 사용해 토네이도 2개의 속도, 전장 내 이동, 표적 접근, 수명 종료를 확인했다. 실제 전투의 누적 피해 변화는 측정하지 않았다.

## 2027-01-02 · 토네이도 연속 타격

- 토네이도마다 적과 처음 겹친 프레임에 타격하고, 접촉을 유지하면 0.1초 간격으로 공격한다. 범위를 벗어난 동안의 피해는 누적하지 않는다. 같은 적의 여러 콜라이더는 한 번만 처리하고, 새 적은 개별 타격 시각을 사용한다.
- Main과 프리팹의 기존 피해 수치를 초당 기본 피해로 사용한다. 적별로 반올림 차이를 다음 타격에 반영해 5초 연속 접촉 시 50회 합계가 해금 직후 125, 피해 강화 완료 시 425가 되도록 했다. 치명타와 보호막, 유물 효과는 타격마다 판정한다.
- Unity EditMode 16건과 PlayMode 18건이 통과했다. 30·60·144fps에 해당하는 전투 시간 간격을 사용해 타격 횟수와 기본 피해 합계를 확인했다. 동시 타격, 재접촉, 일시정지, 실시간 수치 변경과 풀 반환도 검증했다. 실제 후반 전투 성능과 반복 타격음의 체감은 측정하지 않았다.
