# 시연 생성·검증 도구

프로젝트 루트에서 unity-cli로 실행합니다. C# 스크립트는 `Assets` 밖에 있어 게임 빌드에 포함되지 않습니다.

```powershell
unity command run_script --file AgentScripts/CreateMoleDemos.cs --entry CreateMoleDemos.Create
unity command run_script --file AgentScripts/VerifyMoleDemos.cs --entry VerifyMoleDemos.Rules
unity command run_script --file AgentScripts/VerifyMoleDemos.cs --entry VerifyMoleDemos.Scenes
unity command run_script --file AgentScripts/UpgradeMoleDemos.cs --entry UpgradeMoleDemos.Apply
unity command run_script --file AgentScripts/VerifyMoleUpgrade.cs --entry VerifyMoleUpgrade.Rules
```

생성 도구는 이미 존재하는 데모 씬을 건너뜁니다. 사용자 수정 내용을 덮어쓰지 않습니다. 규칙 검사는 Play 중이 아니어도 실행할 수 있고, 씬 연결 검사는 Play를 종료해야 합니다.

`UpgradeMoleDemos.Apply`는 트랙 A의 새 모션 캐릭터/장애물 머티리얼 참조와 HRTF 설정을 적용합니다. Steam Audio 패키지를 먼저 가져와야 합니다. 원래 생성 도구로 씬을 새로 만든 경우 이 업그레이드도 실행합니다.
`VerifyMoleUpgrade.Rules`는 100개 시드의 배치, 우회/차단/재개, 등장/숨기 규칙을 검사합니다. `PlayA`는 실제 Play에서 HRTF 연결을, `ExerciseA`는 장애물 설치/제거·포획·등장과 네이티브 DSP 연결을 검사합니다. ExerciseA는 스크린샷을 위해 성공 시 시간을 멈추므로 검사 후 Play를 종료하세요.
`VerifyMoleUpgrade.AudioB`는 트랙 B에서 음원을 배치한 뒤 HRTF ON/OFF, 모노 전환, 네이티브 DSP 및 실제 믹서 출력을 확인합니다.
`VerifyMoleUpgrade.RedirectRules`는 경로 차단 시 기존 목적지가 여전히 도달 가능해도 다른 굴로 전환하는지, 경로 밖 장애물/장애물 제거가 목적지를 바꾸지 않는지 검사합니다. `LiveRedirect`는 트랙 A Play 중 실제 장애물 설치 함수를 통해 목적지 변경을 확인합니다(검사 시 세션을 초기화합니다).

`VerifyMoleDemos.PlayA`는 트랙 A Play 중 두더지가 한 번 이상 다른 굴에 도착한 뒤 실행합니다.
`VerifyMoleDemos.PlayB`는 트랙 B XR Simulation Play에서 바닥을 인식하고, 화면 중앙을 바닥에 맞춰 음원을 배치한 뒤 실행합니다. 이는 실기기 검증을 대신하지 않습니다.

## 토끼 리깅 캐릭터 (트랙 A)

프로젝트 루트의 `rabbit.blend`는 원본으로 보관합니다. `ExportRabbit.py`를 Blender의 background 모드에서 실행하면 토끼 메시와 뼈대만 `Assets/_Project/TrackA_Game/Models/Rabbit/Rabbit.fbx`로 내보냅니다. 원본에 있는 Jump/Run은 수정하지 않으며, 트랙 A의 땅 파기와 시선 추적은 `BurrowCharacterMotion`이 직접 뼈대를 움직입니다.

```powershell
blender --background --disable-autoexec --python AgentScripts/ExportRabbit.py
unity command run_script --file AgentScripts/ApplyRabbitCharacter.cs --entry ApplyRabbitCharacter.Apply
```

`Apply`는 Play 종료 상태에서 기존 두더지 외형을 토끼로 바꾸고, URP 재질·조명·머리와 팔 참조·등장 높이를 저장합니다. 토끼의 Animator는 비활성화하여 절차적 동작과 충돌하지 않도록 합니다. 씬을 원래 생성 도구로 다시 만든 경우 이 명령을 실행하면 토끼 외형을 다시 연결할 수 있습니다.

트랙 A Play 중 아래 검사를 실행할 수 있습니다. 카메라 좌우/후방 추적, 고개 회전 제한, 등장·하강 팔 움직임, 지상 대기 자세, 숨기 초기화와 실제 프레임 진행을 확인합니다.

```powershell
unity command run_script --file AgentScripts/VerifyRabbitCharacter.cs --entry VerifyRabbitCharacter.Motion
```

캐릭터 루트의 `BurrowCharacterMotion`에서 몸 회전 속도, 시선 반응 속도와 회전 제한, 땅 파기 속도를 조절할 수 있습니다. `TrackAGame`의 `moleHiddenHeight`와 `moleSurfaceHeight`는 땅 아래/위 높이를 조절합니다.

