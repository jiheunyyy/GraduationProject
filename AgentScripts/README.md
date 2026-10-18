# 개발용 도구

게임을 구성하는 도구를 역할별로 분리했습니다. 앱에서 실행되는 기능 코드는 `Assets/_Project`에 있고, 이 폴더는 개발 중 명시적으로 실행하는 도구를 담습니다.

```text
AgentScripts/
├─ Setup/                           씬 생성·설정 적용
│  ├─ SetupMoleDemos.cs              트랙 A/B 씬 생성 및 기본 설정 통합
│  ├─ ApplyRabbitCharacter.cs        토끼 모델·재질·뼈대 연결
│  └─ ConfigureTrackBHaptics.cs      트랙 B 진동 설정 적용
├─ Export/                          외부 모델 변환
│  └─ ExportRabbit.py               Blender 원본을 FBX로 내보내기
├─ Verification/                    규칙·연결·실행 동작 검사
│  ├─ VerifyTrackAGame.cs           게임 규칙·경로 탐색·장애물·씬 연결 검사
│  ├─ VerifyRabbitCharacter.cs      리깅·시선·팔 동작 검사 및 미리보기
│  └─ VerifyAudioHaptics.cs         두 트랙 음향·AR 배치·진동 연동 검사
├─ Build/                           배포 파일 생성
│  ├─ BuildTrackAWindows.cs         트랙 A Windows 실행 파일 빌드
│  └─ BuildTrackBAndroid.cs         트랙 B Android APK 빌드
└─ README.md                        실행 방법과 설명
```

설정은 `ConfigureTrackBHaptics.Apply`, 음향·진동 검사는 `VerifyAudioHaptics`, APK 빌드는 `BuildTrackBAndroid.Build`에서 실행합니다. 각 C# 파일은 다른 개발용 스크립트를 먼저 실행하지 않아도 독립적으로 컴파일할 수 있습니다.

프로젝트 루트에서 unity-cli로 실행합니다. C# 스크립트는 `Assets` 밖에 있어 게임 빌드에 포함되지 않습니다.

트랙 A는 Windows 플랫폼으로 전환한 뒤 `BuildTrackAWindows.Build`를 실행하면 `Builds/Windows/TrackA.exe`가 생성됩니다. 배포할 때는 실행 파일과 데이터·라이브러리를 함께 압축합니다. 트랙 B는 Android 플랫폼에서 `BuildTrackBAndroid.Build`를 실행하며, `Builds/Android/TrackB_ARSound.apk` 한 파일로 배포합니다.

```powershell
unity command run_script --file AgentScripts/Setup/SetupMoleDemos.cs --entry SetupMoleDemos.Apply
unity command run_script --file AgentScripts/Setup/SetupMoleDemos.cs --entry SetupMoleDemos.ApplySphere
unity command run_script --file AgentScripts/Verification/VerifyTrackAGame.cs --entry VerifyTrackAGame.Rules
unity command run_script --file AgentScripts/Verification/VerifyTrackAGame.cs --entry VerifyTrackAGame.Scenes
unity command run_script --file AgentScripts/Verification/VerifyAudioHaptics.cs --entry VerifyAudioHaptics.Scenes
unity command run_script --file AgentScripts/Verification/VerifyAudioHaptics.cs --entry VerifyAudioHaptics.Rules
```

`SetupMoleDemos.Apply`는 없는 씬을 생성하고 기본 설정까지 한 번에 적용합니다. 기존 트랙 A에서는 누락된 외형과 장애물 재질만 보완하며, 연결된 토끼·사용자 재질·랜덤 배치 설정은 유지합니다. 기존 트랙 B 씬은 그대로 사용합니다. 수정할 씬에 저장하지 않은 변경사항이 있으면 중단합니다. 규칙 검사는 Play 중이 아니어도 실행할 수 있고, 씬 연결 검사는 Play를 종료해야 합니다.

새 씬의 기본 외형은 지름 0.5m의 갈색 구 하나입니다. `SetupMoleDemos.ApplySphere`는 기존 트랙 A 외형을 같은 구로 교체하고 리깅 모션 연결과 등장 높이를 초기화합니다. 현재 씬에는 다운로드한 리깅 두더지 외형을 사용합니다. 토끼 모델 적용 도구와 원본은 이후 모델링 작업을 위해 보관합니다.

Steam Audio 패키지를 먼저 가져와야 합니다. 공용 오디오 설정은 공간 음향 처리기가 비어 있을 때 Steam Audio를 선택하고, 기존 선택과 SOFA 목록은 유지합니다. 별도의 업그레이드 명령은 필요하지 않습니다. 새 씬의 기본 외형을 토끼로 바꾸려면 아래의 `ApplyRabbitCharacter.Apply`를 실행합니다.
검증 코드는 게임·캐릭터·음향/진동으로 구분합니다. 각 파일은 독립적으로 실행할 수 있습니다.

