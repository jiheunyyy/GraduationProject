# 개발용 도구

앱에서 실행되는 기능 코드는 `Assets/_Project`에 있고, 이 폴더는 개발 중 명시적으로 실행하는 도구를 담습니다. 트랙 A/B 전용 도구와 일회성 모델 연결 도구는 2026-10-22 정리 때 삭제했습니다.

```text
AgentScripts/
├─ Setup/
│  ├─ PrepareSounds.cs               효과음 mp3를 게임용 wav로 변환 (음량 맞춤, 반복음 크로스페이드); ApplyObjects = 오브젝트·바이옴·신호음
│  ├─ ApplyInteractiveObjects.cs     터치 오브젝트 모델 → 프리팹(크기 규칙·URP 머티리얼)·정의 에셋 10종·바이옴 4종·설정 연결
│  └─ ApplyBiomeTextures.cs          바이옴 타일 텍스처 원본 → 256 px 반복 타일, 바이옴 정의에 연결
├─ Export/
│  ├─ ExportDirtHole.py              흙 굴 원본을 FBX로 내보내기 (Blender)
│  ├─ ConvertGlbToObj.py             poly.pizza GLB를 OBJ/MTL로 변환 (외부 라이브러리 없음, 정적 메시)
│  └─ ConvertFlacToWav.py            FLAC 효과음을 44.1 kHz 모노 WAV로 변환 (pip: soundfile, numpy)
├─ Verification/
│  ├─ VerifyPrototypeModels.cs       통합 프로토타입의 모델 연결 (Play)
│  └─ RenderObjectPreviews.cs        오브젝트 프리팹을 PNG로 렌더 (Temp/ObjectPreviews, Play 불필요); RenderIcon = 앱 아이콘
└─ README.md
```

각 C# 파일은 독립적으로 컴파일됩니다. 프로젝트 루트에서 unity-cli로 실행하며, `Assets` 밖에 있어 게임 빌드에 포함되지 않습니다. 규칙 검증과 APK 빌드는 `Assets/_Project/Prototype/Editor/`에 있습니다.

```powershell
unity command run_script --file AgentScripts/Setup/PrepareSounds.cs --entry PrepareSounds.Apply
unity command run_script --file AgentScripts/Setup/PrepareSounds.cs --entry PrepareSounds.ApplyObjects   # ModelSources/오브젝트/Sounds → Audio/Objects
unity command run_script --file AgentScripts/Setup/ApplyInteractiveObjects.cs --entry ApplyInteractiveObjects.Apply
unity command run_script --file AgentScripts/Setup/ApplyBiomeTextures.cs --entry ApplyBiomeTextures.Apply
unity command run_script --file AgentScripts/Verification/RenderObjectPreviews.cs --entry RenderObjectPreviews.Render
unity command run_script --file AgentScripts/Verification/RenderObjectPreviews.cs --entry RenderObjectPreviews.RenderIcon
python -I AgentScripts/Export/ConvertGlbToObj.py <glb 폴더> <출력 폴더>
# 통합 프로토타입 Play 중:
unity command run_script --file AgentScripts/Verification/VerifyPrototypeModels.cs --entry VerifyPrototypeModels.Live
blender --background --disable-autoexec --python AgentScripts/Export/ExportDirtHole.py
```

`PrepareSounds.Apply`는 프로젝트 루트의 `효과음` 폴더 mp3를 읽어 `Assets/_Project/Prototype/Audio`에 wav로 저장합니다.

`VerifyPrototypeModels.Live`는 Play 중 실제 모델, AR 크기, 덫 방향, 추적 상태와 재시작 정리를 확인합니다. 모델은 `Assets/_Project/Prototype/Models`에 있습니다.

`ExportDirtHole.py`는 `ModelSources/두더지굴/dirt--hole/source/Dirt_Hole.glb`의 빨간 테두리를 유지하고 중앙 흙을 8조각으로 나눠 FBX로 내보냅니다. 결과는 `Assets/_Project/Prototype/Models/DirtHole`에 저장됩니다.

