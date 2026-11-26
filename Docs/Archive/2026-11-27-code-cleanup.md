# 코드 정리 기록 (2026-11-27)

기능은 바꾸지 않고, 처음 보는 사람이 읽을 수 있게 폴더·이름·서식·클래스 구조를 정리한 기록입니다. 이 정리보다 앞선 문서와 커밋에는 옛 이름이 그대로 나오므로, 그런 기록을 읽을 때 아래의 대응표를 함께 보면 됩니다.

정리 직전의 상태는 태그 `pre-cleanup`(커밋 `8400d45`)에 남아 있습니다.

## 왜 했나

두더지 몰이를 먼저 만들고 그 위에 시그널 헌터를 얹다 보니 아래와 같은 상태였습니다.

- 두 게임이 함께 쓰는 코드가 `Prototype`이라는 폴더와 `MoleHunt.Prototype`이라는 네임스페이스에 있어서, 이름만 보면 버려도 되는 시험 코드나 두더지 전용 코드로 읽혔습니다.
- 두더지와 상관없이 쓰는 클래스에 `Mole`이 붙어 있었습니다(`MolePortrait`, `MoleState` 등).
- 클래스 셋(`PrototypeBootstrap`, `PrototypeHud`, `SignalHunterApp`)이 지나치게 컸고, 수백 줄짜리 메서드가 있었습니다.
- 시그널 헌터의 데이터 에셋 백여 개가 종류 구분 없이 `Settings/Content` 한 폴더에 있었고, 나머지는 `Settings/Data/Settings/…`라는 겹친 경로 아래에 있었습니다.
- 서식이 파일마다 달랐고, 한 줄에 여러 문장을 이어 쓴 곳이 많았습니다.

## 단계별로 한 일

| 단계 | 한 일 | 커밋 |
|---|---|---|
| 0 | 작업 중이던 변경을 먼저 커밋해 되돌아올 지점을 만듦 | `8400d45` |
| 1 | 아무 데서도 쓰지 않는 에셋 삭제: 색만 바꾼 두더지 프리팹 4개, 효과음 2개 | `e6afa5f` |
| 2 | 시그널 헌터의 `Settings`를 주제별 폴더로 나눔. 1단계에서 놓친 재질 28개 삭제. 시험용 에셋은 `Editor/TestData`로 | `1522607` |
| 3 | `Prototype` 폴더를 `Engine`으로, 두더지 전용 씬·설정을 `Games/MoleHunt`로, `Shared`는 `Engine`에 합침 | `6bb189e` |
| 4a | 네임스페이스와 어셈블리 이름 | `33c6ee5` |
| 4b | 클래스 이름에서 `Prototype` 제거 | `5b388a7` |
| 4c | 두 게임이 함께 쓰는 클래스 이름에서 `Mole` 제거 | `5b1ba74` |
| 4d | 씬·프리팹·에셋 파일 이름, Unity 메뉴, 셰이더 이름 | `673958c` |
| 4e | `AgentScripts` 폴더를 `Tools`로 | `244c883` |
| 4 뒤 | 두더지 몰이의 APK 이름을 `MoleHunt.apk`로 | `688a3bf` |
| 5 | CSharpier로 프로젝트의 C# 서식 통일(270개 파일). `.editorconfig`, `.csharpierignore` 추가 | `2852c6e` |
| 6 | 큰 클래스 셋을 파일과 단계로 나눔 (아래 "6단계의 판단") | `96202df`, `de4445f`, `53585be`, `ef1535e`, `16cb7a8`, `08b6708` |
| 7 | 문서: `Docs/Prototype`을 `Docs`로 올리고, README들을 지금 구조에 맞춰 다시 쓰고, [설계 개요](../Architecture.md)와 이 기록을 추가 | 이 문서와 같은 커밋 |

중간에 검증 스크립트 하나를 고쳤습니다(`b69fc56`). 그림자 오브젝트를 찾는 방식이 이전 커밋의 계층 변경을 따라가지 못해 실패하던 것으로, 이번 정리 때문에 생긴 문제는 아니었습니다.

`pre-cleanup`부터 6단계까지 바뀐 파일은 1,626개입니다. 대부분이 이동과 이름 변경입니다.

## 옛 이름 → 새 이름

### 폴더

