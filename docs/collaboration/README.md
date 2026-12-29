# 두 사람 개발 인수인계

현재 게임 버전: **0.0.5**. 전투 JSON의 schemaVersion=4와 진행도 저장 version=17은 게임 버전과 별개다.

커서 핵심 스탯의 공통 기본값은 Main 씬에서 `PlayerCombatStatsRuntime`과 함께 둔
`PlayerCombatStatsDefaults` 컴포넌트가 소유한다. 나머지 게임 초기 데이터와 전체 정보
구조는 [영어 JSON](../../Assets/CursorHunter/Data/Resources/GameData/game-data.en.json)에 둔다.
강화 비용·선행 조건·명칭·커서 스탯 증가량은
[성장 화면 설정](../../Assets/CursorHunter/Data/Resources/GameData/progression-config.en.json)으로 분리한다.
플레이어의 구매·지갑은 별도 PlayerPrefs에 저장한다. Main의 `HuntManager.Connect Trait Screen To Combat`는 켜져 있으며, 기본 전투 시작은 특성 화면의 구매·해금 상태를 런 시작 스냅샷으로 사용한다. 수동 전투 밸런스 창은 별도의 개발 테스트 경로다. 특성 연구 화면에는 최종 전투 수치를 수동 편집하는 패널을 두지 않는다.
[키 바로 뒤 한국어 번역 JSON](game-data.ko.keys.json)은 원본의 모든 값을 유지하고 영문키(한국어)만 병기한다.
[상세 한국어 해설 JSON](game-data.ko.reference.json)은 원본값·단위·설명·ID의 뜻까지 제공한다.
두 한국어 파일은 사람이 읽는 참고서이며 게임에서 읽지 않는다.

