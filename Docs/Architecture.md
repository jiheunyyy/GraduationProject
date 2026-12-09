# 설계 개요

이 저장소의 코드가 어떻게 나뉘어 있고 왜 그렇게 나눴는지를 설명합니다. 폴더와 클래스 이름은 2026-12-04 기준입니다.

## 한눈에 보기

기본 제품은 시그널 헌터입니다. 논문용 두더지 몰이는 같은 엔진을 쓰며, 바이옴 4개와 기본 몬스터 데이터는 시그널 헌터의 원본을 참조합니다. 시그널 씬과 Android 빌드는 두더지 몰이 폴더에서 읽는 자산이 없습니다.

```text
Games/SignalHunter ──┐
  메뉴, 성장, 도감,     │ 참조
  제작, 진행도 저장      ▼
                    Engine (어셈블리 ArHunt.Engine)
Games/MoleHunt ────▶   App      플레이 세션과 그 부품
  씬과 데이터만           Input    AR, 깊이, 손동작, 음성, 터치
                        Output   화면, 3D 표시, 소리, 진동, 기록
                        Combat   몬스터·마법 데이터와 전투 진행
                           │ 참조
                           ▼
                        Core (어셈블리 ArHunt.Core)
                          바닥 분류, 필드 배치, 몰이, 전투,
                          퀘스트, 진행도의 규칙
```

화살표는 "아는 방향"입니다. 게임은 엔진을 알고, 엔진은 Core를 압니다. 반대 방향은 없습니다.

- **Core는 엔진의 나머지를 참조할 수 없습니다.** 별도 어셈블리(`ArHunt.Core`)로 컴파일하기 때문에, 규칙 코드가 화면이나 AR 코드를 부르면 컴파일이 되지 않습니다.
- **엔진은 게임을 참조할 수 없습니다.** 엔진의 나머지(`ArHunt.Engine`)와 시그널 헌터(`SignalHunter`)도 어셈블리가 따로여서, 엔진 코드가 게임의 클래스를 부르면 컴파일이 되지 않습니다. 게임이 인터페이스와 연결점을 통해 자기를 끼워 넣습니다(아래 "게임과 엔진의 경계").
- **에디터 코드도 같은 방향입니다.** 엔진의 에디터 코드(`ArHunt.Engine.Editor`)를 각 게임의 에디터 코드(`SignalHunter.Editor`, `MoleHunt.Editor`)가 참조하고, 반대는 없습니다.

| 어셈블리 | 폴더 | 참조하는 것 |
|---|---|---|
| `ArHunt.Core` | `Engine/Scripts/Core` | 없음 |
| `ArHunt.Engine` | `Engine/Scripts`의 나머지, `Engine/ARRig/Scripts` | Core |
| `SignalHunter` | `Games/SignalHunter/App` | Core, Engine |
| `ArHunt.Engine.Editor` | `Engine/Editor` | Core, Engine |
| `SignalHunter.Editor`, `MoleHunt.Editor` | 각 게임의 `Editor` | Core, Engine, 엔진 에디터(시그널 헌터는 자기 게임 코드도) |

| 위치 | 파일 수 | 줄 수 | 내용 |
|---|---|---|---|
| `Engine/Scripts/Core` | 75 | 약 13,000 | 규칙 |
| `Engine/Scripts/App` | 37 | 약 4,700 | 플레이 세션 |
| `Engine/Scripts/Input` | 19 | 약 5,000 | 입력 |
| `Engine/Scripts/Output` | 65 | 약 13,900 | 출력 |
| `Engine/Scripts/Combat` | 16 | 약 1,900 | 전투 데이터와 진행 |
| `Games/SignalHunter/App` | 42 | 약 9,200 | 시그널 헌터 |

줄 수는 서식을 정리한 뒤의 값입니다(한 줄에 한 문장, 줄 폭 120자).

## Core: 규칙

씬에 붙는 컴포넌트(MonoBehaviour)가 하나도 없는 순수한 클래스들입니다. 좌표와 색 같은 Unity의 값 타입은 쓰고, 편집용 데이터 형식 네 가지(바이옴, 터치 오브젝트, 퀘스트 정의와 목록)만 ScriptableObject입니다.

