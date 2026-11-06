# 조명 대응 · 바이옴 · 터치 오브젝트 개발 계획 — 2026-10-25

기준 커밋 `f98d140`, 브랜치 `feature/prototype-voice-cozy-ui`. 사용자 초안 계획서 3종(조명 대응·바이옴 삽입·터치 오브젝트)과 별도 AI 검수자(이하 "코덱스")가 쓴 통합 계획서를 읽고, 현재 코드를 대조해 작성했다. 이 문서는 그 두 문서 없이도 읽히도록 필요한 내용을 모두 안에 적는다. 코덱스는 이후 이 문서를 세 번 검수했고(1~3차, 모두 2026-10-25) 그 지적도 반영했다. 바이옴 4종과 오브젝트 10종은 2026-10-25에 정했고(3·4단계 표), 외형·소리 에셋은 아직 없다. 이 계획은 종류와 무관한 시스템을 임시 에셋으로 먼저 만들고, 에셋은 나중에 끼운다.

## 0. 코드 대조에서 새로 확인한 사실

계획을 짜는 데 영향을 준 것만 적는다. 두 계획서 어디에도 없던 내용이다.

| 사실 | 근거 | 계획에 주는 영향 |
| --- | --- | --- |
| 씬에 Directional Light가 하나도 없다. 런타임에 만드는 조명은 `MolePortrait`의 초상화 전용 조명뿐이고, 그것도 `cullingMask`로 초상화 레이어만 비춘다. | `Prototype_Main.unity`, `XR Origin (AR Rig).prefab`에 Light 컴포넌트 0개. `MolePortrait.cs:64` | 두더지·굴·덫의 Lit 머티리얼은 지금 환경광만 받고 있다. 조명 반영은 "보정"이 아니라 게임 필드 조명을 처음 만드는 일이다. 그림자도 지금은 아예 없다. |
| AR 카메라의 Light Estimation은 `None`이다. | 프리팹 `m_LightEstimation: 0` | 코드에서 `requestedLightEstimation`을 켜야 한다. 프리팹 수정보다 컴포넌트에서 요청하는 쪽이 토글하기 쉽다. |
| URP 에셋(Performant)에 메인 광원 그림자가 켜져 있다. 거리 3m, 1024, 캐스케이드 1. | `Assets/Settings/URP-Performant.asset:45-58` | 그림자용 파이프라인 설정은 이미 모바일에 맞다. 광원과 수신면만 있으면 된다. |
| Lit: 두더지 5개, 굴 흙·테두리, 덫 나무 3개. Unlit: 격자 표시용 6개, 먼지, 바닥. | `Models/**/*.mat`, `Materials/*.mat` | 표시용 Unlit은 그대로 둔다. 바꿀 머티리얼이 없다. |
| `FloorCell`에는 이미 `ObservationConfidence`와 `ColorConfidence`가 따로 있다. 그런데 `FloorGridBuilder.Observe`가 색 신뢰도가 0.6 미만이면 관측 자체를 거부한다. | `FloorGrid.cs:127-133` | 코덱스가 말한 "색을 못 읽어도 바닥은 이동 가능해야 한다"는 요구가 실제로 깨져 있다. 색 신뢰도는 재질 판정에만 쓰고 관측 승인에서는 빼야 한다. |
| 색 신뢰도의 실체는 3×3 픽셀의 균일도(`1 - spread`)다. 분류 신뢰도가 아니다. | `ArFloorScanner.cs:282` | "분류 신뢰도"를 따로 계산해야 한다. 기존 값은 균일도로 이름을 바꿔 보존한다. |
| 칸당 관측은 다수결이 아니라 최고 신뢰도 1개로 덮어쓴다. | `FloorGrid.cs:135-137` | 칸별 누적 투표는 새로 만들어야 한다. 다만 확정 뒤 `WithSmoothedMaterials(0.25m)`가 공간 다수결을 한 번 한다. |
| 미관측 칸의 재질은 `Earth`로 고정된다(`FloorCell` 생성자, `MaterialAt`). | `FloorGrid.cs:28, 267` | Unknown을 enum에 넣으면 배열 크기 6을 쓰는 곳(`PrototypeAudioOutput`, `LogMaterialSummary`, `FillGaps`)이 깨진다. 별도 필드 `MaterialSource`(Unknown/Direct/Interpolated)로 표현한다. |
| 이동 소리는 재질별 `AudioSource` 6개를 가중치로 크로스페이드한다. | `PrototypeAudioOutput.cs:41-61, 131-139` | 바이옴 소리는 이 슬롯 배열을 "소리 슬롯 목록"으로 일반화하면 그대로 탄다. 새 오디오 시스템은 필요 없다. |
| 보드 뷰는 이미 격자 칸을 재질별로 모아 메시 하나로 합쳐 그린다. | `PrototypeBoardView.CreateCellMesh` | 바이옴 타일도 같은 방식으로 합치면 인스턴싱 없이 드로콜 1개다. 0.1m 칸을 그대로 쓰고, 큰 블록은 여러 칸이 같은 색이면 된다. |
| 놀람 로직의 `AwayFrom`은 소리가 0.4m 안이면 플레이어가 보는 방향으로 도망친다. | `HuntSimulation.cs:167-175` | 오브젝트 놀람에 그대로 쓰면 오브젝트가 아니라 플레이어 기준으로 도망친다. 코덱스 지적이 맞고, 분기 하나가 필요하다. |
| 폰 HUD는 전부 `OnGUI`(`CozyGui`)다. `EventSystem`이 없다. 다만 `CozyGui.Button`은 IMGUI 표준대로 `hotControl`을 잡고 `Event.Use()`를 부른다. | `PrototypeHudPhone.cs`, `CozyGui.cs:163-175` | 월드 탭과 UI 탭은 `EventSystem` 대신 IMGUI 이벤트 소비 여부(`Used`, `hotControl`)로 가른다. 영역을 따로 기록할 필요가 없다. |
| 시작 조건에 `Sensors.VoiceReady`가 박혀 있다. | `PrototypeBootstrap.cs:201`, `PrototypeFlowHud.cs:177` | 터치 전용 모드는 이 두 곳에 "입력 준비 완료" 개념을 넣으면 된다. |
| 두더지 속도 0.1m/s. 속도는 `HuntSimulation.Speed` 한 곳에서 계산하고, 이동 루프는 한 스텝 동안 속도가 일정하다고 가정한다. | `HuntSimulation.cs:33, 408-413` | 바이옴별 속도를 넣으려면 스텝을 칸 경계에서 끊어야 한다. 별도 단계로 뺀다. |
| 라운드 시드는 `Seed + roundNumber`, 배치 시드는 `LayoutSeed = Seed + roundNumber + layoutShuffle × 7919`다. | `PrototypeBootstrap.cs:44-47` | 바이옴·오브젝트 배치는 `LayoutSeed`에서 파생시키면 "굴 다시 배치"와 함께 바뀌고, 고정 시드로 재현된다. |

## 1. 범위와 원칙

이번 범위에서 만드는 것:

1. 게임 필드 조명과 ARCore 조명 추정 반영, 바닥 그림자
2. 스캔 중 색 판정 안정화 (밝기 단계, 분류 신뢰도, 칸별 투표, 판정 불가)
3. 바이옴 레이어 (규칙 기반 생성, 단색 타일, 소리 연결)
4. 터치 오브젝트 (Scare · Lure 두 종류, 터치 전용 시작)
5. 바이옴별 두더지 속도 — 1~4가 끝난 뒤 이어서

만들지 않는 것: 생성형 AI 배치, Block·Slow·Reveal 효과, 실제 바이옴 아트와 소리, 게임 중 실시간 카메라 재판정.

작업 원칙:

- 구현을 시작하기 전에 현재 코드와 설정을 읽고, 0장의 현황이 여전히 맞는지 확인한다.
- Unity를 제어할 때는 저장소의 `unity-cli` 스킬(`.claude/skills/unity-cli/SKILL.md`)을 먼저 읽는다. 검증·빌드 명령은 `AgentScripts/README.md`에 있다.
- 각 단계를 구현·검증한 뒤 다음 단계로 간다. 실기기에서 확인하지 않은 항목을 "검증 완료"로 보고하지 않는다.
- Unity 에셋을 추가하면 `.meta`도 함께 관리한다.
- `FloorGrid`, `BoardFrame`, `HuntNavigation`, `PrototypeAudioOutput`, `CreateCellMesh`를 재사용한다. 같은 역할의 스캔·격자·좌표 변환·오디오를 다시 만들지 않는다.
- 0.1m 격자를 유지한다. 기존 `FloorMaterial` enum의 값과 순서를 바꾸지 않는다.
- 음성 놀람, 숨, 도망 선택, 덫 판정, 빛, 장애물 규칙을 보존한다. `BehaviourVerification`·`RoundVerification`을 매 단계 회귀로 돌린다.
- 모든 새 기능에 끄기 토글이 있고, 끄면 지금 프로토타입과 같다.

## 2. 공통 구조

### 2-1. 데이터 레이어

```
FloorGrid (기존, 확정 후 불변)   ← 현실 바닥: 관측, 이동 가능, 색, 직접 판정(DirectMaterial·DirectConfidence), 보정 재질(Material), MaterialSource
BiomeLayout (신규, 불변)          ← 칸 index → 바이옴 id (-1이면 없음), 패치 목록, 시드
InteractiveObjectLayout (신규)    ← 오브젝트 위치·정의·상태
```

