# 공용 엔진 (ArHunt)

두 게임(두더지 몰이, 시그널 헌터)이 함께 쓰는 코드와 자원입니다. 바닥 스캔과 필드 준비, 몰이, 전투, 손동작·음성 입력, 소리·진동·화면 표시가 여기 있습니다. 게임마다 다른 메뉴·성장·밸런스 데이터는 `../Games` 아래에 있습니다. 전체 구조와 그렇게 나눈 이유는 [설계 개요](../../../Docs/Architecture.md)에 있습니다.

엔진만으로 실행하는 씬은 없습니다. 두더지 몰이는 `../Games/MoleHunt/Scenes/MoleHunt_Main.unity`, 시그널 헌터는 `../Games/SignalHunter/Scenes/SignalHunter_Main.unity`로 실행합니다.

일반몹은 몰이 → 포획 → 반격 없는 전투 → 몰이 결과로 진행합니다. 시작 화면의 보스전은 별도 전투 프로필과 반격·카메라 방향 회피를 사용합니다. 콤보·마법·조준·부위 판정은 공통입니다.

## 코드 위치

| 폴더 | 역할 |
|---|---|
| `Scripts/App` | 플레이 세션(`HuntSession`), 기기별 플랫폼, 필드 준비, 필드 레이어, 도구, 중앙 설정 |
| `Scripts/Core/Hunt` | 몰이·굴·오브젝트·센서 규칙 |
| `Scripts/Core/Combat` | 턴·콤보·마법 공격 규칙 |
| `Scripts/Core/Field` | 바닥·색상·바이옴·스캔 규칙 |
| `Scripts/Core/Inventory`, `Quests`, `Records`, `Input` | 아이템·퀘스트·기록·입력 규칙 |
| `Scripts/Combat` | 몬스터·마법 데이터와 공통 전투 컨트롤러 |
| `Scripts/Input` | AR·카메라·손동작·음성·기기 입력 |
| `Scripts/Output/UI`, `World`, `Rendering` | 화면 UI·월드 표현·렌더링 |
| `Scripts/Output/Audio`, `Haptics`, `Diagnostics`, `Records` | 음향·진동·진단·저장 |
| `Editor/Build`, `Inspectors`, `Setup`, `Verification` | 빌드 준비·Inspector·검증 설정·규칙 검증. 두더지 씬 구성과 APK 빌드는 `../Games/MoleHunt/Editor` |

코드는 어셈블리 세 개로 컴파일합니다: `Scripts/Core`는 `ArHunt.Core`, `Scripts`의 나머지는 `ArHunt.Engine`, `Editor`는 `ArHunt.Engine.Editor`입니다. 게임의 코드는 게임마다 따로인 어셈블리에 있어, 엔진에서 게임의 클래스를 부르면 컴파일이 되지 않습니다.

`Scripts/Core`는 `ArHunt.Core` 어셈블리로 따로 컴파일합니다. 규칙만 두는 곳이라 씬에 붙는 컴포넌트(MonoBehaviour)는 넣지 않으며, 어셈블리 경계 때문에 Core의 코드는 그 바깥의 입력·출력·세션 코드를 참조할 수 없습니다. `BossBattle` 계열 이름의 코드도 일반몹과 보스가 공유합니다.

가장 큰 클래스 `HuntSession`은 한 클래스를 여러 파일로 나눠 두었습니다. `HuntSimulation`(상태와 시간 진행, `.Stimuli`, `.Obstacles`)과 `FlowHud`(흐름, `.Preparation`)도 같은 방식이며, 경로 선택은 `HuntRouteChoice`, 장애물 배치 판정은 `ObstaclePlacement`, 기본 설정 팝업은 `SettingsCard`라는 별도 클래스입니다. 사냥 화면은 `HuntHud`가 폰 화면과 PC 화면 가운데 하나에 넘기며, 화면마다 클래스가 따로 있습니다.

