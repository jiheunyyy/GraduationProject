# 개별 검증 진입점

중점 회귀 묶음은 `Assets/_Project/Tests`의 테스트 클래스(`EditModeTests.cs`, `PlayModeTests.cs`)에 명시되어 있고 `RunVerification.ps1 -Suite`로 실행한다. 묶음에 없는 진입점은 `RunEntry.cs`로 실행한다. 이 목록은 나머지 검증을 포함한 전체 탐색용 목록이다. 개별 실행의 Play/Edit 전제조건은 각 소스와 상위 README를 따른다. Setup/Review 도구는 자동 회귀 목록에서 제외한다.

| 파일 | public static 진입점 |
|---|---|
| [VerifySignalHandInput.cs](../../Assets/_Project/Tests/Verification/VerifySignalHandInput.cs) | `VerifySignalHandInput.Runtime` (SignalHunter_Main PC Play, 버튼/카메라 입력 전환·재도전 시 손 인식 복구) |
| [VerifySignalElements.cs](../../Assets/_Project/Tests/Verification/VerifySignalElements.cs) | `VerifySignalElements.Core`, `VerifySignalElements.Runtime` (SignalHunter_Main Play, 슬롯 평균/가중 평균·상성 피해·스냅샷) |
| [VerifySignalLootEquipment.cs](../../Assets/_Project/Tests/Verification/VerifySignalLootEquipment.cs) | `VerifySignalLootEquipment.Core`, `VerifySignalLootEquipment.Runtime` (SignalHunter_Main Play, 드랍·저장 복구·장착·실제 전투 능력치) |
| [VerifySignalCrafting.cs](../../Assets/_Project/Tests/Verification/VerifySignalCrafting.cs) | `VerifySignalCrafting.Core`, `VerifySignalCrafting.Runtime` (SignalHunter_Main Play, 제작·차감·저장 실패·마법 해금) |
| [VerifySignalEconomy.cs](../../Assets/_Project/Tests/Verification/VerifySignalEconomy.cs) | `VerifySignalEconomy.Core`, `VerifySignalEconomy.Runtime` (SignalHunter_Main Play, AP·BP/골드/비용, 임시 진행도) |
| [VerifySignalContentSchema.cs](../../Assets/_Project/Tests/Verification/VerifySignalContentSchema.cs) | `VerifySignalContentSchema.Core` (콘텐츠 스키마·저장 호환성) |
| [VerifySignalProgress.cs](../../Assets/_Project/Tests/Verification/VerifySignalProgress.cs) | `VerifySignalProgress.Core`, `VerifySignalProgress.Runtime` (SignalHunter_Main Play, 임시 진행도) |
| [VerifyGameSeparation.cs](../../Assets/_Project/Tests/Verification/VerifyGameSeparation.cs) | `VerifyGameSeparation.Core`, `VerifyGameSeparation.Runtime` (Runtime은 두 게임 씬 각각 실행) |
| [DesktopBugSweep.cs](../../Assets/_Project/Tests/Verification/DesktopBugSweep.cs) | `DesktopBugSweep.Preview`, `DesktopBugSweep.Run` |
| [VerifyAdaptiveLighting.cs](../../Assets/_Project/Tests/Verification/VerifyAdaptiveLighting.cs) | `VerifyAdaptiveLighting.Rules`, `VerifyAdaptiveLighting.Live` |
| [VerifyAppLifecycle.cs](../../Assets/_Project/Tests/Verification/VerifyAppLifecycle.cs) | `VerifyAppLifecycle.Core`, `VerifyAppLifecycle.Runtime` |
| [VerifyArOcclusion.cs](../../Assets/_Project/Tests/Verification/VerifyArOcclusion.cs) | `VerifyArOcclusion.Verify` |
| [VerifyARPrefabScripts.cs](../../Assets/_Project/Tests/Verification/VerifyARPrefabScripts.cs) | `VerifyARPrefabScripts.Run` |
| [VerifyAttackSpellAssets.cs](../../Assets/_Project/Tests/Verification/VerifyAttackSpellAssets.cs) | `VerifyAttackSpellAssets.Run` |
| [VerifyBiomeDataConnections.cs](../../Assets/_Project/Tests/Verification/VerifyBiomeDataConnections.cs) | `VerifyBiomeDataConnections.Run`, `VerifyBiomeDataConnections.Regression` |
| [VerifyBiomeRetry.cs](../../Assets/_Project/Tests/Verification/VerifyBiomeRetry.cs) | `VerifyBiomeRetry.Run` |
| [VerifyBossBattle.cs](../../Assets/_Project/Tests/Verification/VerifyBossBattle.cs) | `VerifyBossBattle.MovingUi`, `VerifyBossBattle.Review`, `VerifyBossBattle.Core`, `VerifyBossBattle.Runtime` |
| [VerifyCoreLayering.cs](../../Assets/_Project/Tests/Verification/VerifyCoreLayering.cs) | `VerifyCoreLayering.Core` (Core 어셈블리에 씬·에셋 타입이 없는지, 게임의 바이옴·오브젝트 에셋이 엔진의 에셋 타입인지) |
| [VerifyCoreRegression.cs](../../Assets/_Project/Tests/Verification/VerifyCoreRegression.cs) | `VerifyCoreRegression.Run` |
| [VerifyDeviceControls.cs](../../Assets/_Project/Tests/Verification/VerifyDeviceControls.cs) | `VerifyDeviceControls.Run` |
| [VerifyFieldIsolation.cs](../../Assets/_Project/Tests/Verification/VerifyFieldIsolation.cs) | `VerifyFieldIsolation.Runtime` |
| [VerifyFieldMainLight.cs](../../Assets/_Project/Tests/Verification/VerifyFieldMainLight.cs) | `VerifyFieldMainLight.Live` |
| [VerifyFoodAndReaction.cs](../../Assets/_Project/Tests/Verification/VerifyFoodAndReaction.cs) | `VerifyFoodAndReaction.Run` |
| [VerifyGameplayData.cs](../../Assets/_Project/Tests/Verification/VerifyGameplayData.cs) | `VerifyGameplayData.Core`, `VerifyGameplayData.Runtime` |
| [VerifyHandAndModelIsolation.cs](../../Assets/_Project/Tests/Verification/VerifyHandAndModelIsolation.cs) | `VerifyHandAndModelIsolation.Runtime` |
| [VerifyHandForeground.cs](../../Assets/_Project/Tests/Verification/VerifyHandForeground.cs) | `VerifyHandForeground.Run` |
| [VerifyHandGestures.cs](../../Assets/_Project/Tests/Verification/VerifyHandGestures.cs) | `VerifyHandGestures.Run` |
| [VerifyHuntModel.cs](../../Assets/_Project/Tests/Verification/VerifyHuntModel.cs) | `VerifyHuntModel.Core`, `VerifyHuntModel.Target`, `VerifyHuntModel.Facing`, `VerifyHuntModel.Presentation`, `VerifyHuntModel.Runtime` |
| [VerifyInstallationFlow.cs](../../Assets/_Project/Tests/Verification/VerifyInstallationFlow.cs) | `VerifyInstallationFlow.Preview`, `VerifyInstallationFlow.Run` |
| [VerifyInventory.cs](../../Assets/_Project/Tests/Verification/VerifyInventory.cs) | `VerifyInventory.Run` |
| [VerifyMonsterCombat.cs](../../Assets/_Project/Tests/Verification/VerifyMonsterCombat.cs) | `VerifyMonsterCombat.Data`, `VerifyMonsterCombat.HitAndMesh`, `VerifyMonsterCombat.Validation`, `VerifyMonsterCombat.Model`, `VerifyMonsterCombat.MeshEntry`, `VerifyMonsterCombat.ValidationEntry`, `VerifyMonsterCombat.Core`, `VerifyMonsterCombat.Runtime` |
| [VerifyObjectPresentationData.cs](../../Assets/_Project/Tests/Verification/VerifyObjectPresentationData.cs) | `VerifyObjectPresentationData.Run`, `VerifyObjectPresentationData.Motions` |
| [VerifyPortrait.cs](../../Assets/_Project/Tests/Verification/VerifyPortrait.cs) | `VerifyPortrait.Run` |
| [VerifyPresentationData.cs](../../Assets/_Project/Tests/Verification/VerifyPresentationData.cs) | `VerifyPresentationData.Core` |
| [VerifyEngineModels.cs](../../Assets/_Project/Tests/Verification/VerifyEngineModels.cs) | `VerifyEngineModels.Live` |
| [VerifyRealtimeShadows.cs](../../Assets/_Project/Tests/Verification/VerifyRealtimeShadows.cs) | `VerifyRealtimeShadows.Run` |
| [VerifyRecordsInteraction.cs](../../Assets/_Project/Tests/Verification/VerifyRecordsInteraction.cs) | `VerifyRecordsInteraction.Runtime` |
| [VerifyResultAndCombo.cs](../../Assets/_Project/Tests/Verification/VerifyResultAndCombo.cs) | `VerifyResultAndCombo.Runtime` |
| [VerifyRuleConnections.cs](../../Assets/_Project/Tests/Verification/VerifyRuleConnections.cs) | `VerifyRuleConnections.Core`, `VerifyRuleConnections.Regression`, `VerifyRuleConnections.Runtime` |
| [VerifySensorOutput.cs](../../Assets/_Project/Tests/Verification/VerifySensorOutput.cs) | `VerifySensorOutput.Loop`, `VerifySensorOutput.Blink`, `VerifySensorOutput.Runtime` |
| [VerifySharedEncounters.cs](../../Assets/_Project/Tests/Verification/VerifySharedEncounters.cs) | `VerifySharedEncounters.Core`, `VerifySharedEncounters.Runtime` |
| [VerifyToolArchitecture.cs](../../Assets/_Project/Tests/Verification/VerifyToolArchitecture.cs) | `VerifyToolArchitecture.Core`, `VerifyToolArchitecture.Runtime` |
| [VerifyTouchAndParts.cs](../../Assets/_Project/Tests/Verification/VerifyTouchAndParts.cs) | `VerifyTouchAndParts.Core` |
| [VerifyVerificationTools.cs](../../Assets/_Project/Tests/Verification/VerifyVerificationTools.cs) | `VerifyVerificationTools.Runtime`, `VerifyVerificationTools.FailAfterSetup` |
| [VerifyVoiceLifecycle.cs](../../Assets/_Project/Tests/Verification/VerifyVoiceLifecycle.cs) | `VerifyVoiceLifecycle.Runtime`, `VerifyVoiceLifecycle.Regression` |

