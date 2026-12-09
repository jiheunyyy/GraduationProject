# 들어라! AR 시그널 헌터

English title: **Listen Up! AR Signal Hunter**.

이 폴더에서 기본 제품인 시그널 헌터를 관리한다. 제목과 메뉴, 성장·도감·제작, 전투와 결과 화면, 밸런스 데이터, 이 게임의 몬스터 모델·아이콘·소리·이펙트다. AR, 몰이, 전투 규칙 같은 플레이 자체는 [`../../Engine`](../../Engine/README.md)의 것을 그대로 쓴다. 전체 구조는 [설계 개요](../../../../Docs/Architecture.md)에 있다.

## 엔진과의 경계

- 실행 씬은 `Scenes/SignalHunter_Main.unity`다. Unity 메뉴 `Signal Hunter/Open Game`으로 연다.
- `SignalHunterApp`이 제목·메인 메뉴·탐험/보스 진입을 맡는다. 엔진의 `HuntSession`은 플레이 세션을 진행하며 AR·몰이·포획 전투·보스전·준비 화면을 제공한다.
- 엔진은 프런트엔드 인터페이스(`IGameFrontEnd`, `IBattleFrontEnd`, `IHuntResultFrontEnd`, `ISettingsFrontEnd`)와 `HuntSession`의 연결점만 알고, `SignalHunterApp`을 참조하지 않는다. 이 폴더의 코드가 엔진을 참조하는 한 방향이다. `App`은 `SignalHunter`, `Editor`는 `SignalHunter.Editor` 어셈블리로 컴파일하므로 엔진이 이 폴더를 참조하면 컴파일되지 않는다. 검증이 켜고 끄는 검증 모드와 가이드는 엔진의 `IVerifiableFrontEnd`로 내준다.
- 성장·충전 횟수·도감·보상 정책은 `SignalHunterApp`과 `Settings/Catalog.asset`이 담당한다. 실제 몰이와 전투는 엔진의 기능을 재사용한다.
- 두더지 몰이 씬(`../MoleHunt/Scenes/MoleHunt_Main.unity`)과 동시에 로드하지 않는다. 카메라·오디오·초상화 등 세션 서비스는 활성 게임 하나를 전제로 한다.

## 코드

`SignalHunterApp`은 화면과 입력을 연결한다. 제목·홈·하단 바와 페이지 이동, 진행도 연결은 이 클래스를 나눈 아래 파일들에 있다. 메뉴의 각 페이지와 전투·설정·가이드 화면, 화면 전환, 포획·전투 보상, 제작대는 독립된 클래스이고, 앱은 이들을 만들어 들고 엔진과 검증 도구의 호출을 넘겨준다.

| 파일 | 내용 |
|---|---|
| `SignalHunterApp.cs` | 제목, 홈, 하단 바와 탭, 헌팅 선택, 페이지 이동, 뒤로 가기와 종료 |
| `SignalHunterProgress.cs` | 진행도 저장소와 세션 이벤트 연결, 보스 단계 입장, 테스트 해금 |

같은 폴더의 나머지 파일은 독립된 클래스다.

| 파일 | 내용 |
|---|---|
| `Hunter.cs`, `SignalHunterRules.cs` | 저장된 헌터와 검증용 헌터(`IHunter`), 이 게임이 엔진에 주는 진행 규칙 |
| `MenuState.cs` | 메뉴 페이지들이 함께 쓰는 상태: 선택된 탭, 목록 스크롤, 알림 문구. 시트에 그려지는 페이지의 약속(`ISheetPage`: 제목, 탭, 그리기)도 여기 있다 |
| `InventoryPage.cs`, `HunterLoadout.cs` | 재료·아이템·장비 탭, 장착과 휴대의 실행과 저장 |
| `CodexPage.cs` | 몬스터·보스·마법 도감 |
| `CraftingPage.cs`, `CraftingWorkbench.cs` | 제작 실행과 화면, 선택한 레시피와 재료 스크롤 |
| `BossStagesPage.cs` | 보스 단계 목록 |
| `DetailPopup.cs` | 재료·아이템·장비·몬스터·보스·마법의 상세 카드 |
| `MonsterPortraits.cs` | 도감·상세·보스 목록이 쓰는 몬스터 초상화 |
| `BattleScreen.cs` | 전투 화면과 탐험 결과 화면 |
| `SettingsScreen.cs`, `ManualSignSetting.cs` | 설정 팝업, 손동작을 버튼으로 주는 설정의 저장 |
| `CelebrationPopups.cs` | 레벨 업과 제작 완료 팝업 |
| `GuideOverlay.cs`, `ManualWindow.cs` | 처음 한 번 뜨는 가이드(카드·포인터·띠), 홈의 "i"가 여는 매뉴얼 창 |
| `CameraGate.cs` | 카메라 권한 요청과 거부 안내 |
| `SignalHunterFade.cs` | 화면을 가리고 드러내는 시간, 가려진 동안 실행할 동작, 포획 연출 |
| `EncounterRewards.cs` | 포획 보상 보류·지급·취소와 전투 결과에 따른 진행도 이벤트 생성 |
| `DetailWidgets.cs`, `BattleWidgets.cs`, `ChargeWidgets.cs`, `GridWidgets.cs` | 상태 없이 인자만으로 그리는 부품: 카드 머리말·칩·능력치 표, 전투 글자·회피 판·보상 목록, AP·BP 표시, 목록 격자와 타일 |
| `SignalPresentation.cs` | 카탈로그에 연결한 UI·음원 조회 |
| `SignalSkin.cs` | 이 게임의 스킨: 패널, 버튼, 색 |
| `SignalAudio.cs` | 메뉴·전투 효과음과 음악 |
| `SignalNames.cs` | 화면이 이름으로 찾는 효과음(`SignalSound`)과 아이콘(`SignalIconId`)의 이름 상수 |
| `ProgressStore.cs` | 진행도를 JSON 파일로 읽고 쓰기 (아래 "저장") |
| `SignalHunterCatalog.cs`, `*Definition.cs`, `MaterialAsset.cs` | 데이터 에셋의 형식 |

