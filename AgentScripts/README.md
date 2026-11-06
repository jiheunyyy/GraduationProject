# 개발용 도구

게임 코드는 `Assets/_Project`에 있습니다. 이 폴더의 도구는 프로젝트 루트에서 명시적으로 실행하며 게임 빌드에는 포함되지 않습니다.

| 폴더 | 용도 |
|---|---|
| `Setup` | 원본 음원 변환·모델/바이옴 에셋 구성 |
| `Export` | Blender·GLB·음원 변환 스크립트 |
| `Verification` | 현재 기능의 검증·시각 확인 도구 |

삭제된 Track A/B 도구와 적용이 끝난 일회성 마이그레이션은 정리했습니다. 과거 문서의 해당 명령은 현재 실행할 수 없습니다.

사용되지 않는 에셋의 후보를 조회하려면 `AuditUnusedAssets.Run`을 사용합니다. 이 도구는 삭제하지 않으며, Resources·동적 로딩·프로젝트 설정·원본 변환 경로를 별도로 확인해야 합니다.

```powershell
unity command run_script --file AgentScripts/Setup/PrepareSounds.cs --entry PrepareSounds.Apply
unity command run_script --file AgentScripts/Setup/PrepareSounds.cs --entry PrepareSounds.ApplyObjects
unity command run_script --file AgentScripts/Verification/VerifySharedEncounters.cs --entry VerifySharedEncounters.Core
unity command run_script --file AgentScripts/Verification/VerifyMonsterAssets.cs --entry VerifyMonsterAssets.Core
```

`PrepareSounds.Apply`의 원본은 `ModelSources/Audio/OriginalEffects/`, 결과는 `Assets/_Project/Prototype/Audio/`입니다. 다른 원본의 출처·라이선스는 ModelSources 문서에 있습니다.

Unity 메뉴용 규칙 검증은 `Assets/_Project/Prototype/Editor/Verification`, 빌드 코드는 `Editor/Build`에 있습니다. Android 빌드 출력은 `Builds/Android/Prototype_Integrated.apk`입니다. 이미지·로그는 프로젝트 루트 `Builds/Reviews` 또는 `Logs`에 저장하고 Assets 안에 만들지 않습니다.

자세한 이전 명령·검증 기록은 [도구 이력](../Docs/Prototype/Archive/AgentScripts-README-before-organization.md), 현재 게임 구조는 [문서 목록](../Docs/Prototype/README.md)을 참고하세요.

`VerifySecondArchitecture.Runtime`는 Play 모드에서 실행한다. 몬스터 설정 복사본 격리, 스캔 셀 근거·RGB 처리·어두움 안내, 높이 보정 근거 초기화, 스캔 점·설치 미리보기와 메시/재질 해제를 검증한다.

```powershell
unity command run_script --file AgentScripts/Verification/VerifySecondArchitecture.cs --entry VerifySecondArchitecture.Runtime --format json
```

`VerifyToolArchitecture.Core` / `.Runtime`는 요청별 승인·거절·취소, 확정 필드 재시도, UI/깊이 입력과 독립적인 도구 정지, 입력 환불과 대기 중 설치 취소를 검증한다. Runtime은 Play 모드에서 실행한다.

Runtime은 휴대폰 미리보기를 직접 켜고 새 라운드의 HUD가 실제 그려진 뒤에도 인벤토리와 정지 시간이 유지되는지 확인한다. 미리보기 값은 종료·실패 시 원래 값으로 복구한다. `VerifySharedEncounters.Runtime` 역시 미리보기를 복구하며, 두 검증은 같은 Play 세션에서 순서를 바꾸거나 반복 실행할 수 있다.

```powershell
unity command run_script --file AgentScripts/Verification/VerifyToolArchitecture.cs --entry VerifyToolArchitecture.Core --format json
unity command run_script --file AgentScripts/Verification/VerifyToolArchitecture.cs --entry VerifyToolArchitecture.Runtime --format json
```

`VerifyHandAndModelIsolation.Runtime`는 Play 모드에서 손 가림과 콤보 초기화의 독립성, 초기화 전 비동기 결과·만료된 영상 거부, 두더지 자세 호환성, 프리팹 Animator의 전투 틱 진행·정지를 검증한다.

```powershell
unity command run_script --file AgentScripts/Verification/VerifyHandAndModelIsolation.cs --entry VerifyHandAndModelIsolation.Runtime --format json
```

`VerifyRuleConnections`는 밝기와 무관한 바이옴 선택·최소 폭·모양의 실제 생성 반영, 몬스터 도망 수치 연결, 미지원 퀘스트 거부, PC 입력 라우팅을 검증한다. `Regression`은 기존 바이옴·퀘스트·행동·자극·필드 준비 검증을 함께 실행한다. `Runtime`은 Play 모드에서 임시 키보드를 만들어 시작·재시작·진단 전환과 정지 중 차단을 검증하고 제거한다.

```powershell
unity command run_script --file AgentScripts/Verification/VerifyRuleConnections.cs --entry VerifyRuleConnections.Core --format json
unity command run_script --file AgentScripts/Verification/VerifyRuleConnections.cs --entry VerifyRuleConnections.Regression --format json
unity command run_script --file AgentScripts/Verification/VerifyRuleConnections.cs --entry VerifyRuleConnections.Runtime --format json
```

