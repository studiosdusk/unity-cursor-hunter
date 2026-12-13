# 번역 작업 목록과 산출 근거

> **이관 전 조사 자료** · 이 문서의 누락 수와 구현 전 상태는 조사 당시 기준이다. 현재 원본과 적용 절차는 [텍스트와 언어 전환 기준](localization.md)을 따른다.

[한국어·영어 전환 기획서](localization-expansion-plan.md)의 부록이다. 2026년 12월 13일 작업 폴더에서 읽은 값으로, 번역을 시작할 때 다시 대조한다. 이 목록은 작업 순서를 정하기 위한 자료다. 문구 수정은 [기능별 원본](../../Assets/CursorHunter/Data/Authoring)에서 한다.

## 먼저 채울 분량

| 순서 | 대상 | 영어가 필요한 항목 수 | 먼저 확인할 곳 |
|---|---|---:|---|
| 1 | Main에 배치된 연구 137개 × 제목·설명 | 274 | [연구 목록](#1-main의-연구) |
| 1 | 연구 공통 상태 한 건 | 1 | `research.tooltip.unlocked`의 ‘해금 완료’ |
| 1 | 보스 1~20단계 | 20 | [보스 이름](#2-보스-이름) |
| 2 | Main의 현재 노드 목록에 없는 연구 29개 × 제목·설명 | 58 | [잔여 연구](#3-잔여-연구) |
| 합계 | 우선 295건과 잔여 58건 | **353** | 연구 333건과 보스 20건 |

한 언어에 대해 제목과 설명을 각각 한 건으로 센다. 같은 문구가 여러 키에 쓰이면 키마다 한 건이다. 353건에는 아직 키가 없는 버튼과 팝업, 번역 품질 검토, 표기 통일 작업이 포함되지 않는다.

## 1. Main의 연구

[Main 씬](../../Assets/CursorHunter/App/Scenes/Main.unity)의 `ResearchTestMap.nodes`에서 각 프리팹 인스턴스가 참조하는 연구 정의를 따라갔다. 저장된 맵은 [ResearchMap_v5](../../Assets/CursorHunter/Progression/ResearchPrototype/Maps/ResearchMap_v5.asset)다. 연결된 146개 중 9개는 영어 제목과 설명을 모두 가지고 있다. 나머지 137개는 두 값이 모두 없다. 별도 생성되는 [용의 알 노드](../../Assets/CursorHunter/Progression/Runtime/ResearchPrototype/DragonEggResearchNode.cs)는 이 집계에서 제외하고 펫 경로에서 검사한다.

**표 읽는 법**  `01~05`는 끝 번호가 01부터 05까지인 다섯 개의 서로 다른 키다. 각각에 `.title`과 `.description`이 필요하다. 범위 하나를 한 행으로 업로드하지 않는다. 예를 들어 첫 항목의 첫 번째 키는 `research.template.cursor.attack.01.title`이다. 단계별 제목의 로마 숫자는 보존한다.

137개 설명의 한국어 원문은 중복을 빼면 29종이다. 같은 효과와 단위라면 검수한 문장을 재사용할 수 있다. 같은 글자가 쓰여도 효과·대상·조건이 다르면 별도로 번역한다.

### 커서 연구 30개 · 60건

| 기본 키 또는 범위 | 개수 | 첫 제목 | 공통 설명 |
|---|---:|---|---|
| `research.template.cursor.attack.01~05` | 5 | 공격력 증가 Ⅰ | 커서의 기본 공격력이 증가합니다. |
| `research.template.cursor.boss_damage.01~05` | 5 | 보스 피해 증가 Ⅰ | 보스에게 주는 피해 배율이 증가합니다. |
| `research.template.cursor.critical.01~05` | 5 | 치명타 확률 증가 Ⅰ | 치명타가 발생할 확률이 증가합니다. |
| `research.template.cursor.critical_damage.01~05` | 5 | 치명타 피해 증가 Ⅰ | 치명타의 피해 배율이 증가합니다. |
| `research.template.cursor.interval.01~05` | 5 | 공격 간격 단축 Ⅰ | 커서의 기본 공격 간격이 짧아집니다. |
| `research.template.cursor.radius.01~05` | 5 | 커서 범위 증가 Ⅰ | 커서의 기본 공격 반경이 넓어집니다. |

### 필드 연구 5개 · 10건

| 기본 키 또는 범위 | 개수 | 첫 제목 | 공통 설명 |
|---|---:|---|---|
| `research.template.field.duration.01~05` | 5 | 일반 전투 시간 증가 Ⅰ | 일반 필드에서 싸울 수 있는 시간이 늘어납니다. |

### 몬스터 연구 60개 · 120건

| 기본 키 또는 범위 | 개수 | 첫 제목 | 공통 설명 |
|---|---:|---|---|
| `research.template.monster.01.spawn.01~03` | 3 | 그루터기 스폰 시간 단축 Ⅰ | 그루터기가 더 자주 등장합니다. |
| `research.template.monster.01.value.01~03` | 3 | 그루터기 가치 증가 Ⅰ | 처치할 때 받는 가넷 수량이 증가합니다. |
| `research.template.monster.02.spawn.01~03` | 3 | 여왕벌 스폰 시간 단축 Ⅰ | 몬스터의 등장 간격이 짧아집니다. |
| `research.template.monster.02.value.01~03` | 3 | 여왕벌 가치 증가 Ⅰ | 처치할 때 받는 토파즈 수량이 증가합니다. |
| `research.template.monster.03.spawn.01~03` | 3 | 독버섯 스폰 시간 단축 Ⅰ | 몬스터의 등장 간격이 짧아집니다. |
| `research.template.monster.03.value.01~03` | 3 | 독버섯 가치 증가 Ⅰ | 처치할 때 받는 토파즈 수량이 증가합니다. |
| `research.template.monster.04.spawn.01~03` | 3 | 가면유령 스폰 시간 단축 Ⅰ | 몬스터의 등장 간격이 짧아집니다. |
| `research.template.monster.04.value.01~03` | 3 | 가면유령 가치 증가 Ⅰ | 처치할 때 받는 자수정 수량이 증가합니다. |
| `research.template.monster.05.spawn.01~03` | 3 | 갑옷병사 스폰 시간 단축 Ⅰ | 몬스터의 등장 간격이 짧아집니다. |
| `research.template.monster.05.value.01~03` | 3 | 갑옷병사 가치 증가 Ⅰ | 처치할 때 받는 자수정 수량이 증가합니다. |
| `research.template.monster.06.spawn.01~03` | 3 | 눈요정 스폰 시간 단축 Ⅰ | 몬스터의 등장 간격이 짧아집니다. |
| `research.template.monster.06.value.01~03` | 3 | 눈요정 가치 증가 Ⅰ | 처치할 때 받는 사파이어 수량이 증가합니다. |
| `research.template.monster.07.spawn.01~03` | 3 | 벌집 스폰 시간 단축 Ⅰ | 몬스터의 등장 간격이 짧아집니다. |
| `research.template.monster.07.value.01~03` | 3 | 벌집 가치 증가 Ⅰ | 처치할 때 받는 사파이어 수량이 증가합니다. |
| `research.template.monster.08.spawn.01~03` | 3 | 골렘 스폰 시간 단축 Ⅰ | 몬스터의 등장 간격이 짧아집니다. |
| `research.template.monster.08.value.01~03` | 3 | 골렘 가치 증가 Ⅰ | 처치할 때 받는 다이아몬드 수량이 증가합니다. |
| `research.template.monster.09.spawn.01~03` | 3 | 봉오리 스폰 시간 단축 Ⅰ | 몬스터의 등장 간격이 짧아집니다. |
| `research.template.monster.09.value.01~03` | 3 | 봉오리 가치 증가 Ⅰ | 처치할 때 받는 다이아몬드 수량이 증가합니다. |
| `research.template.monster.10.spawn.01~03` | 3 | 판도라 스폰 시간 단축 Ⅰ | 몬스터의 등장 간격이 짧아집니다. |
| `research.template.monster.10.value.01~03` | 3 | 판도라 가치 증가 Ⅰ | 처치할 때 받는 드래곤 스톤 수량이 증가합니다. |

### 스킬 연구 42개 · 84건

| 기본 키 또는 범위 | 개수 | 첫 제목 | 공통 설명 |
|---|---:|---|---|
| `research.template.skill.flame_exhaust.unlock` | 1 | 화염 베기 해금 | 화염 베기 스킬을 전투에서 사용합니다. |
| `research.template.skill.flame_exhaust.count.01~03` | 3 | 화염 베기 개수 증가 Ⅰ | 한 번에 발동하는 공격 수가 증가합니다. |
| `research.template.skill.flame_exhaust.damage.01~03` | 3 | 화염 베기 피해량 증가 Ⅰ | 화염 베기의 피해량이 증가합니다. |
| `research.template.skill.headshot.unlock` | 1 | 헤드샷 해금 | 헤드샷 스킬을 전투에서 사용합니다. |
| `research.template.skill.headshot.count.01~03` | 3 | 헤드샷 개수 증가 Ⅰ | 한 번에 발동하는 공격 수가 증가합니다. |
| `research.template.skill.headshot.damage.01~03` | 3 | 헤드샷 피해량 증가 Ⅰ | 일반 주 대상은 처형하며, 보스 주 대상은 주변 피해의 3배를 받습니다. |
| `research.template.skill.laser.unlock` | 1 | 레이저 해금 | 레이저 스킬을 전투에서 사용합니다. |
| `research.template.skill.laser.count.01~03` | 3 | 레이저 개수 증가 Ⅰ | 한 번에 발동하는 공격 수가 증가합니다. |
| `research.template.skill.laser.damage.01~03` | 3 | 레이저 피해량 증가 Ⅰ | 레이저의 피해량이 증가합니다. |
| `research.template.skill.magic_ball.unlock` | 1 | 마력구체 해금 | 마력구체 스킬을 전투에서 사용합니다. |
| `research.template.skill.magic_ball.count.01~03` | 3 | 마력구체 개수 증가 Ⅰ | 동시에 발사하는 수가 증가합니다. |
| `research.template.skill.magic_ball.damage.01~03` | 3 | 마력구체 피해량 증가 Ⅰ | 마력구체의 피해량이 증가합니다. |
| `research.template.skill.thunder.unlock` | 1 | 벼락 해금 | 벼락 스킬을 전투에서 사용합니다. |
| `research.template.skill.thunder.count.01~03` | 3 | 벼락 개수 증가 Ⅰ | 한 번에 발동하는 공격 수가 증가합니다. |
| `research.template.skill.thunder.damage.01~03` | 3 | 벼락 피해량 증가 Ⅰ | 벼락의 피해량이 증가합니다. |
| `research.template.skill.tornado.unlock` | 1 | 토네이도 해금 | 토네이도 스킬을 전투에서 사용합니다. |
| `research.template.skill.tornado.count.01~03` | 3 | 토네이도 개수 증가 Ⅰ | 동시에 발사하는 수가 증가합니다. |
| `research.template.skill.tornado.damage.01~03` | 3 | 토네이도 피해량 증가 Ⅰ | 토네이도의 피해량이 증가합니다. |

## 2. 보스 이름

[BossNames.xlsx](../../Assets/CursorHunter/Data/Authoring/BossNames.xlsx)의 ‘보스 이름’ 시트 4행이 머리글이다. 5~24행의 영어 셀이 모두 비었다. 작업 시 보스 ID로 대조한다. 같은 이름의 기본 몬스터와 연구 제목은 용어를 함께 검토한다.

| 단계 | 보스 ID | 한국어 | 단계 | 보스 ID | 한국어 |
|---:|---|---|---:|---|---|
| 1 | `boss.01` | 그루터기 | 11 | `boss.11` | 식충꽃 |
| 2 | `boss.02` | 독버섯 | 12 | `boss.12` | 왕눈파리 |
| 3 | `boss.03` | 눈요정 | 13 | `boss.13` | 기계잠자리 |
| 4 | `boss.04` | 골렘 | 14 | `boss.14` | 악마벌 |
| 5 | `boss.05` | 판도라 상자 | 15 | `boss.15` | 맹독거미 |
| 6 | `boss.06` | 촛불정령 | 16 | `boss.16` | 돌전갈 |
| 7 | `boss.07` | 폭탄꽃 | 17 | `boss.17` | 나무골렘 |
| 8 | `boss.08` | 가시선인장 | 18 | `boss.18` | 해적유령 |
| 9 | `boss.09` | 일개미 | 19 | `boss.19` | 해골전사 |
| 10 | `boss.10` | 사마귀 | 20 | `boss.20` | 흡혈귀 |

## 3. 잔여 연구

현재 Main 노드 목록 밖에 있는 연구도 보관 중인 맵과 연결될 수 있다. 삭제 대상으로 간주하지 않는다. ‘엑셀’은 [ResearchText.xlsx](../../Assets/CursorHunter/Data/Authoring/ResearchText.xlsx)에 한국어가 있고 영어가 빈 행이다. ‘정의’는 한국어를 [연구 정의](../../Assets/CursorHunter/Progression/ResearchPrototype)에서 먼저 옮긴다.

| 기본 키 | 원본 | 한국어 제목 | 한국어 설명 |
|---|---|---|---|
| `research.cursor.attack.increase` | 엑셀 | 공격력 강화 | 기본 공격력 증가 |
| `research.cursor.radius.increase` | 엑셀 | 공격 범위 확장 | 공격 범위 크기 증가 |
| `research.monster.01.spawn_interval_reduction` | 정의 | 그루터기 스폰 시간 단축 | 그루터기가 더 자주 등장합니다. |
| `research.monster.01.value` | 정의 | 그루터기 가치 증가 | 처치할 때 받는 가넷 수량이 증가합니다. |
| `research.monster.02.spawn_interval_reduction` | 정의 | 여왕벌 스폰 시간 단축 | 몬스터의 등장 간격이 짧아집니다. |
| `research.monster.02.value` | 정의 | 여왕벌 가치 증가 | 처치할 때 받는 토파즈 수량이 증가합니다. |
| `research.monster.03.spawn_interval_reduction` | 정의 | 독버섯 스폰 시간 단축 | 몬스터의 등장 간격이 짧아집니다. |
| `research.monster.03.value` | 정의 | 독버섯 가치 증가 | 처치할 때 받는 토파즈 수량이 증가합니다. |
| `research.monster.04.spawn_interval_reduction` | 정의 | 가면유령 스폰 시간 단축 | 몬스터의 등장 간격이 짧아집니다. |
| `research.monster.04.value` | 정의 | 가면유령 가치 증가 | 처치할 때 받는 자수정 수량이 증가합니다. |
| `research.monster.05.spawn_interval_reduction` | 정의 | 갑옷병사 스폰 시간 단축 | 몬스터의 등장 간격이 짧아집니다. |
| `research.monster.05.value` | 정의 | 갑옷병사 가치 증가 | 처치할 때 받는 자수정 수량이 증가합니다. |
| `research.monster.06.spawn_interval_reduction` | 정의 | 눈요정 스폰 시간 단축 | 몬스터의 등장 간격이 짧아집니다. |
| `research.monster.06.value` | 정의 | 눈요정 가치 증가 | 처치할 때 받는 사파이어 수량이 증가합니다. |
| `research.monster.07.spawn_interval_reduction` | 정의 | 벌집 스폰 시간 단축 | 몬스터의 등장 간격이 짧아집니다. |
| `research.monster.07.value` | 정의 | 벌집 가치 증가 | 처치할 때 받는 사파이어 수량이 증가합니다. |
| `research.monster.08.spawn_interval_reduction` | 정의 | 골렘 스폰 시간 단축 | 몬스터의 등장 간격이 짧아집니다. |
| `research.monster.08.value` | 정의 | 골렘 가치 증가 | 처치할 때 받는 다이아몬드 수량이 증가합니다. |
| `research.monster.09.spawn_interval_reduction` | 정의 | 봉오리 스폰 시간 단축 | 몬스터의 등장 간격이 짧아집니다. |
| `research.monster.09.value` | 정의 | 봉오리 가치 증가 | 처치할 때 받는 드래곤 스톤 수량이 증가합니다. |
| `research.monster.10.spawn_interval_reduction` | 정의 | 판도라 스폰 시간 단축 | 몬스터의 등장 간격이 짧아집니다. |
| `research.monster.10.value` | 정의 | 판도라 가치 증가 | 처치할 때 받는 드래곤 스톤 수량이 증가합니다. |
| `research.skill.flame_exhaust.count` | 정의 | 화염 베기 개수 증가 | 한 번에 발동하는 스킬의 개수가 증가합니다. |
| `research.skill.headshot.count` | 정의 | 헤드샷 개수 증가 | 한 번에 발동하는 스킬의 개수가 증가합니다. |
| `research.skill.laser.count` | 정의 | 레이저 개수 증가 | 한 번에 발동하는 스킬의 개수가 증가합니다. |
| `research.skill.magic_ball.count` | 정의 | 마력구체 개수 증가 | 한 번에 발동하는 스킬의 개수가 증가합니다. |
| `research.skill.thunder.count` | 정의 | 벼락 개수 증가 | 한 번에 발동하는 스킬의 개수가 증가합니다. |
| `research.skill.tornado.count` | 정의 | 토네이도 개수 증가 | 한 번에 발동하는 스킬의 개수가 증가합니다. |
| `research.skill.tornado.unlock.live` | 엑셀 | 토네이도 | 랜덤으로 움직이며 피해를 입히는 토네이도 생성 |

## 4. 공용 JSON과 결과창의 중복

이관 전 공용 JSON 293개 중 `ui.result.*`는 35개다. 그중 26개는 [결과창 엑셀](../../Assets/CursorHunter/Data/Authoring/ResultUIText.xlsx)과 키·한국어·영어가 모두 같다. 결과창 원본으로 통합하고, 펫 획득창에서 쓰는 `ui.result.confirm` 등 다른 화면의 참조도 전환한 뒤 JSON에서 뺀다.

| 작업 | `ui.result.` 뒤에 붙는 키 |
|---|---|
| 통합 · 이동 및 재시도 | `action.boss.field` · `action.boss.next` · `action.boss.retry` · `action.lobby` |
| ↳ | `action.retry` · `action.retry.failed` |
| 통합 · 보스 | `boss.clear` · `boss.clear.title` · `boss.failed` · `boss.failed.subtitle` |
| ↳ | `boss.failed.title` · `boss.retired.subtitle` · `boss.retired.title` |
| 통합 · 보상 | `empty.gems` · `experience` · `gem.dragon` · `relic.discovery` |
| ↳ | `rewards.heading` · `test.no.reward` |
| 통합 · 나머지 | `confirm` · `hint` · `hunt.over` · `retired` |
| ↳ | `retired.title` · `timeout` · `title` |
| JSON에만 있음 | `aborted` · `action.skip` · `complete` |
| ↳ | `damage` · `defeated` · `duration` |
| ↳ | `empty.rewards` · `extra.rewards` · `garnet` |

나머지 공용 키는 아래 묶음부터 사용처를 대조한다. 표의 행은 키의 두 번째 구간을 기준으로 한 집계다. 예를 들어 `ui.attack`과 `ui.pets.attack`의 묶음은 각각 `attack`, `pets`다.

| 확인할 화면 | 묶음별 키 수 | 소계 |
|---|---|---:|
| 연구·성장 | `node` 39 · `tooltip` 39 · `graph` 7 · `stat` 7 · `tree` 3 · `detail` 3 · `category` 2 · `requirement` 2 | 102 |
| 몬스터·스킬·재화 | `entity` 18 · `monster` 15 · `gem` 7 · `unit` 4 · `wallet` 2 | 46 |
| 펫·유물·전투 | `pets` 12 · `relic` 4 · `combat` 7 | 23 |
| 저장·안내·상태 | `profile` 5 · `status` 20 · `onboarding` 17 · `reset` 2 | 44 |
| 메뉴·버튼 및 단독 키 | `action` 7 · `tab` 5 · `info` 2 · `traits` 1 · `back` 1 · `upgrade` 1 · `close` 1 · `attack` 1 · `radius` 1 · `cooldown` 1 · `critical` 1 · `boss` 1 · `selected` 1 · `value` 1 · `timer` 1 | 26 |
| 개발용 여부 확인 | `test` 17 | 17 |

## 5. 다시 집계할 때

1. [연구 공유 키](../../Assets/CursorHunter/Progression/ResearchPrototype/Localization/Research%20Shared%20Data.asset)의 키와 ID를 [한국어](../../Assets/CursorHunter/Progression/ResearchPrototype/Localization/Research_ko.asset) 및 [영어](../../Assets/CursorHunter/Progression/ResearchPrototype/Localization/Research_en.asset) 테이블의 ID에 연결한다. 폴백을 끄고 실제 값이 비어 있거나 없는 키를 센다.
2. [연구 가져오기 코드](../../Assets/CursorHunter/Progression/Editor/ResearchTextWorkbook.cs)의 입력인 엑셀 행과 연구 정의의 `presentation.textKey`를 따로 집계한다. 현재 엑셀 110행과 정의 163개의 제목·설명 326건이 합쳐져 436키다. 그중 영어는 103건이다.
3. Main의 연결 목록과 교차해 우선순위를 나눈다. 전체 폴더의 프리팹과 보관 맵에 있는 노드를 현재 노드로 세지 않는다. 엑셀의 행 번호나 제목으로 맞추지 않는다.
4. 결과와 공용 JSON은 **같은 키**의 값과 모든 호출자를 함께 확인한다. 최종 키 수가 바뀌어도 노출 문구가 빠지거나 한 문구에 원본이 둘이 되지 않아야 한다.