`Editor` 폴더에는 APK 빌드(`SignalHunterAndroidBuild`)와, 씬·콘텐츠를 처음 한 번 만들 때 쓴 도구(`SignalHunterSetup`, `SignalHunterContentSetup`)가 있다. 생성 도구는 이미 있는 씬과 카탈로그를 덮어쓰지 않으며, 만들어진 결과가 저장소에 있으므로 다시 실행할 필요가 없다.

## 데이터

`Settings` 아래에 종류별 폴더로 있다.

| 위치 | 내용 |
|---|---|
| `Catalog.asset` | 이 게임의 정책이 모이는 곳: 몬스터와 선호 바닥, 보스 단계, 속성과 상성, 재료·아이템·제작법, 레벨 기준 |
| `GameSettings.asset` | 엔진이 읽는 설정의 이 게임용 복사본 |
| `SignalHunterIdentity.asset` | 게임 이름, 저장 폴더, 설정 키, Android 패키지 |
| `Monsters`, `Monsters/Profiles` | 몬스터 정의와 몰이·전투 프로필 |
| `Spells`, `Items`, `Recipes`, `CraftMaterials`, `EquipmentSlots`, `Elements` | 마법, 아이템, 제작법, 재료, 장비 슬롯, 속성 |
| `Biomes`, `Objects`, `Quests`, `Input` | 바이옴, 터치 오브젝트, 퀘스트, 손 인식 설정 |

시그널 헌터가 기본 제품입니다. 밸런스의 출발점은 이 폴더의 `Settings/GameSettings.asset`입니다. 두더지 몰이는 시그널의 바이옴 4개, 기본 두더지 몰이 프로필, 기본 보스와 그 전투 프로필을 직접 참조합니다. 피해량·효과·보상이 다른 설정은 각 게임에서 관리합니다. 엔진의 모델·재질·소리·셰이더도 두 게임이 함께 씁니다.

### ID와 이름

몬스터 에셋의 파일 이름과 ID는 화면에 보이는 이름과 다르다. 처음에 색만 바꾼 두더지로 시작했다가 전용 모델로 바꿨기 때문이다. ID는 플레이어의 저장 파일(도감, 보상 기록)에 남으므로 바꾸지 않는다.

| ID (파일 이름) | 화면의 이름 | 모델 |
|---|---|---|
| `grass_mole` | 버럭버섯 | Madcap |
| `frost_mole` | 솔방울돼지 | Swinecone |
| `spark_mole` | 허수까마귀 | Deadweight |
| `ember_mole` | 주먹찔레 | Rosehips |
| `skeleton_boss` | 해골 병사 (보스 1단계) | Skeleton |
| `tree_boss` | 성난 고목 (보스 2단계) | TreeMonster |
| `oni_boss` | 푸른 도깨비 (보스 3단계) | OniYokai |
| `golem_boss` | 눈알 골렘 (보스 4단계) | GolemYokai |
| `mole`, `mole_boss` | 두더지, 두더지 보스 | 엔진 설정이 요구하는 기본 몰이 대상과 시험용 보스. 카탈로그가 몬스터를 고르지 못하면 `mole`이 쓰인다 |

## 규칙 요약

탐험은 AP, 보스전은 BP를 쓴다. 각각 최대 5이고 10분에 1씩 충전된다. 탐험은 준비가 끝나 실제 몰이를 시작할 때 AP 1을, 보스는 입장과 재도전에 BP 1을 쓴다. 재도전은 지거나 중단한 전투에만 있다. 진행도를 읽거나 쓰지 못하는 동안에는 탐험과 보스 입장을 잠근다.

탐험은 포획한 뒤 토벌 전투까지 이겨야 성공이다. 몰이 경험치와 토벌 보상을 그때 함께 지급하며, 지거나 나가면 보상 기록을 만들지 않는다. 경험치·골드·재료·제작법은 한 번의 지급으로 저장해서 중복 지급과 저장 복구를 함께 처리한다.