## 빌드

```powershell
# Android 대상: Builds/Android/Prototype_Integrated.apk, 결과는 Builds/Android/Prototype_Integrated-build.txt
unity command eval "return MoleHunt.Prototype.Editor.PrototypeAndroidBuild.Begin();"
```

## 통합 프로토타입 검증 (`Assets/_Project/Prototype/Editor/`)

에디터 어셈블리에 들어 있어 `unity command eval`로 바로 실행합니다. Play가 필요 없는 규칙 검사:

```powershell
unity command eval "return MoleHunt.Prototype.Editor.VoiceVerification.Run();"      # 음성 단어 유사도 판정
unity command eval "return MoleHunt.Prototype.Editor.DepthVerification.Run();"      # 깊이 좌표·높이 지도 변화 감지·장애물 승인
unity command eval "return MoleHunt.Prototype.Editor.FloorScanVerification.Run();"  # 바닥 격자·색 분류·굴 배치
unity command eval "return MoleHunt.Prototype.Editor.HapticVerification.Run();"     # 재질 패턴·거리 음량·진동 세기
unity command eval "return MoleHunt.Prototype.Editor.BehaviourVerification.Run();"  # 두더지 행동
unity command eval "return MoleHunt.Prototype.Editor.RoundVerification.Run();"      # 한 판 흐름
unity command eval "return MoleHunt.Prototype.Editor.TorchVerification.Run();"      # 빛 만회·손전등
unity command eval "return MoleHunt.Prototype.Editor.PrototypeVerification.Rules();"
unity command eval "return MoleHunt.Prototype.Editor.PrototypeVerification.Scene();" # Play 종료 상태
```

Play 중 검사(통합 씬): `VoiceVerification.Live()`, `HapticVerification.Live()`, `HapticVerification.BeginLiveDistance()` 후 `LiveDistanceStatus`, `PrototypeVerification.BeginLive()` 후 `LiveStatus()`, `DepthVerification.BeginLive()` 후 `LiveStatus`, `FloorScanVerification.BeginLive()` 후 `Status`, `OpeningVerification.CheckSkip()`. `PrototypeVerification.PhonePlayPreview()`는 휴대폰 플레이 화면을 디버그 표시와 함께 멈춰 보여 주는 촬영용 도구입니다.

## 에디터 멈춤 복구 기록

2026-10-05: `unity open`으로 실행하면 `Hold on` 및 Hub IPC 시간 초과가 반복되었습니다. 같은 Unity 6000.6.4f1 실행 파일을 Hub 옵션 없이 직접 열었을 때 에디터와 unity-cli 명령이 정상 동작했습니다. 정확한 근본 원인은 미확정입니다.

같은 증상이 다시 발생하면 저장하지 않은 작업을 확인한 후 Unity를 종료하고, 아래처럼 직접 실행할 수 있습니다. 이미 프로젝트가 열려 있을 때 중복 실행하지 마세요.

```powershell
Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe' -ArgumentList @('-projectPath', 'C:/GraduationProject') -WindowStyle Normal
```

## 음성 인식 모델 (Vosk)

음성 인식은 Vosk(Apache 2.0) 오프라인 엔진을 쓰며, 한국어 모델 zip은 용량(83 MB) 때문에 git에 넣지 않습니다. 새로 받은 체크아웃에서는 아래 파일을 내려받아 그대로 두면 됩니다(앱이 첫 실행 때 풀어서 씁니다).

```text
https://alphacephei.com/vosk/models/vosk-model-small-ko-0.22.zip  →  Assets/StreamingAssets/vosk-model-small-ko-0.22.zip
```

Android 의존성(`com.alphacephei:vosk-android`, JNA)은 `Assets/Plugins/Android/mainTemplate.gradle`에 있습니다.