| 옛 위치 | 새 위치 |
|---|---|
| `Assets/_Project/Prototype` | `Assets/_Project/Engine` |
| `Assets/_Project/Shared` | `Assets/_Project/Engine`에 합침 |
| `Assets/_Project/Prototype`의 씬·설정·아이콘·빌드 도구 | `Assets/_Project/Games/MoleHunt` |
| `Assets/_Project/Games/SignalHunter/Settings/Content`, `Settings/Data/Settings/…` | `Settings` 바로 아래의 `Monsters`, `Spells`, `Items`, `Recipes`, `CraftMaterials`, `EquipmentSlots`, `Elements`, `Biomes`, `Objects`, `Quests`, `Input` |
| `AgentScripts` | `Tools` |
| `Docs/Prototype` | `Docs` |

### 네임스페이스와 어셈블리

| 옛 이름 | 새 이름 |
|---|---|
| `MoleHunt.Prototype` | `ArHunt` |
| `MoleHunt.Prototype.Core` (어셈블리 `MoleHunt.Prototype.Core`) | `ArHunt.Core` (어셈블리 `ArHunt.Core`) |
| `MoleHunt.Prototype.Editor` | `ArHunt.Editor`. 두더지 몰이의 씬 생성·빌드 도구만 `MoleHunt.Editor` |
| `MoleHunt.Shared` | `ArHunt` |

### 클래스

| 옛 이름 | 새 이름 |
|---|---|
| `PrototypeBootstrap` | `HuntSession` |
| `PrototypeSettings` (`PrototypeSettings.asset`) | `GameSettings` (`GameSettings.asset`) |
| `PrototypeInput`, `PrototypeInputQueue`, `PrototypeInputKind`, `PrototypeInputSource`, `PrototypeInputResult` | `HuntInput`, `HuntInputQueue`, `HuntInputKind`, `HuntInputSource`, `HuntInputResult` |
| `PrototypeHud` | `HuntHud` |
| `PrototypeFlowHud` | `FlowHud` |
| `PrototypeBoardView` | `BoardView` |
| `PrototypeAudioOutput`, `PrototypeHapticOutput`, `PrototypeTorchOutput` | `AudioOutput`, `HapticOutput`, `TorchOutput` |
| `PrototypeColorRule` | `FloorColorRule` |
| `PrototypeSceneSetup`, `PrototypeAndroidBuild` | `MoleHuntSceneSetup`, `MoleHuntAndroidBuild` |
| `PrototypeVerification` | `FoundationVerification` |
| `VerifyPrototypeModels` | `VerifyEngineModels` |
| `MolePortrait` | `MonsterPortrait` |
| `BossMoleView` | `BossModelView` |
| `BurrowMoleClip` | `BurrowClip` |
| `MoleSoundResolver` | `MovementSoundResolver` |
| `MoleState` | `TargetState` |
| `DemoGui` | `ScaledGui` |

### 파일, 메뉴, 그 밖의 이름

| 옛 이름 | 새 이름 |
|---|---|
| `Prototype_Main.unity` | `MoleHunt_Main.unity` |
| `BossPrototype.prefab` | `MoleBoss.prefab` |
| `PrototypeLoadout.asset` | `DefaultLoadout.asset` |
| 메뉴 `Mole Hunt/Prototype/Verify …` (13개) | `AR Hunt/Verify …` |
| 메뉴 `Mole Hunt/Prototype/Build Integrated Android APK` | `Mole Hunt/Build Android APK` |
| 메뉴 `Mole Hunt/Prototype/Create Stage 1 Scene` | `Mole Hunt/Create Scene` |
| 셰이더 `MoleHunt/…` | `ArHunt/…` |
| `Builds/Android/Prototype_Integrated.apk` | `Builds/Android/MoleHunt.apk` |

## 일부러 바꾸지 않은 이름

바꾸면 이미 설치한 앱의 저장이 끊기거나, 저장 파일 안의 값과 어긋나는 것들입니다.

