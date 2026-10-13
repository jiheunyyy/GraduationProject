# 1단계 완료 기록 — 2026-10-13

## 구현 범위

새 씬에서 게임판 좌표, 공통 입력 큐, 시험 이동, 시각·음향 출력을 분리했다.
PC의 설정 크기 바닥을 관측/재질/이동 가능 필드가 있는 격자로 채운다.
AR은 카메라·기준점·시험 버튼 연결까지만 구현했다. 실제 관측 격자는 8단계 대상이다.
고정 경로 이동은 연결 검사이며 A*, 두더지 행동, 굴 배치, 승패는 후속 단계 대상이다.

## 검증 결과

- Unity 6000.6.4f1: C# 컴파일 오류 없음.
- 규칙 검사 18개 통과: 면적 경계, 중복 관측, 신뢰도·높이 필터, 유클리드 이동 범위, 격자 확정, 좌표 변환, 연속 이동, 입력 소스 동등성 등.
- 씬 검사 7개 통과: 참조 연결, Missing Script 없음, 트랙 관리자가 섞이지 않음, 활성 AudioListener 1개, 1유닛=1m.
- PC Play 검사 7개 통과: 프레임 진행, 설정 속도, 음원 위치 추종, 모노 3D 재생, 네이티브 공간 음향 DSP, 버튼 입력 큐, 디버그 전환 독립성.
- 1280×720 Game View 캡처에서 한국어 HUD와 격자 확인: `Stage1-PC.png`.
- TrackA_Game / TrackB_ARSound / Shared의 기존 파일 79개 해시 일치. 시작 전에 있던 사용자 변경도 유지했다.
- Git 커밋 없음. Play를 종료하고 새 씬을 열어두었다.

검사 중 빈 Unity 음원 참조가 임시 클립으로 대체되지 않던 문제를 수정한 뒤 Play 검사를 통과했다.
비동기 검사를 eval에서 직접 반환하면 에디터가 멈추므로 BeginLive/LiveStatus로 시작과 조회를 분리한다.
해당 호출 문제로 에디터를 한 번 재시작했다. 생성된 복구 사본은 정리했다.

실제 이어폰의 방향감, 키보드·마우스 사용감, Android 기기의 AR 추적과 센서는 사용자 확인이 남아 있다.
이번 단계에서는 APK를 만들지 않았다. PC 확인 순서는 상위 README에 있다.

## 만든 파일 목록

모든 경로는 `Assets/_Project/Prototype` 아래이며 Unity가 만든 대응 `.meta`도 포함한다.

- `Scenes/Prototype_Main.unity`
- `Settings/PrototypeSettings.asset`
- `Scripts/PrototypeSettings.cs`, `PrototypeBootstrap.cs`
- `Scripts/Core/MoleHunt.Prototype.Core.asmdef`, `BoardFrame.cs`, `FloorGrid.cs`, `PrototypeInput.cs`, `RouteMotion.cs`, `FoundationSimulation.cs`
- `Scripts/Input/DesktopFloorProvider.cs`, `DesktopInputAdapter.cs`, `ArInputAdapter.cs`
- `Scripts/Output/PrototypeAudioOutput.cs`, `PrototypeBoardView.cs`, `PrototypeHud.cs`
- `Editor/PrototypeSceneSetup.cs`, `PrototypeVerification.cs`
- `Materials/Floor.mat`, `Observed.mat`, `MovementOnly.mat`, `Excluded.mat`, `Signal.mat`, `InputRequest.mat`
- `README.md`, `Audio/README.md`, `Documentation/Stage1-Report.md`, `Documentation/Stage1-PC.png`

## 다음 단계 계획

추천: **아스트라 + 미디엄**. 2단계는 A*, 경로 다듬기와 막힘 안전장치, 평소/놀람/숨 찬 상태, 숨 게이지, 덫 굴 선택을 연결한다.
덫 굴의 가장 먼 거리를 직선으로 계산할지 A* 경로로 계산할지 먼저 확정한다. 구현은 사용자 승인 후 시작한다.