세 레이어는 같은 칸 index를 공유한다. `BiomeLayout`과 오브젝트는 `FloorGrid`를 읽기만 하고, `Walkable`에는 손대지 않는다. 길찾기는 지금처럼 `FloorGrid`만 본다.

### 2-2. 생명주기

```
폰: 스캔 → [결정] ConfirmShownBoard ─┐
폰: 확정 뒤 굴 재배치 ShuffleLayout ──┼─ RebuildLayers ─┬─ BiomeLayout 생성 (신규)
PC: Awake → Restart ──────────────────┘                 └─ 오브젝트 배치 (신규)
     → 입력 준비(음성 등록 또는 터치 전용) → 시작 → 10초 확인 → 플레이
```

- 생성은 공통 메서드 `PrototypeBootstrap.RebuildLayers(grid, placement, seed)` 하나가 맡고, 다음 세 곳에서 부른다(코덱스 검수 2026-10-25 반영). ① 폰: `ConfirmShownBoard` 성공 시. ② 폰: 확정 뒤 `ShuffleLayout`이 새 배치를 채택했을 때(지금은 `Placement`를 직접 바꾸고 `ConfirmShownBoard`를 거치지 않는다). ③ PC: `Restart`에서 격자나 굴 배치가 이전과 다를 때(`Awake`→`Restart` 경로가 PC의 유일한 필드 준비 경로이고 `ConfirmShownBoard`는 PC에서 즉시 false를 돌려준다).
- `Restart`(재시도)는 격자·굴이 같으면 레이어를 재사용하고 오브젝트 상태만 초기화한다. 재시도마다 맵이 바뀌면 "같은 판 다시"가 안 되기 때문이다. 격자나 굴이 바뀌었으면 다시 생성한다.
- `NewScan`과 `ReturnToOpening`은 두 레이어를 비운다.
- 시드: `BiomeSeed = LayoutSeed ^ BiomeSeedSalt`, `ObjectSeed = LayoutSeed ^ ObjectSeedSalt`(서로 다른 상수, `HuntRules` 옆에 선언). 고정 시드 토글이 그대로 먹는다. 생성 결과(`BiomeLayout`, `InteractiveObjectLayout`)는 자기를 만든 시드를 저장한다. 디버그의 "같은 시드로 다시 생성"은 `LayoutSeed`를 다시 계산하지 않고 저장된 시드를 쓴다(코덱스 2차: `LayoutSeed`에는 라운드 시작마다 늘어나는 `roundNumber`가 들어가므로 다시 계산하면 다른 배치가 된다).
- 토글은 두 종류로 구분한다(코덱스 3차 반영). 기능 토글 `biomesEnabled`: 패치 표시·바이옴 소리·(5단계) 속도 배율·바이옴 전용 오브젝트 활성화를 함께 전환한다. 보이지 않는 바이옴에서 속도만 바뀌는 상태는 없다. 디버그 표시 토글: 진단용 격자 선·영역 라벨·패치 경계선만 전환하고 게임 동작에는 영향이 없다. 기능 토글을 껐다 켜도 오브젝트의 사용 횟수·쿨다운은 초기화하지 않는다(숨겼다 다시 보일 뿐이다). 공통 오브젝트 2종은 바이옴 OFF여도 배치된다. 오브젝트 기능 토글 `objectsEnabled`가 OFF면 배치·터치·`Usable` 판정을 모두 끄고, 터치 전용 입력 방식은 선택할 수 없게 된다.

### 2-3. 소리 선택

`PrototypeAudioOutput`의 `loops[6]`을 `SoundSlot[]`(재질 6개 + 바이옴 N개)로 일반화한다. `Present(...)`가 받는 인자는 `FloorMaterial` 대신 `int slot`이 된다. 선택 규칙은 한 함수에 둔다.

```
MoleSoundResolver.Slot(grid, biomes, position)
  = biomes[cell] >= 0 ? BiomeSlot(biomes[cell])
  : MaterialSlot(grid.MaterialAt(position))     // Unknown 칸은 기존대로 Earth
```

크로스페이드는 기존 `audioCrossfadeSeconds`(0.3초)를 그대로 쓴다. 진동은 계속 현실 재질을 따른다 (`PrototypeHapticOutput`은 손대지 않는다).

### 2-4. 디버그 패널

진단 화면(`PhoneTestHud`)에 탭을 하나 추가한다. 세 계획서가 각자 만들려던 오버레이를 여기 모은다. 단계마다 줄이 늘어난다.

- 조명: 추정 방향·색·세기·SH 유무, 보간 후 적용값, ON/OFF
- 색: 프레임 평균 휘도·밝기 단계, Gray-world 배율, 프로브 보정 전/후 RGB·HSV, 분류·신뢰도, 그 칸의 투표 상위 2개
- 바이옴: 시드, 영역 수, 패치 수, 두더지 현재 칸의 바이옴, 재생 슬롯
- 오브젝트: 각 오브젝트 상태·남은 쿨다운, 최근 자극 3개, 끌기 남은 시간
- 버튼: 조명 ON/OFF, 화이트밸런스 ON/OFF, 바이옴 기능 ON/OFF, 오브젝트 기능 ON/OFF, 디버그 격자 표시 ON/OFF, 같은 시드로 다시 생성, CSV 기록 시작/종료

CSV는 `Application.persistentDataPath/MoleHunt/lighting-YYYYMMDD-HHmm.csv`에 쓴다. 한 행은 스캔 샘플 하나 또는 두더지 칸 변화 하나다. 컬럼: 시각, 테스트 라벨(사용자가 디버그 탭에 입력, 예 "잔디_그늘"), 보정 설정(Gray-world ON/OFF, 밝기 단계), 원본 RGB, 보정 RGB, HSV, 즉시 판정과 그 신뢰도, 칸의 확정 판정(직접)과 보정 재질, `MaterialSource`, 바이옴 id, 선택된 소리 슬롯, 시드. 2단계의 두 경로 비교(기존 판정 vs 새 판정)도 같은 행의 두 컬럼으로 남긴다.

토글의 적용 시점(코덱스 2차 반영): 조명 토글은 즉시. 스캔 색 보정 설정(Gray-world, 밝기 경계 등)은 스캔 중 바꾸면 그때까지의 재질 투표를 비우고 다시 쌓는다(보정 전·후 표가 한 창에 섞이지 않게). 확정 뒤에 바꾸면 격자는 그대로이고 "다음 스캔부터 적용"을 표시한다. 바이옴·오브젝트 기능 토글은 즉시 적용되고(표시·소리·속도·오브젝트 활성화를 함께), 생성은 다시 하지 않는다. 디버그 격자 표시 토글은 즉시, 게임 동작과 무관하다.

## 3. 단계별 계획

각 단계는 "구현 → 에디터 검증 → 보고" 순서로 멈추지 않고 이어서 진행한다(사용자 결정 2026-10-25). 실기기 테스트는 단계마다 하지 않고, 0~5단계가 전부 구현된 뒤 한 번, 값 조정용으로 한다. 그래서 다음을 지킨다.

- 실기기에서만 정할 수 있는 값(조명 세기 배율, 밝기 경계, 대비 임계값, 반경·쿨다운 등)은 코드 안의 추정 기본값으로 넣고 전부 인스펙터에 노출한다. 최종 조정에서 코드 수정 없이 값만 바꿀 수 있어야 한다.
- 모든 새 기능의 ON/OFF 토글이 최종 조정의 비교 수단이다. "조명 ON vs OFF", "Gray-world ON vs OFF", "바이옴 ON vs OFF"를 같은 바닥에서 번갈아 켜며 본다. 그래서 토글은 디버그 탭에서 재시작 없이 바뀌어야 한다.
- 단계 완료 기준은 에디터에서 확인할 수 있는 것만 적는다. 실기기에서 봐야 하는 항목은 3-7절 "최종 조정 패스"에 모은다.

### 0단계 — 기준 확보

- `FloorScanVerification`, `BehaviourVerification`, `RoundVerification`, `HapticVerification`을 현재 커밋에서 돌려 통과 수를 기준으로 기록한다(대화 보고, 문서 파일은 만들지 않는다). 이후 단계마다 같은 검사를 다시 돌려 회귀를 잡는다.
- 디버그 탭 뼈대와 CSV 기록기를 먼저 만든다. 내용은 비어 있어도 된다.

완료 기준: 네 검증의 통과 수가 보고됐고 디버그 탭이 열린다.

### 1단계 — 게임 필드 조명과 그림자

새 파일 `Scripts/Output/FieldLighting.cs`.

- 상태는 셋이다. OFF: 필드 조명 없음, 지금 모습 그대로(환경광만). ON·추정 없음: 런타임에 만든 `Field Light`(Directional, 위에서 약간 앞으로 기운 흰색 1.0)만. ON·추정 유효: 추정값을 `Field Light`와 환경광에 적용. 토글 OFF가 "기존 모습"이고, 기본 조명은 ON의 하한이다.
- `Field Light`의 `cullingMask`에서 초상화 레이어를 뺀다. 지금까지 필드 조명이 없었으니 ON·추정 없음만으로도 모델 밝기가 달라진다. 켜기 전/후 스크린샷을 남긴다.
- `ARCameraManager.requestedLightEstimation = MainLightDirection | MainLightIntensity | AmbientSphericalHarmonics`를 켠다. `frameReceived`에서 값이 있을 때만 받는다.
  - `mainLightDirection` → 광원 회전 `Slerp`
  - `mainLightColor`, `averageMainLightBrightness` → 색·세기 `Lerp`. 세기 배율 `lightIntensityScale`은 인스펙터 값이고 실측 후 정한다.
  - `ambientSphericalHarmonics` → `RenderSettings.ambientMode = Custom`, `ambientProbe`
  - 2초 이상 값이 안 오면 광원과 환경광(`ambientMode`, `ambientProbe`) 모두 "ON·추정 없음" 상태로 되돌린다. 광원만 되돌리고 환경광을 남기지 않는다.
