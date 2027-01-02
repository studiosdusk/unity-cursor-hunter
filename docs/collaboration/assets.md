> 현재 전투 스킬은 [자동 스킬 기획서](../skill-design.md)의 토네이도·헤드샷·벼락·화염 배기·마력 구체·레이저다. 각 스킬의 컨트롤러와 전투 오브젝트는 프로젝트 소유 프리팹이다.

| 현재 스킬 | 컨트롤러 | 전투 오브젝트 | 시각 원본 |
|---|---|---|---|
| `skill.tornado` | [TornadoSkillController.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/TornadoSkillController.prefab) | [TornadoObject.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/TornadoObject.prefab) | [FX_SnowTornado_Loop.prefab](../../Assets/DownLoadAssets/Eric%20VFX%20Studio/Game%20VFX%20-%20Tornado%20Collection/Prefab/URP/FX_SnowTornado_Loop.prefab) |
| `skill.headshot` | [HeadshotSkillController.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/HeadshotSkillController.prefab) | [HeadshotEffect.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/HeadshotEffect.prefab) | [FX_Aim_Explode_Visual.prefab](../../Assets/DownLoadAssets/Eric%20VFX%20Studio/Game%20VFX%20-%20Cartoon%20Skill%20Collection%20Vol2/Prefabs/URP/FX_Aim_Explode_Visual.prefab) |
| `skill.thunder` | [ThunderSkillController.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/ThunderSkillController.prefab) | [ThunderEffect.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/ThunderEffect.prefab) | [FX_Cartoon Thunder_Visual.prefab](../../Assets/DownLoadAssets/Eric%20VFX%20Studio/Game%20VFX%20-%20Cartoon%20Skill%20Collection%20Vol2/Prefabs/URP/FX_Cartoon%20Thunder_Visual.prefab) |
| `skill.flame_exhaust` | [FlameExhaustSkillController.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/FlameExhaustSkillController.prefab) | [FlameExhaustProjectile.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/FlameExhaustProjectile.prefab), [FlameExhaustHitEffect.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/FlameExhaustHitEffect.prefab) | [FX_MagicSlash02_Fire.prefab](../../Assets/DownLoadAssets/Eric%20VFX%20Studio/Game%20VFX%20-%20Magic%20Slash%20Collection/Prefabs/URP/FX_MagicSlash02_Fire.prefab) |
| `skill.magic_ball` | [MagicBallSkillController.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/MagicBallSkillController.prefab) | [MagicBallObject.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/MagicBallObject.prefab) | [Magic_Sphere_blue_Visual.prefab](../../Assets/DownLoadAssets/118%20sprite%20effects%20bundle/25%20sprite%20effects/_prefabs/Magic_Sphere_blue_Visual.prefab) |
| `skill.laser` | [LaserSkillController.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/LaserSkillController.prefab) | [LaserEffect.prefab](../../Assets/CursorHunter/Combat/Prefabs/Skills/LaserEffect.prefab) | [Lazer_normal_Visual.prefab](../../Assets/DownLoadAssets/118%20sprite%20effects%20bundle/15%20effects/_prefabs/Lazer_normal_Visual.prefab) |