| 클래스 | 파일 | 담은 것 |
|---|---|---|
| `HuntSession` | `HuntSession.cs` | 세션이 갖고 있는 것: 씬 연결, 게임의 규칙(`IGameRules`)과 이벤트, 상태 |
| | `HuntSessionStartup.cs` | 시작할 때 부품을 의존 순서대로 조립하고, 끝날 때 정리 |
| | `HuntSessionFrame.cs` | 한 프레임: 입력 확인, 명령 처리, 라운드 진행, 화면 반영 |
| | `HuntSessionFlow.cs` | 다음에 갈 곳: 첫 화면, 스캔, 라운드, 포획·보스 전투, 진단 |
| | `HuntSessionField.cs` | 스캔한 바닥을 플레이할 필드로 준비하고 확정 |
| | `HuntSessionLayers.cs` | 바이옴·오브젝트를 바깥에서 부르는 창구 |
| | `HuntSessionScreens.cs` | 화면이 받는 인터페이스(`IQuestSession` 등 다섯 개)의 구현 |
| `GameSettings` | `GameSettings.cs` | 게임의 데이터 연결(문구, 보스, 기술, 아이템, 퀘스트, 손 인식)과 시작할 때의 검사 |
| | `GameSettingsBoard.cs` | 바닥 격자와 굴 배치, 배치 탐색에 넘기는 규칙 객체 |
| | `GameSettingsDepth.cs` | 깊이로 읽는 현실 물건과 손 전경 가림 |
| | `GameSettingsDesktop.cs` | PC에서의 이동·시선과 대역 바닥 |
| | `GameSettingsFeedback.cs` | 손전등과 필드 조명, 효과음, 재질별 소리·진동 |
| | `GameSettingsLayers.cs` | 바이옴과 터치 오브젝트, 그 배치에 넘기는 규칙 객체 |
| | `GameSettingsRound.cs` | 라운드의 시간·빛·음성·센서, 몰이 규칙과 라운드 규칙 만들기 |
| | `GameSettingsScan.cs` | AR 바닥 스캔과 바닥색 판정 규칙 |
| | `GameSettingsTarget.cs` | 몰이 대상과 세션용 복사본, 대상의 값을 설정의 이름으로 읽는 속성 |
| `HuntPlatform` | `HuntPlatform.cs`, `DesktopPlatform.cs`, `PhonePlatform.cs` | 기기의 능력에 대한 답과, 기기별 장비 선택·화면 설정·입력 읽기 |
| `HuntHud` | `HuntHud.cs` | 진입점 `OnGUI`: 폰 화면은 `PhoneHuntHud`에, PC 화면은 `DesktopHuntHud`에 넘김. 두 화면이 함께 읽는 것(디버그 글, 알림, 결과 화면, 퀘스트 패널)을 갖고 있음 |
| `PhoneHuntHud` | `PhoneHuntHud.cs` | 폰 플레이 화면의 뼈대: 상태 카드, 조준점, 알림, 손전등 버튼 |
| `ToolPanels` | `ToolPanels.cs` | 도구 막대, 가방, 설치 메뉴, 배치·철거 카드 |
| `QuestPanel` | `QuestPanel.cs` | 퀘스트 토글과 목록. 맵 확인 화면과 사냥 화면이 같은 것을 그림 |
| `DesktopHuntHud` | `DesktopHuntHud.cs` | PC 개발자 화면 |
| `HuntDebugReport` | `HuntDebugReport.cs` | PC 화면과 폰 디버그 띠가 함께 보여 주는 디버그 글 |
| `ObstacleNotice` | `ObstacleNotice.cs` | 물건 등록 결과 알림을 띄워 둘 시간 |
| `HuntResultScreen` | `HuntResultScreen.cs` | 라운드별 결과 표시 지연, 공개 순서, 터치 스크롤과 화면 이동 |
| `CapturedEncounter` | `CapturedEncounter.cs` | 몰이 시작 시점의 몬스터 복사본과 포획 전투 시작·정리 |

## 데이터와 에셋

게임마다 `Settings/GameSettings.asset`이 그 게임의 전체 연결이 시작되는 설정입니다(두더지 몰이는 `../Games/MoleHunt/Settings`, 시그널 헌터는 `../Games/SignalHunter/Settings`). 몬스터·마법·아이템·퀘스트·손 인식·오브젝트·바이옴은 각각 연결된 에셋에서 편집합니다. 모델·소리·셰이더·AR 장비(`Models`, `Audio`, `Resources`, `ARRig`)는 이 폴더에 있고 두 게임이 함께 씁니다.

- [설계 개요](../../../Docs/Architecture.md)
- [문서 목록](../../../Docs/README.md)
- [공통 전투](../../../Docs/Design/Shared-Monster-Combat.md)
- [데이터 편집](../../../Docs/Design/Gameplay-Data-Assets.md)
- [개발·검증 도구](../../../Tools/README.md)
- [이전 README와 단계별 이력](../../../Docs/Archive/Prototype-README-before-organization.md)

과거 문서의 빌드·검증 수치는 당시 상태입니다. 최신 소스의 모바일 실기기 검증 완료를 뜻하지 않습니다.

## 실행 책임 분리

