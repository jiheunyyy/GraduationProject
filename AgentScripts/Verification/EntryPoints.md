# 개별 검증 진입점

중점 회귀 묶음은 `RunVerification.ps1`에 명시되어 있다. 이 목록은 나머지 검증을 포함한 전체 탐색용 목록이다. 개별 실행의 Play/Edit 전제조건은 각 소스와 상위 README를 따른다. Setup/Review 도구는 자동 회귀 목록에서 제외한다.

| 파일 | public static 진입점 |
|---|---|
| [VerifySignalHandInput.cs](VerifySignalHandInput.cs) | `VerifySignalHandInput.Runtime` (SignalHunter_Main PC Play, 버튼/카메라 입력 전환·재도전 시 손 인식 복구) |
| [VerifySignalElements.cs](VerifySignalElements.cs) | `VerifySignalElements.Core`, `VerifySignalElements.Runtime` (SignalHunter_Main Play, 슬롯 평균/가중 평균·상성 피해·스냅샷) |
| [VerifySignalLootEquipment.cs](VerifySignalLootEquipment.cs) | `VerifySignalLootEquipment.Core`, `VerifySignalLootEquipment.Runtime` (SignalHunter_Main Play, 드랍·저장 복구·장착·실제 전투 능력치) |
| [VerifySignalCrafting.cs](VerifySignalCrafting.cs) | `VerifySignalCrafting.Core`, `VerifySignalCrafting.Runtime` (SignalHunter_Main Play, 제작·차감·저장 실패·마법 해금) |
| [VerifySignalEconomy.cs](VerifySignalEconomy.cs) | `VerifySignalEconomy.Core`, `VerifySignalEconomy.Runtime` (SignalHunter_Main Play, AP·BP/골드/비용, 임시 진행도) |
| [VerifySignalContentSchema.cs](VerifySignalContentSchema.cs) | `VerifySignalContentSchema.Core` (콘텐츠 스키마·저장 호환성) |
| [VerifySignalProgress.cs](VerifySignalProgress.cs) | `VerifySignalProgress.Core`, `VerifySignalProgress.Runtime` (SignalHunter_Main Play, 임시 진행도) |
| [VerifyGameSeparation.cs](VerifyGameSeparation.cs) | `VerifyGameSeparation.Core`, `VerifyGameSeparation.Runtime` (Runtime은 두 게임 씬 각각 실행) |
| [DesktopBugSweep.cs](DesktopBugSweep.cs) | `DesktopBugSweep.Preview`, `DesktopBugSweep.Run` |
| [VerifyAdaptiveLighting.cs](VerifyAdaptiveLighting.cs) | `VerifyAdaptiveLighting.Rules`, `VerifyAdaptiveLighting.Live` |
| [VerifyAppLifecycle.cs](VerifyAppLifecycle.cs) | `VerifyAppLifecycle.Core`, `VerifyAppLifecycle.Runtime` |
| [VerifyArOcclusion.cs](VerifyArOcclusion.cs) | `VerifyArOcclusion.Verify` |
| [VerifyARPrefabScripts.cs](VerifyARPrefabScripts.cs) | `VerifyARPrefabScripts.Run` |
| [VerifyAttackSpellAssets.cs](VerifyAttackSpellAssets.cs) | `VerifyAttackSpellAssets.Run` |
| [VerifyBiomeDataConnections.cs](VerifyBiomeDataConnections.cs) | `VerifyBiomeDataConnections.Run`, `VerifyBiomeDataConnections.Regression` |
| [VerifyBiomeRetry.cs](VerifyBiomeRetry.cs) | `VerifyBiomeRetry.Run` |
| [VerifyBossBattle.cs](VerifyBossBattle.cs) | `VerifyBossBattle.MovingUi`, `VerifyBossBattle.Review`, `VerifyBossBattle.Core`, `VerifyBossBattle.Runtime` |
| [VerifyCoreRegression.cs](VerifyCoreRegression.cs) | `VerifyCoreRegression.Run` |
| [VerifyDeviceControls.cs](VerifyDeviceControls.cs) | `VerifyDeviceControls.Run` |
| [VerifyFieldIsolation.cs](VerifyFieldIsolation.cs) | `VerifyFieldIsolation.Runtime` |
| [VerifyFieldMainLight.cs](VerifyFieldMainLight.cs) | `VerifyFieldMainLight.Live` |
| [VerifyFoodAndReaction.cs](VerifyFoodAndReaction.cs) | `VerifyFoodAndReaction.Run` |
| [VerifyGameplayData.cs](VerifyGameplayData.cs) | `VerifyGameplayData.Core`, `VerifyGameplayData.Runtime` |
| [VerifyHandAndModelIsolation.cs](VerifyHandAndModelIsolation.cs) | `VerifyHandAndModelIsolation.Runtime` |
| [VerifyHandForeground.cs](VerifyHandForeground.cs) | `VerifyHandForeground.Run` |
| [VerifyHandGestures.cs](VerifyHandGestures.cs) | `VerifyHandGestures.Run` |
| [VerifyHuntModel.cs](VerifyHuntModel.cs) | `VerifyHuntModel.Core`, `VerifyHuntModel.Target`, `VerifyHuntModel.Facing`, `VerifyHuntModel.Presentation`, `VerifyHuntModel.Runtime` |
| [VerifyInstallationFlow.cs](VerifyInstallationFlow.cs) | `VerifyInstallationFlow.Preview`, `VerifyInstallationFlow.Run` |
| [VerifyInventory.cs](VerifyInventory.cs) | `VerifyInventory.Run` |
| [VerifyMonsterCombat.cs](VerifyMonsterCombat.cs) | `VerifyMonsterCombat.Data`, `VerifyMonsterCombat.HitAndMesh`, `VerifyMonsterCombat.Validation`, `VerifyMonsterCombat.Model`, `VerifyMonsterCombat.MeshEntry`, `VerifyMonsterCombat.ValidationEntry`, `VerifyMonsterCombat.Core`, `VerifyMonsterCombat.Runtime` |
| [VerifyObjectPresentationData.cs](VerifyObjectPresentationData.cs) | `VerifyObjectPresentationData.Run`, `VerifyObjectPresentationData.Motions` |
| [VerifyPortrait.cs](VerifyPortrait.cs) | `VerifyPortrait.Run` |
| [VerifyPresentationData.cs](VerifyPresentationData.cs) | `VerifyPresentationData.Core` |
| [VerifyPrototypeModels.cs](VerifyPrototypeModels.cs) | `VerifyPrototypeModels.Live` |
| [VerifyRealtimeShadows.cs](VerifyRealtimeShadows.cs) | `VerifyRealtimeShadows.Run` |
| [VerifyRecordsInteraction.cs](VerifyRecordsInteraction.cs) | `VerifyRecordsInteraction.Runtime` |
| [VerifyResultAndCombo.cs](VerifyResultAndCombo.cs) | `VerifyResultAndCombo.Runtime` |
| [VerifyRuleConnections.cs](VerifyRuleConnections.cs) | `VerifyRuleConnections.Core`, `VerifyRuleConnections.Regression`, `VerifyRuleConnections.Runtime` |
| [VerifySensorOutput.cs](VerifySensorOutput.cs) | `VerifySensorOutput.Loop`, `VerifySensorOutput.Blink`, `VerifySensorOutput.Runtime` |
| [VerifySharedEncounters.cs](VerifySharedEncounters.cs) | `VerifySharedEncounters.Core`, `VerifySharedEncounters.Runtime` |
| [VerifyToolArchitecture.cs](VerifyToolArchitecture.cs) | `VerifyToolArchitecture.Core`, `VerifyToolArchitecture.Runtime` |
| [VerifyTouchAndParts.cs](VerifyTouchAndParts.cs) | `VerifyTouchAndParts.Core` |
| [VerifyVerificationTools.cs](VerifyVerificationTools.cs) | `VerifyVerificationTools.Runtime`, `VerifyVerificationTools.FailAfterSetup` |
| [VerifyVoiceLifecycle.cs](VerifyVoiceLifecycle.cs) | `VerifyVoiceLifecycle.Runtime`, `VerifyVoiceLifecycle.Regression` |

