# 들어라! AR 시그널 헌터

English title: **Listen Up! AR Signal Hunter**.

## 두 게임의 경계

기존 두더지 게임은 `Assets/_Project/Prototype/Scenes/Prototype_Main.unity`로 실행한다.
새 게임은 `Scenes/SignalHunter_Main.unity`로 실행한다. Unity 메뉴 `Signal Hunter/Open Game`으로 열 수 있다.
두 씬은 동시에 로드하지 않는다. 카메라·오디오·초상화 등 기존 세션 서비스는 한 개의 활성 게임을 전제로 한다.

`SignalHunterApp`이 새 게임의 제목·메인 메뉴·탐험/보스 진입을 소유한다.
`PrototypeBootstrap`은 현재 공통 플레이 세션 호스트이며, AR·몰이·포획 전투·보스전·준비 HUD를 제공한다.
공통 호스트는 `IGameFrontEnd`만 알며 `SignalHunterApp`을 참조하지 않는다.
기존 씬은 프런트엔드나 정체성 에셋 없이 이전 화면과 저장 경로를 그대로 사용한다.
기존 코드 전체를 이동/복제하거나 Core/Hunt 규칙을 바꾸지 않았다.

게임별 성장·횟수·도감·보상 정책은 SignalHunterApp과 Catalog가 담당한다.
메인 화면, 경험치·레벨 저장, 시간당 충전 횟수, 몬스터 가중 선택, 도감 기록, 단계 보스, 마법 획득 판정을 연결했다. 인벤토리는 실제 소지 수량을 표시하며 제작대에서 재료·골드를 소비해 아이템/장비를 제작하거나 마법을 습득한다.
실제 몰이와 전투는 기존 기능을 재사용한다. 재료·레시피 드랍, 장비 장착/교체/해제와 체력·피해 감소를 연결했다. 슬롯과 드랍표·아이템의 새 콘텐츠 값은 나중에 에셋에 입력한다.

## 데이터 소유권

### AP·BP와 골드

탐험은 AP, 보스전은 BP를 사용한다(각각 최대 5, 시간당 1 충전). 탐험은 준비가 끝나 실제 몰이를 시작할 때 AP 1, 보스는 입장/재도전에 BP 1을 소비한다. 재도전은 패배·중단한 전투에만 있다. 승리한 단계는 클리어로 끝나고 단계 목록으로 돌아가며, 다시 입장하면 새 전투 ID로 보상을 다시 받을 수 있다. 진행도를 읽거나 쓰지 못하는 동안에는 탐험·보스 입장을 잠근다.

일반몹 토벌 승리 10 G, 보스 1/2단계 승리 50/100 G, 기존 가죽 조끼 제작법 비용 25 G로 임시 설정했다. 각각 `MonsterDefinition.goldReward`, `BossStage.goldReward`, `RecipeDefinition.goldCost`에서 수정한다. 전투 보상은 시작 시점 값으로 고정한다. 실패/포기는 골드 0이며 경험치·골드를 같은 지급 이벤트로 저장해 중복과 저장 복구를 함께 처리한다.

탐험은 포획 후 토벌 전투에서 이겨야 성공이며, 몰이 경험치와 토벌 보상을 그때 함께 지급한다. 전투에서 지거나 나가면 보상 이벤트를 만들지 않는다(랭킹 기록은 기존대로 저장).

메인에 보유 골드, 제작대에 보유/필요 골드와 부족 여부를 표시한다. 실제 제작은 비용과 결과를 함께 저장한 뒤 성공 처리한다. 저장 실패 시 차감하지 않으며, 저장 복구 중에는 제작을 잠근다. 같은 요청의 중복 제작과 이미 습득한 마법의 재제작을 막는다. 진행도 v4는 v1~v3 상태를 보존하며 골드 0으로 이관한다.

`VerifySignalEconomy.Core` 27개, `Runtime` 19개 통과. SignalRuntime 묶음은 같은 Play 세션에서 2회 통과했고, 공통 Core 5개 진입점과 포획 전투 14개·보스전 18개 검사도 통과했다. 임시 저장소로 검증했으며 실기기 검증은 남아 있다.

`Settings/PrototypeSettings.asset`과 그 아래 연결된 ScriptableObject 밸런스 데이터는 새 게임 전용 복사본이다.
몬스터, 몰이/전투 프로필, 마법, 아이템, 퀘스트, 바이옴 설정 등을 새 게임 쪽에서 변경한다.
모델·재질·소리·셰이더는 공유한다. 공유 시각 자원을 바꾸면 두 게임 모두에 영향을 준다.
새 게임만 외형을 바꿀 때는 전용 프리팹 Variant 및 재질을 만들고 새 게임의 데이터에서 연결한다.

