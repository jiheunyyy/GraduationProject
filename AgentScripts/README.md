# 개발용 도구

게임을 구성하는 도구를 역할별로 분리했습니다. 앱에서 실행되는 기능 코드는 `Assets/_Project`에 있고, 이 폴더는 개발 중 명시적으로 실행하는 도구를 담습니다.

```text
AgentScripts/
├─ Setup/                           씬 생성·모델 적용 (Play 종료 상태에서 실행)
│  ├─ SetupMoleDemos.cs              트랙 A/B 씬 생성·기본 설정, 트랙 B 진동 설정(ConfigureTrackBHaptics)
│  ├─ ApplyMoleCharacter.cs          리깅 두더지 모델 연결 (트랙 A)
│  ├─ ApplyDirtBurrows.cs            빨간 테두리 흙 굴 연결 (트랙 A)
│  ├─ ApplyWoodenTrap.cs             나무 덫 모델 추출·연결 (트랙 A)
│  └─ ApplyPrototypeModels.cs        두더지·굴·덫 프리팹을 통합 프로토타입에 연결
├─ Export/                          외부 모델 변환 (Blender)
│  └─ ExportDirtHole.py             흙 굴 원본을 FBX로 내보내기
├─ Verification/                    트랙 A·B와 모델 연결 검사
│  ├─ VerifyTrackAGame.cs           트랙 A 규칙·경로 탐색·장애물·씬 연결
│  ├─ VerifyMoleCharacter.cs        두더지 리깅·시선·팔 동작
│  ├─ VerifyBurrowsAndTrap.cs       흙 굴 등장·퇴장과 나무 덫 배치·방향·간격·만료
│  ├─ VerifyPrototypeModels.cs      통합 프로토타입의 모델 연결 (Play)
│  └─ VerifyAudioHaptics.cs         두 트랙 음향·AR 배치·진동 연동
├─ Build/
│  └─ BuildDemos.cs                 트랙 A Windows / 트랙 B Android 빌드
└─ README.md                        실행 방법과 설명
```

각 C# 파일은 다른 개발용 스크립트를 먼저 실행하지 않아도 독립적으로 컴파일할 수 있습니다. 프로젝트 루트에서 unity-cli로 실행하며, `Assets` 밖에 있어 게임 빌드에 포함되지 않습니다.

**통합 프로토타입의 규칙·실행 검증과 APK 빌드는 여기 없고 `Assets/_Project/Prototype/Editor/`에 있습니다** (아래 "통합 프로토타입 검증" 참고). 이 폴더에는 트랙 A·B와 모델 적용 도구만 둡니다.

트랙 A는 Windows 플랫폼으로 전환한 뒤 `BuildDemos.TrackAWindows`를 실행하면 `Builds/Windows/TrackA.exe`가 생성됩니다. 배포할 때는 실행 파일과 데이터·라이브러리를 함께 압축합니다. 트랙 B는 Android 플랫폼에서 `BuildDemos.TrackBAndroid`를 실행하며, `Builds/Android/TrackB_ARSound.apk` 한 파일로 배포합니다.

```powershell
unity command run_script --file AgentScripts/Setup/SetupMoleDemos.cs --entry SetupMoleDemos.Apply
unity command run_script --file AgentScripts/Setup/SetupMoleDemos.cs --entry SetupMoleDemos.ApplySphere
unity command run_script --file AgentScripts/Verification/VerifyTrackAGame.cs --entry VerifyTrackAGame.Rules
unity command run_script --file AgentScripts/Verification/VerifyTrackAGame.cs --entry VerifyTrackAGame.Scenes
unity command run_script --file AgentScripts/Verification/VerifyAudioHaptics.cs --entry VerifyAudioHaptics.Scenes
unity command run_script --file AgentScripts/Verification/VerifyAudioHaptics.cs --entry VerifyAudioHaptics.Rules
```

`SetupMoleDemos.Apply`는 없는 씬을 생성하고 기본 설정까지 한 번에 적용합니다. 기존 트랙 A에서는 누락된 외형과 장애물 재질만 보완하며, 연결된 외형·사용자 재질·랜덤 배치 설정은 유지합니다. 기존 트랙 B 씬은 그대로 사용합니다. 수정할 씬에 저장하지 않은 변경사항이 있으면 중단합니다. 규칙 검사는 Play 중이 아니어도 실행할 수 있고, 씬 연결 검사는 Play를 종료해야 합니다.