Core의 정의에는 규칙이 읽는 값만 있습니다. 바이옴은 이름·배치 가중치·속도 배율, 터치 오브젝트는 효과·반경·횟수·놓일 수 있는 바닥·차지하는 자리입니다. 모델, 소리, 텍스처처럼 보여 주는 데만 쓰는 값은 엔진의 하위 클래스 `BiomeAsset`, `InteractiveObjectAsset`에 있고, 게임의 에셋은 이 타입으로 저장됩니다. 규칙은 상위 타입만 받으므로 무엇으로 그려지는지 모릅니다. 오브젝트가 차지하는 자리처럼 모델 크기가 필요한 계산은 식을 Core의 정의에 두고, 모델을 재는 일만 엔진 쪽이 재정의합니다(`PrefabFootprint`). 주문도 같습니다. 전투 규칙의 `AttackSpell`에는 손동작과 피해량만 있고, 연출(`SpellPresentation`)은 엔진의 `PresentedSpell`이 덧붙입니다. Core의 어떤 타입도 씬 오브젝트나 에셋 타입(`GameObject`, `AudioClip`, `Texture2D`, `Material` 등)을 필드·매개변수·지역 변수로 쓰지 않으며, 검증 `VerifyCoreLayering`이 이를 확인합니다.

| 폴더 | 맡은 일 | 대표 클래스 |
|---|---|---|
| `Field` | 스캔한 바닥을 격자로 만들고, 색으로 바닥 종류를 나누고, 바이옴을 배치 | `FloorGrid`, `FloorColorAnalysis`, `RuleBasedBiomeLayoutProvider` |
| `Hunt` | 굴 위치 찾기, 땅속 몬스터의 움직임과 길 찾기, 한 라운드의 진행, 설치물과 오브젝트 | `HoleCandidateSearch`, `HuntSimulation`, `HuntNavigation`, `HuntRound` |
| `Combat` | 턴과 콤보, 손동작 판정, 속성 상성 | `BossBattle`, `HandGestureInput`, `HandPoseClassifier` |
| `Input` | 입력 요청의 대기열, 일시정지 사유, 음성 단어 판정 | `HuntInputQueue`, `GamePauseState`, `KeywordSpotter` |
| `Progress` | 경험치와 레벨, 충전 횟수, 드랍, 제작, 장비 | `PlayerProgress`, `ActionCharges`, `LootTable` |
| `Quests`, `Inventory`, `Records` | 퀘스트 선정과 판정, 몰이 가방, 기록 한 건의 형식 | `QuestSet`, `HuntInventory`, `RoundRecord` |

땅속 몬스터의 움직임(`HuntSimulation`)은 상태 기계 하나라서 클래스는 하나로 두고, 파일을 나눴습니다: 상태와 시간 진행, 놀람과 유인(`HuntSimulation.Stimuli.cs`), 장애물(`HuntSimulation.Obstacles.cs`). 어느 굴로 갈 수 있는지 고르는 일(`HuntRouteChoice`)과 장애물을 그 자리에 놓을 수 있는지 판정하는 일(`ObstaclePlacement`)은 상태를 바꾸지 않는 질의여서 별도 클래스로 뺐습니다.

판정에 쓰는 수치는 쓰는 자리에 숫자로 두지 않고, 클래스 위쪽에 이름과 단위를 붙인 상수로 모았습니다. 바닥 색 분류(`FloorColorAnalysis`, `FloorMaterials`), 조명 보정(`FieldLightingState`), 바닥 높이 추정(`FloorHeightEstimator`), 굴 후보 채점(`HoleCandidateSearch`)이 그렇습니다. 각 값이 무엇을 뜻하는지는 상수 옆 주석에 적었습니다.

규칙을 이렇게 떼어 둔 덕분에 카메라도 씬도 없이 편집 모드에서 검증할 수 있습니다. 몰이 한 판을 시간만 흘려 돌려 보거나, 저장 파일을 일부러 깨뜨려 복구를 확인하는 검사가 그렇게 돕니다.

## 엔진의 나머지: 입력, 출력, 세션

