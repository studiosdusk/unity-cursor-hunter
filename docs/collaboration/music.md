# 배경음악 연결과 재생

기존 비전투 배경음악 `PeacefulFantasyLoop.wav`와 전용 재생 진입점은 폐기했다. 게임 전용 음악 슬롯은 모두 비어 있으며 빈 슬롯은 음원을 로드하거나 AudioSource를 만들지 않는다. 효과음 풀과 배경음악은 별도다.

`Assets/CursorHunter/Audio/Resources/Audio/MusicCatalog.asset` Inspector에서 새 음악을 연결한다.

| 슬롯 | 재생 화면 |
|---|---|
| Upgrade | 연구·유물·특성·월드 등 전투 외 화면 |
| Normal Combat | 일반 전투 |
| Boss Combat | 보스 전투 |

각 슬롯에는 실제로 루프 경계를 확인한 새 AudioClip을 넣는다. Volume과 Fade Seconds는 세 곡에 공통으로 적용된다. 화면 전환은 기존 곡을 페이드아웃한 뒤 새 곡을 페이드인한다. 빈 슬롯으로 전환하면 기존 곡이 페이드아웃 후 정지한다. 하나의 AudioSource를 재사용하며 중복 재생하지 않는다. UI 루트가 비활성화되면 정지한다. 게임 진입 후 카탈로그를 수정하면 화면 전환 시 반영된다.

새 음악 제작 시 음색, 음량, 반복 경계와 실제 전환을 청취 확인한다.
