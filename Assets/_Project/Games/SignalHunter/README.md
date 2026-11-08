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
메인 화면, 경험치·레벨 저장, 시간당 충전 횟수, 몬스터 가중 선택, 도감 기록, 단계 보스, 마법 획득 판정을 연결했다. 인벤토리·제작대는 계획에 명시된 골격이다.
실제 몰이와 전투는 기존 기능을 재사용한다. 인벤토리 보유량 0은 미구현 지급 기능의 자리 표시이며 화면에 준비 중을 표시한다.

## 데이터 소유권

`Settings/PrototypeSettings.asset`과 그 아래 연결된 ScriptableObject 밸런스 데이터는 새 게임 전용 복사본이다.
몬스터, 몰이/전투 프로필, 마법, 아이템, 퀘스트, 바이옴 설정 등을 새 게임 쪽에서 변경한다.
모델·재질·소리·셰이더는 공유한다. 공유 시각 자원을 바꾸면 두 게임 모두에 영향을 준다.
새 게임만 외형을 바꿀 때는 전용 프리팹 Variant 및 재질을 만들고 새 게임의 데이터에서 연결한다.

`SignalHunterSetup.Create`는 초기 1회 생성용 도구다. 기존 씬을 덮어쓰지 않는다.
생성된 씬과 에셋은 저장소에 포함하므로 일반 개발자는 이 도구를 재실행할 필요가 없다.

## 저장과 설정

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

승인된 계획의 진행도·충전 횟수·몬스터 선택·통합 도감·마법 획득 판정을 연결했다. 실제 드랍·제작·재료 소비·장비 효과·속성 피해는 다음 범위다.
레벨 자동 해금과 레시피 제작 영구 습득은 구분한다.
기존 두더지 게임 화면을 새 기능으로 교체하지 않고 새 게임 프런트엔드와 데이터에 적용한다.

## 브랜치와 데이터 편집

두더지 몰이는 `feature/prototype-voice-cozy-ui` (`92e6051`)에 보존하고 새 개발은 `codex/signal-hunter`에서 진행한다. 기본 모델 등 시각 리소스는 공유하되 새 게임에서 편집할 데이터는 `Settings` 아래 복사본을 쓴다.

새 게임 정책은 `Settings/Content/Catalog.asset`에 있다. 여러 DB 참조를 이 제품 전용 카탈로그로 모아 공통 PrototypeSettings의 의존성을 늘리지 않았다. [몬스터·진행도 설계](../../../../Docs/Prototype/Design/Monster-Database.md)와 [메인 화면](../../../../Docs/Prototype/Design/Main-Screen.md)에 구조와 미구현 범위를 기록했다.

추가 검사: Edit에서 `VerifySignalProgress.Core`, SignalHunter_Main Play에서 `VerifySignalProgress.Runtime`. 두 검사는 Temp의 임시 저장소를 사용한다. 기존 회귀 도구는 VerificationScope가 새 게임 진행도 변경을 억제한다.

```powershell
unity command run_script --file AgentScripts/Verification/VerifySignalProgress.cs --entry VerifySignalProgress.Core --timeout_ms 120000 --format json
unity command run_script --file AgentScripts/Verification/VerifySignalProgress.cs --entry VerifySignalProgress.Runtime --timeout_ms 120000 --format json
```

## 2026-11-09 구현 검증

- Unity Assets 컴파일 오류 0.
- `VerifySignalProgress.Core` 32개, `Runtime` 26개 통과. 파일 잠금 중 실제 탐험 시작 → 복구 후 횟수·발견 기록 병합, 보스 승리/다음 단계/재도전, v1 마이그레이션, 중복 레벨업 표시를 포함한다.
- 기존 Core 5, Runtime 7, StateCleanup 17(역순), Tooling 1 진입점 통과. 개발 도구 63개 메모리 컴파일 통과.
- 두 씬에서 `VerifyGameSeparation.Runtime` 통과(시그널 헌터 15, 두더지 8). 기존 두더지 씬의 공통 포획 전투 14, 보스전 18 검사도 통과.
- 메인/미발견·발견 도감/제작대 화면을 세로 Game View로 캡처 확인. 도감 닫기 후 초상화 객체가 원래 HUD 한 개만 남는지 확인.
- 기존 Enter 입력 검증은 새 게임의 메인 메뉴 정책과 달라 테스트 동안만 기존 프런트엔드 경로를 사용하고 원복하도록 변경했다.
- 실제 SignalHunter 진행도 파일을 만들거나 변경하지 않고 Temp 저장소로 검증했다. 모바일 실기기 테스트는 미실시.
