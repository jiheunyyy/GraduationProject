# 검증 도구 이동·통합

2026-11-06 정리. 데이터 에셋과 게임 동작은 변경하지 않는다. 기존 검증 조건은 유지하며 위임용 옛 파일은 남기지 않는다. 파일명은 새 클래스명과 같다.

| 기존 진입점 | 현재 진입점 |
|---|---|
| `VerifyHuntTarget.Core / Runtime` | `VerifyHuntModel.Core / Target` |
| `VerifyHuntFacing.Runtime` | `VerifyHuntModel.Facing` |
| `VerifyHuntPresentation.Runtime` | `VerifyHuntModel.Presentation` |
| `VerifyHuntPresentation.Migrate` | `Setup/RefreshPresentationAssets.MigrateHuntShadow` |
| `VerifyMonsterAssets.Core / Runtime` | `VerifyMonsterCombat.Data / Model` |
| `VerifyHitAndMesh.Run / Runtime` | `VerifyMonsterCombat.HitAndMesh / MeshEntry` |
| `VerifyPortraitAndMonsterValidation.Run` | `VerifyPortrait.Run (8개) + VerifyMonsterCombat.Validation (23개)` |
| `VerifyPortraitAndMonsterValidation.Runtime` | `VerifyMonsterCombat.ValidationEntry` |
| `VerifyPortraitAndMonsterValidation.Serialize` | `Setup/RefreshPresentationAssets.SerializeMonsters` |
| `VerifyBiomeDataConnections.Serialize` | `Setup/RefreshPresentationAssets.SerializeBiomes` |
| `VerifySensorLoop.Run / VerifySensorBlink.Run` | `VerifySensorOutput.Loop / Blink` |
| `VerifyArchitecture.Core / Runtime` | `VerifyAppLifecycle.Core / Runtime` |
| `VerifySecondArchitecture.Runtime` | `VerifyFieldIsolation.Runtime` |
| `VerifyFeedbackFixes.Run` | `VerifyCoreRegression.Run` |
| `ReviewObjectMotions.Verify` | `Verification/VerifyObjectPresentationData.Motions` |
| `ReviewObjectMotions.LayFishOnSide` | `Setup/FitBucketFish.LayFishOnSide` |
| `VerifyArOcclusion.Apply` | `Setup/ApplyArOcclusion.Apply` |
| `RenderObjectPreviews.RenderIcon` | `Review/RenderObjectPreviews.RenderIcon 후 Setup/ApplyAppIcon.Apply` |
| `OpeningVerification.SetSkip` | `Editor/Setup/VerificationSettingsTools.SetSkipOpening` |
| `FloorScanVerification.SaveSettings`, `TorchVerification.SaveSettings` | `Editor/Setup/VerificationSettingsTools.SaveSettings` |

`Review*`, `Render*`, `CompareObjectSizes`, `MeasureDecorations`, `AuditUnusedAssets`는 `Verification`에서 `Review`로 이동했다. `FitBucketFish`는 `Setup`으로 이동했다. 다른 메서드 이름은 유지한다.

센서 소리 검증의 히스테리시스·이탈·겹침 입력 거리는 오래된 1.1/1.3/0.4m 대신 현재 감지/해제 반경에서 계산한다. 이는 조건 삭제가 아니라 현재 규칙에 맞춘 테스트 입력 갱신이다.

2026-11-09: 검증 진입점은 `VerificationScope.Run/RunAsync` 공통 실행부를 사용한다. 검증 실패와 정리 실패가 동시에 나면 둘을 함께 `AggregateException`으로 보고하며, 첫 번째 내부 예외가 검증 실패다. `GameSettings.asset`을 저장하던 메서드 3개는 `Assets/_Project/Engine/Editor/Setup/VerificationSettingsTools`로 옮겼다. 검증 폴더의 어떤 진입점도 에셋을 저장하지 않는다.

2026-12-04: 검증 스크립트를 `Tools/Verification`에서 `Assets/_Project/Tests/Verification`으로 옮겨 테스트 어셈블리 `ArHunt.Tests`로 컴파일한다. 진입점 이름은 그대로다. 묶음은 테스트 클래스(`CoreTests`, `SignalCoreTests`, `RuntimeTests`, `SignalRuntimeTests`, `StateCleanupTests`, `ToolingTests`)가 되었고 `RunVerification.ps1 -Suite`가 그 클래스를 Test Runner로 실행한다. `run_script --file Tools/Verification/Verify*.cs` 형태의 예전 명령은 `RunEntry.cs`로 바꿔 쓴다. 러너의 `-Reverse`와 `-TimeoutMs`는 없어지고 `-TimeoutSeconds`가 생겼다.