- **Input**은 기기에서 오는 것을 Core가 이해하는 형태로 바꿉니다. `ArFloorScanner`는 카메라 영상과 깊이를 바닥 관측으로, `ArHandForeground`는 MediaPipe의 손 인식 결과를 가위·바위·보 표본으로, `PhoneVoiceInput`은 Android 음성 인식 결과를 "주문이 들렸다"는 입력으로 바꿉니다. PC에서는 `DesktopInputAdapter`와 `DesktopFloorProvider`가 같은 자리를 채워서, 에디터에서 카메라 없이 같은 규칙을 돌립니다. PC와 폰의 어댑터는 `IInputAdapter`를 함께 구현하므로, 세션은 플레이어의 자세·카메라·추적 여부·버튼 입력을 어느 기기인지 묻지 않고 읽습니다. 기기에 따라 있거나 없는 것은 `HuntPlatform`이 답합니다. `DesktopPlatform`과 `PhonePlatform`이 각자의 장비를 켜고, 화면을 맞추고, 입력을 읽습니다. 나머지 코드는 PC인지 묻지 않고 필요한 능력이 있는지를 묻습니다(`ScansFloor`, `HasArCamera`, `HearsVoice`, `HasPointer`, `Handheld`).
- **Output**은 규칙의 상태를 사람에게 보여 줍니다. `BoardView`가 굴과 몬스터를, `HuntHud`와 `FlowHud`가 화면을, `AudioOutput`과 `HapticOutput`이 소리와 진동을 냅니다. 출력은 상태를 읽기만 하고 규칙을 바꾸지 않습니다. 화면을 그리는 공용 도우미 `CozyGui`는 정적 클래스이고, 바뀌는 값(스킨, 글꼴, 배율, 터치를 막는 영역, 이번 프레임에 그릴 초상화 목록)은 `CozyGui.State` 객체 하나에 모여 있습니다. 어두운 바탕이나 입력 잠금 같은 그리기 모드는 `using (CozyGui.InertScope(true))`처럼 범위로 켜고, 범위를 나가면 이전 값으로 돌아갑니다. 몬스터 초상화(`MonsterPortrait`)는 전역 인스턴스 없이 `HuntSession.Portrait`가 들고 있고, 화면이 그 참조를 넘겨 그립니다. 팔레트에 없는 색은 `CozyGui.Shades`나 그 색을 쓰는 화면의 이름 붙은 상수에 있습니다.
- **Combat**에는 몬스터·마법의 데이터 형식과, 일반 몬스터와 보스가 함께 쓰는 전투 진행(`BossBattleController`)이 있습니다.

### 플레이 세션 `HuntSession`

`HuntSession`은 위의 부품을 조립하고 한 프레임 안에서 무엇을 어떤 순서로 할지 정하는 클래스입니다. 씬에 하나 있습니다.

실제 일은 대부분 다른 클래스에 넘겼습니다.

| 클래스 | 넘겨받은 일 |
|---|---|
| `FieldLifecycle` | 관측한 바닥, 준비 중인 배치, 현재 라운드의 소유 |
| `FieldPreparer` | 굴·바이옴·오브젝트 배치를 여러 프레임에 나눠 계산 |
| `PreparationFlow` | 스캔 확정, 보여 준 필드 승인, 준비 단계의 앞뒤 이동 |
| `FieldLayers` | 필드 위의 바이옴과 오브젝트, 각 레이어의 켜짐 여부 |
| `FieldObjectRuntime` | 오브젝트의 사용 횟수, 재사용 대기, 터치 환불 |
| `ToolController` | 설치, 철거, 가방의 한 가지 도구 상태 |
| `HuntTargetSelection` | 스캔마다 사냥 대상을 선택하고 재시도 시 유지하며 보드 모델과 초상화를 함께 갱신 |
| `FieldPreparationTiming` | 같은 프레임의 필드 준비 비용을 합산하고 탐색 예산을 한 번만 배정 |
| `CapturedEncounter` | 사냥을 시작할 때 대상의 상태를 복사하고, 포획한 라운드당 한 번 전투를 시작 |
| `RoundSettlement` | 라운드가 끝났을 때의 점수, 기록, 경험치 통지 |
| `FieldQuestCapabilities` | 준비한 필드에서 낼 수 있는 퀘스트 조건의 판정 |

