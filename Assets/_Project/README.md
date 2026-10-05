# AR 두더지 덫 사냥 — 투트랙 최소 시연

## 바로 확인

- PC: `TrackA_Game/TrackA_Main.unity`를 열고 Play → Game 창 클릭 → WASD/마우스로 탐지 → 굴에 E로 덫 설치.
- Android: `Builds/Android/TrackB_ARSound.apk`를 폰에 설치 → 바닥 인식 → Place sound → Marker/Planes를 끄고 이어폰으로 추적.
- 다시 빌드: Unity 상단 `Mole Hunt > Build Track B Android APK`. Android 빌드 대상이 활성화되어 있어야 합니다.
- 자세한 조작/실험 방법은 각 폴더의 README를 참고하세요. 1유닛 = 1m입니다.

## 검증 기록 (2026-10-05)

- 규칙/음향 계산 검사 14개 통과: 이동, 포획, 덫 소비·만료·재배치, 초기화, 방향 gain 등.
- 씬 연결 검사 13개 통과: 참조, 누락 스크립트, listener 개수, 수평 바닥 설정 저장 등.
- 트랙 A Play 검사 6개 통과. 프레임 진행, 이동하는 음원, 숨겨진 두더지와 실제 포획 1회 확인.
- 트랙 B XR Simulation Play 검사 7개 통과. 바닥 raycast, 앵커 생성, 음원 재생 및 AR 카메라 연결 확인. 추가로 모노 전환과 음원 제거 확인.
- Android APK 빌드 성공, 오류 0. APK 약 32MiB. ARM64, 최소 API 34, 타깃 API 36, 카메라 권한과 AR 카메라 요구사항 확인.
- 갤럭시 S25 Ultra(SM-S938N)에 USB로 설치·실행했으며, 사용자가 앱 화면과 3D 사운드를 확인했습니다. 정량적인 방향 오차·탐색 시간 비교와 장시간 추적 안정성은 아직 검증하지 않았습니다.
- 별도 HRTF 플러그인 없이 Unity 기본 공간음향을 사용합니다. 두 트랙의 사운드는 같은 코드입니다.

## 추가한 파일

```text
Assets/_Project/
  README.md
  TrackA_Game/
    README.md
    TrackA_Main.unity
    Scripts/
      DesktopExplorer.cs
      HoleTarget.cs
      MoleSimulation.cs
      TrackAGame.cs
  TrackB_ARSound/
    README.md
    TrackB_Main.unity
    Scripts/ARSoundDemo.cs
  Shared/
    README.md
    Scripts/DirectionalBeacon.cs
    Scripts/DemoGui.cs
    Editor/DemoBuildMenu.cs
    Materials/
      Floor.mat
      Grid.mat
      Hole.mat
      Hole_rim.mat
      Signal.mat
      Trap.mat

AgentScripts/
  README.md
  CreateMoleDemos.cs
  VerifyMoleDemos.cs
```

Unity가 각 에셋과 폴더의 `.meta` 파일도 생성합니다. `.meta`도 함께 버전 관리하세요.
APK, 빌드 리포트, 진단 로그·화면 캡처는 `Builds`/`Logs` 아래에 있으며 기존 `.gitignore` 대상입니다.
에디터 복구 알림에서 보존한 로컬 씬 백업 `Assets/_Recovery/0.unity`는 버전 관리에서 제외합니다. 두 트랙의 실행에는 필요하지 않습니다.

## 제한과 후속 작업

실제 물체로 경로를 막는 기능은 포함하지 않았습니다. 우선 AR 가상 장애물로 우회 규칙을 검증하고, 실제 물체의 실시간 추적은 별도 실험으로 확장하는 것을 제안합니다.
두 트랙 통합 시 AR 카메라 pose, AR 바닥의 굴 좌표, 터치 입력을 게임에 연결합니다. 음향 추적 시간과 방향 오차 비교를 통해 탐지 방식의 효과를 평가하세요.

Unity 시작 시 발생한 Hold on 문제와 직접 실행 방법은 `AgentScripts/README.md`에 기록했습니다. 기존 SampleScene과 빌드 씬 목록을 유지합니다.