Signal Hunter 전용: `VerifyGameSeparation.Core/Runtime`, `VerifySignalProgress.Core/Runtime/Ui`, `VerifySignalContentSchema.Core`, `VerifySignalEconomy.Core/Runtime`, `VerifySignalCrafting.Core/Runtime`, `VerifySignalLootEquipment.Core/Runtime`, `VerifySignalElements.Core/Runtime`, `VerifySignalItems.Core/Runtime`(소모품 사용·시작 제작법·보스 단계 패턴·공격 연출). 실행 묶음은 `SignalCore`(Edit)와 `SignalRuntime`(SignalHunter_Main Play)이며, Ui는 `Temp/SignalHunterUi`에 화면을 캡처한다. Play를 구동하는 모든 Runtime 검증은 `VerificationScope`를 사용해야 한다(사용자 진행도 보호).

에디터 메뉴용 검증(각 파일의 MenuItem/Run 등 참조):

- [BehaviourVerification](../../Assets/_Project/Prototype/Editor/Verification/BehaviourVerification.cs)
- [BiomeVerification](../../Assets/_Project/Prototype/Editor/Verification/BiomeVerification.cs)
- [DepthVerification](../../Assets/_Project/Prototype/Editor/Verification/DepthVerification.cs)
- [EventVerification](../../Assets/_Project/Prototype/Editor/Verification/EventVerification.cs)
- [FieldPreparationVerification](../../Assets/_Project/Prototype/Editor/Verification/FieldPreparationVerification.cs)
- [FieldRenderingVerification](../../Assets/_Project/Prototype/Editor/Verification/FieldRenderingVerification.cs)
- [FloorColorVerification](../../Assets/_Project/Prototype/Editor/Verification/FloorColorVerification.cs)
- [FloorScanVerification](../../Assets/_Project/Prototype/Editor/Verification/FloorScanVerification.cs)
- [FloorStabilityVerification](../../Assets/_Project/Prototype/Editor/Verification/FloorStabilityVerification.cs)
- [HapticVerification](../../Assets/_Project/Prototype/Editor/Verification/HapticVerification.cs)
- [InstallationVerification](../../Assets/_Project/Prototype/Editor/Verification/InstallationVerification.cs)
- [InteractionVerification](../../Assets/_Project/Prototype/Editor/Verification/InteractionVerification.cs)
- [OpeningVerification](../../Assets/_Project/Prototype/Editor/Verification/OpeningVerification.cs)
- [PrototypeVerification](../../Assets/_Project/Prototype/Editor/Verification/PrototypeVerification.cs)
- [QuestVerification](../../Assets/_Project/Prototype/Editor/Verification/QuestVerification.cs)
- [RecordVerification](../../Assets/_Project/Prototype/Editor/Verification/RecordVerification.cs)
- [RoundVerification](../../Assets/_Project/Prototype/Editor/Verification/RoundVerification.cs)
- [SensorVerification](../../Assets/_Project/Prototype/Editor/Verification/SensorVerification.cs)
- [StimulusVerification](../../Assets/_Project/Prototype/Editor/Verification/StimulusVerification.cs)
- [TorchVerification](../../Assets/_Project/Prototype/Editor/Verification/TorchVerification.cs)
- [UiRefinementVerification](../../Assets/_Project/Prototype/Editor/Verification/UiRefinementVerification.cs)
- [VisualSpacingVerification](../../Assets/_Project/Prototype/Editor/Verification/VisualSpacingVerification.cs)
- [VoiceVerification](../../Assets/_Project/Prototype/Editor/Verification/VoiceVerification.cs)