`SignalHunterSetup.Create`는 초기 1회 생성용 도구다. 기존 씬을 덮어쓰지 않는다.
생성된 씬과 에셋은 저장소에 포함하므로 일반 개발자는 이 도구를 재실행할 필요가 없다.

## 저장과 설정

### 중첩 데이터 검증과 연속 저장 복구 (2026-11-09)

`ProgressStore`는 인벤토리 배열/항목, 장착 ID, AP/BP 수량과 시각, 도감 항목, 레시피·마법·지급 ID까지 JSON 형식과 정수 범위를 검사한다. 잘못된 값은 `JsonUtility`의 기본값으로 받아들이지 않고 손상 사본을 남긴 후 정상 백업에서 복구한다. AP/BP의 `current`는 0 이상 정수인지만 검사하고 상한은 `ActionCharges.Refresh`의 클램프에 맡긴다(최대치 상수를 낮춰도 기존 저장이 손상으로 분류되지 않도록). 기존 버전에서 생략된 필드와 null 컬렉션은 이전과 같이 허용한다. 날짜 문자열의 자동 변환은 끄고, 미래 버전 보호를 먼저 적용한다. 저장 버전은 v4를 유지한다.

간헐적 검증 실패는 Windows Unity 에디터에서 `File.Copy(main, backup)` 직후 `File.Replace(temp, main, null)`이 `IOException 0x80070497`로 실패해 `HasUnsaved`가 남는 경로로 재현했다. 독립 파일 I/O 비교 실험에서 기존 방식은 500회 중 9회 실패했고, `File.Replace(temp, main, backup)`은 500회 모두 성공했다. 저장 호출은 동기식이며, 어떤 외부 프로세스/파일 시스템 동작이 실패를 유발했는지까지는 확인하지 않았다. [Windows ReplaceFile 문서](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilew)에 따르면 해당 오류에서는 원본과 대체 파일의 이름이 유지된다.

백업과 교체를 한 `File.Replace` 호출로 처리한다. 손상된 원본에서 복구 중일 때는 백업 인자를 넘기지 않아 정상 백업을 보존한다. 지속적인 파일 잠금은 기존처럼 미저장 상태로 남기고, 해제 후 재시도한다. 실패 메시지에 저장 단계·예외 종류·오류 코드를 포함한다. 속성 검증에서 장착 직전 강제로 `Retry()`하던 우회는 제거했다.

검증: Unity 컴파일 오류 0, SignalCore 7개 진입점 통과(진행도 Core 164개: 중첩 손상 25종의 복구/후속 저장, 512회 연속 저장, 직전 상태 백업, 잠금 실패/복구 포함). SignalRuntime 7개 진입점을 같은 Play 세션에서 2회 통과했고, 이어 진행도 Runtime 52개·속성 Runtime 21개를 역순으로 5회 추가 반복해 통과했다. 로그는 `Logs/Verification/run-8c541e10847c42b2b6066866e8a56f65.json`, `run-f4fbc234446a460c850492d186b47f59.json`, `signal-storage-repeat.json`에 남겼다. 모바일 저장 동작은 실기기 검증이 남아 있다.

### 파일 교체 재시도 (2026-11-24)

위 수정 뒤에도 `File.Replace`가 드물게 `0x80070497`로 실패했다. 손상된 원본에서 복구하는 단계만 750회 반복해 2회 재현했고, 두 번 모두 백업은 그대로였으며 곧바로 다시 저장하면 성공했다. 어떤 프로세스가 파일을 잡는지는 확인하지 않았다.

`ProgressStore.ReplaceMain`은 이 오류와 공유 위반(`0x80070020`)일 때만 15·30·45ms 쉬고 최대 4번 시도한다. 두 오류 모두 원본과 임시 파일이 그대로 남는 실패다. 그 밖의 오류와 4번째까지 풀리지 않는 잠금은 기존처럼 미저장 상태로 남긴다.

검증: 다른 핸들로 원본을 30ms 잡은 채 저장하면 수정 전 2회 모두 실패, 수정 후 2회 모두 성공. 600ms 잡으면 실패로 보고하고 해제 후 재시도에 성공. 복구 단계 1,500회 반복 실패 0, `VerifySignalProgress.Core` 14회 반복 실패 0. 모바일 실기기에서는 확인하지 않았다.