- 활성화 전 `RenderSettings` 값을 저장하고 OFF·종료 시 복원한다.
- 그림자 수신면: 관측된 칸만으로 만든 메시(`CreateCellMesh`와 같은 방식). 사각형 전체에 깔면 미관측 영역(가구 밑, 벽)에도 그림자가 생긴다. URP용 "그림자만" 셰이더(`ShadowReceiver.shader`: `_BaseColor` 알파 0, 그림자 감쇠만 알파로 출력). `shadowStrength`를 인스펙터 값으로 둔다. 격자가 바뀌면 다시 만든다.
- 땅속 두더지: `PrototypeBoardView`의 `surface` 인스턴스가 땅속일 때 렌더러 `shadowCastingMode = Off`로 둔다. 그림자로 위치가 새면 게임이 깨진다. 이것은 `TorchVerification`처럼 에디터 검사로 잡는다(SurfaceAmount == 0이면 캐스팅 Off).
- 토글: 설정 카드가 아니라 디버그 탭에 둔다. 플레이어에게 보일 설정은 아니다.

완료 기준(에디터): 기본 조명으로 모델이 렌더되고 토글 OFF면 이전과 같다. 추정값이 없을 때(에디터는 항상 없음) 기본 조명 유지. 초상화 조명의 색·세기·마스크 불변. 땅속일 때 두더지 렌더러의 그림자 캐스팅 Off. 세기 배율·그림자 진하기는 최종 조정 항목.

### 2단계 — 색 판정 안정화

`FloorMaterials`, `FloorGrid`, `ArFloorScanner`를 손댄다. 새 코어 파일은 `Scripts/Core/FloorColorAnalysis.cs` 하나.

이미지 처리 — `ArFloorScanner.Read`가 이미 만드는 320px RGB24 버퍼를 그대로 쓴다. 두 번 받지 않는다.
- 프레임 평균 휘도 Y와 R·G·B 평균을 같은 루프에서 누적한다. 추가 비용은 `ProcessingMs`(이미 측정 중)로 전후 비교한다.
- 샘플 필터 분리(코덱스 검수 반영): 지금은 `spread > floorColorSpread`인 샘플을 `Observe` 전에 버린다(`ArFloorScanner.cs:270`). 그래서 `Observe`만 고쳐서는 "색을 못 읽어도 바닥은 유지"가 안 된다. 샘플 판정을 순수 함수 `FloorSampleFilter.Evaluate(...)`로 빼서 결과를 `형상 통과 여부`와 `색 통과 여부`로 나눈다. 형상(깊이 신뢰도·거리·높이·범위)만 통과한 샘플도 관측으로 기록하되 재질 투표는 하지 않는다. 색까지 통과한 샘플만 투표한다.
- 밝기 단계 `Dark / Normal / Bright`를 히스테리시스로 정한다. 기본 경계 Dark↔Normal 0.18/0.24, Normal↔Bright 0.70/0.76 (인스펙터, 실측 후 조정).
- Gray-world 배율: 채널 평균의 역수를 정규화하고 상한 1.6, 하한 0.6, 프레임당 10%씩만 갱신한다. 기본 OFF. 단색 바닥(흰 타일)에서는 Gray-world가 색을 지워 버릴 수 있어서, 최종 조정에서 ON/OFF를 비교해 좋아질 때만 켠다.

분류 — `FloorMaterials.Explain`을 감싸는 `FloorColorAnalysis.Classify(color, rule, brightness, out confidence, out reason)`.
- 기존 HSV 규칙은 그대로 통과시킨다. 기존 `FloorScanVerification`의 색 사례가 전부 그대로 통과해야 한다.
- 추가: Bright에서 V ≥ 0.95이고 S ≤ 0.08이면 "날아감"으로 판정 불가. Dark에서 V < `BlackBrightness`면 판정 불가(지금은 돌로 간다. 어두워서 검은 것과 검은 돌을 구분할 수 없다).
- 신뢰도(0~1)는 분류 경로별로 다르게 계산한다(코덱스 2차 반영: 흰 타일을 돌로 분류해 놓고 채도가 낮다는 이유로 신뢰도를 깎으면, 바이옴을 넣으려는 대표 환경에서 직접 판정 영역이 안 생긴다).
  - 유채색(풀·물·모래·빨강 계열 나무): 색상이 띠 중심에 가까울수록, 채도가 `lowSaturationThreshold`보다 여유 있을수록 높다.
  - 무채색(흰·회색 → 돌): 채도가 임계값보다 낮을수록, 명도가 검정·날아감 경계에서 멀수록, 3×3 패치 균일도가 높을수록 높다. 낮은 채도는 감점이 아니라 근거다.
  - 명도 경계를 쓰는 분류(갈색의 흙/나무): 경계 `earthBrightnessThreshold`에서 멀수록 높다.
  - 공통: 밝기 단계가 Normal이면 그대로, Dark·Bright면 0.7배.
  - 투표 확정 조건에 "총점 ≥ `materialMinimumWeight`(기본 1.0)"를 더해, 0에 가까운 표 세 개로 확정되지 않게 한다.
- Dark에서는 `lowSaturationThreshold`를 0.75배로 낮춘다(어두우면 채도가 낮게 찍힌다).
- `V ≥ 0.95, S ≤ 0.08`은 과노출 의심 기준이지 확정이 아니다. 정상적인 흰 바닥도 걸릴 수 있다. 완료 기준에 "흰 바닥 합성 샘플에서 Unknown 비율이 기준(10%) 이하"를 넣고, 최종 조정 2번에서 실제 흰 타일의 Unknown 비율을 본다.

격자 — `FloorCell`에 세 필드를 추가한다(코덱스 2차 반영: 원본 판정과 보정 결과를 한 필드에 섞으면 출처 구분이 무너진다). `FloorMaterial? DirectMaterial`·`float DirectConfidence`: 그 칸의 투표가 확정한 직접 판정과 신뢰도. 확정 못 하면 `null`과 0이다. `FloorMaterial` enum에는 Unknown 값이 없으므로 "직접 판정 없음"은 nullable의 `null`로 표현한다(코덱스 3차 반영). 기존 `Material`: 소리·표시에 쓰는 보정 후 재질(`WithSmoothedMaterials` 결과, 항상 값이 있고 없으면 Earth). `MaterialSource`(enum `Unknown / Direct / Interpolated`): `DirectMaterial.HasValue`이고 `Material == DirectMaterial`이면 Direct, 직접 판정이 있지만 다수결로 `Material`이 바뀌었거나 직접 판정 없이 이웃으로 채워졌으면 Interpolated, 둘 다 없으면 Unknown. `FloorMaterial` enum은 그대로. 바이옴 영역 탐지는 `DirectMaterial`만 본다.
- `FloorGridBuilder.Observe`: 색 신뢰도 조건을 관측 승인에서 뺀다. 관측·이동 가능 여부는 깊이 신뢰도만 본다. 2단계 스캐너 필터 분리와 함께 해야 완성된다.
- 칸별 투표(코덱스 검수 반영): 칸마다 최근 `materialVoteWindow`(기본 8)개의 (재질, 신뢰도) 표를 링 버퍼로 보관한다. 오래된 표는 밀려나므로 초반 오분류가 굳지 않는다. 판정 불가는 표를 넣지 않는다. 확정 조건은 세 가지를 모두 만족해야 한다: 표본 수 ≥ `materialMinimumVotes`(기본 3), 1위 점수 비율 ≥ `materialTopShare`(기본 0.6), (1위 − 2위) 점수 ≥ `materialMargin`(기본 0.2 × 총점). 하나라도 못 채우면 `Unknown`. 풀 5.0 대 물 4.9는 Unknown이다.
- 스냅샷 갱신: 지금은 `Observe`가 true일 때만 `observationRevision`이 오른다. 투표가 들어와 확정 재질·신뢰도·Unknown 여부 중 하나라도 바뀌면 revision을 올려 `RefreshSnapshot`이 다시 돌게 한다. 바뀌지 않은 표는 revision을 올리지 않는다(매 프레임 재구성 방지).
- `MaterialAt`은 지금처럼 `Material`을 돌려주고 Unknown이면 Earth다(소리는 끊기면 안 된다). `WithSmoothedMaterials`는 `Material`만 바꾼다. `DirectMaterial`·`DirectConfidence`는 건드리지 않는다. 다수결로 재질이 바뀐 칸과 Unknown에서 채워진 칸은 `Source = Interpolated`, 바뀌지 않은 칸은 Direct, 이웃도 없는 Unknown은 그대로.
- 바이옴 생성은 `DirectMaterial`만 증거로 쓴다(3단계 1번). `Material`과 `Source`는 소리·표시·디버그 통계용이다.
- `FillGaps`의 재질 다수결은 `DirectMaterial.HasValue`인 이웃만 센다. 채워진 칸은 `DirectMaterial = null`이고 `Material`만 받는다.
- 두 경로 비교(코덱스 2차 반영): 2단계 개발 중에는 같은 샘플에 기존 `FloorMaterials.Explain`과 새 `FloorColorAnalysis.Classify`를 둘 다 돌려 CSV 한 행에 나란히 적는다. 다른 시각에 다시 스캔해 비교하는 오차가 없다. 격자에는 새 판정만 들어간다.

