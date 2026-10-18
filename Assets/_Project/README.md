# AR 두더지 덫 사냥 — 투트랙 최소 시연

## 바로 확인

- PC: `TrackA_Game/TrackA_Main.unity`를 열고 Play → Game 창 클릭 → WASD/마우스로 탐지 → 굴을 조준하고 좌클릭으로 덫 설치.
- **R**: 굴 6개 새 랜덤 배치, **스페이스바**: 바닥에 장애물 설치/조준한 장애물 제거, **Q**: 이동 경로와 도달 가능한 굴 표시. 도착한 굴에서 두더지가 잠깐 올라왔다가 숨습니다.
- Android: `Builds/Android/TrackB_ARSound.apk`를 폰에 설치 → 바닥 인식 → Place sound → Marker/Planes를 끄고 이어폰으로 추적.
- 다시 빌드: Unity 상단 `Mole Hunt > Build Track B Android APK`. Android 빌드 대상이 활성화되어 있어야 합니다.
- 자세한 조작/실험 방법은 각 폴더의 README를 참고하세요. 1유닛 = 1m입니다.

## 2026-10-06 기능 확장

- Steam Audio 4.8.1 기본 HRTF를 두 트랙에 적용했습니다. 트랙 B의 HRTF 버튼으로 기본 패닝과 비교할 수 있습니다. `Directional mono`에서는 HRTF를 끕니다.
- 6개 굴을 중심 ±3m 안에 최소 간격 1.5m로 랜덤 배치합니다. 시드를 고정해 재현할 수 있습니다.
- 0.5m 격자의 A* 경로 탐색을 사용합니다. 남은 이동 경로가 새 장애물에 막히면 기존 목적지를 제외한 다른 굴로 변경합니다(출발 굴로 복귀 가능). 다른 굴로 갈 수 없으면 정지 후 길이 열리면 재개합니다. 경로 밖의 장애물은 목적지를 바꾸지 않습니다. Reachable은 선택 가능한 목적지 수이며 전체 경로 경우의 수를 열거한 값이 아닙니다.
- 시연용 두더지의 올라오기·머무르기·숨기 모션을 추가했습니다. 지하 이동 중에는 숨깁니다.
- 랜덤 배치 100개 시드와 우회/차단/재개/모션 규칙 검사 통과. 기존 이동·포획 14개와 씬 연결 13개 검사 통과.
- PC Play에서 장애물 설치/제거, 실제 포획, 등장 모션과 네이티브 공간화 DSP 연결을 확인했습니다. XR Simulation에서 AR 앵커 음원, HRTF ON/OFF/모노 전환 및 0이 아닌 오디오 출력을 확인했습니다.
- HRTF 포함 Android APK 빌드 성공(오류 0, 39,561,529바이트, 약 37.7MiB). ARM64 Steam Audio 네이티브 라이브러리 2개와 라이선스 고지가 APK에 포함된 것을 확인했습니다. 설치 파일은 `Builds/Android/TrackB_ARSound.apk`입니다.
- 기존 폰의 청음 확인은 아래 10월 5일 버전에 대한 기록입니다. 새 HRTF 버전의 실제 기기 청음·정량 비교는 별도 확인이 필요합니다.
- 초기 Steam Audio 설정 생성 시 발생한 null SOFA 배열 문제는 기본 설정을 에디터에서 미리 생성/저장해 해결했습니다. 업스트림 플러그인에는 Unity 6.6 API 폐기/직렬화 관련 컴파일 경고가 있습니다.

## 검증 기록 (2026-10-05)

- 규칙/음향 계산 검사 14개 통과: 이동, 포획, 덫 소비·만료·재배치, 초기화, 방향 gain 등.
- 씬 연결 검사 13개 통과: 참조, 누락 스크립트, listener 개수, 수평 바닥 설정 저장 등.
- 트랙 A Play 검사 6개 통과. 프레임 진행, 이동하는 음원, 숨겨진 두더지와 실제 포획 1회 확인.
- 트랙 B XR Simulation Play 검사 7개 통과. 바닥 raycast, 앵커 생성, 음원 재생 및 AR 카메라 연결 확인. 추가로 모노 전환과 음원 제거 확인.
- Android APK 빌드 성공, 오류 0. APK 약 32MiB. ARM64, 최소 API 34, 타깃 API 36, 카메라 권한과 AR 카메라 요구사항 확인.
- 갤럭시 S25 Ultra(SM-S938N)에 USB로 설치·실행했으며, 사용자가 앱 화면과 3D 사운드를 확인했습니다. 정량적인 방향 오차·탐색 시간 비교와 장시간 추적 안정성은 아직 검증하지 않았습니다.
- 당시 버전은 별도 HRTF 플러그인 없이 Unity 기본 공간음향을 사용했습니다. 현재 버전은 위의 HRTF 확장을 적용했습니다.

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
      BurrowNavigation.cs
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
      Obstacle.mat
      Signal.mat

AgentScripts/
  README.md
  Setup/          씬 생성·설정 적용
  Export/         Blender 모델 내보내기
  Verification/   게임·리깅·소리·진동 검사
  Build/          Android APK 빌드
```

추가 의존성은 `Assets/Plugins/SteamAudio`이며 전체 공식 패키지를 보존했습니다. 앱에도 포함할 라이선스 고지는 `Assets/StreamingAssets/ThirdParty/SteamAudio/`에 있습니다. 옛 단색 자리표시 머티리얼(Hole, Hole_rim, Trap, Mole_*)은 실제 모델로 바뀌어 2026-10-19에 지웠습니다. `SetupMoleDemos`가 씬을 새로 만들 때 필요하면 다시 생성합니다.

Unity가 각 에셋과 폴더의 `.meta` 파일도 생성합니다. `.meta`도 함께 버전 관리하세요.
APK, 빌드 리포트, 진단 로그·화면 캡처는 `Builds`/`Logs` 아래에 있으며 기존 `.gitignore` 대상입니다.
에디터 복구 알림에서 보존한 로컬 씬 백업 `Assets/_Recovery/0.unity`는 버전 관리에서 제외합니다. 두 트랙의 실행에는 필요하지 않습니다.

## 제한과 후속 작업

PC 가상 장애물에 따른 우회 규칙을 구현했습니다. AR에서 실제 물체로 경로를 막으려면 물체의 바닥 점유 영역을 인식·추적해 경로 탐색기에 공급해야 합니다. 트랙 B에는 아직 장애물/게임 입력이 없습니다.
두 트랙 통합 시 AR 카메라 pose, AR 바닥의 굴 좌표, 터치 입력을 게임에 연결합니다. 음향 추적 시간과 방향 오차 비교를 통해 탐지 방식의 효과를 평가하세요.

Unity 시작 시 발생한 Hold on 문제와 직접 실행 방법은 `AgentScripts/README.md`에 기록했습니다. 기존 SampleScene과 빌드 씬 목록을 유지합니다.