`VerifyTouchAndParts.Core`는 자동/수동 터치 영역, 회전·크기·모델 피벗, 가장자리 명중·바깥 미스, 몸통 전용 몬스터와 머리 분할·부위 검증을 확인한다. `VerifySensorBlink.Run`은 Play 모드에서 센서 깜빡임·이탈·재진입을 확인한다.

```powershell
unity command run_script --file AgentScripts/Verification/VerifyTouchAndParts.cs --entry VerifyTouchAndParts.Core --format json
unity command run_script --file AgentScripts/Verification/VerifySensorBlink.cs --entry VerifySensorBlink.Run --format json
```

`VerifyRecordsInteraction.Runtime`은 Play 모드에서 임시 기록 저장소와 키보드로 기록 화면의 단축키·이동 차단 및 닫기 후 복귀, 확장된 굴 개수 탭·과거 기록 유지·설정 축소를 검증한다. 종료 시 저장소·굴 개수 설정·입력 장치를 복구하며 같은 세션에서 반복 실행할 수 있다.

```powershell
unity command run_script --file AgentScripts/Verification/VerifyRecordsInteraction.cs --entry VerifyRecordsInteraction.Runtime --format json
```

`Verification/VerifyPresentationData.cs` → `VerifyPresentationData.Core`: 전투 시간 경계/비정상값, 실제 턴별 시간 적용, 모델 기반 및 수동 접지 그림자, 기존 오브젝트 볼륨 기본값 검증(32개). `VerifyTouchAndParts.Core`와 함께 실행한다.

`Verification/VerifyResultAndCombo.cs` → `VerifyResultAndCombo.Runtime`: Play 모드에서 긴 결과 목록·드래그·라운드 초기화, 안전 영역 내 버튼 배치, 마법 길이/입력 한도 호환성과 전투 진입 실패 시 상태 보존 검증(20개). 긴 결과 화면 캡처는 `Temp/ResultCombo/long-results.png`.

`VerifyToolArchitecture.Core`는 설치 재열기 캐시 회귀 검증 9개를 포함해 21개를 검증한다(장애물/센서 재열기, 미측정과 null 결과 구분, 동일 프레임 재사용, 깊이 갱신 후 복구). Runtime 검증은 19개.

`Verification/VerifyVoiceLifecycle.cs`: `Runtime`은 반복 비활성화/재활성화·GameObject 재활성화·백그라운드 복귀 23개, `Regression`은 기존 음성 규칙 12개와 실시간 시뮬레이션 14개를 실행한다. Regression은 저장된 음성 문구 설정을 복원한다. Android 실제 마이크/권한 창은 실기기 검증 대상이다.

`VerifyBiomeDataConnections.Run`: 장식 밀도/상한/간격/모델 간 여유 변경이 실제 생성 결과에 반영되는지와 페이드 셰이더·배치 시도 설정 연결 검증 11개. `Regression`: 기본 규칙 41개 + 시각 배치 525개. `Serialize`: 에디터 API로 바이옴/설정 에셋을 재직렬화한다. `VerifyHandAndModelIsolation.Runtime`은 가림 옵션을 끈 상태의 제스처 입력과 재활성화를 포함해 21개를 검증한다.

`Verification/VerifyHuntFacing.cs` → `VerifyHuntFacing.Runtime`: 실제 BoardView 갱신 중 회전 누적, 기본/비영점 modelEuler 보정 보존, 지하 숨김/재등장/배치 초기화 검증 11개. `VerifyHuntTarget.Runtime`(5개)와 `VerifyHandAndModelIsolation.Runtime`(21개)로 모델 교체 및 전투 애니메이션 회귀를 함께 확인한다.

`VerifyHuntPresentation.Runtime`: Play 모드에서 그림자 실제 지름과 모델 크기의 독립성, 덫 기준 크기·위치·회전, 유인 소리 볼륨 적용 검증 12개. `Migrate`는 기존 `moleVisualDiameter` 저장값에 종전 배율 1.2를 적용해 실제 그림자 지름으로 이관한다. 재실행 시 이관 완료 에셋은 다시 곱하지 않는다.

`VerifyPortraitAndMonsterValidation.Run`: 얼굴 구도·기준점 추적·원래 스케일·설정 복사, 움직임/공격 수치 검증 및 큰 방향 가중치 추첨 31개. `Runtime`: 잘못된 설정으로 진입 실패 시 상태 보존, 정상 시작·재시작·종료 6개(연속 실행 가능). `Serialize`: MonsterDefinition에 초상화 기본 설정을 에디터 API로 직렬화한다. `VerifyMonsterAssets.Core` 12개와 `Runtime` 8개로 기존 데이터 연결을 회귀 검증한다.

`VerifyHitAndMesh.Run`: 0/반올림 0/정상 피해의 명중 표시와 공격 차단, 빗나감, 거부된 공격의 결과 보존, 일반/스킨 모델의 누락·빈 메시·삼각형 없는 메시·정상 메시 검증 24개. `Runtime`: 잘못된 메시의 전투 진입 상태 보존과 정상 시작·재시작·종료 4개. 동일 Play 세션에서 반복 실행 가능하다.