플레이어가 보는 화면도 세션 전체를 받지 않습니다. 퀘스트 패널, 기록 화면, 결과 화면, 설정 팝업, 도구 패널은 각각 `IQuestSession`, `IRecordsSession`, `IResultSession`, `ISettingsSession`, `IToolSession`을 받습니다. 인터페이스마다 그 화면이 읽는 값과 누를 수 있는 동작만 적혀 있어서, 화면이 세션의 무엇에 기대는지가 인터페이스 선언에 드러납니다. 예를 들어 결과 화면이 세션에 시킬 수 있는 일은 다시 하기, 기록 열기, 첫 화면으로 가기 세 가지입니다. `HuntSession`이 다섯 인터페이스를 구현하고, 세션에 같은 이름으로 없던 멤버는 `HuntSessionScreens.cs`에 명시적으로 구현해 두었습니다. 씬에서 연결하는 보드 뷰와 HUD는 직렬화된 비공개 필드이고, 바깥에서는 읽기 전용 속성 `BoardView`, `Hud`로 읽습니다. 값을 넣는 것은 씬을 만드는 에디터 코드(`HuntSceneSetup`)뿐입니다.

이 부품들은 세션을 붙들고 있지 않습니다. 필요한 순간에 "지금의 격자, 라운드, 플레이어 위치" 같은 값 묶음(`ToolContext`, `FieldObjectContext`, `FieldLayerContext`)을 받아 일하고, 자기 상태는 자기가 갖습니다. 기기의 장비와 화면을 직접 다루는 `HuntPlatform`만 세션을 참조합니다.

`HuntSession`에 남은 것은 조립(`Awake`)과 순서(`Update`)입니다. 이 둘은 문장의 순서 자체가 동작입니다. 예를 들어 깊이 입력은 도구보다 먼저 만들어져야 하고, 한 프레임 안에서는 입력 확인 → 라운드 진행 → 소리 → 화면의 순서가 지켜져야 합니다. 그래서 여러 컴포넌트로 흩지 않고 한 클래스에 두되, 이름 붙은 단계로 나누고 파일을 일곱 개로 갈라 읽기 쉽게 했습니다. 파일 구성은 [엔진 README](../Assets/_Project/Engine/README.md)에 있습니다.

## 게임과 엔진의 경계

엔진은 게임이 끼어들 수 있는 자리를 두 가지 방식으로 열어 둡니다.

**1. 화면을 대신 그리는 인터페이스 네 개**

| 인터페이스 | 게임이 그리는 것 |
|---|---|
| `IGameFrontEnd` | 첫 화면(메뉴) |
| `IBattleFrontEnd` | 전투 화면 |
| `IHuntResultFrontEnd` | 몰이 결과 화면 |
| `ISettingsFrontEnd` | 설정 팝업 |

구현하지 않은 화면은 엔진의 기본 화면이 그려집니다. 시그널 헌터의 `SignalHunterApp`은 넷을 모두 구현합니다. 검증이 켜고 끄는 것(저장을 쓰지 않는 검증 모드, 가이드)은 다섯 번째 인터페이스 `IVerifiableFrontEnd`로 받습니다. 엔진의 검증 기반은 게임의 클래스 이름 대신 이 인터페이스를 봅니다. 공유 HUD의 재도전 문구, 결과 보상 문구, 디버그 버튼 표시 여부는 별도의 `IGameHudPresentation`을 통해 읽습니다. 휴대폰 결과 화면과 PC의 보상 텍스트는 `RewardPresentation`에서 같은 행을 구성합니다. 두더지 몰이는 하나도 구현하지 않으며, 엔진의 기본 화면이 곧 그 게임의 화면입니다.

**2. 정책을 묻는 연결점**

게임이 내리는 결정은 `IGameRules` 인터페이스 하나에 모여 있습니다. 엔진은 결정이 필요한 순간에 `HuntSession.Rules`에 묻습니다.

