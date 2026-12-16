# 배경음악 연결과 재생

기존 비전투 배경음악 `PeacefulFantasyLoop.wav`와 전용 재생 진입점은 폐기했다. 사용자가 지정한 두 음원을 `MusicCatalog`에서 직접 참조하며, 효과음 풀과 배경음악은 별도다.

설정창의 배경음악 Slider는 `GameSettingsStore.MusicVolume`을 카탈로그 공통 `volume`에 곱하는 전역 배율로 적용한다. 기본값은 1이며 0은 음소거다. 값은 `CursorHunter.Settings.MusicVolume` PlayerPrefs에 저장되므로 진행도 초기화 때도 유지한다. 전투 중 설정창을 열어도 현재 전투 음악이 유지되며 조절값이 적용된다.

`Assets/CursorHunter/Audio/Resources/Audio/MusicCatalog.asset` Inspector에서 새 음악을 연결한다.

| 슬롯 | 재생 화면 | 음원 (`Assets/DownLoadAssets/SOund/`) |
|---|---|---|
| Upgrade | 메인·연구·유물·특성·월드 등 전투 외 화면 | `Cursor Hunter - Indie Battle.wav` |
| Normal Combat | 일반 전투 | `Cursor Hunter - Field Battle.wav` |
| Boss Combat | 보스 전투 | `Cursor Hunter - Field Battle.wav` |

Volume과 Fade Seconds는 모든 슬롯에 공통으로 적용된다. 화면 전환은 기존 곡을 페이드아웃한 뒤 새 곡을 페이드인한다. 빈 슬롯으로 전환하면 기존 곡이 페이드아웃 후 정지한다. 하나의 AudioSource를 재사용하며 각 곡을 반복한다. UI 루트가 비활성화되면 정지한다. 게임 진입 후 카탈로그를 수정하면 화면 전환 시 반영된다.

두 원본은 48kHz 스테레오 16비트 WAV다. 긴 음악을 통째로 압축 해제해 메모리에 올리는 대신 두 클립의 AudioImporter를 `Streaming`, `Load In Background` 활성, `Preload Audio Data` 비활성으로 설정한다. 기존 Vorbis 품질과 스테레오는 유지한다. 하나의 AudioSource로 필요한 곡만 재생하므로 전환 시 비동기 로딩이 완료된 뒤 재생된다. 원본은 편집하지 않았으며 실제 빌드의 메모리·전환 지연, 효과음 대비 음량과 곡의 반복 경계는 확인이 필요하다.

검증: 카탈로그의 각 GUID와 사용자 원본 파일·메타를 대조했고, 협업 검사가 통과했다. Unity API 대역으로 실제 음악 재생·설정 코드를 실행해 화면별 전환, 배경음악 슬라이더, 음소거 및 저장값 복원을 확인했다. 격리된 Unity 배치 실행은 로컬 소켓 권한 제한으로 시작하지 못했으므로 Unity Play Mode와 실제 청취 결과는 확인하지 못했다.
