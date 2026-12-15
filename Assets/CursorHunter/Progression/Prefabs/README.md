# Progression/Prefabs
담당: 사용자 (Contracts는 공동 검토).
용도와 연결 규칙: 프로젝트 루트 docs/collaboration/architecture.md 및 contracts.md.
씬·프리팹·데이터 인스턴스는 담당자가 Unity 6000.3.13f1에서 생성한다.

## 공통 메뉴 배경

타이틀, 연구, 유물, 특성, 펫, 월드(스테이지), 설정 화면은 `ProgressionUiBackdrop.prefab`을 공유한다. `BackgroundArtwork`는 [버섯 호수](../Art/MushroomLake.png)의 원본 비율을 유지하며 화면을 채운다. 화면 아래쪽을 기준으로 맞춰 넓은 화면에서도 호수가 보인다.

채도 보정(`DesaturationOverlay`), 부유 입자(`FloatingSparkles`), 가장자리 음영(`EdgeShade`)도 공통 프리팹에 포함된다. 메뉴 배경은 입력을 받지 않으며 타이틀에서만 배경 이미지의 Raycast Target을 켠다. 설정창은 글자를 읽기 쉽도록 배경 위에 `Shade`를 한 겹 더 둔다.
