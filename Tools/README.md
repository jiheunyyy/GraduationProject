# 개발용 도구

`VerifySignalElements.Core/Runtime`은 방향별 상성, 빈 슬롯/무속성, 평균/가중 평균, 마지막 반올림, 공격 속성 재지정과 실제 보스/포획 전투 피해를 검사한다. SignalCore/SignalRuntime에 포함되며 임시 속성·장비만 사용한다.

`VerifySignalLootEquipment.Core/Runtime`은 드랍 추첨과 중복/저장 복구, 드랍→제작→장착→전투 능력치 흐름을 검증한다. SignalCore/SignalRuntime에 포함되며 슬롯·장비·드랍표는 임시 에셋만 사용한다.

`VerifySignalCrafting.Core/Runtime`은 제작 소유/비용/출력 수량, 저장 실패 시 무차감, 요청 중복 방지, 재접속 유지와 제작형 마법의 실제 전투 사용을 검증한다. SignalCore/SignalRuntime에 포함되며 사용자 진행도에는 소지품을 추가하지 않는다.

Signal Hunter 경제 검증은 `VerifySignalEconomy.Core`(AP·BP/골드 저장·이관·중복·복구·비용 데이터)와 `VerifySignalEconomy.Runtime`(실제 탐험/보스 시작·재도전·보상·UI)으로 실행한다. 각각 `SignalCore`/`SignalRuntime` 묶음에 포함되며 Temp 진행도를 사용한다.

게임 코드와 콘텐츠 데이터는 `Assets/_Project`에 있다. Tools는 Unity CLI로 명시적으로 실행하며 게임 빌드에는 포함되지 않는다. 공통 검증 준비·복구는 에디터 전용 `Assets/_Project/Engine/Editor/Verification/VerificationScope.cs` 하나를 사용한다.

| 폴더 | 용도 |
|---|---|
| `Verification` | 자동 판정·회귀 검증과 실행 목록 |
| `Review` | 화면 캡처·모델 미리보기·측정·에셋 사용 후보 조회 |
| `Setup` | 에셋 생성·수정·이관·앱 아이콘 적용 |
| `Export` | Blender·GLB·음원 변환 |

검증과 캡처는 성공·실패 후 시작 화면으로 돌아간다. 진행하던 라운드를 재개하는 도구는 아니다. 공통 Runtime 범위는 미리보기·정지 플래그·선택 보스·카메라 위치/각도 및 PC 시선 값을 복구하고, 임시 기록 저장소를 사용한다. 기록을 읽는 UI 캡처는 기존 저장소를 유지한다. 테스트별 추가 설정은 해당 검증의 정리 콜백으로 복구한다.

## 실행

프로젝트 루트에서 실행한다. Unity 에디터가 켜져 있고 Pipeline이 연결되어 있어야 한다.

```powershell
# 도구 전체 컴파일만 검사한다. Setup의 에셋 수정은 실행하지 않는다.
./Tools/Verification/RunVerification.ps1 -CompileAll

# 기본 규칙과 통합 데이터 검증 (Edit mode)
./Tools/Verification/RunVerification.ps1 -Suite Core
# Signal Hunter 전용 데이터·저장 검증 (Edit mode)
./Tools/Verification/RunVerification.ps1 -Suite SignalCore

# Play mode 회귀. 연속 실행과 역순 실행도 지원한다.
unity command set_autotick --enable true --format json
unity command editor_play --format json
./Tools/Verification/RunVerification.ps1 -Suite Runtime -Repeat 2
./Tools/Verification/RunVerification.ps1 -Suite Runtime -Reverse
./Tools/Verification/RunVerification.ps1 -Suite Tooling
./Tools/Verification/RunVerification.ps1 -Suite StateCleanup -Repeat 2
# SignalHunter_Main 씬에서 실행: 실제 모델·보상·횟수·메뉴 및 화면 캡처
./Tools/Verification/RunVerification.ps1 -Suite SignalRuntime -Repeat 2
unity command editor_stop --format json
```

Runner는 CLI 종료 코드와 바깥/안쪽 success를 모두 확인하고 첫 실패에서 멈춘다. 상세 결과는 `Logs/Verification/run-*.json`에 남긴다. Core/Runtime은 아래 통합 대상의 중점 회귀 묶음이며 모든 검증 파일을 자동 실행하는 목록은 아니다. 전체 개별 진입점은 [검증 목록](Verification/EntryPoints.md), 이전 명령 대응은 [이동·통합 표](Verification/Migration.md)를 참고한다. 일부 구형 도구의 결과는 개수 대신 항목별 bool/문자열로 반환한다.

## 기능별 개별 실행

파일명과 클래스명은 같다. 예를 들어:

```powershell
unity command run_script --file Tools/Verification/VerifyMonsterCombat.cs --entry VerifyMonsterCombat.HitAndMesh --format json
unity command run_script --file Tools/Verification/VerifyHuntModel.cs --entry VerifyHuntModel.Facing --format json
```

| 파일 | 개별 메서드 / 검증 내용 |
|---|---|
| `VerifyHuntModel` | `Core` 3개, `Target` 5개, `Facing` 11개, `Presentation` 12개. `Runtime`은 뒤의 세 가지를 순서대로 실행 |
| `VerifyMonsterCombat` | `Data` 12개, `HitAndMesh` 24개, `Validation` 23개. `Core`로 함께 실행. `Model` 8개, `MeshEntry` 4개, `ValidationEntry` 6개는 `Runtime`으로 함께 실행 |
| `VerifyPortrait` | `Run`: 얼굴 구도·원래 비율·기준점 추적·설정 복사 8개 |
| `VerifySensorOutput` | `Loop` 소리/재진입/정지, `Blink` 점유 표시. `Runtime`으로 함께 실행. 거리 입력은 현재 SensorRules에서 계산 |
| `VerifyAppLifecycle` | `Core` 정지 소유권, `Runtime` 준비/진단/정산/기록 저장 재시도/전투 환경 복구 |
| `VerifyFieldIsolation` | `Runtime`: 몬스터 설정 복사 격리, 스캔 근거·RGB, 높이 보정 초기화, 보드 리소스 해제 |
| `VerifyCoreRegression` | `Run`: 행동·자극·센서·색상·스캔·라운드·이벤트. 하위 실패를 모아서 AggregateException으로 전달 |
| `VerifyVerificationTools` | `Runtime`: 준비 중·전투 중 실패 이후 복구, 정리 콜백 실패 전파, 검증 실패와 정리 실패 동시 보고. `FailAfterSetup`은 CLI 실패 전달을 점검하기 위한 의도적 실패 진입점이며 정상 묶음에서 제외 |

`VerifyToolArchitecture.Core/Runtime`, `VerifySharedEncounters.Core/Runtime`은 설치·정지·환불·포획 후 전투를 검증한다. 휴대폰 미리보기 상태를 복원하며 같은 Play 세션에서 재실행할 수 있다.

`VerifyHandAndModelIsolation.Runtime`은 마스크 표시/제스처 입력 독립성과 비동기 결과, 기존 두더지 자세와 프리팹 Animator 진행/정지를 확인한다. `VerifyVoiceLifecycle.Runtime/Regression`은 음성 입력 수명과 설정 복구를 확인한다. Android 마이크/권한 창은 실기기 확인 대상이다.

`VerifyRuleConnections.Core/Regression/Runtime`은 바이옴 모양·몬스터 도망 수치·퀘스트·PC 입력을, `VerifyBiomeDataConnections.Run/Regression`은 장식 밀도/상한/간격과 기본 규칙·시각 배치를 확인한다.

`VerifyTouchAndParts.Core`, `VerifyPresentationData.Core`는 터치 영역·부위·그림자·전투 시간 경계를 검증한다. `VerifyObjectPresentationData.Run/Motions`는 오브젝트 연출 수치 연결과 사용·정지·소진·초기화 동작을 검증한다.

`VerifyRecordsInteraction.Runtime`, `VerifyResultAndCombo.Runtime`은 기록 UI 입력 차단, 결과 스크롤·안전 영역·콤보 길이 및 잘못된 전투 진입 시 상태 보존을 확인한다.

## 캡처와 에셋 수정

`ReviewOpening.Run`, `ReviewScanUi.Run` 등은 `Tools/Review`로 이동했다. UI 캡처는 공통 Capture로 프레임 진행을 확인하고 출력 폴더를 만든다. 에셋 후보 조회는 `Review/AuditUnusedAssets.Run`이며 자동 삭제하지 않는다.

아이콘은 먼저 `Review/RenderObjectPreviews.RenderIcon`으로 `Temp/AppIcon/app_icon.png`를 만든 뒤, 원하는 결과일 때 `Setup/ApplyAppIcon.Apply`로 프로젝트와 Android 아이콘 슬롯에 적용한다.

에셋 수정은 Edit mode에서만 실행한다:

- `Setup/RefreshPresentationAssets.MigrateHuntShadow`: 기존 그림자 지름 이관(재실행 시 중복 배율 없음).
- `Setup/RefreshPresentationAssets.SerializeBiomes/SerializeMonsters`: 바이옴/몬스터 에셋을 에디터 API로 재직렬화.
- `Setup/FitBucketFish.Apply/LayFishOnSide`: 먹이 배치/생선 프리팹 보정.
- `Assets/_Project/Engine/Editor/Setup/VerificationSettingsTools.SetSkipOpening/SaveSettings`: `GameSettings.asset` 명시 저장. 검증 진입점은 에셋을 저장하지 않는다.
- `Setup/ApplyArOcclusion.Apply`: AR 가림 설정 저장. 이후 `Verification/VerifyArOcclusion.Verify`로 실제 ARCameraBackground 캐싱을 검증.