| 파일 | 함수 | 실행 조건과 검사 내용 |
|---|---|---|
| `VerifyTrackAGame` | `Rules` | Play 없이 포획·덫·랜덤 배치·경로 탐색·목적지 변경을 모두 검사 |
| `VerifyTrackAGame` | `CaptureRules`, `NavigationRules`, `RedirectRules` | 게임 규칙을 항목별로 검사 |
| `VerifyTrackAGame` | `Scenes` | Play 종료 상태에서 트랙 A의 스크립트·카메라·굴·마커 연결 검사 |
| `VerifyTrackAGame` | `Live` | 트랙 A Play 중 한 번 이상 굴에 도착한 뒤 게임 초기화·이동·표시 상태 검사 |
| `VerifyTrackAGame` | `LiveRedirect` | 트랙 A Play 중 세션 초기화 후 실제 장애물 설치에 따른 목적지 변경 검사 |
| `VerifyTrackAGame` | `Exercise` | 트랙 A Play 중 세션 초기화, 장애물 설치·제거, 등장·포획 검사. 성공 시 촬영용으로 일시 정지하므로 이후 Play 종료 |
| `VerifyRabbitCharacter` | `Motion`, `Preview` | 토끼 리깅·시선·팔 동작 검사 및 촬영용 미리보기. 아래 설명 참조 |
| `VerifyAudioHaptics` | `Rules` | 방향 감쇠·좌우 RMS·진동 길이·강도 미지원 시 간격·Android 권한 검사 |
| `VerifyAudioHaptics` | `Scenes` | Play 종료 상태에서 트랙 B의 AR 연결·평면 감지·오디오 리스너 검사 |
| `VerifyAudioHaptics` | `TrackAPlayback` | 트랙 A Play 중 탐지음의 위치 추적·모노 3D 재생·Steam Audio/HRTF·네이티브 DSP 연결 검사 |
| `VerifyAudioHaptics` | `TrackBPlacement` | 트랙 B XR Simulation Play에서 바닥을 인식하고 음원을 배치한 뒤 앵커·추적·청취자 연결 검사 |
| `VerifyAudioHaptics` | `TrackBModeSwitches` | 추적 중인 트랙 B 음원을 배치한 뒤 HRTF ON/OFF·모노 모드 전환 및 출력 검사. 현재 설정에서는 수평 거리 0.7m 초과, 3m 미만에서 실행. 검사 후 모드는 3D + directional/HRTF ON |
| `VerifyAudioHaptics` | `LiveHaptics` | 오디오 리스너가 있는 Play 상태에서 임시 음원을 생성하여 방향·거리·볼륨별 소리와 진동 명령을 검사 |

에디터 검사는 실제 휴대폰의 진동 감각이나 사용자 위치 추정 성능 평가를 대신하지 않습니다.

## 두더지 리깅 캐릭터 (트랙 A)

`두더지/source/gif.fbx` 원본은 보존하고, `Models/Mole/Mole.fbx`를 씬에 사용합니다. 7개 스킨 메시와 43개 뼈대가 있습니다. 네 클립 중 실제 키 변화가 있는 `Armature|tudo`를 반복 재생합니다. `idle 2`, `gif3`, `abrindo bracos`는 정지 포즈입니다. `idle 2`의 머리·목 자세를 시선 추적 기준으로 사용하며, 등장·하강 때는 팔에 땅 파기 동작을 겹칩니다. 원본 애니메이션의 루트 이동은 적용하지 않습니다.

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

`두더지굴/dirt--hole/source/Dirt_Hole.glb` 원본의 빨간 테두리를 유지합니다. `ExportDirtHole.py`는 중앙 흙을 8조각으로 분리하고 FBX로 내보냅니다. `ApplyDirtBurrows.Apply`는 여섯 굴에 프리팹과 선택 콜라이더를 연결합니다. 중앙 흙은 움직이거나 사라지지 않으며 검은 구멍도 표시하지 않습니다. `BurrowSoilMotion`은 등장 초반에 흙 입자만 방출합니다. 두더지 모델은 전체 높이 0.7m로 축소하고, 등장 높이 -0.505m로 상반신만 흙 위에 나타납니다. 굴 외형과 선택 영역은 지름 0.75m로 줄였습니다. 나무 덫은 선택한 굴 위를 덮도록 배치하고, 지면에 닿는 받침대와 상자 끝은 빨간 테두리 밖에 둡니다. 외형의 로컬 위치는 (0.12, -0.16, 0.12)m입니다. 설치 순간 열린 앞면이 플레이어를 향하며, 설치 후에는 방향을 유지합니다. 게임 재시작 시 입자를 초기화합니다.