| 구분 | 두더지 게임 | 시그널 헌터 |
|---|---|---|
| 기록·진단 폴더 | persistentDataPath/MoleHunt | persistentDataPath/SignalHunter |
| 소리·진동·음성 주문 키 | MoleHunt.* | SignalHunter.* |
| Android 패키지 | com.graduationproject.molehunt.prototype | com.graduationproject.signalhunter |
| APK | Builds/Android/Prototype_Integrated.apk | Builds/Android/SignalHunter.apk |

기존 기록을 새 게임에 자동으로 가져오지 않는다. 새 진행도 저장소도 `session.StorageDirectory`를 사용해야 한다.
새 저장소에서 `RecordStore.DefaultDirectory`를 직접 사용하면 제품 경계가 깨진다.

## 빌드

Android 활성 플랫폼, Play 모드 종료 상태에서:

- 두더지: `Mole Hunt/Prototype/Build Integrated Android APK`
- 시그널 헌터: `Signal Hunter/Build Android APK`

시그널 헌터 빌드는 이름·패키지 식별자와 함께 **앱 아이콘**도 자기 것으로 바꿔 빌드한 뒤 두더지 게임의 것으로 되돌린다. 아이콘은 메뉴 배경 그림에서 잘라 만든 `Icon/app_icon*.png`이고(`ModelSources/SignalHunter/Tools/build_app_icon.ps1`), 적응형 아이콘은 배경 층만 쓰고 전경 층은 비워 둔다.

CLI 예약 실행:

```powershell
unity command eval 'return MoleHunt.Prototype.Editor.PrototypeAndroidBuild.Begin();' --format json
unity command eval 'return SignalHunter.Editor.SignalHunterAndroidBuild.Begin();' --format json
```

두 빌드를 동시에 요청하지 않는다. 반환값 queued는 완료가 아니다.
각 APK 옆 `*-build.txt`의 수정 시각과 Succeeded 결과를 확인한다.
시그널 헌터 빌드는 전용 씬·이름·패키지를 지정하고 성공/실패 후 기존 PlayerSettings를 복구한다.
아이콘은 현재 공통 임시 아이콘을 사용한다.

## 검증

Edit 모드: `VerifyGameSeparation.Core` — 별도 밸런스 그래프·패키지·저장 경로 확인.
각 씬의 Play 모드: `VerifyGameSeparation.Runtime`, `VerifySharedEncounters.Runtime`.
Runtime 검증은 기존 VerificationScope의 임시 기록 저장소를 사용한다.
공통 시스템을 수정하면 두 씬에서 검증한다. UI는 세로 Game View에서 확인한다.

```powershell
unity command run_script --file AgentScripts/Verification/VerifyGameSeparation.cs --entry VerifyGameSeparation.Core --timeout_ms 120000 --format json
unity command run_script --file AgentScripts/Verification/VerifyGameSeparation.cs --entry VerifyGameSeparation.Runtime --timeout_ms 120000 --format json
```

## 구현 및 다음 개발 범위

승인된 계획의 진행도·충전 횟수·몬스터 선택·통합 도감·마법 획득 판정과 드랍·제작·재료/골드 소비·장착·체력/피해 감소·속성 상성을 연결했다. 제작한 소모품은 몰이 인벤토리로 그대로 들어가고 사용 즉시 소모된다(초기 지급 없음, 멈추기·위치 공개 제작법은 처음부터 보유). 2단계 보스는 두 가지 공격 패턴을 쓰며, 공격 ID별 연출(트리거·이펙트·음원)은 예고 시작에 재생된다(연출 에셋은 아직 없음). 제작형 마법은 네 개다(암석 낙하, 충격파, 서리 폭풍, 연쇄 번개. 제작법은 보스 드랍). 검증은 `VerifySignalItems.Core/Runtime`.
레벨 자동 해금과 레시피 제작 영구 습득은 구분한다.

제작 구현 검증: `VerifySignalCrafting.Core` 28개, `Runtime` 14개 통과. SignalCore 5개 진입점과 SignalRuntime 5개 진입점의 같은 Play 세션 2회 실행을 통과했다. 저장 파일을 잠가 실패를 재현하고 무차감·명시 재시도를 확인했으며, 제작한 마법의 실제 보스전 콤보 사용과 제작대/인벤토리 화면을 확인했다. 테스트 콘텐츠는 임시 에셋/저장소에만 만들었다. 사용자 진행도와 실제 콘텐츠 수치는 변경하지 않았다.
기존 두더지 게임 화면을 새 기능으로 교체하지 않고 새 게임 프런트엔드와 데이터에 적용한다.

## 브랜치와 데이터 편집