- 어떤 몬스터가 나올지: `SelectMonster`
- 지금 탐험이나 보스 재도전을 시작해도 되는지: `CanStartHunt`, `CanRetryBoss`
- 전투에 적용할 장비 능력치, 드랍, 속성: `PlayerRules`, `BattleDrops`, `BattleElementRules`
- 어떤 마법을 쓸 수 있는지: `SpellAvailable`

게임이 없는 씬은 엔진의 기본 규칙(`GameRules`)으로 돌아갑니다. 모든 것을 허용하고 아무것도 더하지 않는 답이며, 두더지 몰이가 이 기본 규칙을 씁니다. 그래서 `Rules`는 비어 있는 일이 없고, 엔진은 게임이 있는지 확인하지 않습니다.

일이 일어났음을 알리는 쪽은 `HuntSession`의 이벤트입니다: `HuntStarted`, `HuntItemUsed`, `HuntAbandoned`, `BossRestarted`. 라운드의 경험치는 정산 결과를 가진 `HuntSession.Settlement`의 `ExperienceRewardReady`가 알립니다.

시그널 헌터는 시작할 때 자기 규칙 객체 하나를 세션에 넘기고 이벤트를 구독합니다(`SignalHunterRules.cs`, `SignalHunterProgress.cs`의 `InitializeProgress`). 예를 들어 "AP가 남아 있을 때만 탐험 시작"은 엔진이 아니라 게임이 답합니다. 검증은 `GameRulesOverride`로 결정 하나만 고정하고 나머지는 실제 게임 규칙에 그대로 묻습니다.

게임마다 다른 값은 데이터에도 있습니다. 게임마다 하나씩 있는 `GameIdentity` 에셋(`SignalHunterIdentity`, `MoleHuntIdentity`)이 게임 이름, 저장 폴더, 설정 키, Android 패키지를 갖고, 각 게임의 `Settings/GameSettings.asset`이 밸런스 데이터의 출발점입니다.

설정 클래스 `GameSettings`는 에셋 하나에 저장되는 클래스 하나이고, 코드는 주제별 파일 아홉 개에 나눠 적었습니다(바닥과 굴 배치, 깊이로 읽는 물건과 손, PC 대역, 빛·소리·진동, 바이옴과 오브젝트, 라운드, 바닥 스캔, 몰이 대상, 그리고 게임의 데이터 연결과 시작 검사). 각 파일에는 그 주제의 값과, 그 값으로 만드는 규칙 객체가 함께 있습니다. 규칙(Core)은 `GameSettings`를 볼 수 없고, 자기 주제의 객체만 받습니다: 굴 개수와 배치 탐색(`HoleRule`, `SearchSettings`), 몰이와 라운드(`CreateHuntRules`, `CreateRoundRules`), 바이옴과 오브젝트 배치(`BiomeRules`, `ObjectRules`), 바닥색 판정(`ColorRule`, `AnalysisRule`, `VoteRule`). 에셋을 주제별로 나누지 않은 것은 Unity가 값을 필드 이름으로 저장하기 때문입니다. 필드를 다른 에셋으로 옮기면 두 게임에 저장된 값을 손으로 옮겨야 하고, 잘못 옮겨도 컴파일은 통과합니다. 파일만 나누면 필드의 이름과 클래스가 그대로여서 저장된 값이 바뀌지 않습니다.

## 한 번의 탐험이 지나가는 길

1. **스캔**: `ArFloorScanner`가 카메라와 깊이로 바닥을 관측해 `FloorGrid`를 채웁니다. 바닥 색으로 풀·모래·돌 같은 종류를 나눕니다.
2. **필드 준비**: `FieldPreparer`가 굴 위치를 찾고 바이옴과 오브젝트를 배치합니다. 한 프레임을 오래 붙잡지 않도록 여러 프레임에 나눠 계산합니다.
3. **확정**: 플레이어가 화면에서 본 배치만 `PreparationFlow`가 승인합니다. 게임은 이때 `IGameRules.SelectMonster`로 몬스터를 고릅니다.
4. **몰이**: `HuntRound`와 `HuntSimulation`이 시간에 따라 몬스터를 움직입니다. 음성 주문, 오브젝트 터치, 장애물과 센서가 `HuntInputQueue`를 거쳐 들어오고, 각 요청은 승인이나 거절을 요청한 쪽에 직접 돌려받습니다.
5. **포획과 전투**: 몬스터가 덫 굴로 나오면 `BossBattleController`가 전투를 엽니다. 손동작이 `HandGestureInput`에서 가위·바위·보로 확정되고, 그 조합이 마법이 됩니다.
6. **정산**: `RoundSettlement`가 점수와 기록을 확정하고 경험치 이벤트를 알립니다. 시그널 헌터는 그 이벤트를 받아 `ProgressStore`에 보상을 저장합니다.