- `GamePauseState`: 수동·설정·진단·전투·재질/진동 시험·앱 포커스 상실의 정지 사유. 첫 화면은 Manual 정지 상태이며 `ReturnToOpening`도 이를 복원하고 `BeginScanning`이 해제한다. 포커스 사유는 기기에서만 적용하며(에디터는 Game 뷰 밖 클릭마다 포커스를 잃음) 알림창·시스템 다이얼로그로 초점을 잃는 동안 몰이를 멈춘다. 해제는 해당 사유만 제거한다. `ToolController`의 도구 상태를 읽어 시간 정지 여부를 판단하되 설치 요청 처리는 허용한다.
- `ToolController`: 메뉴·위치 지정·철거·인벤토리를 하나의 `ToolMode`로 관리한다. 조준·배치 검증·요청 대기·아이템 사용도 여기서 진행한다. UI와 깊이 입력을 비활성화해도 도구 상태를 바꾸지 않으며, 재시작·전투·진단 전환·앱 일시정지에서 명시적으로 초기화한다. 초기화는 대기 중인 설치 요청도 취소한다. 센서와 장애물의 철거 요청(`ReleaseSensor`, `ReleaseObstacle`)도 여기서 보낸다.
- 휴대폰 HUD가 새 라운드를 처음 그릴 때는 안내·피드백만 초기화한다. 그리기 전에 열린 인벤토리·설치·철거 상태를 닫거나 게임 정지를 해제하지 않는다.
- `PhoneDepthInput`: 깊이/색상 샘플, 환경 높이, 실제 물체 윤곽을 관측한다. 기존 진단 도구용 설치 API는 `ToolController`로 전달하는 호환 인터페이스다.
- `HuntInputQueue.SubmitTracked`: 요청 ID와 완료 콜백. 라운드·시뮬레이션이 승인/거절 이유를 직접 돌려주고, 폐기된 요청은 취소 결과를 받는다. 전달된 입력을 뒤늦게 카운터·좌표로 맞추지 않는다. 오브젝트 사용 횟수는 취소된 요청에만 환불한다.
- `FieldLifecycle`: 관측 바닥·배치 준비·현재 라운드의 소유자. 스캔 갱신·확정·재시작이 한 라운드 생성 경로를 사용한다. 확정 필드 재시도는 기존 굴 위치를 유지한다. `HuntSession`은 표시·음향·AR 연결을 담당한다.
- `FieldLayers`: 필드 위의 바이옴 패치와 터치 오브젝트. 두 배치와 각 레이어의 켜짐 여부, 어느 준비 필드의 레이어를 보여 주고 있는지를 갖고, 배치나 스위치가 바뀔 때 표시·오브젝트 런타임·라운드를 함께 맞춘다. `FieldLayerContext`로 현재 격자·확정 바닥·굴 배치·라운드·표시 높이만 받는다.
- `PreparationFlow`: 스캔 확정, 보여 준 필드, 준비 단계 뒤로 이동, 음성 재확인. 준비 완료 필드 표시는 Update에서 수행한다. 초기화 이벤트를 UI가 구독하며, `HuntSession`이 UI를 거쳐 준비 상태를 초기화하지 않는다. Repaint에서 보여 준 필드를 기록하는 것은 사용자가 실제로 본 배치만 확정하기 위한 승인 기준이다.
- `HuntTargetSelection`은 새 스캔의 사냥 대상을 선택·복원하고 보드와 초상화를 같은 대상으로 갱신한다. 재시도에는 현재 대상을 유지한다.
- `FieldPreparationTiming`은 프레임당 탐색 예산을 한 번 배정하고 필드 표시·준비에 든 시간과 지연 프레임 수를 집계한다.
- `RoundSettlement`: 퀘스트 정산·기록·경험치 이벤트·저장 재시도. `HuntSession`은 전투 분기보다 먼저 재시도를 호출한다. 화면과 게임은 `HuntSession.Settlement`에서 마지막 점수·기록·순위를 읽고 경험치 이벤트를 구독한다.
- `HuntPlatform`: 기기마다 다른 것. `DesktopPlatform`과 `PhonePlatform`이 장비 선택(`Select`), 화면 설정(`ConfigureScreen`), 입력 읽기(`Poll`)를 맡고, 능력(`ScansFloor`, `HasArCamera`, `HearsVoice`, `HasPointer`, `Handheld`, `WorldTracked`)을 답한다. 다른 코드는 PC인지 묻지 않고 필요한 능력을 묻는다.
- `FieldQuestCapabilities`: 준비한 필드의 바이옴, 오브젝트 사용 가능 여부, 장애물·센서 설치 가능 여부로 낼 수 있는 퀘스트 조건을 판정한다.
- `FieldObjectRuntime`: 오브젝트 사용 횟수·쿨다운·장애물 가림·미전달 터치 환불. `FieldObjectContext`로 현재 필드·라운드·플레이어 위치·필요 수치만 받고, 입력 큐·표시·음향 콜백은 초기화 시 연결한다. `HuntSession` 참조를 보관하지 않는다.
- `GameSettings.ValidateDataAssets`: 몰이 대상·보스·기술 데이터베이스·아이템 지급·손 인식·퀘스트 데이터베이스 참조와 기술 목록 유효성을 Awake에서 한 번 검사한다. 빠진 참조는 첫 포획이나 보스 버튼이 아니라 시작 시점에 실패한다.
- `GameSettings.CreateHuntSessionCopy`: 실행 세션의 설정과 몰이 몬스터 프로필 복사본. 준비 경로·몰이 규칙·모델·제목·포획 전투가 같은 대상에서 파생된다. 원본 에셋이나 선택 필드를 바꿔도 이미 시작한 세션의 대상을 교체하지 않는다. 원본 변경은 다음 실행부터 적용한다.
- `BoardView`: 몰이 모델·굴·덫·디버그 위치와 하위 표시 클래스 연결. `ScanProgressView`는 스캔 점·외곽선, `BoardFloorView`는 PC 바닥·실측/보간 격자, `BoardPlacementView`는 장애물·설치 미리보기를 담당하며 생성한 메시·재질도 각각 해제한다.
- `ArFloorScanner`: AR 영상·깊이 프레임 획득과 관측 처리 연결. `FloorObservationProcessor`는 색상 통계·픽셀 주변 편차·셀별 연속 프레임 근거, `FloorHeightCorrection`은 깊이 높이 안정성·지연 보정·비동기 앵커 이동을 담당한다. 보정 취소/재스캔은 오래된 앵커 요청을 무효화한다. 진단 UI는 `ProbeObserved`를 구독해 기록하며 스캐너가 UI를 찾지 않는다.
- `HuntSimulation`: 놀람 종료와 굴 도착/포획 전환을 공통 메서드에서 처리한다. 경로와 도망 여부를 함께 갱신하며, 유인 상태는 없음·이동·머무름 중 하나만 갖는다. 시간 경계 분할·난수 선택 순서·이벤트 순서는 유지한다.
- `BossBattleController`: 일반몹과 보스의 공통 전투 진행 연결. 전투 규칙·기술 목록은 런타임 복사본을 만들기 전에 원본으로 검증하며, 검증 실패는 복사본을 남기지 않는다. 포획 전투 진입은 라운드당 한 번만 시도하고, 실패하면 예외를 한 번 기록한 뒤 일반 몰이 결과 화면으로 진행한다. 일시정지·포커스·추적 복귀 직후의 큰 프레임 간격은 전투 틱에서 0.1초로 제한해 예고 시간이 한 번에 소진되지 않는다.
- `QuestConditions`: 조건별 선정 가능 여부·선정 매개변수·이벤트 판정을 한 구현으로 묶는다. `QuestSet`은 추첨, `QuestJudge`는 포획 필요 여부 적용, `RoundScore`는 보상 합산을 맡는다. 새 조건은 enum과 등록표에 구현을 함께 추가하며, 미지원 조건은 에셋 검증과 실행 시 거부한다.
- `DesktopCommands`: PC 행동 키와 화면/일시정지별 허용 조건을 해석한다. `HuntSession`은 명령 실행만 담당하고, `DesktopInputAdapter`는 카메라 이동·조준점 계산·게임 입력 전달을 맡는다. PC와 폰의 어댑터는 `IInputAdapter`(자세·카메라·추적 여부·버튼 입력)를 함께 구현하고, 세션은 `Viewer`로 읽는다. 진단/정지 중 행동 입력과 재시작 단축키를 차단하며, 시작 화면의 Enter와 진단 화면을 닫는 F8은 허용한다. 재시작·셔플·화면 전환 키가 눌린 프레임에는 이전 판의 행동 입력을 보내지 않는다.
- `ArHandForeground`: 카메라 영상 유효성과 콤보 입력 세대를 별도로 관리한다. 공격·콤보 초기화는 현재 손 가림을 유지하고, 초기화 전 촬영 결과의 제스처만 무시한다. 추적 중단·화면 변경·영상 만료는 손 가림도 무효화한다.
- 전투 앵커: 기기에서 `BossBattleController`는 `ARAnchor → Battle root → BossModelView → 모델` 계층을 만든다. 보스는 월드 자세로 즉시 나타나고 같은 자세로 `ARAnchorManager.TryAddAnchorAsync`(자유 앵커, 바닥 평면 불필요)를 요청해 성공하면 Battle root를 앵커 아래로 옮긴다. 30cm 미만의 앵커 보정은 Battle root의 로컬 위치로 흡수해 0.3초에 걸쳐 되돌리고, 그 이상은 즉시 따라간다(추적 상실과 함께 오며 그동안 보스는 숨겨진다). 보정은 부착 시점의 기준 로컬 오프셋 위에 더하며 회전은 흡수하지 않는다. 앵커 요청은 스폰당 최대 3회(최초 요청·실패/5초 무응답 뒤 재시도·추적 상실 교체 모두 포함)이고 5초 간격이며, 새 전투·재도전의 Spawn마다 초기화한다. 세대 번호 증가는 요청을 취소하지 않으므로 늦게 도착한 앵커는 파괴한다. 세션은 추적 중인데 앵커만 2초 넘게 추적을 잃으면 교체를 요청한다. 앵커 매니저가 없으면 바로 포기하고, 서브시스템이 아직 실행 전이면 시도 횟수를 쓰지 않고 1초 간격으로 최대 15초 재확인한 뒤 포기한다. 앵커 생성 실패·미지원이면 월드 배치 그대로 진행한다. 에디터와 포획 전투도 같은 계층을 쓰며 에디터는 앵커 없이 동작한다.
- `MonsterModelMotion`의 절차형 움직임은 보스 뷰의 **로컬** 위치·회전을 흔든다. 부모(Battle root)가 앵커 보정으로 움직여도 모델 움직임과 충돌하지 않는다.
- `BossModelView`: 공통 전투 모델의 크기·접지·피격 표면·조준·피격 색상. `MonsterModelMotion`이 자세와 움직임을 담당하며, 전투 프로필의 `movement.animation`으로 선택한다. `MolePrototype`은 기존 두더지 자세와 절차형 동작, `Procedural`은 두더지 자세를 적용하지 않는 절차형 동작, `PrefabAnimator`는 프리팹 Animator를 전투 틱에 맞춰 진행한다. Animator는 자동 갱신을 끄고 명시적으로 갱신하여 포획 전투·추적 중단·전투 정지 때도 멈춘다. 모델의 다른 스크립트는 일괄 비활성화하지 않는다.
- `BattleHud` / `BattleDesktopInput` / `SpellEffects`: 전투 화면·PC 입력·마법 광선과 소리.
- `BattleEnvironmentScope`: 전투 중 몰이 환경 정지 및 기존 스캐너·보드·카메라 상태 복구.