게임 중 — 변화 없음. 격자를 조회한다. 칸 경계에서 소리가 왕복하는 것은 이미 0.25m 공간 다수결과 0.3초 크로스페이드가 막고 있고, 바이옴 단계에서 `MoleSoundResolver`에 "0.4초 이상 유지돼야 전환"을 넣는다.

안내 — Dark가 3초 이상이면 스캔 카드에 "주변이 어두워 바닥 색을 읽기 어렵습니다"를 띄운다. 게임은 막지 않는다.

검증 — `Editor/FloorColorVerification.cs` 신규: 기존 색 사례 회귀, 밝기 히스테리시스 경계값 왕복, 날아감·검정의 판정 불가, `FloorSampleFilter`에서 색만 탈락한 샘플이 형상 통과로 나오는지, 투표 확정 조건 세 가지(근소 차 → Unknown, 창 밖으로 밀린 초반 오분류가 뒤집히는지), 투표 변화 시 revision 증가·불변 시 미증가, `Interpolated` 표시, Gray-world 상·하한.

완료 기준(에디터): `FloorColorVerification` 통과. 기존 색 사례 전부 같은 결과. 색만 탈락시킨 합성 샘플 열에서 `WalkableArea`가 색을 통과시킨 경우와 같다. 흰 바닥 합성 샘플(기존 실기기 로그의 흰 타일 RGB 범위)에서 Unknown 비율 10% 이하. 다수결로 바뀐 칸의 `DirectMaterial`이 바뀌지 않는다. CSV 기록기가 두 경로 판정과 오분류율·판정 불가율 계산 컬럼을 모두 쓴다(실제 비교는 최종 조정).

### 3단계 — 바이옴

새 파일: `Core/BiomeLayout.cs`, `Core/BiomeDefinition.cs`(ScriptableObject), `Core/IBiomeLayoutProvider.cs`, `Core/RuleBasedBiomeLayoutProvider.cs`, `Core/MoleSoundResolver.cs`, `Output/BiomeView.cs`. 설정은 `PrototypeSettings`에 `BiomeSettings` 섹션으로 넣는다(단일 설정 에셋 원칙 유지).

정의 — `BiomeDefinition`: id, 표시 이름, 이동 소리 클립, 윗면 텍스처(칸 단위 반복 PNG; 임시로는 단색), 타일 밝기 `tileBrightness`(텍스처 평균 밝기에서 자동 계산), 장식 프리팹 목록(비어도 됨), 가중치, (5단계) 속도 배율. 허용 현실 재질 목록은 두지 않는다(사용자 결정 2026-10-25): 재질 분류는 조명에 흔들리므로, 대비는 영역의 실제 밝기로 판단한다.

실제 바이옴 4종(사용자 결정 2026-10-25, 에셋은 나중에) — 고른 기준: 현실 재질 6개와 이름이 겹치지 않을 것, 블록 스타일로 그리기 쉬울 것, 소리와 속도가 서로 다를 것, 코지한 톤에 맞을 것. 느린 곳은 소리가 작고 빠른 곳은 소리가 커서 바이옴마다 다른 긴장을 만든다.

| 바이옴 | 타일 밝기 | 소리 | 속도(5단계) |
| --- | --- | --- | --- |
| 눈밭 | 밝음(어두운 바닥 위에 깔림) | 뽀드득, 작고 또렷함 | 0.8 |
| 꽃밭 | 중간 | 바스락 + 벌 소리 | 1.0 |
| 늪 | 어두움(밝은 바닥 위) | 질척, 느리고 큼 | 0.6 |
| 낙엽 | 어두움 | 바삭바삭, 크고 빠름 | 1.2 |

"물"은 현실 `Water`와 겹쳐 후보에서 뺐다. 실내 흰 타일·마루에서는 밝기 대비 때문에 눈밭이 거의 나오지 않는다. 테스트 장소가 실내 위주면 눈밭 대신 버섯밭(갈색·빨강)을 검토한다. 3단계는 `Biome A/B` 임시 정의로 만들고, 종류별 `BiomeDefinition` 에셋 4개는 텍스처와 소리를 받은 뒤 추가한다. 주실 것: 바이옴당 윗면 PNG 1장(128/256px, seamless, 픽셀 스타일이면 Point 필터)과 2~4초 반복음 1개. 임시 정의는 `Biome A`(파랑 계열 타일, 임시 톤 1)와 `Biome B`(분홍 계열, 임시 톤 2)다.

생성 규칙 (`RuleBasedBiomeLayoutProvider.Create(grid, holes, obstacles, settings, seed)`):
1. `DirectMaterial.HasValue`이고 `Observed`인 칸을 `DirectMaterial` 값이 같은 것끼리 4방향 플러드 필로 묶는다. 영역 참여 조건은 직접 판정의 유무뿐이다. 소리용 `Material`과 `MaterialSource`는 참여 조건으로 쓰지 않는다(직접 판정은 있는데 다수결로 `Material`만 바뀌어 `Interpolated`인 칸도 `DirectMaterial`로 영역에 들어간다). 직접 판정 없이 이웃으로 채워진 칸(`DirectMaterial == null`)만 제외한다(코덱스 3차 반영). 순회 순서는 index 오름차순으로 고정한다(재현성).
2. 면적 ≥ `biomeRegionMinimumArea`(기본 2.0㎡) 또는 관측 면적 대비 ≥ `biomeRegionMinimumShare`(기본 0.4)인 영역이 보강 대상.
3. 후보 칸에서 제외: 굴 중심 반경 `holeVisualDiameter/2 + biomeHoleMargin`(기본 +0.3m), 장애물 반경, Unknown, 영역 밖.
4. 경로 점수: 모든 굴 쌍에 대해 `navigation.Find(holeA, b)`로 경로를 구하고, 각 칸의 점수를 "가장 가까운 경로 선분까지 거리"의 감쇠 함수로 둔다. `HuntNavigation`을 그대로 쓰므로 장애물·굴 회피가 반영된 실제 경로다.
5. 패치 중심을 점수 가중 랜덤으로 뽑고, 중심에서 BFS로 `biomePatchTargetArea`(기본 0.4㎡)까지 성장시킨다. 성장 확률은 중심 거리에 노이즈를 섞어 모양을 울퉁불퉁하게 한다. 성장은 보강 대상 영역 안에서만, 다른 패치와 `biomePatchGap`(기본 0.3m) 이상 떨어진 칸으로만. 성장 뒤 3×3 열기 연산(침식 1칸 → 팽창 1칸)으로 폭 3칸 미만인 가지와 돌기를 지운다(코덱스 검수 반영: "이웃 2개 이하 깎기"는 2칸 띠를 못 지운다). 열기 뒤 가장 큰 연결 조각만 남기고, 제외 칸·영역 밖 칸이 다시 들어오지 않았는지 검사한다. 가는 가지는 두더지가 스쳐 지나가 소리 전환 홀드를 못 채운다.
6. 크기 조건: 4번 경로가 패치 안에 연속으로 머무는 최장 구간의 길이 ≥ `normalSpeed × biomeMinimumTraverseSeconds`(기본 0.1 × 3.0 = 0.3m). 짧은 진입·이탈을 합산하지 않는다. 지름이 아니라 연속 통과 길이다. 못 채우면 그 패치는 버린다. 이 조건은 "일반 속도로 예상 경로를 따라갈 때 3초"라는 뜻이다. 숨 찬 속도(2배)로는 1.5초이고, 실제 두더지가 가장자리를 스치면 더 짧다. 숨 찬 속도에서도 홀드 0.4초를 넘는지(0.3m / 0.2m/s = 1.5초 > 0.4초)를 `ValidateFoundation`에서 같이 검사한다. 면적 상한 `biomeMaximumPatchArea`(기본 1.0㎡, 지름 약 1.2m = 굴 간격의 절반). 최종 형태에서 연결성·제외 영역·폭·연속 통과 길이를 한 번 더 검사하고, 하나라도 실패하면 그 패치를 버린다.
7. 상한: 영역당 `biomePatchesPerRegion`(기본 2), 전체 `biomeMaximumPatches`(기본 4), 영역 면적 대비 패치 점유 ≤ `biomeCoverageShare`(기본 0.35).
8. 바이옴 선택: 영역 칸들의 `FloorCell.Color` 밝기 평균과 `tileBrightness`의 차이가 `biomeMinimumContrast`(기본 0.3) 이상인 정의만 후보. 두 밝기는 같은 식(상대 휘도 `0.2126R + 0.7152G + 0.0722B`, 선형 색 기준)으로 계산한다. 이 값은 카메라 색과 텍스처 색을 비교하는 것이고 실제 렌더링 가독성(조명·그림자 포함)과는 다르므로, 가독성은 최종 조정 4번에서 따로 본다. 후보 중 가중 랜덤, 인접 패치(가장자리 거리 < 0.5m)와는 다른 바이옴. 후보가 없으면 그 영역에는 깔지 않는다.
9. 공간이 모자라면 패치를 줄이거나 0개로 둔다. 제외 규칙은 완화하지 않는다.