| 이름 | 남긴 이유 |
|---|---|
| 저장 폴더 `persistentDataPath/MoleHunt`, 설정 키 `MoleHunt.*` | 폰에 이미 있는 두더지 몰이의 기록과 설정이 여기 있음 |
| Android 패키지 `com.graduationproject.molehunt.prototype` | 패키지 이름이 바뀌면 다른 앱으로 설치되어 기존 저장을 잇지 못함 |
| Java 패키지 `com.molehunt.voice` | Android 음성 인식 플러그인의 클래스 경로. C# 쪽에서 문자열로 부름 |
| 시그널 헌터의 몬스터 ID `grass_mole`, `frost_mole` 등 | 도감과 보상 기록에 저장되는 값. 화면 이름과의 대응표는 [시그널 헌터 README](../../Assets/_Project/Games/SignalHunter/README.md#id와-이름) |
| 에셋에 직렬화된 필드 이름 | 이름을 바꾸면 에셋에 저장된 값이 사라짐 |
| 열거형 값 `MonsterModelAnimation.MolePrototype` | 두더지 모델 전용 애니메이션 방식을 가리키는 이름이라 뜻이 맞고, 에셋에 값으로 저장되어 있음 |

## 6단계의 판단

처음 생각은 큰 클래스를 여러 클래스로 쪼개는 것이었습니다. 세 클래스를 분석해 보니 그대로 하기에는 위험이 컸습니다.

- 검증 스크립트가 비공개 멤버를 이름으로 찾아 부르는 곳이 있어, 멤버를 다른 클래스로 옮기면 컴파일은 되는데 검증이 깨집니다.
- 여러 화면과 단계가 같은 상태를 함께 씁니다.
- `Awake`와 `Update`는 문장의 순서가 곧 동작입니다.

그래서 아래 순서로 했습니다.

1. **상태를 쓰지 않는 부품부터 클래스로 분리**: `DetailWidgets`, `BattleWidgets` (`96202df`)
2. **한 클래스를 일별 파일로 나눔**(partial): `HuntSession` 7개(`de4445f`), `HuntHud` 6개(`16cb7a8`). `SignalHunterApp`은 이미 9개였음
3. **긴 메서드를 이름 붙은 단계로 나눔**: `HuntSession.Awake` 8단계와 `Update` 7단계(`53585be`), `HuntHud.DrawPhonePlay` 545줄 → 73줄과 `OnGUI` 277줄 → 66줄(`16cb7a8`), `SignalHunterApp`의 긴 화면 메서드 7개(`08b6708`)
4. **응집된 묶음 하나를 진짜 클래스로 분리**: 필드 위의 바이옴·오브젝트 레이어를 `FieldLayers`로(`ef1535e`)

남은 한계는 [설계 개요의 "알고 있는 한계"](../Architecture.md#알고-있는-한계)에 적었습니다.

## 동작이 바뀌지 않았음을 확인한 방법

각 단계를 커밋하기 전에 아래를 확인했습니다.

- 컴파일 오류 0개, `Tools`의 검증 스크립트 전체 컴파일
- 편집 모드 검증 묶음 `Core`(5개), `SignalCore`(8개) 통과
- 시그널 헌터 씬을 Play한 상태의 `SignalRuntime`(9개) 통과, 두더지 씬의 실행 검증 통과
- 폴더 이동과 이름 변경: 이동 전후의 에셋 GUID가 같은지 비교하고, 씬과 프리팹에 "스크립트를 찾지 못함"이 없는지 검사
- 파일 나누기: 나누기 전후의 멤버 본문이 글자 단위로 같은지 대조
- 메서드 나누기: 나눈 단계들을 제자리에 다시 넣으면 원래 메서드와 같아지는지 대조
- 그리기 부품 분리: 같은 화면을 분리 전후에 캡처해 픽셀 비교
- 서식 통일: 정리 도구가 문법 트리가 같은지 스스로 검사하며, 그 뒤 위 검증을 다시 실행

## 확인하지 못한 것

- **폰 실기기**: 4단계 뒤에 두 게임의 APK를 다시 빌드했지만 폰에 설치해 확인하지는 않았습니다. AR 추적, 손 인식, 음성 인식은 자동 검증이 보지 못합니다.
- **5~6단계가 담긴 APK**: 서식 통일과 클래스 나누기는 에디터에서만 검증했고, 그 코드로 APK를 다시 만들지 않았습니다.
- **살펴보지 않은 큰 파일**: `GameSettings`, `FlowHud`, `HuntSimulation`, `CozyGui`는 이번에 구조를 분석하지 않았습니다.

정리 전의 APK는 `Builds/Android/Before-Cleanup`에 따로 두었습니다(`Builds`는 Git에 넣지 않습니다).