[벼락 연출](../skill-design.md#9-벼락-코어-구현)은 `ThunderEffect` 안에서 원본 파티클을 재사용한다. 줄기는 [ThunderBolt.mat](../../Assets/CursorHunter/Combat/Art/ThunderBolt.mat)와 [ThunderBolt.shader](../../Assets/CursorHunter/Combat/Art/ThunderBolt.shader)로 [Electricity Cycle 2](../../Assets/DownLoadAssets/118%20sprite%20effects%20bundle/Electricity/_textures/Electricity_Cycle_2_SpriteSheet.png)를 세로로 재생한다. 중첩 프리팹의 `lighting` 방출기는 Quad를 사용하고, 셰이더가 파티클 수명에 맞춰 4×2 시트의 첫 6칸만 읽는다. 기본 중심색은 흰색, 외곽색은 하늘색이다. 지면 충격파는 보조 발광 파티클을 `ImpactRing`으로 재사용하고 `FX_MagicLightning_Exp`의 `Particle_Circle_17x` 머티리얼을 연결했다. 공급사 에셋은 그대로 유지한다.

Main에는 여섯 연구 스킬과 별도로 [동행 펫 컨트롤러](../../Assets/CursorHunter/Combat/Prefabs/Skills/PetSkillController.prefab)를 비활성 루트로 배치한다. [펫 7종](../../Assets/CursorHunter/Combat/Prefabs/Pets)은 각각 [PetGroundRing](../../Assets/CursorHunter/Combat/Prefabs/Vfx/PetGroundRing.prefab)을 발밑에 포함한다. 이 프리팹은 `MagicCircle12_Blue`의 육각별 문양을 사용한다. 공급사 원본은 유지하고 중첩 프리팹에서 사용하지 않는 루트 방출기와 렌더러만 제외한다.

> 2026-10-01 변경: 아래 v0.0.4 본문은 개편 전 기록입니다. 기존 캡처는 현재 UI 검증 자료가 아닙니다.

# 에셋 후보와 기획 매핑

파일 경로와 GUID를 확인한 목록이다. 렌더링·애니메이션·머티리얼 호환성은 Unity에서
확인한다. GUI Lobby 미리보기는 후보 확인에만 사용했다. 아래 특성 화면의 프레임·셀·색상
설명은 이전 화면 구현을 위한 레거시 참고이며 현재 UI 스타일을 정의하지 않는다.
최신 시각 기준은 [UI 스타일 정책](ui-style-policy.md)의 연구·특성 카드·유물 세 화면이다. Main 최상위 메뉴에는 젬스톤을 표시하지
않으며, 게임 시작 후 특성·전투·정산 화면에는 해금된 종류만 표시한다.

## 재사용 방식

2026-11-16 특성 보유 아이콘의 `TraitOwnedTooltip`은 Main의 `Artifact_Canvas`에 배치된 유물 툴팁을 게임 소유 씬 오브젝트로 복사해 사용한다. 제목·설명 영역과 기존 한국어 글꼴을 유지하며 특성 설명에 맞춰 높이를 조정한다. 공급사 원본과 유물 툴팁은 변경하지 않는다.

2026-11-07 Main 하늘 배경은 게임 소유
[IsometricSkyBackdrop.prefab](../../Assets/CursorHunter/Combat/Prefabs/Maps/IsometricSkyBackdrop.prefab)을 사용한다.
원본은 `GUI Pro-SimpleCasual/ResourcesData/Sprites/Demo` 아래의
`Demo_Background/Background_01.png`와 `Demo_Image/Image_Cloud_00.png`, `Image_Cloud_01.png`다.
`IsometricSky_Unlit.mat`과 SpriteRenderer tint로 청록색 톤을 만들며 원본 이미지/임포터는 보존한다.
구름 4개는 맵 뒤에서 천천히 이동하고 전투 일시정지 때 정지한다.
우주에서는 구름을 숨기고 `Combat/Art/Maps/IsometricSpace/IsometricStarfield.mat`을 하늘 렌더러에 적용한다. 고리 행성은 기존 `2D Maps - Age Battle Stages/Sprite/Prop/n/n_planet.png`를 사용한다.
조정 방법은 [맵 README](../../Assets/CursorHunter/Combat/Prefabs/Maps/README.md#하늘-배경)에 기록했다.

2026-10-28 젬 수집은 Main의 `GemstoneCollectionController`가
[GemstoneFlyView.prefab](../../Assets/CursorHunter/App/Prefabs/GemstoneFlyView.prefab)을 미리 풀링하고
기존 `GemstoneIconCatalog`의 Sprite를 종류별로 지정한다. 소/중/대는 1/5/10을 나타내며
착점은 각 수량 TMP 중심이다. 설정 및 검수 방법은 [젬 수집 구현 기준](../gemstone-collection-presentation-design.md)을 따른다.

전투 중 획득 유물은 Main의 `UICanvas/InGameObjects/GemStoneLists/RunRelicCollection`에 표시한다. 가넷과 같은 행에서 타이머 전까지 배치되며, `Icon Size`와 `Icon Spacing`으로 조정한다. 기본 크기는 40이다.

현재 효과음은 공통 SoundCatalog와 공유 풀을 사용한다. 특성 및 1차 전투 효과음의 재생 시점과 음원은 [효과음 연결과 재생](sound-effects.md)에 기록한다. 기존 합성음과 젬 수집음은 제거했다.

배경음악은 MusicCatalog의 강화·일반 전투·보스 전투 슬롯으로 연결한다. 메인과 전투에는 사용자가 지정한 서로 다른 곡을 사용하며 보스도 전투 곡을 쓴다. 상세 내용은 [배경음악 연결과 재생](music.md)을 따른다.

원본 Assets/DownLoadAssets는 기본적으로 보존한다. 각 모듈 소유 폴더에 Variant 또는 시각 래퍼를 만든다. GUID는 원본 추적용이며 런타임 로더 구현이 아니다.
2026-10-30 전투 몬스터의 `MonsterDefinition.visualPrefab`과 특성 화면의
`monsterIcons`는 같은 종의 아트 원본을 사용한다. 전투 시각 Variant가 있는 종은
`Combat/Prefabs/Monsters/Visuals`에서 원본 프리팹을 감싼다. 일부 Variant는
Dead 클립을 Override하고, 나머지는 원본 Animator를 사용한다.
여왕벌은 Fly/Bat 계열에서 Bee_Honey로 수정해 이름과 외형을 일치시켰다.
2026-10-05 사용자 요청에 따라 예외적으로 `EnemyMonster 2/Animations`의 17종 Animator Controller에 Walker와 같은 전이·파라미터를 직접 적용했다. 각 종의 클립, 컨트롤러 GUID, 50개 프리팹 연결은 유지한다.
아래 링크의 에셋을 Unity에서 선택한 뒤 스프라이트 모드, pivot, 픽셀 크기, sorting, URP 머티리얼, emission/loop/stop을 점검한다.

| 기획 ID | 담당 | 특성 화면 적용 에셋 |
|---|---|---|
| ui.progression.backdrop | Progression | [`ProgressionUiBackdrop.prefab`](../../Assets/CursorHunter/Progression/Prefabs/ProgressionUiBackdrop.prefab)에 [MushroomLake.png](../../Assets/CursorHunter/Progression/Art/MushroomLake.png), 채도 보정, [부유 입자](../../Assets/DownLoadAssets/Casual_VFX/Cartoon%20Casual%20VFX%20Pack/Textures/sparkle6_blue.png), 가장자리 음영을 함께 배치 |
| ui.trait-card.flash | Progression | [FX_CardFlash_B.prefab](../../Assets/DownLoadAssets/Eric%20VFX%20Studio/Game%20VFX%20-%20Card%20Effects%20Collection/Prefabs/URP/FX_CardFlash_B.prefab)을 [TraitCardRevealBaker](../../Assets/CursorHunter/Progression/Editor/TraitCardRevealBaker.cs)로 24프레임 렌더링한 [CardFlashBlue.png](../../Assets/CursorHunter/Progression/Art/TraitCards/CardFlashBlue.png)와 색상 변형 [CardFlashGold.png](../../Assets/CursorHunter/Progression/Art/TraitCards/CardFlashGold.png). Overlay UI에서 골드·다이아 공개와 카드 선택 순간에 등급별 섬광을 재생한다. |
| ui.trait-card.diamond-burst | Progression | [light2_white.png](../../Assets/DownLoadAssets/Casual_VFX/Cartoon%20Casual%20VFX%20Pack/Textures/light2_white.png)를 중심 빛으로 사용하고, 청록빛 광선·결정·확산 고리를 한 UI 메시로 그린다. 다이아 앞면이 나타나는 순간에만 재생한다. |
| ui.trait-card.point-cost | Progression | [Item_Book_01_Purple.png](../../Assets/DownLoadAssets/IconPack/2D%20Minimal-IconPack/Icons/128/Item_Book_01_Purple.png): 특성 카드 공개 비용 숫자 옆에 표시하는 포인트 아이콘. |
| trait-card.farsight.icon | Progression | [Item_Eye_01.png](../../Assets/DownLoadAssets/IconPack/2D%20Minimal-IconPack/Icons/512/Item_Eye_01.png): 다이아 등급 천리안 카드와 보유 목록 아이콘. |
| gem.garnet | Progression | [ItemIcon_Gem_Pentagon_Red.png](../../Assets/DownLoadAssets/GUI-CasualFantasy/ResourcesData/Sprites/Components/Icon_ItemIcons/512/ItemIcon_Gem_Pentagon_Red.png) |
| gem.topaz | Progression | [ItemIcon_Gem_Pentagon_Yellow.png](../../Assets/DownLoadAssets/GUI-CasualFantasy/ResourcesData/Sprites/Components/Icon_ItemIcons/512/ItemIcon_Gem_Pentagon_Yellow.png) |
| gem.amethyst | Progression | [ItemIcon_Gem_Pentagon_Purple.png](../../Assets/DownLoadAssets/GUI-CasualFantasy/ResourcesData/Sprites/Components/Icon_ItemIcons/512/ItemIcon_Gem_Pentagon_Purple.png) |
| gem.sapphire | Progression | [ItemIcon_Gem_Pentagon_Blue.png](../../Assets/DownLoadAssets/GUI-CasualFantasy/ResourcesData/Sprites/Components/Icon_ItemIcons/512/ItemIcon_Gem_Pentagon_Blue.png) |
| gem.diamond | Progression | [ItemIcon_Gem_Pentagon_Green.png](../../Assets/DownLoadAssets/GUI-CasualFantasy/ResourcesData/Sprites/Components/Icon_ItemIcons/512/ItemIcon_Gem_Pentagon_Green.png) *(프로토타입 임시 색상)* |
| ui.trait.node | Progression | 런타임 4면 선 + 평면 Image (`TraitScreenController.cs`) |
| ui.trait.drag-cursor | Progression | 별도 커서 에셋을 사용하지 않음 — 보드 드래그 중에도 운영체제 기본 포인터 모양과 크기를 유지 |
| ui.trait.tabs | Progression | 레거시 프레임 참고: [회색](../../Assets/DownLoadAssets/GUI-CasualFantasy/ResourcesData/Sprites/Components/Frame/ItemFrame01_Demo_Gray.png) / [초록](../../Assets/DownLoadAssets/GUI-CasualFantasy/ResourcesData/Sprites/Components/Frame/ItemFrame01_Demo_Green.png) / [보라](../../Assets/DownLoadAssets/GUI-CasualFantasy/ResourcesData/Sprites/Components/Frame/ItemFrame01_Demo_Purple.png). 현재 Main 메뉴의 시각 기준은 [UI 스타일 정책](ui-style-policy.md)을 따른다. |
| ui.boss.hp | App | 사용자가 Main에 배치한 [BossSlider.prefab](../../Assets/DownLoadAssets/Casual_GUI/GUI%20Pro-SimpleCasual/Prefabs/BossSlider.prefab). `BossHealthPresenter`는 한국어 이름에 외곽선 없는 NanumSquareRound-Bold SDF를 사용하고 체력에는 테두리가 있는 Rubik 숫자를 사용한다. 바 배치와 공급사 원본은 유지하고 두 텍스트의 가로 영역만 런타임에서 확장한다. |
| ui.font.damage | Combat | [일반](../../Assets/CursorHunter/UI/Scripts/DamageText/MuseoModerno%20Damage%20Normal.asset)과 [치명타](../../Assets/CursorHunter/UI/Scripts/DamageText/MuseoModerno%20Damage%20Critical.asset)는 각각 MuseoModerno Transpar 46과 Red 64 Light의 전투 표시용 사본이다. 일반 숫자 안쪽은 흰색이고 치명타는 원본 색상이다. 소수점과 축약 단위도 각 아틀라스에 포함한다. |
| ui.font.numeric | Data | [Rubik-SemiBold SDF.asset](../../Assets/DownLoadAssets/Casual_GUI/GUI%20Pro-SimpleCasual/ResourcesData/Fonts/Rubik-SemiBold%20SDF.asset). 기존 결과창의 숫자 글꼴을 `TypographySettings.numericFont` 기본값으로 지정하고 BossSlider 체력 숫자에 사용 중이다. 한글 제목은 `sourceFont`/`localeFonts`와 Bold를 사용한다. |
| boss.shared-root | Combat | [BossRoot.prefab](../../Assets/CursorHunter/Combat/Prefabs/Monsters/BossRoot.prefab). 공통 전투 판정·행동을 사용하고 BossDefinition의 외형을 합성. |
| field.normal | Combat | [Map_3_Jungle Age.prefab](../../Assets/DownLoadAssets/Map/2D%20Maps%20-%20Age%20Battle%20Stages/Prefabs/Landscape/Map/Map_3_Jungle%20Age.prefab) |
| field.boss | Combat | [Map_13_Medieval Age.prefab](../../Assets/DownLoadAssets/Map/2D%20Maps%20-%20Age%20Battle%20Stages/Prefabs/Landscape/Map/Map_13_Medieval%20Age.prefab) |
| monster.shared-root | Combat | [MonsterRoot.prefab](../../Assets/CursorHunter/Combat/Prefabs/Monsters/MonsterRoot.prefab) |
| monster.behavior-profile.basic | Data | [Basic.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/Basic.asset) — 기본 이동 프로필 |
| monster.behavior-profile.fast | Data | [Fast.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/Fast.asset) |
| monster.behavior-profile.high-health | Data | [HighHealth.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/HighHealth.asset) |
| monster.behavior-profile.small | Data | [Small.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/Small.asset) |
| monster.behavior-profile.large-slow | Data | [LargeSlow.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/LargeSlow.asset) |
| monster.behavior-profile.circular | Data | [Circular.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/Circular.asset) |
| monster.behavior-profile.vanish | Data | [Vanish.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/Vanish.asset) |
| monster.behavior-profile.shield | Data | [Shield.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/Shield.asset) |
| monster.shield-effect | Combat | [MonsterShieldEffect.prefab](../../Assets/CursorHunter/Combat/Prefabs/Vfx/MonsterShieldEffect.prefab) · [FX_AirBall_B 원본](../../Assets/DownLoadAssets/Eric%20VFX%20Studio/Game%20VFX%20-%20Shield%20Collection/Prefabs/URP/FX_AirBall_B.prefab) |
| monster.behavior-profile.teleport | Data | [Teleport.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/Teleport.asset) |
| monster.behavior-profile.healer | Data | [Healer.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/Healer.asset) |
| monster.behavior-profile.resurrector | Data | [Resurrector.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/Resurrector.asset) |
| monster.behavior-profile.giant | Data | [Giant.asset](../../Assets/CursorHunter/Data/Resources/MonsterBehaviorProfiles/Giant.asset) |
| monster.golem | Combat | [Golem_Tree.prefab](../../Assets/DownLoadAssets/MonsterAsset/2D%20Minimal-EnemyMonster/EnemyMonster%202/Prefabs/Golem/Golem_Tree.prefab) |
| boss.v4 | Combat | [Golem_Iron.prefab](../../Assets/DownLoadAssets/MonsterAsset/2D%20Minimal-EnemyMonster/EnemyMonster%202/Prefabs/Golem/Golem_Iron.prefab) |
| skill.fireball | Combat | [FX_AOE_Fireball.prefab](../../Assets/DownLoadAssets/Eric%20VFX%20Studio/Game%20VFX%20-%20Stylized%20AOE%20Bundle/Prefabs/URP/FX_AOE_Fireball.prefab) |
| skill.hurricane | Combat | [FX_AirTornado_Loop.prefab](../../Assets/DownLoadAssets/Eric%20VFX%20Studio/Game%20VFX%20-%20Tornado%20Collection/Prefab/URP/FX_AirTornado_Loop.prefab) |
| skill.lightning | Combat | [lightning1_yellow.png](../../Assets/DownLoadAssets/Casual_VFX/Cartoon%20Casual%20VFX%20Pack/Textures/lightning1_yellow.png) |
| skill.freezing | Combat | [FX_SnowTornado_Loop.prefab](../../Assets/DownLoadAssets/Eric%20VFX%20Studio/Game%20VFX%20-%20Tornado%20Collection/Prefab/URP/FX_SnowTornado_Loop.prefab) |
| skill.dragon-breath | Combat | [fire2.png](../../Assets/DownLoadAssets/Casual_VFX/Cartoon%20Casual%20VFX%20Pack/Textures/fire2.png) |
| hit.basic | Combat | [hit5_white.png](../../Assets/DownLoadAssets/Casual_VFX/Cartoon%20Casual%20VFX%20Pack/Textures/hit5_white.png) |
| hit.triple | Combat | [hit1_purple.png](../../Assets/DownLoadAssets/Casual_VFX/Cartoon%20Casual%20VFX%20Pack/Textures/hit1_purple.png) |
| parry.marker | Combat | [magic_circle6_white.png](../../Assets/DownLoadAssets/Casual_VFX/Cartoon%20Casual%20VFX%20Pack/Textures/magic_circle6_white.png) |

## 레거시 특성 화면 아이콘 참고

이 절은 이전 특성 화면의 연결 기록이다. 새 화면의 시각 정책은 [UI 스타일 정책](ui-style-policy.md)을 따른다.
당시 특성 화면의 통일감을 위해 노드 아이콘은 가능한 한 `Icon_ItemIcons/512` 또는 이름에
`_512`가 붙은 512px 스프라이트를 사용한다. 현재 적용한 512px 아이콘은 임포터의
텍스처 압축을 끄고, 원본 PNG는 수정하지 않는다. 폰트는
`Assets/CursorHunter/Progression/Runtime/Fonts/NanumGothic.ttf`(동적 48pt)를 사용하며,
`TraitScreenController`는 Canvas 픽셀 퍼펙트와 1.18배 글자 배율을 적용한다. 작은
원본 아이콘을 확대해 생기는 흐림은 새 매핑에 사용하지 않는다.

| 역할 | 적용 스프라이트 | 번호 |
|---|---|---|
| 공격력 | `ItemIcon_Weapon_Sword.png` | AS-09904 |
| 공격 반경 | `UI_ETC_Target_02_Blue.png` | AS-12757 |
| 공격 간격 | `UI_Common_Speed_02_White.png` (512px) | 런타임 매핑 |
| 치명타 | `Neture_Fire_02_Red.png` (512px) | 런타임 매핑 |
| 젬 수집 | `ItemIcon_Bag01.png` | 기존 매핑 유지 |
| 보스 피해 배수 | `UI_Play_Skull_03.png` (512px) | 런타임 매핑 |
| 일반 필드 시간 | `Item_Clock_01_Silver.png` (512px) | 런타임 매핑 |
| 젬 교환 | `PictoIcon_Refresh.Png` (512px) | 상위 등급 젬 공급원 해금 시 표시 |

특성 화면의 스킬 노드 아이콘은 현재 구현된 자동 스킬 기준으로 통일한다. Main 씬의
`skillIcons[0..5]`은 토네이도·헤드샷·벼락·화염 배기·마력 구체·레이저 순서이며,
베이비 드래곤은 `petIcon`을 사용한다. 전체 배열과 GUID는
[특성 UI 에셋 매핑](trait-ui-assets.md)과 [asset-map.json](asset-map.json)에 반영한다.

| 스킬 | UI 아이콘 | 번호 |
|---|---|---|
| 토네이도 | `Misc_Wing_01.png` | AS-12485 |
| 헤드샷 | `Gear_Bow_01.png` | AS-10409 |
| 벼락 | `Stat_Skill_01.png` | AS-12514 |
| 화염 배기 | `Misc_Fire_01_Red.png` | AS-12435 |
| 마력 구체 | `Economy_Gem_07_Blue.png` | AS-12140 |
| 레이저 | `UI_ETC_Target_02_Blue.png` | AS-12757 |
| 베이비 드래곤 | `Pet_Baby Dragon.png` | AS-13610 |

## 조정·추가 제작
- 다이아몬드: 현재 특성 화면은 `512/ItemIcon_Gem_Pentagon_Green.png`를 프로토타입
  아이콘으로 사용한다. 최종 명칭을 다이아몬드로 유지할 경우 흰 결정 외형으로
  교체하고 `TraitScreenController.gemstoneIcons[4]`만 바꾼다.
- 슬라임/고블린/오크/와이번/드래곤 본체: 현재 패키지의 이름 기반 탐색에서 직접 대응 본체를 확인하지 못했다. 아이콘을 본체로 취급하지 않는다. Dragonfly는 잠자리다. 임시 도형으로 전투를 구현하고 외형만 교체한다.
- 골렘: Iron은 철 골렘이다. 일반 골렘 임시 후보이며 v4 수정 골렘은 결정 외형을 따로 제작한다. 일반과 보스는 다른 프리팹으로 분리한다.
- v1/v2/v3/v5 보스: 본체 확정 전 실루엣 임시 프리팹 사용. 기획의 몬스터 이름과 ID는 유지한다.
- 프리징: SnowTornado는 회전 눈 효과라서 얼음 정지 연출의 재료 후보일 뿐이다. 정지 표식/서리 링을 조합하고 광역 판정과 분리한다.
- 라이트닝/브레스: 텍스처 재료를 찾았으며 완성 스킬 프리팹을 확인한 것은 아니다. 별도 파티클/라인 연출 제작이 필요하다.
- 성장 타격: 흰 점 → 황금 이중 링 → 보라 파편 → 청색 맥동 → 결정·화염. 링은 자체 단순 도형으로 만들 수 있다. Sword Trails/Ink Slash/Magic Slash의 휘두르기 연출은 배제한다.
- 맵: Landscape 후보를 16:9로 배치하고 HUD 안전 영역을 제외한다. 배경 건물·장식에 적이 가려지지 않도록 명도와 밀도를 낮춘다.
- 레거시 UI 참고: 특성 좌상단 Stat/Skill/Monster, 좌중단 해금 젬, 우상단 요약 그래프, 중앙
  정사각 노드 체인. 스탯·스킬은 세로 ScrollRect, 몬스터는 가로 ScrollRect로
  탐색하며, 실제 적용 에셋과 배열 순서는 [trait-ui-assets.md](trait-ui-assets.md)를
  기준으로 한다.
- 오디오·전용 커서·엔딩 아트는 이번 후보 목록에서 확정하지 않았다.

## 시각·성능 합류 점검
투사체/파티클은 피해 판정 주체가 아니다. 처치 효과 1,200개를 개별 장기 재생하지 않고 예산·풀·합성 연출을 적용한다. 자동 90타/초에서도 글자와 보스 파훼 표식이 읽히는지 확인한다.
이 목록은 에셋 적용 완료 목록과 구현 담당에게 전달하는 후보·수정 방향을 함께 기록한다. 현재
특성 화면에 실제로 연결한 스프라이트와 Monster1~20 순서 매핑은
[trait-ui-assets.md](trait-ui-assets.md)에 별도로 기록한다. 기획의 추가 검토 내용은
PDF가 아닌 이 문서에 유지한다.

## 젬스톤 표시·해금 매핑

가넷은 기본 해금이다. 나머지 젬스톤은 해당 종류를 드롭하는 몬스터를 해금하면
전투 데이터에서 공급 상태가 열린다. 연구 트리에서는 새 종류를 처음 공급하는 몬스터
노드의 우측 상단에 젬스톤 아이콘을 표시한다.

| 몬스터 | 새로 열리는 젬스톤 |
|---|---|
| 여왕벌 (monster.02) | 토파즈 |
| 가면유령 (monster.04) | 자수정 |
| 눈요정 (monster.06) | 사파이어 |
| 골렘 (monster.08) | 다이아몬드 |
| 봉오리 (monster.09) | 드래곤 젬 |

## 보스 6~20단계 전용 외형 (2026-10-30)

일반 몬스터 10종의 원본 프리팹과 겹치지 않는 15종이다. 전용 Variant는 `Assets/CursorHunter/Combat/Prefabs/Monsters/BossVisuals`에 있으며 원본은 `Assets/DownLoadAssets/MonsterAsset/2D Minimal-EnemyMonster/EnemyMonster 2/Prefabs` 아래에 있다. 10·15·20단계는 순간이동한다. 20단계는 별도 드래곤 프리팹을 사용한다. 반복 사망 클립 13종은 `BossVisuals/Animations`의 프로젝트 소유 복사본과 Override Controller로 교체했다.

| 단계 | 이름 | 전용 프리팹 | 원본 |
|---|---|---|---|
| 6 | 촛불정령 | `Boss06_Walker_Candle.prefab` | `Walker/Walker_Candle.prefab` |
| 7 | 폭탄꽃 | `Boss07_Bud_Bomb.prefab` | `Bud/Bud_Bomb.prefab` |
| 8 | 가시선인장 | `Boss08_Cactus_Green.prefab` | `Cactus/Cactus_Green.prefab` |
| 9 | 일개미 | `Boss09_Ant_Worker.prefab` | `Ant/Ant_Worker.prefab` |
| 10 | 사마귀 | `Boss10_Mantis_Green.prefab` | `Mantis/Mantis_Green.prefab` |
| 11 | 식충꽃 | `Boss11_Plant_Nepenthes.prefab` | `Plant/Plant_Nepenthes.prefab` |
| 12 | 왕눈파리 | `Boss12_Fly_Bigeye.prefab` | `Fly/Fly_Bigeye.prefab` |
| 13 | 기계잠자리 | `Boss13_Dragonfly_Bot.prefab` | `Dragonfly/Dragonfly_Bot.prefab` |
| 14 | 악마벌 | `Boss14_Bee_Devil.prefab` | `Bee/Bee_Devil.prefab` |
| 15 | 맹독거미 | `Boss15_Spider_Venom.prefab` | `Spider/Spider_Venom.prefab` |
| 16 | 돌전갈 | `Boss16_Scorpion_Stone.prefab` | `Scorpion/Scorpion_Stone.prefab` |
| 17 | 나무골렘 | `Boss17_Golem_Tree.prefab` | `Golem/Golem_Tree.prefab` |
| 18 | 해적유령 | `Boss18_Ghost_Pirate.prefab` | `Ghost/Ghost_Pirate.prefab` |
| 19 | 해골전사 | `Boss19_Skeleton_Warrior.prefab` | `Skeleton/Skeleton_Warrior.prefab` |
| 20 | 베이비 드래곤 | `DragonRaidVisual.prefab` | 베이비 드래곤의 보스용 외형과 피격·사망 연출 |