제작은 비용과 결과를 함께 저장한 뒤에 성공으로 처리한다. 저장에 실패하면 차감하지 않고, 저장 복구 중에는 제작을 잠근다. 마법은 레벨로 자동 습득하는 것과 제작법으로 만들어 영구 습득하는 것을 구분한다.

보상과 비용 수치는 에셋에서 고친다: `MonsterDefinition.goldReward`, 카탈로그의 보스 단계별 `goldReward`와 `experienceReward`, `RecipeDefinition.goldCost`. 속성 상성과 장비의 방어 계산 방식은 [몬스터·진행도 설계](../../../../Docs/Design/Monster-Database.md)와, 아래 "이전 기록"에 있는 이전 판의 "속성 피해 계산" 절에 있다.

## 저장

`ProgressStore`가 진행도를 JSON 파일 하나로 저장한다.

- 읽을 때 형식과 정수 범위를 검사한다. 잘못된 값을 기본값으로 받아들이지 않고, 손상된 파일은 사본으로 남긴 뒤 정상 백업에서 복구한다.
- 쓸 때는 임시 파일에 쓴 뒤 원본과 교체하고, 같은 호출에서 직전 상태를 백업으로 남긴다. Windows에서 드물게 나는 파일 교체 오류와 공유 위반은 짧게 쉬며 최대 4번 다시 시도한다.
- 쓰지 못한 변경은 "저장 대기" 상태로 두고 2초마다 다시 시도한다. 그동안 AP·BP·제작처럼 쓰는 행동은 잠근다.
- 저장 형식은 버전 4이며 버전 1~3의 파일을 이어받는다. 더 새 버전의 파일을 만나면 덮어쓰지 않는다.

두 게임은 저장 위치와 설정 키가 서로 다르다. 한쪽의 기록을 다른 쪽으로 가져오지 않는다.

| 구분 | 두더지 몰이 | 시그널 헌터 |
|---|---|---|
| 기록·진단 폴더 | persistentDataPath/MoleHunt | persistentDataPath/SignalHunter |
| 소리·진동·음성 주문 키 | MoleHunt.* | SignalHunter.* |
| Android 패키지 | com.graduationproject.molehunt.prototype | com.graduationproject.signalhunter |
| APK | Builds/Android/MoleHunt.apk | Builds/Android/SignalHunter.apk |

새 저장 기능은 `GameIdentity.StorageOf(session.gameIdentity)`를 써야 한다. `RecordStore.DefaultDirectory`를 직접 쓰면 두 게임의 경계가 깨진다.

## 빌드

활성 플랫폼이 Android이고 Play 모드가 꺼진 상태에서 실행한다.

- `Signal Hunter/Build Android APK`: `Builds/Android/SignalHunter.apk`
- `Signal Hunter/Build Android APK (테스트 해금)`: 모든 것이 열린 저장으로 시작하는 시험용. `Builds/Android/SignalHunter-test.apk`

빌드는 이 게임의 씬·이름·패키지·앱 아이콘으로 바꿔 빌드한 뒤, 성공하든 실패하든 프로젝트 설정을 원래대로 되돌린다. 아이콘은 메뉴 배경 그림에서 잘라 만든 `Icon/app_icon*.png`다(`ModelSources/SignalHunter/Tools/build_app_icon.ps1`).

명령줄에서 예약할 때:

```powershell
unity command eval 'return SignalHunter.Editor.SignalHunterAndroidBuild.Begin();' --format json
```

반환값 `queued`는 완료가 아니다. APK 옆 `SignalHunter-build.txt`의 수정 시각과 `Succeeded` 결과를 확인한다. 두 게임의 빌드를 동시에 요청하지 않는다.

## 검증

규칙과 저장은 편집 모드에서, 화면 흐름은 이 게임의 씬을 Play한 상태에서 검사한다. 검증은 임시 저장소를 써서 실제 진행도를 건드리지 않는다.

```powershell
.\Tools\Verification\RunVerification.ps1 -Suite SignalCore
```

```powershell
.\Tools\Verification\RunVerification.ps1 -Suite SignalRuntime
```

엔진을 고쳤으면 두 게임의 씬에서 모두 검증한다. 묶음에 든 항목과 개별 실행 방법은 [개발용 도구](../../../../Tools/README.md)에 있다.

## 이전 기록

- [이 README의 2026-11-26 판](../../../../Docs/Archive/2026-11-26-signal-hunter-readme.md): 기능을 붙여 가던 때의 날짜별 구현·검증 기록과 저장 오류를 재현한 실험 수치가 들어 있다.
- [메인 화면](../../../../Docs/Design/Main-Screen.md), [몬스터·진행도 설계](../../../../Docs/Design/Monster-Database.md)
- 두더지 몰이만 있던 시점의 코드는 `feature/prototype-voice-cozy-ui` 브랜치(`92e6051`)에 남아 있다.

시그널의 UI 그림·아이콘·글꼴·메뉴 음원은 `Presentation/`에 있습니다. 씬의 `Catalog.asset`이 파일을 직접 참조합니다. 파일을 추가하거나 이름을 바꾸면 `Tools/Setup/ApplySignalPresentation.cs`의 `Apply`를 실행해 목록을 갱신합니다.