표현 (`BiomeView`) — `PrototypeBoardView.CreateCellMesh`와 같은 방식으로 바이옴별 칸을 평면 메시 하나로 합친다(드로콜 수와 프레임 시간은 최종 조정 7번에서 측정한다). 돌출시키지 않는다(사용자 결정 2026-10-25): 플레이어가 그 위를 걷는데 블록이 솟아 있으면 발이 블록에 묻혀 보이고, 바이옴은 땅속 두더지가 지나는 바닥의 성질이지 위에 놓인 물체가 아니다. 높이는 굴과 같은 `holeOcclusionLift`(1.5cm, 깊이 잡음 회피용). 바닥과의 구분은 밝기 대비 규칙과 가장자리 테두리(패치 둘레 한 칸을 어두운 띠로, 굴의 빨간 테두리와 같은 문법)로 한다. 텍스처는 칸(0.1m) 단위 반복, 픽셀 스타일이면 Point 필터. 옆면 텍스처는 없다. URP Lit 머티리얼(조명 색은 받되 그림자는 평면이라 거의 의미 없다). 등장 연출(페이드 인)과 가장자리 장식 모델은 소리 연결이 확인된 뒤 넣는다. `arOcclusion`이 켜져 있으면 기존 오클루전이 그대로 적용된다. 디버그 OFF에서도 보인다(플레이어가 봐야 하는 요소다).

소리 — 2-3절. `PrototypeBootstrap.Update`의 `audioOutput.Present(...)` 호출이 `MoleSoundResolver.Slot(...)`을 넘긴다. 전환 안정화: 새 슬롯이 `soundSwitchHoldSeconds`(기본 0.4초) 이상 유지돼야 전환. 최소 통과 길이 0.3m/0.1m/s = 3초이므로 0.4초 홀드 뒤에도 2.6초는 들린다. 이 관계(홀드 < 최소 통과 시간)를 `ValidateFoundation`에서 검사한다.

검증 — `Editor/BiomeVerification.cs` 신규: 단조 격자에서 패치 생성, 다양한 격자에서 0~1개, 굴·장애물·Unknown 불침범, 같은 입력·시드 재현(두 번 생성해 비교), 입력 순서를 섞어도 같은 결과, 경로 통과 길이 조건, 점유율 상한, `Walkable` 불변, 슬롯 전환 홀드.

완료 기준(에디터): `BiomeVerification` 통과. PC Desktop 격자(6재질 구역 또는 단일 재질로 바꾼 격자)에서 패치가 보이고, Q 디버그로 두더지가 지나갈 때 소리 슬롯이 바뀐다. 토글 OFF면 패치·소리 모두 이전과 같다.

### 4단계 — 터치 오브젝트

새 파일: `Core/InteractiveObjectDefinition.cs`, `Core/InteractiveObjectLayout.cs`, `Core/InteractiveObjectSpawner.cs`, `Core/MoleStimulus.cs`, `Input/TouchInputRouter.cs`, `Output/InteractiveObjectView.cs`.

입력 경로 — 기존 `PrototypeInput`에 kind를 두 개 추가한다: `ScareAt`, `LureAt`. `GroundPosition`은 오브젝트 위치, `Source = PhoneButton`과 구분되는 `Source = Object`. 필드 `Radius`(m)와 `Duration`(초)를 추가한다(코덱스 검수 반영: 하나의 float로는 끌기의 두 값을 못 넘긴다). 기존 kind는 두 필드를 0으로 둔다. `Stomp`는 손대지 않는다.

두더지 반응 (`HuntSimulation`):
- `ScareAt`: 기존 `Scare(sound)`를 `Scare(sound, range, fromPlayer: false)`로 확장. `fromPlayer == false`면 `AwayFrom`의 발밑 분기(플레이어 방향 참조)를 건너뛰고 `Motion.Position - sound`를 쓴다. 두 위치가 같아 방향이 0이면 현재 이동 방향의 반대, 이동 중이 아니면 시드 난수로 고른 방향(결정적)을 쓴다. 범위는 `StompRange` 대신 인자. 그 외(놀람 정지, 숨 감소, 도망 굴 선택, 숨 찬 두더지 도망)는 그대로. `Stomp`는 `Scare(sound, rules.StompRange, fromPlayer: true)`로 호출해 결과가 바뀌지 않는다. 쫓기가 성공하면 진행 중인 끌기를 취소한다(도망 뒤 다시 끌려가지 않는다).
- `LureAt`: 상태 `lure = (position, expiresAt, hole)`. `expiresAt`은 `Elapsed + Duration`이다. `Elapsed`는 `Simulation.Tick`에서만 흐르고 일시정지·설정 화면·진단 화면에서는 `Round.Tick`이 불리지 않으므로 타이머도 같이 멈춘다. 반경 안이고 `State == Normal`이면 목적지를 "`lure.position`에서 직선거리로 가장 가까운 도달 가능한 굴(현재 굴 제외, 덫 포함)"로 바꾸고 `lure.hole`에 기억한다. 유효 시간 동안 `TryDestination`이 같은 규칙을 쓴다. 만료는 스텝 분할 경계로 넣는다(아래 "스텝 분할"). 만료 스텝에 닿으면 아직 `Destination == lure.hole`이고 `State == Normal`일 때 `Stop()` 후 `TryDestination()`으로 평소 목적지를 다시 고른다(지금 구조는 도착·막힘 때만 목적지를 다시 고르므로 이 처리가 없으면 효과가 이동 끝까지 남는다). `Exhausted`는 끌기를 무시한다(숨 소진·출현 규칙 우선). 끌렸을 때 `LureCount++`로 오디오 큐(두더지 위치의 3D 킁킁 소리)를 낸다.
- 스텝 분할(코덱스 2차·3차 반영, 5단계와 공유): `HuntSimulation.Tick`의 이동 루프는 지금 "남은 프레임 시간, 경로 전체의 남은 거리(`Motion.RemainingDistance`), 숨 임계 도달, 덫 반경 도달" 중 가장 먼저 오는 시점에서 스텝을 끊는다. 현재 선분 끝은 경계가 아니다. `RouteMotion.Tick`은 한 번에 여러 선분을 지나간다(`RouteMotion.cs:44-53`). 그래서 다음 셋을 새로 추가한다: "현재 선분 끝까지의 거리"(`RouteMotion`에 `DistanceToWaypoint` 신규), "끌기 만료 시각", (5단계) "다음 격자 칸 경계"(`RouteMotion`에 `DistanceToCellBoundary(cellSize)` 신규). 끌기가 0.1초 뒤 끝나는데 프레임이 0.5초면 0.1초만 가고 재선택한다. 경계에 정확히 닿은 스텝은 위치를 억지로 밀지 않고, 먼저 다음 선분·다음 칸으로 상태를 넘긴 뒤(진행 방향 쪽 칸으로 판정) 다음 반복에서 거리를 다시 계산한다. 그래도 전진이 0인 반복이 생기면 최소 전진량(1e-5m)을 쓰되, 그만큼의 시간과 숨 소모도 같이 처리해 총 시간이 어긋나지 않게 한다.
- 우선순위: 같은 Tick 큐 안에서는 `ScareAt`을 먼저 처리한다. 놀람 정지 중 들어온 `LureAt`은 무시한다(이미 놀란 상태 유지). 새 `LureAt`은 기존 끌기를 대체한다. 음성 `Stomp`의 "정지 중 재입력 무시"는 그대로다.

오브젝트 정의 — `InteractiveObjectDefinition`(ScriptableObject): id, 표시 이름, 프리팹, 효과 종류(`Scare`/`Lure`; `Block`·`Slow`·`Reveal`은 enum에 자리만 두고 이번에 구현하지 않는다), 효과 반경(m), 쿨다운(초), 라운드당 사용 횟수(0이면 무제한), 터치음, 효과음, 허용 바닥 태그 목록(`real:<FloorMaterial>` 또는 `biome:<id>`; 비어 있으면 어디든), 배치 가중치, 끌기 지속 시간(초). 새 쫓기·끌기 변형은 정의 에셋과 프리팹만으로 추가할 수 있다. 새 효과 종류는 코드가 필요하다.

오브젝트 배치와 상태의 분리(코덱스 2차 반영) — `InteractiveObjectLayout`은 불변이다: 위치, 정의, 바닥 태그, `Usable` 판정 결과, 생성 시드. 런타임 상태는 `InteractiveObjectState`가 따로 든다: `Ready / Cooldown / Depleted / Blocked`, 남은 쿨다운, 남은 횟수. `Blocked`는 현실 장애물이 0.6m 안에 등록돼 쓸 수 없게 된 상태로, 횟수를 다 쓴 `Depleted`와 구분한다(장애물이 사라지는 일은 없으므로 그 판에서는 복귀하지 않지만, 통계·디버그에서 구분된다). `Restart`는 상태만 초기화하고 배치는 유지한다.