두더지 몰이는 `feature/prototype-voice-cozy-ui` (`92e6051`)에 보존하고 새 개발은 `codex/signal-hunter`에서 진행한다. 기본 모델 등 시각 리소스는 공유하되 새 게임에서 편집할 데이터는 `Settings` 아래 복사본을 쓴다.

새 게임 정책은 `Settings/Content/Catalog.asset`에 있다. 여러 DB 참조를 이 제품 전용 카탈로그로 모아 공통 PrototypeSettings의 의존성을 늘리지 않았다. [몬스터·진행도 설계](../../../../Docs/Prototype/Design/Monster-Database.md)와 [메인 화면](../../../../Docs/Prototype/Design/Main-Screen.md)에 구조와 미구현 범위를 기록했다.

추가 검사: Edit에서 `VerifySignalProgress.Core`, SignalHunter_Main Play에서 `VerifySignalProgress.Runtime`. 두 검사는 Temp의 임시 저장소를 사용한다. 기존 회귀 도구는 VerificationScope가 새 게임 진행도 변경을 억제하며, Scope는 종료 시 세션의 몰이 대상도 카탈로그 폴백 에셋으로 되돌린다(테스트 몬스터 사본이 다음 검증으로 새지 않도록). `VerifyResultAndCombo.Runtime`도 Scope 안에서 실행한다.

```powershell
unity command run_script --file AgentScripts/Verification/VerifySignalProgress.cs --entry VerifySignalProgress.Core --timeout_ms 120000 --format json
unity command run_script --file AgentScripts/Verification/VerifySignalProgress.cs --entry VerifySignalProgress.Runtime --timeout_ms 120000 --format json
```

## 2026-11-09 초기 구현 검증

- Unity Assets 컴파일 오류 0.
- `VerifySignalProgress.Core` 32개, `Runtime` 26개 통과. 파일 잠금 중 실제 탐험 시작 → 복구 후 횟수·발견 기록 병합, 보스 승리/다음 단계/재도전, v1 마이그레이션, 중복 레벨업 표시를 포함한다.
- 기존 Core 5, Runtime 7, StateCleanup 17(역순), Tooling 1 진입점 통과. 개발 도구 63개 메모리 컴파일 통과.
- 두 씬에서 `VerifyGameSeparation.Runtime` 통과(시그널 헌터 15, 두더지 8). 기존 두더지 씬의 공통 포획 전투 14, 보스전 18 검사도 통과.
- 메인/미발견·발견 도감/제작대 화면을 세로 Game View로 캡처 확인. 도감 닫기 후 초상화 객체가 원래 HUD 한 개만 남는지 확인.
- 기존 Enter 입력 검증은 새 게임의 메인 메뉴 정책과 달라 테스트 동안만 기존 프런트엔드 경로를 사용하고 원복하도록 변경했다.
- 실제 SignalHunter 진행도 파일을 만들거나 변경하지 않고 Temp 저장소로 검증했다. 모바일 실기기 테스트는 미실시.

## 2026-11-09 재검토 수정

- 선택 데이터만 바뀌고 실제 몰이 모델은 남던 연결을 수정했다. 초기화/교체를 공통 바인딩으로 묶고, 모델·재질·회전·굴 클리핑·접지 그림자를 다시 연결한다. 활성화되지 않은 미리보기의 그림자 메시·재질도 명시 해제한다.
- 미래 버전은 경험치 필드의 이름/타입 변경 여부와 관계없이 원본과 백업을 보호한다. JSON 파서를 런타임 직접 의존성으로 등록했다(이미 설치된 Newtonsoft JSON 3.2.2).
- 전용 퀘스트 에셋에 포획 60 XP, 달성 퀘스트당 20 XP를 지정했다(점수와 같은 값). 실패한 탐험은 성장 XP를 지급하지 않는다. 기존 몰이 점수·기록 규칙은 유지한다.
- 헌팅의 탐험/보스전 분기와 별도 단계 선택·뒤로 가기를 연결했다. 횟수 부족 시 재도전 비활성/충전 안내, 도감의 속성 색, 잘못된 아이템 분류 검증과 소모품 장비 수치 경고를 보완했다.
- `SignalCore`, `SignalRuntime` 실행 묶음을 추가했다. 현재 Core 53개, Runtime 46개 검사. 실제 모델과 렌더 자원 교체, 같은 ID의 연출 설정 변경, 잘못된 선택의 기존 모델 유지, 변경한 보상 에셋 값 전달, 저장 왕복/미래 스키마 보호, 무소모 모드와 재도전 차단을 검사한다. 저장 왕복 전에 재시도 가능한 쓰기를 완료하고, 전투 검증은 포커스 상태를 설정·복구하며 완료 이벤트를 기다린다.
- Unity 컴파일 오류 0. 전용 Runtime/메뉴/화면 검증을 같은 Play 세션에서 2회 통과했다. 공통 Core 5·Runtime 7·StateCleanup 17(역순)·Tooling 1 진입점도 통과했다. 기존 두더지 씬의 분리 8·포획 전투 14·보스전 18개 검사를 다시 통과했다.
- 헌팅·보스 단계·발견 도감·마법 도감 세로 화면을 캡처해 확인했다. 기존 사용자 진행도 파일은 생성/변경하지 않았다.

