# Shared — 두 트랙의 공용 코드

두 트랙이 합칠 때 공용으로 쓰는 코드가 들어갈 곳입니다. 현재 최소 시연에서는 음향을 동일한 조건으로 비교하기 위해 다음 코드를 함께 사용합니다.

- `Scripts/DirectionalBeacon.cs`: listener의 위치·방향과 음원의 월드 좌표를 받아 탐지음을 재생합니다. 직접 생성한 모노 펄스 음원, Steam Audio HRTF, 거리 감쇠, 수평 각도에 따른 음량을 사용합니다. `useHrtf`로 비교할 수 있으며 Directional mono 모드에서는 HRTF를 사용하지 않습니다.
- `Scripts/DemoGui.cs`: 해상도에 맞게 크기를 조절하는 시연용 UI입니다. 두 트랙 모두 한국어 UI를 사용하며, `Resources/Fonts`의 Noto Sans CJK KR 글꼴을 함께 배포합니다. 글꼴의 SIL Open Font License는 같은 폴더의 LICENSE.txt에 보관합니다.
- `Materials/`: 두 시연에서 사용하는 단순 URP 머티리얼입니다.
- `Editor/DemoBuildMenu.cs`: 트랙 B 전용 APK를 만드는 메뉴입니다. 기존 빌드 씬 목록을 유지합니다.

공간 기준은 **Unity 1유닛 = 1m**입니다. 부모 Transform의 scale도 1을 유지하세요.
게임 규칙은 TrackA의 `MoleSimulation`에, AR 배치·앵커 관리는 TrackB의 `ARSoundDemo`에 있습니다.
향후 두 트랙을 합칠 때 이 공용 음향 컴포넌트의 listener와 음원 좌표를 연결하고, 굴 배치 좌표와 입력을 AR로 대체합니다.

씬 구성 도구는 프로젝트 루트 `AgentScripts/Setup/SetupMoleDemos.cs`의 `Apply`입니다. unity-cli의 run_script로 에디터에서 실행하여 없는 씬을 생성하고 기본 설정을 적용합니다. 기존 트랙 A는 누락된 외형·장애물 재질만 보완하고, 기존 트랙 B와 사용자 설정은 유지합니다. `AgentScripts/Verification/VerifyTrackAGame.cs`는 게임 규칙과 트랙 A 씬 연결을, `VerifyAudioHaptics.cs`는 음향·진동과 트랙 B AR 연결을 검사합니다.

## HRTF 의존성

Valve 공식 [Steam Audio 4.8.1](https://github.com/ValveSoftware/steam-audio/releases/tag/v4.8.1)의 Unity 통합 패키지를 `Assets/Plugins/SteamAudio`에 가져왔습니다. 라이선스 고지는 배포 패키지에 포함된 파일을 유지합니다. Project Settings > Audio > Spatializer Plugin은 `Steam Audio Spatializer`입니다. 두 트랙 모두 AudioSource.spatialize로 HRTF를 사용하며 거리 감쇠는 기존 Unity 곡선을 사용합니다. 별도 반사·잔향·차폐 시뮬레이션은 설정하지 않았습니다.

HRTF는 이어폰에 전달할 양쪽 귀의 신호를 만드는 처리이고, 휴대폰 방향에 따른 탐지 음량 조절은 별개의 기능입니다. 청취 좌표는 현재 카메라를 사용하므로 실제 머리 방향을 추적하지 않습니다. HRTF 적용만으로 위치 추정 정확도가 보장되는 것은 아니며 앞뒤·고도 혼동을 사용자 실험으로 평가해야 합니다.