## 시그널 헌터의 구조

`SignalHunterApp`은 현재 메뉴와 탐색 경로를 관리하고 Unity의 즉시 모드 GUI로 화면을 그립니다. `SignalHunterFade`는 화면이 어두워지는 시점, 가려진 동안 실행할 동작, 새 화면을 드러낼 시점을 함께 관리합니다. 포획 직후 전투 진입도 이 전환을 거칩니다.

`EncounterRewards`는 포획한 라운드의 경험치와 몬스터를 전투 결과가 올 때까지 보관합니다. 승리하면 보상을 지급하고 패배하면 보류분을 버립니다. 실제 저장과 중복 지급 방지는 `ProgressStore`가 맡습니다.

제작대 선택·레시피 필터·재료 스크롤은 `CraftingWorkbench`가 관리합니다. 공용 결과 화면의 라운드·공개 타이밍·드래그 상태와 렌더링은 `HuntResultScreen`이 맡습니다.

상태를 쓰지 않는 그리기 부품은 별도 클래스로 뺐습니다. `SignalSkin`(패널, 버튼, 색), `DetailWidgets`(상세 카드의 부품), `BattleWidgets`(전투·결과 화면의 부품)입니다.

### 저장

진행도는 `ProgressStore`가 JSON 파일 하나로 저장합니다.

- **검사하고 읽습니다.** 형식이나 범위가 틀린 파일은 기본값으로 덮지 않고, 사본으로 남긴 뒤 백업에서 복구합니다.
- **바꿔치기로 씁니다.** 임시 파일에 쓴 뒤 원본과 교체하고 직전 상태를 백업으로 남깁니다. 쓰다가 앱이 꺼져도 원본이나 백업 중 하나는 온전합니다.
- **같은 보상을 두 번 주지 않습니다.** 지급마다 `round:<라운드 ID>`, `battle:<전투 ID>` 같은 이름표가 붙고, 이미 처리한 이름표는 다시 적용하지 않습니다. 저장에 실패해 다시 시도하는 경우에도 중복되지 않습니다.
- **쓰지 못하는 동안에는 쓰는 행동을 잠급니다.** AP·BP 사용과 제작이 해당합니다.

## 검증

사람이 폰으로 확인하는 것과 별개로, 스크립트가 규칙과 흐름을 검사합니다. 검증은 Unity Test Framework의 테스트로 실행되고, 검증 코드는 두 곳에 있습니다.

| 위치 | 성격 |
|---|---|
| `Assets/_Project/Engine/Editor/Verification` (25개) | 프로젝트와 함께 컴파일되는 검증 기반과 규칙 검사. `VerificationScope`가 임시 저장소를 만들고 끝나면 상태를 되돌립니다 |
| `Assets/_Project/Tests` (검증 48개와 테스트 클래스 6개) | 에디터 전용 테스트 어셈블리 `ArHunt.Tests`. 검증 진입점 하나를 테스트 하나로 감쌉니다. 게임 빌드에 들어가지 않습니다 |

테스트는 에디터의 Test Runner 창에서 실행하거나, 명령줄에서 묶음으로 실행합니다(`Tools/Verification/RunVerification.ps1`). 묶음 하나가 테스트 클래스 하나입니다. Play가 필요한 묶음도 에디터 기능(검증 범위, 에셋 조회)을 쓰기 때문에 에디터 테스트이고, 스스로 씬을 열어 Play에 들어갔다가 끝나면 멈춥니다.

