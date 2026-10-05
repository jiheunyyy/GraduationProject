# Shared — 두 트랙의 공용 코드

두 트랙이 합칠 때 공용으로 쓰는 코드가 들어갈 곳입니다. 현재 최소 시연에서는 음향을 동일한 조건으로 비교하기 위해 다음 코드를 함께 사용합니다.

- `Scripts/DirectionalBeacon.cs`: listener의 위치·방향과 음원의 월드 좌표를 받아 탐지음을 재생합니다. 직접 생성한 모노 펄스 음원, 3D 거리 감쇠, 수평 각도에 따른 음량을 사용합니다.
- `Scripts/DemoGui.cs`: 해상도에 맞게 크기를 조절하는 시연용 UI입니다. 기기별 한글 폰트 의존성을 피하기 위해 앱의 버튼은 영어로 표기하고 설명은 각 README에 한국어로 작성했습니다.
- `Materials/`: 두 시연에서 사용하는 단순 URP 머티리얼입니다.
- `Editor/DemoBuildMenu.cs`: 트랙 B 전용 APK를 만드는 메뉴입니다. 기존 빌드 씬 목록을 유지합니다.

공간 기준은 **Unity 1유닛 = 1m**입니다. 부모 Transform의 scale도 1을 유지하세요.
게임 규칙은 TrackA의 `MoleSimulation`에, AR 배치·앵커 관리는 TrackB의 `ARSoundDemo`에 있습니다.
향후 두 트랙을 합칠 때 이 공용 음향 컴포넌트의 listener와 음원 좌표를 연결하고, 굴 배치 좌표와 입력을 AR로 대체합니다.

씬 생성 도구는 프로젝트 루트 `AgentScripts/CreateMoleDemos.cs`입니다. unity-cli의 run_script로 에디터에서 실행하며, 이미 있는 데모 씬은 덮어쓰지 않습니다. `AgentScripts/VerifyMoleDemos.cs`는 이동·포획·감쇠 및 씬 연결을 확인하는 검증 도구입니다.
