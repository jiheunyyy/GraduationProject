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