새 씬의 기본 외형은 지름 0.5m의 갈색 구 하나입니다. `SetupMoleDemos.ApplySphere`는 기존 트랙 A 외형을 같은 구로 교체하고 리깅 모션 연결과 등장 높이를 초기화합니다. 현재 씬에는 다운로드한 리깅 두더지 외형을 사용합니다. (예전 토끼 모델과 적용·검사·내보내기 도구는 2026-10-19 정리 때 삭제했습니다. Blender 원본 `ModelSources/rabbit.blend`만 남아 있습니다.)

Steam Audio 패키지를 먼저 가져와야 합니다. 공용 오디오 설정은 공간 음향 처리기가 비어 있을 때 Steam Audio를 선택하고, 기존 선택과 SOFA 목록은 유지합니다. 별도의 업그레이드 명령은 필요하지 않습니다.
검증 코드는 게임·캐릭터·모델·음향/진동으로 구분합니다. 각 파일은 독립적으로 실행할 수 있습니다.

| 파일 | 함수 | 실행 조건과 검사 내용 |
|---|---|---|
| `VerifyTrackAGame` | `Rules` | Play 없이 포획·덫·랜덤 배치·경로 탐색·목적지 변경을 모두 검사 |
| `VerifyTrackAGame` | `CaptureRules`, `NavigationRules`, `RedirectRules` | 게임 규칙을 항목별로 검사 |
| `VerifyTrackAGame` | `Scenes` | Play 종료 상태에서 트랙 A의 스크립트·카메라·굴·마커 연결 검사 |
| `VerifyTrackAGame` | `Live` | 트랙 A Play 중 한 번 이상 굴에 도착한 뒤 게임 초기화·이동·표시 상태 검사 |
| `VerifyTrackAGame` | `LiveRedirect` | 트랙 A Play 중 세션 초기화 후 실제 장애물 설치에 따른 목적지 변경 검사 |
| `VerifyTrackAGame` | `Exercise` | 트랙 A Play 중 세션 초기화, 장애물 설치·제거, 등장·포획 검사. 성공 시 촬영용으로 일시 정지하므로 이후 Play 종료 |
| `VerifyMoleCharacter` | `Motion`, `RetreatHands`, `Preview` | 트랙 A Play 중 두더지 리깅(메시·뼈대)·시선·팔 동작 검사, 촬영용 미리보기(일시 정지) |
| `VerifyBurrowsAndTrap` | `Live` | 트랙 A Play 중 흙 굴 등장·퇴장·재시작·선택 영역 |
| `VerifyBurrowsAndTrap` | `TrapFacing`, `TrapClearance` | 트랙 A Play 중 덫 앞면이 플레이어를 향하는지, 300개 배치에서 덫 받침과 굴 테두리 간격 |
| `VerifyBurrowsAndTrap` | `TrapLive`, `TrapPreview` | 트랙 A Play 중 덫 설치 위치·단일 메시·조준 비차단·만료 / 덫 근접 촬영(이후 게임 정지) |
| `VerifyPrototypeModels` | `Live` | 통합 프로토타입 Play 중 실제 모델, AR 크기, 덫 방향, 추적 상태, 재시작 정리 |
| `VerifyAudioHaptics` | `Rules` | 방향 감쇠·좌우 RMS·진동 길이·강도 미지원 시 간격·Android 권한 검사 |
| `VerifyAudioHaptics` | `Scenes` | Play 종료 상태에서 트랙 B의 AR 연결·평면 감지·오디오 리스너 검사 |
| `VerifyAudioHaptics` | `TrackAPlayback` | 트랙 A Play 중 탐지음의 위치 추적·모노 3D 재생·Steam Audio/HRTF·네이티브 DSP 연결 검사 |
| `VerifyAudioHaptics` | `TrackBPlacement` | 트랙 B XR Simulation Play에서 바닥을 인식하고 음원을 배치한 뒤 앵커·추적·청취자 연결 검사 |
| `VerifyAudioHaptics` | `TrackBModeSwitches` | 추적 중인 트랙 B 음원을 배치한 뒤 HRTF ON/OFF·모노 모드 전환 및 출력 검사. 현재 설정에서는 수평 거리 0.7m 초과, 3m 미만에서 실행. 검사 후 모드는 3D + directional/HRTF ON |
| `VerifyAudioHaptics` | `LiveHaptics` | 오디오 리스너가 있는 Play 상태에서 임시 음원을 생성하여 방향·거리·볼륨별 소리와 진동 명령을 검사 |