재검토 범위에서 추가로 재현된 연결 누락은 없다. Fold4/S25 Ultra의 AR·손 인식·성능·모바일 저장 복구는 실기기에서 확인해야 한다. 이번 APK는 다시 빌드하지 않았다.

## 콘텐츠 입력 전 스키마 확장

부위 파괴·품질 선택을 제외하고 보유 수량/장착 저장, 슬롯 에셋, 장비·보스 속성, 제작 결과 수량, 마법 설명·아이콘, 공격 ID별 연출 참조를 추가했다. 기존 모델·움직임·공격 규칙·재료/레시피 드랍 구조는 재사용한다. 슬롯 종류나 새 콘텐츠 값은 아직 채우지 않았다.

현재 저장은 v4이며 v1/v2/v3 진행도를 보존한다. 드랍 수량·레시피 소유·장착 ID는 기존 inventory/knownRecipeIds/equipped 구조로 저장한다. 재료·레시피·XP·골드는 하나의 전투 지급 ID로 처리하고, 파일 잠금 복구 중에는 재추첨하지 않는다. 장착 변경은 저장 성공 후 반영하고 전투 중에는 잠근다. 체력 보너스는 합산, 피해 감소율은 합산 후 최대 100%이며 전투 시작 시 고정한다. 신규 공격 연출 재생은 후속 구현이다. 입력 필드와 순서는 [콘텐츠 일괄 입력용 스키마](../../../../Docs/Prototype/Design/Monster-Database.md#콘텐츠-일괄-입력용-스키마)에 정리했다.

드랍·장착 검증: `VerifySignalLootEquipment.Core` 33개, `Runtime` 22개 통과. SignalRuntime 6개 진입점을 같은 Play 세션에서 2회 통과했다. 드랍→제작→장착→실제 보스 피해까지 임시 콘텐츠로 검증했고, 보상/장착 화면을 캡처해 확인했다. 실제 콘텐츠 에셋의 드랍 확률·수량·슬롯·장비 수치는 추가하지 않았다.

## 속성 피해 계산

`Catalog.armorElementAggregation`은 현재 Average다. 모든 등록 슬롯의 방어 상성을 평균 내며 빈 슬롯과 무속성은 1배다. WeightedAverage를 선택하면 `EquipmentSlotDefinition.elementWeight`를 사용한다(기본 1, 0은 제외). 상성표가 비었거나 관계가 없으면 1배다. 기존 임시 상성 관계와 속성 종류는 바꾸지 않았다.

마법→몬스터는 기본 피해×부위 배율×상성, 보스→플레이어는 기본 피해×슬롯 상성 평균×피해 감소를 적용한 후 한 번만 반올림한다. 공격 패턴의 `elementId`를 지정하면 보스 기본 속성 대신 사용한다. 정책·장비·속성·상성표는 전투 시작에 복사한다. 순수 계산 정책은 `BattleElements`, 제품 데이터 연결은 `SignalHunterCatalog.BattleElementsFor`에 모아 두었다. 저장 형식은 바뀌지 않는다.

검증: `VerifySignalElements.Core` 31개, `Runtime` 20개 통과. SignalRuntime 7개 진입점은 같은 Play 세션에서 2회 통과했다. 무속성·빈 슬롯·가중치·방향별 관계·한 번의 반올림·공격 패턴 재지정과 일반몹/보스의 실제 피해를 임시 데이터로 확인했다. 공통 Core와 양쪽 게임의 포획/보스 전투 회귀 검사도 통과했다. 모바일 실기기 테스트는 별도다.

검증: Unity 컴파일 오류 0, `VerifySignalContentSchema.Core` 35개와 기존 `VerifySignalProgress.Core` 53개를 2회 통과했다. `SignalRuntime`도 같은 Play 세션에서 2회, 공통 Core 5개 진입점과 몬스터 프로필 Runtime(8+4+6), 공통 포획 전투 Runtime 14개를 통과했다. 사용자 저장 파일은 생성/변경하지 않았다.