기존 `PhoneVoiceInput.FreezeGame`은 개발 도구 호환용이며, setter는 Manual 사유만 변경한다. 새 기능은 자기 PauseReason을 사용해야 한다. `HuntSession`에는 부품 조립과 한 프레임의 순서 결정이 남아 있다. 이를 한 클래스에 둔 이유는 [설계 개요](../../../Docs/Architecture.md)에 적었다.

## 바이옴·도망 규칙 편집

기록 화면을 열면 PC 게임 단축키·카메라 이동·월드 클릭을 차단한다. 기록 탭은 현재 `HoleRule`의 굴 개수와 저장된 기록의 양수 굴 개수를 합쳐 정렬하며, 선택 상태는 탭 순번이 아닌 실제 굴 개수로 보관한다. 설정에서 빠진 개수도 과거 기록이 있으면 유지하고, 선택한 개수가 사라지면 최근 기록으로 돌아간다. 탭이 많으면 가로 스크롤로 표시한다.

오브젝트 터치 영역은 `InteractiveObjectAsset.automaticTouchBounds`가 켜져 있으면 초기 모델 경계를 오브젝트 로컬 좌표로 계산하고 `touchPadding`만큼 확장한다. 끄면 `touchCenter`·`touchSize`로 박스를 직접 지정한다. 모델의 기존 콜라이더는 비활성화하고 이 박스만 터치 판정에 사용한다. 연출 중에도 초기 터치 영역을 유지하며, 효과 반경 `radius`와는 별개다.