```powershell
blender --background --disable-autoexec --python AgentScripts/Export/ExportDirtHole.py
unity command run_script --file AgentScripts/Setup/ApplyDirtBurrows.cs --entry ApplyDirtBurrows.Apply
# Track A Play 중 등장·퇴장·재시작·선택 영역 검사:
unity command run_script --file AgentScripts/Verification/VerifyDirtBurrows.cs --entry VerifyDirtBurrows.Live
```

## 나무 덫 (트랙 A)

`서바이벌 도구/source/plain.fbx`의 `Traps.003`만 추출하여 `Models/WoodenTrap/WoodenTrap.prefab`에 사용합니다. 선택한 메시와 나무 재질 3개를 독립 에셋으로 저장하며, 다른 도구들은 프리팹에 포함하지 않습니다. 굴 위 기존 트랩 표시를 대체하고 설치·포획·만료 규칙은 그대로 사용합니다. 굴 조준을 가리지 않도록 외형에는 콜라이더를 붙이지 않습니다.

```powershell
# Track A를 열고 Play 종료 상태에서 적용:
unity command run_script --file AgentScripts/Setup/ApplyWoodenTrap.cs --entry ApplyWoodenTrap.Apply
# Play 중 설치 위치·표시·만료 확인:
unity command run_script --file AgentScripts/Setup/ApplyWoodenTrap.cs --entry ApplyWoodenTrap.VerifyLive
```

## 보관된 토끼 리깅 캐릭터 (트랙 A)

프로젝트 루트의 `rabbit.blend`는 원본으로 보관합니다. `ExportRabbit.py`를 Blender의 background 모드에서 실행하면 토끼 메시와 뼈대만 `Assets/_Project/TrackA_Game/Models/Rabbit/Rabbit.fbx`로 내보냅니다. 원본에 있는 Jump/Run은 수정하지 않으며, 트랙 A의 땅 파기와 시선 추적은 `BurrowCharacterMotion`이 직접 뼈대를 움직입니다.

```powershell
blender --background --disable-autoexec --python AgentScripts/Export/ExportRabbit.py
unity command run_script --file AgentScripts/Setup/ApplyRabbitCharacter.cs --entry ApplyRabbitCharacter.Apply
```

`Apply`는 Play 종료 상태에서 기존 두더지 외형을 토끼로 바꾸고, URP 재질·조명·머리와 팔 참조·등장 높이를 저장합니다. 토끼의 Animator는 비활성화하여 절차적 동작과 충돌하지 않도록 합니다. 씬을 원래 생성 도구로 다시 만든 경우 이 명령을 실행하면 토끼 외형을 다시 연결할 수 있습니다.

트랙 A Play 중 아래 검사를 실행할 수 있습니다. 카메라 좌우/후방 추적, 고개 회전 제한, 등장·하강 팔 움직임, 지상 대기 자세, 숨기 초기화와 실제 프레임 진행을 확인합니다.

```powershell
unity command run_script --file AgentScripts/Verification/VerifyRabbitCharacter.cs --entry VerifyRabbitCharacter.Motion
```

캐릭터 루트의 `BurrowCharacterMotion`에서 몸 회전 속도, 시선 반응 속도와 회전 제한, 땅 파기 속도를 조절할 수 있습니다. `TrackAGame`의 `moleHiddenHeight`와 `moleSurfaceHeight`는 땅 아래/위 높이를 조절합니다.

`VerifyRabbitCharacter.Preview`는 가까이서 캐릭터를 촬영하기 위한 검사 도구입니다. 실제 도착 상태까지 진행한 뒤 카메라를 옮기고 시간을 멈춥니다. 실행 후에는 Play를 종료하여 원래 플레이 상태로 돌아갑니다.

## 트랙 B 소리 연동 진동

음원을 배치하면 `DistanceHaptics`가 `AudioListener.GetOutputData`로 HRTF 처리 후 최종 좌우 출력의 RMS를 읽어 진동 강도를 정합니다. 소리의 방향·거리 감쇠, Volume, 펄스의 울림과 쉼이 진동에 함께 반영되며 별도의 거리 곡선이나 박자 타이머를 사용하지 않습니다. 앱의 `Vibration: ON/OFF` 버튼으로 켜고 끌 수 있습니다. 단일 모터에는 좌우 신호의 합산 크기를 전달합니다.