터치 라우팅 (`TouchInputRouter`, 폰·PC 공용) — 좌클릭·탭의 최종 처리를 한곳에 모은다(코덱스 2차 반영). 판정 순서는 고정이다: ① UI가 차단하는 입력인가 → ② 터치 오브젝트에 맞았는가 → ③ PC 바닥 장애물 입력인가 → ④ 아무 동작 없음.
- 이벤트 소비 기준: `CozyGui.Button`은 `MouseDown`에서 `GUIUtility.hotControl`을 잡고 `Event.Use()`를 부른다(`CozyGui.cs:166-170`). 모든 HUD의 `OnGUI`보다 뒤에 실행되는 라우터 `OnGUI`(`DefaultExecutionOrder` 최대)에서 `Event.current.type == MouseDown`이 아직 `Used`가 아니고 `GUIUtility.hotControl == 0`이면 버튼이 안 가져간 탭이다.
- 차단 영역은 따로 등록한다: `Clickable`은 비활성 버튼에서 이벤트를 소비하지 않고 바로 반환하고(`CozyGui.cs:165`), 카드 배경(`Box`)은 아예 소비하지 않는다. 그래서 `Used`만 보면 비활성 버튼이나 카드 뒤의 오브젝트가 눌린다. `Box` 같은 기본 그리기 함수는 입력을 차단하지 않는다(코덱스 3차 반영: `Box`는 화면 중앙 조준점 `Crosshair`에도 쓰이므로(`CozyGui.cs:138-146`) 모두 차단하면 조준점 밑의 오브젝트를 못 누른다). 차단은 실제 UI 컨테이너에서만 명시적으로 한다: `Button`·`IconButton`·`CircleButton`은 자기 사각형을, 카드·패널·상단 막대·결과 창을 그리는 HUD 코드는 그 컨테이너 사각형을 `CozyGui.BlockWorldInput(rect)`로 등록한다. 조준점·장식·월드 안내 표시(사정거리 원, 느낌표)는 통과시킨다. 등록 목록은 "같은 프레임, 같은 이벤트 전달"에 한정한다(`Time.frameCount`와 `Event.current`의 종류·위치가 바뀌면 비운다). 라우터는 같은 전달 안에서 모든 HUD가 등록한 뒤에 실행되므로 이전 프레임 영역이 남는 문제가 없다. "버튼을 누를 수 있는가"와 "월드 입력을 막는가"를 이렇게 분리한다. 등록은 `CozyGui.Begin`이 세운 `GUI.matrix`를 거쳐 화면 픽셀로 저장한다.
- 좌표: `Event.current.mousePosition`은 좌상단 원점이다. 레이캐스트에는 `new Vector3(p.x, Screen.height - p.y, 0)`로 바꿔 `Camera.ScreenPointToRay`에 넘긴다. 라우터는 `GUI.matrix`가 identity라 `CozyGui.ToGui` 배율은 관여하지 않는다.
- 상태 변경은 `EventType.MouseDown`에서만 한다. `OnGUI`는 한 프레임에 Layout·Repaint 등으로 여러 번 불리므로 그 호출에서는 게임 상태를 바꾸지 않는다.
- 포인터 소유권: `hotControl != 0`인 동안(버튼을 누른 채) 월드 입력은 없다. 버튼에서 시작한 드래그가 밖에서 끝나도 월드 탭이 되지 않는다.
- 월드 탭 조건을 전부 만족해야 한다: `!app.Opening`, `!FlowHud.SettingsOpen`, `!app.DiagnosticsOpen`, `!app.GameplayPaused`, `!Depth.CorrectionArmed`, `Round.Phase == Playing`, `app.Ready`(추적 중). 하나라도 아니면 이벤트를 건드리지 않는다.
- ② 오브젝트: 카메라에서 레이캐스트(오브젝트 전용 레이어, `SphereCollider`를 모델보다 1.5배 크게) → 맞으면 플레이어-오브젝트 거리 ≤ `objectTouchRange`(기본 0, 무제한) → `InteractiveObject.Touch()` → `Event.Use()`. 같은 오브젝트는 `objectRetapSeconds` 안 재탭 무시. 멀티터치는 IMGUI가 첫 포인터만 `MouseDown`으로 보내므로 첫 터치만.
- ③ PC 장애물: 지금 `DesktopInputAdapter.Poll`이 `Update`에서 좌클릭을 읽어 장애물 요청을 보낸다(`DesktopInputAdapter.cs:58`). `Update`는 `OnGUI`보다 먼저 돌아서 뒤에서 이벤트를 소비해도 이미 보낸 요청은 취소되지 않는다. 그래서 좌클릭 장애물 처리를 이 라우터의 ③으로 옮긴다. 키보드 `E`와 하단 버튼의 장애물 요청은 그대로 `DesktopInputAdapter`에 남는다. PC 자동 시뮬레이션과 수동 확인은 같은 라우터 경로를 쓴다.
- 검증: 화면 전환 직후 첫 탭(설정 닫기 → 바로 탭), 버튼 위에서 시작해 밖에서 끝난 드래그, 비활성 버튼 위 탭, 카드 배경 위 탭, 버튼 밖 탭, 오브젝트 위 탭, 조준점 아래 오브젝트를 화면 중앙에서 탭, 오브젝트가 없는 바닥 좌클릭(PC, 장애물 요청 1회만)이 각각 기대대로 가는지 `InteractionVerification` 방식의 이벤트 주입으로 검사한다.

배치 (`InteractiveObjectSpawner`, `RebuildLayers` 안에서 바이옴 생성 다음에):
- 바닥 태그 = 바이옴 칸이면 `biome:<id>`, 아니면 `real:<FloorMaterial>`. 정의의 허용 태그와 매칭. 바이옴 패치 안에는 그 바이옴 전용 오브젝트만, 공통 오브젝트는 바이옴 밖 현실 바닥에만.
- 개수: 관측 면적 `objectAreaPerObject`(기본 2㎡)당 1개, 최소 2개(쫓기·끌기 하나씩), 최대 `objectMaximum`(기본 8). 쫓기·끌기 개수 차이 ≤ 1.
- 패치당 1개, `objectDoublePatchArea`(기본 0.8㎡) 이상인 패치는 2개(쫓기·끌기 하나씩). 패치 테두리 칸은 피한다.
- 관측된 칸 위에만. Unknown·이동 전용 칸(가구 밑 여유)에는 놓지 않는다.
- 거리: 오브젝트끼리 `objectSpacing`(기본 0.8m), 굴 중심에서 `objectHoleMargin`(기본 0.5m = 굴 표시 반지름 0.1 + 회피 반경 0.4), 현실 장애물에서 0.6m(반경 0.3 + 몸통 여유).
- 경로 점수: 굴 쌍 경로까지 거리 0.2~0.5m가 만점, 0.8m에서 0점, 그 바깥은 후보 제외. 0.2m 안은 경로 위에 서 있어 어색하고, 0.8m 밖은 쫓기 반경 1.0m가 경로에 닿지 않는다. 경로 함수는 3단계와 공유한다.
- 평지 공통 오브젝트는 위 경로 거리 규칙을 적용한다. 바이옴 전용 오브젝트는 경로로부터 0.2m 이내도 허용한다(패치가 경로를 따라 자라므로 둘을 동시에 지키면 패치에 오브젝트를 놓을 수 없다). 패치 안에서는 테두리 셀을 피해 안쪽 셀만 쓰고, 효과 반경이 경로에 닿는 후보를 우선한다. 굴·장애물·오브젝트 간격·Unknown 제외 조건은 유지한다.
- 순서: ① 패치마다 전용 오브젝트(쫓기·끌기 번갈아) → ② 남은 개수를 현실 바닥에 공통 2종으로 균형 맞춰 → ③ 유형 하나가 0개면 경로 점수만 완화해 1개 보장(최대 개수 안에서; 꽉 찼으면 다른 유형의 마지막 하나를 뺀다). 그래도 안 되면 그 유형 없이 진행하되 배치 결과에 `Usable = false`를 기록한다. 거리·제외 규칙은 완화하지 않는다. 예외: 한 유형이 들어갈 자리가 더 없으면 나머지 개수는 다른 유형으로 채워 불균형을 허용하고, 생성 로그에 `out of room`으로 남긴다.
- "쓸 수 있는 오브젝트"의 정의: 효과 반경이 굴 쌍 경로의 칸을 하나 이상 덮는 오브젝트. 배치 결과 `InteractiveObjectLayout.Usable`은 쓸 수 있는 쫓기 ≥ 1 그리고 쓸 수 있는 끌기 ≥ 1일 때만 true다. 종류별 한 개가 있다는 것과 실제 경로에서 쓸 수 있다는 것은 다르다.
- 오브젝트는 `HuntNavigation`에 장애물로 넣지 않는다. 플레이 중 현실 장애물이 0.6m 안에 등록되면 그 오브젝트는 `Blocked`로 숨긴다. `Blocked`가 늘어 쓸 수 있는 쫓기 또는 끌기가 0이 되면 HUD에 "터치할 물건이 더 없습니다"를 띄운다(게임은 계속된다. 음성·물건 몰이는 그대로 가능하다).

효과 기본값 — 쫓기 반경 1.0m(음성 0.8m보다 약간 넓게), 끌기 반경 1.2m(1.5m는 굴 간격의 3/4이라 거의 항상 걸려 타이밍의 재미가 없다), 끌기 지속 6초, 쿨다운 8초, 라운드당 3회, 터치 거리 제한 0(무제한, 자리에서 안 움직이면 2.5m로).

입력 방식과 시작 조건 — 입력 방식은 둘이다: `Voice`(기존, 음성 등록 필수, 오브젝트는 있으면 보조로 쓴다)와 `TouchOnly`(마이크를 켜지 않는다). `PrototypeFlowHud` 2단계(놀래킬 말)에 "말 없이 터치로만" 버튼을 추가해 `TouchOnly`로 바꾼다(PlayerPrefs 저장). 시작 조건은 입력 방식에 따라 나눈다(코덱스 2차 반영: `VoiceReady || (TouchOnly && Usable)`로 쓰면 음성을 등록해 둔 사람이 터치 전용을 고를 때 오브젝트가 없어도 시작되고, 마이크는 꺼져 있어 조작 수단이 없는 판이 된다).

```
InputReady = TouchOnly
    ? objectsEnabled && ObjectLayout != null && ObjectLayout.Usable
    : VoiceReady
```

`StartRound`와 `FlowHud` 단계 계산의 `Sensors.VoiceReady`를 이 `InputReady`로 바꾼다. 시작 조건은 매 프레임 다시 계산한다: 준비 화면에서 오브젝트 기능을 끄거나 굴을 다시 배치하면 바로 반영된다. `TouchOnly`인데 `Usable`이 false면 시작 버튼이 꺼지고 "터치할 물건을 놓을 자리가 부족합니다 · 굴 배치를 바꾸거나 말로 놀래키기를 쓰십시오"를 띄운다. 오브젝트 기능이 OFF면 `TouchOnly` 버튼 자체를 숨긴다. `TouchOnly`에서는 `Sensors.SetDemand`가 마이크를 켜지 않는다.