`VerifyRabbitCharacter.Preview`는 가까이서 캐릭터를 촬영하기 위한 검사 도구입니다. 실제 도착 상태까지 진행한 뒤 카메라를 옮기고 시간을 멈춥니다. 실행 후에는 Play를 종료하여 원래 플레이 상태로 돌아갑니다.

## 트랙 B 소리 연동 진동

음원을 배치하면 `DistanceHaptics`가 `AudioListener.GetOutputData`로 HRTF 처리 후 최종 좌우 출력의 RMS를 읽어 진동 강도를 정합니다. 소리의 방향·거리 감쇠, Volume, 펄스의 울림과 쉼이 진동에 함께 반영되며 별도의 거리 곡선이나 박자 타이머를 사용하지 않습니다. 앱의 `Vibration: ON/OFF` 버튼으로 켜고 끌 수 있습니다. 단일 모터에는 좌우 신호의 합산 크기를 전달합니다.

소리의 정점 근처에서 35ms 단발 진동을 한 번만 요청합니다. Android 모터가 강도 제어를 지원하면 그 순간의 최종 오디오 RMS에 비례해 진폭을 정합니다. 작은 시작 신호를 역보정해 강도가 포화되는 처리는 하지 않습니다. 미지원 기기에서는 소리 박자 일부를 건너뛰어 멀리서는 약 1.6초 간격, 가까이서는 매 박자(초당 3회)로 진동합니다. `Measurements`는 계산된 진동 강도와 오디오 RMS를 보여줍니다. Editor에서는 출력과 요청만 검사하며 실제 진동은 발생하지 않습니다. iOS 진동은 이 구현에 포함되어 있지 않습니다. 앱 일시 정지·포커스 상실·추적 중단·음소거·음원 제거 시 진동을 취소합니다. 오디오 버퍼와 모터의 지연에 따른 체감 타이밍은 실기기에서 확인해야 합니다.

트랙 B의 바닥 음원은 수평 거리 0.2m까지 최대, 3m에서 무음이 되는 제곱 감쇠를 사용합니다. 방향 감쇠 전 거리 게인은 1m 약 51%, 2m 약 13%입니다. 음원 0.35m 안에서는 방향 감쇠 없이 중앙 소리로 들려 음원 위를 지나도 소리가 줄지 않으며, 0.35–0.7m 구간에서 HRTF와 방향 감쇠를 부드럽게 적용합니다. 휴대폰과 바닥 사이 높이는 도착 거리에서 제외합니다. 트랙 A에는 이 바닥 음원 처리를 적용하지 않습니다.

Android 빌드 시 `VibrationPermission`이 생성된 매니페스트에 `android.permission.VIBRATE`를 추가합니다. 같은 권한을 중복 추가하거나 AR 카메라 설정을 덮어쓰지 않습니다.

```powershell
unity command run_script --file AgentScripts/TrackBHaptics.cs --entry TrackBHaptics.Apply
unity command run_script --file AgentScripts/TrackBHaptics.cs --entry TrackBHaptics.Rules
# Live는 Play 중에 실행합니다. 실제 진동 감각과 기기별 강도는 휴대폰에서 확인합니다.
unity command run_script --file AgentScripts/TrackBHaptics.cs --entry TrackBHaptics.Live
```

`ARSoundDemo` Inspector의 `vibrationStrength`로 최대 강도를 바꿀 수 있습니다. `DistanceHaptics.referenceRms`는 출력 크기 대비 진동 감도를 조절합니다. `Rules`는 좌우 RMS와 권한 처리를, `Live`는 HRTF 활성 상태의 방향·거리·볼륨 변화, 펄스의 쉼과 중지 조건을 검사합니다. 실제 기기 확인: 바닥을 스캔하고 음원을 배치한 뒤 이동·회전하거나 Volume을 낮춰 소리와 진동이 함께 변하는지, Vibration OFF/Volume 0/Clear source/앱 전환에서 진동이 멈추는지 확인합니다.

현재 트랙 B는 단일 비콘 음원을 사용합니다. 이후 배경음 등 다른 소리를 추가하면 최종 출력에 섞이므로 진동용 믹서 버스를 분리해야 합니다.

## 에디터 멈춤 복구 기록

2026-10-05: `unity open`으로 실행하면 `Hold on` 및 Hub IPC 시간 초과가 반복되었습니다. 같은 Unity 6000.6.4f1 실행 파일을 Hub 옵션 없이 직접 열었을 때 에디터와 unity-cli 명령이 정상 동작했습니다. 정확한 근본 원인은 미확정입니다.

같은 증상이 다시 발생하면 저장하지 않은 작업을 확인한 후 Unity를 종료하고, 아래처럼 직접 실행할 수 있습니다. 이미 프로젝트가 열려 있을 때 중복 실행하지 마세요.

```powershell
Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe' -ArgumentList @('-projectPath', 'C:/GraduationProject') -WindowStyle Normal
```

이후 에디터 조작에는 unity-cli를 그대로 사용합니다.