검증이 읽고 바꾸는 운영 코드의 멤버는 `internal`이고, 세 어셈블리가 테스트 어셈블리를 friend로 지정합니다(`InternalsVisibleTo`). 검증은 이 멤버를 이름 문자열이 아니라 코드로 직접 읽으므로, 멤버 이름이 바뀌면 컴파일에서 드러납니다. 예외는 아래 한계에 적었습니다.

| 묶음 | 진입점 수 | 실행 조건 | 검사하는 것 |
|---|---|---|---|
| `Core` | 7 | 편집 모드 | 엔진의 규칙과 데이터 연결, 규칙 계층에 표현 타입이 없는지 |
| `SignalCore` | 8 | 편집 모드 | 시그널 헌터의 진행도, 경제, 제작, 드랍과 장비, 속성, 아이템, 저장 복구 |
| `Runtime` | 7 | 시그널 헌터 씬 Play | 몰이 모델, 전투, 센서 출력, 앱 수명 주기, 필드 분리 |
| `SignalRuntime` | 10 | 시그널 헌터 씬 Play | 실제 탐험과 보스전을 거친 보상, 충전 횟수, 메뉴 화면, 보스의 부위 판정 |
| `StateCleanup` | 17 | 시그널 헌터 씬 Play | 설치 흐름, 보스전, 조명, 음성 수명 등과 검증이 남긴 상태의 복구 |
| `Tooling` | 1 | 시그널 헌터 씬 Play | 검증 도구 자체: 검증이 실패해도 상태를 되돌리고 실패를 그대로 알리는지 |

자동 검증이 보지 못하는 것은 실제 기기의 AR 추적, 손 인식, 음성 인식, 성능입니다. 이것들은 폰에서 직접 확인합니다.

코드 서식은 CSharpier로 맞춥니다. 규칙은 루트의 `.editorconfig`(들여쓰기 4칸, 줄 폭 120자)에 있습니다.

## 알고 있는 한계

숨기지 않고 적어 둡니다.

