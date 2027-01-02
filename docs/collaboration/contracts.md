# 런과 플레이어 상태 연결 계약 — JSON v4 (2026-10-22)

## 전투에 필요한 현재 정보만 전달한다

현재 Main은 `HuntManager.Connect Trait Screen To Combat`가 켜져 있다. 기본 전투 시작은 특성 화면의 실제 구매·해금 상태를 `GameInformation`과 `ProgressionCombatSnapshot`으로 복사해 사용한다. 커서 스탯은 기본값과 구매 증가량을 포함한 최종 `CombatSnapshot`으로 한 번만 전달한다. 스킬은 실제 해금 및 지원되는 업그레이드를, 몬스터는 실제 해금과 생산 수를 소비한다. Main 전투의 기본 버튼은 기본 Stage 로스터나 수동 테스트값으로 이 데이터를 덮어쓰지 않는다.

[game-data.en.json](../../Assets/CursorHunter/Data/Resources/GameData/game-data.en.json)은 GameInformation 구조와 비전투 초기값이다.
Main 씬의 `PlayerCombatStatsDefaults` 컴포넌트가 커서 핵심 스탯의 공통 기본값이다. 실제 반경은 1.7에서 연구 Ⅰ로 0.3, Ⅱ~Ⅴ로 각 0.5가 더해져 4가 된다. 연구 툴팁과 능력치에는 1부터 시작하는 연구 단계만 표시한다. 밸런스 v12는 v11에서 반경 1로 저장된 경우에만 기본값을 복구한다. v11에서 직접 입력한 1도 여기에 포함된다.
Main의 연구 가격과 선행 조건은 [ResearchMap_v5](../../Assets/CursorHunter/Progression/ResearchPrototype/Maps/ResearchMap_v5.asset)를 적용한 씬 배치에서 읽는다. 비용 변경 시 각 단계의 추가 재화와 씬 검증값을 같이 갱신한다. [연구 맵의 가격 기준](../../Assets/CursorHunter/Progression/ResearchPrototype/README.md#main-연구-비용-v0013)을 참고한다.
기존 성장 카탈로그의 비용·선행 조건·증가량은 [progression-config.en.json](../../Assets/CursorHunter/Data/Resources/GameData/progression-config.en.json)에 있다.
GameInformationBuilder는 기본값에 구매한 증가량을 합산해 최종 전체 정보를 만든다. Progression은
조회용 커서 증가량 스냅샷도 App에 반환하지만, Main 전투는 전체 정보에서 만든 최종
CombatSnapshot만 PlayerCombatStatsRuntime에 전달한다. Combat에서 기본값을 다시 더하지 않아
구매 증가량이 중복 적용되지 않는다.

```text
PlayerCombatStatsDefaults + progression-config.en.json + 실제 구매/지갑
 → GameInformationBuilder → 최종 GameInformation JSON
 → 검증 → ProgressionCombatSnapshot
 → App.HuntManager / RunCoordinator
 → PlayerCombatStatsRuntime captures final CombatSnapshot
 → Combat
```

현재 연구 데이터에서 스탯 노드는 공격력·반경·공격 간격·치명타 확률·필드 시간·보스 피해를 바꾼다. 토네이도·벼락·헤드샷·화염 배기·마력 구체·레이저는 보스 진행도와 무관하게 구매 가능하며, 각 스킬 피해·개수 강화 노드를 갖는다. 스킬 피해는 각 스킬의 고유 기본 피해와 구매한 스킬 피해 증가량으로 정하며, 플레이어 공격력이나 커서 공격 반경에서 파생하지 않는다. 기존 저장의 베이비 드래곤 해금·강화는 전투 스킬에서 제외한다. 현재 몬스터 노드는 출현 해금, 등장 간격과 처치 보상을 바꾼다. 적의 HP·이동·행동·외형 등 기초 전투값은 각 `MonsterDefinition`과 행동 프로필에서 읽으며, 구매 가능한 특성 노드만 그 스냅샷에 더한다.

토네이도의 이동 강화 키는 `moveSpeedWorldUnitsPerSecond`(이동 속도), `targetSearchIntervalSeconds`(탐색 주기), `turnSpeedDegreesPerSecond`(초당 최대 회전 각도), `directionChangeSeconds`(자유 이동 방향 전환 주기)다. 무작위 정지 확률과 시간은 사용하지 않는다. 기존 해금·피해·개수 연구와 저장 형식은 유지한다.

## 초반 진행도

새 게임과 전체 초기화 직후에는 젬스톤 6종이 모두 0개이며 가넷만 표시한다. 첫 연구를 구매하기 전부터 숲에서 그루터기를 사냥해 가넷을 얻을 수 있다. 시작 잔액은 `game-data.en.json`에서 읽는다. 이전 밸런스 패치에 복사된 잔액은 무시하고, 기존 프로필을 불러올 때는 저장된 잔액을 유지한다. 전투 결과의 강화 버튼은 실제 플레이 경로에서 특성 화면을 직접 연다. 수동 밸런스 테스트 경로는 로비로 돌아간다.

새 프로필에는 연구 탭만 보인다. 첫 유물을 획득하면 유물, 첫 레벨업 때 특성, 가넷 잔액이 처음으로 150개 이상일 때 펫, 보스를 처음 처치하고 정산하면 월드 탭이 각각 보인다. 월드 탭은 첫 토벌 기록(`highestBossRewarded`)으로 복원한다. 전구는 실제로 구매할 수 있는 월드가 있을 때만 켜진다. 사막 구매에는 보스 포인트 2점이 필요하다.

v20 저장의 선택 필드 `unlockedTabs`에는 열린 탭을, `seenTabGuides`에는 가이드를 표시한 탭을 기록한다. 각 탭에 처음 들어갈 때만 해당 탭의 `?` 도움말을 자동으로 열고 이후에도 `?`로 다시 볼 수 있다. 연구 도움말은 직접 연다. 모든 탭은 언어별 공통 글꼴을 사용하며 제목 54, 본문 32, 확인 42로 고정한다. 제목과 본문은 각 영역의 상하좌우 중앙에 배치한다. 이미 연 탭은 재화를 사용해도 유지하며 전체 초기화 때 두 기록을 함께 지운다. 이전 저장은 레벨·잔액·보유 유물·특성·펫·해방 월드로 탭을 복원한다.

`TutorialText.xlsx`의 11개 언어별 본문에 직접 줄바꿈을 넣는다. 특성은 포인트 획득·카드 선택·개별 리롤·황금과 다이아 카드 안내를 4줄로, 펫과 월드는 각각 3줄로 작성한다. 전투·연구·유물은 2~3줄을 유지한다. 첫 방문과 `?`는 같은 문구를 사용한다. 월드는 `tutorial.stage` 키를 유지하고 탭과 제목을 일치시킨다. 안내에는 당장 필요한 조작과 보상만 적는다.

그루터기는 기본으로 2초마다 2마리 생성된다. 일반 몬스터의 동시 생존 상한은 전 종을 합해 숲부터 공사장까지 160마리, 우주에서 1,200마리다. 생산 수와 주기는 각각 `productionCount`와 `spawnIntervalSeconds`로 정한다. 기본 체력(`hitPoints`)은 그루터기 10, 여왕벌 26, 독버섯 34, 가면유령 78, 갑옷병사 117, 눈요정 253, 벌집 381, 골렘 420, 봉오리 504, 판도라 상자 754다. 밸런스 v5~v9에서 v10으로 바꿀 때는 각 버전의 이전 기본 체력과 일치하는 값만 갱신한다. 직접 수정한 체력과 처치 보상은 유지한다. 일반 전투에서는 월드의 체력 배율을 곱하고 소수점 이하는 올림한다.

성장 노드에는 보스 단계 해금 제약이 없다. 펫·스킬·몬스터는 연구 시작점, 선행 노드와 젬스톤 비용으로 구매한다. 각 스킬은 해금 이후 독립 피해·개수 연구를 가진다. 진행도 저장은 실제 전투 타이머와 보스 도전을 위한 최고 클리어 단계를 보존한다. 보스 승리 정산은 보스 진행도와 보상을 갱신하지만 특성 연구의 구매 조건이나 노출을 바꾸지 않는다.

Main의 PlayerCombatStatsDefaults는 공격력 10, 치명타 확률 5%, 치명타 피해 배율 2배다. 공격력·치명타·몬스터 체력은 보스 해금과 묶지 않고 연구 구매와 MonsterDefinition 설정으로 관리한다. `game-data.en.json`과 MonsterDefinition의 체력은 같은 값을 사용한다. 현재 HP 초안은 계획의 P-03을 기준으로 하며, 수치가 목표 타격 수에 맞는지는 런타임 타격 분포로 확인해야 한다.

에디터와 플레이어에서 `PrototypeRunHud`는 `CombatRunController.RemainingSeconds`를 사용해 일반전과 보스전의 남은 시간을 표시한다.

특성 노드 비용은 하단 강조 영역에 젬 아이콘과 함께 표시하고, 현재 재화로 구매할 수 있는 노드만 좌상단 바깥에 배지를 표시한다. 노드 툴팁은 몬스터 특성과 실제 처치 보상만 간결히 표시하고 생산 간격 문구는 숨긴다. 보드 휠 확대 민감도는 낮췄다. 100:1 상위 젬스톤 교환은 누르고 있는 동안 반복된다.

영문 GameInformation의 현재 루트는 schemaVersion=4, balanceVersion, stats, rules, gemstones, monsters, skills, relics, relicDropRules다.
information 래퍼, progression, entities, fieldHelp, implementation은 포함하지 않는다.
한국어 두 참고본은 docs 아래에만 있으며 게임에서 읽지 않는다.
유물 UI와 효과 정의의 작성 원본은 개별 `RelicDefinition` SO다. `GameInformationJson`은 유물 DTO를 읽을 때 SO 값으로 다시 채우고 보유 상태와 무지개 깃털 누적치를 유지한다. 유물 표시 이름과 설명은 `RelicText.xlsx`에서 관리한다.

## 필드와 단위

| 영역 | 필드 |
|---|---|
| stats | attackPower, attackRadiusWorldUnits, attackCooldownSeconds, criticalChancePercent, bossDamageMultiplier, normalFieldDurationSeconds |
| rules | criticalDamageMultiplier, globalAliveLimit, perMonsterAliveLimit, bossFieldDurationSeconds |
| gemstones[6] | id, enabled, amount |
| monsters[10] | id, enabled, productionCount, hitPoints, spawnIntervalSeconds, garnetReward, gemstoneId, gemstoneAmount, gemstoneChancePercent, behaviorType |
| skills[6] | `skill.tornado`, `skill.headshot`, `skill.thunder`, `skill.flame_exhaust`, `skill.magic_ball`, `skill.laser`의 id, enabled, upgrades[statId, delta] |
| relics[20] | id, owned, dropChancePercent, effectId, effectValue, effectValue2, acquiredLevelCount |
| relicDropRules | maxPerKill=1, candidatePolicy=unownedOnly, resolution=sumFixedChanceThenWeightedPick, preserveBaseChanceAfterAcquisition=true |

HP/공격력/피해/재화는 Int64. 시간은 초, 반경은 월드 단위, 확률은 0~100이다.
productionCount는 1회 생성 마릿수다. gems.enabled는 공급 몬스터 활성 여부이며 잔액과 독립적이다.
false인 항목도 삭제하지 않고 ID로 구분한다. 배열 인덱스를 ID처럼 하드코딩하지 않는다.
일반 필드는 15~30초이며 월드가 해당 전투의 생존 상한을 정할 수 있다. 보스는 1~20단계 모두 30초이며 일반 시간 강화의 영향을 받지 않는다.

## 몬스터 생성·스테이지 입장 연출 (2026-11-02)

- 새 몬스터는 외형만 25% → 110% → 100%로 약 0.25초 동안 팝업한다. `VisualRoot/SpawnPopup`을 별도 생성해 종별 기본 크기·좌우 방향 전환·Animator와 `HitArea`의 피격 크기를 보존한다. 부활에는 재생하지 않으며 팝업 중 사망·종료·파괴 시 원래 배율로 복구한다.
- Main의 `HuntManager.playEntranceSequence`는 켜져 있다. 전투 진입 직후 몬스터 외형을 숨긴 빈 필드 → 0.1초부터 초기 몬스터 순차 팝업 → 약 1초에 전원 안착 → 실제 전투 시작 순서다. 별도의 전투 시작 안내창이나 추가 대기 시간은 없다.
- 입장 연출은 해당 전투의 초기 생성 수량·좌표·전투 난수·스폰 간격·생존 상한을 따른다. 순서만 별도 연출 난수로 섞고 마릿수에 따라 간격을 좁혀 전체 준비 시간이 늘어나지 않는다. 보스 한 마리와 재도전도 같은 입장 흐름을 사용한다. Sandbox와 전투 수명주기 단위 검증은 지연 시작을 요청하지 않으면 기존 즉시 시작 경로를 사용할 수 있다.
- 입장 중 App 세션은 `Starting`이며 Combat의 `IsEntering=true`, `IsRunning=false`, `IsPaused=true`다. `IsRunActive`와 `CurrentRunId`는 준비된 스킬·HUD의 동일 런 연결을 유지한다. 제한시간·스폰/이동/특수 행동 시계·커서/스킬/펫 피해는 진행하지 않는다. 일반 15~30초와 보스 30초는 실제 전투가 시작한 뒤 온전히 사용한다. 포기 버튼도 시작 후 활성화한다.
- App이 `RunCoordinator.FinishEntrance()`로 세션을 `Running`으로 전환한다. 초기 팝업 완료 전에는 이 전환을 거절한다. 전투 중 추가 생성은 같은 팝업만 재생하고 전투를 멈추거나 등장 무적 시간을 추가하지 않는다. 실제 일시정지와 포커스 상실은 입장 연출도 멈추며, 초기화·메뉴 이동·씬 해제는 입장 코루틴을 취소한다. 이전 RunId의 연출이 다음 런을 시작시키지 않는다.

## 중도 포기 (2026-11-02)

- Main 씬의 기존 `RetireButton`은 `HuntManager.retireButton`에 미리 할당하며, OnClick은 `EndPrototypeRun()` 한 개만 연결한다. 활성 전투(일시정지 포함)에서만 누를 수 있고 종료 직후 비활성화한다.
- 일반 전투는 `UserExit`/`Eligible`로 종료한다. 포기 직전까지 Combat에 기록된 재화·유물을 App이 정산하며, 아직 HUD에 흡수되지 않은 보석도 포함한다. 보석 회수와 기존 결과 카운트 연출을 재사용하고 획득하지 않은 재화 행은 숨긴다.
- 보스 처치 전 포기는 기존 보스 정책에 따라 보상 0/`Discard`이며 단계가 상승하지 않는다. HP 비율에 따른 부분 보상은 없다. 이미 확정된 토벌 성공·시간 만료는 후속 포기 입력으로 덮어쓰지 않는다.
- 결과 안내는 `중도 포기`, 제목은 `사냥 중도 포기` 또는 `보스 N단계 · 중도 포기`로 표시한다. 강화는 특성 화면으로, 재도전은 새 RunId로 같은 일반 스테이지/보스 단계에 진입한다. 보스 사망·성공 보석 분출은 포기에 재생하지 않는다.
- 밸런스 테스트의 포기도 누적 획득량과 결과 연출을 보여 주되 지갑에는 지급하지 않는다. 일반·보스 지급의 저장 실패는 App의 `_pendingRunSettlement`에 같은 결과를 보관하고, 결과 행동·다음 전투·메뉴 복귀 전에 재시도한다. 실패 동안 결과 행동을 다시 누를 수 있으며 성공한 결과는 같은 세션에서 중복 지급하지 않는다. 영속 정산 journal은 기존과 같이 후속 범위다.

## 펫과 용의 알 (2026-12-22)

- App은 전투 입장 전에 장착한 종의 `PetDefinition`에서 불변 `PetCombatSnapshot`을 만들고, 전투용 외형 프리팹 참조로 미리 배치된 모델을 선택한다. 전투 중 수치 변경은 다음 입장부터 적용한다. 프리팹의 크기와 위치는 타격 거리와 맵 경계에 영향을 주지 않는다.
- 피해 숫자는 같은 대상의 짧은 연속 타격만 모은다. 기본 공격과 스킬은 분리해 표시한다. 스킬·펫·특성은 같은 피해 채널을 쓰므로 단일 타격량도 같아야 합산한다. 치명타 여부와 배율이 다르면 별도로 표시한다. 크라켄의 눈과 일반 몬스터 대상 헤드샷의 처형 수치는 남아 있던 체력을 기준으로 한다.
- `MonsterDefinition`의 **펫 공격 가능**은 `SpawnSnapshot.CanBeAttackedByPets`로 전달하며 체력·생산량·생성 간격을 조정해도 유지한다. 기본값은 켜짐이고 특성 폭탄과 보물상자는 꺼져 있다. Combat은 주 대상과 추가 대상을 고를 때와 펫 피해를 적용할 때 이 값을 확인한다. 특성 폭탄은 펫 외에도 스킬의 표적 선정과 범위 피해, 다른 폭탄의 연쇄 피해에서 제외한다. 커서로는 직접 타격할 수 있다.
- Main의 동행 컨트롤러는 여섯 연구 스킬과 별도인 비활성 루트다. 전투 중에는 한 종과 그 발밑 고리만 활성화한다. 일시정지 때 고리 재생도 멈춘다. 종료 시 모델과 이펙트를 비활성화하고 다음 전투에 재사용한다.
- 공격 준비에 진입하면 주 대상을 고정한다. 타격 시점에 주 대상만 사거리 배율을 적용하며, 사망·무적·사거리 이탈로 소실된 한 타를 다른 적에게 넘기지 않는다. 추가 대상은 기본 사거리 안에서 가까운 순으로 최대 `targetCount - 1`마리까지 고른다. 대상별로 플레이어 치명타와 피해를 한 차례씩 판정한다.
- 베이비 드래곤은 근접 사거리로 순간이동하며 공격 중에는 이동하지 않는다. 대상을 처치하면 다음 표적을 찾되 공격 간격을 지킨다. 일반 전투에서는 공격 간격이 0.1초이고 반경은 기본의 1.6배다. 보스와 알 전투의 간격은 0.4초다. 이동 전후의 두 위치에 Teleport_blue 스프라이트를 재생한다.
- 일반 연구 전체와 선행 펫 여섯 종을 보유하면 용의 알을 결제할 수 있다. 각 젬의 일반 연구 최고 정상가에 1.3을 곱해 올림하고 연구 할인을 한 번 적용한다. 원래 맵의 구매 기록과 배치 식별자는 유지한다.
- 알 연구 결제 후 첫 일반전은 `RunRequest.IsDragonEggRun`으로 30초간 진행한다. HP 18,000인 알에 커서와 동행 펫만 피해를 준다. 일반 몬스터·스킬·월드 피해 배율·특성·유물은 제외한다. 알 파괴 시 `DragonEggHatched`로 즉시 종료하고 일반 정산을 표시한다. 실패·포기는 무료 재도전이다.
- v18은 알 연구, 알 파괴, 소유와 장착, 크레딧 대기를 구분한다. 파괴 시 정산 ID와 알 소진만 저장한다. 펫 탭에서 **길들이기**를 눌러 소유와 동행을 저장한다. 획득 확인 후 화면 전체를 덮는 크레딧을 재생한다. 화면을 누르면 4배속으로 올라가고 손을 떼면 원래 속도로 돌아온다. 확인과 우측 상단 X는 모두 완료 상태를 저장한 뒤 닫는다. 기존 드래곤 소유자는 알을 다시 연구하거나 영입하지 않는다.

## 저금통과 성장 저장 (2026-12-22)

- 돼지 저금통을 보유한 일반 전투에서는 100번째 몬스터 보상까지 반영한 뒤 그 시점의 젬스톤에 50%를 더한다. 월드·특성·유물 보정 후 종류별 소수점을 버린다. 특성 보물상자는 당시까지 획득한 젬스톤만 포함하고 처치 수에는 넣지 않는다. 101번째 이후의 보상, 보스전과 알 전투, 이전 지갑, 경험치와 유물에는 적용하지 않는다.
- `CombatRewardResolved.PiggyBank`로 이번 판 한 번만 확정 추가액을 보낸다. App은 즉시 저금통 연출을 재생하고 일반 결과창은 기존 시간에 표시한다. Combat의 누적액과 `RunResult.Rewards`는 이 금액을 이미 포함한다. `RunResult.PiggyBankBonus`는 100번째 처치에서 확정한 금액을 반환한다. 일반전 중도 포기도 정산 대상이며, 폐기된 전투에는 지급하지 않는다.
- 이전 `piggyBank.paidCount` 한도는 폐지했다. 처치 수와 저축액은 이월하지 않는다. 저장 실패 시 지갑과 정산 ID를 복원하고 재시도 시 한 번만 지급한다.
- 기존 특성 진행도가 있다면 초과 XP의 26~106레벨분 포인트를 보정하며 최초 v18 이상 저장 후에는 다시 보정하지 않는다. 레벨업마다 1포인트, 특성 14종의 누적 비용은 105다. v19 저장부터 새 경험치 곡선을 적용한다. 이전 진행도는 같은 레벨과 레벨 내 진행률로 환산한다.
- v20부터 특성 카드 공개 후 각 자리에서 한 번만 무료로 교체한다. `newTraitCards.candidateIds`와 사용한 자리의 비트 마스크 `rerolledSlots`를 함께 저장한다. 기존 세트는 모든 자리가 미사용으로 시작하며 `remainingRerolls`는 호환용으로만 남긴다.
- 일반 몬스터 보정은 연구로 결정한 젬 수량에 `MonsterEconomy.GemMultiplier`를 곱한 뒤 적용한다. 배율을 합성한 후 한 판 동안 같은 통화의 소수 잔여량을 다음 처치에 반영한다. 여왕벌과 독버섯은 기존 체력 보정에 4/3을 곱해 토파즈를 지급한다. 눈요정과 벌집은 기존 보정에 1.30을 한 번 더 곱해 사파이어를 지급한다. 연구 미리보기에도 같은 배율을 사용한다.

## 보스 도전 (2026-12-24)

- 연구와 외형이 같은 보스는 연구 이름을 따른다. 1단계 그루터기, 2단계 독버섯, 3단계 눈요정, 4단계 갑옷병사, 5단계 판도라 상자, 17단계 골렘이다. 이름을 수정할 때는 `BossNames.xlsx`와 실제 전투 프리팹의 원본을 함께 확인한다.

- 19단계 승리 직후 20단계 베이비 드래곤에 도전할 수 있다. [단계별 고정 체력](../v0.0.12-balance.md#보스-체력과-처치-시간)은 17단계 24만, 18단계 74만 5천, 19단계 88만 5천, 20단계 14억이다. 펫 영입이나 알 파괴는 입장 조건에 포함하지 않는다. 우주는 17단계 토벌과 월드 순차 구매가 필요하다. 월드별 비용은 숲부터 0·2·3·4·4·4점이다.
- 젬스톤, 펫 피해, 스킬 피해는 선택한 월드의 배율을 사용한다. 보스의 체력, 생성 수, 경험치, 포인트에는 적용하지 않는다. 20단계는 특례로 모든 젬스톤을 499,500개씩 한 번 지급하며 월드와 네잎클로버가 지급액을 변경하지 않는다. 모든 보스전에서 특성 보물상자를 생성하지 않는다. 5·10·15·20단계만 순간이동한다.

- Editor의 `Combat Balance`는 Main에서 `구매한 플레이어 특성 사용`(`UsePlayerProgression=true`)이 기본이다. 일반·보스 모두 매 전투 시작에 최신 구매 스냅샷의 공격력·커서·6종 스킬·유물을 적용하고, 적 수치만 편집한다. 적의 라이브 변경은 현재 플레이어와 활성 스킬을 재설정하지 않는다. 옵션을 끈 직접 입력 모드에서만 플레이어 최종값을 교체한다. 직접 입력으로 시작한 전투는 종료 후 구매 모드로 전환한다. 일반 몬스터 편성과 단계별 보스 수치는 별도로 보존한다. 보스 탭에서 1~20단계 HP·속도·시각 크기·피격 영역을 편집하고 Play 중 선택 단계를 테스트할 수 있다. 해금 제한은 테스트 설정이 있을 때만 우회하며 테스트 토벌은 지갑·저장 최고 단계·세션 최고 단계를 변경하지 않는다.
- 보스 실시간 편집은 RunId·경과 시간·남은 HP 비율·동일 개체를 유지한다. 보스는 30초·한 마리를 유지하며 일반 스폰 편성을 끼워 넣지 않는다. `최종 설정 스탯 > Save`는 보스의 다섯 수치를 해당 SO에 다른 기본값과 함께 저장한다. 이름·번역·외형·특성·보상은 보존한다. 테스트 설정 해제 시 실제 진행도와 저장된 기본값을 다시 사용한다.

- Main의 보스 도전 버튼은 `HuntManager.BeginBossRun`으로 저장된 최고 클리어 단계의 다음 단계에 진입한다. 이미 토벌한 단계로 진입하지 못하며, 20단계 완료 후에는 보스 도전 버튼을 숨긴다. 저장하지 않는 에디터 전투 밸런스 검사는 독립적으로 운영한다.
- 16단계 토벌을 정산할 때만 `requiresFieldBeforeBoss`를 저장하고 보스 버튼을 잠근다. 17단계 승리 직후에는 18단계에 도전할 수 있다. 기존 저장의 17단계 승리 후 잠금도 해제한다. 어느 월드에서든 이후 일반 전투 한 판을 시간 만료까지 진행하고 정산을 저장하면 다음 보스에 도전할 수 있다. 중도 포기·용의 알·개발용 테스트·중복 정산은 인정하지 않는다. 대기 중인 알 전투는 필수 일반전 뒤로 미룬다. 재접속해도 조건은 유지되며 이 값이 없는 기존 저장에서는 이미 열려 있던 도전 권한을 유지한다.
- 버튼용 `HuntManager.ResetBossProgress()`는 최고 클리어 단계를 0으로 저장하고 세션의 보스 단계·재도전 상태를 지워 다음 도전을 1단계부터 시작한다. 구매·지갑·기지급 RunId는 유지한다. 미정산 토벌 보상은 먼저 저장하며 저장 실패 시 초기화를 취소한다. 성공 시 진행 중인 보스전과 결과 연출을 정리하고 전투 화면에서는 메인으로 돌아간다. 연구·설정 화면 및 진행 중인 일반 전투는 유지한다.
- `Data/Resources/BossDefinitions/Boss01~20.asset`의 공통 `BossDefinition`이 체력·이동속도·외형·특성·보상을 소유한다. 수치는 초기 밸런스다. App이 전투 수치를 `SpawnSnapshot`으로 복사해 별도 `BossRoot`에 적용한다. 1~5단계는 일반 몬스터의 외형을 재사용하고 6~20단계는 `Combat/Prefabs/Monsters/BossVisuals`의 전용 외형을 사용한다.
- 1~5단계 이름은 일반 몬스터와 같은 그루터기·독버섯·눈요정·갑옷병사·판도라 상자다. 6~20단계는 촛불정령·폭탄꽃·가시선인장·일개미·사마귀·식충꽃·왕눈파리·기계잠자리·악마벌·맹독거미·돌전갈·골렘·해적유령·해골전사·베이비 드래곤 순서다. 체력바 제목에는 단계 없이 보스 이름만 표시한다. [외형 매핑](assets.md#보스-620단계-전용-외형-2026-10-30)을 참고한다.
- 5·10·15·20단계 보스는 순간이동한다. 20단계 베이비 드래곤은 동행 펫과 별도의 이동, 피격, 사망 연출을 사용한다. 토벌 제한 시간은 30초다.
- [후반 성장](../v0.0.13-balance.md)과 [토벌 보상](../v0.0.12-balance.md#첫-토벌-보상)은 우주 해방부터 알 파괴까지의 전투를 포함한다. 골렘·봉오리·판도라 상자는 처치 시 각각 경험치 10·12·22를 지급한다.
- 보스 SO의 `clearRewards`에 여섯 젬의 기본 수량을 둔다. 1~19단계는 생산 가능한 젬만 정산한다. App의 `HuntManager.CreateFirstClearRewards`는 진입 시점의 일반전 시간, 등장 간격, 생성 수, 월드 생산 배율과 유물 효과로 젬별 일반전 수확 상한을 계산한다. 그 1.5배를 올림한 값과 해당 보스의 기본 수량 중 큰 값을 `RunRequest`에 고정한다. 일회성 수입과 무작위 보너스는 상한 계산에서 제외하고 월드 젬 배율과 네잎클로버는 Combat 정산 시 한 번 반영한다. 20단계는 추가 배율 없이 여섯 젬을 499,500개씩 지급한다. 단계별 첫 토벌에만 금색 훈장 1점을 받으며, 보스 진행만 초기화한 뒤 재토벌해도 젬·보스 경험치·훈장을 중복 지급하지 않는다.
- 보스 이름 원본은 `Data/Authoring/BossNames.xlsx`의 `보스 이름` 시트다. A/B열은 `단계`/`보스 ID`, C열부터는 `ko`, `en`, `ja`, `zh-Hans` 같은 언어 코드이며 4행이 제목, 5~24행이 이름이다. 공개 언어인 `ko`와 `en`은 모두 필수다. 미공개 번역은 비워둘 수 있다. 오른쪽에 언어 열을 추가하는 것만으로 새 언어를 가져오며 언어 열·보스 행 순서는 바꿀 수 있다. 대소문자·밑줄은 정규화하고 중복 언어는 거절한다. 20개 이름은 `BossNames` 테이블에서 `<보스 ID>.name` 키로 찾는다.
- Excel 저장 후 Unity로 복귀하면 ID를 기준으로 SO의 `displayName`(기본 한국어)와 `localizedNames`(언어 코드·이름 목록)를 갱신한다. 번역 삭제/열 제거 시 SO의 이전 번역도 제거한다. 플레이 중 변경은 Edit Mode 복귀 시 반영한다. 잘못된 표는 전체 반영을 취소하고 Console에 이유를 표시한다. `Tools > Cursor Hunter > Boss Names > Open Excel / Apply Excel` 메뉴도 제공한다. 런타임에는 Unity 테이블과 호환용 SO를 사용한다.
- 설정창의 `LanguageSelectorController`가 Unity Localization에서 공개 언어를 선택하고, 변경 후 기존 화면에 `LocalizationCatalog`로 알린다. 공개 언어와 순서는 [SupportedLanguages.json](../../Assets/CursorHunter/Data/Resources/GameData/SupportedLanguages.json)에서 관리한다. 신규 화면의 엑셀·테이블 구성과 언어 추가 절차는 [텍스트와 언어 전환 기준](localization.md)을 따른다.
- 보스 이름은 선택 언어 → 상위 언어 → 한국어 순으로 찾는다(예: `zh-Hans-CN` → `zh-Hans` → `zh` → `ko`). `BossHealthPresenter`는 언어 변경 이벤트에서 표시 이름과 폰트를 갱신한다. 공용 문구는 기능별 엑셀에 새 언어 열을 추가해 확장한다. 새 문자권 폰트는 `GameData/TypographySettings`의 `localeFonts`에 등록한다(선택/상위 언어 폰트 → 기본 `sourceFont`).
- `RunRequest`/`RunResult`에 `BossStage`가 있고 결과에는 `BossId`도 복사된다. Boss 전투는 ID가 일치하는 단일 스폰만 허용하고 재생성하지 않는다.
- 30초 전에 처치하면 `BossDefeated`, 정확히 만료한 시각부터는 피해 무효다. 시간 초과·포기 시 보상은 0이며 `Discard`로 종료한다.
- Main에 사용자가 배치한 `BossSlider`는 `BossHealthPresenter`가 체력 비율·현재/최대 HP·보스 이름을 표시한다. `Text_Title`에는 단계 접두어를 붙이지 않는다. HP가 감소하면 `Text_Value`가 원래 크기의 1.2배로 커졌다가 0.18초 동안 원래 크기로 돌아온다(Inspector 조정 가능). 연속 타격은 고정 최대 배율에서 다시 시작하며 실제 시간으로 복귀한다. 첫 표시·동일 HP는 효과를 재생하지 않고 숨김·재도전 시 원래 크기로 초기화한다. 일반 전투와 결과 화면에서는 숨긴다.
- BossSlider 이름은 최대 38로 표시한다. 한국어 이름은 [한국어 폰트 테마](ui-style-policy.md#한국어-폰트-테마)에 따라 NanumSquareRound-Bold SDF의 기본 머티리얼을 사용한다. 체력은 `TypographySettings.numericFont`의 Rubik SemiBold Bold(최대 28)와 얇은 어두운 테두리를 유지한다. 가로 영역 확장·한 줄 자동 크기 조절로 긴 이름과 Int64 체력 표시를 수용하며 기존 피격 확대를 유지한다.
- 성공 시 최대 128개(풀 예산 이내)의 젬을 동시에 분출하고 HUD로 흡수한다. 보스 보상은 한 시각 오브젝트가 여러 개의 보석을 대표할 수 있으며 Int64 합계는 보존한다. 일반 전투의 1/5/10 표현은 유지한다.
- 토벌 치명타와 동시에 사망 애니메이션과 젬 분출을 시작한다. 전투 종료·보상 정산은 즉시 처리하되, 죽은 보스는 공격 판정·등록·부활 대상에서 제외한 연출용 개체로 남기고 사망 클립이 끝나면 제거한다. 사망은 실제 시간으로 재생하며 일반 몬스터의 6초 부활 유예를 기다리지 않는다. 애니메이터가 없거나 멈춘 경우에도 제한된 대기 후 정리한다. 다음 전투·메뉴 복귀·진행도 초기화는 남은 사망 연출을 취소하고, 시간 초과·포기는 사망 연출 없이 기존대로 정리한다.
- 토벌 성공 연출은 `SettlementPolicy`와 분리한다. Combat Balance의 `Discard` 성공도 동일하게 다종 젬 분출 → HUD 흡수 → 결과창을 재생한다. 테스트 결과의 수량은 연출용이며 지갑·클리어 기록은 저장하지 않는다. 실패·포기에서는 보스 분출을 재생하지 않는다.
- 성공은 사망 애니메이션과 젬 흡수가 모두 완료된 뒤 성공 팝업 → 기존 결과 UI로 진행한다. 16·20단계 성공 시 ‘일반 전투’, 다른 단계 성공 시 ‘다음 단계 도전’을 표시한다. 자동으로 다음 보스를 시작하지 않는다. 실패 시 기존 실패 팝업 → 결과 UI에서 같은 단계에 재도전할 수 있다. 공통 강화 버튼은 특성 연동 플레이에서 특성 화면으로, 수동 테스트에서는 로비로 이동한다.
- App 정산이 `TraitScreenController.GrantSettledRun`을 통해 보스 포인트·최초 보상 최고 단계·보상·유물 소유·최고 단계·연구 해금 단계·정산 RunId를 같은 version 17 저장 문서에 기록한다. 보스 브랜치의 이전 저장은 최고 단계에서 연구 해금 단계(최대 5)를 복원하고, master의 기존 연구 해금 단계와 유물 소유도 유지한다. 이전 저장에 없는 최고 단계·정산 RunId는 0/빈 목록으로 시작한다. 저장 거절 시 메모리 지급을 되돌리고 결과 행동에서 같은 정산을 재시도한다. 연구 초기화는 보스 기록을 지우지 않는다.

유물 효과 수치는 effectId가 단위를 정의한다. 퍼센트 효과의 5는 5%이며, 초·배수 값은 해당 단위를 그대로 쓴다. 예를 들어 크라켄의 눈은 effectValue2에 체력 기준 30%를 둔다.

새 프로필의 첫 일반전 두 판을 끝까지 정산하고 두 판 모두 유물 소지자가 등장하지 않은 경우에만 세 번째 일반전의 첫 일반 몬스터가 미보유 유물 중 무작위 하나를 지닌다. 보스·알·중도 이탈·테스트 전투 및 중복 정산은 세지 않는다. 소지자를 처치해야 획득하며, 이미 전부 보유한 경우에는 생성하지 않는다. 소지자를 처치하지 않아도 첫 두 판의 `introRelicAppeared`를 저장한다. 해당 값이 없는 이전 저장은 보유 유물로 추정한다. 저장값 `completedIntroFields`는 0~3이고, 기존 저장에 값이 없으면 정산 ID 수에서 최초 보상 보스 수와 부화 건을 뺀 값으로 추정한다.

확정 지급이 없는 일반전과 보스전에서는 생성 시 미보유 유물을 종류별 기본 0.01%에 망원경 보유 시 0.001%p를 더한 뒤 최고 해방 월드에 따라 0.6·0.54·0.354·0.204·0.084·0.039를 곱한 확률로 지닐 수 있다. 한 종류를 획득해도 나머지 유물의 개별 확률은 그대로다. 전투와 정산은 유물 ID로 보유 여부를 확인하며, 결과 화면에는 이번 정산에서 처음 획득하는 유물만 표시한다.

정식 [v4 스키마](game-information-v4.schema.json)와 [전체 예제](game-information-v4.example.json)를 따른다.
이전 v2/v3 예제·스키마는 과거 기록이며 v4 런 입력으로 사용할 수 없다.

## 몬스터 특성과 행동 프로필

JSON `behaviorType`과 `MonsterCombatSnapshot.BehaviorType`은 이전 데이터 호환을 위해
`Contracts.MonsterBehaviorType.None=0`으로 유지한다. 신규 특성은 Data의
`MonsterBehaviorProfile` 에셋으로 구성한다. 프로필의 체력·이동속도·비주얼 크기·명중
영역 배율은 곱해지며, 이동 모드와 특수 능력은 프로필 목록에서 마지막으로 지정한 값이
선택된다. 최종 수치는 `SpawnSnapshot`의 이동·크기·명중 영역·특수 능력 필드로 Combat에
전달된다.

```text
MonsterDefinition.BaseStats
 + MonsterDefinition.BehaviorProfiles[]
 + (MonsterCombatSnapshot.ProductionCount - initial count 1)
 → App SpawnPlan
 → SpawnSnapshot
 → MonsterRoot/MonsterBehaviorController
```

각 몬스터의 특성은 실제 전투에서 아래 설정으로 실행된다.

| ID | 이름 | 전투 특성 |
|---|---|---|
| monster.01 | 그루터기 | 기본 몬스터 |
| monster.02 | 여왕벌 | 시각·피격 영역 0.62배 |
| monster.03 | 독버섯 | 이동 속도 1.8배 |
| monster.04 | 가면유령 | 4초마다 1.2초간 사라져 피격 회피 |
| monster.05 | 갑옷병사 | 4.5초마다 1.7초간 피해 65% 감소 |
| monster.06 | 눈요정 | 3.5초마다 이동 영역 안의 무작위 위치로 순간이동 |
| monster.07 | 벌집 | 체력 2.5배 |
| monster.08 | 골렘 | 시각 크기 2배, 피격 영역 1.8배 |
| monster.09 | 봉오리 | 3.5초마다 반경 2.75 내 아군 체력을 최대 체력의 20% 회복 |
| monster.10 | 판도라 상자 | 4초마다 반경 3.5 내 쓰러진 아군을 최대 체력의 30%로 부활 |

갑옷병사의 방어막 이펙트는 활성화 직후 0.18초간 커지고 만료 직전 0.16초간 작아진다.
전투 일시정지 중에는 파티클과 크기 변화가 멈추며, 만료·사망·런 정리 시 이펙트를 즉시 숨긴다.
전투 컨트롤러의 공유 풀은 반환된 이펙트를 다른 몬스터와 같은 씬의 다음 런에서 재사용한다.

시체는 부활 가능 시간을 위해 6초 동안 유지한다. 부활한 개체는 처치 보상을 한 번만
정산하므로 반복 부활로 재화를 복제하지 않는다. 능력 시계는 런 진행 시간을 사용해
일시정지 중에는 멈춘다. 종별 외형은 `MonsterDefinition.VisualPrefab`으로 유지한다.
기존 `behaviorType` JSON 필드는 계속 0만 허용한다.

## 전투에서 값을 읽는 실제 API

아래 controller는 현재 CombatRunController, snapshot은 App이 캡처한 ProgressionCombatSnapshot이다.
전역 변수나 새로 추가한 전체 데이터 getter를 뜻하지 않는다.
특성 연동이 켜진 Main에서 HuntManager.BeginPrototypeRun은 전체 정보와 최종 CombatSnapshot을 만들고,
RunCoordinator.Start에 CombatSnapshot/스킬 목록/유물 목록/SpawnPlan을 전달한다.
CombatRunController는 PrepareRun 이후 CommitStart 이전에 특성 스냅샷의 스킬 ID와 Main의
컨트롤러 ID를 정확히 대조한다. 해금 상태는 특성 스냅샷만 사용하고, 기본 수치와 존재하는
업그레이드를 합쳐 이번 런의 RuntimeStat으로 고정한다. 스냅샷·컨트롤러가 빠지거나 해금된
스킬 준비에 실패하면 Main 런을 거부한다.
매직볼은 단일 오브젝트가 런 종료까지 유지되어 쿨타임 증가량을 받지 않는다.
기존 저장/테스트 입력과 호환되도록 `moveSpeedWorldUnitsPerSecond`, `sizeMultiplier`, `damageMultiplier`, `cooldownSeconds`, 기타 기존 전투 튜닝 ID를 계속 허용한다. 신규 성장 노드는 스킬별 `damage`, `radius`, 펫의 `simultaneousHits`를 사용한다. 이 스킬 피해값은 플레이어 공격력과 독립적인 고정 피해이며, 보스 피해 배율·치명타·유물의 자동 스킬/펫 피해 효과는 전투의 공통 피해 처리 단계에서 별도로 적용된다. 스킬 범위는 각 스킬 RuntimeStat의 반경/크기에 적용하며 플레이어 커서 반경은 사용하지 않는다. `simultaneousHits`와 `count`는 정수 증가량이어야 한다.

| 정보 | 실제 프로퍼티 |
|---|---|
| 공격력 | controller.CombatSnapshot.AttackPower |
| 반경 배율 / 월드 반경 | controller.CombatSnapshot.RangeMultiplier / GameInformation.BaseAttackRadiusWorldUnits * RangeMultiplier |
| 기본 공격 쿨타임 | controller.CombatSnapshot.AttackCooldownSeconds |
| 치명타 확률 / 피해 배율 | controller.CombatSnapshot.CriticalChancePercent / CriticalDamageMultiplier |
| 보스 피해 배율 | controller.CombatSnapshot.BossDamageMultiplier |
| 자동 공격 여부 / 주기 | controller.CombatSnapshot.AutoAttackEnabled / AutoAttackIntervalSeconds |
| 스킬 정보 | SkillCombatSnapshot의 SkillId, Unlocked, Upgrades와 각 스킬 프리팹/Main override의 BaseStat을 합친 RuntimeStat. Main 일반 런은 특성 해금 상태를 그대로 사용하며, Editor Play Mode 강제 해금 토글은 이 경로에서 무시 |
| 몬스터 생성 | SpawnPlan.Entries[i].Snapshot의 MonsterId, MaxHealth, PackSize, SpawnIntervalSeconds, AliveLimit |
| 몬스터 특성 | SpawnPlan.Entries[i].Snapshot의 MovementMode, MoveSpeed, VisualScale, SpecialAbility 및 능력 수치 |
| 가넷 / 추가 젬 보상 | SpawnSnapshot.GarnetReward / BonusDropCurrencyId, BonusDropAmount, BonusDropChancePercent |
| 유물 정의·획득 상태 | `ProgressionCombatSnapshot.Relics[i]` → `CombatRunController.RelicSnapshots[i]`: RelicId, Owned, DropChancePercent, EffectId, EffectValue, EffectValue2, AcquiredLevelCount |
| 유물 드롭 정책 | `ProgressionCombatSnapshot.RelicDropRules` → `CombatRunController.RelicDropRules`: MaxPerKill, CandidatePolicy, Resolution, PreserveBaseChanceAfterAcquisition |
| 개체 현재 체력 | MonsterCombatTarget.CurrentHealth (MaxHealth는 시작/최대 체력) |
| 런 진행 | controller.ElapsedSeconds, RemainingSeconds, DefeatedCount, GarnetEarned, EffectiveDamage |
| 이번 런의 종류별 젬 획득량 | controller.GetResourceEarned(currencyId), 미획득 종류는 0. 영구 잔액과 독립 |
| 처치 보상 표시 사건 | controller.RewardResolved(CombatRewardResolved): 원자적 기록 완료 후 RunId·런 내 순번·사망 전 몸 위치·Garnet·BonusCurrencyId/BonusAmount 전달. 같은 가넷 ID 보너스는 Garnet에 정규화. UI 완료가 실제 지급 조건이 아님 |
| 일반/보스 제한 시간 | snapshot.NormalFieldDurationSeconds / BossFieldDurationSeconds |
| 생성 상한 | snapshot.GlobalAliveLimit / PerMonsterAliveLimit |
| 전체 시작 정보 | snapshot.SourceJson → GameInformationJson.TryDeserialize (App에서만) |

CombatRunController는 현재 런의 CombatSnapshot과 RunId를 사용한다.
외부에 Skills getter나 전체 ProgressionCombatSnapshot getter는 없다.
신규 Combat 하위 시스템에는 초기화 경로에서 필요한 스냅샷을 명시적으로 전달한다.

App에서 전체 시작 정보를 검사하는 메서드 예시(기존 App 클래스 안에 넣는 예시이지 이미 존재하는 메서드는 아님):

```csharp
using CursorHunter.Contracts;
using CursorHunter.Data;

public static bool TryReadRunStartInformation(
    ProgressionCombatSnapshot snapshot,
    out GameInformation information)
{
    information = null;
    if (snapshot == null || !snapshot.IsValid ||
        string.IsNullOrWhiteSpace(snapshot.SourceJson))
        return false;

    return GameInformationJson.TryDeserialize(
        snapshot.SourceJson, out information, out _);
}
```

성공하면 information.stats.attackPower, information.monsters[i].behaviorType 등을 읽는다.
gemstones는 id == "gem.garnet" 같은 식으로 찾고 amount를 읽는다.
Data 참조가 없는 Combat 어셈블리에서 위 파싱 메서드를 호출하거나 Progression UI/PlayerPrefs를 직접 참조하지 않는다.

## 시작 정보와 현재 상태를 혼동하지 않는다

- SourceJson의 젬 amount는 시작 시 잔액. 진행 중 수익은 GetResourceEarned(currencyId)/GarnetEarned, 종료 수익은 RunResult.Rewards다.
- 전체 정보 팝업/JSON 복사는 활성 런의 SourceJson을 표시하고, 런 밖에서는 현재 프로필을 합산한다. 결과 화면에서는 마지막 런 정보가 유지될 수 있다.
- 매 타격/매 프레임 JSON 파싱이나 스냅샷 재생성을 하지 않는다.
- 배열은 런 시작 시 복사되어 읽기 전용으로 노출된다. 후속 UI 구매는 다음 런부터 반영된다.
- GameInformation DTO 자체는 생성/역직렬화용 가변 객체다. Combat에는 복사된 계약 값을 전달한다.
- Combat이 지갑을 수정하지 않는다. 보상은 RunResult.Rewards → App 정산 → Progression 저장 경로를 유지한다.

## 결과창 표시 계약

전투 타이머는 마지막 3초에 주황색으로 바뀌고, 3·2·1초 경계마다 10%까지 확대됐다 돌아온다. 마지막 1초는 빨간색으로 표시한다. 확대는 남은 전투 시간을 기준으로 하며 일시정지 중 연출도 멈춘다. 마지막 1초와 시간 만료에 별도 효과음은 재생하지 않는다.

첫 토벌 시 보상 목록 맨 위에 금색 훈장과 **보스 포인트 +1**을 표시한다. 중복 보상, 토벌 실패와 포기에는 표시하지 않는다.

`BattleResultPresentation`은 `RunResult.Rewards`에서 획득량이 양수인 젬스톤만 표시하고, 종류 수에 따라 행·아이콘·글자 크기를 조절한다. 젬스톤을 얻지 못한 경우에는 안내 문구를 표시한다. `RunResult.ExperienceEarned`는 0이어도 젬 목록 아래 마지막 행에 표시한다. 종료 화면은 배경을 어둡게 덮지 않으며 결과 패널은 확대되며 등장한다. 유물 획득 결과는 결과 패널이 나타나는 순간 어두운 입력 차단막 위에 유물 이미지·방사형 빛·발견 문구·이름과 OK를 표시한다. 보상 수량은 뒤에서 공개되며 확인 전 결과 행동은 잠긴다. OK는 발견 화면을 즉시 비활성화하고 결과 행동을 연다. 정산 및 저장 실패 재시도 경로는 바꾸지 않는다. 결과창과 종료 안내의 외형은 [UI 스타일 정책](ui-style-policy.md)을 따른다.

유물 발견 문구와 이름은 `NanumSquareRound-Bold SDF`를 사용한다. 전투 중 획득 유물 목록은 가넷 오른쪽의 같은 행에 놓고 타이머와 겹치지 않도록 너비를 제한한다. Main의 `RunRelicCollection` Inspector에서 아이콘 크기와 간격을 조정하며 실행 중 크기를 바꾸면 기존 아이콘에도 적용한다.

## 유물과 저장 호환

일반 몬스터와 보스는 생성 시 미보유 유물 중 하나를 지닐 수 있다. 일반전에서 몬스터가 소지한 아이콘은 종전의 1.5배로 표시한다. Combat은 소지자를 처치하면 `RunResult.RelicAwards`에 ID를 추가하고, App은 결과를 Progression에 전달해 젬스톤·경험치와 함께 저장한다. 효과 및 기준 확률은 [유물 효과와 전투 드롭](../relic-drop-design.md)을 따른다.
현재 저장 버전은 20이다. 첫 v6 저장 직전에 이전 원문을 cursor_hunter.progression.v1.before-v6에 한 번 백업한다. v1~v5의 화폐·구매·단계 상태는 보존하고 유물 소유 ID는 없는 것으로 시작한다.
옛 유물 구매/조각은 복원·지급·환불하지 않고 백업에만 남긴다. 일반 강화·젬은 유지한다.
유물 보정이 사라져 기존 최종 공격력·보스 배율·연동 스킬 피해가 낮아질 수 있다.

## 검증·아직 없는 기능

현재 전투 스킬은 6종이다. 성장 트리에서 모든 스킬은 보스 진행도와 무관하게 선행 연구·젬스톤 비용으로 배운다. 스킬별 연구 수치는 성장 스냅샷을 통해 전투에 전달된다. Main 씬의 Editor 테스트 토글은 실제 전투 이펙트 확인용이며 성장 구매 조건을 변경하지 않는다. 스킬별 강화의 전투 적용은 Unity에서 확인해야 한다.
스킬 고유 투사체/빙결/틱/브레스, 보스 패턴/패링, 전체 Localization, 영속 RunId journal은 미완료다.
프로세스 내 중복 정산 방지와 PlayerPrefs 저장의 기존 한계는 남아 있다.
메인 스레드 흐름을 유지하며 읽기 전용 배열만으로 전체 시스템의 멀티스레드 안전성을 주장하지 않는다.

## 신규 특성 카드 UI·진행도 (2026-11-16)

현재 진행도 저장 형식은 v13이다. 재화·연구·유물·카드·월드·보스 진행과 정산 기록을 한 프로필에 담아 저장한다. 정산 ID는 첫 등장 순서를 보존하며 중복을 제거한다. 시작 시 저장 키가 없으면 새 게임을 연다. 손상된 저장, 지원 범위를 넘는 버전, 현재 카드 목록에서 해석할 수 없는 보유·후보 ID가 발견되면 원문과 마이그레이션 백업을 보존하고 오류 화면을 연다. 업데이트나 세이브 복원 후 ‘다시 불러오기’로 시작 절차를 재시도할 수 있다. CheatUI의 명시적인 전체 초기화는 이 상태에서도 사용할 수 있다.

공동 개발 검증을 위해 0.0.5 플레이어 빌드는 각 기기의 사용자 프로필에서 처음 실행될 때 씬을 열기 전에 진행도와 이관 백업을 초기화한다. 초기화 성공과 완료 표시는 같은 PlayerPrefs 저장에서 기록한다. 이후 같은 빌드의 재실행에서는 새 진행도를 유지한다. 언어와 개발 설정은 보존하며, 에디터 Play Mode와 다른 버전은 이 초기화의 대상이 아니다. 저장 실패 시 플레이를 막고 기존 오류 화면의 다시 불러오기로 재시도한다.

Main의 `TraitCard_Canvas`는 `TraitCardCanvas`가 관리한다. `TraitScreenController.TraitCards`에서 포인트·특성 레벨·보유 ID·현재 후보·공개 상태를 조회하고, `PrepareTraitCards`, `RevealTraitCards`, `SelectTraitCard`로 저장 성공 후 변경을 확정한다. UI는 `TraitCardStateChanged`를 구독한다. `TraitCardSlot`은 `TraitCard` 현지화 테이블과 SO 수치로 제목·설명을 표시하며 실제 게임 효과를 실행하지 않는다.

Main 전투는 App의 `TraitCardCombatLoadout`에서 보유 카드 SO를 읽어 카드별 불변 `ITraitCombatEffectSnapshot`을 생성한다. Combat은 SO나 Progression을 읽지 않고 효과 모듈을 런 시작에 구성한다. 행운의 주사위는 정산 가능한 종료 시 한 번 굴려 성공하면 경험치를 배율로 계산하고, 주사위 눈·발동 여부와 결과를 `RunResult`에 고정한다. 저장 재시도에서 다시 굴리지 않으며 젬스톤은 변경하지 않는다. 일반 몬스터 경험치 증가 효과는 처치 때 적용하고 소수점을 런 안에서 누적한다. 커서 효과는 전투 시간 기준 반경 배율이며 일시정지와 입장 중에는 진행하지 않는다. 보물상자는 카드의 확률·개수와 별도 `MonsterDefinition`의 체력·외형·보상으로 생성하며 일반 몬스터 처치 수와 보스 클리어에는 포함하지 않는다.

천리안의 `PermanentCursorRangeTraitSnapshot`은 일반·보스 런의 시작부터 커서 반경에 적용한다. 주기형 커서 효과와 함께 활성화되면 증가율을 더해 연구·유물 반경에 적용하고 런 종료 시 특성 배율을 초기화한다. 일반·골드·다이아 카드 한 장의 추첨 가중치는 16:4:1이다. 신규 카드 추가 시 기존 보유·후보 ID와 이미 지불한 공개 상태를 유지한다.

`CombatRewardResolved.Sequence`는 처치 수가 아닌 해당 런의 보상 이벤트 순번이다. 보물상자 보상도 별도 순번으로 전달해 HUD의 중복 표시 방지와 경험치 표시를 유지한다. 플레이어 진행도를 사용하는 밸런스 테스트는 같은 특성 스냅샷을 사용하지만 전투 보상은 저장하지 않는다.

보물상자의 타격 크기는 `MonsterDefinition`에서 가져오고 위치는 상자 본체 스프라이트의 중심에 맞춘다. 마지막 타격 시 재화는 즉시 확정하고 대상은 등록 해제한다. 피격 시각 연출이 끝난 뒤 오브젝트를 제거하며, 전투 종료 시에는 스포너가 즉시 정리한다.

저장 version 12는 기존 필드를 보존하면서 `newTraitCards`와 `hasNewTraitCardProgress`를 추가한다. 새 카드가 없는 기존 프로필은 현재 유저 레벨에서 이미 얻었을 포인트를 한 번 초기 지급받는다. Main은 레거시 특성 효과·포인트 적립을 비활성화하지만 레거시 보유 목록과 잔액을 유지한다. `GrantSettledRun(RunResult)`는 일반 런에도 저장된 영수증 검사를 적용하며, 기존 `settledBossRunIds` 목록에 일반·보스 런 ID를 함께 저장한다. 보상·경험치·포인트·영수증의 저장 실패 시 변경을 되돌린다.

카드 공개 비용은 특성 레벨 + 1이며, 최대 3종을 공개한 뒤 한 장만 선택한다. 보유 카드는 후보에서 영구 제외하고, 후보가 2종·1종이면 남은 카드만 공개한다. UI를 나가거나 다시 실행해도 공개된 후보와 이미 지불한 비용을 유지한다. 선택 연출의 완료 여부가 획득 저장을 결정하지 않는다.

공개 버튼의 비용은 씬에 배치된 숫자와 특성 포인트 책 아이콘으로 표시한다. 구매 가능 여부에 따라 제목과 숫자를 연두색 또는 다홍색으로 갱신하고, 공개/획득 연출과 선택 대기·전체 획득 상태에서는 비용 영역을 숨긴다. 색상과 UI 참조는 `TraitCardCanvas`에서 관리하며 아이콘 원래 색상은 유지한다.

보유한 `TraitIcon`의 호버는 `TraitCardTooltip`에 카드 정의를 전달한다. 툴팁은 씬에 배치된 유물 스타일을 사용하고 `TraitCard` 현지화 문구와 해당 SO 수치를 표시한다. 화면 테두리를 벗어나거나 입력을 가로채지 않으며, 포인터 이탈·화면 종료·초기화 시 닫는다. 아이콘 도착 전에는 호버 입력을 받지 않는다.

UI 버튼용 `HuntManager.ResetTraitCardProgress()`는 `TraitScreenController.TryResetTraitCardProgress()`로 신규 보유 카드·특성 레벨·포인트·유저 경험치를 0으로 함께 저장한다. 유저 레벨은 1, 다음 공개 비용은 1이며 잠긴 후보를 최대 3장 다시 준비한다. 성공 시 `TraitCardProgressReset`으로 진행 중인 카드 연출을 정리하고 일반 상태/경험치 변경 이벤트로 UI를 갱신한다. App은 남아 있는 HUD 경험치 표시를 지운다. 저장 실패 시 이전 값을 유지하고, 재화·연구·유물·보스·레거시 카드·정산 영수증은 보존한다. UI 전용 호출이며 전투 중단 동작은 포함하지 않는다.

## 테스트 치트 메뉴 (2026-11-16)

Unity 에디터의 Main 플레이 모드에서만 `CheatMenuController`가 `=` 입력으로 숨겨진 `Cheat_Canvas`를 전환한다. 버튼과 한국어 문구는 씬에 미리 배치하고, 컨트롤러는 각 버튼을 `CheatTable`의 활성 행에 ID로 연결한다. 버튼 순서와 문구는 씬에서 편집하며 화면은 스크롤 가능하다. 특성 카드·경험치, 현재 연구 맵, 유물 초기화와 젬 6종·특성 포인트·보스 포인트 일괄 지급/0 설정을 지원한다. 유저 레벨 +1은 다음 레벨 경계까지 경험치를 지급해 특성 포인트도 1개 얻고, 최대 레벨에서는 변경하지 않는다. 일괄 재화 변경과 유물 초기화는 Progression에서 저장 실패 시 되돌린다. `master_all_research`는 현재 맵의 연구 랭크만 올린다. `clear_all_bosses`는 보스전 외부에서 최종 단계까지의 토벌 기록과 미수령 최초 처치 포인트를 반영한다. 두 기능 모두 저장 성공 후 화면을 갱신하고 실패 시 변경을 되돌린다. 정산 대기 보상은 먼저 저장하며 치트가 활성 전투를 중단하지는 않는다. 테이블 편집과 동작 범위는 [테스트 치트 메뉴](cheat-testing.md)를 따른다.

다이아 카드 등장 치트는 현재 화면에 없는 미보유 다이아 카드를 다음 재설정에서 누른 자리에 넣는다. 저장에 성공하면 해당 자리만 사용 처리하고 예약을 소모한다. 다이아가 이미 화면에 있거나 저장에 실패하면 예약을 유지한다. 예약은 현재 세션에서만 유효하다.

신규 카드의 전투 효과와 UI 연결의 상세 규칙은 [설계서](trait-card-design.md)를 따른다.