에디터 검사는 실제 휴대폰의 진동 감각이나 사용자 위치 추정 성능 평가를 대신하지 않습니다.

## 두더지 리깅 캐릭터 (트랙 A)

`ModelSources/두더지/source/gif.fbx` 원본은 보존하고, `Models/Mole/Mole.fbx`를 씬에 사용합니다. 7개 스킨 메시와 43개 뼈대가 있습니다. 네 클립 중 실제 키 변화가 있는 `Armature|tudo`를 반복 재생합니다. `idle 2`, `gif3`, `abrindo bracos`는 정지 포즈입니다. `idle 2`의 머리·목 자세를 시선 추적 기준으로 사용하며, 등장·하강 때는 팔에 땅 파기 동작을 겹칩니다. 원본 애니메이션의 루트 이동은 적용하지 않습니다.

```powershell
unity command run_script --file AgentScripts/Setup/ApplyMoleCharacter.cs --entry ApplyMoleCharacter.Inspect
unity command run_script --file AgentScripts/Setup/ApplyMoleCharacter.cs --entry ApplyMoleCharacter.Apply
# Track A Play 중:
unity command run_script --file AgentScripts/Verification/VerifyMoleCharacter.cs --entry VerifyMoleCharacter.Motion
unity command run_script --file AgentScripts/Verification/VerifyMoleCharacter.cs --entry VerifyMoleCharacter.Preview
```

`Apply`는 Play 종료 후 실행합니다. `Preview`는 실제 등장 상태를 가까이 촬영하고 일시 정지하므로 확인 후 Play를 종료합니다.

## 빨간 테두리 흙 굴 (트랙 A)

통합 프로토타입에도 같은 모델을 연결하려면 `ApplyPrototypeModels.Apply`를 실행합니다. 트랙 A의 두더지를 `Prototype/Prefabs/AnimatedMole.prefab`으로 저장하고 통합 씬에 굴·트랩 프리팹을 연결합니다. 통합본의 기존 굴 지름에 맞게 모델을 비례 축소하며, 라운드 단계에 따라 등장·대기·퇴장을 재생합니다. `VerifyPrototypeModels.Live`는 Play 중 실제 모델, AR 크기, 트랩 방향, 추적 상태와 재시작 정리를 확인합니다.

`ModelSources/두더지굴/dirt--hole/source/Dirt_Hole.glb` 원본의 빨간 테두리를 유지합니다. `ExportDirtHole.py`는 중앙 흙을 8조각으로 분리하고 FBX로 내보냅니다. `ApplyDirtBurrows.Apply`는 여섯 굴에 프리팹과 선택 콜라이더를 연결합니다. 중앙 흙은 움직이거나 사라지지 않으며 검은 구멍도 표시하지 않습니다. `BurrowSoilMotion`은 등장 초반에 흙 입자만 방출합니다. 두더지 모델은 전체 높이 0.7m로 축소하고, 등장 높이 -0.505m로 상반신만 흙 위에 나타납니다. 굴 외형과 선택 영역은 지름 0.75m로 줄였습니다. 나무 덫은 선택한 굴 위를 덮도록 배치하고, 지면에 닿는 받침대와 상자 끝은 빨간 테두리 밖에 둡니다. 외형의 로컬 위치는 (0.12, -0.16, 0.12)m입니다. 설치 순간 열린 앞면이 플레이어를 향하며, 설치 후에는 방향을 유지합니다. 게임 재시작 시 입자를 초기화합니다.

```powershell
blender --background --disable-autoexec --python AgentScripts/Export/ExportDirtHole.py
unity command run_script --file AgentScripts/Setup/ApplyDirtBurrows.cs --entry ApplyDirtBurrows.Apply
# Track A Play 중 등장·퇴장·재시작·선택 영역 검사:
unity command run_script --file AgentScripts/Verification/VerifyBurrowsAndTrap.cs --entry VerifyBurrowsAndTrap.Live
```

## 나무 덫 (트랙 A)

`ModelSources/서바이벌 도구/source/plain.fbx`의 `Traps.003`만 추출하여 `Models/WoodenTrap/WoodenTrap.prefab`에 사용합니다. 선택한 메시와 나무 재질 3개를 독립 에셋으로 저장하며, 다른 도구들은 프리팹에 포함하지 않습니다. 굴 위 기존 트랩 표시를 대체하고 설치·포획·만료 규칙은 그대로 사용합니다. 굴 조준을 가리지 않도록 외형에는 콜라이더를 붙이지 않습니다.