- **`HuntSession`은 여전히 큽니다.** 씬 조립과 프레임 진행 순서를 한 클래스가 관리합니다. AR 세션 켜기, 바닥 스캔, 기준점 배치처럼 한 플랫폼에만 있는 흐름은 `HuntPlatform`의 능력을 묻는 조건문으로 세션 안에 남아 있습니다.
- **세션 전체를 받는 화면이 남아 있습니다.** 화면을 고르고 조립하는 HUD(`HuntHud`, `PhoneHuntHud`, `DesktopHuntHud`, `FlowHud`)와 개발자 시험 패널·진단 보고(`DepthTestPanel`, `FloorScanPanel`, `HapticTestPanel`, `LightingDebugPanel`, `HuntDebugReport`, `VirtualMaterialTrial`)는 `HuntSession`을 그대로 받습니다. 앞쪽은 여러 화면에 세션을 나눠 주는 자리이고, 뒤쪽은 세션의 내부를 들여다보는 것이 목적인 화면입니다. 씬에서 연결하는 나머지 필드(`boardRoot`, `desktopRig`, `arRig`, `arSession`, `desktopInput`, `arInput`, `audioOutput`, `settings`)도 공개 필드 그대로입니다.
- **장치 쪽 부품은 설정 전체를 받습니다.** 규칙은 주제별 규칙 객체만 받지만, 소리·진동·손전등·조명과 깊이·손 인식·바닥 스캔 같은 엔진 쪽 부품은 `GameSettings`를 통째로 받아 자기 주제의 필드를 직접 읽습니다. 검증 코드가 설정 필드를 직접 바꿔 가며 확인하는 곳이 50여 군데라, 값을 복사한 객체로 바꾸지 않았습니다. 그리고 필드가 적힌 순서가 바뀌었으므로, 에디터에서 설정 에셋을 다음에 저장할 때 파일 안의 줄 순서가 새 순서로 한 번 바뀝니다(값은 같습니다).
- **메뉴 간 공유 상태가 남아 있습니다.** `SignalHunterApp`에서 현재 페이지, 선택한 탭, 알림 문구를 여러 화면이 함께 씁니다.
- **검증 한 곳은 아직 비공개 멤버를 이름으로 찾습니다.** `BehaviourVerification`이 구멍 반경이 비정상적으로 커진 상황을 만들려고 읽기 전용 필드 `HuntNavigation.holeRadius`를 덮어씁니다. 이름 조회를 없애려면 규칙 코드의 `readonly`를 떼야 해서 그대로 둡니다. Unity 패키지의 비공개 멤버를 부르는 3곳(`VerifyArOcclusion`, `VerifyFieldMainLight`)도 패키지 쪽 코드라 그대로입니다.
- **이름과 내용이 다른 ID가 있습니다.** 시그널 헌터의 몬스터 ID는 `grass_mole`처럼 두더지 시절의 것입니다. 저장 파일에 남는 값이라 바꾸지 않았고, 대응표를 시그널 헌터 README에 두었습니다.
- **`MoleHunt`라는 저장 폴더와 설정 키, `com.molehunt.voice`라는 Java 패키지**도 같은 이유로 그대로입니다. 저장 폴더와 설정 키는 엔진 코드가 아니라 두더지 몰이의 `MoleHuntIdentity` 에셋에 적혀 있습니다.
- **`HuntSimulation`과 `FlowHud`는 파일을 나눴지만 클래스는 여전히 하나씩입니다.** 경로 선택(`HuntRouteChoice`), 장애물 배치 판정(`ObstaclePlacement`), 기본 설정 팝업(`SettingsCard`)만 별도 클래스로 뺐습니다. 나머지는 같은 상태를 함께 읽고 쓰는 코드라 파일 단위로만 나눴습니다.
- **`CozyGui`의 상태는 여전히 전역 하나입니다.** 바뀌는 값을 `State` 객체로 모으고 그리기 모드를 범위로 바꿨지만, 그 객체는 정적 필드 하나입니다. Unity의 즉시 모드 GUI도 `GUI.color`, `GUI.matrix` 같은 전역 상태로 그리기 때문에 같은 방식을 따랐습니다.
- **화면 좌표는 대부분 그리는 자리에 숫자로 적혀 있습니다.** 즉시 모드 GUI라서 사각형마다 위치와 크기를 적습니다. 공통 여백과 버튼 높이는 `CozyGui`와 `SignalSkin`의 상수이고, 한 화면에서 되풀이되는 값은 그 화면의 상수나 지역 변수로 옮겼습니다. 한 번만 쓰는 좌표는 그대로여서, 숫자가 든 사각형이 약 630곳(플레이어가 보는 화면에 약 440곳) 있습니다.
- **개발자 시험 화면의 그리기 메서드는 길게 남아 있습니다.** 조명·깊이·진동 시험 패널(`LightingDebugPanel`, `DepthTestPanel`, `HapticTestPanel`)과 바닥 스캔 시험 패널(`FloorScanPanel`)은 값 하나에 조절 막대 하나를 차례로 그리는 코드라 100~230줄짜리 `Draw` 그대로입니다. 플레이어가 보는 화면 가운데 기록, 전투, 결과, 설정 팝업은 구역별 메서드로 나눴고, 도구 팝업(`ToolPanels.DrawInventoryPopup`), 결과 카드의 점수 행(`HuntResultScreen.DrawScoreRows`), 기록 상세(`RecordsPanel.DrawDetail`)는 120~140줄로 남아 있습니다.
- **코드에 한글 문자열이 남아 있습니다.** 플레이어가 보는 화면의 문구는 `UiText`와 `SignalText` 에셋에 있지만, 규칙 쪽의 추적 줄과 입력 취소 사유(약 150개), 엔진의 개발자 시험 패널, 진단 보고, PC용 HUD의 문구(약 450개)는 코드에 적혀 있습니다. 개발 중에 읽는 글이라 옮기지 않았습니다.

## 더 읽을 것

- [엔진 README](../Assets/_Project/Engine/README.md): 폴더별 역할과 클래스별 책임의 자세한 목록
- [시그널 헌터 README](../Assets/_Project/Games/SignalHunter/README.md): 코드 파일, 데이터, 저장, 빌드
- [개발용 도구](../Tools/README.md): 검증 실행 방법
- [코드 정리 기록](Archive/2026-11-27-code-cleanup.md): 지금 구조가 되기까지 바꾼 것과 옛 이름 대응표