몬스터 전투 프로필은 머리·몸통·손·발 모두를 요구하지 않는다. 실제 피격 표면이 참조하는 부위의 피해 규칙만 필수이며, `splitHead` 표면은 머리 규칙도 필요하다. 부위 종류는 기존 `BossPart`를 유지한다. 손과 발이 몸통과 한 메시인 모델은 표면의 `boneParts`에 뼈 이름과 부위를 적는다. 맞은 삼각형이 그 뼈나 그 아래 뼈에 가장 많이 붙어 있으면 그 부위가 되고, 나머지는 표면의 부위와 `splitHead`를 따른다. 삼각형의 뼈 가중치를 기기에서도 읽으므로 이런 모델은 임포트 설정의 Read/Write를 켜야 하며, 꺼져 있으면 프로필 검사가 시작할 때 알린다.

센서·장애물·설치 미리보기 윤곽선은 공통 표시 코드의 게임판 기준 3.5cm 높이를 사용한다. 센서에는 사용하지 않는 별도 높이 인자를 전달하지 않는다.

바이옴 종류는 바닥 밝기와 무관하게, 배치 가능한 후보 중 사용 횟수와 가중치에 따라 추첨한다.

- `biomeMinimumWidthCells`: 패치에 포함돼야 하는 정사각형 지지 영역의 한 변 길이. 기본 3이며 짝수도 지원한다. 큰 값에서는 작은 패치가 사라질 수 있다.
- 같은 설정의 `biomeStretchMinimum/Maximum`, `biomeNoiseWorldSize/Strength`, `biomeRouteAttraction`, `biomeSameTypeDistance`, `biomeAttemptsPerPatch`: 길쭉함·굴곡·경로 선호도·동일 바이옴 인접 제한·시도 횟수. 기존 상수를 기본값으로 유지한다.
- 몬스터의 `MonsterHuntProfile.settings.underfootDistance`, `playerPassMargin`: 가까운 플레이어의 시선 방향으로 도망칠 거리 기준(.4m)과 플레이어 쪽으로 다가가는 경로 판정의 여유(.05m). 전투 프로필이 아닌 몰이 프로필에서 편집한다.