```powershell
# Track A를 열고 Play 종료 상태에서 적용:
unity command run_script --file AgentScripts/Setup/ApplyWoodenTrap.cs --entry ApplyWoodenTrap.Apply
# Play 중 설치 위치·표시·만료, 방향, 테두리 간격 확인:
unity command run_script --file AgentScripts/Verification/VerifyBurrowsAndTrap.cs --entry VerifyBurrowsAndTrap.TrapLive
unity command run_script --file AgentScripts/Verification/VerifyBurrowsAndTrap.cs --entry VerifyBurrowsAndTrap.TrapFacing
unity command run_script --file AgentScripts/Verification/VerifyBurrowsAndTrap.cs --entry VerifyBurrowsAndTrap.TrapClearance
```

`ApplyWoodenTrap`에는 모델을 고르고 적용하는 도구(`Inspect`, `Preview`, `ShowInScene`, `Apply`)만 있습니다. `ShowInScene`은 덫을 씬에 보이게 저장하므로, 확인 후 덫 표시를 다시 숨겨야 `VerifyTrackAGame.Scenes`가 통과합니다.

## 캐릭터 동작 조절 (트랙 A)

캐릭터 루트의 `BurrowCharacterMotion`에서 몸 회전 속도, 시선 반응 속도와 회전 제한, 땅 파기 속도를 조절할 수 있습니다. `TrackAGame`의 `moleHiddenHeight`와 `moleSurfaceHeight`는 땅 아래/위 높이를 조절합니다.

## 트랙 B 소리 연동 진동

음원을 배치하면 `DistanceHaptics`가 `AudioListener.GetOutputData`로 HRTF 처리 후 최종 좌우 출력의 RMS를 읽어 진동 강도를 정합니다. 소리의 방향·거리 감쇠, Volume, 펄스의 울림과 쉼이 진동에 함께 반영되며 별도의 거리 곡선이나 박자 타이머를 사용하지 않습니다. 앱의 `Vibration: ON/OFF` 버튼으로 켜고 끌 수 있습니다. 단일 모터에는 좌우 신호의 합산 크기를 전달합니다.

소리의 정점 근처에서 35ms 단발 진동을 한 번만 요청합니다. Android 모터가 강도 제어를 지원하면 그 순간의 최종 오디오 RMS에 비례해 진폭을 정합니다. 작은 시작 신호를 역보정해 강도가 포화되는 처리는 하지 않습니다. 미지원 기기에서는 소리 박자 일부를 건너뛰어 멀리서는 약 1.6초 간격, 가까이서는 매 박자(초당 3회)로 진동합니다. `Measurements`는 계산된 진동 강도와 오디오 RMS를 보여줍니다. Editor에서는 출력과 요청만 검사하며 실제 진동은 발생하지 않습니다. iOS 진동은 이 구현에 포함되어 있지 않습니다. 앱 일시 정지·포커스 상실·추적 중단·음소거·음원 제거 시 진동을 취소합니다. 오디오 버퍼와 모터의 지연에 따른 체감 타이밍은 실기기에서 확인해야 합니다.

트랙 B의 바닥 음원은 수평 거리 0.2m까지 최대, 3m에서 무음이 되는 제곱 감쇠를 사용합니다. 방향 감쇠 전 거리 게인은 1m 약 51%, 2m 약 13%입니다. 음원 0.35m 안에서는 방향 감쇠 없이 중앙 소리로 들려 음원 위를 지나도 소리가 줄지 않으며, 0.35–0.7m 구간에서 HRTF와 방향 감쇠를 부드럽게 적용합니다. 휴대폰과 바닥 사이 높이는 도착 거리에서 제외합니다. 트랙 A에는 이 바닥 음원 처리를 적용하지 않습니다.

Android 빌드 시 `VibrationPermission`이 생성된 매니페스트에 `android.permission.VIBRATE`를 추가합니다. 같은 권한을 중복 추가하거나 AR 카메라 설정을 덮어쓰지 않습니다.

```powershell
unity command run_script --file AgentScripts/Setup/SetupMoleDemos.cs --entry SetupMoleDemos.ConfigureTrackBHaptics
unity command run_script --file AgentScripts/Verification/VerifyAudioHaptics.cs --entry VerifyAudioHaptics.Rules
# LiveHaptics는 Play 중에 실행합니다. 실제 진동 감각과 기기별 강도는 휴대폰에서 확인합니다.
unity command run_script --file AgentScripts/Verification/VerifyAudioHaptics.cs --entry VerifyAudioHaptics.LiveHaptics
```