전투 개발자: [실제 조회 API와 값 대응표](contracts.md#전투에서-값을-읽는-실제-api).
앞으로 구현할 자동 스킬의 공통 설계 기준은 [자동 스킬 기획서](../skill-design.md)를 따른다.
현재 전투 데이터의 계약은 [contracts.md](contracts.md), 성장 상태와 작업 우선순위는
[plans.md](../../plans.md), 실행 전 확인 항목은 [checkList.md](../../checkList.md),
유물 드롭 규칙은 [유물 드롭 설계](../relic-drop-design.md)를 기준으로 한다.
신규 특성 카드의 확정 규칙과 UI 연결 방법은 [특성 카드 시스템 설계서](trait-card-design.md)에서 관리한다. 카드 공개·선택·저장·반짝임·보유 목록 이동, 보유 아이콘 툴팁과 보유 카드의 전투 효과를 연결했다. `InGameObjects/ExpSlider`는 처치할 때마다 현재 레벨·경험치 진행도를 표시하며, 실제 경험치·특성 포인트 저장은 기존 전투 종료 정산에서 한 번 처리한다.
기획자는 Main 씬의 `Tools > Cursor Hunter > Combat Balance`에서 베이스·커서 공격·스킬·몬스터·스폰·1~20단계 보스 수치를 시험한다. 기본 경로는 구매한 플레이어 특성 및 유물 효과를 사용하며 테스트 보상은 지급하지 않는다.
창 최상단에서 `실시간 테스트` 또는 `최종 설정 스탯` 모드를 선택하고, 그 아래 베이스·커서 공격·스킬·몬스터·스폰 분류에서 수치를 편집한다.
커서 공격 반경은 월드 단위로 표시하고 `−`/`+` 버튼으로 0.1씩 조절한다. 실제 반경은 1.7 → 2 → 2.5 → 3 → 3.5 → 4다. 플레이어 화면에는 대응하는 연구 단계 1~6을 표시한다. [연구 가격과 진행 시간](../v0.0.13-balance.md)을 참고한다.
`최종 설정 스탯`에서는 테스트값을 가져와 편집한 뒤 Save로 실제 기본값을 저장할 수 있다.
`실시간 테스트`는 원본을 수정하지 않으며, Save도 구매·해금·지갑·Stage 편성을 바꾸지 않는다.
유물 20종의 전투 효과·드롭·영구 보유는 현재 연결되어 있으며, Unity 실전 확인이 남아 있다. 현재 구현 기준은 [contracts.md](contracts.md)와 [현재 합류 기준](#현재-합류-기준)이다. 이전 [전투 정보 v4 인수인계](current-state-handoff-v0.0.4.md)와 [v2 개편 기록](game-information-refactor-2026-10-01.md)은 과거 자료다. Unity **6000.3.13f1**.
macOS 설치 확인: `python3 tools/open_unity.py --check`. 확인 후 같은 명령에서 `--check`를 빼면 지정 버전으로 프로젝트를 연다. 커스텀 경로는 `--editor /설치경로/Unity.app`으로 지정한다. Windows에서는 Hub에서 같은 버전을 선택한다.
런타임 씬 전략: **One Scene + 개발용 Sandbox 씬**. `App/Scenes/Main.unity`가 실제 런타임 단일 진입점이며, `CombatSandbox.unity`와 `ProgressionSandbox.unity`는 통합 런타임에 로드하지 않는 모듈별 개발·검증 씬이다.
이 폴더는 개발 협업 문서다. 요약 PDF는 이 폴더의 핵심본을 기준으로 재생성하고,
상세 기획 원문은 `docs/cursor-hunter-game-design-v0.0.4.md`에서 관리한다.

현재 상태를 처음 읽는 사람은 이 README의 `현재 합류 기준`과 [전투 계약](contracts.md)을 먼저 읽는다.
`current-state-handoff-v0.0.4.md`와 기존 PDF·캡처는 해당 시점의 과거 자료이며
이번에 재생성하지 않았다. 세부 화면·수치·에셋은 아래 상세 문서에서 확인한다.

## 누적 기록 읽기

변경이 생길 때마다 [누적 인수인계 로그](handoff-log.md)에 날짜·담당·영향 파일·검증 결과를
추가한다. 이 README는 현재 합류 방법과 소유권을 설명하고, 로그는 이전 버전의 결정을
보존한다. 현재 화면의 시각 기준은 [UI 스타일 정책](ui-style-policy.md), 신규 카드의 연결과 동작은 [특성 카드 설계서](trait-card-design.md)를 따른다. [특성 UI 에셋 매핑](trait-ui-assets.md)은 이전 화면의 에셋 참고다.

## 승기에게 전달할 순서
1. 이 문서와 [소유권·디렉토리](architecture.md)를 읽는다.
2. [연결 계약](contracts.md)을 두 사람이 확인한다. 특성 성장의 구매 상태와 스킬·몬스터 전투 스냅샷 연결은 구현되어 있다. 독립 스킬 강화, 몬스터별 표현 매핑, 화면별 성장 UX와 장기 밸런스는 `plans.md` 및 `checkList.md`에서 단계별 진행 상태를 확인한다. Main 보스 런은 1~20단계 도전·보상 정산까지 연결되어 있다. 베이비 드래곤의 기존 동작은 [프로토타입 기록](../pet-skill-design.md)에 정리되어 있다.
3. [병합 절차](workflow.md)에 따라 각자 작업 브랜치와 별도 체크아웃을 사용한다.
4. [에셋 매핑](assets.md)에서 자신의 원본 에셋을 찾아 전용 프리팹을 만든다.
5. 현재 연구 노드와 맵은 [연구 데이터 안내](../../Assets/CursorHunter/Progression/ResearchPrototype/README.md), 새 특성 카드는 [특성 카드 설계서](trait-card-design.md)를 확인한다.
6. [Stat](screenshots/trait-stat.png) · [Skill](screenshots/trait-skill.png) · [Monster](screenshots/trait-monster.png) 캡처와 [특성 UI 에셋 매핑](trait-ui-assets.md)은 이전 화면의 기록이다. 새 화면의 형태·색·글자와 결과창 개편 방향은 [UI 스타일 정책](ui-style-policy.md)을 읽는다.

| 담당 | 주 작업 | 소유하는 결과 |
|---|---|---|
| 준영 | 특성, 경제, 밸런스, 저장 | 업그레이드 UI·구매, 영구 프로필, 수치 카탈로그, 지급 확정 |
| 승기 | 일반/보스 전투 | 커서 판정, 생성, 타이머, 파훼, 스킬 실행, 전투 HUD·VFX |
| 준영(초기 통합 담당) | App, 공통 계약 | Main·화면 전환·정산 UI·설정·엔딩, 연결 및 패키지/빌드 설정 |
공통 변경은 양쪽 검토 대상으로 둔다. 담당은 작업 소유권이며 서로의 코드 열람을 제한하지 않는다.

## 현재 합류 기준

- UI 스타일 기준(2026-11-17): 기존 시각 정책은 [새 UI 스타일 정책](ui-style-policy.md)으로 대체한다. Main의 `ResearchPrototype_Canvas`, `TraitCard_Canvas`, `Artifact_Canvas` 세 화면을 함께 기준으로 한다. 결과창은 획득한 젬스톤 종류에 따라 크기를 조정하고 경험치를 마지막 행에 항상 표시한다. 과거 화면·캡처와 공급사 데모는 에셋이나 구현 기록이다.
- 새 연구의 노드 정의·표시 단위·배치 ID와 전투 적용 규칙은 [연구 노드 데이터](../../Assets/CursorHunter/Progression/ResearchPrototype/README.md)를 따른다. 레거시 연구 구매는 보관하며 새 연구 전투 효과에는 포함하지 않는다.
- Main 성장 화면의 TopMenu는 연구·유물·특성·펫·월드를 전환하며, 최초 선택은 새 연구 맵이다. 유물과 특성은 각각 `Artifact_Canvas`와 `TraitCard_Canvas`를 사용한다. [월드 스테이지](stage-selection-design.md)는 실제 맵 6종을 표시한다. 보스 포인트로 맵을 순차 구매·선택하고 하단 버튼으로 일반전 또는 보스전에 진입한다. 새 연구 프로필은 이전 구매 기록 없이 기본 몬스터로 사냥을 시작할 수 있다.
- Main 테스트 치트는 실행 중 `=`로 연다. 목록·수치와 씬 버튼을 추가할 때는 [공통 치트 추가 절차](cheat-testing.md#새-치트-추가-절차)를 따른다.
- 특성 카드 밸런스 정책: 카드의 확률·횟수·피해 배율 등 밸런스 수치는 각 카드 SO Inspector에서 관리하고, 전투 적용과 카드 설명이 같은 설정을 사용하도록 연결한다. 새 카드와 기존 카드 변경에도 이 정책을 따른다.
- 보스 도전은 1~20단계, 단계마다 30초다. Main의 BossSlider를 사용하며, 토벌 성공 시 보석 보상과 공통 결과 UI를 표시한다. 실패 시 재도전 또는 특성 화면으로 이동할 수 있다. 단계·보상은 저장되며 보스별 체력·행동·보상 목록은 `BossDefinitions`에서 조정한다. 이름은 `Data/Authoring/BossNames.xlsx`에서 관리한다. [보스 계약](contracts.md#보스-도전-2026-10-30)을 참고한다.
- 커서 기본 스탯과 실제 구매한 특성의 증가량을 런 시작 때 합산한다. 성장 노드는 보스 단계 제한 없이 연구 시작·선행 노드·젬스톤 비용으로 구매한다. 보스 진행도는 실제 보스 도전과 단계 시간 기록에만 사용한다. 스킬·몬스터·재화·유물 정의는 GameInformation v4 스냅샷을 사용한다.
- 일반 필드는 15~30초이며 자동 반경 공격·쿨타임과 일반 몬스터 10종 누적 생성을 사용한다.
- 일반·보스 타이머는 마지막 3초를 주황색과 짧은 확대로 알리고, 마지막 1초에는 빨간색으로 표시한다. 일시정지에는 전투 시계와 함께 연출이 멈춘다.
- 새 효과음은 프로젝트 마무리 단계에서 제작하고 적용한다.
- Main의 일반·보스 입장은 약 1초의 초기 몬스터 순차 팝업이 끝나면 곧바로 전투 시계·공격·스킬을 시작한다. 전투 중 새 몬스터도 약 0.25초의 스케일 팝업으로 등장한다. [입장 연출 계약](contracts.md#몬스터-생성스테이지-입장-연출-2026-11-02)을 참고한다.
- 전투 데이터에는 토네이도·헤드샷·벼락·화염 배기·마력 구체·레이저의 스킬 정의가 있다. 스킬의 성장 구매 가능 여부는 보스 진행도가 아니라 선행 연구와 젬스톤 비용으로 결정한다. Main의 보스 전투와 결과 정산은 실제 플레이 경로로 유지한다.
- 유물 20종의 고정 ID·출처 몬스터·개별 확률·효과 ID/수치와 단일 드롭 규칙이 JSON에 있다. 처치 때 미보유 유물 확률 합산 후 한 번 굴리고, 성공하면 고정 개별 확률에 비례해 하나를 선택한다. 한 런에서는 유물을 최대 하나만 획득한다. 전투 결과의 유물 ID는 재화와 함께 정산되며 PlayerPrefs 진행도 version 6에 영구 저장된다. 테스트 도구의 보유 상태도 다음 전투에 적용된다. Unity에서 실제 드롭·정산·재실행 확인은 남아 있다. 기획은 [유물 드롭 설계](../relic-drop-design.md)를 기준으로 한다.
- JSON의 기존 몬스터 behaviorType은 None=0으로 유지한다. 신규 종별 행동·스탯 프로필은
  MonsterDefinition과 MonsterBehaviorProfile 에셋에서 구성한다.
- 젬 별도 해금 트리는 제거. 일반 몬스터가 해당 젬을 공급한다.
- 노드 화면은 실제 선행 조건의 연결선, 드래그, 확대/축소를 지원한다.
- 성장 팝업은 몬스터 해금과 생산량 증가를 구분하고, 한국어 특성·처치 보상을 표시한다. 젬스톤은 각 행에서 바로 다음 등급으로 100:1 교환할 수 있으며 누르고 있으면 반복 교환한다.
- Editor Play Mode 테스트 시계는 전체 누적 시간과 현재 보스 진행 단계 시간을 나누어 표시한다. 앱/전투가 일시정지되면 멈춘다. Unity에서 개행, 음량, 성장 연출을 확인하고 새 프로필에서 알 파괴까지 약 180분, 우주 해방 후 20~30분이 걸리는지 측정한다.
- 전체 정보와 전투는 같은 최종 정보를 사용한다. JSON 복사 버튼으로 전투 시작값을 확인한다. 원본 파일 기본값과 구분한다.
- 런타임 UI는 TMP와 지역화 키·폰트 폴백을 사용한다. 문구를 추가할 때는 설정창을 예시로 한 [텍스트와 언어 전환 기준](localization.md)을 따른다. 개편 화면의 글자·색·퍼센트 표기는 [UI 스타일 정책](ui-style-policy.md)을 따른다.
- 실제 런타임·빌드 진입점은 Main.unity다.

## 데이터와 검증

- 커서 핵심 스탯 기본값: Main.unity의 PlayerCombatStatsDefaults 컴포넌트
- 그 외 초기 정보와 전체 GameInformation 구조: Assets/CursorHunter/Data/Resources/GameData/game-data.en.json
- 성장 화면 설정: Assets/CursorHunter/Data/Resources/GameData/progression-config.en.json (Combat에는 전달하지 않음)
- 한국어 키 번역: [game-data.ko.keys.json](game-data.ko.keys.json) (키만 번역 병기, 구조/값 유지)
- 한국어 상세 해설: [game-data.ko.reference.json](game-data.ko.reference.json) (비실행 문서)
- 원본 수정 후 python3 tools/build_korean_game_data_reference.py --patch 출력을 apply_patch로 적용해 두 참고본을 갱신한다.
- python3 tools/test_korean_game_data_reference.py
- python3 tools/test_combat_information_v4.py
- 문서 스키마: [game-data-document.schema.json](game-data-document.schema.json)
- 이전 balance-v2.json과 GameBalanceDefinition은 과거 호환 참고이며 런타임에서 사용하지 않는다.
- python3 tools/validate_bilingual_game_data.py
- 구조 예제: [game-information-v4.example.json](game-information-v4.example.json)
- 스키마: [game-information-v4.schema.json](game-information-v4.schema.json)
- 코드 경계: [contracts.md](contracts.md)
- python3 tools/validate_collaboration.py
- python3 tools/validate_game_information.py

현재 브랜치의 Unity 6000.3.13f1 컴파일·기능·실제 화면 검증은 [2026-10-30 QA](../qa/2026-10-30-playtest.md)를 참조한다. 장기 밸런스와 최종 청취 평가는 별도 검수 범위다.
저장은 PlayerPrefs 프로토타입이며 영속 정산 journal과 파일/클라우드 저장은 후속 작업이다.
보스 패턴·패링, 스킬별 투사체/빙결/고유 연출도 완성된 것으로 간주하지 않는다.

테스트 플래그 testModeUnlockAll과 testModeFreeUpgrades는 Main에서 껐다.
v15까지의 프로필은 기존 연구 랭크와 지갑을 유지하고 펫 보유 목록은 비어 있는 상태로 시작한다. 기존 version 5 이하의 저장은 첫 v6 저장 직전에 .before-v6 키에 원문 백업한다. v5 저장의 통화·구매·단계 값은 그대로 읽고, 신규 유물 소유 목록은 빈 목록으로 시작한다. [새 게임과 전체 초기화](contracts.md#초반-진행도) 직후에는 젬스톤 6종이 모두 0개다. 연구 없이 일반 전투에 진입할 수 있다. 일반 강화·젬 잔액·보스 단계·유물 소유 ID를 저장한다.
이전 캡처·v0.0.4 숫자 표·역할 스킬의 옛 규칙은 위 개편 기준과 충돌할 때 과거 기록으로 취급한다.