오브젝트 연출 데이터: `presentation.touchVolume`, `effectVolume`, `unavailableVolume`에서 소리별 볼륨을 지정한다(기본 0.6 / 0.6 / 0.25). 접지 그림자는 모델의 루트 좌표계 XZ 렌더러 범위를 사용하며 터치 패딩·수동 터치 영역과 독립적이다. `automaticShadowBounds=false`이면 `shadowSize`·`shadowCenter`를 사용하고, `shadowScale`로 크기를 보정한다. 이 범위는 메시의 실제 바닥 접촉면이 아니라 위에서 본 모델 외곽 범위다.

전투 한 판의 규칙 `BossBattleRules`는 만들 때만 값을 정하고 그 뒤로는 읽기만 한다(속성 상성도 만들 때 함께 넘긴다). 전투 시간 하한은 `BossBattleRules`의 공통 상수로 관리한다. 공격/결과 0.05초, 예고 0.1초 미만 또는 NaN/Infinity는 프로필을 전투 규칙으로 변환할 때 거부한다.

결과 화면은 `ResultPanelLayout`으로 안전 영역 안에 카드를 제한하며, 점수·퀘스트 목록만 스크롤한다. 하단 다시 도전/내 기록/처음으로 버튼은 목록과 독립적으로 고정된다. 목록은 휠·스크롤바·손가락 드래그를 지원하고 새 라운드 결과에서 스크롤을 초기화한다.
전투 시작 시 `AttackSpellDatabase.BuildCatalog(playerBattle.maximumCombo)`로 기술 길이와 입력 한도를 함께 검증한다. 한도보다 긴 기술은 기술명·길이·한도가 포함된 오류로 거부하며 전투 상태를 변경하지 않는다. 더 긴 기술을 사용하려면 기술 데이터와 입력 한도를 함께 확장한다.

설치 윤곽선 캐시는 측정 여부를 별도로 보관한다. 도구를 닫으면 윤곽선과 캐시를 함께 초기화하여 같은 위치·깊이 프레임으로 다시 열어도 측정한다. 측정 결과가 null인 경우도 유효한 측정으로 취급하며 새 깊이 프레임/위치 변화 전까지 반복 계산하지 않는다.

음성 입력 컴포넌트 비활성화는 `StopSensors()`로 상위 실행 상태·인식기·대기 입력을 함께 정지한다. 다시 활성화한 뒤 새 수요가 있으면 시작하며, 비활성화/앱 일시정지 중 직접 시작 요청과 권한 콜백으로 인식기를 재시작하지 않는다.

아이템 시간: 멈추기·위치 공개의 남은 시간은 몰이 대상이 굴 안에서 움직일 수 있는 시간(`HuntSimulation.Advance`)에서만 줄어든다. 굴 밖에 나와 있는 구간과 일시정지·도구 사용 중에는 멈추며, 설명 문구도 "굴 안에 있는 동안 N초"로 표시한다.