Signal Hunter 전용: `VerifyGameSeparation.Core/Runtime`, `VerifySignalProgress.Core/Runtime/Ui`, `VerifySignalContentSchema.Core`, `VerifySignalEconomy.Core/Runtime`, `VerifySignalCrafting.Core/Runtime`, `VerifySignalLootEquipment.Core/Runtime`, `VerifySignalElements.Core/Runtime`, `VerifySignalItems.Core/Runtime`(소모품 사용·시작 제작법·보스 단계 패턴·공격 연출). 실행 묶음은 `SignalCore`(Edit)와 `SignalRuntime`(SignalHunter_Main Play)이며, Ui는 `Temp/SignalHunterUi`에 화면을 캡처한다. Play를 구동하는 모든 Runtime 검증은 `VerificationScope`를 사용해야 한다(사용자 진행도 보호).

에디터 메뉴용 검증(각 파일의 MenuItem/Run 등 참조):

- [BehaviourVerification](../../Assets/_Project/Engine/Editor/Verification/BehaviourVerification.cs)
- [BiomeVerification](../../Assets/_Project/Engine/Editor/Verification/BiomeVerification.cs)
- [DepthVerification](../../Assets/_Project/Engine/Editor/Verification/DepthVerification.cs)
- [EventVerification](../../Assets/_Project/Engine/Editor/Verification/EventVerification.cs)
- [FieldPreparationVerification](../../Assets/_Project/Engine/Editor/Verification/FieldPreparationVerification.cs)
- [FieldRenderingVerification](../../Assets/_Project/Engine/Editor/Verification/FieldRenderingVerification.cs)
- [FloorColorVerification](../../Assets/_Project/Engine/Editor/Verification/FloorColorVerification.cs)
- [FloorScanVerification](../../Assets/_Project/Engine/Editor/Verification/FloorScanVerification.cs)
- [FloorStabilityVerification](../../Assets/_Project/Engine/Editor/Verification/FloorStabilityVerification.cs)
- [HapticVerification](../../Assets/_Project/Engine/Editor/Verification/HapticVerification.cs)
- [InstallationVerification](../../Assets/_Project/Engine/Editor/Verification/InstallationVerification.cs)
- [InteractionVerification](../../Assets/_Project/Engine/Editor/Verification/InteractionVerification.cs)
- [OpeningVerification](../../Assets/_Project/Engine/Editor/Verification/OpeningVerification.cs)
- [FoundationVerification](../../Assets/_Project/Engine/Editor/Verification/FoundationVerification.cs)
- [QuestVerification](../../Assets/_Project/Engine/Editor/Verification/QuestVerification.cs)
- [RecordVerification](../../Assets/_Project/Engine/Editor/Verification/RecordVerification.cs)
- [RoundVerification](../../Assets/_Project/Engine/Editor/Verification/RoundVerification.cs)
- [SensorVerification](../../Assets/_Project/Engine/Editor/Verification/SensorVerification.cs)
- [StimulusVerification](../../Assets/_Project/Engine/Editor/Verification/StimulusVerification.cs)
- [TorchVerification](../../Assets/_Project/Engine/Editor/Verification/TorchVerification.cs)
- [UiRefinementVerification](../../Assets/_Project/Engine/Editor/Verification/UiRefinementVerification.cs)
- [VisualSpacingVerification](../../Assets/_Project/Engine/Editor/Verification/VisualSpacingVerification.cs)
- [VoiceVerification](../../Assets/_Project/Engine/Editor/Verification/VoiceVerification.cs)