임시 오브젝트 2종 — 쫓기: 빨간 원기둥, 탭하면 90° 쓰러짐. 끌기: 초록 구, 탭하면 작은 구가 떨어짐. 소리는 기존 `Tone()`으로 만든 임시음.

연출 컴포넌트 4종 — 모델마다 애니메이션을 만들지 않고 공통 컴포넌트로 처리한다. `쓰러짐`(기울어졌다가 회복), `튀어오름`(위로 점프 후 착지), `열매 떨어짐`(흔들림 + 작은 물체가 떨어져 바닥에 남음), `먹이 등장`(물체가 쏟아져 바닥에 남음). 쿨다운 중에는 쓰러진 채·열매가 떨어진 채로 두고, 회복되면 원래대로 돌아간다. 회색 처리보다 "지금 못 쓴다"가 잘 보인다. 소진되면 작은 흔적(그루터기·빈 자리)만 남겨 위치 감각을 유지한다.

실제 오브젝트 10종(사용자 결정 2026-10-25) — 코드 변경 없이 정의 에셋과 프리팹으로 추가한다. 문법: 쫓기 = 소리 나는 것, 끌기 = 먹을 것이 땅에 떨어지는 것.

| 바닥 | 쫓기 | 연출 | 끌기 | 연출 |
| --- | --- | --- | --- | --- |
| 어디든 | 종 | 쓰러짐(흔들리며 땡) | 채소 바구니 | 쓰러짐 + 먹이 등장(기울며 당근·감자가 쏟아짐) |
| 눈밭 | 눈사람 | 쓰러짐(쿵) | 소나무 | 열매 떨어짐(솔방울) |
| 꽃밭 | 벌집 | 튀어오름(벌 떼가 윙윙) | 사과나무 | 열매 떨어짐(사과) |
| 늪 | 개구리 | 튀어오름(펄쩍, 첨벙) | 미끼통 | 먹이 등장(뚜껑 열리고 지렁이) |
| 낙엽 | 허수아비 | 쓰러짐(팔 퍼덕, 까마귀 울음) | 참나무 | 열매 떨어짐(도토리) |

높이 15~25cm(굴 지름 20cm 기준). 오브젝트당 로우폴리 모델 1개(500폴리곤 이하, Lit)와 소리 2개(터치음, 효과음). 끌기 반응음(킁킁)은 공통 하나.

검증 — `Editor/StimulusVerification.cs` 신규: 오브젝트 놀람이 오브젝트 기준 반대 방향(플레이어 방향 아님), 발밑 분기 비적용, 자극 위치 = 두더지 위치일 때 방향 결정성, `Stomp` 결과 회귀(`BehaviourVerification` 전부 통과), 끌기가 가장 가까운 굴 선택, 만료 시각에서 스텝이 끊기고 목적지를 재선택(0.1초 뒤 만료 + 0.5초 Tick), 같은 총시간을 작은 Tick 여러 번과 큰 Tick 한 번으로 진행했을 때 위치·숨·목적지 일치, 끌기 만료와 숨 소진이 같은 시각인 경우, 일시정지 중 타이머 정지(`Tick` 미호출로 `Elapsed` 불변), Exhausted 무시, 같은 Tick의 Scare > Lure, 쫓기 성공 시 끌기 취소, 배치 제외 규칙, 유형별 최소 개수, `Usable` 판정(반경이 경로를 못 덮는 배치는 false), `Blocked`와 `Depleted` 구분, `TouchOnly`에서 `VoiceReady`만으로 시작되지 않음, 시드 재현(저장된 시드로 재생성 시 동일).

완료 기준(에디터): `StimulusVerification`·`BehaviourVerification` 통과. 터치 전용으로 시작해 오브젝트만으로 덫에 몰아넣는 PC 자동 시뮬레이션 1건. PC에서는 마우스 클릭이 터치를 대신한다.

### 5단계 — 바이옴별 두더지 속도

4단계 다음에 이어서 한다. 바이옴 종류는 정해졌으므로(눈밭·꽃밭·늪·낙엽) 배율도 표의 값으로 넣는다.

- `BiomeDefinition.speedMultiplier`(기본 1). 현실 재질은 항상 1.
- `HuntSimulation`에 `Func<Vector2, float> SpeedScale` 주입. `Speed` 계산에 곱한다.
- 이동 루프: 4단계에서 새로 넣는 스텝 분할 경계(현재 선분 끝, 끌기 만료)에 "다음 격자 칸 경계"(`RouteMotion.DistanceToCellBoundary`)를 추가한다. 그러면 한 스텝 안에서 속도가 바뀌지 않는다. 선분 끝 분할은 4단계에서 신규 구현하는 것이지 기존 동작이 아니다.
- 3단계 6번의 통과 길이 조건은 `normalSpeed × multiplier`로 바꾼다. 빠른 바이옴은 패치가 커진다.
- 숨 소모 규칙(결정 사항 12 참조): 숨은 시간 기준을 유지한다. 느린 바이옴에서는 같은 거리에 숨을 더 쓰고, 그만큼 늪 쪽으로 몰면 지치기 쉬워진다. 이것을 바이옴의 전략적 특성으로 둔다. 거리 기준으로 바꾸지 않는다.
- 플레이어가 속도를 느끼려면 이동 소리 피치나 템포를 속도에 연동해야 한다. `AudioSource.pitch`를 `0.85~1.2`로 매핑하는 것이 가장 싸다.
- 검증: 칸 경계에서 스텝이 끊기는지, 총 이동 시간이 구간별 `길이/속도` 합과 일치하는지, 같은 총시간을 작은 Tick 여러 번과 큰 Tick 한 번으로 진행했을 때 결과 일치, 음수 좌표·대각선 이동·경계 위 시작·경로가 꺾이는 위치, 배율 1이면 기존 `BehaviourVerification`과 동일 결과.

### 3-7. 최종 조정 패스 (실기기, 전부 구현된 뒤 한 번)

폰 한 대, 같은 바닥에서 토글을 번갈아 켜며 값을 맞춘다. 커밋·APK 출처·폰 모델·조명 조건을 함께 기록한다(대화 보고와 CSV, 문서 파일은 사용자가 요청할 때만).

| 순서 | 보는 것 | 맞추는 값 |
| --- | --- | --- |
| 1 | 조명 ON/OFF. 두더지·굴·덫 밝기, 그림자 방향과 진하기, 추정값 끊김 시 복귀 | `lightIntensityScale`, `shadowStrength`, `lightLerpSpeed` |
| 2 | 같은 바닥을 밝은 곳·그늘·어두운 실내에서 스캔. CSV로 오분류율·판정 불가율, Gray-world ON/OFF 비교 | 밝기 경계 4개, `grayWorldEnabled`, `materialMinimumVotes`·`materialTopShare`·`materialMargin`, `darkSaturationScale` |
| 3 | 색 좌표 정합(프로브 흰 네모와 실제 바닥) | 기존 `[FloorColor]` 로그 |
| 4 | 바이옴 패치가 실제 바닥 위에서 보이는지, 테두리 가독성, 두더지 통과 시 소리 전환과 끊김 | `biomeMinimumContrast`, `biomePatchTargetArea`, `soundSwitchHoldSeconds` |
| 5 | 터치 명중률, UI 버튼과 겹침, 반경·쿨다운 체감, 터치 전용 시작 | `objectTouchRange`, 정의별 반경·쿨다운·횟수·지속 |
| 6 | 바이옴별 속도 차이가 소리로 느껴지는지 | 배율 4개, `speedPitchRange` |
| 7 | 장시간 플레이 프레임 시간·발열, 추적 중단·복귀 | 스캔 주기, 그림자 해상도 |

값 조정이 기본이고 바뀐 값은 `PrototypeSettings.asset`에 반영한다. 다만 좌표 정합·오클루전·터치 명중·추적 복귀는 값으로 안 풀릴 수 있다. 그런 항목은 증상·로그·재현 조건을 기록하고 수정 단계를 열어 코드를 고친 뒤 다시 확인한다. "값만 바꾸면 된다"고 전제하지 않는다.

## 4. 결정 사항 (2026-10-25 확정)