손 인식 결과 수명: 마스크 표시 수명(`handMaskMaximumAge`)과 손동작 입력 유효성은 별개다. 늦게 도착한 결과는 오래된 마스크를 그리지 않지만 촬영 시각이 찍힌 포즈 샘플로 `HandGestureInput`에 전달되어 유지 시간이 누적된다. 느린 기기에서는 손 가림이 빠질 뿐 마법 입력은 유지된다. 샘플 간격 초과 처리는 `HandRecognitionSettings.maximumSampleGap`이 담당한다.

손 인식 실패 처리: 워커 예외나 3초 무응답은 1회 실패로 세고, 멈춘 워커는 버린 뒤 새 워커로 교체한다(멈춘 작업은 취소할 수 없어 돌아올 때 스스로 정리한다). 2초 쿨다운 후 재시도하며 성공하면 실패 수를 0으로 되돌린다. 연속 3회 실패에서만 세션 동안 손 인식을 중단하고 상태에 표시한다. 이와 별도로 해제되지 않은 폐기 워커 수를 세어(실행 중이던 작업은 작업 스레드에서 Dispose가 성공한 뒤에만 감소, 완료된 작업의 Dispose가 실패해도 1로 셈) 2개에 도달하면 새 워커를 만들지 않고 마스크·입력을 해제한 뒤 중단한다. 성공 시 초기화되는 연속 실패 수만으로는 멈춘 워커 누적을 막지 못하기 때문이다.

손 가림 표시와 게임 입력: `handForeground`는 전경 마스크 표시/생성만 제어한다. Android 카메라의 손동작 인식은 이 옵션과 독립적으로 계속되며, 꺼짐 직전에 완료된 마스크도 표시하지 않는다. 다시 켜면 새 영상 결과부터 가림을 복원한다.

바이옴 장식: 바이옴 에셋의 `decorationsPerSquareMetre`(기본 4), `maximumDecorations`(기본 12)로 밀도와 개수를 지정한다. 공통 `biomeDecorations.maximumTotal`(40), `minimumSpacing`(0.3m), `footprintGap`(0.12m)은 실제 장식 배치에 적용한다. 밀도/개수 0은 장식을 생성하지 않는다. `biomeFeatherWidth`는 경계 페이드 폭이며 기존 `biomeEdgeWidth` 저장값을 승계한다. 사용하지 않는 `edgeColor`와 `placementAttempts`는 제거했고, 배치 시도 설정은 `holeSampleAttempts`를 사용한다.

몰이 모델 방향: `BoardView`는 별도의 `Hunt target facing` 부모를 만들고, 모델 자식에 `modelEuler` 보정을 적용한다. `BurrowCharacterMotion`은 부모의 바라보기 회전을 누적하며 모델 보정값을 덮어쓰지 않는다. 새 굴 배치에서 부모 방향을 한 번 초기화한다. 부모를 지정하지 않는 초상화 등 기존 사용처는 원래 동작을 유지한다.

몰이 접지 그림자: `MonsterHuntProfile.settings.contactShadowDiameter`는 실제 그림자 지름(m)이다. 기존 `moleVisualDiameter=0.14`는 종전 배율을 반영한 0.168m로 이관했다. 모델 크기는 기존 `modelReferenceDiameter`와 `modelScaleMultiplier`로 조절한다. 유인 소리 볼륨은 `GameSettings.lureCueVolume`(기본 0.5)을 사용한다.

덫 모델 보정: BoardView의 `trapPresentation.referenceBurrowDiameter`(기본 0.75m), `localOffset`(0.12, 0, 0.12), `eulerOffset`(0, 135, 0)을 사용한다. 실제 굴 크기에 비례하여 스케일을 적용하며, 카메라를 향한 방향에 회전 보정값을 더한다.

몬스터별 초상화: MonsterDefinition의 `portrait.customFraming`을 켜고 `anchorPath`에 초상화 프리팹 기준 얼굴/머리 본 경로를 지정한다(빈 값은 루트). `localOffset`은 그 본의 로컬 중심 보정, `cameraEuler`는 카메라 각도, `halfHeight`는 화면 세로 범위의 절반(m), `distance`는 카메라 거리(m)다. 직교 카메라이므로 확대는 distance가 아니라 halfHeight로 조절한다. 얼굴 구도에서는 UI 추가 확대를 하지 않는다. 기존 몬스터는 customFraming=false로 종전 자동 구도를 유지한다. 초상화 모델의 원래 스케일을 보존하며 설정은 초기화 시 복사한다.