소리의 정점 근처에서 35ms 단발 진동을 한 번만 요청합니다. Android 모터가 강도 제어를 지원하면 그 순간의 최종 오디오 RMS에 비례해 진폭을 정합니다. 작은 시작 신호를 역보정해 강도가 포화되는 처리는 하지 않습니다. 미지원 기기에서는 소리 박자 일부를 건너뛰어 멀리서는 약 1.6초 간격, 가까이서는 매 박자(초당 3회)로 진동합니다. `Measurements`는 계산된 진동 강도와 오디오 RMS를 보여줍니다. Editor에서는 출력과 요청만 검사하며 실제 진동은 발생하지 않습니다. iOS 진동은 이 구현에 포함되어 있지 않습니다. 앱 일시 정지·포커스 상실·추적 중단·음소거·음원 제거 시 진동을 취소합니다. 오디오 버퍼와 모터의 지연에 따른 체감 타이밍은 실기기에서 확인해야 합니다.

트랙 B의 바닥 음원은 수평 거리 0.2m까지 최대, 3m에서 무음이 되는 제곱 감쇠를 사용합니다. 방향 감쇠 전 거리 게인은 1m 약 51%, 2m 약 13%입니다. 음원 0.35m 안에서는 방향 감쇠 없이 중앙 소리로 들려 음원 위를 지나도 소리가 줄지 않으며, 0.35–0.7m 구간에서 HRTF와 방향 감쇠를 부드럽게 적용합니다. 휴대폰과 바닥 사이 높이는 도착 거리에서 제외합니다. 트랙 A에는 이 바닥 음원 처리를 적용하지 않습니다.

Android 빌드 시 `VibrationPermission`이 생성된 매니페스트에 `android.permission.VIBRATE`를 추가합니다. 같은 권한을 중복 추가하거나 AR 카메라 설정을 덮어쓰지 않습니다.

```powershell
unity command run_script --file AgentScripts/Setup/ConfigureTrackBHaptics.cs --entry ConfigureTrackBHaptics.Apply
unity command run_script --file AgentScripts/Verification/VerifyAudioHaptics.cs --entry VerifyAudioHaptics.Rules
# LiveHaptics는 Play 중에 실행합니다. 실제 진동 감각과 기기별 강도는 휴대폰에서 확인합니다.
unity command run_script --file AgentScripts/Verification/VerifyAudioHaptics.cs --entry VerifyAudioHaptics.LiveHaptics
```

`ARSoundDemo` Inspector의 `vibrationStrength`로 최대 강도를 바꿀 수 있습니다. `DistanceHaptics.referenceRms`는 출력 크기 대비 진동 감도를 조절합니다. `Rules`는 좌우 RMS와 권한 처리를, `LiveHaptics`는 HRTF 활성 상태의 방향·거리·볼륨 변화, 펄스의 쉼과 중지 조건을 검사합니다. 실제 기기 확인: 바닥을 스캔하고 음원을 배치한 뒤 이동·회전하거나 Volume을 낮춰 소리와 진동이 함께 변하는지, Vibration OFF/Volume 0/Clear source/앱 전환에서 진동이 멈추는지 확인합니다.

현재 트랙 B는 단일 비콘 음원을 사용합니다. 이후 배경음 등 다른 소리를 추가하면 최종 출력에 섞이므로 진동용 믹서 버스를 분리해야 합니다.

## Android APK 빌드

Play를 종료하고 Android 빌드 대상으로 전환한 상태에서 프로젝트 루트에서 실행합니다.

```powershell
unity command run_script --timeout 600 -- --file AgentScripts/Build/BuildTrackBAndroid.cs --entry BuildTrackBAndroid.Build --timeout_ms 600000
```

`BuildTrackBAndroid`는 `Assets/_Project/Shared/Editor/DemoBuildMenu.cs`의 빌드 기능을 호출합니다. 결과 APK는 `Builds/Android/TrackB_ARSound.apk`, 결과 요약은 `Builds/Android/build-result.txt`에 저장됩니다. 개발용 스크립트의 컴파일만 확인하려면 `unity command run_script -- --file <파일 경로> --dry_run true`를 사용합니다.

## 에디터 멈춤 복구 기록


2026-10-05: `unity open`으로 실행하면 `Hold on` 및 Hub IPC 시간 초과가 반복되었습니다. 같은 Unity 6000.6.4f1 실행 파일을 Hub 옵션 없이 직접 열었을 때 에디터와 unity-cli 명령이 정상 동작했습니다. 정확한 근본 원인은 미확정입니다.

같은 증상이 다시 발생하면 저장하지 않은 작업을 확인한 후 Unity를 종료하고, 아래처럼 직접 실행할 수 있습니다. 이미 프로젝트가 열려 있을 때 중복 실행하지 마세요.

```powershell
Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe' -ArgumentList @('-projectPath', 'C:/GraduationProject') -WindowStyle Normal
```

이후 에디터 조작에는 unity-cli를 그대로 사용합니다.
