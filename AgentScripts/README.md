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

## 에디터 멈춤 복구 기록

2026-10-05: `unity open`으로 실행하면 `Hold on` 및 Hub IPC 시간 초과가 반복되었습니다. 같은 Unity 6000.6.4f1 실행 파일을 Hub 옵션 없이 직접 열었을 때 에디터와 unity-cli 명령이 정상 동작했습니다. 정확한 근본 원인은 미확정입니다.

같은 증상이 다시 발생하면 저장하지 않은 작업을 확인한 후 Unity를 종료하고, 아래처럼 직접 실행할 수 있습니다. 이미 프로젝트가 열려 있을 때 중복 실행하지 마세요.

```powershell
Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe' -ArgumentList @('-projectPath', 'C:/GraduationProject') -WindowStyle Normal
```

이후 에디터 조작에는 unity-cli를 그대로 사용합니다.