`PrepareSounds.Apply/ApplyObjects`는 `ModelSources/Audio/OriginalEffects/`에서 음원을 읽어 `Assets/_Project/Engine/Audio/`를 구성한다. 원본 출처·라이선스는 ModelSources 문서를 참고한다.

Unity 메뉴용 규칙 검증은 `Assets/_Project/Engine/Editor/Verification`, 빌드 코드는 `Editor/Build`에 있다. 모바일 실기기 테스트와 APK 빌드는 이 검증 묶음에 포함하지 않는다. 이전 도구 이력은 [보관 문서](../Docs/Archive/AgentScripts-README-before-organization.md)에 남기며 그 문서의 과거 명령은 현재 경로와 다를 수 있다.

## 남은 상태 변경 검증의 복구 점검

키 입력을 시뮬레이션하는 검증(`VerifyRuleConnections.Runtime`, `VerifyRecordsInteraction.Runtime`)은 실행 동안 Input System의 `backgroundBehavior`를 `IgnoreFocus`, `editorInputBehaviorInPlayMode`를 `AllDeviceInputAlwaysGoesToGameView`로 바꾸고 finally에서 원복한다. Unity 창이 OS 전면에 없으면 Input System이 키보드 장치를 끄고 입력을 에디터로 돌리므로, 이 처리가 없으면 터미널에서 실행할 때 Enter가 게임에 도달하지 않아 실패한다(2026-11-09 확인).

`StateCleanup`은 설치 Preview/Run, 기기 조작, 보스 Runtime/MovingUi/Review, 바이옴 재시작, 마법 연출 연결, 음성 수명, 조명 보정/메인 광원, 모델 확인, DesktopBugSweep Preview/Run 및 규칙 연결·도구·포획 전투 Runtime의 17개 진입점을 실행한다. 상태를 바꾸고 정리하지 않던 경로에만 공통 Runtime 범위를 적용했다. 순수 계산 검증과 기존에 안전한 복구를 갖춘 검증은 유지했다.

- 미리보기·게임 정지·PC 시선·보스의 가상 pause/focus 상태·임시 기록 저장소는 원래 값으로 복구한다. 설치/철거 도구 상태는 종료 시 닫는다.
- 조명 검증은 실제 이전 품질과 enabled 값을 복구한다. 모델 검증은 `HuntSession`의 원래 enabled 값을 복구한다. 음성 및 마법 테스트용 객체는 초기화 전에 소유권을 등록한다.
- `VerifyInstallationFlow.Preview`의 정적 검사 목록을 매번 초기화한다. HUD 숨김은 도구 정지를 유지하고 명시적인 메뉴 닫기가 해제하는 현재 규칙을 검사한다.
- `VerifyEngineModels.Live`의 위치 비교는 보드 좌표로 수행하며 표면 높이는 몬스터 프로필에서 계산한다.
- `DesktopBugSweep.Run`은 실패를 AggregateException으로 전달한다. 랜덤 모델 구성의 자식 개수가 일정하다고 가정하지 않고 이전 객체의 제거와 새 배치의 일치를 검사한다.
- `VerifyRealtimeShadows.Run`은 렌더 도중 예외가 나도 기존 RenderTexture.active를 복구한다.

`VerifyVerificationTools.Runtime`은 원래 플래그가 false/true인 경우 모두에서 준비 중·전투 중 실패를 유도하고 복구를 확인한다. 실행 중인 라운드 자체를 되돌리는 기능은 아니며 종료 위치는 시작 화면이다.

보스 명중 검증은 현재 피격 메시를 갱신한 뒤 조준·공격 사이에 프레임을 넘기지 않는다. 움직이는 보스의 이전 위치를 조준해 간헐적으로 빗나가던 테스트 경쟁 조건을 제거했다.

`RunVerification.ps1`의 타임아웃 경고는 알림일 뿐이다. run_script는 시간 초과 작업을 중단시키지 않으며, Play 모드 재진입도 모든 작업의 종료를 보장하지 않는다. 의심되면 에디터를 재시작한다.


리뷰로 보관하는 화면은 [Docs/Images/Reviews](../Docs/Images/Reviews)에 저장합니다. 자동 검증에서 매번 만드는 임시 비교본은 `Temp`에 있습니다.

각 Android 빌드가 끝난 직후 아래 명령은 Unity 패킹 보고서에서 시그널 전용 연출 자산의 포함 여부를 검사합니다. 시그널 APK에서는 전체가, 두더지 몰이 APK에서는 0개가 검출돼야 통과합니다.

```powershell
unity command run_script --file Tools/Verification/VerifyPlayerPresentation.cs --entry VerifyPlayerPresentation.Run
```