`ARSoundDemo` Inspector의 `vibrationStrength`로 최대 강도를 바꿀 수 있습니다. `DistanceHaptics.referenceRms`는 출력 크기 대비 진동 감도를 조절합니다. `Rules`는 좌우 RMS와 권한 처리를, `LiveHaptics`는 HRTF 활성 상태의 방향·거리·볼륨 변화, 펄스의 쉼과 중지 조건을 검사합니다. 실제 기기 확인: 바닥을 스캔하고 음원을 배치한 뒤 이동·회전하거나 Volume을 낮춰 소리와 진동이 함께 변하는지, Vibration OFF/Volume 0/Clear source/앱 전환에서 진동이 멈추는지 확인합니다.

현재 트랙 B는 단일 비콘 음원을 사용합니다. 이후 배경음 등 다른 소리를 추가하면 최종 출력에 섞이므로 진동용 믹서 버스를 분리해야 합니다.

## 빌드

Play를 종료하고 해당 빌드 대상으로 전환한 상태에서 프로젝트 루트에서 실행합니다.

```powershell
# 트랙 A (Windows 대상): Builds/Windows/TrackA.exe
unity command run_script --timeout 600 -- --file AgentScripts/Build/BuildDemos.cs --entry BuildDemos.TrackAWindows --timeout_ms 600000
# 트랙 B (Android 대상): Builds/Android/TrackB_ARSound.apk
unity command run_script --timeout 600 -- --file AgentScripts/Build/BuildDemos.cs --entry BuildDemos.TrackBAndroid --timeout_ms 600000
# 통합 프로토타입 (Android 대상): Builds/Android/Prototype_Integrated.apk — 결과는 Builds/Android/Prototype_Integrated-build.txt
unity command eval "return MoleHunt.Prototype.Editor.PrototypeAndroidBuild.Begin();"
```

`BuildDemos.TrackBAndroid`는 `Assets/_Project/Shared/Editor/DemoBuildMenu.cs`의 빌드 기능을 호출하고, 결과 요약은 `Builds/Android/build-result.txt`에 저장됩니다. 개발용 스크립트의 컴파일만 확인하려면 `unity command run_script -- --file <파일 경로> --dry_run true`를 사용합니다.

## 통합 프로토타입 검증 (`Assets/_Project/Prototype/Editor/`)

에디터 어셈블리에 들어 있어 `unity command eval`로 바로 실행합니다. Play가 필요 없는 규칙 검사:

```powershell
unity command eval "return MoleHunt.Prototype.Editor.ImpactVerification.Run();"     # 발 구르기·뒷면 톡톡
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

Play 중 검사(통합 씬): `VoiceVerification.Live()`(음성 등록 → 결정 → 게임 전달), `HapticVerification.Live()`, `HapticVerification.BeginLiveDistance()` 후 `LiveDistanceStatus`(실제 이동 소리의 거리 음량이 진동을 결정), `PrototypeVerification.BeginLive()` 후 `LiveStatus()`, `DepthVerification.BeginLive()` 후 `LiveStatus`, `FloorScanVerification.BeginLive()` 후 `Status`, `OpeningVerification.CheckSkip()`. `PrototypeVerification.PhonePlayPreview()`는 휴대폰 플레이 화면을 디버그 표시와 함께 멈춰 보여 주는 촬영용 도구입니다.

## 에디터 멈춤 복구 기록


2026-10-05: `unity open`으로 실행하면 `Hold on` 및 Hub IPC 시간 초과가 반복되었습니다. 같은 Unity 6000.6.4f1 실행 파일을 Hub 옵션 없이 직접 열었을 때 에디터와 unity-cli 명령이 정상 동작했습니다. 정확한 근본 원인은 미확정입니다.

같은 증상이 다시 발생하면 저장하지 않은 작업을 확인한 후 Unity를 종료하고, 아래처럼 직접 실행할 수 있습니다. 이미 프로젝트가 열려 있을 때 중복 실행하지 마세요.

```powershell
Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe' -ArgumentList @('-projectPath', 'C:/GraduationProject') -WindowStyle Normal
```

이후 에디터 조작에는 unity-cli를 그대로 사용합니다.
