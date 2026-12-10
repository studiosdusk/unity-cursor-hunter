# 효과음 연결과 재생

## 앞으로의 제작 기준

다음 기준은 새 지시가 있기 전까지 이 프로젝트의 오디오 작업에 적용한다. 최신 사용자 요청이 이 문서보다 우선하며, 재생 동작과 파일 연결이 바뀌면 여기에 현재 상태를 갱신한다.

- 분위기: 귀여운 판타지 세계관을 유지하되, 전투에서는 공격의 순간과 타격이 분명히 느껴지도록 한다. 기존 피드백에 따라 과도한 폭발음·유리 같은 재화음·지나치게 부드러운 전투음을 피한다.
- 현재 선택: 커서와 스킬의 치명타를 포함한 타격음은 `CombatHit`을 쓴다. 전용 명중음이 있는 스킬의 비치명타에는 전용음만 재생하고, 치명타에는 전용음과 `CombatHit`을 함께 재생한다. 일반 몬스터 처치음은 재생하지 않으며 보스 처치음은 유지한다. 젬 도착은 금화 획득 방향, 벼락은 부드럽고 낮은 음량, 레이저는 짧은 `쫑~` 계열이다. 배경음악 슬롯은 비어 있다. 구체적인 재생 참조는 현재 `SoundCatalog.asset`과 [배경음악 안내](music.md)를 확인한다.
- Stable Audio 3 효과음 프롬프트: 기본적으로 `TrackType: SFX`를 앞에 두고 소리의 원천·재질, 동작·어택·잔향, 크기와 음색·공간을 구체적으로 묘사한다. 하나의 효과에는 명확한 한 가지 주동작을 제시하고, 단순히 분위기만 나열하지 않는다. 태그는 효과를 보장하는 명령이 아니다. [공식 프롬프트 가이드](https://github.com/Stability-AI/stable-audio-3/blob/main/docs/guides/prompting.md)
- 길이와 후보: 효과에 맞는 짧은 원본을 생성하고 실제 소리가 시작되는 위치와 잔향을 확인해 필요한 구간을 자른다. 평소에는 필요한 개수만 만들고, 사용자 피드백이나 품질 문제가 있으면 방향을 바꾼 후보를 추가로 비교한다. 재현 가능한 seed 설정이 도구에 있을 때만 값을 기록한다.
- 도구 확인: 사용 가능한 Agent Audio 모델·기능은 작업 당시 `audio_status`와 도구 스키마로 확인한다. 현재 확인된 경로는 Stable Audio 3 Medium을 사용하는 로컬 MLX의 텍스트-음원 생성이다. 해당 Agent Audio 경로에서는 별도 negative prompt, seed 지정, audio-to-audio 및 inpainting이 제공되지 않는다. 지원하지 않는 설정을 적용했다고 보고하거나 다른 서비스·유료 모델을 임의로 사용하지 않는다.
- 편집과 검증: 원본 및 결과물의 무음, 시작 지연, 길이, 채널, 피크·클리핑을 확인하고 필요한 트리밍·페이드를 적용한다. 포화된 원본은 음량을 낮춘 것만으로 왜곡이 복구되지 않는다. 반복음은 실제 반복 경계도 검토한다. 생성 후보나 게임 믹스를 직접 듣지 못했다면 음색·품질을 검증했다고 주장하지 않고, 사용자에게 들을 수 있는 결과와 미확인 사항을 알린다.
- Unity 연결: 기존 `SoundEffects` 풀과 카탈로그를 사용한다. 실제 스킬 발동·적중 시점, 다수 대상의 중복, 최소 재생 간격, 동시 재생 수와 우선순위, 일시정지·전투 종료를 검토한다. 음원을 바꿀 때 기존 파일과 Unity GUID를 함부로 덮어쓰지 않는다. 협업 정적 검증과 해당 Unity 테스트의 통과 여부를 구분해서 보고한다.
- 설정창의 효과음 Slider는 `GameSettingsStore.SoundVolume`을 전역 배율로 적용한다. 각 Cue의 기존 `volume` 설정을 보존하고, 실제 재생 음량에 전역값을 곱한다. 기본값은 1이며 0은 음소거다. 값은 `CursorHunter.Settings.SoundVolume` PlayerPrefs에 저장되므로 진행도 초기화 때도 유지한다.

## 전투 스킬 효과음 적용

다섯 스킬에 각각 단발음 하나를 적용했다. 기존 벼락·레이저는 유지한다.

| 스킬 | 첫 제작 방향 | 주요 재생 시점 |
|---|---|---|
| 토네이도 | 짧고 둥근 바람 소리 | 실제 생성 순간. 지속 바람 루프는 청취 결과와 필요성에 따라 별도 검토 |
| 헤드샷 | 선명하고 압축된 마법 충격음 | 조준 시작이 아닌 실제 폭발 순간 |
| 화염 배기 | 짧은 불꽃 분출음 | 작은 커서 투사체가 실제로 발사될 때 |
| 마력 구체 | 짧은 마력 충돌음 | 적에게 피해가 적용되는 순간. 반복·다수 대상의 소리 중복 제한 |
| 베이비 드래곤 | 작은 마법 공격음 | 공격이 실제로 적중해 피해가 적용되는 순간 |

토네이도 지속 루프는 아직 연결하지 않는다. 나중에 추가한다면 여러 개가 생성돼도 공유 채널을 쓰고 실제 루프 경계를 검증한다. 마력 구체와 드래곤의 명중음은 일반 피격음을 대신하며, 치명타 시에는 `CombatHit`을 함께 재생한다. 적중하지 않거나 취소된 공격은 명중음을 재생하지 않는다.

기존 합성 효과음과 젬 수집 WAV는 제거했다. 배경음악은 별도 카탈로그를 사용하며 현재 모든 슬롯이 비어 있다. `Audio/Resources/Audio/SoundCatalog.asset`에는 특성 카드 효과음 6개, 기존 전투 효과음 5종, 신규 스킬 효과음 5종이 연결되어 있다. 별도 치명타음, 일반 몬스터 처치음과 음원이 아직 없는 슬롯은 비어 있다. 음원이 없는 요청은 재생 풀을 생성하지 않는다.

Stable Audio 3에서 새 WAV를 만들면 Unity로 가져와 카탈로그의 해당 Cue에 연결한다. 몬스터는 01~10의 피격·사망, 스킬은 발동, 토네이도는 발동과 지속 바람, UI는 클릭·강화·유물, 젬은 일반·추가, 결과는 집계로 나뉜다. `TornadoWind`와 `RewardCount`는 반복 재생이므로 실제 루프 경계를 확인한 클립을 연결한다. 새 음원을 연결한 뒤에는 실제 이벤트 타이밍과 소리 크기를 확인한다.

카탈로그의 Volume, Minimum Interval, Max Voices, Priority를 조정할 수 있다. Priority는 숫자가 작을수록 높다. 전체 AudioSource는 최초 유효 재생 시 24개를 만들고 재사용한다. 풀이 가득 차면 더 높은 우선순위 요청이 낮은 우선순위의 단발음을 대체할 수 있으며, 지속 루프는 대체하지 않는다. 동일 Cue의 재생 간격과 동시 재생 수를 제한한다. 설정은 Play Mode 진입 전에 변경한다. 이벤트 코드는 Cue를 통해서만 효과음을 요청하고 음원을 직접 생성하지 않는다.

토네이도 바람과 결과 집계는 소유자 수명에 맞춰 정지한다. 토네이도와 젬 연출은 기존 일시정지에 맞춰 자신이 시작한 음원을 정지·재개한다. BGM과 오디오 리스너는 이 풀에 포함되지 않는다.

## Stable Audio 3 제작 환경

이 작업 환경에는 Agent Audio를 통한 Stable Audio 3 Medium의 로컬 MLX 실행 환경이 준비되어 있다. `audio_status`로 선택된 모델과 준비 상태를 확인하고, `generate_audio`에 소리의 재질·동작·길이와 `no voice, no music` 등 필요한 조건을 구체적으로 전달한다. 현재 Agent Audio는 텍스트에서 WAV를 생성하며 별도의 negative prompt는 지원하지 않는다. 이 경로에서는 Small-SFX 모델을 선택할 수 없다. 모델 파일은 프로젝트에 포함하지 않고 개발자의 로컬 환경에서 사용한다.

첫 효과음을 제작할 때는 다음 순서로 작업한다.

1. 약 3초의 짧은 원본을 새 WAV 경로로 생성한다. 기존 결과를 덮어쓰지 않으며 생성 요청은 한 번에 하나씩 처리한다.
2. 생성된 파일을 확인하고 실제 효과가 시작되는 지점에 맞춰 자르고 페이드·음량을 조정한다. 피크, 무음 여부, 길이와 채널을 확인하고 실제로 청취한다. 반복음은 이어지는 경계를 따로 확인한다.
3. 완성된 WAV를 `Assets/CursorHunter/Audio/Clips/` 아래에 넣고 Unity에서 임포트한 뒤 `SoundCatalog.asset`의 해당 Cue에 연결한다. 연출 시점, 반복 제한, 일시정지와 최종 음량을 Play Mode에서 확인한다.

2026-12-08 로컬 설정 확인: 3초 시험 WAV 생성 성공, 44.1 kHz 스테레오. 이 파일은 설정 확인용이며 게임에 포함하지 않았다. 시험 파일의 피크가 거의 최대치였으므로 완성 음원은 개별 음량 확인이 필요하다. 이 확인은 음색의 적합성이나 루프 품질을 보증하지 않는다.

모델은 저장소 코드와 별도의 Stability AI Community License 및 Gemma 이용 조건이 적용된다. 모델 접근에 필요한 약관 동의는 사용자 본인이 진행하고, 상업적 사용 전 프로젝트에 해당하는 조건을 확인한다. 참고: [Medium 모델 카드](https://huggingface.co/stabilityai/stable-audio-3-medium), [Stability AI 라이선스](https://stability.ai/license).

## 특성 카드 효과음 (2026-12-08)

Stable Audio 3 Medium으로 3초 원본을 생성하고 필요한 구간을 잘라 시작·종료 페이드를 적용했다. 출력은 44.1kHz 스테레오 PCM WAV이며 파일별 피크는 약 0.72다. 완성 파일과 Unity 메타는 `Assets/CursorHunter/Audio/Clips/Trait/`에 둔다.

| Cue | 파일 | 재생 시점 |
|---|---|---|
| TraitCardFlip | CardFlip.wav | 개별 카드 뒤집기 시작 |
| TraitCardGold | CardGold.wav | 골드 카드 앞면 공개 |
| TraitCardDiamond | CardDiamond.wav | 다이아 카드 앞면 공개 |
| TraitCardSelect | CardSelect.wav | 카드 획득 저장 성공 |
| TraitCardReroll | CardReroll.wav | 재추첨 저장 성공 |
| TraitCardError | CardError.wav | 사용자의 공개·재추첨·선택에서 저장·복구 오류 발생 |

카드 공개와 재추첨은 진행도 저장이 성공해야 시작한다. 등급은 앞면이 보이는 순간에만 소리로 알려준다. 화면 종료·재설정·공개 취소는 해당 화면의 음원을 정지하며, 호버에는 소리를 붙이지 않는다. 재화 부족으로 비활성화된 공개 버튼에는 클릭 이벤트가 발생하지 않는다.

음원은 파일·파형과 Unity 재생 시점을 검증했다. 실제 청취 및 배경음악과의 음색·상대 음량 평가는 후속으로 확인한다.

## 1차 전투 효과음 초판 (2026-12-08)

아래는 초판 제작 기록이다. 현재는 아래의 재제작 버전을 사용한다.

Stable Audio 3 Medium으로 각 3초 원본을 생성해 필요한 부분을 편집하고 시작·종료 페이드를 적용했다. 파일은 `Assets/CursorHunter/Audio/Clips/Combat/`의 44.1kHz 스테레오 PCM WAV다. 일반·추가 젬은 같은 음원을 사용한다.

| Cue | 파일 | 재생 시점 |
|---|---|---|
| CombatHit | CombatHit.wav | 살아 있는 대상의 일반 피격 |
| CombatCritical | CombatCritical.wav | 치명타 판정 성공 시 일반 피격 대신 재생. 처치 치명타에는 처치음과 함께 재생 |
| CombatDeath | CombatDeath.wav | 일반 대상 처치 |
| CombatBossDeath | BossDefeat.wav | 현재 보스 ID에 일치하는 대상 처치 |
| GemCommon, GemBonus | GemCollect.wav | 젬 도착 |
| Thunder | ThunderImpact.wav | 유효 대상에 벼락이 적중하는 시점 |
| Laser | LaserFire.wav | 레이저 발사 시점 |

피격과 처치의 동시 재생 및 간격은 몬스터 종류 전체에 공통으로 적용한다. 치명타·스킬·보스 처치가 일반 피격보다 높은 우선순위를 가진다. 전투 소리는 일시정지·재개에 따르고 중도 포기 또는 다음 전투 준비 시 정지한다. 보스 처치 소리의 끝은 전투 종료 직후에도 유지된다.

파일의 길이, 파형과 피크를 확인했다. 최종 음색과 BGM 대비 음량은 실제 청취로 확인해야 한다.

## 전투 효과음 재제작 (2026-12-08)

이 절은 당시 제작 기록이다. 현재 치명타음은 문서 위쪽의 현재 선택을 따른다.

전투감이 부족하다는 피드백에 따라 Stable Audio 3 Medium으로 타격 중심의 7종을 다시 만들고 SoundCatalog를 `Assets/CursorHunter/Audio/Clips/CombatV2/`로 변경했다. 기존 초판 파일과 GUID는 복구를 위해 남겨 두되 재생에 연결하지 않는다. 일반 공격은 빠른 충격, 치명타는 강한 파열, 처치는 짧은 충격, 벼락·레이저는 각기 다른 전기 공격, 보스 처치는 무거운 붕괴를 목표로 생성했다. 젬 도착은 별도의 짧은 효과다.

44.1kHz 스테레오 PCM WAV로 트리밍하고 페이드를 넣어 파일 피크를 약 0.78로 조정했다. 원본 일부는 생성 시 최대치에 닿은 샘플이 있었으므로 피크 조정으로 원본의 포화가 복원됐다고 볼 수 없다. 실제 음색·왜곡과 다수 효과의 최종 믹스는 청취 평가가 필요하다. 일반 공격·치명타·레이저 재생 음량을 올리고 일반 처치음은 낮췄다. 기존 공통 풀·동시 재생 제한·전투 이벤트는 유지한다.

커서 공격은 일반·치명타·처치 타격 모두 `CombatHit.wav`를 사용한다. 보스 처치 시에는 보스 처치음도 별도로 재생한다. 일반 몬스터 처치음은 비활성화했으며, 스킬 피해의 치명타음은 기존 `CombatCritical`을 유지한다. 피격음의 재생 간격 및 동시 재생 제한은 동일하게 적용한다.

## 전투 효과음 조정 이력 (2026-12-08)

이 절은 이전 조정 기록이다. 현재 연결된 음원은 아래의 기준 적용 버전을 참조한다.

금화 재화 획득, 부드러운 벼락, 짧은 음높이 변화의 레이저를 목표로 Stable Audio 3 Medium에서 3종을 다시 생성했다. `Assets/CursorHunter/Audio/Clips/CombatAdjusted/`에 배치했고 기존 일반·추가 젬은 같은 음원을 사용한다. 벼락의 이벤트 재생 음량은 0.4에서 0.2로 낮췄다. 기존 트리거·풀·반복 제한은 유지한다.

일반 몬스터 처치음은 CombatDeath 카탈로그를 비우고 재생 요청도 차단했다. 커서 타격음과 스킬 치명타음은 각각의 이벤트에서 재생되며 보스 처치음은 유지한다. 새 원본에는 최대치에 닿은 샘플이 없었으며, 최종 파일의 길이·피크·무음을 확인했다. 실제 음색과 게임 내 상대 음량은 청취 확인이 필요하다.

## 제작 기준을 적용한 기존 전투음 갱신 (2026-12-08)

Stable Audio 3 Medium에서 `TrackType: SFX`와 원천·재질·동작·공간을 명시해 기존 전투 효과음 6종을 새로 생성했다. 새 파일은 `Assets/CursorHunter/Audio/Clips/CombatRefresh/`에 두고 SoundCatalog를 연결한다. 이전 버전의 음원과 GUID는 보존한다. 44.1kHz 스테레오 PCM WAV이며 생성 원본은 약 3초다. 반복 구간을 제외해 아래 길이로 편집하고 페이드를 적용했다.

| Cue | 파일 | 길이 | 제작 방향 |
|---|---|---:|---|
| CombatHit | CombatHit.wav | 0.235초 | 나무 타격의 짧은 충격 |
| CombatCritical | CombatCritical.wav | 0.55초 | 무게감 있는 타격과 짧은 마법 효과 |
| CombatBossDeath | BossDefeat.wav | 1.15초 | 묵직한 쓰러짐과 짧은 여운 |
| GemCommon / GemBonus | GemCollect.wav | 0.28초 | 금속 동전 획득 |
| Thunder | ThunderImpact.wav | 0.70초 | 작은 전기 스파크 |
| Laser | LaserFire.wav | 0.85초 | 높낮이가 움직이는 짧은 신시사이저 소리 |

커서 공격음의 통일, 일반 몬스터 처치 무음, 보스 처치음, 벼락 재생 음량과 기존 재생 제한은 유지한다. 일반·추가 젬은 같은 클립을 공유한다. 후보는 파형·길이·포화 여부로 확인했으며 직접 청취한 것은 아니다. 치명타 후보 원본에는 최대치에 닿은 샘플 2개가 있어 포화 가능성을 배제할 수 없다. 게임 내 음색·상대 음량·동시 재생은 청취 확인이 필요하다.

선택된 원본의 프롬프트는 아래와 같다. Agent Audio에는 seed 지정 기능이 없어 재생성 결과가 동일하다고 보장할 수 없다.

```text
CombatHit: TrackType: SFX, a single solid muted wooden mallet thud against a padded target, crisp onset and warm resonant body with a quick decay, dry close recording at moderate level, one isolated hit without clipping.
CombatCritical: TrackType: SFX, a single crisp close mallet striking a wooden target, a pronounced punchy low-mid body with a quick magical crackling accent, short fast decay, clean moderate recording with headroom, isolated fantasy game critical hit.
BossDefeat: TrackType: SFX, a single heavy wooden creature collapsing with a deep rounded impact, short crunchy crack and a gentle magical airy tail, close recording, no musical flourish, stylized fantasy boss defeat.
GemCollect: TrackType: SFX, a single small gold coin dropping onto a handful of metal coins in a purse, warm crisp metallic clink with a brief jingle and fast decay, close dry game currency pickup.
ThunderImpact: TrackType: SFX, a small electric spark snapping once, soft short crackle with a light airy thump and quick decay, close dry recording, gentle fantasy lightning magic.
LaserFire: TrackType: SFX, a single gentle bright electronic synthesizer chirp, a short rounded high pitch glides up then down like pyong, soft onset and brief fading tail, isolated clean signal recorded at moderate level.
```

## 다섯 전투 스킬 효과음 (2026-12-08)

Stable Audio 3 Medium으로 약 3초 원본을 생성하고 단발 구간을 편집해 `Assets/CursorHunter/Audio/Clips/CombatSkills/`에 44.1kHz 스테레오 PCM WAV로 저장했다. 시작·종료 페이드를 적용하고 피크를 약 0.7로 조정했다. 기존 파일과 GUID는 보존한다.

| Cue | 파일 | 길이 | 적용 시점 |
|---|---|---:|---|
| TornadoCast | TornadoCast.wav | 0.44초 | 토네이도 생성 묶음당 한 번 |
| Headshot | HeadshotImpact.wav | 0.65초 | 투사체 폭발 |
| FlameExhaust | FlameExhaust.wav | 0.32초 | 화염 투사체 발사 묶음당 한 번 |
| MagicBall | MagicBallHit.wav | 0.14초 | 마력 구체의 실제 피해 적용 |
| Pet | BabyDragonHit.wav | 0.42초 | 베이비 드래곤의 실제 피해 적용 |

각 Cue는 기존 24개 AudioSource 풀을 사용한다. 최소 간격은 화염이 0.1초, 나머지는 0.12초이고, 동시 재생 수는 헤드샷이 2개, 나머지는 1개다. 헤드샷의 우선순위는 20, 화염은 60, 마력 구체는 80, 드래곤과 토네이도는 70이다. 전투 소유자의 일시정지·종료를 따른다. 토네이도 지속 바람 슬롯은 비어 있다.

선정한 생성 프롬프트:

- 토네이도: `TrackType: SFX, a single small rounded gust of wind curls into a fantasy whirlwind, soft airy swish with a brief low-mid pulse and fast natural fade, close dry recording with headroom, short isolated action game effect, no voice, no music.`
- 헤드샷: `TrackType: SFX, a single focused magical projectile impact, crisp sharp crack with a compact punchy low-mid thump and a brief sparkling tail, short dry close recording, playful fantasy game special attack, no voice, no music.`
- 화염 배기: `TrackType: SFX, a single small burst of flame shoots forward, soft airy fwoosh with a brief warm crackle, a clear quick attack and short decay, close dry fantasy game projectile sound, no voice, no music.`
- 마력 구체: `TrackType: SFX, a single small magical energy orb lightly taps a wooden target, a rounded bouncy pop with a gentle midrange impact and a very quick decay, close dry recording at moderate level, clean fantasy action game one-shot, no voice, no music.`
- 베이비 드래곤: `TrackType: SFX, a baby dragon's small magical attack hits with a single playful pop, rounded soft punch and brief airy magical sparkle, clear short decay, close dry cute fantasy action game sound, no voice, no music.`

마력 구체의 첫 원본은 포화되어 다른 후보를 선정했다. 최종 선정한 헤드샷 원본에는 최대치에 닿은 샘플 한 개가 있으며, 음량 조정으로 원본 포화가 복구되지는 않는다. 생성 음색과 실제 게임의 상대 음량·왜곡은 청취 확인이 필요하다.
