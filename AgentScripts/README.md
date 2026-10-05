# 시연 생성·검증 도구

프로젝트 루트에서 unity-cli로 실행합니다. C# 스크립트는 `Assets` 밖에 있어 게임 빌드에 포함되지 않습니다.

```powershell
unity command run_script --file AgentScripts/CreateMoleDemos.cs --entry CreateMoleDemos.Create
unity command run_script --file AgentScripts/VerifyMoleDemos.cs --entry VerifyMoleDemos.Rules
unity command run_script --file AgentScripts/VerifyMoleDemos.cs --entry VerifyMoleDemos.Scenes
```

생성 도구는 이미 존재하는 데모 씬을 건너뜁니다. 사용자 수정 내용을 덮어쓰지 않습니다. 규칙 검사는 Play 중이 아니어도 실행할 수 있고, 씬 연결 검사는 Play를 종료해야 합니다.

`VerifyMoleDemos.PlayA`는 트랙 A Play 중 두더지가 한 번 이상 다른 굴에 도착한 뒤 실행합니다.
`VerifyMoleDemos.PlayB`는 트랙 B XR Simulation Play에서 바닥을 인식하고, 화면 중앙을 바닥에 맞춰 음원을 배치한 뒤 실행합니다. 이는 실기기 검증을 대신하지 않습니다.

## 에디터 멈춤 복구 기록

2026-10-05: `unity open`으로 실행하면 `Hold on` 및 Hub IPC 시간 초과가 반복되었습니다. 같은 Unity 6000.6.4f1 실행 파일을 Hub 옵션 없이 직접 열었을 때 에디터와 unity-cli 명령이 정상 동작했습니다. 정확한 근본 원인은 미확정입니다.

같은 증상이 다시 발생하면 저장하지 않은 작업을 확인한 후 Unity를 종료하고, 아래처럼 직접 실행할 수 있습니다. 이미 프로젝트가 열려 있을 때 중복 실행하지 마세요.

```powershell
Start-Process -FilePath 'C:/Program Files/Unity/Hub/Editor/6000.6.4f1/Editor/Unity.exe' -ArgumentList @('-projectPath', 'C:/GraduationProject') -WindowStyle Normal
```

이후 에디터 조작에는 unity-cli를 그대로 사용합니다.