1. Unknown 칸의 소리 — Earth 유지. 조용한 구간은 추적 게임에서 곧 버그다. 확정 시 Unknown 칸 수·비율을 `[FloorColor]` 요약에 찍어 투표 확정 조건(`materialMinimumVotes`·`materialTopShare`·`materialMargin`) 조정 근거로 쓴다.
2. 재시도(`Restart`) 때 바이옴·오브젝트 — 유지. 같은 판을 다시 해보는 것이 밸런스 조정에 필요하다. 새 배치는 "굴 배치" 버튼으로.
3. 바이옴 "물" — 후보에서 제외, "늪"으로 대체. 현실 `Water` 분류가 가장 불안정해 로그에서 둘을 구분할 수 없다.
4. 터치 전용 시작값 — 3단계·4단계 본문의 효과 기본값 참조. 플레이로 조정한다.
5. 5단계 — 포함. 4단계에 이어서. 속도가 없으면 바이옴은 소리 나는 장식이다.
6. 바이옴 선택 기준 — 재질별 허용 목록이 아니라 영역 밝기 대비(`biomeMinimumContrast` 0.3).
7. 바이옴 표현 — 평면, 돌출 없음, 어두운 테두리, 옆면 텍스처 없음.
8. 바이옴 크기 — 최소 통과 3초(0.3m), 목표 0.4㎡, 최대 1.0㎡, 최소 폭 3칸.
9. 오브젝트 — 바이옴당 쫓기·끌기 하나씩 + 공통 2종, 총 10종. 공통 끌기는 채소 바구니(당근이 들어가는 연출은 기각).
10. 실기기 테스트 — 단계마다 하지 않고 전부 구현된 뒤 한 번, 값 조정용으로(3-7절). 코드 수정이 필요한 문제가 나오면 수정 단계를 연다.
11. 코덱스 1차 검수(2026-10-25) 반영 — 스캐너 색 탈락 분리, 투표 확정 조건·최근 창·스냅샷 갱신, `MaterialSource` 구분, 공통 `RebuildLayers`와 PC 경로, 자극 `Radius`/`Duration` 분리와 끌기 만료·취소·동일 위치 처리, IMGUI 이벤트 소비 기반 터치 라우팅, 3×3 열기와 연속 통과 길이, 터치 전용 `Usable` 조건, 조명 3상태, 관측 칸 그림자 수신면, 성능은 측정 항목. 바이옴 종류·오브젝트 10종·속도 배율·밝기 대비 선택은 이 대화에서 사용자가 정한 것이므로 유지.
12. 숨 소모 규칙(5단계) — 확정(사용자 결정 2026-10-25): 시간 기준 유지. 느린 바이옴에서 같은 거리에 숨을 더 쓰는 것을 바이옴의 전략적 특성으로 둔다. 거리 기준으로 바꾸지 않는다.
13. 코덱스 2차 검수(2026-10-25) 반영 — 입력 방식별 시작 조건(`TouchOnly`는 `Usable` 필수, `VoiceReady` 우회 제거), 좌클릭·탭 처리를 라우터 한곳으로(차단 영역 등록, 좌상단 좌표 변환, MouseDown에서만 상태 변경, PC 좌클릭 장애물 이전), 직접 판정(`DirectMaterial`)과 보정 재질(`Material`) 분리, 끌기 만료·칸 경계를 스텝 분할 경계로, 유채색·무채색별 신뢰도와 최소 유효 가중치, 과노출 기준은 의심 기준, 스캔 중 두 경로 비교 로그, 토글 적용 시점 정책, 저장된 시드로 재생성, 바이옴·오브젝트 OFF 범위, 배치와 상태 분리·`Blocked`, 숨 찬 속도에서의 홀드 검사, 밝기 계산식 통일, 타임아웃 시 환경광 복원, 단계 안 작은 수직 구현 우선.
14. 단계별 보고 — 대화로만 한다. 단계마다 md 파일을 만들지 않는다(사용자 결정 2026-10-25).
15. 코덱스 3차 검수(2026-10-25) 반영 — `Box`는 차단하지 않고 UI 컨테이너만 명시 차단, 선분 끝 스텝 분할은 신규 구현(`RouteMotion.RemainingDistance`는 경로 전체 길이), `DirectMaterial`은 `FloorMaterial?`로 null이 판정 없음, 바이옴 영역 참여 조건은 직접 판정 유무만, 바이옴 기능 토글과 디버그 표시 토글 구분(기능 토글로 숨겨도 오브젝트 상태 유지).

## 5. 인스펙터 파라미터 (추가분)

`PrototypeSettings`에 섹션별로 넣는다.

- 조명: `fieldLightingEnabled`, `lightIntensityScale`, `lightLerpSpeed`, `lightEstimationTimeoutSeconds`, `shadowStrength`
- 색: `brightnessDarkEnter/Exit`, `brightnessBrightEnter/Exit`, `grayWorldEnabled`, `grayWorldGainMin/Max`, `grayWorldUpdateRate`, `darkSaturationScale`, `blownHighlightValue/Saturation`, `materialVoteWindow`(8), `materialMinimumVotes`(3), `materialTopShare`(0.6), `materialMargin`(0.2), `materialMinimumWeight`(1.0), `darkWarningSeconds`
- 저장 위치: 공통 값은 `PrototypeSettings`에, 오브젝트별 반경·쿨다운·횟수·지속과 바이옴별 소리·배율은 각 정의 에셋(`InteractiveObjectDefinition`, `BiomeDefinition`)에 둔다. 최종 조정에서 바뀐 값도 같은 자리에 저장한다.
- 바이옴: `biomesEnabled`, `biomeRegionMinimumArea`(2.0㎡), `biomeRegionMinimumShare`(0.4), `biomeHoleMargin`(0.3m), `biomePatchGap`(0.3m), `biomePatchesPerRegion`(2), `biomeMaximumPatches`(4), `biomeCoverageShare`(0.35), `biomeMinimumTraverseSeconds`(3), `biomePatchTargetArea`(0.4㎡), `biomeMaximumPatchArea`(1.0㎡), `biomeMinimumWidthCells`(3), `biomeMinimumContrast`(0.3), `soundSwitchHoldSeconds`(0.4), `biomeDefinitions[]`
- 오브젝트: `objectsEnabled`, `objectAreaPerObject`(2㎡), `objectMaximum`(8), `objectDoublePatchArea`(0.8㎡), `objectHoleMargin`(0.5m), `objectSpacing`(0.8m), `objectObstacleMargin`(0.6m), `objectRouteBand`(0.2~0.5m 만점, 0.8m 제외), `objectTouchRange`(0), `objectRetapSeconds`(0.25), `objectDefinitions[]`(반경·쿨다운·횟수·지속은 정의별)
- (5단계) `biomeSpeedEnabled`, `speedPitchRange`

## 6. 검증 묶음

| 검사 | 종류 | 단계 |
| --- | --- | --- |
| `BehaviourVerification`, `RoundVerification` | 기존, 회귀 | 전 단계 |
| `FloorScanVerification` | 기존, 색 사례 회귀 | 2 |
| `FloorColorVerification` | 신규 | 2 |
| `BiomeVerification` | 신규 | 3 |
| `StimulusVerification` | 신규 | 4 |
| 땅속 그림자 캐스팅 Off | `TorchVerification`에 추가 | 1 |
| `ValidateFoundation` 확장 | 홀드 < 통과 시간, 배율 범위 | 3 |
| 실기기 최종 조정 | 3-7절 | 전부 구현된 뒤 한 번 |

실기기 기록은 커밋·APK 출처·폰 모델·조명 조건과 함께 대화로 보고한다. 문서 파일은 사용자가 요청할 때만 만든다.

## 7. 단계별 보고 형식

각 단계가 끝나면 다음 여섯 항목을 대화로 보고한다. 단계마다 문서 파일(md)은 만들지 않는다(사용자 결정 2026-10-25). 문서가 필요하면 사용자가 따로 요청한다.

1. 구현 내용과 변경 파일 목록
2. 기존 구조를 재사용한 부분(무엇을 어디서 가져왔는지)
3. Inspector·설정 에셋에서 조절할 값과 기본값(최종 조정에서 볼 것은 표시)
4. 실행한 검증(명령, 커밋, 실행 시각)과 결과(통과 수, 실패 내용)
5. 실기기 확인이 필요한 항목(최종 조정 패스로 넘기는 것)
6. 남은 문제와 다음 단계

APK 빌드는 각 단계 끝에 성공 여부만 확인한다(`PrototypeAndroidBuild.Begin`). 설치와 실기기 테스트는 하지 않는다. 빌드가 깨지는 것을 마지막에 한 번에 발견하지 않기 위해서다.

## 8. 작업 순서 요약

```
0 기준 확보 ─ 1 조명 ─ 2 색 판정 ─ 3 바이옴 ─ 4 터치 오브젝트 ─ 5 속도 ─ 최종 조정(실기기 1회)
```

단계 사이에 멈추지 않는다. 2단계의 `DirectMaterial`이 3단계 영역 탐지의 입력이고, 3단계의 레이어·시드·경로 점수가 4단계 배치의 입력이라 순서를 바꾸지 않는다. 각 단계 끝에 7장 형식으로 대화 보고를 하고, 5단계까지 끝나면 APK를 빌드해 최종 조정으로 넘어간다.

각 단계 안에서는 끝까지 연결되는 작은 구현을 먼저 만들고 그 뒤에 넓힌다(코덱스 2차 반영). 소리가 안 바뀔 때 생성기 문제인지 오디오 문제인지, 터치가 안 될 때 배치 문제인지 입력 문제인지를 바로 가르기 위해서다.

| 단계 | 먼저 끝까지 연결할 것 | 그 뒤 확장 |
| --- | --- | --- |
| 1 조명 | 기본 광원, 3상태 전환, 설정 저장·복원 | SH 환경광, 그림자 수신면, 세기·색 조정 |
| 2 색 판정 | 형상/색 필터 분리, 투표와 확정, 두 경로 비교 로그 | Gray-world, 밝기 단계, 안내, 세부 임계값 |
| 3 바이옴 | 수동으로 지정한 테스트 패치 하나에서 표시와 소리 전환 | 영역 탐지, 자동 배치, 테두리, 연출 |
| 4 터치 | 수동으로 놓은 임시 오브젝트 2개로 쫓기·끌기와 라우터 | 자동 배치, 태그, `Usable`, 연출, 터치 전용 시작 |
| 5 속도 | 두 영역을 지나는 고정 경로의 시간 검증 | 바이옴 연결, 피치 |
| 통합 | 재시작·토글·추적 복귀·터치 전용 시작 회귀 | 최종 조정 |