전투 프로필 검증: movement 누락·잘못된 animation·절차형 움직임의 비정상 벡터·존재하지 않는 팔 경로를 전투 진입 전에 거부한다. 빈 팔 경로는 허용하며 PrefabAnimator 모드에서는 절차형 팔 설정을 검사하지 않는다. 공격 각도와 모든 가중치는 유한한 값이어야 하며 오류에 패턴명과 필드명을 표시한다. 방향 가중치 합계와 비교에는 double을 사용해 큰 유한값의 float 합산 오버플로를 방지한다.

전투 명중 결과는 `BossBattle.LastHitPart`로 피해량과 별도로 보관한다. HUD는 Miss 부위에만 MISS를 표시하며, 배율 0 또는 반올림으로 피해가 0인 명중은 0 피해로 표시한다. 피해와 무관하게 부위의 공격 차단 규칙을 유지한다. 전투 프로필은 일반/스킨 Renderer의 실제 sharedMesh와 삼각형 존재 여부를 검사하고, 누락·빈 메시를 몬스터 이름 및 표면 경로가 포함된 오류로 진입 전에 차단한다.

`FieldPerformance`는 진단 전용이다. 자동 품질 하향과 함께 파이프라인 자산 복제·프레임률 재설정도 제거했으므로 모바일 프레임률은 `GameSettings.mobileFrameRate`만이 결정한다(이전에는 이 컴포넌트가 30으로 덮어썼다). `FieldQualityState`는 런타임에서 쓰지 않으며 규칙 검증용으로만 남아 있다. 손동작 표기는 `AttackSpellCatalog.SignName` 한 곳에서 가위·주먹·보로 통일한다.

`FloorGrid.PlayableCellCount`/`PlayableArea`(이전 `ObservedCount`/`ObservedArea`)는 실측 셀에 1~2칸 틈 메우기 셀을 더한 게임판 크기이며 굴 개수·최소 면적·오브젝트 수 계산에 쓴다. 실측 개수는 `FloorGridBuilder.ObservedCount`와 `ArFloorScanner.ObservedCount/CollectedArea`다. 계산 결과는 바꾸지 않았고 이름만 의미에 맞췄다.

## 공용 도우미 (이전 `Shared` 폴더)

2026-11-26에 `Shared` 폴더를 이곳으로 합쳤습니다.

- `Scripts/App/GameIdentity.cs`: 게임별 이름·저장 폴더·설정 키·Android 패키지를 담는 에셋 정의입니다. 두 게임이 각자 에셋을 가지며, 에셋이 없는 임시 씬은 `ArHunt`라는 이름을 씁니다. `Scripts/App/FrontEnd/`에는 게임이 구현하는 프런트엔드 인터페이스가 파일 하나씩 있고, 그중 `IVerifiableFrontEnd`는 검증이 프런트엔드에서 켜고 끄는 것(검증 모드, 가이드)을 정합니다.
- `Scripts/Output/EngineResources.cs`: 엔진이 이름으로 찾는 글꼴과 셰이더의 이름을 한곳에 모은 상수입니다.
- `Scripts/App/HuntPlatform.cs`: 기기별 차이를 묻는 곳입니다. 카메라 영상을 읽는지(`ReadsCameraImage`)도 여기에 묻습니다.
- `Scripts/Output/UI/ScaledGui.cs`: 해상도에 맞게 크기를 조절하는 UI 도우미입니다. `Resources/Fonts`의 Noto Sans CJK KR 글꼴을 함께 배포하며, 글꼴의 SIL Open Font License는 같은 폴더의 LICENSE.txt에 보관합니다.
- `Editor/Build/AndroidPermissions.cs`: Android 빌드 시 매니페스트에 진동(`VIBRATE`)과 마이크(`RECORD_AUDIO`) 권한을 추가합니다. 음성 인식은 Unity Microphone API를 쓰지 않아 Unity가 마이크 권한을 자동으로 넣지 않습니다.

공간 기준은 Unity 1유닛 = 1m입니다.

### HRTF 의존성

Valve 공식 [Steam Audio 4.8.1](https://github.com/ValveSoftware/steam-audio/releases/tag/v4.8.1)의 Unity 통합 패키지를 `Assets/Plugins/SteamAudio`에 가져왔습니다. 라이선스 고지는 배포 패키지에 포함된 파일을 유지합니다. Project Settings > Audio > Spatializer Plugin은 `Steam Audio Spatializer`입니다.
